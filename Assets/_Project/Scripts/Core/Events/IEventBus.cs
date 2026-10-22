using System;

namespace Opti.Core.Events
{
    /// <summary>
    /// Bus de eventos tipado. Permite que los sistemas se comuniquen sin conocerse
    /// (por ejemplo EnemySystem publica EnemyKilled y la UI lo escucha sin referencia directa).
    /// Los eventos son structs para no generar basura al publicarlos.
    /// </summary>
    public interface IEventBus
    {
        void Subscribe<T>(Action<T> handler) where T : struct;
        void Unsubscribe<T>(Action<T> handler) where T : struct;
        void Publish<T>(in T message) where T : struct;
    }
}
