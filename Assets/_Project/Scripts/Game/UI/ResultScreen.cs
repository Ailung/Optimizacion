using Opti.Core.Loop;
using Opti.Game.Flow;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Opti.Game.UI
{
    /// <summary>Victoria o derrota: una carta de pergamino con el resumen y los botones para volver a jugar o salir.</summary>
    public sealed class ResultScreen : UiScreen
    {
        private readonly UiFactory _factory;
        private readonly TextMeshProUGUI _title;
        private readonly TextMeshProUGUI _detail;
        private readonly Image _seal;
        private readonly Image _sealIcon;

        public ResultScreen(UiFactory f, Transform parent, IGameFlow flow, IUpdateScheduler scheduler)
            : base(f.RootCanvas("Result", parent, 30, interactive: true), scheduler)
        {
            _factory = f;
            var p = f.Palette;
            var center = new Vector2(0.5f, 0.5f);
            f.StretchImage("Veil", Content, UiSpriteId.White, p.overlay);
            f.StretchImage("Vignette", Content, UiSpriteId.Vignette, new Color(0f, 0f, 0f, 0.8f));

            var card = f.Image("Charter", Content, UiSpriteId.Parchment, Color.white, center, Vector2.zero, new Vector2(540f, 420f)).rectTransform;
            card.localRotation = Quaternion.Euler(0f, 0f, 0.6f);
            f.Image("Border", card, UiSpriteId.InkFrame, p.inkMuted, center, Vector2.zero, new Vector2(490f, 370f));

            _seal = f.Image("Seal", card, UiSpriteId.Seal, p.waxRed, new Vector2(0.5f, 1f), new Vector2(0f, 6f), new Vector2(96f, 96f));
            _sealIcon = f.Image("SealIcon", _seal.rectTransform, UiSpriteId.IconSkull, p.sealText, center, Vector2.zero, new Vector2(46f, 46f));

            _title = f.Text("Title", card, "¡Victoria!", true, 56f, p.ink, TextAlignmentOptions.Center, center, new Vector2(0f, 96f), new Vector2(480f, 66f));
            f.Image("Divider", card, UiSpriteId.Divider, Color.white, center, new Vector2(0f, 52f), new Vector2(240f, 22f));
            _detail = f.Text("Detail", card, string.Empty, false, 22f, p.ink, TextAlignmentOptions.Center, center, new Vector2(0f, 4f), new Vector2(440f, 60f));

            f.WaxButton("Restart", card, "Jugar de nuevo", center, new Vector2(0f, -78f), new Vector2(300f, 60f), 28f, flow.Restart);
            f.InkButton("Quit", card, "Salir", center, new Vector2(0f, -146f), new Vector2(240f, 46f), 25f, flow.Quit);
        }

        /// <summary>Se llama una vez al terminar la partida; SetText con números no genera strings nuevos.</summary>
        public void ShowResult(bool victory, int round, int totalRounds, int kills)
        {
            var p = _factory.Palette;
            _title.text = victory ? "¡Victoria!" : "Caíste en batalla";
            if (victory)
                _detail.SetText("Sobreviviste las {0} rondas con {1} bajas.", totalRounds, kills);
            else
                _detail.SetText("Caíste en la ronda {0} con {1} bajas.", round, kills);
            _seal.color = victory ? p.waxBlue : p.waxRed;
            _sealIcon.sprite = _factory.Sprites.Get(victory ? UiSpriteId.IconShield : UiSpriteId.IconSkull);
            Show();
        }
    }
}
