using System;
using Opti.Core.Pause;
using UnityEngine;

namespace Opti.Game.Audio
{
    /// <summary>
    /// Pausa el audio junto con el juego usando <see cref="AudioListener.pause"/>: Unity congela todos los
    /// AudioSources de una vez, salvo los marcados con ignoreListenerPause (música y sonidos de interfaz).
    /// Al destruirse deja el audio despausado, para que la escena siguiente no arranque muda.
    /// </summary>
    public sealed class AudioPauseBinding : IDisposable
    {
        private readonly IPauseService _pause;

        public AudioPauseBinding(IPauseService pause)
        {
            _pause = pause ?? throw new ArgumentNullException(nameof(pause));
            _pause.PausedChanged += Apply;
            Apply(_pause.IsPaused);
        }

        public void Dispose()
        {
            _pause.PausedChanged -= Apply;
            AudioListener.pause = false;
        }

        private static void Apply(bool paused) => AudioListener.pause = paused;
    }
}
