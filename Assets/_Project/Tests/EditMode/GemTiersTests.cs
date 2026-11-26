using NUnit.Framework;
using Opti.Game.Config;
using Opti.Game.Progression;

namespace Opti.Tests
{
    public class GemTiersTests
    {
        [Test]
        public void PicksTheTierByValue()
        {
            var settings = new GemSettings { mediumValue = 5, largeValue = 25 };

            Assert.AreEqual(GemTiers.Small, GemTiers.For(1, settings));
            Assert.AreEqual(GemTiers.Small, GemTiers.For(4, settings));
            Assert.AreEqual(GemTiers.Medium, GemTiers.For(5, settings));
            Assert.AreEqual(GemTiers.Medium, GemTiers.For(24, settings));
            Assert.AreEqual(GemTiers.Large, GemTiers.For(25, settings));
            Assert.AreEqual(GemTiers.Large, GemTiers.For(400, settings));
        }

        [Test]
        public void WithoutSettingsEverySoulIsSmall()
        {
            Assert.AreEqual(GemTiers.Small, GemTiers.For(100, null));
        }

        [Test]
        public void FiveFusedSoulsReachTheNextTier()
        {
            // La fusión suma el valor de las almas: 5 chicas de 1 hacen una mediana y 5 medianas de 5 una grande.
            var settings = new GemSettings();
            Assert.AreEqual(GemTiers.Medium, GemTiers.For(settings.fuseCount * 1, settings));
            Assert.AreEqual(GemTiers.Large, GemTiers.For(settings.fuseCount * settings.mediumValue, settings));
        }
    }
}
