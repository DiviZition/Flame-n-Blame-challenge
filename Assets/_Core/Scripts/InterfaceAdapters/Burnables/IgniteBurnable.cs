using UnityEngine;

namespace Flame_n_Blame_Challenge.Adapters
{
    /// Thin source shell (D-012): a source decides **whether** to fire, and this one fires once, at the load.
    /// `HydrantPush` is the precedent — its fact is a trigger, this one is the load — and what the heat does is
    /// the domain's decision: `AffectIgnitionStrength` integrates the amount, `FireResistance` scales it, the
    /// body's own ramp grows the fire from there (D-045). A shell that evaluated curves, summed heat, decayed it
    /// on a timer or counted pulses would have business rules in it.
    ///
    /// The ordering this shell leans on: `sceneLoaded` fires after the scene's `Awake` calls, so the session has
    /// built the burn system and `BurnableShell.Construct(burnable, pool)` has run **before** `Start()` — the
    /// stream door is live when this fires.
    ///
    /// The sign is the source's, and fire is positive (G-031): the positive contact writes the char front once,
    /// at the ignition, and plays no splash (G-036). No contact point, so the origin stays at the mesh centre.
    public class IgniteBurnable : MonoBehaviour
    {
        [Tooltip("Heat the body is lit with, on the same normalized 0..1 axis the stream uses: "
            + "amount × FireResistance lands on the axis, and above IgnitionThreshold the body ignites and its "
            + "own ramp takes it from there (D-045). Positive, because fire is positive (G-031)."), SerializeField]
        private float _igniteAmount = 1f;

        [Tooltip("The prop's shell. Its stream door is the only way heat reaches the body (D-046)."), SerializeField]
        private BurnableShell _shell;

        private void OnValidate()
        {
            if (_shell == null)
                _shell = this.GetComponent<BurnableShell>();
        }

        private void Start()
        {
            if (_shell == null)
                return;

            _shell.ApplyStream(_igniteAmount, null);
        }
    }
}
