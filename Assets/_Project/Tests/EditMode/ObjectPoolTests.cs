using NUnit.Framework;
using Opti.Core.Pooling;

namespace Opti.Tests
{
    public class ObjectPoolTests
    {
        private sealed class Item
        {
            public bool Active;
        }

        private static ObjectPool<Item> CreatePool(int maxSize = 1024)
            => new ObjectPool<Item>(() => new Item(), i => i.Active = true, i => i.Active = false, maxSize: maxSize);

        [Test]
        public void ReusesReleasedObjectsInsteadOfCreatingNewOnes()
        {
            var pool = CreatePool();
            pool.Prewarm(10);

            for (var round = 0; round < 100; round++)
            {
                var item = pool.Get();
                Assert.IsTrue(item.Active);
                pool.Release(item);
                Assert.IsFalse(item.Active);
            }

            Assert.AreEqual(10, pool.CreatedCount);
        }

        [Test]
        public void DoubleReleaseDoesNotDuplicateTheObject()
        {
            var pool = CreatePool();
            var item = pool.Get();
            pool.Release(item);
            pool.Release(item);

            Assert.AreEqual(1, pool.CountInactive);
            Assert.AreNotSame(pool.Get(), pool.Get());
        }

        [Test]
        public void ReturnsNullWhenMaxSizeIsReached()
        {
            var pool = CreatePool(maxSize: 2);
            Assert.IsNotNull(pool.Get());
            Assert.IsNotNull(pool.Get());
            Assert.IsNull(pool.Get());
            Assert.AreEqual(2, pool.CreatedCount);
        }
    }
}
