namespace Opti.Core.Loop
{
    /// <summary>Lo que ven los sistemas del UpdateManager: solo registrarse y desregistrarse.</summary>
    public interface IUpdateScheduler
    {
        void Register(IUpdatable updatable, in UpdateRegistration registration);
        void Unregister(IUpdatable updatable);
    }
}
