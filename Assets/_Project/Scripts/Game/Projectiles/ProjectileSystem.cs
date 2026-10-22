using System.Collections.Generic;
using Opti.Core.Events;
using Opti.Core.Loop;
using Opti.Core.Pooling;
using Opti.Game.Combat;
using Opti.Game.Enemies;
using Opti.Game.Events;
using Opti.Game.Player;
using UnityEngine;

namespace Opti.Game.Projectiles
{
    public struct ProjectileSpawn
    {
        public GameObject Prefab;
        public Vector3 Position;
        public Vector3 Direction;
        public float Speed;
        public float Damage;
        public float Radius;
        public float Lifetime;
        public int Pierce;
    }

    public interface IProjectileSpawner
    {
        void Spawn(in ProjectileSpawn spawn);
    }

    /// <summary>
    /// Proyectiles del jugador y de los enemigos. Las colisiones se resuelven con distancias
    /// sobre la grilla espacial (vía ICombatService) en lugar de física: más barato y sin MonoBehaviours.
    /// Los proyectiles enemigos llegan por evento, así EnemySystem no depende de este sistema.
    /// </summary>
    public sealed class ProjectileSystem : IUpdatable, IProjectileSpawner
    {
        private sealed class Projectile
        {
            public GameObject View;
            public Transform Transform;
            public ObjectPool<Projectile> Pool;
            public Vector3 Position;
            public Vector3 Velocity;
            public float Damage;
            public float Radius;
            public float TimeLeft;
            public int PierceLeft;
            public bool Hostile;
            public readonly List<EnemyEntity> AlreadyHit = new List<EnemyEntity>(4);
        }

        private const int PoolSize = 256;
        private const float EnemyProjectileLifetime = 4f;

        private readonly Dictionary<GameObject, ObjectPool<Projectile>> _pools = new Dictionary<GameObject, ObjectPool<Projectile>>();
        private readonly List<Projectile> _active = new List<Projectile>(PoolSize);
        private readonly ICombatService _combat;
        private readonly IPlayerTarget _player;
        private readonly IEventBus _events;
        private readonly Transform _poolRoot;
        private readonly GameObject _enemyPrefab;
        private readonly float _enemyRadius;

        public ProjectileSystem(ICombatService combat, IPlayerTarget player, IEventBus events, IUpdateScheduler scheduler,
            Transform poolRoot, GameObject enemyProjectilePrefab, float enemyProjectileRadius)
        {
            _combat = combat;
            _player = player;
            _events = events;
            _poolRoot = poolRoot;
            _enemyPrefab = enemyProjectilePrefab;
            _enemyRadius = enemyProjectileRadius;

            if (_enemyPrefab != null)
                GetPool(_enemyPrefab);

            _events.Subscribe<EnemyProjectileFired>(OnEnemyProjectileFired);
            scheduler.Register(this, UpdateRegistration.EveryFrame(UpdateOrder.Projectiles));
        }

        public int ActiveCount => _active.Count;

        public void Spawn(in ProjectileSpawn spawn) => Launch(spawn, false);

        public void Tick(float deltaTime)
        {
            for (var i = _active.Count - 1; i >= 0; i--)
            {
                var projectile = _active[i];
                projectile.TimeLeft -= deltaTime;
                projectile.Position += projectile.Velocity * deltaTime;
                projectile.Transform.position = projectile.Position;

                if (projectile.TimeLeft <= 0f || (projectile.Hostile ? HitPlayer(projectile) : HitEnemies(projectile)))
                    Despawn(i);
            }
        }

        private bool HitEnemies(Projectile projectile)
        {
            var hit = _combat.HitFirst(projectile.Position, projectile.Radius, projectile.Damage, projectile.AlreadyHit);
            if (hit == null)
                return false;

            projectile.AlreadyHit.Add(hit);
            return --projectile.PierceLeft < 0;
        }

        private bool HitPlayer(Projectile projectile)
        {
            var offset = projectile.Position - (_player.Position + Vector3.up);
            var reach = projectile.Radius + _player.Radius;
            if (offset.sqrMagnitude > reach * reach)
                return false;

            _player.ApplyDamage(projectile.Damage);
            return true;
        }

        private void OnEnemyProjectileFired(EnemyProjectileFired fired)
        {
            if (_enemyPrefab == null)
                return;

            Launch(new ProjectileSpawn
            {
                Prefab = _enemyPrefab,
                Position = fired.Origin,
                Direction = fired.Direction,
                Speed = fired.Speed,
                Damage = fired.Damage,
                Radius = _enemyRadius,
                Lifetime = EnemyProjectileLifetime
            }, true);
        }

        private void Launch(in ProjectileSpawn spawn, bool hostile)
        {
            var pool = GetPool(spawn.Prefab);
            var projectile = pool.Get();
            if (projectile == null)
                return; // Pool lleno: se descarta el disparo en lugar de crecer sin límite.

            projectile.Pool = pool;
            projectile.Position = spawn.Position;
            projectile.Velocity = spawn.Direction * spawn.Speed;
            projectile.Damage = spawn.Damage;
            projectile.Radius = spawn.Radius;
            projectile.TimeLeft = spawn.Lifetime;
            projectile.PierceLeft = spawn.Pierce;
            projectile.Hostile = hostile;
            projectile.AlreadyHit.Clear();
            if (spawn.Direction.sqrMagnitude > 0.0001f)
                projectile.Transform.SetPositionAndRotation(spawn.Position, Quaternion.LookRotation(spawn.Direction, Vector3.up));
            else
                projectile.Transform.position = spawn.Position;

            _active.Add(projectile);
        }

        private void Despawn(int index)
        {
            var projectile = _active[index];
            var last = _active.Count - 1;
            _active[index] = _active[last];
            _active.RemoveAt(last);
            projectile.AlreadyHit.Clear();
            projectile.Pool.Release(projectile);
        }

        private ObjectPool<Projectile> GetPool(GameObject prefab)
        {
            if (_pools.TryGetValue(prefab, out var pool))
                return pool;

            pool = new ObjectPool<Projectile>(
                () =>
                {
                    var view = Object.Instantiate(prefab, _poolRoot);
                    return new Projectile { View = view, Transform = view.transform };
                },
                p => p.View.SetActive(true),
                p => p.View.SetActive(false),
                PoolSize,
                PoolSize);
            pool.Prewarm(PoolSize / 4);
            _pools.Add(prefab, pool);
            return pool;
        }
    }
}
