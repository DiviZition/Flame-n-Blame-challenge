using Flame_n_Blame_Challenge.Adapters;
using System.Collections.Generic;

namespace Flame_n_Blame_Challenge.Domain
{
    // TODO: better resource control over the shells and particles.
    public class BurnSystem : IUpdatable
    {
        private SmokePuffPool _puffPool;
        private Updater _updater;
        private BurnableObject[] _burnables;

        /// The props the system owns, in tick order, read by `RunOutcome` (D-059). The burn bodies are the only
        /// writers of the state the outcome counts, so the list is handed out as reads.
        public IReadOnlyList<IBurnable> Burnables => _burnables;

        public BurnSystem(IResourceSpawner resourceSpawner)
        {
            var fireSpread = new FireSpreadSystem();
            _updater = new Updater();
            _puffPool = resourceSpawner.SpawnPuffPool();

            if (_puffPool != null)
                _puffPool.Construct();

            var burnShells = UnityEngine.Object.FindObjectsByType<BurnableShell>();
            _burnables = new BurnableObject[burnShells.Length];

            for (int i = 0; i < burnShells.Length; i++)
            {
                _burnables[i] = new BurnableObject(burnShells[i].Preset, burnShells[i].transform.position);
                burnShells[i].Construct(_burnables[i], _puffPool);

                fireSpread.Add(_burnables[i], burnShells[i]);
            }

            // Registration order IS the execution-order contract (D-013), inside the burn system too: the
            // spread writes heat through the shell's stream door, the body ticks the burn, the shell copies
            // what the body decided this tick. Spread last, as it was, meant the shell copied a frame-old
            // body.
            _updater.RegisterUpdatable(fireSpread);

            for (int i = 0; i < _burnables.Length; i++)
            {
                _updater.RegisterUpdatable(_burnables[i]);
                _updater.RegisterUpdatable(burnShells[i]);
            }
        }

        public void UpdateLogic(float time, float deltaTime) => _updater.UpdateLogic(time, deltaTime);
    }
}
