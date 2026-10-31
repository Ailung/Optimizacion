using System;

namespace Opti.Game.Config
{
    /// <summary>Sonidos de los enemigos. Cualquiera puede quedar vacío: ese evento simplemente no suena.</summary>
    [Serializable]
    public sealed class EnemySoundSet
    {
        public SoundCue hit;
        public SoundCue death;
        public SoundCue eliteDeath;
        public SoundCue eliteSpawn;
        public SoundCue explosion;
        public SoundCue shot;
    }
}
