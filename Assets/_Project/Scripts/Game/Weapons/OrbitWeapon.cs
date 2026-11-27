using System.Collections.Generic;
using Opti.Game.Combat;
using Opti.Game.Config;
using Opti.Game.Player;
using UnityEngine;

namespace Opti.Game.Weapons
{
    /// <summary>
    /// Orbes que giran alrededor del jugador y dañan a lo que tocan cada <c>cooldown</c> segundos.
    /// Las vistas se crean una sola vez al desbloquear o subir de nivel (no por frame). Cada vista mira hacia
    /// afuera y sobre todo hacia arriba (su +Z), así el frente de los escudos se ve desde la cámara cenital
    /// en todo el giro: con poca inclinación el escudo del lado lejano quedaba de canto (o de espaldas).
    /// </summary>
    public sealed class OrbitWeapon : WeaponBase
    {
        // Radio de golpe de cada escudo: el modelo mide 0,9 m de diámetro (antes 0,7, pegaba lejos del escudo).
        private const float OrbRadius = 0.5f;
        // Cuánto se inclina el frente de cada vista hacia arriba (1 = 45°; 2,5 ≈ 68°). La cámara mira 55° hacia
        // abajo: con 2,5 el escudo más lejano todavía muestra el frente (~55° respecto de la cámara).
        private const float FaceUpTilt = 2.5f;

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
            {
                var outward = Quaternion.AngleAxis(_angle + step * i, Vector3.up) * Vector3.forward;
                _orbs[i].SetPositionAndRotation(center + outward * Config.range,
                    Quaternion.LookRotation(outward + Vector3.up * FaceUpTilt, Vector3.up));
            }

            return base.Tick(deltaTime);
        }

        protected override void Fire()
        {
            var damage = Damage;
            for (var i = 0; i < _orbs.Count; i++)
                _combat.HitArea(_orbs[i].position, OrbRadius, damage);
        }

        protected override void OnLevelUp() => SyncOrbCount();

        private void SyncOrbCount()
        {
            while (_orbs.Count < Count && Config.projectilePrefab != null)
                _orbs.Add(Object.Instantiate(Config.projectilePrefab, _viewRoot).transform);
        }
    }
}
