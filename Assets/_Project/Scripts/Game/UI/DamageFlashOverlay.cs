using Opti.Core.Loop;
using UnityEngine;
using UnityEngine.UI;

namespace Opti.Game.UI
{
    /// <summary>
    /// Borde rojo al recibir daño, en su propio Canvas. Es el mejor ejemplo del patrón de
    /// <see cref="UiScreen"/>: el Canvas está apagado (cero draw calls) y sin lógica registrada salvo
    /// durante el desvanecimiento. La transparencia baja con <see cref="CanvasRenderer.SetAlpha"/>,
    /// que no reconstruye la malla.
    /// </summary>
    public sealed class DamageFlashOverlay : UiScreen
    {
        private readonly CanvasRenderer _renderer;
        private readonly float _duration;
        private float _elapsed;

        public DamageFlashOverlay(UiFactory f, Transform parent, IUpdateScheduler scheduler)
            : base(f.RootCanvas("DamageFlash", parent, 5, interactive: false), scheduler)
        {
            var image = f.StretchImage("Vignette", Content, UiSpriteId.Vignette, f.Palette.damageFlash);
            _renderer = image.canvasRenderer;
            _duration = Mathf.Max(0.05f, f.Skin.damageFlashDuration);
            // Pausable: si el golpe llega justo antes de una pausa, el borde se congela con el juego.
            EnableLogic(UpdateRegistration.EveryFrame(UpdateOrder.Ui));
        }

        public void Flash()
        {
            _elapsed = 0f;
            _renderer.SetAlpha(1f);
            Show();
        }

        public override void Tick(float deltaTime)
        {
            _elapsed += deltaTime;
            var t = _elapsed / _duration;
            if (t >= 1f)
            {
                Hide();
                return;
            }
            _renderer.SetAlpha(1f - t * t);
        }
    }
}
