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
    /// </summary>
    public sealed class MeleeWeapon : WeaponBase
    {
        private const float ConeMinDot = 0f; // 180 grados
        private const float AcquireRangeMultiplier = 2.5f;

        private readonly IPlayerTarget _player;
        private readonly ICombatService _combat;
        private readonly IVfxService _vfx;

        private readonly IEnemyRegistry _enemies;

        public MeleeWeapon(WeaponConfig config, PlayerStats stats, IPlayerTarget player, IEnemyRegistry enemies,
            ICombatService combat, IVfxService vfx)
            : base(config, stats)
        {
            _player = player;
            _enemies = enemies;
            _combat = combat;
            _vfx = vfx;
        }

        private float Range => Config.range * (1f + 0.1f * (Level - 1));

        protected override void Fire()
        {
            var origin = _player.Position;
            var facing = AutoAim.DirectionTo(_enemies.FindNearest(origin, Range * AcquireRangeMultiplier), origin, _player.Facing);
            _combat.HitCone(origin, facing, Range, ConeMinDot, Damage);
            _vfx.Play(VfxKind.Slash, origin + Vector3.up + facing * (Range * 0.5f), Quaternion.LookRotation(facing, Vector3.up));
        }
    }
}
