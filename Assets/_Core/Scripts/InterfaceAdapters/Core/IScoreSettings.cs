using System.Numerics;

namespace Flame_n_Blame_Challenge.Adapters
{
    /// The two ends of the score scale, authored in `Score Settings.asset` and read by the run-outcome rule
    /// (D-059). `MinScore` is the floor a run must keep to be a win, `IdealScore` the line an ideal run
    /// reaches; the bands between them are cut by `RunScoring` in the Domain, never here, so the port holds
    /// exactly what its reader reads (D-037).
    public interface IScoreSettings
    {
        float MinScorePercentThreashold { get; } // Percents of Points a run must keep to be a win
        float IdealScorePercentThreashold { get; } // Points of an ideal run: every prop saved

        Vector2 ScorePercentRange() => new Vector2(MinScorePercentThreashold, IdealScorePercentThreashold);
    }
}
