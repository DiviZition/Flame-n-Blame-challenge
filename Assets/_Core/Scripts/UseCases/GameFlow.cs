using Flame_n_Blame_Challenge.Domain;
using System;

namespace Flame_n_Blame_Challenge.UseCases
{
    /// Launch, pause, restart and the run's result as rules only: which request is legal in which state, and what
    /// a legal request raises. No Unity types, no timers, no scene knowledge — RestartRequested is the fact the
    /// composition root acts on, and the new load lands on Briefing (D-053).
    public class GameFlow
    {
        public GameFlowState State { get; private set; } = GameFlowState.Briefing;

        /// The grade the run ended with, kept for the result window. It is written by the one legal request
        /// (`RequestResult`), so there is no place it can be set from a stale state (D-059).
        public ScoreGrade Grade { get; private set; }

        public event Action<GameFlowState> StateChanged;
        public event Action RestartRequested;

        /// The only way out of Briefing.
        public void RequestStart()
        {
            if (State != GameFlowState.Briefing)
                return;

            EnterState(GameFlowState.Playing);
        }

        public void RequestPause()
        {
            if (State != GameFlowState.Playing)
                return;

            EnterState(GameFlowState.Paused);
        }

        public void RequestResume()
        {
            if (State != GameFlowState.Paused)
                return;

            EnterState(GameFlowState.Playing);
        }

        /// The run ended: the only legal source is Playing, and the grade comes from the session's fact, not from
        /// here. A request from any other state is a no-op, like every other one (D-053, D-059).
        public void RequestRunResult(ScoreGrade grade)
        {
            if (State != GameFlowState.Playing)
                return;

            Grade = grade;
            EnterState(GameFlowState.Result);
        }

        /// A restart is dispose + load again, so the flow returns to Briefing for the new scene.
        public void RequestRestart()
        {
            if (State == GameFlowState.Briefing)
                return;

            RestartRequested?.Invoke();
            EnterState(GameFlowState.Briefing);
        }

        private void EnterState(GameFlowState next)
        {
            State = next;
            StateChanged?.Invoke(next);
        }
    }
}