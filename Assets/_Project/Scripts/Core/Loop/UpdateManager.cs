using System;
using System.Collections.Generic;

namespace Opti.Core.Loop
{
    /// <summary>
    /// Custom Update Manager: único dueño del Game Loop.
    /// Controla registro, orden de ejecución, frecuencia (intervalo por sistema) y pausa.
    /// Clase C# pura: la alimenta <see cref="PlayerLoopDriver"/>, no un MonoBehaviour con Update().
    /// No genera basura por frame: las listas se reservan una vez y las altas/bajas
    /// durante un tick se aplican al final del mismo.
    /// </summary>
    public sealed class UpdateManager : IUpdateScheduler
    {
        private sealed class Entry
        {
            public IUpdatable Target;
            public UpdateRegistration Registration;
            public float Accumulated;
            public bool Removed;
        }

        private static readonly Comparison<Entry> ByOrder = (a, b) => a.Registration.Order.CompareTo(b.Registration.Order);

        private readonly List<Entry>[] _phases;
        private readonly Dictionary<IUpdatable, Entry> _lookup;
        private readonly List<Entry> _pendingAdd;
        private readonly Func<bool> _isPaused;
        private bool _ticking;
        private bool _hasRemovals;

        /// <param name="isPaused">Consulta de pausa (ver <c>IPauseService</c>). Los sistemas pausables no reciben ticks mientras devuelva true.</param>
        public UpdateManager(Func<bool> isPaused, int capacity = 64)
        {
            _isPaused = isPaused ?? throw new ArgumentNullException(nameof(isPaused));
            var phaseCount = Enum.GetValues(typeof(UpdatePhase)).Length;
            _phases = new List<Entry>[phaseCount];
            for (var i = 0; i < phaseCount; i++)
                _phases[i] = new List<Entry>(capacity);
            _lookup = new Dictionary<IUpdatable, Entry>(capacity);
            _pendingAdd = new List<Entry>(16);
        }

        public int Count => _lookup.Count;

        public void Register(IUpdatable updatable, in UpdateRegistration registration)
        {
            if (updatable == null) throw new ArgumentNullException(nameof(updatable));
            if (_lookup.ContainsKey(updatable))
                throw new InvalidOperationException($"{updatable.GetType().Name} ya está registrado en el UpdateManager.");

            var entry = new Entry { Target = updatable, Registration = registration };
            _lookup.Add(updatable, entry);

            if (_ticking)
                _pendingAdd.Add(entry);
            else
                Insert(entry);
        }

        public void Unregister(IUpdatable updatable)
        {
            if (updatable == null || !_lookup.TryGetValue(updatable, out var entry))
                return;

            _lookup.Remove(updatable);
            entry.Removed = true;

            if (_ticking)
                _hasRemovals = true;
            else
                _phases[(int)entry.Registration.Phase].Remove(entry);
        }

        /// <summary>Ejecuta una fase con el mismo delta para todos los sistemas (útil en tests).</summary>
        public void Tick(UpdatePhase phase, float deltaTime) => Tick(phase, deltaTime, deltaTime);

        /// <summary>
        /// Ejecuta una fase completa. Lo llama el PlayerLoopDriver una vez por fase y por frame.
        /// Los sistemas pausables reciben el delta escalado; los no pausables (UI) reciben el delta
        /// sin escalar, porque con la pausa Time.timeScale vale 0 y si no nunca avanzarían.
        /// </summary>
        public void Tick(UpdatePhase phase, float deltaTime, float unscaledDeltaTime)
        {
            var paused = _isPaused();
            var entries = _phases[(int)phase];

            _ticking = true;
            try
            {
                for (var i = 0; i < entries.Count; i++)
                {
                    var entry = entries[i];
                    if (entry.Removed || (paused && entry.Registration.Pausable))
                        continue;

                    var delta = entry.Registration.Pausable ? deltaTime : unscaledDeltaTime;
                    var interval = entry.Registration.Interval;
                    if (interval <= 0f)
                    {
                        entry.Target.Tick(delta);
                        continue;
                    }

                    entry.Accumulated += delta;
                    if (entry.Accumulated < interval)
                        continue;

                    // Se pasa el tiempo acumulado real para que la lógica no dependa del framerate.
                    var elapsed = entry.Accumulated;
                    entry.Accumulated = 0f;
                    entry.Target.Tick(elapsed);
                }
            }
            finally
            {
                _ticking = false;
                FlushPending();
            }
        }

        public void Clear()
        {
            foreach (var list in _phases)
                list.Clear();
            _lookup.Clear();
            _pendingAdd.Clear();
            _hasRemovals = false;
        }

        private void FlushPending()
        {
            if (_hasRemovals)
            {
                foreach (var list in _phases)
                    list.RemoveAll(e => e.Removed);
                _hasRemovals = false;
            }

            if (_pendingAdd.Count == 0)
                return;

            for (var i = 0; i < _pendingAdd.Count; i++)
                if (!_pendingAdd[i].Removed)
                    Insert(_pendingAdd[i]);
            _pendingAdd.Clear();
        }

        private void Insert(Entry entry)
        {
            var list = _phases[(int)entry.Registration.Phase];
            list.Add(entry);
            // Orden estable: ante igual Order, primero el que se registró antes.
            InsertionSortLast(list);
        }

        private static void InsertionSortLast(List<Entry> list)
        {
            var i = list.Count - 1;
            var item = list[i];
            while (i > 0 && ByOrder(list[i - 1], item) > 0)
            {
                list[i] = list[i - 1];
                i--;
            }
            list[i] = item;
        }
    }
}
