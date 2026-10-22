using System;
using UnityEngine;

namespace Opti.Core.Pause
{
    /// <summary>
    /// Pausa por motivos acumulables: si el jugador abre el menú durante la elección de upgrade,
    /// cerrar el menú no reanuda el juego hasta que también se elija el upgrade.
    /// Además de frenar los sistemas pausables del UpdateManager, pone Time.timeScale en 0
    /// para que física, partículas y animaciones también se detengan.
    /// </summary>
    public sealed class PauseService : IPauseService
    {
        private PauseReason _reasons;

        public bool IsPaused => _reasons != PauseReason.None;
        public PauseReason ActiveReasons => _reasons;
        public event Action<bool> PausedChanged;

        public void Pause(PauseReason reason) => Set(_reasons | reason);
        public void Resume(PauseReason reason) => Set(_reasons & ~reason);

        private void Set(PauseReason next)
        {
            var wasPaused = IsPaused;
            _reasons = next;
            if (wasPaused == IsPaused)
                return;

            Time.timeScale = IsPaused ? 0f : 1f;
            PausedChanged?.Invoke(IsPaused);
        }
    }
}
