using System;
using System.Collections.Generic;
using Opti.Core.Events;
using Opti.Core.Loop;
using Opti.Game.Combat;
using Opti.Game.Config;
using Opti.Game.Enemies;
using Opti.Game.Events;
using Opti.Game.Player;
using Opti.Game.Projectiles;
using Opti.Game.Vfx;
using UnityEngine;

namespace Opti.Game.Weapons
{
    public interface IWeaponInventory
    {
        IWeapon Find(WeaponConfig config);
        void Add(WeaponConfig config);
    }

    /// <summary>Tickea todas las armas del jugador y crea las nuevas a partir de su config (factory).</summary>
    public sealed class WeaponSystem : IUpdatable, IWeaponInventory
    {
        private readonly List<IWeapon> _weapons = new List<IWeapon>(8);
        private readonly PlayerStats _stats;
        private readonly IPlayerTarget _player;
        private readonly ICombatService _combat;
        private readonly IEnemyRegistry _enemies;
        private readonly IProjectileSpawner _projectiles;
        private readonly IVfxService _vfx;
        private readonly IEventBus _events;
        private readonly Transform _viewRoot;

        public WeaponSystem(PlayerStats stats, IPlayerTarget player, ICombatService combat, IEnemyRegistry enemies,
            IProjectileSpawner projectiles, IVfxService vfx, IEventBus events, Transform viewRoot, IUpdateScheduler scheduler)
        {
            _stats = stats;
            _player = player;
            _combat = combat;
            _enemies = enemies;
            _projectiles = projectiles;
            _vfx = vfx;
            _events = events;
            _viewRoot = viewRoot;
            scheduler.Register(this, UpdateRegistration.EveryFrame(UpdateOrder.Combat));
        }

        public void Tick(float deltaTime)
        {
            if (!_player.IsAlive)
                return;
            for (var i = 0; i < _weapons.Count; i++)
            {
                var weapon = _weapons[i];
                if (weapon.Tick(deltaTime))
                    _events.Publish(new WeaponFired { Kind = weapon.Config.kind, Position = _player.Position });
            }
        }

        public IWeapon Find(WeaponConfig config)
        {
            for (var i = 0; i < _weapons.Count; i++)
                if (_weapons[i].Config == config)
                    return _weapons[i];
            return null;
        }

        public void Add(WeaponConfig config)
        {
            if (Find(config) == null)
                _weapons.Add(Create(config));
        }

        private IWeapon Create(WeaponConfig config)
        {
            switch (config.kind)
            {
                case WeaponKind.Melee: return new MeleeWeapon(config, _stats, _player, _enemies, _combat, _vfx, _viewRoot);
                case WeaponKind.Knife: return new KnifeWeapon(config, _stats, _player, _enemies, _projectiles);
                case WeaponKind.Orbit: return new OrbitWeapon(config, _stats, _player, _combat, _viewRoot);
                case WeaponKind.Lightning: return new LightningWeapon(config, _stats, _player, _enemies, _combat, _vfx);
                default: throw new ArgumentOutOfRangeException(nameof(config), config.kind, "Tipo de arma sin implementar.");
            }
        }
    }
}
