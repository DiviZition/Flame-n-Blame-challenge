using Flame_n_Blame_Challenge.Adapters;
using Flame_n_Blame_Challenge.Domain;
using System;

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
        private readonly EffectsRig _effects;

        private Updater _ownUpdater;
        private bool _gameStarted;
        public RunState State { get; private set; }

        /// The end-of-run fact, surfaced for the composition root to drive the flow from (D-053, D-059). The root
        /// holds no rule: it reads the fact, it does not compute the score.

        public GamePlaySession(Updater updater, IPlayerInput inputs, IGameSettings gameSettings,
            IPushPresets pushPresets, IResourceSpawner resourceSpawner, EffectsRig effects)
        {
            _globalUpdater = updater;
            _inputs = inputs;
            _gameSettings = gameSettings;
            _pushPresets = pushPresets;
            _resourceSpawner = resourceSpawner;
            _effects = effects;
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

            // The effects read the player the shells just ticked, so the rig runs after them (D-013).
            if (_effects != null)
            {
                _effects.Construct(player, playerMotor);
                _effects.PlayMusic();
                _ownUpdater.RegisterUpdatable(_effects);
            }

            var burnSystem = new BurnSystem(_resourceSpawner);
            _ownUpdater.RegisterUpdatable(burnSystem);

            // Registration order IS the execution order (D-013): the outcome reads the burnables the bodies **just
            // ticked**, so it comes after `BurnSystem`. It is the fact the flow is driven from (D-059).
            State = new RunState(burnSystem.Burnables, _gameSettings.Score);
            _ownUpdater.RegisterUpdatable(State);

            _globalUpdater.RegisterUpdatable(_ownUpdater);
        }

        public void Dispose()
        {
            if (_gameStarted == false)
                return;

            // The music fades to 0 and stops only after the fade: a restart or an exit never cuts.
            _effects?.StopMusic();

            _globalUpdater.RemoveUpdatable(_ownUpdater);
            _ownUpdater.Clear();
        }
    }
}
