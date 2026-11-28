namespace Flame_n_Blame_Challenge.Adapters
{
    /// The session's authored facade: the three config assets — physics, player control, score — handed to the
    /// domain through their own ports (D-037). A session rule that needs a number joins this port together with
    /// the system that reads it, never before: a field with no reader is dead surface (D-033), and `Score` joined
    /// with `RunOutcome` (D-059).
    public interface IGameSettings
    {
        IPhysicsSettings Physics { get; }
        IControlSettings Control { get; }
        IScoreSettings Score { get; }
    }
}
