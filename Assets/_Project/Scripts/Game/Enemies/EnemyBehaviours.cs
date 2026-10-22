using Opti.Game.Player;
using UnityEngine;

namespace Opti.Game.Enemies
{
    internal static class Planar
    {
        public static Vector3 ToTarget(Vector3 from, Vector3 to, out float distance)
        {
            var delta = to - from;
            delta.y = 0f;
            distance = delta.magnitude;
            return distance > 0.0001f ? delta / distance : Vector3.zero;
        }
    }

    /// <summary>Se acerca hasta tocar al jugador y lo golpea cada attackCooldown.</summary>
    public sealed class MeleeBehaviour : IEnemyBehaviour
    {
        public Vector3 Tick(EnemyEntity enemy, IPlayerTarget player, IEnemyActions actions, float deltaTime)
        {
            var direction = Planar.ToTarget(enemy.Position, player.Position, out var distance);
            enemy.AttackTimer -= deltaTime;

            if (distance > enemy.Config.attackRange + player.Radius + enemy.Radius)
                return direction * enemy.Speed;

            if (enemy.AttackTimer <= 0f)
            {
                enemy.AttackTimer = enemy.Config.attackCooldown;
                player.ApplyDamage(enemy.Config.damage);
            }
            return Vector3.zero;
        }
    }

    /// <summary>Mantiene distancia y dispara proyectiles directos al jugador.</summary>
    public sealed class RangedBehaviour : IEnemyBehaviour
    {
        public Vector3 Tick(EnemyEntity enemy, IPlayerTarget player, IEnemyActions actions, float deltaTime)
        {
            var direction = Planar.ToTarget(enemy.Position, player.Position, out var distance);
            var range = enemy.Config.attackRange;
            enemy.AttackTimer -= deltaTime;

            if (distance <= range && enemy.AttackTimer <= 0f)
            {
                enemy.AttackTimer = enemy.Config.attackCooldown;
                actions.FireProjectile(enemy, direction);
            }

            if (distance > range)
                return direction * enemy.Speed;
            if (distance < range * 0.6f)
                return -direction * (enemy.Speed * 0.6f);
            return Vector3.zero;
        }
    }

    /// <summary>Corre hacia el jugador y explota al llegar.</summary>
    public sealed class KamikazeBehaviour : IEnemyBehaviour
    {
        public Vector3 Tick(EnemyEntity enemy, IPlayerTarget player, IEnemyActions actions, float deltaTime)
        {
            var direction = Planar.ToTarget(enemy.Position, player.Position, out var distance);
            if (distance <= enemy.Config.attackRange + player.Radius)
            {
                actions.Explode(enemy);
                return Vector3.zero;
            }
            return direction * enemy.Speed;
        }
    }
}
