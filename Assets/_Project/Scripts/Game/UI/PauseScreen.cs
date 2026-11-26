using Opti.Core.Loop;
using Opti.Core.Pooling;
using Opti.Game.Flow;
using Opti.Game.Waves;
using TMPro;
using UnityEngine;

namespace Opti.Game.UI
{
    /// <summary>
    /// Pausa como un libro abierto: en la página izquierda los botones, en la derecha el "diario de la partida"
    /// (ronda, tiempo, bajas, nivel) y el arsenal con sellos de su propio pool. Los textos se escriben una
    /// sola vez al abrirse; mientras está abierta no tiene lógica por frame.
    /// </summary>
    public sealed class PauseScreen : UiScreen
    {
        private const float SealSize = 52f;
        private const float SealStep = 88f;
        private const int SealsPerRow = 4;

        private readonly UiRunStats _stats;
        private readonly IRoundClock _clock;
        private readonly LoadoutModel _loadout;
        private readonly float _roundDuration;
        private readonly TextMeshProUGUI _round, _time, _kills, _level;
        private readonly ObjectPool<SealView> _seals;
        private readonly SealView[] _shownSeals;
        private readonly RectTransform _arsenal;
        private int _shownSealCount;

        public PauseScreen(UiFactory f, Transform parent, IGameFlow flow, UiRunStats stats, IRoundClock clock,
            LoadoutModel loadout, float roundDuration, IUpdateScheduler scheduler)
            : base(f.RootCanvas("Pause", parent, 20, interactive: true), scheduler)
        {
            _stats = stats;
            _clock = clock;
            _loadout = loadout;
            _roundDuration = roundDuration;
            var p = f.Palette;
            var center = new Vector2(0.5f, 0.5f);
            var topLeft = new Vector2(0f, 1f);
            var bottomLeft = new Vector2(0f, 0f);

            f.StretchImage("Veil", Content, UiSpriteId.White, p.overlay).raycastTarget = true;
            f.StretchImage("Vignette", Content, UiSpriteId.Vignette, new Color(0f, 0f, 0f, 0.75f));

            // Tapas de cuero (un sprite blanco teñido) y dos páginas de pergamino.
            var book = f.Image("Cover", Content, UiSpriteId.White, new Color32(74, 46, 28, 255), center, Vector2.zero, new Vector2(910f, 530f)).rectTransform;
            var leftPage = f.Image("LeftPage", book, UiSpriteId.Parchment, Color.white, center, new Vector2(-223f, 0f), new Vector2(450f, 512f)).rectTransform;
            var rightPage = f.Image("RightPage", book, UiSpriteId.Parchment, Color.white, center, new Vector2(223f, 0f), new Vector2(450f, 512f)).rectTransform;
            f.Image("Spine", book, UiSpriteId.White, new Color(0.27f, 0.16f, 0.07f, 0.45f), center, Vector2.zero, new Vector2(8f, 500f));

            // Página izquierda: título y botones.
            f.Text("Title", leftPage, "Pausa", true, 60f, p.ink, TextAlignmentOptions.Left, topLeft, new Vector2(219f, -84f), new Vector2(350f, 70f));
            f.Text("Subtitle", leftPage, "El santuario espera.", false, 20f, p.inkMuted, TextAlignmentOptions.Left, topLeft,
                new Vector2(219f, -132f), new Vector2(350f, 28f)).fontStyle = FontStyles.Italic;
            f.WaxButton("Resume", leftPage, "Reanudar", topLeft, new Vector2(219f, -206f), new Vector2(350f, 58f), 27f, flow.TogglePause);
            f.InkButton("Restart", leftPage, "Reiniciar", topLeft, new Vector2(219f, -272f), new Vector2(330f, 48f), 25f, flow.Restart);
            f.InkButton("Quit", leftPage, "Salir", topLeft, new Vector2(219f, -330f), new Vector2(330f, 48f), 25f, flow.Quit);
            f.Text("Hint", leftPage, "Esc reanuda · WASD moverse · Espacio saltar", false, 16f, p.inkMuted, TextAlignmentOptions.Left,
                bottomLeft, new Vector2(219f, 46f), new Vector2(350f, 24f)).fontStyle = FontStyles.Italic;

            // Página derecha: diario de la partida.
            f.Text("Journal", rightPage, "Diario de la partida", true, 29f, p.ink, TextAlignmentOptions.Left, topLeft, new Vector2(221f, -66f), new Vector2(360f, 36f));
            _round = StatRow(f, rightPage, "Ronda", 0, 0);
            _time = StatRow(f, rightPage, "Tiempo", 1, 0);
            _kills = StatRow(f, rightPage, "Bajas", 0, 1);
            _level = StatRow(f, rightPage, "Nivel", 1, 1);
            f.Text("ArsenalTitle", rightPage, "Arsenal", true, 23f, p.inkMuted, TextAlignmentOptions.Left, topLeft, new Vector2(221f, -230f), new Vector2(360f, 30f));

            _arsenal = f.Rect("Arsenal", rightPage, topLeft, new Vector2(221f, -300f), new Vector2(360f, 120f));
            var capacity = loadout.Capacity;
            _shownSeals = new SealView[capacity];
            _seals = new ObjectPool<SealView>(() => new SealView(f, _arsenal, SealSize, SealStep - 4f),
                onGet: s => s.SetVisible(true), onRelease: s => s.SetVisible(false), initialCapacity: capacity, maxSize: capacity);
            _seals.Prewarm(capacity);
        }

        protected override void OnShow()
        {
            var round = Mathf.Max(1, _clock.Round);
            var elapsed = Mathf.Max(0, Mathf.FloorToInt((round - 1) * _roundDuration + (_roundDuration - _clock.TimeLeft)));
            _round.SetText("{0} de {1}", round, _clock.TotalRounds);
            _time.SetText("{0}:{1:00}", elapsed / 60, elapsed % 60);
            _kills.SetText("{0}", _stats.Kills);
            _level.SetText("{0}", _stats.Level);
            RebuildArsenal();
        }

        private void RebuildArsenal()
        {
            for (var i = 0; i < _shownSealCount; i++)
                _seals.Release(_shownSeals[i]);
            _shownSealCount = 0;

            // Filas de 4: con el tope por defecto (arma inicial + 5 mejoras) son dos filas.
            for (var i = 0; i < _loadout.Count && i < _shownSeals.Length; i++)
            {
                var seal = _seals.Get();
                if (seal == null)
                    break;
                seal.Bind(_loadout[i]);
                var column = i % SealsPerRow;
                var row = i / SealsPerRow;
                seal.Rect.anchoredPosition = new Vector2((column - (SealsPerRow - 1) * 0.5f) * SealStep, 30f - row * 96f);
                _shownSeals[_shownSealCount++] = seal;
            }
        }

        /// <summary>Renglón "Rótulo ....... valor" del diario. Devuelve el texto del valor.</summary>
        private static TextMeshProUGUI StatRow(UiFactory f, Transform page, string label, int column, int row)
        {
            var p = f.Palette;
            var topLeft = new Vector2(0f, 1f);
            var x = 41f + column * 190f + 85f;
            var y = -120f - row * 44f;
            f.Text(label, page, label, false, 20f, p.inkMuted, TextAlignmentOptions.Left, topLeft, new Vector2(x, y), new Vector2(170f, 28f));
            f.Image("Rule", page, UiSpriteId.White, new Color(p.inkMuted.r, p.inkMuted.g, p.inkMuted.b, 0.5f), topLeft,
                new Vector2(x, y - 15f), new Vector2(170f, 1.5f));
            var value = f.Text("Value", page, string.Empty, false, 20f, p.ink, TextAlignmentOptions.Right, topLeft, new Vector2(x, y), new Vector2(170f, 28f));
            value.fontStyle = FontStyles.Bold;
            return value;
        }
    }
}
