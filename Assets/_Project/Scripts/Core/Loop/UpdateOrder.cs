namespace Opti.Core.Loop
{
    /// <summary>
    /// Orden de ejecución dentro de una fase: menor valor corre primero.
    /// Se dejan huecos entre valores para poder insertar sistemas nuevos sin renumerar.
    /// </summary>
    public static class UpdateOrder
    {
        public const int Input = 0;
        public const int Player = 100;
        public const int Waves = 200;
        public const int Navigation = 250;
        public const int Enemies = 300;
        public const int Projectiles = 400;
        public const int Combat = 500;
        public const int Pickups = 600;
        public const int Vfx = 700;
        public const int Audio = 750;
        public const int Camera = 800;
        public const int Ui = 900;
    }
}
