using System;
using Opti.Game.Config;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Opti.Game.Audio
{
    /// <summary>
    /// Reproductor de música que sobrevive a los cambios de escena: sus dos AudioSources viven en un objeto
    /// DontDestroyOnLoad, así al reiniciar la partida o cambiar de mapa el tema sigue sonando sin cortarse.
    /// Si la escena nueva pide el mismo tema, <see cref="CrossfadeTrackPlayer.Play"/> no hace nada; si pide otro,
    /// pasa con el fundido cruzado de siempre.
    /// <para>
    /// No es un Singleton: la única referencia la guarda <see cref="MusicHandoff"/> en el Bootstrap (el único punto
    /// del juego con estado entre escenas) y le llega a cada GameContext por constructor. El reproductor se vuelve a
    /// registrar en el UpdateManager de cada escena con <see cref="CrossfadeTrackPlayer.Attach"/>.
    /// </para>
    /// </summary>
    public sealed class PersistentMusic : IDisposable
    {
        private readonly GameObject _root;

        public PersistentMusic(AudioConfig config, IAudioVolumes volumes)
        {
            Config = config ?? throw new ArgumentNullException(nameof(config));
            _root = new GameObject("[Música]");
            Object.DontDestroyOnLoad(_root);
            Player = new CrossfadeTrackPlayer(AudioChannel.Music, config, volumes, config.music.crossfadeSeconds,
                ignoreListenerPause: true, _root.transform, null);
        }

        public AudioConfig Config { get; }
        public CrossfadeTrackPlayer Player { get; }

        /// <summary>False si Unity ya destruyó el objeto (por ejemplo al salir de Play Mode sin recargar el dominio).</summary>
        public bool IsAlive => _root != null;

        public void Dispose()
        {
            if (_root != null)
                Object.Destroy(_root);
        }
    }
}
