using Opti.Game.Config;

namespace Opti.Game.Weapons
{
    /// <summary>Un arma del jugador. Para agregar un arma nueva se implementa esta interfaz y se suma un case en WeaponSystem.Create.</summary>
    public interface IWeapon
    {
        WeaponConfig Config { get; }
        int Level { get; }
        void LevelUp();

        /// <returns>true si el arma atacó en este tick (WeaponSystem lo publica como <c>WeaponFired</c>).</returns>
        bool Tick(float deltaTime);
    }
}
