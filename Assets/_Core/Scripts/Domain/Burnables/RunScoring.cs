using Flame_n_Blame_Challenge.Adapters;
using System;
using System.Collections.Generic;

namespace Flame_n_Blame_Challenge.Domain
{
    /// The run's score and grade, pure rules over the list the caller hands in (D-059): no `dt`, no timer,
    /// no world query, no session knowledge. The score is the value of every prop that did NOT burn out, so
    /// it starts at the maximum and only falls - a burnt prop is points the player did not get.
    public static class RunScoring
    {
        /// The score of a run: the sum of `ScoreValue` over the props with `!IsBurnedOut`. A plain foreach,
        /// no LINQ: the caller reads it inside the tick, and a LINQ sum allocates every frame (STYLE.md).
        public static float ScoreOf(IReadOnlyList<IBurnable> burnables)
        {
            float score = 0f;

            for (int i = 0; i < burnables.Count; i++)
            {
                if (!burnables[i].IsBurnedOut)
                    score += burnables[i].ScoreValue;
            }

            return score;
        }

        /// The grade of a score: `F` below `MinScore`, `S` at or above `IdealScore`, and `C`, `B`, `A` as three
        /// equal bands cut **linearly** between the two ends. The band denominator is the authored distance
        /// `IdealScore - MinScore`, never a live value, so the degenerate case cannot divide by zero (G-023):
        /// the two checks above already cover `MinScore == IdealScore` (a score is then a win or a loss), so
        /// every score that reaches the division sits inside a band of non-zero width.
        public static RunGrade GradeOf(float score, IScoreSettings settings)
        {
            if (score < settings.MinScore)
                return RunGrade.F;

            if (score >= settings.IdealScore)
                return RunGrade.S;

            float step = (settings.IdealScore - settings.MinScore) / 3f;

            if (score < settings.MinScore + step)
                return RunGrade.C;

            if (score < settings.MinScore + 2f * step)
                return RunGrade.B;

            return RunGrade.A;
        }
    }
}
