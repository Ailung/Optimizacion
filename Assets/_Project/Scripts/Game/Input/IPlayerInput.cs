using UnityEngine;

namespace Opti.Game.Input
{
    public interface IPlayerInput
    {
        /// <summary>WASD normalizado en X (derecha) e Y (adelante).</summary>
        Vector2 Move { get; }

        /// <summary>True solo en el frame en que se presionó espacio.</summary>
        bool JumpPressed { get; }

        /// <summary>True solo en el frame en que se presionó Q (usar el pergamino guardado).</summary>
        bool UsePowerUpPressed { get; }
    }
}
