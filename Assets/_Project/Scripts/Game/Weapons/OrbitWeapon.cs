using System.Collections.Generic;
using Opti.Game.Combat;
using Opti.Game.Config;
using Opti.Game.Player;
using UnityEngine;

namespace Opti.Game.Weapons
{
    /// <summary>
    /// Orbes que giran alrededor del jugador y dañan a lo que tocan cada <c>cooldown</c> segundos.
    /// Las vistas se crean una sola vez al desbloquear o subir de nivel (no por frame).
    /// </summary>
    public sealed class OrbitWeapon : WeaponBase
    {
        private const float OrbRadius = 0.7f;

        private readonly IPlayerTarget _player;
        private readonly ICombatService _combat;
        private readonly Transform _viewRoot;
        private readonly List<Transform> _orbs = new List<Transform>(8);
        private float _angle;

        public OrbitWeapon(WeaponConfig config, PlayerStats stats, IPlayerTarget player, ICombatService combat, Transform viewRoot)
            : base(config, stats)
        {
            _player = player;
            _combat = combat;
            _viewRoot = viewRoot;
            SyncOrbCount();
        }

        public override bool Tick(float deltaTime)
        {
            _angle += Config.speed * deltaTime;
            var center = _player.Position + Vector3.up;
            var step = 360f / _orbs.Count;
            for (var i = 0; i < _orbs.Count; i++)
                _orbs[i].position = OrbPosition(center, _angle + step * i);

            return base.Tick(deltaTime);
        }

        protected override void Fire()
        {
            var damage = Damage;
            for (var i = 0; i < _orbs.Count; i++)
                _combat.HitArea(_orbs[i].position, OrbRadius, damage);
        }

        protected override void OnLevelUp() => SyncOrbCount();

        private Vector3 OrbPosition(Vector3 center, float angleDegrees)
            => center + Quaternion.AngleAxis(angleDegrees, Vector3.up) * Vector3.forward * Config.range;

        private void SyncOrbCount()
        {
            while (_orbs.Count < Count && Config.projectilePrefab != null)
                _orbs.Add(Object.Instantiate(Config.projectilePrefab, _viewRoot).transform);
        }
    }
}
