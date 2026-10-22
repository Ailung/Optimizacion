using Opti.Core.Events;
using Opti.Core.Loop;
using Opti.Game.Config;
using Opti.Game.Enemies;
using Opti.Game.Events;
using Opti.Game.Player;
using UnityEngine;

namespace Opti.Game.Waves
{
    public interface IRoundClock
    {
        int Round { get; }
        int TotalRounds { get; }
        float TimeLeft { get; }
    }

    /// <summary>
    /// Sistema de waves: N rondas de duración fija. Cada ronda aumenta la cantidad de enemigos,
    /// su vida, su velocidad y la mezcla de tipos según las curvas de WaveConfig, y cada
    /// <c>elite.everyRounds</c> rondas aparece un élite. Superar la última ronda es la victoria.
    /// </summary>
    public sealed class RoundSystem : IUpdatable, IRoundClock
    {
        private readonly WaveConfig _config;
        private readonly IEnemySpawner _spawner;
        private readonly IPlayerTarget _player;
        private readonly IEventBus _events;
        private float _spawnAccumulator;
        private bool _running;

        public RoundSystem(WaveConfig config, IEnemySpawner spawner, IPlayerTarget player, IEventBus events, IUpdateScheduler scheduler)
        {
            _config = config;
            _spawner = spawner;
            _player = player;
            _events = events;

            events.Subscribe<GameStarted>(_ => StartRound(1));
            events.Subscribe<PlayerDied>(_ => _running = false);
            scheduler.Register(this, UpdateRegistration.EveryFrame(UpdateOrder.Waves));
        }

        public int Round { get; private set; }
        public int TotalRounds => _config.roundCount;
        public float TimeLeft { get; private set; }

        /// <summary>0 en la primera ronda, 1 en la última: es el eje X de las curvas de dificultad.</summary>
        private float Progress => _config.roundCount <= 1 ? 1f : (Round - 1f) / (_config.roundCount - 1f);

        public void Tick(float deltaTime)
        {
            if (!_running)
                return;

            TimeLeft -= deltaTime;
            SpawnOverTime(deltaTime);

            if (TimeLeft > 0f)
                return;

            _events.Publish(new RoundEnded { Round = Round });
            if (Round >= _config.roundCount)
            {
                _running = false;
                _events.Publish(new GameEnded { Victory = true });
                return;
            }

            StartRound(Round + 1);
        }

        private void StartRound(int round)
        {
            Round = round;
            TimeLeft = _config.roundDuration;
            _spawnAccumulator = 0f;
            _running = true;

            var elite = _config.elite.everyRounds > 0 && round % _config.elite.everyRounds == 0;
            if (elite)
                SpawnOne(EnemyKind.Melee, true);

            _events.Publish(new RoundStarted { Round = round, Total = _config.roundCount, Duration = _config.roundDuration });
        }

        private void SpawnOverTime(float deltaTime)
        {
            _spawnAccumulator += _config.difficulty.spawnsPerSecond.Evaluate(Progress) * deltaTime;
            while (_spawnAccumulator >= 1f)
            {
                _spawnAccumulator -= 1f;
                if (!SpawnOne(PickKind(), false))
                {
                    _spawnAccumulator = 0f; // Tope de enemigos alcanzado: no se acumula deuda de spawns.
                    return;
                }
            }
        }

        private bool SpawnOne(EnemyKind kind, bool elite)
        {
            var curves = _config.difficulty;
            var progress = Progress;
            return _spawner.Spawn(kind, SpawnPosition(), curves.healthMultiplier.Evaluate(progress),
                curves.speedMultiplier.Evaluate(progress), elite);
        }

        private EnemyKind PickKind()
        {
            var curves = _config.difficulty;
            var progress = Progress;
            var melee = Mathf.Max(0f, curves.meleeWeight.Evaluate(progress));
            var ranged = Mathf.Max(0f, curves.rangedWeight.Evaluate(progress));
            var kamikaze = Mathf.Max(0f, curves.kamikazeWeight.Evaluate(progress));

            var roll = Random.value * (melee + ranged + kamikaze);
            if (roll < melee) return EnemyKind.Melee;
            if (roll < melee + ranged) return EnemyKind.Ranged;
            return EnemyKind.Kamikaze;
        }

        /// <summary>Punto en un anillo alrededor del jugador, fuera de cámara, dentro del mapa.</summary>
        private Vector3 SpawnPosition()
        {
            var angle = Random.value * Mathf.PI * 2f;
            var distance = Random.Range(_config.spawnDistance.x, _config.spawnDistance.y);
            var center = _player.Position;
            var x = Mathf.Clamp(center.x + Mathf.Cos(angle) * distance, -_config.arenaHalfExtents.x, _config.arenaHalfExtents.x);
            var z = Mathf.Clamp(center.z + Mathf.Sin(angle) * distance, -_config.arenaHalfExtents.y, _config.arenaHalfExtents.y);
            return new Vector3(x, center.y, z);
        }
    }
}
