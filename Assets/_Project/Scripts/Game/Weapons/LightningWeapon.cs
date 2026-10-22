using Opti.Game.Config;
using Opti.Game.Enemies;
using Opti.Game.Player;
using Opti.Game.Vfx;
using UnityEngine;

namespace Opti.Game.Weapons
{
    /// <summary>Cae un rayo sobre enemigos al azar cerca del jugador, con daño en área.</summary>
    public sealed class LightningWeapon : WeaponBase
    {
        private const float StrikeRadius = 1.5f;

        private readonly IPlayerTarget _player;
        private readonly IEnemyRegistry _enemies;
        private readonly Combat.ICombatService _combat;
        private readonly IVfxService _vfx;

        public LightningWeapon(WeaponConfig config, PlayerStats stats, IPlayerTarget player, IEnemyRegistry enemies,
            Combat.ICombatService combat, IVfxService vfx)
            : base(config, stats)
        {
            _player = player;
            _enemies = enemies;
            _combat = combat;
            _vfx = vfx;
        }

        protected override void Fire()
        {
            var count = Count;
            var damage = Damage;
            for (var i = 0; i < count; i++)
            {
                var target = _enemies.FindRandom(_player.Position, Config.range);
                if (target == null)
                    return;

                var point = target.Position;
                _vfx.Play(VfxKind.Lightning, point);
                _combat.HitArea(point, StrikeRadius, damage);
            }
        }
    }
}
