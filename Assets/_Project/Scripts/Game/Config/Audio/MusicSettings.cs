using System;
using UnityEngine;

namespace Opti.Game.Config
{
    /// <summary>Qué música suena en cada momento de la partida y cómo se pasa de un tema a otro.</summary>
    [Serializable]
    public sealed class MusicSettings
    {
        public AudioClip menu;
        [Tooltip("Temas de las rondas, del más tranquilo al más intenso. Se reparten en partes iguales entre todas las rondas.")]
        public AudioClip[] rounds;
        public AudioClip victory;
        public AudioClip defeat;
        [Min(0f)] public float crossfadeSeconds = 1.5f;
        [Tooltip("Volumen relativo de la música mientras está abierto el menú de pausa o la elección de mejora.")]
        [Range(0f, 1f)] public float pauseVolume = 0.35f;
    }
}
