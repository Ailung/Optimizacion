namespace Opti.Game.Config
{
    /// <summary>
    /// Canal de mezcla de un sonido. Cada canal tiene su volumen y su propio grupo de voces,
    /// así una horda de enemigos no puede dejar sin voces al jugador.
    /// </summary>
    public enum AudioChannel
    {
        Player = 0,
        Enemies = 1,
        World = 2,
        Music = 3
    }
}
