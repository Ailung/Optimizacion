using UnityEngine;

namespace Opti.Game.Config
{
    /// <summary>
    /// Raíz de la configuración de audio: mezcla por canal, atenuación 3D, música y qué sonido
    /// corresponde a cada evento del juego. Todo se ajusta desde el Inspector, sin tocar código.
    /// </summary>
    [CreateAssetMenu(menuName = "Opti/Audio/Audio Config", fileName = "AudioConfig")]
    public sealed class AudioConfig : ScriptableObject
    {
        [Range(0f, 1f)] public float masterVolume = 1f;
        [Tooltip("Una entrada por canal. Si falta un canal, sus sonidos no tienen voces y no suenan.")]
        public ChannelSettings[] channels;
        public SpatialSettings spatial = new SpatialSettings();
        public MusicSettings music = new MusicSettings();
        public PlayerSoundSet player = new PlayerSoundSet();
        public EnemySoundSet enemies = new EnemySoundSet();
        public WorldSoundSet world = new WorldSoundSet();

        /// <summary>Índice de <paramref name="channel"/> en <see cref="channels"/>, o -1. O(canales), pensado para la inicialización.</summary>
        public int IndexOf(AudioChannel channel)
        {
            if (channels == null)
                return -1;
            for (var i = 0; i < channels.Length; i++)
                if (channels[i] != null && channels[i].channel == channel)
                    return i;
            return -1;
        }

        /// <summary>Configuración del canal, o null si no está cargada.</summary>
        public ChannelSettings Find(AudioChannel channel)
        {
            var index = IndexOf(channel);
            return index >= 0 ? channels[index] : null;
        }
    }
}
