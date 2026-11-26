using System;
using System.Collections.Generic;
using Opti.Core.Events;
using Opti.Game.Config;
using Opti.Game.Events;

namespace Opti.Game.UI
{
    /// <summary>
    /// Arsenal del jugador visto desde la UI: el arma inicial más las mejoras elegidas, con su nivel.
    /// Se arma escuchando <see cref="UpgradeApplied"/>, sin preguntarle nada a los sistemas de gameplay.
    /// </summary>
    public sealed class LoadoutModel : IDisposable
    {
        private readonly List<LoadoutEntry> _entries = new List<LoadoutEntry>(8);
        private readonly IEventBus _events;
        private readonly Action<UpgradeApplied> _onUpgrade;

        public LoadoutModel(UpgradeCatalog catalog, IEventBus events)
        {
            _events = events;
            if (catalog != null && catalog.startingWeapon != null)
            {
                _entries.Add(new LoadoutEntry
                {
                    IsWeapon = true, Weapon = catalog.startingWeapon.kind, Level = 1, Name = catalog.startingWeapon.displayName
                });
            }

            Capacity = 1 + (catalog != null ? catalog.maxUpgrades : 5);
            _onUpgrade = OnUpgrade;
            events.Subscribe(_onUpgrade);
        }

        /// <summary>Se dispara cada vez que cambia el arsenal.</summary>
        public event Action Changed;

        public int Count => _entries.Count;

        /// <summary>Lugares del arsenal: el arma inicial + el máximo de mejoras distintas.</summary>
        public int Capacity { get; }

        public LoadoutEntry this[int index] => _entries[index];

        private void OnUpgrade(UpgradeApplied upgrade)
        {
            var entry = new LoadoutEntry
            {
                IsWeapon = upgrade.IsWeapon, Weapon = upgrade.Weapon, Passive = upgrade.Passive,
                Level = upgrade.Level, Name = upgrade.Name
            };

            var index = -1;
            for (var i = 0; i < _entries.Count; i++)
                if (_entries[i].SameUpgrade(upgrade.IsWeapon, upgrade.Weapon, upgrade.Passive))
                    index = i;

            if (index >= 0)
                _entries[index] = entry;
            else
                _entries.Add(entry);
            Changed?.Invoke();
        }

        public void Dispose()
        {
            _events.Unsubscribe(_onUpgrade);
            Changed = null;
        }
    }
}
