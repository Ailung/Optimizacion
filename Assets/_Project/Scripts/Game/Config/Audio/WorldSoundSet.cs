using System;
using UnityEngine;

namespace Opti.Game.Config
{
    /// <summary>Sonidos del mundo: ambiente de fondo, objetos destructibles y avisos de ronda.</summary>
    [Serializable]
    public sealed class WorldSoundSet
    {
        [Tooltip("Loop de ambiente (viento, bosque...). Suena durante la partida y se pausa con el juego.")]
        public AudioClip ambience;
        [Min(0f)] public float ambienceFadeSeconds = 2f;
        public SoundCue destructibleBreak;
        public SoundCue roundStart;
    }
}
