using Opti.Game.Config;
using UnityEngine;

namespace Opti.Game.Events
{
    // Eventos del juego. Son structs para que publicarlos no genere basura.

    public struct GameStarted { }

    public struct GameEnded
    {
        public bool Victory;
    }

    public struct RoundStarted
    {
        public int Round;      // 1..Total
        public int Total;
        public float Duration;
    }

    public struct RoundEnded
    {
        public int Round;
    }

    public struct EnemyKilled
    {
        public EnemyKind Kind;
        public Vector3 Position;
        public int Experience;
        public bool Elite;
    }

    public struct DestructibleBroken
    {
        public Vector3 Position;
    }

    public struct PlayerHealthChanged
    {
        public float Current;
        public float Max;
    }

    public struct PlayerDamaged
    {
        public float Amount;
        public Vector3 Position;
    }

    public struct PlayerDied { }

    public struct ExperienceChanged
    {
        public int Current;
        public int Required;
        public int Level;
    }

    public struct LevelUpReached
    {
        public int Level;
    }

    public struct PauseToggleRequested { }

    public struct PlayerJumped
    {
        public Vector3 Position;
    }

    public struct WeaponFired
    {
        public WeaponKind Kind;
        public Vector3 Position;
    }

    public struct EnemyDamaged
    {
        public EnemyKind Kind;
        public Vector3 Position;
    }

    /// <summary>Un kamikaze explotó. No cuenta como baja del jugador, por eso no es un EnemyKilled.</summary>
    public struct EnemyExploded
    {
        public Vector3 Position;
    }

    public struct EliteSpawned
    {
        public Vector3 Position;
    }

    public struct PickupCollected
    {
        public Vector3 Position;
        public PickupKind Kind;
        /// <summary>Atajo de <c>Kind == PickupKind.Heal</c>, lo usa el audio.</summary>
        public bool Heal;
        /// <summary>Almas: tamaño (0 chica, 1 mediana, 2 grande).</summary>
        public int Tier;
        /// <summary>Almas: cuántas se juntaron seguidas antes de esta (0 = primera). El audio sube un semitono por cada una.</summary>
        public int Chain;
    }

    /// <summary>Un pergamino entró a la ranura del HUD.</summary>
    public struct PowerUpStored
    {
        public PickupKind Kind;
    }

    /// <summary>Se usó el pergamino de la ranura (con Q, o solo porque se tomó otro).</summary>
    public struct PowerUpUsed
    {
        public PickupKind Kind;
        public Vector3 Position;
    }

    /// <summary>Reloj de arena: los enemigos quedan quietos durante <see cref="Duration"/> segundos.</summary>
    public struct EnemiesFrozen
    {
        public float Duration;
    }

    /// <summary>
    /// Se aplicó una mejora de level-up: arma nueva o subida de nivel (IsWeapon) o pasiva.
    /// Name es el displayName del config (referencia, no genera basura).
    /// </summary>
    public struct UpgradeApplied
    {
        public bool IsWeapon;
        public WeaponKind Weapon;
        public PassiveKind Passive;
        public int Level;
        public string Name;
    }

    /// <summary>El escudo de invulnerabilidad empezó (Active) o se terminó.</summary>
    public struct PlayerShieldChanged
    {
        public bool Active;
        public float Duration;
    }
}

namespace Opti.Game.Events
{
    public struct EnemyProjectileFired
    {
        public Vector3 Origin;
        public Vector3 Direction;
        public float Speed;
        public float Damage;
    }
}
