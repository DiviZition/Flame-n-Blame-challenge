using Flame_n_Blame_Challenge.Adapters;
using Flame_n_Blame_Challenge.UseCases;
using System;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Flame_n_Blame_Challenge
{
    /// Composition root: the only scene object that knows concrete types exist. No game logic, and
    /// the only Update() in the scene (D-012, D-013). It lives in the boot scene and survives the load
    /// of the gameplay scene, so the session is built after the world is there (D-052).
    /// It is also the pause gate: the tick runs only while the flow says Playing (D-053), and it drives the flow
    /// from the two facts the session reports — the ESC press and the end of the run (D-059).
    public class Bootstrapper : MonoBehaviour
    {
        [Tooltip("Gameplay scene loaded on launch. The session is built when it reports ready."), SerializeField]
        private string _gameplaySceneName;

        [SerializeField] private GameSettings _gameSettingsConfig;
        [SerializeField] private ResourcesProvider _resourcesConfig;
        [SerializeField] private PushPresets _pushPresetsConfig;

        [Tooltip("The launch window, in the boot scene. Constructed with the flow at Start."), SerializeField]
        private GameplayUiShell _ui;

        [Tooltip("The sound & effects rig, a child of the root: the session wires it on every load. No clips "
            + "and no VFX prefab today, every door is null-guarded."), SerializeField]
        private EffectsRig _effects;

        private Updater _gameUpdater;
        private IPlayerInput _inputs;
        private IUpdatable _inputsTick;
        private GameFlow _flow;
        private bool _launchRequested;

        private GamePlaySession _session;

        private void Awake()
        {
            // The root outlives the session scene: a single-mode load destroys the boot scene, and the
            // composition must be alive to build the session and to load the scene again later.
            DontDestroyOnLoad(gameObject);
        }

        private void OnEnable()
        {
            SceneManager.sceneLoaded += OnSceneLoaded;
        }

        private void OnDisable()
        {
            SceneManager.sceneLoaded -= OnSceneLoaded;
        }

        private void Start()
        {
            _inputs = new PlayerInputMain();
            _gameUpdater = new Updater();
            _inputsTick = _inputs as IUpdatable;

            _flow = new GameFlow();
            _flow.StateChanged += OnFlowState;
            _flow.RestartRequested += LaunchGameplay;

            _ui.Construct(_flow);

            LaunchGameplay();
        }

        /// The one load door: a restart is dispose + load again, and the session is rebuilt
        /// on the load, so no restart state is kept here (D-052).
        private void LaunchGameplay()
        {
            _session?.Dispose();
            _session = null;

            // Dispose stages the session's removal, and the stage is flushed only by the tick that owns it.
            // The pause gate can skip that tick, so the flush is done here: a destroyed shell must never be
            // left in the list for the next Playing (G-044).
            _gameUpdater.Flush();

            _launchRequested = true;
            SceneManager.LoadScene(_gameplaySceneName, LoadSceneMode.Single);
        }

        private void OnSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            // The boot scene fires this event too, and any load nobody requested must not build a session.
            if (_launchRequested == false || scene.name != _gameplaySceneName)
                return;

            _launchRequested = false;

            SpawnPoints[] spawnPoints = UnityEngine.Object.FindObjectsByType<SpawnPoints>();
            if (spawnPoints.Length == 0)
                return;

            _session = new GamePlaySession(
                _gameUpdater,
                _inputs,
                _gameSettingsConfig,
                _pushPresetsConfig,
                new ResourceSpawner(_resourcesConfig, spawnPoints[0]),
                _effects);

            _session.StartGamePlay();
        }

        private void Update()
        {
            // Input is ticked every frame, with no state check: the ESC press fact has to stay fresh while
            // the world is frozen (D-053). The session graph is what the pause gate stops.
            _inputsTick.UpdateLogic(Time.time, Time.deltaTime);

            DriveFlowFromPause();

            if (_flow.State == GameFlowState.Playing)
                _gameUpdater.UpdateLogic(Time.time, Time.deltaTime);

            DriveFlowFromOutcome();
        }

        /// ESC is one press fact, and each state answers it with one request (D-053). In Paused the press is the
        /// **exit** request, not resume: WebGL cannot quit the application (D-007), so leaving the menu means back
        /// to Briefing, and the door is the flow's existing load door. Resume stays a button click on the shell —
        /// the root keeps one state check per fact and no rule.
        private void DriveFlowFromPause()
        {
            if (_inputs.PausePressed == false)
                return;

            if (_flow.State == GameFlowState.Playing)
                _flow.RequestPause();
            else if (_flow.State == GameFlowState.Paused)
                _flow.RequestRestart();
        }

        /// The run-outcome drive, in the same shape as the pause drive: one state check, one fact read from the
        /// session, one request (D-053, D-059). It runs **after** the gated tick, so the outcome has already read
        /// the state the burn bodies ticked this frame. The root holds no rule: the score, the grade and the end
        /// of the run all live in the session and the Domain.
        private void DriveFlowFromOutcome()
        {
            if (_flow.State != GameFlowState.Playing)
                return;

            if (_session == null || _session.State.Ended == false)
                return;

            _flow.RequestRunResult(_session.State.Grade);

            // The one call the root makes at the result transition: the grade is the fact it already read,
            // the sound choice lives in the rig. One state check, no rule.
            _effects?.PlayResult(_session.State.Grade);
        }

        private void OnFlowState(GameFlowState state)
        {
            bool playing = state == GameFlowState.Playing;
            Cursor.lockState = playing ? CursorLockMode.Locked : CursorLockMode.None;
            Cursor.visible = !playing;
        }

        private void OnDestroy()
        {
            _session?.Dispose();
            (_inputs as IDisposable)?.Dispose();

            if (_flow != null)
                _flow.StateChanged -= OnFlowState;

            if (_ui != null)
                _ui.Dispose();
        }
    }
}
