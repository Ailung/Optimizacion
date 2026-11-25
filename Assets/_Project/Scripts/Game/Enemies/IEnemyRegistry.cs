using System.Collections.Generic;
using Opti.Game.Config;
using UnityEngine;

namespace Opti.Game.Enemies
{
    public interface IEnemySpawner
    {
        int AliveCount { get; }
        bool Spawn(EnemyKind kind, Vector3 position, float healthMultiplier, float speedMultiplier, bool elite);

        /// <summary>
        /// Si hay enemigos estacionados por haber quedado lejos, hace reaparecer al más antiguo alrededor
        /// del jugador y devuelve true. El spawner lo llama en lugar de un spawn nuevo, así los respawns
        /// salen al mismo ritmo que los spawns y nunca de golpe.
        /// </summary>
        bool TryRespawnParked();
    }

    /// <summary>Consultas y daño sobre enemigos, para armas y proyectiles.</summary>
    public interface IEnemyRegistry
    {
        int AliveCount { get; }

        /// <summary>Llena <paramref name="results"/> con los enemigos vivos dentro del radio (distancia exacta en XZ).</summary>
        void Query(Vector3 center, float radius, List<EnemyEntity> results);

        /// <summary>El enemigo vivo más cercano dentro de <paramref name="maxRange"/>, o null. Es la base del autoapuntado.</summary>
        EnemyEntity FindNearest(Vector3 center, float maxRange);

        /// <summary>Llena <paramref name="results"/> con hasta <paramref name="count"/> enemigos, del más cercano al más lejano.</summary>
        void FindNearest(Vector3 center, float maxRange, int count, List<EnemyEntity> results);

        void Damage(EnemyEntity enemy, float amount);
    }
}
