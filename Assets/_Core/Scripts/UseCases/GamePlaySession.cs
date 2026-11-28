using Flame_n_Blame_Challenge.Adapters;
using Flame_n_Blame_Challenge.Domain;
using System;
using System.Collections.Generic;

namespace Flame_n_Blame_Challenge.UseCases
{
    /// Owns the lifetime of everything that exists only during an active session, and does the
    /// registering - the domain never registers itself (ARCHITECTURE §2, §4).
    public class GamePlaySession : IDisposable
    {
        private readonly IGameSettings _gameSettings;
        private readonly IPushPresets _pushPresets;
        private readonly IResourceSpawner _resourceSpawner;
        private readonly IPlayerInput _inputs;
        private readonly Updater _globalUpdater;

        private Updater _ownUpdater;
        private bool _gameStarted;
        private RunOutcome _runOutcome;

        /// The end-of-run fact, surfaced for the composition root to drive the flow from (D-053, D-059). The root
        /// holds no rule: it reads the fact, it does not compute the score.
        public bool RunEnded => _runOutcome != null && _runOutcome.Ended;
        public RunGrade RunGrade => _runOutcome.Grade;

        public GamePlaySession(Updater updater, IPlayerInput inputs, IGameSettings gameSettings,
            IPushPresets pushPresets, IResourceSpawner resourceSpawner)
        {
            _globalUpdater = updater;
            _inputs = inputs;
            _gameSettings = gameSettings;
            _pushPresets = pushPresets;
            _resourceSpawner = resourceSpawner;
        }

        public void StartGamePlay()
        {
            _ownUpdater = new Updater();
            _gameStarted = true;

            var player = new Player(_inputs, _gameSettings.Physics, _gameSettings.Control, _pushPresets);

            var playerMotor = _resourceSpawner.SpawnPlayer();
            playerMotor.Construct(player);

            // Registration order IS the execution order contract (D-013). `PlayerInputMain` is ticked by the
            // composition root ahead of this list, so the order stays input -> player -> motor -> burn.
            _ownUpdater.RegisterUpdatable(player);
            _ownUpdater.RegisterUpdatable(playerMotor);

            var burnSystem = new BurnSystem(_resourceSpawner);
            _ownUpdater.RegisterUpdatable(burnSystem);

            // Registration order IS the execution order (D-013): the outcome reads the burnables the bodies **just
            // ticked**, so it comes after `BurnSystem`. It is the fact the flow is driven from (D-059).
            _runOutcome = new RunOutcome(burnSystem.Burnables, _gameSettings.Score);
            _ownUpdater.RegisterUpdatable(_runOutcome);

            _globalUpdater.RegisterUpdatable(_ownUpdater);
        }

        public void Dispose()
        {
            if (_gameStarted == false)
                return;

            _globalUpdater.RemoveUpdatable(_ownUpdater);
            _ownUpdater.Clear();
        }
    }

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
