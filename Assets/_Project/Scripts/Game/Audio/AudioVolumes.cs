using System;
using Opti.Core.Collections;
using Opti.Game.Config;

namespace Opti.Game.Audio
{
    /// <summary>
    /// Lee los volúmenes del <see cref="AudioConfig"/> en el momento de usarlos, así los cambios
    /// hechos en el Inspector durante Play Mode se aplican al instante. El canal se resuelve
    /// a un índice una sola vez, y después cada consulta es O(1).
    /// </summary>
    public sealed class AudioVolumes : IAudioVolumes
    {
        private readonly AudioConfig _config;
        private readonly int[] _indexByChannel;

        public AudioVolumes(AudioConfig config)
        {
            _config = config ?? throw new ArgumentNullException(nameof(config));

            _indexByChannel = new int[EnumSize<AudioChannel>.Count];
            for (var i = 0; i < _indexByChannel.Length; i++)
                _indexByChannel[i] = config.IndexOf((AudioChannel)i);
        }

        public float GetVolume(AudioChannel channel)
        {
            var slot = (int)channel;
            if ((uint)slot >= (uint)_indexByChannel.Length)
                return 0f;

            // Se valida el índice porque desde el Inspector se puede achicar el array en Play Mode.
            var index = _indexByChannel[slot];
            var channels = _config.channels;
            var channelVolume = index >= 0 && channels != null && index < channels.Length && channels[index] != null
                ? channels[index].volume
                : 1f;
            return _config.masterVolume * channelVolume;
        }
    }
}
