using System.Collections.Generic;
using Opti.Game.Config;
using Opti.Game.Enemies;
using Opti.Game.Player;
using Opti.Game.Vfx;
using UnityEngine;

namespace Opti.Game.Weapons
{
    /// <summary>Con autoapuntado: cae un rayo sobre cada uno de los enemigos más cercanos, con daño en área.</summary>
    public sealed class LightningWeapon : WeaponBase
    {
        private const float StrikeRadius = 1.5f;

        private readonly IPlayerTarget _player;
        private readonly IEnemyRegistry _enemies;
        private readonly Combat.ICombatService _combat;
        private readonly IVfxService _vfx;
        private readonly List<EnemyEntity> _targets = new List<EnemyEntity>(4);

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
            var damage = Damage;
            // Se eligen los objetivos antes de dañar, para que un rayo no mate a uno y el siguiente lo busque de nuevo.
            _enemies.FindNearest(_player.Position, Config.range, Count, _targets);
            for (var i = 0; i < _targets.Count; i++)
            {
                var point = _targets[i].Position;
                _vfx.Play(VfxKind.Lightning, point);
                _combat.HitArea(point, StrikeRadius, damage);
            }
        }
    }
}
