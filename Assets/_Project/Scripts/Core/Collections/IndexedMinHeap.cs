using System;

namespace Opti.Core.Collections
{
    /// <summary>
    /// Heap binario de mínimos sobre ids enteros (0..capacity-1) que además sabe en qué posición
    /// está cada id. Eso permite, además de Push/Pop, sacar o consultar un id cualquiera:
    /// Push, Pop y Remove cuestan O(log n); Peek y Contains, O(1).
    /// Todo se reserva en el constructor: no genera basura. <typeparamref name="TKey"/> es un struct
    /// con IComparable genérico, así la comparación no hace boxing.
    /// </summary>
    public sealed class IndexedMinHeap<TKey> where TKey : struct, IComparable<TKey>
    {
        private const int Absent = -1;

        private readonly int[] _heap;
        private readonly int[] _positions;
        private readonly TKey[] _keys;

        public IndexedMinHeap(int capacity)
        {
            if (capacity < 0) throw new ArgumentOutOfRangeException(nameof(capacity));
            _heap = new int[capacity];
            _positions = new int[capacity];
            _keys = new TKey[capacity];
            for (var i = 0; i < capacity; i++)
                _positions[i] = Absent;
        }

        public int Count { get; private set; }
        public int Capacity => _keys.Length;

        public bool Contains(int id) => (uint)id < (uint)_positions.Length && _positions[id] != Absent;

        /// <summary>Id con la clave más chica. O(1).</summary>
        public int PeekId()
        {
            if (Count == 0) throw new InvalidOperationException("El heap está vacío.");
            return _heap[0];
        }

        /// <summary>Clave más chica. O(1).</summary>
        public TKey PeekKey() => _keys[PeekId()];

        public void Push(int id, in TKey key)
        {
            if ((uint)id >= (uint)_positions.Length) throw new ArgumentOutOfRangeException(nameof(id));
            if (_positions[id] != Absent) throw new InvalidOperationException($"El id {id} ya está en el heap.");

            _keys[id] = key;
            _heap[Count] = id;
            _positions[id] = Count;
            Count++;
            SiftUp(Count - 1);
        }

        /// <summary>Saca y devuelve el id con la clave más chica. O(log n).</summary>
        public int Pop()
        {
            var top = PeekId();
            RemoveAt(0);
            return top;
        }

        /// <summary>Saca un id cualquiera. Devuelve false si no estaba. O(log n).</summary>
        public bool Remove(int id)
        {
            if (!Contains(id))
                return false;
            RemoveAt(_positions[id]);
            return true;
        }

        public void Clear()
        {
            for (var i = 0; i < Count; i++)
                _positions[_heap[i]] = Absent;
            Count = 0;
        }

        private void RemoveAt(int index)
        {
            var removed = _heap[index];
            var last = Count - 1;
            Count--;
            _positions[removed] = Absent;

            if (index == last)
                return;

            // El último ocupa el hueco y se reacomoda hacia arriba o hacia abajo.
            Place(_heap[last], index);
            if (index > 0 && Less(index, Parent(index)))
                SiftUp(index);
            else
                SiftDown(index);
        }

        private void SiftUp(int index)
        {
            while (index > 0)
            {
                var parent = Parent(index);
                if (!Less(index, parent))
                    return;
                Swap(index, parent);
                index = parent;
            }
        }

        private void SiftDown(int index)
        {
            while (true)
            {
                var left = index * 2 + 1;
                if (left >= Count)
                    return;

                var right = left + 1;
                var smallest = right < Count && Less(right, left) ? right : left;
                if (!Less(smallest, index))
                    return;

                Swap(index, smallest);
                index = smallest;
            }
        }

        private bool Less(int a, int b) => _keys[_heap[a]].CompareTo(_keys[_heap[b]]) < 0;

        private void Swap(int a, int b)
        {
            var idA = _heap[a];
            Place(_heap[b], a);
            Place(idA, b);
        }

        private void Place(int id, int index)
        {
            _heap[index] = id;
            _positions[id] = index;
        }

        private static int Parent(int index) => (index - 1) / 2;
    }
}
