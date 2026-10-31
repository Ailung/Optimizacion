using System;
using UnityEngine;
using UnityEngine.Audio;

namespace Opti.Game.Config
{
    /// <summary>Volumen, cantidad de voces y salida de mezcla de un canal de audio.</summary>
    [Serializable]
    public sealed class ChannelSettings
    {
        public AudioChannel channel;
        [Range(0f, 1f)] public float volume = 1f;
        [Tooltip("AudioSources reservadas para el canal. Se crean al inicio y se reciclan (pooling de voces). No aplica a Music.")]
        [Min(0)] public int voices = 8;
        [Tooltip("Opcional: grupo de un AudioMixer para efectos o control fino de la mezcla.")]
        public AudioMixerGroup output;
    }
}
