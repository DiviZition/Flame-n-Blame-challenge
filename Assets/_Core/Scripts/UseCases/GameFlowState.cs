namespace Flame_n_Blame_Challenge.UseCases
{
    /// The states the launch flow has: the briefing window, live play, the ESC pause, and the run's result (D-059).
    public enum GameFlowState
    {
        Briefing,
        Playing,
        Paused,
        Result
    }
}
