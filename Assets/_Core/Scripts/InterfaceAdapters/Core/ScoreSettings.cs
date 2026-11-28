using UnityEngine;

namespace Flame_n_Blame_Challenge.Adapters
{
    /// The score scale, authored here and copied into the run-outcome rule through `IScoreSettings` (D-012):
    /// defaults are field initializers, so a fresh asset is playable, and the order is the order a designer
    /// tunes them in. The grade rule lives in `RunScoring` (Domain) - this file owns only the two ends of
    /// the scale. Unity's own attributes only, so nothing extra enters the WebGL build (D-007).
    [CreateAssetMenu(fileName = "Score Settings", menuName = "Configs/Score Settings", order = 97)]
    public class ScoreSettings : ScriptableObject, IScoreSettings
    {
        [field: Tooltip("Points a run must keep to be a win. The score is the value of every prop that did not "
            + "burn out, so it starts at the maximum and only falls: below this floor the run grades F (D-059)."),
            SerializeField]
        public float MinScorePercentThreashold { get; private set; } = 1000f;

        [field: Tooltip("Points of an ideal run - every prop saved. At or above it the grade is S; C, B, A divide "
            + "the distance from MinScore to IdealScore into three equal bands, linearly, so the band denominator is "
            + "authored, never a live value (D-059, G-023)."), SerializeField]
        public float IdealScorePercentThreashold { get; private set; } = 1400f;
    }
}
