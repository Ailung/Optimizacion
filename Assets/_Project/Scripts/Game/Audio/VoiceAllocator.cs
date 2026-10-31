using System;
using Opti.Core.Collections;

namespace Opti.Game.Audio
{
    /// <summary>
    /// Decide qué voz (AudioSource) de un canal usa cada sonido nuevo. Es C# puro, sin Unity, y se puede testear.
    /// <list type="bullet">
    /// <item>Voz libre: se toma de una pila en O(1).</item>
    /// <item>Sin voces libres: se corta la menos importante (y entre iguales, la que está por terminar) en O(log n),
    /// siempre que no sea más importante que el sonido nuevo. Si lo es, el sonido nuevo se descarta.</item>
    /// <item>Voces que terminaron: se liberan en O(log n) cada una, sin recorrer todas las voces del canal.</item>
    /// </list>
    /// </summary>
    public sealed class VoiceAllocator
    {
        public const int NoVoice = -1;

        /// <summary>Orden para elegir a quién cortar: primero la menos importante y, entre iguales, la que termina antes.</summary>
        private readonly struct StealOrder : IComparable<StealOrder>
        {
            private readonly int _importance;
            private readonly float _endTime;

            public StealOrder(int importance, float endTime)
            {
                _importance = importance;
                _endTime = endTime;
            }

            public int Importance => _importance;

            public int CompareTo(StealOrder other)
            {
                var byImportance = _importance.CompareTo(other._importance);
                return byImportance != 0 ? byImportance : _endTime.CompareTo(other._endTime);
            }
        }

        private readonly int[] _free;
        private readonly IndexedMinHeap<float> _byEndTime;
        private readonly IndexedMinHeap<StealOrder> _byStealOrder;
        private int _freeCount;

        public VoiceAllocator(int capacity)
        {
            if (capacity < 0) throw new ArgumentOutOfRangeException(nameof(capacity));

            _free = new int[capacity];
            _byEndTime = new IndexedMinHeap<float>(capacity);
            _byStealOrder = new IndexedMinHeap<StealOrder>(capacity);

            // Se apilan al revés para que la primera voz entregada sea la 0.
            for (var i = capacity - 1; i >= 0; i--)
                _free[_freeCount++] = i;
        }

        public int Capacity => _free.Length;
        public int ActiveCount => _byEndTime.Count;

        /// <summary>
        /// Reserva una voz para un sonido de importancia <paramref name="importance"/> que termina en <paramref name="endTime"/>.
        /// </summary>
        /// <param name="stolen">Voz que se cortó para hacer lugar (igual al valor devuelto), o <see cref="NoVoice"/>.</param>
        /// <returns>Id de la voz, o <see cref="NoVoice"/> si el sonido se descarta.</returns>
        public int Acquire(int importance, float endTime, out int stolen)
        {
            stolen = NoVoice;
            int voice;

            if (_freeCount > 0)
            {
                voice = _free[--_freeCount];
            }
            else
            {
                if (_byStealOrder.Count == 0 || _byStealOrder.PeekKey().Importance > importance)
                    return NoVoice;

                voice = _byStealOrder.Pop();
                _byEndTime.Remove(voice);
                stolen = voice;
            }

            _byEndTime.Push(voice, endTime);
            _byStealOrder.Push(voice, new StealOrder(importance, endTime));
            return voice;
        }

        /// <summary>Saca de a una las voces que terminaron antes de <paramref name="now"/>. Se llama en un while.</summary>
        public bool TryReleaseFinished(float now, out int voice)
        {
            if (_byEndTime.Count == 0 || _byEndTime.PeekKey() > now)
            {
                voice = NoVoice;
                return false;
            }

            voice = _byEndTime.Pop();
            _byStealOrder.Remove(voice);
            _free[_freeCount++] = voice;
            return true;
        }

        /// <summary>Libera una voz antes de tiempo (por ejemplo si se detuvo a mano). Ignora voces que ya estaban libres.</summary>
        public void Release(int voice)
        {
            if (!_byEndTime.Remove(voice))
                return;
            _byStealOrder.Remove(voice);
            _free[_freeCount++] = voice;
        }
    }
}
