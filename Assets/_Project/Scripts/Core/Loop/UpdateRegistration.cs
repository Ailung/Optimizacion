namespace Opti.Core.Loop
{
    /// <summary>Parámetros con los que se registra un sistema en el UpdateManager.</summary>
    public readonly struct UpdateRegistration
    {
        public readonly UpdatePhase Phase;
        public readonly int Order;

        /// <summary>Segundos entre ticks. 0 = todos los frames (frecuente); por ejemplo 0.25 = 4 veces por segundo (no frecuente).</summary>
        public readonly float Interval;

        /// <summary>Si es false, el sistema sigue corriendo con el juego en pausa (por ejemplo la UI de pausa).</summary>
        public readonly bool Pausable;

        public UpdateRegistration(UpdatePhase phase, int order, float interval = 0f, bool pausable = true)
        {
            Phase = phase;
            Order = order;
            Interval = interval < 0f ? 0f : interval;
            Pausable = pausable;
        }

        public static UpdateRegistration EveryFrame(int order, bool pausable = true)
            => new UpdateRegistration(UpdatePhase.Update, order, 0f, pausable);

        public static UpdateRegistration Every(float interval, int order, bool pausable = true)
            => new UpdateRegistration(UpdatePhase.Update, order, interval, pausable);

        public static UpdateRegistration Fixed(int order)
            => new UpdateRegistration(UpdatePhase.FixedUpdate, order);

        public static UpdateRegistration Late(int order, bool pausable = true)
            => new UpdateRegistration(UpdatePhase.LateUpdate, order, 0f, pausable);
    }
}
