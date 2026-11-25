using System;
using Opti.Core.Events;
using Opti.Game.Events;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Opti.Game.View
{
    /// <summary>
    /// Muestra la vista del escudo alrededor del jugador mientras está activo. Se instancia una sola
    /// vez al iniciar (no en gameplay) como hija del jugador, y después solo se prende y se apaga
    /// con <see cref="PlayerShieldChanged"/>. No tiene Tick.
    /// </summary>
    public sealed class ShieldFeedback : IDisposable
    {
        private readonly GameObject _view;
        private readonly IEventBus _events;

        /// <remarks>
        /// Construirlo después de PlayerDamageFeedback: ese sistema guarda los Renderers del jugador
        /// al construirse, y el escudo no tiene que teñirse ni parpadear con él.
        /// </remarks>
        public ShieldFeedback(GameObject prefab, Transform player, IEventBus events)
        {
            _events = events;
            if (prefab == null)
                return;

            _view = Object.Instantiate(prefab, player);
            _view.SetActive(false);
            events.Subscribe<PlayerShieldChanged>(OnShieldChanged);
        }

        private void OnShieldChanged(PlayerShieldChanged e) => _view.SetActive(e.Active);

        public void Dispose()
        {
            if (_view != null)
                _events.Unsubscribe<PlayerShieldChanged>(OnShieldChanged);
        }
    }
}
