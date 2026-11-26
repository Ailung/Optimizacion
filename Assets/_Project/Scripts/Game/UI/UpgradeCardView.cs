using System;
using Opti.Game.Progression;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Opti.Game.UI
{
    /// <summary>
    /// Carta de pergamino de una mejora: sello con el ícono (rojo arma, azul pasiva), nombre,
    /// paso de nivel, descripción y tecla. Vive en un pool: las cartas se piden al ofrecer mejoras
    /// y se devuelven al elegir; nunca se crean ni destruyen durante la partida.
    /// </summary>
    public sealed class UpgradeCardView : PooledUiView
    {
        public static readonly Vector2 Size = new Vector2(290f, 390f);

        private readonly UiFactory _factory;
        private readonly Action<int> _onPick;
        private readonly Image _seal;
        private readonly Image _icon;
        private readonly TextMeshProUGUI _title;
        private readonly TextMeshProUGUI _step;
        private readonly TextMeshProUGUI _description;
        private readonly TextMeshProUGUI _key;
        private int _index;

        public UpgradeCardView(UiFactory f, Transform parent, Action<int> onPick)
            : base(f.Rect("Card", parent, new Vector2(0.5f, 0.5f), Vector2.zero, Size))
        {
            _factory = f;
            _onPick = onPick;
            var p = f.Palette;
            var top = new Vector2(0.5f, 1f);

            // El pergamino es el botón: el hover lo tiñe apenas más cálido.
            var button = Track(f.Button("Paper", Rect, UiSpriteId.Parchment, Color.white, new Vector2(0.5f, 0.5f), Vector2.zero, Size, OnClick));
            Track((Image)button.targetGraphic);
            _seal = Track(f.Image("Seal", Rect, UiSpriteId.Seal, p.waxRed, top, new Vector2(0f, 0f), new Vector2(80f, 80f)));
            _icon = Track(f.Image("Icon", Rect, UiSpriteId.IconSword, p.sealText, top, new Vector2(0f, 0f), new Vector2(38f, 38f)));
            _title = Track(f.Text("Title", Rect, string.Empty, true, 32f, p.ink, TextAlignmentOptions.Center, top, new Vector2(0f, -76f), new Vector2(250f, 40f)));
            _step = Track(f.Text("Step", Rect, string.Empty, false, 19f, p.waxRed, TextAlignmentOptions.Center, top, new Vector2(0f, -110f), new Vector2(250f, 26f)));
            _step.fontStyle = FontStyles.Italic;
            Track(f.Image("Divider", Rect, UiSpriteId.Divider, Color.white, top, new Vector2(0f, -136f), new Vector2(160f, 16f)));
            _description = Track(f.Text("Description", Rect, string.Empty, false, 20f, p.ink, TextAlignmentOptions.Top, top, new Vector2(0f, -210f), new Vector2(240f, 130f)));
            _key = Track(f.Text("Key", Rect, string.Empty, false, 16f, p.inkMuted, TextAlignmentOptions.Center, new Vector2(0.5f, 0f), new Vector2(0f, 26f), new Vector2(200f, 22f)));
            _key.fontStyle = FontStyles.Italic;
        }

        public void Bind(int index, in UpgradeOption option)
        {
            _index = index;
            var p = _factory.Palette;
            var isWeapon = option.Weapon != null;
            var color = option.Passive != null ? p.waxBlue : p.waxRed;
            _seal.color = color;
            _step.color = color;
            _icon.sprite = _factory.Sprites.Get(isWeapon ? UiSprites.Icon(option.Weapon.kind)
                : option.Passive != null ? UiSprites.Icon(option.Passive.kind) : UiSpriteId.IconPlus);

            _title.text = option.Title;
            _description.text = option.IsValid ? option.Description : "Recuperás parte de la vida.";
            if (!option.IsValid)
                _step.text = "Todo al máximo";
            else if (option.NextLevel <= 1)
                _step.text = isWeapon ? "Arma nueva" : "Pasiva nueva";
            else
                _step.text = UiText.Step(option.NextLevel);
            _key.SetText("Tecla {0}", index + 1);
        }

        private void OnClick() => _onPick(_index);
    }
}
