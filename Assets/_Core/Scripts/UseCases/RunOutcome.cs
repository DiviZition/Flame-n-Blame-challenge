using Flame_n_Blame_Challenge.Adapters;
using Flame_n_Blame_Challenge.Domain;
using System.Collections.Generic;

namespace Flame_n_Blame_Challenge.UseCases
{
    /// The end-of-run fact the flow is driven from (D-059): the run is over when no prop on the map is
    /// burning any more, **after** the campaign started. Plain C#, one bool of state, no timer, no scene
    /// knowledge, no UI - the composition root asks the session for this fact, exactly as it asks for the
    /// pause fact (D-053).
    public class RunOutcome : IUpdatable
    {
        private readonly IReadOnlyList<IBurnable> _burnables;
        private readonly IScoreSettings _score;

        private bool _campaignStarted;  // the burning count has been above 0 at least once
        private RunGrade _grade;

        public bool Ended { get; private set; }
        public RunGrade Grade => _grade;

        public RunOutcome(IReadOnlyList<IBurnable> burnables, IScoreSettings score)
        {
            _burnables = burnables;
            _score = score;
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
            _grade = RunScoring.GradeOf(RunScoring.ScoreOf(_burnables), _score);
        }
    }
}
