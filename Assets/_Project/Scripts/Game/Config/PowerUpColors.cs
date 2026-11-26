using System;
using UnityEngine;

namespace Opti.Game.Config
{
    /// <summary>
    /// Color del sello de cada pergamino. Lo usan los avisos del HUD y el menú que genera los materiales
    /// de los pergaminos, así el aviso tiene el color del sello que se tomó. Ninguno es rojo: el rojo es de los enemigos.
    /// </summary>
    [Serializable]
    public sealed class PowerUpColors
    {
        public Color heal = new Color32(47, 143, 82, 255);
        public Color magnet = new Color32(107, 79, 168, 255);
        public Color shield = new Color32(35, 70, 143, 255);
        public Color holyWater = new Color32(70, 150, 190, 255);
        public Color hourglass = new Color32(196, 140, 40, 255);

        public Color Get(PickupKind kind)
        {
            switch (kind)
            {
                case PickupKind.Heal: return heal;
                case PickupKind.Magnet: return magnet;
                case PickupKind.Shield: return shield;
                case PickupKind.HolyWater: return holyWater;
                case PickupKind.Hourglass: return hourglass;
                default: return Color.white;
            }
        }
    }
}
