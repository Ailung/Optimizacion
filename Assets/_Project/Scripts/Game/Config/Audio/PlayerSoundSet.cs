using System;

namespace Opti.Game.Config
{
    /// <summary>Sonidos del jugador. Cualquiera puede quedar vacío: ese evento simplemente no suena.</summary>
    [Serializable]
    public sealed class PlayerSoundSet
    {
        public SoundCue hurt;
        public SoundCue death;
        public SoundCue jump;
        public SoundCue levelUp;
        public SoundCue pickupExperience;
        public SoundCue pickupHeal;
        public WeaponSound[] weapons;
    }
}
