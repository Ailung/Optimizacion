using UnityEngine;

namespace Opti.Game.Player
{
    /// <summary>Lo que enemigos y pickups necesitan saber del jugador, sin conocer PlayerSystem.</summary>
    public interface IPlayerTarget
    {
        Vector3 Position { get; }
        Vector3 Facing { get; }
        float Radius { get; }
        bool IsAlive { get; }
        void ApplyDamage(float amount);
        void Heal(float amount);

        /// <summary>True mientras dura el escudo: el jugador no recibe daño.</summary>
        bool IsShielded { get; }

        /// <summary>Activa (o renueva) el escudo de invulnerabilidad por <paramref name="duration"/> segundos.</summary>
        void GrantShield(float duration);
    }
}
