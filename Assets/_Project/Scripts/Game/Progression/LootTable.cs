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

            var heal = Chance(low.heal, high.heal, luck);
            var magnet = Chance(low.magnet, high.magnet, luck);
            var shield = Chance(low.shield, high.shield, luck);
            var holyWater = Chance(low.holyWater, high.holyWater, luck);
            var hourglass = Chance(low.hourglass, high.hourglass, luck);
            var nothing = Chance(low.nothing, high.nothing, luck);

            var total = heal + magnet + shield + holyWater + hourglass + nothing;
            if (total <= 0f)
                return PickupKind.None;

            var value = roll * total;
            if ((value -= heal) < 0f) return PickupKind.Heal;
            if ((value -= magnet) < 0f) return PickupKind.Magnet;
            if ((value -= shield) < 0f) return PickupKind.Shield;
            if ((value -= holyWater) < 0f) return PickupKind.HolyWater;
            if ((value -= hourglass) < 0f) return PickupKind.Hourglass;
            return PickupKind.None;
        }

        private static float Chance(float low, float high, float luck) => Mathf.Max(0f, Mathf.Lerp(low, high, luck));
    }
}
