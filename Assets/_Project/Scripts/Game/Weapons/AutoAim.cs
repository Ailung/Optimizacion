using Opti.Game.Enemies;
using UnityEngine;

namespace Opti.Game.Weapons
{
    /// <summary>Autoapuntado compartido por las armas: dirección en el plano XZ hacia el objetivo, o la de respaldo.</summary>
    public static class AutoAim
    {
        public static Vector3 DirectionTo(EnemyEntity target, Vector3 origin, Vector3 fallback)
        {
            var direction = target != null ? target.Position - origin : fallback;
            direction.y = 0f;
            if (direction.sqrMagnitude > 0.0001f)
                return direction.normalized;

            fallback.y = 0f;
            return fallback.sqrMagnitude > 0.0001f ? fallback.normalized : Vector3.forward;
        }
    }
}
