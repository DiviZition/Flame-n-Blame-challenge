namespace Flame_n_Blame_Challenge.Domain
{
    /// The grade the run's score falls in, from a loss to an ideal win (D-059). One enum, no numbers:
    /// the bands are cut by `RunScoring` from the two authored ends, and the result window shows the letter.
    public enum ScoreGrade
    {
        F, // Loss: below MinScore
        C, // Win, the lowest band
        B, // Win, the middle band
        A, // Win, the highest band
        S  // Ideal win: at or above IdealScore
    }
}
