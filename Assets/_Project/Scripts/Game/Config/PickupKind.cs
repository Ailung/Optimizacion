namespace Opti.Game.Config
{
    /// <summary>
    /// Tipos de objeto que se pueden recoger. None = un barril que no soltó nada.
    /// Experience y Heal se aplican al tomarlos; el resto son pergaminos que van a la ranura del HUD y se usan con Q.
    /// </summary>
    public enum PickupKind
    {
        None = 0,
        Experience = 1,
        Heal = 2,
        Magnet = 3,
        Shield = 4,
        /// <summary>Agua bendita: daña a todos los enemigos alrededor del jugador.</summary>
        HolyWater = 5,
        /// <summary>Reloj de arena: congela a los enemigos unos segundos.</summary>
        Hourglass = 6
    }
}
