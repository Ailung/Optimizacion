using System.Collections.Generic;
using Opti.Game.Enemies;
using UnityEngine;

namespace Opti.Game.Combat
{
    /// <summary>Resolución de golpes del jugador contra enemigos y objetos destructibles.</summary>
    public interface ICombatService
    {
        /// <returns>Cantidad de objetivos golpeados.</returns>
        int HitArea(Vector3 center, float radius, float damage);

        /// <summary>Golpea lo que esté dentro del radio y delante de <paramref name="forward"/> (dot mayor a <paramref name="minDot"/>).</summary>
        int HitCone(Vector3 origin, Vector3 forward, float radius, float minDot, float damage);

        /// <summary>Golpea al primer enemigo dentro del radio que no esté en <paramref name="alreadyHit"/>. Para proyectiles.</summary>
        EnemyEntity HitFirst(Vector3 center, float radius, float damage, List<EnemyEntity> alreadyHit);
    }
}
