using System;
using Opti.Core.Collections;
using Opti.Core.Events;
using Opti.Game.Config;
using Opti.Game.Events;
using Opti.Game.Player;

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
            _weapons = RegisterWeapons(set.weapons, sounds);

            events.Subscribe<PlayerDamaged>(OnDamaged);
            events.Subscribe<PlayerDied>(OnDied);
            events.Subscribe<PlayerJumped>(OnJumped);
            events.Subscribe<LevelUpReached>(OnLevelUp);
            events.Subscribe<PickupCollected>(OnPickup);
            events.Subscribe<WeaponFired>(OnWeaponFired);
        }

        public void Dispose()
        {
            _events.Unsubscribe<PlayerDamaged>(OnDamaged);
            _events.Unsubscribe<PlayerDied>(OnDied);
            _events.Unsubscribe<PlayerJumped>(OnJumped);
            _events.Unsubscribe<LevelUpReached>(OnLevelUp);
            _events.Unsubscribe<PickupCollected>(OnPickup);
            _events.Unsubscribe<WeaponFired>(OnWeaponFired);
        }

        private void OnDamaged(PlayerDamaged e) => _sounds.Play(_hurt, e.Position);
        private void OnDied(PlayerDied _) => _sounds.Play(_death, _player.Position);
        private void OnJumped(PlayerJumped e) => _sounds.Play(_jump, e.Position);
        private void OnLevelUp(LevelUpReached _) => _sounds.Play(_levelUp);
        private void OnPickup(PickupCollected e) => _sounds.Play(e.Heal ? _pickupHeal : _pickupExperience, e.Position);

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
