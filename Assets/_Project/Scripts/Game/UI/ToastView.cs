using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Opti.Game.UI
{
    /// <summary>
    /// Aviso flotante (tira de pergamino con un texto) que sube y se desvanece.
    /// La transparencia se cambia con <see cref="CanvasRenderer.SetAlpha"/>: no toca la malla,
    /// así que animarla no reconstruye el Canvas.
    /// </summary>
    public sealed class ToastView : PooledUiView
    {
        private readonly CanvasRenderer _backRenderer;
        private readonly CanvasRenderer _textRenderer;
        private readonly TextMeshProUGUI _label;

        public ToastView(UiFactory f, Transform parent)
            : base(f.Rect("Toast", parent, new Vector2(0.5f, 1f), Vector2.zero, new Vector2(290f, 34f)))
        {
            var back = Track(f.Image("Strip", Rect, UiSpriteId.Banner, Color.white, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(290f, 36f)));
            _label = Track(f.Text("Text", Rect, string.Empty, true, 18f, f.Palette.ink, TextAlignmentOptions.Center,
                new Vector2(0.5f, 0.5f), new Vector2(0f, 1f), new Vector2(256f, 30f)));
            _backRenderer = back.canvasRenderer;
            _textRenderer = _label.canvasRenderer;
        }

        /// <summary>Segundos desde que apareció.</summary>
        public float Age;
        public float BaseY;

        public void SetText(string text, Color color)
        {
            _label.text = text;
            _label.color = color;
        }

        /// <summary>Texto con un número (ej. "Ronda {0}"): SetText formatea sin crear strings.</summary>
        public void SetNumber(string format, int value, Color color)
        {
            _label.SetText(format, value);
            _label.color = color;
        }

        public void SetAlpha(float alpha)
        {
            _backRenderer.SetAlpha(alpha);
            _textRenderer.SetAlpha(alpha);
        }
    }
}
