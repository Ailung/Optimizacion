using Opti.Game.Player;
using UnityEngine;

namespace Opti.Game.Enemies
{
    /// <summary>Acciones que un comportamiento puede pedirle al EnemySystem.</summary>
    public interface IEnemyActions
    {
        void FireProjectile(EnemyEntity enemy, Vector3 direction);
        void Explode(EnemyEntity enemy);
        /// <summary>Golpe cuerpo a cuerpo: daña al jugador y dispara la animación de ataque.</summary>
        void MeleeHit(EnemyEntity enemy);
    }

    /// <summary>
    /// Estrategia de un tipo de enemigo. Para agregar un enemigo nuevo se implementa esta interfaz
    /// y se registra en EnemySystem: no hace falta tocar el resto de la arquitectura.
    /// </summary>
    public interface IEnemyBehaviour
    {
        /// <returns>Velocidad deseada en el plano XZ. EnemySystem le suma la separación y aplica el movimiento.</returns>
        Vector3 Tick(EnemyEntity enemy, IPlayerTarget player, IEnemyActions actions, float deltaTime);
    }
}
