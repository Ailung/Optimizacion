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
    /// Gemas de XP (al morir un enemigo) y curaciones (al romper un destructible).
    /// Dentro del radio de recolección vuelan hacia el jugador. Todo sale de pools; si se llega
    /// al tope, la experiencia se entrega directamente para no perderla ni crear más objetos.
    /// </summary>
    public sealed class PickupSystem : IUpdatable
    {
        private const float CollectDistance = 0.8f;

        private sealed class Pickup
        {
            public GameObject View;
            public Transform Transform;
            public ObjectPool<Pickup> Pool;
            public Vector3 Position;
            public int Experience;
            public bool Heal;
            public bool Magnetized;
        }

        private readonly List<Pickup> _active;
        private readonly ObjectPool<Pickup> _gems;
        private readonly ObjectPool<Pickup> _heals;
        private readonly IPlayerTarget _player;
        private readonly PlayerStats _stats;
        private readonly IExperienceSink _experience;
        private readonly ProgressionConfig _config;
        private readonly IEventBus _events;

        public PickupSystem(ProgressionConfig config, IPlayerTarget player, PlayerStats stats, IExperienceSink experience,
            IEventBus events, IUpdateScheduler scheduler, Transform poolRoot)
        {
            _config = config;
            _player = player;
            _stats = stats;
            _experience = experience;
            _events = events;
            _active = new List<Pickup>(config.maxPickups);
            _gems = CreatePool(config.experienceGemPrefab, poolRoot, config.maxPickups);
            _heals = CreatePool(config.healPickupPrefab, poolRoot, 16);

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
                    Collect(pickup);
                    var last = _active.Count - 1;
                    _active[i] = _active[last];
                    _active.RemoveAt(last);
                    continue;
                }

                pickup.Position = Vector3.MoveTowards(pickup.Position, target, step);
                pickup.Transform.position = pickup.Position;
            }
        }

        private void Collect(Pickup pickup)
        {
            if (pickup.Heal)
                _player.Heal(_config.healAmount);
            else
                _experience.AddExperience(pickup.Experience);
            _events.Publish(new PickupCollected { Position = pickup.Position, Heal = pickup.Heal });
            pickup.Pool.Release(pickup);
        }

        private void OnEnemyKilled(EnemyKilled killed)
        {
            if (!Drop(_gems, killed.Position, killed.Experience, false))
                _experience.AddExperience(killed.Experience);
        }

        private void OnDestructibleBroken(DestructibleBroken broken)
        {
            if (!Drop(_heals, broken.Position, 0, true))
                _player.Heal(_config.healAmount);
        }

        private bool Drop(ObjectPool<Pickup> pool, Vector3 position, int experience, bool heal)
        {
            var pickup = pool?.Get();
            if (pickup == null)
                return false;

            pickup.Pool = pool;
            pickup.Position = position + Vector3.up * 0.4f;
            pickup.Experience = experience;
            pickup.Heal = heal;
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
