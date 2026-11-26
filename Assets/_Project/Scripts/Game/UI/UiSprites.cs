using System;
using Opti.Core.Collections;
using Opti.Game.Config;
using UnityEngine;

namespace Opti.Game.UI
{
    /// <summary>
    /// Tabla de sprites indexada por <see cref="UiSpriteId"/>: se arma una vez a partir del array del
    /// <see cref="UiSkin"/> y después el acceso es un índice de array. Los sprites viven en un SpriteAtlas,
    /// así todas las imágenes de la UI comparten una única textura.
    /// </summary>
    public sealed class UiSprites
    {
        private readonly Sprite[] _byId = new Sprite[EnumSize<UiSpriteId>.Count];

        public UiSprites(Sprite[] sprites)
        {
            var names = Enum.GetNames(typeof(UiSpriteId));
            if (sprites != null)
            {
                foreach (var sprite in sprites)
                {
                    if (sprite == null)
                        continue;
                    var index = Array.IndexOf(names, sprite.name);
                    if (index >= 0)
                        _byId[index] = sprite;
                }
            }

            for (var i = 0; i < _byId.Length; i++)
                if (_byId[i] == null)
                    Debug.LogWarning($"[Opti] Falta el sprite de UI '{names[i]}' en el UiSkin. Corré Opti > UI > Generar skin de UI.");
        }

        public Sprite Get(UiSpriteId id) => _byId[(int)id];

        public static UiSpriteId Icon(WeaponKind kind)
        {
            switch (kind)
            {
                case WeaponKind.Knife: return UiSpriteId.IconKnife;
                case WeaponKind.Orbit: return UiSpriteId.IconOrb;
                case WeaponKind.Lightning: return UiSpriteId.IconBolt;
                default: return UiSpriteId.IconSword;
            }
        }

        public static UiSpriteId Icon(PassiveKind kind)
        {
            switch (kind)
            {
                case PassiveKind.MoveSpeed: return UiSpriteId.IconBoots;
                case PassiveKind.MaxHealth: return UiSpriteId.IconHeart;
                case PassiveKind.AttackSpeed: return UiSpriteId.IconHourglass;
                case PassiveKind.Damage: return UiSpriteId.IconFlame;
                case PassiveKind.PickupRadius: return UiSpriteId.IconMagnet;
                default: return UiSpriteId.IconStar;
            }
        }

        public static UiSpriteId Icon(PickupKind kind)
        {
            switch (kind)
            {
                case PickupKind.Heal: return UiSpriteId.IconHeart;
                case PickupKind.Magnet: return UiSpriteId.IconMagnet;
                case PickupKind.Shield: return UiSpriteId.IconShield;
                case PickupKind.Hourglass: return UiSpriteId.IconHourglass;
                default: return UiSpriteId.IconStar; // Agua bendita.
            }
        }
    }
}
