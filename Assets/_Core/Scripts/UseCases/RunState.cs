using Flame_n_Blame_Challenge.Adapters;
using Flame_n_Blame_Challenge.Domain;
using System;
using System.Collections.Generic;

namespace Flame_n_Blame_Challenge.UseCases
{
    /// The end-of-run fact the flow is driven from (D-059): the run is over when no prop on the map is
    /// burning any more, **after** the campaign started. Plain C#, one bool of state, no timer, no scene
    /// knowledge, no UI - the composition root asks the session for this fact, exactly as it asks for the
    /// pause fact (D-053).
    public class RunState : IUpdatable, IDisposable
    {
        private readonly IReadOnlyList<IBurnable> _burnables;
        private readonly IScoreSettings _scoreSettings;

        private bool _campaignStarted;  // the burning count has been above 0 at least once

        public bool Ended { get; private set; }
        public ScoreGrade Grade { get; private set; }

        public event Action<ScoreGrade> OnGameFinished;

        public RunState(IReadOnlyList<IBurnable> burnables, IScoreSettings score)
        {
            _burnables = burnables;
            _scoreSettings = score;
        }

        /// One scan of the list per tick, in the tick directly after the burn bodies ticked (D-013). Why a scan
        /// and not an event: ignition, douse and burn-out are facts about **one** body, and none of them reports
        /// "and that was the last fire on the map" - the end of the run is an aggregate over the whole list, so no
        /// Unity event delivers it (ARCHITECTURE §Reactive first). The scan is the honest mechanism: one bool read
        /// per prop, no allocation, cheaper than the bookkeeping of a registry of burning props would be (D-042).
        public void UpdateLogic(float time, float deltaTime)
        {
            if (Ended)
                return;

            int burning = 0;
            for (int i = 0; i < _burnables.Count; i++)
            {
                if (_burnables[i].IsBurning)
                    burning++;
            }

            if (burning > 0)
            {
                _campaignStarted = true;
                return;
            }

            // Before the first ignition there is nothing to score: a run that has never burned a prop has no
            // outcome, so the briefing window is not read as a defeat (D-059).
            if (_campaignStarted == false)
                return;

            Ended = true;
            Grade = GetFinalScore(_burnables, _scoreSettings);
            OnGameFinished?.Invoke(Grade);
        }

        public ScoreGrade GetFinalScore(IReadOnlyList<IBurnable> burnables, IScoreSettings scoreSettings)
        {
            return DefineGrade(CalculateScorePercent(burnables), scoreSettings);
        }

        private float CalculateScorePercent(IReadOnlyList<IBurnable> burnables)
        {
            float actualScore = 0f;
            float maxScore = 0f;

            for (int i = 0; i < burnables.Count; i++)
            {
                maxScore += burnables[i].ScoreValue;
                if (burnables[i].IsBurnedOut == false)
                    actualScore += burnables[i].ScoreValue;
            }

            return actualScore / maxScore * 100;
        }

        /// The grade of a score: `F` below `MinScore`, `S` at or above `IdealScore`, and `C`, `B`, `A` as three
        /// equal bands cut **linearly** between the two ends. The band denominator is the authored distance
        /// `IdealScore - MinScore`, never a live value, so the degenerate case cannot divide by zero (G-023):
        /// the two checks above already cover `MinScore == IdealScore` (a score is then a win or a loss), so
        /// every score that reaches the division sits inside a band of non-zero width.
        private ScoreGrade DefineGrade(float scorePercent, IScoreSettings settings)
        {
            if (scorePercent < settings.MinScorePercentThreashold)
                return ScoreGrade.F;

            if (scorePercent >= settings.IdealScorePercentThreashold)
                return ScoreGrade.S;

            float step = (settings.IdealScorePercentThreashold - settings.MinScorePercentThreashold) / 3f;

            if (scorePercent < settings.MinScorePercentThreashold + step)
                return ScoreGrade.C;

            if (scorePercent < settings.MinScorePercentThreashold + 2f * step)
                return ScoreGrade.B;

            return ScoreGrade.A;
        }

        public void Dispose()
        {
            throw new NotImplementedException();
        }
    }
}
