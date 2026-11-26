using System.Collections.Generic;
using Opti.Core.Events;
using Opti.Core.Loop;
using Opti.Core.Pooling;
using Opti.Game.Config;
using Opti.Game.Events;
using Opti.Game.Player;
using Opti.Game.Spatial;
using UnityEngine;

namespace Opti.Game.Combat
{
    /// <summary>
    /// Barriles destructibles. El mapa empieza sin barriles: durante la partida aparece uno cada
    /// <c>barrels.spawnInterval</c> segundos en un anillo alrededor del jugador, hasta <c>barrels.maxAlive</c>.
    /// Salen de un pool (sin Instantiate/Destroy en gameplay) y vuelven a él al romperse o si quedan
    /// demasiado lejos. Al romperse publican DestructibleBroken y PickupSystem sortea qué sueltan.
    /// Corre 4 veces por segundo: no necesita más precisión.
    /// </summary>
    public sealed class DestructibleSystem : IUpdatable
    {
        private const float TickInterval = 0.25f;
        private const float GroundProbeHeight = 10f;

        private sealed class Destructible
        {
            public GameObject View;
            public Transform Transform;
            public Vector3 Position;
            public float Health;
        }

        private readonly List<Destructible> _active;
        private readonly ObjectPool<Destructible> _pool;
        private readonly BarrelSettings _settings;
        private readonly WaveConfig _waves;
        private readonly IPlayerTarget _player;
        private readonly IEventBus _events;
        private readonly INavigationField _navigation;
        private readonly float _health;
        private float _spawnTimer;
        private bool _running;

        /// <param name="navigation">Opcional: con campo de navegación los barriles caen siempre en piso alcanzable.</param>
        public DestructibleSystem(LootConfig loot, WaveConfig waves, float health, IPlayerTarget player,
            INavigationField navigation, IEventBus events, IUpdateScheduler scheduler, Transform poolRoot)
        {
            _waves = waves;
            _player = player;
            _navigation = navigation;
            _events = events;
            _health = health;

            var prefab = loot != null ? loot.barrelPrefab : null;
            _settings = loot != null ? loot.barrels : null;
            var size = _settings != null ? Mathf.Max(1, _settings.maxAlive) : 1;
            _active = new List<Destructible>(size);
            if (prefab == null)
                return; // Sin LootConfig o sin prefab no hay barriles: Hit no encuentra nada.

            _pool = new ObjectPool<Destructible>(
                () =>
                {
                    var view = Object.Instantiate(prefab, poolRoot);
                    return new Destructible { View = view, Transform = view.transform };
                },
                d => d.View.SetActive(true),
                d => d.View.SetActive(false),
                size,
                size);
            _pool.Prewarm(size);

            events.Subscribe<GameStarted>(OnGameStarted);
            events.Subscribe<PlayerDied>(OnStopped);
            events.Subscribe<GameEnded>(OnStopped);
            scheduler.Register(this, UpdateRegistration.Every(TickInterval, UpdateOrder.Waves));
        }

        public void Tick(float deltaTime)
        {
            if (!_running)
                return;

            DespawnFar();

            _spawnTimer -= deltaTime;
            if (_spawnTimer > 0f)
                return;

            _spawnTimer = Mathf.Max(TickInterval, _settings.spawnInterval);
            if (_active.Count < _settings.maxAlive)
                Spawn();
        }

        public int Hit(Vector3 center, float radius, float damage, Vector3 forward, float minDot)
        {
            var hits = 0;
            for (var i = _active.Count - 1; i >= 0; i--)
            {
                var item = _active[i];
                var offset = item.Position - center;
                offset.y = 0f;
                if (offset.sqrMagnitude > radius * radius)
                    continue;
                if (minDot > -1f && offset.sqrMagnitude > 0.0001f && Vector3.Dot(offset.normalized, forward) < minDot)
                    continue;

                hits++;
                item.Health -= damage;
                if (item.Health > 0f)
                    continue;

                RemoveAt(i);
                _events.Publish(new DestructibleBroken { Position = item.Position });
            }
            return hits;
        }

        private void Spawn()
        {
            var item = _pool.Get();
            if (item == null)
                return;

            var position = SpawnRing.Sample(_player.Position, _settings.spawnDistance, _waves.arenaHalfExtents);
            // Con campo de navegación, nunca arriba de una columna, adentro de una baranda o en un rincón aislado.
            if (_navigation != null)
                position = _navigation.NearestWalkable(position);
            else
                position.y = SampleGround(position);
            item.Position = position;
            item.Health = _health;
            item.Transform.position = position;
            _active.Add(item);
        }

        private void DespawnFar()
        {
            var limit = _settings.despawnDistance;
            if (limit <= 0f)
                return;

            var center = _player.Position;
            var limitSqr = limit * limit;
            for (var i = _active.Count - 1; i >= 0; i--)
            {
                var offset = _active[i].Position - center;
                offset.y = 0f;
                if (offset.sqrMagnitude > limitSqr)
                    RemoveAt(i);
            }
        }

        /// <summary>Swap-remove y devolución al pool.</summary>
        private void RemoveAt(int index)
        {
            var item = _active[index];
            var last = _active.Count - 1;
            _active[index] = _active[last];
            _active.RemoveAt(last);
            _pool.Release(item);
        }

        private void OnGameStarted(GameStarted e)
        {
            _running = true;
            _spawnTimer = _settings.spawnInterval;
        }

        private void OnStopped(PlayerDied e) => _running = false;

        private void OnStopped(GameEnded e) => _running = false;

        private static float SampleGround(Vector3 position)
        {
            var origin = new Vector3(position.x, GroundProbeHeight, position.z);
            return Physics.Raycast(origin, Vector3.down, out var hit, GroundProbeHeight * 2f,
                Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)
                ? hit.point.y
                : 0f;
        }
    }
}
