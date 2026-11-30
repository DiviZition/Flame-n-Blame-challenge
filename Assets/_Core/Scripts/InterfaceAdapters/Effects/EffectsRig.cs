using Flame_n_Blame_Challenge.Domain;
using PrimeTween;
using System;
using Unity.Cinemachine;
using UnityEngine;
using UnityEngine.Audio;


namespace Flame_n_Blame_Challenge.Adapters
{
    /// The sound & effects rig: one thin shell under the composition root that owns every Unity object a
    /// cosmetic effect needs — five AudioSources (music, stream, step, victory, defeat), the step-burst
    /// spawner, the camera shake and the fov ramp. It decides nothing (D-012): the stream decay, the step
    /// rhythm, the fov chase and the shake amplitude are plain C# classes ticking inside it, and the shell
    /// has no Update() (D-013) — the session registers it **after the player shells**, so its tick reads the
    /// velocity the player wrote this frame.
    ///
    /// It reads the world, the world never reads it: the extinguisher use is detected by polling the held
    /// item's resource (the item fires no event, so a poll is the honest fact, ARCHITECTURE §Reactive
    /// first), the steps by the player's own motion, the fov target by the player's speed. The doors
    /// (`ExtinguisherUse`, `Shake`, `SetTargetFov`, `PlayVictory`, `PlayDefeat`) are open for the systems
    /// that will use them; `GamePlaySession` is the only script wired to the rig, plus the one result call
    /// the root already owns.
    ///
    /// Every gain is a tween (D-004): the music fades in at the session start and fades to 0 at its dispose
    /// — the stop comes only after the gain is 0, so a restart never cuts; the stream decays from 1 per use;
    /// the shake decays to 0 over its duration; the fov chases its target by smoothing. No clips and no VFX
    /// prefab are authored today: every door is null-guarded and the rig runs clean with nulls.
    ///
    /// Perf budget, WebGL (D-007), written before code: 5 AudioSources; one round-robin step-burst pool of
    /// `_stepVfxPoolSize` instances (6); at most one live tween per effect (music, stream, shake); the tick
    /// is 2 curve reads + 3 property writes + 1 poll, no per-frame allocation.
    public class EffectsRig : MonoBehaviour, IUpdatable
    {
        /// The extinguisher item's own "not initialised" marker: the resource is -100 until the first use
        /// (see `ExtinguisherItem.CurrentResource`), so a pickup reads exactly this value and fires nothing.
        private const float UninitialisedResource = -100f;

        [Tooltip("Music, looped, fades in when the session starts. Null today."), SerializeField]
        private AudioClip _musicClip;

        [Tooltip("The gain the music fades in to, 0..1."), SerializeField]
        private float _musicGain = 1f;

        [Tooltip("Music fade in, seconds, at the session start."), SerializeField]
        private float _musicFadeIn = 2f;

        [Tooltip("Music fade to 0, seconds, when the session disposes. The stop comes only after the fade."),
            SerializeField]
        private float _musicFadeOut = 1.5f;

        [Tooltip("Extinguisher stream, looped. Null today."), SerializeField]
        private AudioClip _streamClip;

        [Tooltip("How fast the stream gain runs down after a use, per second. A use refreshes it to 1."),
            SerializeField]
        private float _streamDecayPerSecond = 1f;

        [Tooltip("Step sound, one-shot. Null today."), SerializeField]
        private AudioClip[] _stepClips;

        [Tooltip("Step loudness, 0..1."), SerializeField]
        private float _stepVolume = 1f;

        [Tooltip("Travelled metres that fire one step, m. Cadence scales with speed for free."), SerializeField]
        private float _stepLength = 1.2f;

        [Tooltip("One-shot burst prefab for a step; must be non-looping. Null today."), SerializeField]
        private ParticleSystem _stepVfxPrefab;

        [Tooltip("Round-robin pool size for step bursts: the live-burst budget."), SerializeField]
        private int _stepVfxPoolSize = 6;

        [Tooltip("Where the burst lands, from the player root."), SerializeField]
        private Vector3 _stepVfxOffset = Vector3.zero;

        [Tooltip("FOV by speed, degrees over m/s. An empty curve means SetTargetFov owns the target."),
            SerializeField]
        private AnimationCurve _fovBySpeed;

        [Tooltip("How fast the current fov closes the gap to the target, 1/second."), SerializeField]
        private float _fovSmoothingPerSecond = 4f;

        [Tooltip("Shake position offset per unit of gain, metres."), SerializeField]
        private float _shakePositionAmplitude = 0.15f;

        [Tooltip("Shake frequency, cycles per second."), SerializeField]
        private float _shakeFrequency = 5f;

        [Tooltip("Victory sound, one-shot. Null today."), SerializeField]
        private AudioClip _victoryClip;

        [Tooltip("Defeat sound, one-shot. Null today."), SerializeField]
        private AudioClip _defeatClip;

        [Tooltip("Loudness of the result sound, 0..1."), SerializeField]
        private float _resultVolume = 1f;

        private AudioSource _musicSource;
        private AudioSource _streamSource;
        private AudioSource _stepSource;
        private AudioSource _victorySource;
        private AudioSource _defeatSource;

        private ExtinguisherStream _stream;
        private FootstepRhythm _rhythm;
        private FovRamp _fov;
        private CameraShake _shake;

        private Player _player;
        private Transform _playerRoot;
        private CinemachineCamera _camera;
        private CinemachineBasicMultiChannelPerlin _noise;

        private Tween _musicFade;
        private ParticleSystem[] _vfxPool;
        private int _vfxCursor;
        private int _stepsPlayed;

        // The held extinguisher's resource as read last tick; a change to a real value is the use fact.
        private float _lastResource = UninitialisedResource;

        /// Reads for proofs and telemetry: what the rig is driving right now. No rules, only copies.
        public float MusicGain => _musicSource != null ? _musicSource.volume : 0f;
        public float StreamGain => _stream != null ? _stream.Gain : 0f;
        public float ShakeGain => _shake != null ? _shake.Gain : 0f;
        public float CurrentFov => _fov != null ? _fov.Current : 0f;
        public int StepCount => _stepsPlayed;

        private void Awake()
        {
            _musicSource = AddSource(_musicClip, loop: true);
            _streamSource = AddSource(_streamClip, loop: true);
            _stepSource = AddSource(null, loop: false);
            _victorySource = AddSource(null, loop: false);
            _defeatSource = AddSource(null, loop: false);
        }

        private void OnDisable()
        {
            // The rig lives under the persistent root, so its tweens and sources stop when the root leaves.
            _musicFade.Stop();
            if (_musicSource != null)
                _musicSource.Stop();
            if (_streamSource != null)
                _streamSource.Stop();
            if (_noise != null)
                _noise.AmplitudeGain = 0f;
        }

        /// The session hands in the player the shells tick and the spawned player shell. The rig wires its
        /// four logic parts to the player and to the clone's camera, and builds the burst pool. Null camera
        /// and null prefab are legal: every write is guarded.
        public void Construct(Player player, PlayerShell shell)
        {
            _player = player;
            _playerRoot = shell != null ? shell.transform : null;
            _lastResource = UninitialisedResource;
            _stepsPlayed = 0;

            _rhythm = new FootstepRhythm(player, _stepLength, OnStep);
            _fov = new FovRamp(player, _fovBySpeed, _fovSmoothingPerSecond, ApplyFov);
            _shake = new CameraShake(ApplyShake);

            SetCamera(shell != null ? shell.GetComponentInChildren<CinemachineCamera>() : null);
            BuildVfxPool();
        }

        /// The camera the rig writes. The noise component is Cinemachine's own shake channel: added once,
        /// with a profile built from the authored amplitudes. The ramp starts at the live lens, so wiring
        /// the rig is not a fov jump. Null is legal.
        public void SetCamera(CinemachineCamera camera)
        {
            _camera = camera;

            if (_camera == null)
            {
                _noise = null;
                return;
            }

            _noise = _camera.GetComponent<CinemachineBasicMultiChannelPerlin>();
            if (_noise == null)
            {
                _noise = _camera.gameObject.AddComponent<CinemachineBasicMultiChannelPerlin>();
                _noise.NoiseProfile = BuildNoiseProfile();
            }
            _noise.AmplitudeGain = 0f;

            _fov.SetCurrent(_camera.Lens.FieldOfView);
        }

        /// The music fade-in, called by the session at the start of a gameplay session.
        public void PlayMusic()
        {
            if (_musicSource == null || _musicSource.clip == null)
                return;


            _musicFade.Stop();
            _musicSource.volume = 0f;
            _musicSource.Play();
            _musicFade = Tween.Custom(0f, _musicGain, _musicFadeIn, v => _musicSource.volume = v, Ease.Linear);
        }

        /// The music fade-out, called by the session at its dispose: the gain runs to 0 and only then the
        /// source stops, so a restart or an exit never cuts.
        public void StopMusic()
        {
            if (_musicSource == null)
                return;

            _musicFade.Stop();
            _musicFade = Tween.Custom(_musicSource.volume, 0f, _musicFadeOut,
                v =>
                {
                    _musicSource.volume = v;
                    if (v <= 0f)
                        _musicSource.Stop();
                },
                Ease.Linear);
        }

        /// The stream door: gain to 1 and the decay restarted. Repeated uses keep the gain full, the last
        /// one fades to silence.
        public void ExtinguisherUse()
        {
            _stream?.Use();
        }

        /// Camera shake: the offset runs inside Cinemachine's noise channel, decaying to 0 over duration.
        public void Shake(float strength, float duration)
        {
            _shake?.Shake(strength, duration);
        }

        /// The fov door for an outside fact. With an authored speed curve the curve owns the target; with an
        /// empty curve the door owns it.
        public void SetTargetFov(float fov)
        {
            _fov?.SetTargetFov(fov);
        }

        public void PlayVictory()
        {
            PlayOneShot(_victorySource, _victoryClip, _resultVolume);
        }

        public void PlayDefeat()
        {
            PlayOneShot(_defeatSource, _defeatClip, _resultVolume);
        }

        /// The one call the composition root makes at the Result transition: the grade is the fact the root
        /// reads, the cosmetic choice is the shell's, the same reading the result window uses — F is defeat,
        /// any band from C up is victory (D-059). No rule is computed here.
        public void PlayResult(ScoreGrade grade)
        {
            if (grade == ScoreGrade.F)
                PlayDefeat();
            else
                PlayVictory();
        }

        public void UpdateLogic(float time, float deltaTime)
        {
            if (_player == null)
                return;

            // Only the facts the tick can deliver are ticked: the use poll, the step rhythm, the fov chase.
            // The gains that must keep flowing while the tick is gated (the stream, the shake) are written
            // by their own tween callbacks, not here.
            DetectExtinguisherUseInHandHand();
            _rhythm.UpdateLogic(deltaTime);
            _fov.UpdateLogic(deltaTime);
        }

        private void ApplyShake(float gain)
        {
            if (_noise == null)
                return;

            _noise.AmplitudeGain = gain;
        }

        private void DetectExtinguisherUseInHandHand()
        {
            IHoldable leftSlot = _player.ItemsHandler.LeftHand.Slot;
            IHoldable rightSlot = _player.ItemsHandler.RightHand.Slot;

            if (leftSlot is not ExtinguisherItem item)
            {
                _lastResource = UninitialisedResource;
                return;
            }

            // A use is the resource changing to a real value: the first use initialises the resource inside
            // the same call, so the init and the decrease are one fact. The item fires no event, so this
            // poll is the fact's only delivery.
            float resource = item.CurrentResource;

            if (resource > UninitialisedResource && resource != _lastResource)
                ExtinguisherUse();

            _lastResource = resource;
        }

        private void ApplyStreamGain(float gain)
        {
            if (_streamSource == null || _streamSource.clip == null)
                return;

            Debug.Log(gain);
            if (gain > 0f)
            {
                _streamSource.volume = gain;
                if (_streamSource.isPlaying == false)
                    _streamSource.Play();
            }
            else if (_streamSource.isPlaying)
            {
                // The gain is already 0 when the stream runs out, so the stop is not a cut.
                _streamSource.Stop();
            }
        }

        private void ApplyFov(float fov)
        {
            if (_camera == null)
                return;

            _camera.Lens.FieldOfView = fov;
        }

        private void OnStep()
        {
            if (_stepSource != null && _stepClips != null && _stepClips.Length > 0)
            {
                _stepSource.volume = _stepVolume;
                _stepSource.clip = _stepClips[UnityEngine.Random.Range(0, _stepClips.Length)];
                _stepSource.Play();
            }

            SpawnStepVfx();
            _stepsPlayed++;
        }

        private void SpawnStepVfx()
        {
            if (_vfxPool == null || _playerRoot == null)
                return;

            ParticleSystem burst = _vfxPool[_vfxCursor];
            _vfxCursor = (_vfxCursor + 1) % _vfxPool.Length;

            if (burst == null)
                return;

            burst.transform.position = _playerRoot.position + _stepVfxOffset;
            burst.gameObject.SetActive(true);
            burst.Play();
        }

        private void BuildVfxPool()
        {
            _vfxPool = null;
            _vfxCursor = 0;

            if (_stepVfxPrefab == null)
                return;

            _vfxPool = new ParticleSystem[_stepVfxPoolSize];

            for (int i = 0; i < _vfxPool.Length; i++)
            {
                ParticleSystem instance = Instantiate(_stepVfxPrefab, transform);
                instance.Stop();
                instance.gameObject.SetActive(false);
                _vfxPool[i] = instance;
            }
        }

        private NoiseSettings BuildNoiseProfile()
        {
            var profile = ScriptableObject.CreateInstance<NoiseSettings>();

            var channel = new NoiseSettings.NoiseParams
            {
                Frequency = _shakeFrequency,
                Amplitude = _shakePositionAmplitude,
                Constant = true
            };

            // A position-only profile: the shake is an offset of the camera, the rotation stays authored
            // by the player's own look.
            profile.PositionNoise = new[]
            {
                new NoiseSettings.TransformNoiseParams { X = channel, Y = channel, Z = channel }
            };
            profile.OrientationNoise = new NoiseSettings.TransformNoiseParams[0];

            return profile;
        }

        private static void PlayOneShot(AudioSource source, AudioClip clip, float volume)
        {
            if (source == null || clip == null)
                return;

            source.PlayOneShot(clip, volume);
        }

        private AudioSource AddSource(AudioClip clip, bool loop)
        {
            AudioSource source = gameObject.AddComponent<AudioSource>();
            source.clip = clip;
            source.loop = loop;
            source.playOnAwake = false;
            source.spatialBlend = 0f;   // no 3D spatialisation: the web budget (D-007)
            source.outputAudioMixerGroup = null;   // direct Unity output
            source.volume = 0f;
            return source;
        }
    }
}
