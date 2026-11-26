using System;
using System.Collections.Generic;
using Opti.Core.Events;
using Opti.Core.Pause;
using Opti.Game.Config;
using Opti.Game.Events;
using Opti.Game.Player;
using Opti.Game.Weapons;
using UnityEngine;
using Random = UnityEngine.Random;

namespace Opti.Game.Progression
{
    public interface IUpgradeSelection
    {
        /// <summary>Se dispara al pausar el juego con nuevas opciones para elegir.</summary>
        event Action<IReadOnlyList<UpgradeOption>> OptionsOffered;

        /// <summary>Se dispara cuando ya no quedan elecciones pendientes y el juego se reanuda.</summary>
        event Action SelectionClosed;

        void Choose(int index);
    }

    /// <summary>
    /// Al subir de nivel pausa el juego y ofrece hasta 3 upgrades. Reglas del concept:
    /// cada upgrade sube hasta nivel 5 y como máximo hay 5 upgrades distintos por partida
    /// (el arma inicial no cuenta). Si se acumulan varios niveles, se ofrecen uno tras otro.
    /// </summary>
    public sealed class UpgradeSystem : IUpgradeSelection
    {
        private const float FallbackHeal = 30f;

        private readonly UpgradeCatalog _catalog;
        private readonly IWeaponInventory _weapons;
        private readonly PlayerStats _stats;
        private readonly IPlayerTarget _player;
        private readonly IPauseService _pause;
        private readonly IEventBus _events;
        private readonly Dictionary<PassiveConfig, int> _passiveLevels = new Dictionary<PassiveConfig, int>();
        private readonly List<WeaponConfig> _ownedWeapons = new List<WeaponConfig>();
        private readonly List<UpgradeOption> _candidates = new List<UpgradeOption>(16);
        private readonly List<UpgradeOption> _offered = new List<UpgradeOption>(3);
        private int _pending;

        public UpgradeSystem(UpgradeCatalog catalog, IWeaponInventory weapons, PlayerStats stats, IPlayerTarget player,
            IPauseService pause, IEventBus events)
        {
            _catalog = catalog;
            _weapons = weapons;
            _stats = stats;
            _player = player;
            _pause = pause;
            _events = events;

            if (catalog.startingWeapon != null)
                weapons.Add(catalog.startingWeapon);

            events.Subscribe<LevelUpReached>(OnLevelUp);
        }

        public event Action<IReadOnlyList<UpgradeOption>> OptionsOffered;
        public event Action SelectionClosed;

        private int OwnedCount => _ownedWeapons.Count + _passiveLevels.Count;

        public void Choose(int index)
        {
            if (index < 0 || index >= _offered.Count)
                return;

            Apply(_offered[index]);
            _offered.Clear();
            _pending--;

            if (_pending > 0)
                Offer();
            else
            {
                _pause.Resume(PauseReason.LevelUp);
                SelectionClosed?.Invoke();
            }
        }

        private void OnLevelUp(LevelUpReached _)
        {
            _pending++;
            if (_pending == 1)
            {
                _pause.Pause(PauseReason.LevelUp);
                Offer();
            }
        }

        private void Offer()
        {
            BuildCandidates();

            _offered.Clear();
            while (_offered.Count < _catalog.optionsPerLevelUp && _candidates.Count > 0)
            {
                var pick = Random.Range(0, _candidates.Count);
                _offered.Add(_candidates[pick]);
                _candidates.RemoveAt(pick);
            }

            if (_offered.Count == 0)
                _offered.Add(default); // Todo al máximo: se ofrece una curación.

            OptionsOffered?.Invoke(_offered);
        }

        private void BuildCandidates()
        {
            _candidates.Clear();
            var canAddNew = OwnedCount < _catalog.maxUpgrades;

            var starting = _catalog.startingWeapon != null ? _weapons.Find(_catalog.startingWeapon) : null;
            if (starting != null && starting.Level < _catalog.maxLevel)
                _candidates.Add(new UpgradeOption(starting.Config, null, starting.Level + 1));

            foreach (var weapon in _catalog.weapons)
            {
                if (weapon == null || weapon == _catalog.startingWeapon)
                    continue;
                var owned = _weapons.Find(weapon);
                if (owned != null && owned.Level < _catalog.maxLevel)
                    _candidates.Add(new UpgradeOption(weapon, null, owned.Level + 1));
                else if (owned == null && canAddNew)
                    _candidates.Add(new UpgradeOption(weapon, null, 1));
            }

            foreach (var passive in _catalog.passives)
            {
                if (passive == null)
                    continue;
                if (_passiveLevels.TryGetValue(passive, out var level))
                {
                    if (level < _catalog.maxLevel)
                        _candidates.Add(new UpgradeOption(null, passive, level + 1));
                }
                else if (canAddNew)
                {
                    _candidates.Add(new UpgradeOption(null, passive, 1));
                }
            }
        }

        private void Apply(UpgradeOption option)
        {
            if (option.Weapon != null)
            {
                var owned = _weapons.Find(option.Weapon);
                if (owned != null)
                {
                    owned.LevelUp();
                }
                else
                {
                    _weapons.Add(option.Weapon);
                    _ownedWeapons.Add(option.Weapon);
                }
                _events.Publish(new UpgradeApplied
                {
                    IsWeapon = true, Weapon = option.Weapon.kind, Level = option.NextLevel, Name = option.Weapon.displayName
                });
                return;
            }

            if (option.Passive != null)
            {
                _passiveLevels[option.Passive] = option.NextLevel;
                ApplyPassive(option.Passive);
                _events.Publish(new UpgradeApplied
                {
                    Passive = option.Passive.kind, Level = option.NextLevel, Name = option.Passive.displayName
                });
                return;
            }

            _player.Heal(FallbackHeal);
        }

        private void ApplyPassive(PassiveConfig passive)
        {
            var value = passive.valuePerLevel;
            switch (passive.kind)
            {
                case PassiveKind.MoveSpeed: _stats.MoveSpeedBonus += value; break;
                case PassiveKind.AttackSpeed: _stats.AttackSpeedBonus += value; break;
                case PassiveKind.Damage: _stats.DamageBonus += value; break;
                case PassiveKind.PickupRadius: _stats.PickupRadiusBonus += value; break;
                case PassiveKind.Luck: _stats.LuckBonus += value; break;
                case PassiveKind.MaxHealth:
                    _stats.MaxHealthBonus += value;
                    _player.Heal(value);
                    break;
            }
        }
    }
}
