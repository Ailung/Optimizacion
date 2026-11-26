using NUnit.Framework;
using Opti.Game.Config;
using Opti.Game.Progression;
using UnityEngine;

namespace Opti.Tests
{
    public class LootTableTests
    {
        private LootConfig _config;

        [SetUp]
        public void SetUp()
        {
            _config = ScriptableObject.CreateInstance<LootConfig>();
            // Partes iguales de 1: cada resultado ocupa 1/6 del rango.
            _config.chancesNoLuck = new DropChances(1f, 1f, 1f, 1f, 1f, 1f);
            _config.chancesMaxLuck = new DropChances(1f, 0f, 0f, 0f, 0f, 0f);
        }

        [TearDown]
        public void TearDown() => Object.DestroyImmediate(_config);

        [Test]
        public void SplitsTheRollInOrder()
        {
            Assert.AreEqual(PickupKind.Heal, LootTable.Roll(_config, 0f, 0.05f));
            Assert.AreEqual(PickupKind.Magnet, LootTable.Roll(_config, 0f, 0.2f));
            Assert.AreEqual(PickupKind.Shield, LootTable.Roll(_config, 0f, 0.4f));
            Assert.AreEqual(PickupKind.HolyWater, LootTable.Roll(_config, 0f, 0.55f));
            Assert.AreEqual(PickupKind.Hourglass, LootTable.Roll(_config, 0f, 0.75f));
            Assert.AreEqual(PickupKind.None, LootTable.Roll(_config, 0f, 0.95f));
        }

        [Test]
        public void MaxLuckUsesTheSecondTable()
        {
            Assert.AreEqual(PickupKind.Heal, LootTable.Roll(_config, 1f, 0.99f));
        }

        [Test]
        public void AllZeroDropsNothing()
        {
            _config.chancesNoLuck = new DropChances(0f, 0f, 0f, 0f, 0f, 0f);
            Assert.AreEqual(PickupKind.None, LootTable.Roll(_config, 0f, 0.5f));
        }
    }
}
