using Opti.Game.Config;

namespace Opti.Game.Player
{
    /// <summary>Estadísticas modificables por las pasivas. Las armas las leen para escalar su efecto.</summary>
    public sealed class PlayerStats
    {
        private readonly PlayerConfig _config;

        public PlayerStats(PlayerConfig config)
        {
            _config = config;
        }

        public float MoveSpeedBonus { get; set; }
        public float MaxHealthBonus { get; set; }
        public float AttackSpeedBonus { get; set; }
        public float DamageBonus { get; set; }
        public float PickupRadiusBonus { get; set; }

        public float MoveSpeed => _config.moveSpeed * (1f + MoveSpeedBonus);
        public float MaxHealth => _config.maxHealth + MaxHealthBonus;
        public float DamageMultiplier => 1f + DamageBonus;
        public float PickupRadius => _config.pickupRadius * (1f + PickupRadiusBonus);

        /// <summary>Multiplica el cooldown de las armas: más velocidad de ataque, menos espera.</summary>
        public float CooldownMultiplier => 1f / (1f + AttackSpeedBonus);
    }
}
