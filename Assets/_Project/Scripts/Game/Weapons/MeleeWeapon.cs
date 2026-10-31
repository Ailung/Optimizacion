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
    /// La hoja (projectilePrefab del config) se crea una sola vez y se reutiliza en cada golpe:
    /// barre el arco con una curva ease-out y deja un trail.
    /// </summary>
    public sealed class MeleeWeapon : WeaponBase
    {
        private const float ConeMinDot = 0f; // 180 grados
        private const float AcquireRangeMultiplier = 2.5f;
        private const float SwingArcDegrees = 180f;
        private const float SwingDuration = 0.18f;
        // Tiempo extra con la hoja oculta pero activa, para que el trail termine de desvanecerse.
        private const float TrailFadeTime = 0.2f;

        private readonly IPlayerTarget _player;
        private readonly IEnemyRegistry _enemies;
        private readonly ICombatService _combat;
        private readonly IVfxService _vfx;

        private readonly GameObject _blade;
        private readonly Transform _bladeTransform;
        private readonly Renderer[] _bladeRenderers;
        private readonly TrailRenderer _trail;
        private float _swingTime = -1f;
        private float _swingYaw;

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

            _blade = Object.Instantiate(config.projectilePrefab, viewRoot);
            _bladeTransform = _blade.transform;
            _bladeRenderers = _blade.GetComponentsInChildren<MeshRenderer>(true);
            _trail = _blade.GetComponentInChildren<TrailRenderer>(true);
            _blade.SetActive(false);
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
            if (_blade == null)
                return;

            _swingYaw = Quaternion.LookRotation(facing, Vector3.up).eulerAngles.y;
            _swingTime = 0f;
            // El largo de la hoja acompaña al rango, que crece con el nivel.
            _bladeTransform.localScale = new Vector3(1f, 1f, Range);
            PlaceBlade(0f);
            SetBladeVisible(true);
            _blade.SetActive(true);

            if (_trail != null)
            {
                _trail.Clear();
                _trail.emitting = true;
            }
        }

        private void AnimateSwing(float deltaTime)
        {
            if (_swingTime < 0f)
                return;

            _swingTime += deltaTime;
            if (_swingTime <= SwingDuration)
            {
                // Ease-out cúbico: arranca rápido y frena al final del arco.
                var t = 1f - Mathf.Pow(1f - _swingTime / SwingDuration, 3f);
                PlaceBlade(t);
                return;
            }

            if (_trail != null && _trail.emitting)
            {
                _trail.emitting = false;
                SetBladeVisible(false);
            }

            if (_swingTime >= SwingDuration + TrailFadeTime)
            {
                _swingTime = -1f;
                _blade.SetActive(false);
            }
        }

        private void PlaceBlade(float t)
        {
            var yaw = _swingYaw + Mathf.Lerp(-SwingArcDegrees * 0.5f, SwingArcDegrees * 0.5f, t);
            _bladeTransform.SetPositionAndRotation(_player.Position, Quaternion.Euler(0f, yaw, 0f));
        }

        private void SetBladeVisible(bool visible)
        {
            for (var i = 0; i < _bladeRenderers.Length; i++)
                _bladeRenderers[i].enabled = visible;
        }
    }
}
