using System.Collections.Generic;
using NUnit.Framework;
using Opti.Core.Loop;

namespace Opti.Tests
{
    public class UpdateManagerTests
    {
        private sealed class Recorder : IUpdatable
        {
            private readonly string _name;
            private readonly List<string> _log;
            public int Ticks;
            public float LastDelta;
            public System.Action OnTick;

            public Recorder(string name, List<string> log) { _name = name; _log = log; }

            public void Tick(float deltaTime)
            {
                Ticks++;
                LastDelta = deltaTime;
                _log?.Add(_name);
                OnTick?.Invoke();
            }
        }

        private bool _paused;
        private UpdateManager _manager;

        [SetUp]
        public void SetUp()
        {
            _paused = false;
            _manager = new UpdateManager(() => _paused);
        }

        [Test]
        public void RunsSystemsInOrderRegardlessOfRegistrationOrder()
        {
            var log = new List<string>();
            _manager.Register(new Recorder("ui", log), UpdateRegistration.EveryFrame(UpdateOrder.Ui));
            _manager.Register(new Recorder("player", log), UpdateRegistration.EveryFrame(UpdateOrder.Player));
            _manager.Register(new Recorder("enemies", log), UpdateRegistration.EveryFrame(UpdateOrder.Enemies));

            _manager.Tick(UpdatePhase.Update, 0.016f);

            CollectionAssert.AreEqual(new[] { "player", "enemies", "ui" }, log);
        }

        [Test]
        public void IntervalSystemTicksLessOftenWithAccumulatedTime()
        {
            var slow = new Recorder("slow", null);
            _manager.Register(slow, UpdateRegistration.Every(0.1f, UpdateOrder.Waves));

            for (var i = 0; i < 10; i++)
                _manager.Tick(UpdatePhase.Update, 0.025f);

            Assert.AreEqual(2, slow.Ticks);
            Assert.AreEqual(0.1f, slow.LastDelta, 0.0001f);
        }

        [Test]
        public void PauseStopsPausableSystemsOnly()
        {
            var gameplay = new Recorder("gameplay", null);
            var pauseMenu = new Recorder("pauseMenu", null);
            _manager.Register(gameplay, UpdateRegistration.EveryFrame(UpdateOrder.Enemies));
            _manager.Register(pauseMenu, UpdateRegistration.EveryFrame(UpdateOrder.Ui, pausable: false));

            _paused = true;
            _manager.Tick(UpdatePhase.Update, 0.016f);

            Assert.AreEqual(0, gameplay.Ticks);
            Assert.AreEqual(1, pauseMenu.Ticks);
        }

        [Test]
        public void NonPausableSystemsUseUnscaledTimeSoTheyKeepRunningWithTimeScaleZero()
        {
            var ui = new Recorder("ui", null);
            _manager.Register(ui, UpdateRegistration.Every(0.25f, UpdateOrder.Ui, pausable: false));

            _paused = true;
            for (var i = 0; i < 10; i++)
                _manager.Tick(UpdatePhase.Update, 0f, 0.05f);

            Assert.AreEqual(2, ui.Ticks);
        }

        [Test]
        public void PhasesAreIndependent()
        {
            var fixedSystem = new Recorder("fixed", null);
            _manager.Register(fixedSystem, UpdateRegistration.Fixed(UpdateOrder.Player));

            _manager.Tick(UpdatePhase.Update, 0.016f);
            Assert.AreEqual(0, fixedSystem.Ticks);

            _manager.Tick(UpdatePhase.FixedUpdate, 0.02f);
            Assert.AreEqual(1, fixedSystem.Ticks);
        }

        [Test]
        public void RegisteringAndUnregisteringDuringTickIsSafe()
        {
            var late = new Recorder("late", null);
            var victim = new Recorder("victim", null);
            var spawner = new Recorder("spawner", null);
            spawner.OnTick = () =>
            {
                if (spawner.Ticks == 1)
                {
                    _manager.Register(late, UpdateRegistration.EveryFrame(UpdateOrder.Ui));
                    _manager.Unregister(victim);
                }
            };
            _manager.Register(spawner, UpdateRegistration.EveryFrame(UpdateOrder.Waves));
            _manager.Register(victim, UpdateRegistration.EveryFrame(UpdateOrder.Enemies));

            _manager.Tick(UpdatePhase.Update, 0.016f);
            Assert.AreEqual(0, victim.Ticks, "Un sistema dado de baja no recibe más ticks, ni siquiera en el mismo frame.");
            Assert.AreEqual(0, late.Ticks, "Un sistema dado de alta durante el tick empieza en el frame siguiente.");

            _manager.Tick(UpdatePhase.Update, 0.016f);
            Assert.AreEqual(1, late.Ticks);
            Assert.AreEqual(2, _manager.Count);
        }

        [Test]
        public void RegisteringTwiceThrows()
        {
            var system = new Recorder("a", null);
            _manager.Register(system, UpdateRegistration.EveryFrame(0));
            Assert.Throws<System.InvalidOperationException>(() =>
                _manager.Register(system, UpdateRegistration.EveryFrame(0)));
        }
    }
}
