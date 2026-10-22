using Opti.Game.Config;
using Opti.Game.Enemies;
using Opti.Game.Player;
using Opti.Game.Projectiles;
using UnityEngine;

namespace Opti.Game.Weapons
{
    /// <summary>Lanza cuchillos hacia el enemigo más cercano (o hacia adelante si no hay ninguno).</summary>
    public sealed class KnifeWeapon : WeaponBase
    {
        private const float SpreadDegrees = 10f;
        private const float Lifetime = 1.5f;
        private const float Radius = 0.35f;

        private readonly IPlayerTarget _player;
        private readonly IEnemyRegistry _enemies;
        private readonly IProjectileSpawner _projectiles;

        public KnifeWeapon(WeaponConfig config, PlayerStats stats, IPlayerTarget player, IEnemyRegistry enemies, IProjectileSpawner projectiles)
            : base(config, stats)
        {
            _player = player;
            _enemies = enemies;
            _projectiles = projectiles;
        }

        protected override void Fire()
        {
            var origin = _player.Position + Vector3.up;
            var target = _enemies.FindNearest(origin, Config.speed * Lifetime);
            var direction = target != null ? target.Position + Vector3.up - origin : _player.Facing;
            direction.y = 0f;
            direction = direction.sqrMagnitude > 0.0001f ? direction.normalized : Vector3.forward;

            var count = Count;
            var start = -SpreadDegrees * (count - 1) * 0.5f;
            for (var i = 0; i < count; i++)
            {
                var rotation = Quaternion.AngleAxis(start + SpreadDegrees * i, Vector3.up);
                _projectiles.Spawn(new ProjectileSpawn
                {
                    Prefab = Config.projectilePrefab,
                    Position = origin,
                    Direction = rotation * direction,
                    Speed = Config.speed,
                    Damage = Damage,
                    Radius = Radius,
                    Lifetime = Lifetime,
                    Pierce = Level >= 4 ? 1 : 0
                });
            }
        }
    }
}
