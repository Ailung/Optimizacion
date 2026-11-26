using Opti.Game.Config;
using UnityEngine;

namespace Opti.Game.Audio
{
    /// <summary>Reproduce efectos de sonido cortos. Lo usan los sistemas que traducen eventos del juego a sonidos.</summary>
    public interface ISoundPlayer
    {
        /// <summary>
        /// Registra un sonido una sola vez (al inicializar) y devuelve su handle.
        /// Con <c>null</c> devuelve <see cref="SoundHandle.None"/>. Registrar dos veces el mismo cue devuelve el mismo handle.
        /// </summary>
        SoundHandle Register(SoundCue cue);

        /// <summary>Reproduce el sonido en una posición del mundo. Si no hay voz disponible, se descarta.</summary>
        void Play(SoundHandle sound, Vector3 position);

        /// <summary>Igual, multiplicando el pitch del cue por <paramref name="pitchScale"/> (cadenas de almas).</summary>
        void Play(SoundHandle sound, Vector3 position, float pitchScale);

        /// <summary>Reproduce el sonido sobre el oyente, sin atenuación por distancia (avisos, interfaz).</summary>
        void Play(SoundHandle sound);
    }
}
