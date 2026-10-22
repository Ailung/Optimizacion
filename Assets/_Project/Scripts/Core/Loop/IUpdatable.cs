namespace Opti.Core.Loop
{
    /// <summary>Sistema que recibe ticks del UpdateManager en lugar de usar Update().</summary>
    public interface IUpdatable
    {
        /// <param name="deltaTime">Tiempo transcurrido desde el último tick de este sistema (respeta su intervalo).</param>
        void Tick(float deltaTime);
    }
}
