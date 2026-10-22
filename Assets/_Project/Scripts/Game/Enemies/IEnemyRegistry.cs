using System.Collections.Generic;
using Opti.Game.Config;
using UnityEngine;

namespace Opti.Game.Enemies
{
    public interface IEnemySpawner
    {
        int AliveCount { get; }
        bool Spawn(EnemyKind kind, Vector3 position, float healthMultiplier, float speedMultiplier, bool elite);
    }

    /// <summary>Consultas y daño sobre enemigos, para armas y proyectiles.</summary>
    public interface IEnemyRegistry
    {
        int AliveCount { get; }

        /// <summary>Llena <paramref name="results"/> con los enemigos vivos dentro del radio (distancia exacta en XZ).</summary>
        void Query(Vector3 center, float radius, List<EnemyEntity> results);

        EnemyEntity FindNearest(Vector3 center, float maxRange);

        /// <summary>Un enemigo vivo al azar dentro del radio, o null.</summary>
        EnemyEntity FindRandom(Vector3 center, float radius);

        void Damage(EnemyEntity enemy, float amount);
    }
}
