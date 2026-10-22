using UnityEngine;

namespace Opti.Game.Config
{
    [CreateAssetMenu(menuName = "Opti/Upgrade Catalog", fileName = "UpgradeCatalog")]
    public sealed class UpgradeCatalog : ScriptableObject
    {
        [Tooltip("El arma con la que arranca el jugador. No cuenta para el máximo de upgrades.")]
        public WeaponConfig startingWeapon;
        public WeaponConfig[] weapons;
        public PassiveConfig[] passives;
        [Tooltip("Upgrades distintos que se pueden tener en una partida.")]
        public int maxUpgrades = 5;
        public int maxLevel = 5;
        public int optionsPerLevelUp = 3;
    }
}
