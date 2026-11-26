namespace Opti.Game.Config
{
    /// <summary>
    /// Tipos de objeto que se pueden recoger. None = un barril que no soltó nada.
    /// Todos se aplican al tomarlos; Heal y los siguientes son lo que sueltan los barriles (pergaminos).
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
