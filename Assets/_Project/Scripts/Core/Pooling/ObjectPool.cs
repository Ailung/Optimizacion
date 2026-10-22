using System;
using System.Collections.Generic;

namespace Opti.Core.Pooling
{
    /// <summary>
    /// Pool genérico de objetos. Reemplaza Instantiate()/Destroy() durante el gameplay:
    /// los objetos se crean al inicio (Prewarm) y se reciclan.
    /// </summary>
    public sealed class ObjectPool<T> : IPool<T> where T : class
    {
        private readonly Stack<T> _inactive;
        private readonly HashSet<T> _active;
        private readonly Func<T> _create;
        private readonly Action<T> _onGet;
        private readonly Action<T> _onRelease;
        private readonly int _maxSize;

        /// <summary>Cantidad de objetos creados en total. Sirve como métrica para la comparación de pooling.</summary>
        public int CreatedCount { get; private set; }

        public int CountActive => _active.Count;
        public int CountInactive => _inactive.Count;

        /// <param name="maxSize">Tope de objetos vivos (activos + inactivos). Evita crecimiento descontrolado de memoria.</param>
        public ObjectPool(Func<T> create, Action<T> onGet = null, Action<T> onRelease = null, int initialCapacity = 32, int maxSize = 1024)
        {
            _create = create ?? throw new ArgumentNullException(nameof(create));
            _onGet = onGet;
            _onRelease = onRelease;
            _maxSize = maxSize;
            _inactive = new Stack<T>(initialCapacity);
            _active = new HashSet<T>();
        }

        public void Prewarm(int count)
        {
            for (var i = _inactive.Count + _active.Count; i < count && i < _maxSize; i++)
            {
                var item = _create();
                CreatedCount++;
                _onRelease?.Invoke(item);
                _inactive.Push(item);
            }
        }

        /// <summary>Devuelve un objeto del pool, o null si se alcanzó el tope (el llamador decide qué hacer).</summary>
        public T Get()
        {
            T item;
            if (_inactive.Count > 0)
            {
                item = _inactive.Pop();
            }
            else
            {
                if (_active.Count >= _maxSize)
                    return null;
                item = _create();
                CreatedCount++;
            }

            _active.Add(item);
            _onGet?.Invoke(item);
            return item;
        }

        public void Release(T item)
        {
            if (item == null || !_active.Remove(item))
                return; // Ignora dobles Release, que de otro modo duplicarían el objeto en el pool.

            _onRelease?.Invoke(item);
            _inactive.Push(item);
        }
    }
}
