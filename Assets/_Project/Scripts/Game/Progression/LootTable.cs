using Opti.Game.Config;
using UnityEngine;

namespace Opti.Game.Progression
{
    /// <summary>
    /// Sorteo de lo que suelta un barril. Las chances se interpolan linealmente entre la tabla sin
    /// suerte y la de suerte máxima según la suerte del jugador (0 a 1). C# puro y sin alocar.
    /// </summary>
    public static class LootTable
    {
        /// <param name="roll">Número al azar en [0, 1). Se recibe por parámetro para poder testearlo.</param>
        public static PickupKind Roll(LootConfig config, float luck, float roll)
        {
            var low = config.chancesNoLuck;
            var high = config.chancesMaxLuck;
            luck = Mathf.Clamp01(luck);

            var heal = Mathf.Max(0f, Mathf.Lerp(low.heal, high.heal, luck));
            var magnet = Mathf.Max(0f, Mathf.Lerp(low.magnet, high.magnet, luck));
            var shield = Mathf.Max(0f, Mathf.Lerp(low.shield, high.shield, luck));
            var nothing = Mathf.Max(0f, Mathf.Lerp(low.nothing, high.nothing, luck));

            var total = heal + magnet + shield + nothing;
            if (total <= 0f)
                return PickupKind.None;

            var value = roll * total;
            if (value < heal) return PickupKind.Heal;
            if (value < heal + magnet) return PickupKind.Magnet;
            if (value < heal + magnet + shield) return PickupKind.Shield;
            return PickupKind.None;
        }
    }
}
