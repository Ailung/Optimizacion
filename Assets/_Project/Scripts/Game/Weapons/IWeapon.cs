using Opti.Game.Config;

namespace Opti.Game.Weapons
{
    /// <summary>Un arma del jugador. Para agregar un arma nueva se implementa esta interfaz y se suma al WeaponFactory.</summary>
    public interface IWeapon
    {
        WeaponConfig Config { get; }
        int Level { get; }
        void LevelUp();
        void Tick(float deltaTime);
    }
}
