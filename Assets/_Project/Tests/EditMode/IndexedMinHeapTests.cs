using System.Collections.Generic;
using NUnit.Framework;
using Opti.Core.Collections;

namespace Opti.Tests
{
    public class IndexedMinHeapTests
    {
        [Test]
        public void PopsIdsInKeyOrder()
        {
            var heap = new IndexedMinHeap<float>(5);
            heap.Push(0, 3f);
            heap.Push(1, 1f);
            heap.Push(2, 4f);
            heap.Push(3, 0.5f);
            heap.Push(4, 2f);

            var order = new List<int>();
            while (heap.Count > 0)
                order.Add(heap.Pop());

            CollectionAssert.AreEqual(new[] { 3, 1, 4, 0, 2 }, order);
        }

        [Test]
        public void RemovesAnyIdAndKeepsTheOrder()
        {
            var heap = new IndexedMinHeap<int>(6);
            for (var i = 0; i < 6; i++)
                heap.Push(i, 10 - i);

            Assert.IsTrue(heap.Remove(5));
            Assert.IsTrue(heap.Remove(2));
            Assert.IsFalse(heap.Remove(2), "Sacar dos veces el mismo id no hace nada.");
            Assert.IsFalse(heap.Contains(2));

            var order = new List<int>();
            while (heap.Count > 0)
                order.Add(heap.Pop());

            CollectionAssert.AreEqual(new[] { 4, 3, 1, 0 }, order);
        }

        [Test]
        public void IdsCanBeReusedAfterLeaving()
        {
            var heap = new IndexedMinHeap<float>(2);
            heap.Push(0, 1f);
            heap.Push(1, 2f);
            Assert.AreEqual(0, heap.Pop());

            heap.Push(0, 5f);
            Assert.AreEqual(1, heap.PeekId());
            Assert.AreEqual(2f, heap.PeekKey());
        }

        [Test]
        public void PushingAnIdTwiceThrows()
        {
            var heap = new IndexedMinHeap<float>(1);
            heap.Push(0, 1f);
            Assert.Throws<System.InvalidOperationException>(() => heap.Push(0, 2f));
        }

        [Test]
        public void MatchesASortedListUnderRandomOperations()
        {
            const int capacity = 64;
            var heap = new IndexedMinHeap<int>(capacity);
            var keys = new Dictionary<int, int>();
            var random = new System.Random(3);

            for (var step = 0; step < 5000; step++)
            {
                var id = random.Next(capacity);
                if (heap.Contains(id))
                {
                    heap.Remove(id);
                    keys.Remove(id);
                }
                else
                {
                    var key = random.Next(1000);
                    heap.Push(id, key);
                    keys[id] = key;
                }

                Assert.AreEqual(keys.Count, heap.Count);
                if (heap.Count > 0)
                    Assert.AreEqual(MinKey(keys), heap.PeekKey());
            }
        }

        private static int MinKey(Dictionary<int, int> keys)
        {
            var min = int.MaxValue;
            foreach (var key in keys.Values)
                min = System.Math.Min(min, key);
            return min;
        }
    }
}
