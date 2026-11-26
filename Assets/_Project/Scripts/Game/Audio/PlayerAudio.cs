using System;
using Opti.Core.Collections;
using Opti.Core.Events;
using Opti.Game.Config;
using Opti.Game.Events;
using Opti.Game.Player;
using UnityEngine;

namespace Opti.Game.Audio
{
    /// <summary>
    /// Traduce los eventos del jugador a sonidos. Ningún sistema de gameplay conoce al audio:
    /// solo publican eventos, y esta clase decide qué suena (patrón Observer).
    /// Los cues se registran una vez en el constructor; cada evento cuesta O(1).
    /// </summary>
    public sealed class PlayerAudio : IDisposable
    {
        private readonly ISoundPlayer _sounds;
        private readonly IPlayerTarget _player;
        private readonly IEventBus _events;

        private readonly SoundHandle _hurt;
        private readonly SoundHandle _death;
        private readonly SoundHandle _jump;
        private readonly SoundHandle _levelUp;
        private readonly SoundHandle _pickupExperience;
        private readonly SoundHandle _pickupHeal;
        private readonly SoundHandle _powerUpStored;
        private readonly SoundHandle _powerUpUsed;
        private readonly SoundHandle[] _weapons;

        public PlayerAudio(PlayerSoundSet set, ISoundPlayer sounds, IPlayerTarget player, IEventBus events)
        {
            if (set == null) throw new ArgumentNullException(nameof(set));
            _sounds = sounds ?? throw new ArgumentNullException(nameof(sounds));
            _player = player ?? throw new ArgumentNullException(nameof(player));
            _events = events ?? throw new ArgumentNullException(nameof(events));

            _hurt = sounds.Register(set.hurt);
            _death = sounds.Register(set.death);
            _jump = sounds.Register(set.jump);
            _levelUp = sounds.Register(set.levelUp);
            _pickupExperience = sounds.Register(set.pickupExperience);
            _pickupHeal = sounds.Register(set.pickupHeal);
            _powerUpStored = sounds.Register(set.powerUpStored);
            _powerUpUsed = sounds.Register(set.powerUpUsed);
            _weapons = RegisterWeapons(set.weapons, sounds);

            events.Subscribe<PlayerDamaged>(OnDamaged);
            events.Subscribe<PlayerDied>(OnDied);
            events.Subscribe<PlayerJumped>(OnJumped);
            events.Subscribe<LevelUpReached>(OnLevelUp);
            events.Subscribe<PickupCollected>(OnPickup);
            events.Subscribe<PowerUpStored>(OnPowerUpStored);
            events.Subscribe<PowerUpUsed>(OnPowerUpUsed);
            events.Subscribe<WeaponFired>(OnWeaponFired);
        }

        public void Dispose()
        {
            _events.Unsubscribe<PlayerDamaged>(OnDamaged);
            _events.Unsubscribe<PlayerDied>(OnDied);
            _events.Unsubscribe<PlayerJumped>(OnJumped);
            _events.Unsubscribe<LevelUpReached>(OnLevelUp);
            _events.Unsubscribe<PickupCollected>(OnPickup);
            _events.Unsubscribe<PowerUpStored>(OnPowerUpStored);
            _events.Unsubscribe<PowerUpUsed>(OnPowerUpUsed);
            _events.Unsubscribe<WeaponFired>(OnWeaponFired);
        }

        private void OnDamaged(PlayerDamaged e) => _sounds.Play(_hurt, e.Position);
        private void OnDied(PlayerDied _) => _sounds.Play(_death, _player.Position);
        private void OnJumped(PlayerJumped e) => _sounds.Play(_jump, e.Position);
        private void OnLevelUp(LevelUpReached _) => _sounds.Play(_levelUp);
        private void OnPowerUpStored(PowerUpStored _) => _sounds.Play(_powerUpStored, _player.Position);
        private void OnPowerUpUsed(PowerUpUsed e) => _sounds.Play(_powerUpUsed, e.Position);

        /// <summary>
        /// Almas: cada una de la cadena suena un semitono más agudo (2^(n/12)), así barrer un grupo suena a escala.
        /// Los pergaminos suenan al entrar a la ranura (<see cref="OnPowerUpStored"/>), no acá.
        /// </summary>
        private void OnPickup(PickupCollected e)
        {
            if (e.Kind == PickupKind.Heal)
                _sounds.Play(_pickupHeal, e.Position);
            else if (e.Kind == PickupKind.Experience)
                _sounds.Play(_pickupExperience, e.Position, Mathf.Pow(2f, e.Chain / 12f));
        }

        private void OnWeaponFired(WeaponFired e)
        {
            var slot = (int)e.Kind;
            if ((uint)slot < (uint)_weapons.Length)
                _sounds.Play(_weapons[slot], e.Position);
        }

        /// <summary>Arma un array indexado por <see cref="WeaponKind"/>: buscar el sonido de un arma es O(1), sin diccionario.</summary>
        private static SoundHandle[] RegisterWeapons(WeaponSound[] entries, ISoundPlayer sounds)
        {
            var handles = new SoundHandle[EnumSize<WeaponKind>.Count];
            for (var i = 0; i < handles.Length; i++)
                handles[i] = SoundHandle.None;

            if (entries == null)
                return handles;

            foreach (var entry in entries)
            {
                var slot = entry != null ? (int)entry.weapon : -1;
                if ((uint)slot < (uint)handles.Length)
                    handles[slot] = sounds.Register(entry.cue);
            }
            return handles;
        }
    }
}
