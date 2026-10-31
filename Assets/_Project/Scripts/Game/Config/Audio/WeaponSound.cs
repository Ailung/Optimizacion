using System;

namespace Opti.Game.Config
{
    /// <summary>Sonido que hace un tipo de arma al atacar. Si el arma no tiene entrada, ataca en silencio.</summary>
    [Serializable]
    public sealed class WeaponSound
    {
        public WeaponKind weapon;
        public SoundCue cue;
    }
}
