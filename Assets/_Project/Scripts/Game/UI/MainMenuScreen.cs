using Opti.Core.Loop;
using Opti.Game.Flow;
using TMPro;
using UnityEngine;

namespace Opti.Game.UI
{
    /// <summary>
    /// Menú inicial: una carta de pergamino sobre el juego oscurecido, con un botón de lacre para jugar.
    /// No tiene lógica por frame.
    /// </summary>
    public sealed class MainMenuScreen : UiScreen
    {
        public MainMenuScreen(UiFactory f, Transform parent, IGameFlow flow, IUpdateScheduler scheduler)
            : base(f.RootCanvas("MainMenu", parent, 40, interactive: true), scheduler)
        {
            var p = f.Palette;
            var center = new Vector2(0.5f, 0.5f);
            f.StretchImage("Veil", Content, UiSpriteId.White, p.overlay);
            f.StretchImage("Vignette", Content, UiSpriteId.Vignette, new Color(0f, 0f, 0f, 0.8f));

            var card = f.Image("Charter", Content, UiSpriteId.Parchment, Color.white, center, Vector2.zero, new Vector2(540f, 470f)).rectTransform;
            card.localRotation = Quaternion.Euler(0f, 0f, -0.6f);
            f.Image("Border", card, UiSpriteId.InkFrame, p.inkMuted, center, Vector2.zero, new Vector2(490f, 420f));

            f.Text("Kicker", card, "Crónica de", false, 21f, p.inkMuted, TextAlignmentOptions.Center, center, new Vector2(0f, 168f), new Vector2(460f, 30f))
                .fontStyle = FontStyles.Italic;
            f.Text("Title", card, "Opti Survivors", true, 62f, p.ink, TextAlignmentOptions.Center, center, new Vector2(0f, 118f), new Vector2(480f, 72f));
            f.Image("Divider", card, UiSpriteId.Divider, Color.white, center, new Vector2(0f, 72f), new Vector2(240f, 22f));
            f.Text("Subtitle", card, "Sobreviví veinte rondas en el santuario.", false, 22f, p.ink, TextAlignmentOptions.Center,
                center, new Vector2(0f, 36f), new Vector2(460f, 32f));

            f.WaxButton("Play", card, "Jugar", center, new Vector2(0f, -36f), new Vector2(280f, 60f), 30f, flow.StartGame);
            f.InkButton("Quit", card, "Salir", center, new Vector2(0f, -106f), new Vector2(240f, 46f), 25f, flow.Quit);

            f.Text("Controls", card, "WASD moverse · Espacio saltar · Esc pausa", false, 17f, p.inkMuted, TextAlignmentOptions.Center,
                center, new Vector2(0f, -178f), new Vector2(460f, 26f)).fontStyle = FontStyles.Italic;

            // Sello azul del caballero en la esquina de la carta.
            var seal = f.Image("KnightSeal", card, UiSpriteId.Seal, p.waxBlue, new Vector2(1f, 1f), new Vector2(-30f, -24f), new Vector2(96f, 96f));
            seal.rectTransform.localRotation = Quaternion.Euler(0f, 0f, -12f);
            f.Image("KnightIcon", seal.rectTransform, UiSpriteId.IconShield, p.sealText, center, Vector2.zero, new Vector2(44f, 44f));
        }
    }
}
