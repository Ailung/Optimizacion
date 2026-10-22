using Opti.Game.Config;

namespace Opti.Game.Progression
{
    /// <summary>Una de las opciones ofrecidas al subir de nivel: un arma o una pasiva.</summary>
    public readonly struct UpgradeOption
    {
        public readonly WeaponConfig Weapon;
        public readonly PassiveConfig Passive;
        public readonly int NextLevel;

        public UpgradeOption(WeaponConfig weapon, PassiveConfig passive, int nextLevel)
        {
            Weapon = weapon;
            Passive = passive;
            NextLevel = nextLevel;
        }

        public bool IsValid => Weapon != null || Passive != null;
        public string Title => Weapon != null ? Weapon.displayName : Passive != null ? Passive.displayName : "Curación";
        public string Description => Weapon != null ? Weapon.description : Passive != null ? Passive.description : string.Empty;
    }
}
