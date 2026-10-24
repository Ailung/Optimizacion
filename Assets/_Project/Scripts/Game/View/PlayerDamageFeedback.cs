using Opti.Core.Events;
using Opti.Core.Loop;
using Opti.Game.Config;
using Opti.Game.Events;
using Opti.Game.Vfx;
using UnityEngine;

namespace Opti.Game.View
{
    /// <summary>
    /// Feedback visual del jugador al recibir daño: tinte rojo que se desvanece, parpadeo durante
    /// la invulnerabilidad y un efecto de impacto del pool. El tinte usa un MaterialPropertyBlock
    /// (no instancia materiales) y se quita al terminar, así el jugador vuelve al SRP Batcher.
    /// Fuera de un golpe el Tick sale en la primera línea.
    /// </summary>
    public sealed class PlayerDamageFeedback : IUpdatable
    {
        private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");

        private readonly Renderer[] _renderers;
        private readonly Color[] _baseColors;
        private readonly MaterialPropertyBlock _block = new MaterialPropertyBlock();
        private readonly DamageFeedbackSettings _settings;
        private readonly float _invulnerability;
        private readonly IVfxService _vfx;

        private float _flashTimer;
        private float _blinkTimer;
        private bool _tinted;

        public PlayerDamageFeedback(Transform playerView, PlayerConfig config, IVfxService vfx, IEventBus events,
            IUpdateScheduler scheduler)
        {
            _renderers = playerView.GetComponentsInChildren<Renderer>(true);
            _baseColors = new Color[_renderers.Length];
            for (var i = 0; i < _renderers.Length; i++)
            {
                var material = _renderers[i].sharedMaterial;
                _baseColors[i] = material != null && material.HasProperty(BaseColorId) ? material.GetColor(BaseColorId) : Color.white;
            }

            _settings = config.damageFeedback;
            _invulnerability = config.invulnerability;
            _vfx = vfx;

            events.Subscribe<PlayerDamaged>(OnDamaged);
            scheduler.Register(this, UpdateRegistration.EveryFrame(UpdateOrder.Vfx));
        }

        private void OnDamaged(PlayerDamaged e)
        {
            _flashTimer = _settings.flashDuration;
            _blinkTimer = _invulnerability;
            _vfx.Play(VfxKind.Hit, e.Position + Vector3.up);
        }

        public void Tick(float deltaTime)
        {
            if (_flashTimer <= 0f && _blinkTimer <= 0f)
                return;

            _flashTimer -= deltaTime;
            _blinkTimer -= deltaTime;
            if (_flashTimer <= 0f && _blinkTimer <= 0f)
            {
                Restore();
                return;
            }

            var flash = _settings.flashDuration > 0f ? Mathf.Clamp01(_flashTimer / _settings.flashDuration) : 0f;
            var visible = _blinkTimer <= 0f || _settings.blinkInterval <= 0f
                || Mathf.FloorToInt(_blinkTimer / _settings.blinkInterval) % 2 == 0;

            for (var i = 0; i < _renderers.Length; i++)
            {
                var renderer = _renderers[i];
                renderer.enabled = visible;
                if (flash > 0f)
                {
                    _block.SetColor(BaseColorId, Color.Lerp(_baseColors[i], _settings.flashColor, flash));
                    renderer.SetPropertyBlock(_block);
                }
                else if (_tinted)
                {
                    renderer.SetPropertyBlock(null);
                }
            }
            _tinted = flash > 0f;
        }

        private void Restore()
        {
            _flashTimer = 0f;
            _blinkTimer = 0f;
            _tinted = false;
            for (var i = 0; i < _renderers.Length; i++)
            {
                _renderers[i].enabled = true;
                _renderers[i].SetPropertyBlock(null);
            }
        }
    }
}
