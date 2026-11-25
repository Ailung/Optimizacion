using System.Collections.Generic;
using Opti.Core.Events;
using Opti.Core.Loop;
using Opti.Core.Pooling;
using Opti.Game.Config;
using Opti.Game.Events;
using Opti.Game.Player;
using UnityEngine;

namespace Opti.Game.Progression
{
    /// <summary>
    /// Gemas de XP (al morir un enemigo) y lo que sueltan los barriles: curación, imán o escudo,
    /// sorteado con <see cref="LootTable"/> según la suerte del jugador. Dentro del radio de recolección
    /// vuelan hacia el jugador. Todo sale de pools; si se llega al tope, el efecto se aplica directo
    /// para no perderlo ni crear más objetos.
    /// </summary>
    public sealed class PickupSystem : IUpdatable
    {
        private const float CollectDistance = 0.8f;
        private const int HealPoolSize = 16;
        private const int PowerUpPoolSize = 8;

        private sealed class Pickup
        {
            public GameObject View;
            public Transform Transform;
            public ObjectPool<Pickup> Pool;
            public Vector3 Position;
            public PickupKind Kind;
            public int Experience;
            public bool Magnetized;
        }

        private readonly List<Pickup> _active;
        private readonly ObjectPool<Pickup> _gems;
        private readonly ObjectPool<Pickup> _heals;
        private readonly ObjectPool<Pickup> _magnets;
        private readonly ObjectPool<Pickup> _shields;
        private readonly IPlayerTarget _player;
        private readonly PlayerStats _stats;
        private readonly IExperienceSink _experience;
        private readonly ProgressionConfig _config;
        private readonly LootConfig _loot;
        private readonly IEventBus _events;

        public PickupSystem(ProgressionConfig config, LootConfig loot, IPlayerTarget player, PlayerStats stats,
            IExperienceSink experience, IEventBus events, IUpdateScheduler scheduler, Transform poolRoot)
        {
            _config = config;
            _loot = loot;
            _player = player;
            _stats = stats;
            _experience = experience;
            _events = events;
            // Capacidad para todos los pools juntos: así Add nunca realoca la lista en gameplay.
            _active = new List<Pickup>(config.maxPickups + HealPoolSize + PowerUpPoolSize * 2);
            _gems = CreatePool(config.experienceGemPrefab, poolRoot, config.maxPickups);
            _heals = CreatePool(config.healPickupPrefab, poolRoot, HealPoolSize);
            _magnets = CreatePool(loot != null ? loot.magnetPickupPrefab : null, poolRoot, PowerUpPoolSize);
            _shields = CreatePool(loot != null ? loot.shieldPickupPrefab : null, poolRoot, PowerUpPoolSize);

            events.Subscribe<EnemyKilled>(OnEnemyKilled);
            events.Subscribe<DestructibleBroken>(OnDestructibleBroken);
            scheduler.Register(this, UpdateRegistration.EveryFrame(UpdateOrder.Pickups));
        }

        public void Tick(float deltaTime)
        {
            var target = _player.Position + Vector3.up * 0.5f;
            var magnetSqr = _stats.PickupRadius * _stats.PickupRadius;
            var step = _config.magnetSpeed * deltaTime;

            for (var i = _active.Count - 1; i >= 0; i--)
            {
                var pickup = _active[i];
                var offset = target - pickup.Position;
                var distanceSqr = offset.sqrMagnitude;

                if (!pickup.Magnetized && distanceSqr <= magnetSqr)
                    pickup.Magnetized = true;
                if (!pickup.Magnetized)
                    continue;

                if (distanceSqr <= CollectDistance * CollectDistance)
                {
                    // Swap-remove antes de aplicar el efecto: el imán recorre _active y no debe ver este pickup.
                    var last = _active.Count - 1;
                    _active[i] = _active[last];
                    _active.RemoveAt(last);
                    Collect(pickup);
                    continue;
                }

                pickup.Position = Vector3.MoveTowards(pickup.Position, target, step);
                pickup.Transform.position = pickup.Position;
            }
        }

        private void Collect(Pickup pickup)
        {
            Apply(pickup.Kind, pickup.Experience);
            _events.Publish(new PickupCollected
            {
                Position = pickup.Position,
                Kind = pickup.Kind,
                Heal = pickup.Kind == PickupKind.Heal
            });
            pickup.Pool.Release(pickup);
        }

        private void Apply(PickupKind kind, int experience)
        {
            switch (kind)
            {
                case PickupKind.Experience: _experience.AddExperience(experience); break;
                case PickupKind.Heal: _player.Heal(_config.healAmount); break;
                case PickupKind.Magnet: MagnetizeAllGems(); break;
                case PickupKind.Shield: _player.GrantShield(_loot.shieldDuration); break;
            }
        }

        /// <summary>Imán: todas las gemas de XP del mapa empiezan a volar hacia el jugador.</summary>
        private void MagnetizeAllGems()
        {
            for (var i = 0; i < _active.Count; i++)
            {
                if (_active[i].Kind == PickupKind.Experience)
                    _active[i].Magnetized = true;
            }
        }

        private void OnEnemyKilled(EnemyKilled killed)
        {
            if (!Drop(_gems, killed.Position, PickupKind.Experience, killed.Experience))
                _experience.AddExperience(killed.Experience);
        }

        private void OnDestructibleBroken(DestructibleBroken broken)
        {
            if (_loot == null)
                return;

            var kind = LootTable.Roll(_loot, _stats.Luck, Random.value);
            if (kind == PickupKind.None)
                return;

            if (!Drop(PoolFor(kind), broken.Position, kind, 0))
                Apply(kind, 0);
        }

        private ObjectPool<Pickup> PoolFor(PickupKind kind)
        {
            switch (kind)
            {
                case PickupKind.Heal: return _heals;
                case PickupKind.Magnet: return _magnets;
                case PickupKind.Shield: return _shields;
                default: return _gems;
            }
        }

        private bool Drop(ObjectPool<Pickup> pool, Vector3 position, PickupKind kind, int experience)
        {
            var pickup = pool?.Get();
            if (pickup == null)
                return false;

            pickup.Pool = pool;
            pickup.Position = position + Vector3.up * 0.4f;
            pickup.Kind = kind;
            pickup.Experience = experience;
            pickup.Magnetized = false;
            pickup.Transform.position = pickup.Position;
            _active.Add(pickup);
            return true;
        }

        private static ObjectPool<Pickup> CreatePool(GameObject prefab, Transform root, int size)
        {
            if (prefab == null)
                return null;

            var pool = new ObjectPool<Pickup>(
                () =>
                {
                    var view = Object.Instantiate(prefab, root);
                    return new Pickup { View = view, Transform = view.transform };
                },
                p => p.View.SetActive(true),
                p => p.View.SetActive(false),
                size,
                size);
            pool.Prewarm(size / 2);
            return pool;
        }
    }
}
