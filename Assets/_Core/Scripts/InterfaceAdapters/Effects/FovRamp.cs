using Flame_n_Blame_Challenge.Domain;
using System;
using UnityEngine;

namespace Flame_n_Blame_Challenge.Adapters
{
    /// The fov the camera wants and the fov it is at. The target is read from the authored speed→fov curve
    /// every tick, and `SetTargetFov` sets it from an outside fact. The current value chases the target by
    /// exponential smoothing: frame-rate independent, keeps state between ticks, never a jump. An empty
    /// curve means the door owns the target — the curve is the authored mode, the door is the scripted mode.
    public class FovRamp
    {
        private const float SmoothingFloor = 0.001f;

        private readonly Player _player;
        private readonly AnimationCurve _speedToFov;
        private readonly float _smoothingPerSecond;
        private readonly Action<float> _onFov;

        private float _target;

        public float Current { get; private set; }

        public FovRamp(Player player, AnimationCurve speedToFov, float smoothingPerSecond, Action<float> onFov)
        {
            _player = player;
            _speedToFov = speedToFov;
            _smoothingPerSecond = Mathf.Max(smoothingPerSecond, SmoothingFloor);
            _onFov = onFov;
        }

        public void SetTargetFov(float fov) => _target = fov;

        /// Wiring the ramp to a live lens starts it at the camera's own fov, so the first tick is not a
        /// ramp from 0. Only a door-driven ramp follows the start: a speed curve owns its target.
        public void SetCurrent(float fov)
        {
            Current = fov;

            if (_speedToFov == null || _speedToFov.length == 0)
                _target = fov;
        }

        public void UpdateLogic(float deltaTime)
        {
            if (_speedToFov != null && _speedToFov.length > 0)
                _target = _speedToFov.Evaluate(_player.Velocity.magnitude);

            // Exponential approach closes the same gap in the same wall time at any dt, the same rule the
            // dt-driven integration of the domain uses (D-018).
            float approach = 1f - Mathf.Exp(-_smoothingPerSecond * deltaTime);
            Current += (_target - Current) * approach;

            _onFov(Current);
        }
    }
}
