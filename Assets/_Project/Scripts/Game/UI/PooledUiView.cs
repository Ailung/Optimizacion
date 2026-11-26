using System.Collections.Generic;
using UnityEngine;

namespace Opti.Game.UI
{
    /// <summary>
    /// Elemento de UI que vive en un <see cref="Opti.Core.Pooling.ObjectPool{T}"/>: se crea al iniciar
    /// y se recicla. Igual que las pantallas, ocultarlo no desactiva su GameObject: apaga sus gráficos
    /// (y su botón, si tiene), que es más barato y no dispara OnEnable/OnDisable en toda la rama.
    /// </summary>
    public abstract class PooledUiView
    {
        private readonly List<Behaviour> _parts = new List<Behaviour>(8);

        protected PooledUiView(RectTransform rect)
        {
            Rect = rect;
        }

        public RectTransform Rect { get; }
        public bool IsVisible { get; private set; } = true;

        /// <summary>Suma un gráfico o un botón a la lista que se prende y apaga con la vista.</summary>
        protected T Track<T>(T part) where T : Behaviour
        {
            _parts.Add(part);
            return part;
        }

        public void SetVisible(bool visible)
        {
            if (IsVisible == visible)
                return;
            IsVisible = visible;
            for (var i = 0; i < _parts.Count; i++)
                _parts[i].enabled = visible;
        }
    }
}
