using PrimeTween;
using System;
using UnityEngine;

namespace Flame_n_Blame_Challenge.Adapters
{
    /// The stream sound as one number: a use sets the gain to 1, the gain runs down to 0 at the authored
    /// rate. The decay **is** a tween (D-004), so a new use replaces the live fade and a spray chain stays
    /// at full gain, and the last spray runs to silence — never a cut. The rig copies the number into the
    /// AudioSource every tick, so the gain is continuous: the class drives, the shell writes (D-012).
    /// No Unity object is known here.
    public class ExtinguisherStream
    {
        private const float DecayFloor = 0.001f;

        private readonly float _decayPerSecond;
        private readonly Action<float> _onGain;
        private Tween _decay;

        public float Gain { get; private set; }

        public ExtinguisherStream(float decayPerSecond, Action<float> onGain)
        {
            _decayPerSecond = Mathf.Max(decayPerSecond, DecayFloor);
            _onGain = onGain;
        }

        /// The door a use fires through: gain to 1 at once, the fade restarted from 1 over 1/rate seconds.
        /// The gain is pushed from the tween callback, not from a tick: the fade keeps running while the
        /// session tick is gated (pause, result), so the stream never freezes at a half gain.
        public void Use()
        {
            _decay.Stop();
            Gain = 1f;
            _decay = Tween.Custom(1f, 0f, 1f / _decayPerSecond, v =>
            {
                Gain = v;
                _onGain(v);
            }, Ease.Linear);

            // The gain lands at 1 on the use, not a frame later.
            _onGain(Gain);
        }
    }
}
