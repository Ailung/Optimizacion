using System.Collections.Generic;
using Opti.Core.Loop;
using Opti.Core.Pooling;
using UnityEngine;

namespace Opti.Game.UI
{
    /// <summary>
    /// Cola de avisos flotantes del HUD, con un pool fijo de <see cref="ToastView"/>.
    /// Solo se registra en el UpdateManager mientras hay avisos en pantalla y el HUD está visible:
    /// el resto del tiempo su lógica no corre.
    /// </summary>
    public sealed class ToastFeed : IUpdatable
    {
        private const float FadeIn = 0.15f;
        private const float FadeOut = 0.5f;
        private const float Rise = 26f;
        private const float RowHeight = 38f;
        private const float FirstRowY = -136f;

        private readonly ObjectPool<ToastView> _pool;
        private readonly List<ToastView> _active;
        private readonly IUpdateScheduler _scheduler;
        private readonly float _duration;
        private readonly int _rows;
        private bool _running;
        private bool _suspended = true;
        private int _nextRow;

        public ToastFeed(UiFactory factory, Transform parent, IUpdateScheduler scheduler)
        {
            _scheduler = scheduler;
            _duration = Mathf.Max(0.5f, factory.Skin.toastDuration);
            var size = Mathf.Max(1, factory.Skin.toastPoolSize);
            _rows = Mathf.Min(size, 3);
            _active = new List<ToastView>(size);
            _pool = new ObjectPool<ToastView>(() => new ToastView(factory, parent),
                onGet: t => t.SetVisible(true), onRelease: t => t.SetVisible(false), initialCapacity: size, maxSize: size);
            _pool.Prewarm(size);
        }

        /// <summary>Muestra un aviso. Si el pool está lleno se descarta: nunca se crean vistas nuevas.</summary>
        public ToastView Push()
        {
            var toast = _pool.Get();
            if (toast == null)
                return null;

            toast.Age = 0f;
            toast.BaseY = FirstRowY - (_nextRow % _rows) * RowHeight;
            _nextRow++;
            toast.Rect.anchoredPosition = new Vector2(0f, toast.BaseY);
            toast.SetAlpha(0f);
            _active.Add(toast);
            UpdateRunning();
            return toast;
        }

        /// <summary>El HUD se ocultó: la animación se congela sin consumir ticks.</summary>
        public void Suspend()
        {
            _suspended = true;
            UpdateRunning();
        }

        public void Resume()
        {
            _suspended = false;
            UpdateRunning();
        }

        public void Tick(float deltaTime)
        {
            for (var i = _active.Count - 1; i >= 0; i--)
            {
                var toast = _active[i];
                toast.Age += deltaTime;
                if (toast.Age >= _duration)
                {
                    _pool.Release(toast);
                    // Swap-remove: O(1) y sin mover el resto de la lista.
                    _active[i] = _active[_active.Count - 1];
                    _active.RemoveAt(_active.Count - 1);
                    continue;
                }

                var alpha = Mathf.Min(1f, toast.Age / FadeIn) * Mathf.Min(1f, (_duration - toast.Age) / FadeOut);
                toast.SetAlpha(alpha);
                toast.Rect.anchoredPosition = new Vector2(0f, toast.BaseY + Rise * (toast.Age / _duration));
            }

            if (_active.Count == 0)
                _nextRow = 0;
            UpdateRunning();
        }

        private void UpdateRunning()
        {
            var shouldRun = !_suspended && _active.Count > 0;
            if (shouldRun == _running)
                return;
            _running = shouldRun;
            if (shouldRun)
                _scheduler.Register(this, UpdateRegistration.EveryFrame(UpdateOrder.Ui));
            else
                _scheduler.Unregister(this);
        }
    }
}
