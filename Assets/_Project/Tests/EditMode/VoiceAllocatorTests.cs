using NUnit.Framework;
using Opti.Game.Audio;

namespace Opti.Tests
{
    public class VoiceAllocatorTests
    {
        [Test]
        public void UsesFreeVoicesFirst()
        {
            var voices = new VoiceAllocator(2);

            Assert.AreEqual(0, voices.Acquire(50, 1f, out var stolenA));
            Assert.AreEqual(1, voices.Acquire(50, 1f, out var stolenB));
            Assert.AreEqual(VoiceAllocator.NoVoice, stolenA);
            Assert.AreEqual(VoiceAllocator.NoVoice, stolenB);
            Assert.AreEqual(2, voices.ActiveCount);
        }

        [Test]
        public void StealsTheLeastImportantVoiceWhenFull()
        {
            var voices = new VoiceAllocator(2);
            var important = voices.Acquire(90, 5f, out _);
            var minor = voices.Acquire(10, 5f, out _);

            var voice = voices.Acquire(50, 1f, out var stolen);

            Assert.AreEqual(minor, voice);
            Assert.AreEqual(minor, stolen);
            Assert.AreNotEqual(important, voice);
        }

        [Test]
        public void AmongEqualImportanceStealsTheOneThatEndsFirst()
        {
            var voices = new VoiceAllocator(2);
            voices.Acquire(50, 9f, out _);
            var endsSoon = voices.Acquire(50, 2f, out _);

            Assert.AreEqual(endsSoon, voices.Acquire(50, 10f, out _));
        }

        [Test]
        public void DropsALessImportantSoundInsteadOfCuttingAMoreImportantOne()
        {
            var voices = new VoiceAllocator(1);
            voices.Acquire(80, 5f, out _);

            Assert.AreEqual(VoiceAllocator.NoVoice, voices.Acquire(20, 1f, out var stolen));
            Assert.AreEqual(VoiceAllocator.NoVoice, stolen);
        }

        [Test]
        public void ReleasesOnlyTheVoicesThatFinished()
        {
            var voices = new VoiceAllocator(3);
            var early = voices.Acquire(50, 1f, out _);
            var middle = voices.Acquire(50, 2f, out _);
            voices.Acquire(50, 3f, out _);

            Assert.IsTrue(voices.TryReleaseFinished(2f, out var first));
            Assert.IsTrue(voices.TryReleaseFinished(2f, out var second));
            Assert.IsFalse(voices.TryReleaseFinished(2f, out _));

            Assert.AreEqual(early, first);
            Assert.AreEqual(middle, second);
            Assert.AreEqual(1, voices.ActiveCount);
        }

        [Test]
        public void ReleasedVoicesAreReused()
        {
            var voices = new VoiceAllocator(1);
            var voice = voices.Acquire(50, 1f, out _);
            voices.Release(voice);
            voices.Release(voice); // Doble liberación: se ignora.

            Assert.AreEqual(voice, voices.Acquire(10, 1f, out var stolen));
            Assert.AreEqual(VoiceAllocator.NoVoice, stolen);
            Assert.AreEqual(1, voices.ActiveCount);
        }

        [Test]
        public void ChannelWithoutVoicesDropsEverything()
        {
            var voices = new VoiceAllocator(0);
            Assert.AreEqual(VoiceAllocator.NoVoice, voices.Acquire(100, 1f, out _));
        }
    }
}
