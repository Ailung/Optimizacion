using Opti.Game.Config;

namespace Opti.Game.UI
{
    /// <summary>Un arma o pasiva que el jugador tiene, con su nivel actual.</summary>
    public struct LoadoutEntry
    {
        public bool IsWeapon;
        public WeaponKind Weapon;
        public PassiveKind Passive;
        public int Level;
        public string Name;

        public bool SameUpgrade(bool isWeapon, WeaponKind weapon, PassiveKind passive) =>
            IsWeapon == isWeapon && (isWeapon ? Weapon == weapon : Passive == passive);
    }
}
