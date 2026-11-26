using System.Collections.Generic;
using Opti.Core.Loop;
using Opti.Core.Pooling;
using Opti.Game.Progression;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Opti.Game.UI
{
    /// <summary>
    /// Elección de mejora al subir de nivel: hasta N cartas de pergamino sacadas de un pool.
    /// Su lógica (las teclas 1, 2, 3…) solo corre mientras la pantalla está visible; no es pausable
    /// porque el juego está en pausa justamente mientras se elige.
    /// </summary>
    public sealed class LevelUpScreen : UiScreen
    {
        private const float CardSpacing = 330f;
        private const float CardY = -34f;

        private readonly IUpgradeSelection _upgrades;
        private readonly UiRunStats _stats;
        private readonly ObjectPool<UpgradeCardView> _cards;
        private readonly List<UpgradeCardView> _shown;
        private readonly TextMeshProUGUI _subtitle;

        public LevelUpScreen(UiFactory f, Transform parent, IUpgradeSelection upgrades, UiRunStats stats, int maxOptions,
            IUpdateScheduler scheduler)
            : base(f.RootCanvas("LevelUp", parent, 10, interactive: true), scheduler)
        {
            _upgrades = upgrades;
            _stats = stats;
            var p = f.Palette;
            var center = new Vector2(0.5f, 0.5f);

            // El velo recibe los clics para que no lleguen a nada que esté detrás.
            f.StretchImage("Veil", Content, UiSpriteId.White, p.overlay).raycastTarget = true;
            f.StretchImage("Vignette", Content, UiSpriteId.Vignette, new Color(0f, 0f, 0f, 0.7f));

            var banner = f.Image("Banner", Content, UiSpriteId.Banner, Color.white, center, new Vector2(0f, 262f), new Vector2(560f, 104f)).rectTransform;
            f.Text("Title", banner, "¡Subiste de nivel!", true, 44f, p.ink, TextAlignmentOptions.Center, center, new Vector2(0f, 12f), new Vector2(480f, 52f));
            _subtitle = f.Text("Subtitle", banner, string.Empty, false, 19f, p.inkMuted, TextAlignmentOptions.Center, center, new Vector2(0f, -24f), new Vector2(480f, 26f));
            _subtitle.fontStyle = FontStyles.Italic;

            f.Text("Legend", Content, "Sello rojo: arma · Sello azul: pasiva", false, 18f, p.parchment, TextAlignmentOptions.Center,
                center, new Vector2(0f, -292f), new Vector2(600f, 26f)).fontStyle = FontStyles.Italic;

            var count = Mathf.Max(1, maxOptions);
            _shown = new List<UpgradeCardView>(count);
            _cards = new ObjectPool<UpgradeCardView>(() => new UpgradeCardView(f, Content, OnPick),
                onGet: c => c.SetVisible(true), onRelease: c => c.SetVisible(false), initialCapacity: count, maxSize: count);
            _cards.Prewarm(count);

            EnableLogic(UpdateRegistration.EveryFrame(UpdateOrder.Ui, pausable: false));
        }

        public void Offer(IReadOnlyList<UpgradeOption> options)
        {
            ReleaseCards();
            var count = options.Count;
            for (var i = 0; i < count; i++)
            {
                var card = _cards.Get();
                if (card == null)
                    break;
                card.Bind(i, options[i]);
                var x = (i - (count - 1) * 0.5f) * CardSpacing;
                card.Rect.anchoredPosition = new Vector2(x, i == (count - 1) / 2 && count % 2 == 1 ? CardY + 12f : CardY);
                // Las cartas de los costados se inclinan un poco, como apoyadas sobre la mesa.
                card.Rect.localRotation = Quaternion.Euler(0f, 0f, count > 1 ? -x / CardSpacing * 2f : 0f);
                _shown.Add(card);
            }

            _subtitle.SetText("Nivel {0} · elegí una mejora", _stats.Level);
            Show();
        }

        public void Close()
        {
            ReleaseCards();
            Hide();
        }

        public override void Tick(float deltaTime)
        {
            var keyboard = Keyboard.current;
            if (keyboard == null)
                return;
            if (keyboard.digit1Key.wasPressedThisFrame || keyboard.numpad1Key.wasPressedThisFrame) OnPick(0);
            else if (keyboard.digit2Key.wasPressedThisFrame || keyboard.numpad2Key.wasPressedThisFrame) OnPick(1);
            else if (keyboard.digit3Key.wasPressedThisFrame || keyboard.numpad3Key.wasPressedThisFrame) OnPick(2);
        }

        private void OnPick(int index)
        {
            if (index < _shown.Count)
                _upgrades.Choose(index);
        }

        private void ReleaseCards()
        {
            for (var i = 0; i < _shown.Count; i++)
                _cards.Release(_shown[i]);
            _shown.Clear();
        }
    }
}
