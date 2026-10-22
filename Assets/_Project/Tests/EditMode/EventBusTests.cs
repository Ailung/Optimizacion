using NUnit.Framework;
using Opti.Core.Events;

namespace Opti.Tests
{
    public class EventBusTests
    {
        private struct EnemyKilled
        {
            public int Experience;
        }

        [Test]
        public void DeliversToSubscribersAndStopsAfterUnsubscribe()
        {
            var bus = new EventBus();
            var total = 0;
            System.Action<EnemyKilled> handler = e => total += e.Experience;

            bus.Subscribe(handler);
            bus.Publish(new EnemyKilled { Experience = 5 });
            bus.Unsubscribe(handler);
            bus.Publish(new EnemyKilled { Experience = 5 });

            Assert.AreEqual(5, total);
        }

        [Test]
        public void HandlerCanUnsubscribeItselfDuringPublish()
        {
            var bus = new EventBus();
            var calls = 0;
            System.Action<EnemyKilled> handler = null;
            handler = _ => { calls++; bus.Unsubscribe(handler); };
            bus.Subscribe(handler);
            bus.Subscribe<EnemyKilled>(_ => calls++);

            bus.Publish(new EnemyKilled());
            bus.Publish(new EnemyKilled());

            Assert.AreEqual(3, calls);
        }
    }
}
