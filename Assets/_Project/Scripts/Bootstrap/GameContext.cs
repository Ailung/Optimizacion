using System;
using System.Collections.Generic;
using Opti.Core.Events;
using Opti.Core.Loop;
using Opti.Core.Pause;

namespace Opti.Bootstrap
{
    /// <summary>
    /// Composition root en C# puro: crea todos los servicios y sistemas y les inyecta sus
    /// dependencias por constructor. Nadie consulta este objeto en runtime: no es un Service Locator
    /// ni un Singleton, solo arma el grafo de objetos y lo desarma al final.
    /// </summary>
    public sealed class GameContext : IDisposable
    {
        private readonly List<IDisposable> _disposables = new List<IDisposable>();
        private readonly EventBus _events;
        private readonly UpdateManager _updateManager;
        private readonly PlayerLoopDriver _loopDriver;

        public GameContext()
        {
            var pause = new PauseService();
            _events = new EventBus();
            _updateManager = new UpdateManager(() => pause.IsPaused);
            _loopDriver = new PlayerLoopDriver(_updateManager);

            InstallGameplay(_updateManager, _events, pause);
            InstallUi(_updateManager, _events, pause);
        }

        public void Start() => _loopDriver.Install();

        // Acá se van a construir WaveSystem, EnemySystem, PlayerSystem, etc.,
        // recibiendo solo las interfaces que necesitan.
        private void InstallGameplay(IUpdateScheduler scheduler, IEventBus events, IPauseService pause)
        {
        }

        private void InstallUi(IUpdateScheduler scheduler, IEventBus events, IPauseService pause)
        {
        }

        private T Track<T>(T disposable) where T : IDisposable
        {
            _disposables.Add(disposable);
            return disposable;
        }

        public void Dispose()
        {
            _loopDriver.Dispose();
            for (var i = _disposables.Count - 1; i >= 0; i--)
                _disposables[i].Dispose();
            _disposables.Clear();
            _updateManager.Clear();
            _events.Clear();
            UnityEngine.Time.timeScale = 1f;
        }
    }
}
