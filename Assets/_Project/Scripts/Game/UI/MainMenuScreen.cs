using Opti.Core.Loop;
using Opti.Game.Config;
using Opti.Game.Flow;
using TMPro;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;

namespace Opti.Game.UI
{
    /// <summary>
    /// Menú inicial: una carta de pergamino sobre el juego oscurecido, con una ficha por mapa y un botón de lacre
    /// para jugar. La ficha del mapa actual queda marcada con el marco azul; tocar otra carga su escena, que vuelve
    /// a abrir este menú con su ficha marcada (y el mapa nuevo de fondo). Todo se arma una vez en el constructor:
    /// no tiene lógica por frame.
    /// </summary>
    public sealed class MainMenuScreen : UiScreen
    {
        private const float MapCardWidth = 340f;
        private const float MapCardHeight = 230f;
        private const float MapCardGap = 26f;

        public MainMenuScreen(UiFactory f, Transform parent, IGameFlow flow, MapEntry[] maps, string currentScene,
            IUpdateScheduler scheduler)
            : base(f.RootCanvas("MainMenu", parent, 40, interactive: true), scheduler)
        {
            var p = f.Palette;
            var center = new Vector2(0.5f, 0.5f);
            f.StretchImage("Veil", Content, UiSpriteId.White, p.overlay);
            f.StretchImage("Vignette", Content, UiSpriteId.Vignette, new Color(0f, 0f, 0f, 0.8f));

            // Con un solo mapa (o ninguno) se mantiene la carta chica de siempre.
            var withMaps = maps != null && maps.Length >= 2;
            var cardSize = withMaps
                ? new Vector2(Mathf.Max(820f, maps.Length * (MapCardWidth + MapCardGap) + 80f), 650f)
                : new Vector2(540f, 470f);
            var top = cardSize.y * 0.5f;

            var card = f.Image("Charter", Content, UiSpriteId.Parchment, Color.white, center, Vector2.zero, cardSize).rectTransform;
            card.localRotation = Quaternion.Euler(0f, 0f, -0.6f);
            f.Image("Border", card, UiSpriteId.InkFrame, p.inkMuted, center, Vector2.zero, cardSize - new Vector2(50f, 50f));

            f.Text("Kicker", card, "Crónica de", false, 21f, p.inkMuted, TextAlignmentOptions.Center, center,
                new Vector2(0f, top - 67f), new Vector2(460f, 30f)).fontStyle = FontStyles.Italic;
            f.Text("Title", card, "Opti Survivors", true, 62f, p.ink, TextAlignmentOptions.Center, center,
                new Vector2(0f, top - 117f), new Vector2(480f, 72f));
            f.Image("Divider", card, UiSpriteId.Divider, Color.white, center, new Vector2(0f, top - 163f), new Vector2(240f, 22f));
            f.Text("Subtitle", card, withMaps ? "Elegí dónde resistir las veinte rondas." : "Sobreviví veinte rondas en el santuario.",
                false, 22f, p.ink, TextAlignmentOptions.Center, center, new Vector2(0f, top - 199f), new Vector2(560f, 32f));

            var buttonsY = -36f;
            if (withMaps)
            {
                var rowY = top - 350f;
                var step = MapCardWidth + MapCardGap;
                for (var i = 0; i < maps.Length; i++)
                {
                    var x = (i - (maps.Length - 1) * 0.5f) * step;
                    MapCard(f, card, maps[i], maps[i].sceneName == currentScene, flow, new Vector2(x, rowY));
                }
                buttonsY = rowY - MapCardHeight * 0.5f - 52f;
            }

            if (withMaps)
            {
                // Jugar y Salir lado a lado, como en el diseño elegido (opción A).
                f.WaxButton("Play", card, "Jugar", center, new Vector2(-80f, buttonsY), new Vector2(280f, 60f), 30f, flow.StartGame);
                f.InkButton("Quit", card, "Salir", center, new Vector2(150f, buttonsY), new Vector2(140f, 46f), 25f, flow.Quit);
            }
            else
            {
                f.WaxButton("Play", card, "Jugar", center, new Vector2(0f, buttonsY), new Vector2(280f, 60f), 30f, flow.StartGame);
                f.InkButton("Quit", card, "Salir", center, new Vector2(0f, buttonsY - 70f), new Vector2(240f, 46f), 25f, flow.Quit);
            }

            f.Text("Controls", card, "WASD moverse · Espacio saltar · Esc pausa", false, 17f, p.inkMuted, TextAlignmentOptions.Center,
                center, new Vector2(0f, -top + 57f), new Vector2(460f, 26f)).fontStyle = FontStyles.Italic;

            // Sello azul del caballero en la esquina de la carta.
            var seal = f.Image("KnightSeal", card, UiSpriteId.Seal, p.waxBlue, new Vector2(1f, 1f), new Vector2(-30f, -24f), new Vector2(96f, 96f));
            seal.rectTransform.localRotation = Quaternion.Euler(0f, 0f, -12f);
            f.Image("KnightIcon", seal.rectTransform, UiSpriteId.IconShield, p.sealText, center, Vector2.zero, new Vector2(44f, 44f));
        }

        /// <summary>
        /// Ficha de un mapa: plano, nombre y descripción sobre pergamino. La del mapa actual va más clara y con marco
        /// azul; las demás, un poco oscurecidas, y al tocarlas cargan su escena.
        /// </summary>
        private static void MapCard(UiFactory f, RectTransform parent, MapEntry map, bool current, IGameFlow flow, Vector2 position)
        {
            var p = f.Palette;
            var center = new Vector2(0.5f, 0.5f);
            var size = new Vector2(MapCardWidth, MapCardHeight);
            var sceneName = map.sceneName;
            var button = f.Button($"Map_{sceneName}", parent, UiSpriteId.Parchment,
                current ? Color.white : new Color(0.86f, 0.8f, 0.7f, 1f), center, position, size,
                current ? null : (UnityAction)(() => flow.LoadMap(sceneName)));
            ((Image)button.targetGraphic).type = Image.Type.Sliced;
            var rect = (RectTransform)button.transform;

            f.Image("Frame", rect, UiSpriteId.InkFrame, current ? p.waxBlue : p.inkMuted, center, Vector2.zero, size - new Vector2(14f, 14f));
            if (map.preview != null)
                f.Image("Preview", rect, map.preview, Color.white, center, new Vector2(0f, 44f), new Vector2(MapCardWidth - 60f, 96f));
            else
                f.Image("Preview", rect, UiSpriteId.White, new Color(p.inkMuted.r, p.inkMuted.g, p.inkMuted.b, 0.25f),
                    center, new Vector2(0f, 44f), new Vector2(MapCardWidth - 60f, 96f));

            f.Text("Name", rect, map.displayName, true, 30f, p.ink, TextAlignmentOptions.Center, center,
                new Vector2(0f, -30f), new Vector2(MapCardWidth - 30f, 36f));
            f.Text("Description", rect, map.description, false, 17f, p.inkMuted, TextAlignmentOptions.Top, center,
                new Vector2(0f, -80f), new Vector2(MapCardWidth - 40f, 52f));

        }
    }
}
