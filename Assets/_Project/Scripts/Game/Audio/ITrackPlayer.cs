using UnityEngine;

namespace Opti.Game.Audio
{
    /// <summary>Reproduce un tema largo (música o ambiente) y pasa de uno a otro con un fundido cruzado.</summary>
    public interface ITrackPlayer
    {
        /// <summary>Pasa a <paramref name="clip"/> con un fundido. Si ya está sonando, no hace nada. Con null, se detiene.</summary>
        void Play(AudioClip clip, bool loop);

        /// <summary>Baja el volumen hasta silenciarse y se detiene.</summary>
        void Stop();

        /// <summary>Multiplicador de volumen temporal, por ejemplo para bajar la música en la pausa. 1 = normal.</summary>
        void SetDuck(float volume);
    }
}
