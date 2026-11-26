using Opti.Core.Events;
using Opti.Core.Loop;
using Opti.Game.Combat;
using Opti.Game.Config;
using Opti.Game.Events;
using Opti.Game.Input;
using Opti.Game.Player;
using Opti.Game.Vfx;
using UnityEngine;

namespace Opti.Game.Progression
{
    /// <summary>
    /// La ranura del pergamino: guarda uno y lo usa al apretar Q. Aplica directamente los efectos que dependen
    /// del jugador (escudo, agua bendita) y publica eventos para los que viven en otro sistema:
    /// <see cref="PowerUpUsed"/> (el imán lo escucha PickupSystem) y <see cref="EnemiesFrozen"/> (EnemySystem).
    /// Pausable: en pausa Q no hace nada.
    /// </summary>
    public sealed class PowerUpSlot : IPowerUpSlot, IUpdatable
    {
        private readonly PowerUpSettings _settings;
        private readonly float _shieldDuration;
        private readonly IPlayerInput _input;
        private readonly IPlayerTarget _player;
        private readonly ICombatService _combat;
        private readonly IVfxService _vfx;
        private readonly IEventBus _events;

        public PowerUpSlot(LootConfig loot, IPlayerInput input, IPlayerTarget player, ICombatService combat,
            IVfxService vfx, IEventBus events, IUpdateScheduler scheduler)
        {
            _settings = loot != null && loot.powerUps != null ? loot.powerUps : new PowerUpSettings();
            _shieldDuration = loot != null ? loot.shieldDuration : 6f;
            _input = input;
            _player = player;
            _combat = combat;
            _vfx = vfx;
            _events = events;
            scheduler.Register(this, UpdateRegistration.EveryFrame(UpdateOrder.Pickups));
        }

        public PickupKind Stored { get; private set; }

        public void Tick(float deltaTime)
        {
            if (Stored != PickupKind.None && _player.IsAlive && _input.UsePowerUpPressed)
                Use();
        }

        public void Store(PickupKind kind)
        {
            if (kind == PickupKind.None)
                return;
            if (Stored != PickupKind.None)
                Use();
            Stored = kind;
            _events.Publish(new PowerUpStored { Kind = kind });
        }

        private void Use()
        {
            var kind = Stored;
            Stored = PickupKind.None;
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
