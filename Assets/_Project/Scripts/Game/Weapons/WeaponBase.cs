using Opti.Game.Config;
using Opti.Game.Player;

namespace Opti.Game.Weapons
{
    /// <summary>Base común: nivel, cooldown escalado por la velocidad de ataque y daño escalado por nivel y pasivas.</summary>
    public abstract class WeaponBase : IWeapon
    {
        protected readonly PlayerStats Stats;
        private float _cooldownTimer;

        protected WeaponBase(WeaponConfig config, PlayerStats stats)
        {
            Config = config;
            Stats = stats;
            Level = 1;
            _cooldownTimer = config.cooldown;
        }

        public WeaponConfig Config { get; }
        public int Level { get; private set; }

        protected float Damage => Config.damage * (1f + Config.damagePerLevel * (Level - 1)) * Stats.DamageMultiplier;

        /// <summary>Cantidad de proyectiles/orbes/rayos: +1 en los niveles 3 y 5.</summary>
        protected int Count => Config.count + (Level >= 3 ? 1 : 0) + (Level >= 5 ? 1 : 0);

        public void LevelUp()
        {
            Level++;
            OnLevelUp();
        }

        public virtual bool Tick(float deltaTime)
        {
            _cooldownTimer -= deltaTime;
            if (_cooldownTimer > 0f)
                return false;

            _cooldownTimer = Config.cooldown * Stats.CooldownMultiplier;
            Fire();
            return true;
        }

        protected abstract void Fire();

        protected virtual void OnLevelUp() { }
    }
}
