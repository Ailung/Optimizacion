using Opti.Game.Config;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Opti.Game.UI
{
    /// <summary>
    /// Sello de lacre con el ícono de un arma (rojo) o una pasiva (azul) y su nivel en números romanos.
    /// Se usa en el arsenal del HUD y en el de la pausa; cada uno tiene su pool.
    /// </summary>
    public sealed class SealView : PooledUiView
    {
        private readonly UiFactory _factory;
        private readonly Image _seal;
        private readonly Image _icon;
        private readonly TextMeshProUGUI _badgeText;
        private readonly TextMeshProUGUI _caption;

        /// <param name="captionWidth">Ancho del nombre debajo del sello; 0 = sin nombre.</param>
        public SealView(UiFactory factory, Transform parent, float size, float captionWidth)
            : base(factory.Rect("Seal", parent, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(size, size)))
        {
            _factory = factory;
            var palette = factory.Palette;
            _seal = Track(factory.Image("Wax", Rect, UiSpriteId.Seal, palette.waxRed, new Vector2(0.5f, 0.5f), Vector2.zero,
                new Vector2(size, size)));
            _icon = Track(factory.Image("Icon", Rect, UiSpriteId.IconSword, palette.sealText, new Vector2(0.5f, 0.5f),
                Vector2.zero, new Vector2(size * 0.48f, size * 0.48f)));

            var badgeSize = size * 0.4f;
            Track(factory.Image("Badge", Rect, UiSpriteId.Seal, palette.parchment, new Vector2(1f, 0f),
                new Vector2(-badgeSize * 0.2f, badgeSize * 0.25f), new Vector2(badgeSize, badgeSize)));
            _badgeText = Track(factory.Text("Level", Rect, string.Empty, true, badgeSize * 0.62f, palette.ink,
                TextAlignmentOptions.Center, new Vector2(1f, 0f), new Vector2(-badgeSize * 0.2f, badgeSize * 0.25f),
                new Vector2(badgeSize * 1.4f, badgeSize)));

            if (captionWidth > 0f)
                _caption = Track(factory.Text("Caption", Rect, string.Empty, false, 15f, palette.ink,
                    TextAlignmentOptions.Top, new Vector2(0.5f, 0f), new Vector2(0f, -14f), new Vector2(captionWidth, 22f)));
        }

        public void Bind(in LoadoutEntry entry)
        {
            var palette = _factory.Palette;
            _seal.color = entry.IsWeapon ? palette.waxRed : palette.waxBlue;
            _icon.sprite = _factory.Sprites.Get(entry.IsWeapon ? UiSprites.Icon(entry.Weapon) : UiSprites.Icon(entry.Passive));
            _badgeText.text = UiText.ToRoman(entry.Level);
            if (_caption != null)
                _caption.text = entry.Name;
        }
    }
}
