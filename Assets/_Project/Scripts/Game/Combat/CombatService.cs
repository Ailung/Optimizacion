using System.Collections.Generic;
using Opti.Game.Enemies;
using UnityEngine;

namespace Opti.Game.Combat
{
    public sealed class CombatService : ICombatService
    {
        private const float DestructibleRadius = 0.6f;

        private readonly IEnemyRegistry _enemies;
        private readonly DestructibleSystem _destructibles;
        private readonly List<EnemyEntity> _buffer = new List<EnemyEntity>(128);

        public CombatService(IEnemyRegistry enemies, DestructibleSystem destructibles)
        {
            _enemies = enemies;
            _destructibles = destructibles;
        }

        public int HitArea(Vector3 center, float radius, float damage)
            => HitCone(center, Vector3.forward, radius, -1f, damage);

        public int HitCone(Vector3 origin, Vector3 forward, float radius, float minDot, float damage)
        {
            _enemies.Query(origin, radius, _buffer);
            var hits = 0;
            for (var i = 0; i < _buffer.Count; i++)
            {
                var enemy = _buffer[i];
                if (minDot > -1f)
                {
                    var offset = enemy.Position - origin;
                    offset.y = 0f;
                    if (offset.sqrMagnitude > 0.0001f && Vector3.Dot(offset.normalized, forward) < minDot)
                        continue;
                }
                _enemies.Damage(enemy, damage);
                hits++;
            }

            return hits + _destructibles.Hit(origin, radius + DestructibleRadius, damage, forward, minDot);
        }

        public EnemyEntity HitFirst(Vector3 center, float radius, float damage, List<EnemyEntity> alreadyHit)
        {
            _enemies.Query(center, radius, _buffer);
            for (var i = 0; i < _buffer.Count; i++)
            {
                var enemy = _buffer[i];
                if (alreadyHit != null && alreadyHit.Contains(enemy))
                    continue;
                _enemies.Damage(enemy, damage);
                return enemy;
            }

            _destructibles.Hit(center, radius + DestructibleRadius, damage, Vector3.forward, -1f);
            return null;
        }
    }
}
