using System;
using Opti.Core.Loop;
using Opti.Game.Config;
using UnityEngine;

namespace Opti.Game.Audio
{
    /// <summary>
    /// Pasa la música de una escena a la siguiente. Lo guarda el Bootstrap y se lo da a cada GameContext:
    /// la primera escena crea el <see cref="PersistentMusic"/> y las siguientes lo reutilizan (si usan el mismo
    /// AudioConfig). Al cerrar la aplicación se destruye, así no queda nada vivo.
    /// </summary>
    public sealed class MusicHandoff : IDisposable
    {
        private PersistentMusic _music;

        public MusicHandoff()
        {
            Application.quitting += Dispose;
        }

        /// <summary>Devuelve el reproductor de música registrado en el UpdateManager de la escena que lo pide.</summary>
        public ITrackPlayer Acquire(AudioConfig config, IAudioVolumes volumes, IUpdateScheduler scheduler)
        {
            if (_music == null || !_music.IsAlive || _music.Config != config)
            {
                _music?.Dispose();
                _music = new PersistentMusic(config, volumes);
            }

            _music.Player.Attach(scheduler);
            return _music.Player;
        }

        public void Dispose()
        {
            _music?.Dispose();
            _music = null;
        }
    }
}
