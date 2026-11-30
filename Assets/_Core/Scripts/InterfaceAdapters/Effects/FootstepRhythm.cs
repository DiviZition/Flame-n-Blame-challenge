using Flame_n_Blame_Challenge.Domain;
using System;
using UnityEngine;

namespace Flame_n_Blame_Challenge.Adapters
{
    /// Steps as travelled distance: the only facts the rhythm reads are the player's own velocity and the
    /// grounded flag, so no player script knows a footstep exists. Grounded, `Velocity * dt` accumulates;
    /// every authored step-length fires one step. The cadence scales with speed for free — faster travel
    /// eats the accumulator faster, no speed lookup, no timer. Airborne, nothing accumulates: no steps in
    /// flight, no step on a landing tick that never travelled.
    public class FootstepRhythm
    {
        private const float StepLengthFloor = 0.01f;

        private readonly Player _player;
        private readonly float _stepLength;
        private readonly Action _onStep;

        private float _travelled;

        public FootstepRhythm(Player player, float stepLength, Action onStep)
        {
            _player = player;
            _stepLength = Mathf.Max(stepLength, StepLengthFloor);
            _onStep = onStep;
        }

        public void UpdateLogic(float deltaTime)
        {
            if (_player.Movement.IsGrounded == false)
                return;

            _travelled += GetHorizontalVelocity().magnitude * deltaTime;

            // The remainder stays in phase, so the next step counts the distance actually travelled, not
            // a clock. One step per tick is all sane speeds can ask for.
            if (_travelled >= _stepLength)
            {
                _travelled -= _stepLength;
                _onStep();
            }
        }

        private Vector2 GetHorizontalVelocity() => new Vector2(_player.Velocity.x, _player.Velocity.z);
    }
}
