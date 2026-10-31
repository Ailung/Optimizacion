using Opti.Game.Config;

namespace Opti.Game.Audio
{
    /// <summary>Volumen efectivo de cada canal. Es el punto de entrada para un futuro menú de opciones.</summary>
    public interface IAudioVolumes
    {
        /// <summary>Volumen del canal multiplicado por el volumen general, entre 0 y 1. O(1).</summary>
        float GetVolume(AudioChannel channel);
    }
}
