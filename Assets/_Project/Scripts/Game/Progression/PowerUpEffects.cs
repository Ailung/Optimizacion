using Opti.Core.Events;
using Opti.Game.Combat;
using Opti.Game.Config;
using Opti.Game.Events;
using Opti.Game.Player;
using Opti.Game.Vfx;
using UnityEngine;

namespace Opti.Game.Progression
{
    /// <summary>
    /// Efectos de los pergaminos, que se aplican al tomarlos. Aplica directamente los que dependen del jugador
    /// (escudo, agua bendita) y publica eventos para los que viven en otro sistema:
    /// <see cref="PowerUpUsed"/> (el imán lo escucha PickupSystem) y <see cref="EnemiesFrozen"/> (EnemySystem).
    /// No tiene Tick.
    /// </summary>
    public sealed class PowerUpEffects : IPowerUpEffects
    {
        private readonly PowerUpSettings _settings;
        private readonly float _shieldDuration;
        private readonly IPlayerTarget _player;
        private readonly ICombatService _combat;
        private readonly IVfxService _vfx;
        private readonly IEventBus _events;

        public PowerUpEffects(LootConfig loot, IPlayerTarget player, ICombatService combat, IVfxService vfx,
            IEventBus events)
        {
            _settings = loot != null && loot.powerUps != null ? loot.powerUps : new PowerUpSettings();
            _shieldDuration = loot != null ? loot.shieldDuration : 6f;
            _player = player;
            _combat = combat;
            _vfx = vfx;
            _events = events;
        }

        public void Apply(PickupKind kind)
        {
            if (kind == PickupKind.None)
                return;
            var position = _player.Position;

            switch (kind)
            {
                case PickupKind.Shield:
                    _player.GrantShield(_shieldDuration);
                    break;
                case PickupKind.HolyWater:
                    _combat.HitArea(position, _settings.holyWaterRadius, _settings.holyWaterDamage);
                    _vfx.Play(VfxKind.HolyBurst, position + Vector3.up * 0.3f);
                    break;
                case PickupKind.Hourglass:
                    _events.Publish(new EnemiesFrozen { Duration = _settings.freezeDuration });
                    break;
                // Magnet: lo aplica PickupSystem al recibir PowerUpUsed.
            }

            _events.Publish(new PowerUpUsed { Kind = kind, Position = position });
        }
    }
}
