using PrimeTween;
using System;
using UnityEngine;

namespace Flame_n_Blame_Challenge.Adapters
{
    /// The shake as one decaying amplitude, applied through Cinemachine's own noise channel (the camera's
    /// Correction channel), so no transform is written by us and the layout never fights the camera rig
    /// (D-012). The gain runs from strength to 0 by a tween; the offset decays with the gain. The gain is
    /// pushed from the tween callback, not from a tick: the decay keeps running while the session tick is
    /// gated (pause, result), so the camera never freezes at a half shake.
    public class CameraShake
    {
        private const float DurationFloor = 0.01f;

        private readonly Action<float> _onGain;
        private Tween _decay;

        public float Gain { get; private set; }

        public CameraShake(Action<float> onGain)
        {
            _onGain = onGain;
        }

        /// The door: a fresh shake replaces the live decay, and the gain runs from strength to 0 over the
        /// duration.
        public void Shake(float strength, float duration)
        {
            _decay.Stop();
            Gain = strength;
            _decay = Tween.Custom(strength, 0f, Mathf.Max(duration, DurationFloor), v =>
            {
                Gain = v;
                _onGain(v);
            }, Ease.Linear);

            // The gain lands at strength on the door, not a frame later.
            _onGain(Gain);
        }
    }
}
