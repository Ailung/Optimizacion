using Opti.Game.Combat;
using Opti.Game.Config;
using Opti.Game.Enemies;
using Opti.Game.Player;
using Opti.Game.Vfx;
using UnityEngine;

namespace Opti.Game.Weapons
{
    /// <summary>
    /// Ataque inicial: tajo automático en semicírculo. Con autoapuntado: se orienta hacia el enemigo
    /// más cercano dentro del rango de adquisición; si no hay ninguno, golpea hacia donde mira el jugador.
    /// La vista (projectilePrefab del config) es una media luna de radio 1 centrada en +Z que se crea una sola
    /// vez y se reutiliza: se escala al rango del golpe (muestra el área real de daño) y el shader
    /// <c>Opti/SlashArc</c> la "dibuja" de punta a punta. El avance y el desvanecido se pasan con un
    /// MaterialPropertyBlock reutilizado: sin TrailRenderer, sin materiales nuevos y sin alocaciones por frame.
    /// </summary>
    public sealed class MeleeWeapon : WeaponBase
    {
        private const float ConeMinDot = 0f; // 180 grados
        private const float AcquireRangeMultiplier = 2.5f;
        private const float SwingDuration = 0.18f;
        // Tiempo que tarda la media luna en desvanecerse después del barrido.
        private const float FadeDuration = 0.2f;

        private static readonly int ProgressId = Shader.PropertyToID("_Progress");
        private static readonly int FadeId = Shader.PropertyToID("_Fade");

        private readonly IPlayerTarget _player;
        private readonly IEnemyRegistry _enemies;
        private readonly ICombatService _combat;
        private readonly IVfxService _vfx;

        private readonly GameObject _arc;
        private readonly Transform _arcTransform;
        private readonly Renderer[] _arcRenderers;
        private readonly MaterialPropertyBlock _block = new MaterialPropertyBlock();
        private float _swingTime = -1f;
        private Quaternion _swingRotation;

        public MeleeWeapon(WeaponConfig config, PlayerStats stats, IPlayerTarget player, IEnemyRegistry enemies,
            ICombatService combat, IVfxService vfx, Transform viewRoot)
            : base(config, stats)
        {
            _player = player;
            _enemies = enemies;
            _combat = combat;
            _vfx = vfx;

            if (config.projectilePrefab == null)
                return;

            _arc = Object.Instantiate(config.projectilePrefab, viewRoot);
            _arcTransform = _arc.transform;
            _arcRenderers = _arc.GetComponentsInChildren<Renderer>(true);
            _arc.SetActive(false);
        }

        private float Range => Config.range * (1f + 0.1f * (Level - 1));

        public override bool Tick(float deltaTime)
        {
            AnimateSwing(deltaTime);
            return base.Tick(deltaTime);
        }

        protected override void Fire()
        {
            var origin = _player.Position;
            var facing = AutoAim.DirectionTo(_enemies.FindNearest(origin, Range * AcquireRangeMultiplier), origin, _player.Facing);
            _combat.HitCone(origin, facing, Range, ConeMinDot, Damage);
            _vfx.Play(VfxKind.Slash, origin + Vector3.up + facing * (Range * 0.5f), Quaternion.LookRotation(facing, Vector3.up));
            StartSwing(facing);
        }

        private void StartSwing(Vector3 facing)
        {
            if (_arc == null)
                return;

            _swingRotation = Quaternion.LookRotation(facing, Vector3.up);
            _swingTime = 0f;
            // El radio de la media luna es el rango del golpe, que crece con el nivel.
            var range = Range;
            _arcTransform.localScale = new Vector3(range, 1f, range);
            _arcTransform.SetPositionAndRotation(_player.Position, _swingRotation);
            ApplyLook(0f, 1f);
            _arc.SetActive(true);
        }

        private void AnimateSwing(float deltaTime)
        {
            if (_swingTime < 0f)
                return;

            _swingTime += deltaTime;
            // Acompaña al jugador mientras dura el golpe, sin girar.
            _arcTransform.SetPositionAndRotation(_player.Position, _swingRotation);

            if (_swingTime <= SwingDuration)
            {
                // Ease-out cúbico: arranca rápido y frena al final del arco.
                var t = 1f - Mathf.Pow(1f - _swingTime / SwingDuration, 3f);
                ApplyLook(t, 1f);
                return;
            }

            var fade = 1f - (_swingTime - SwingDuration) / FadeDuration;
            if (fade > 0f)
            {
                ApplyLook(1f, fade);
                return;
            }

            _swingTime = -1f;
            _arc.SetActive(false);
        }

        private void ApplyLook(float progress, float fade)
        {
            _block.SetFloat(ProgressId, progress);
            _block.SetFloat(FadeId, fade);
            for (var i = 0; i < _arcRenderers.Length; i++)
                _arcRenderers[i].SetPropertyBlock(_block);
        }
    }
}
