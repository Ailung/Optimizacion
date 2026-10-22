namespace Opti.Core.Loop
{
    /// <summary>Momento del frame en que corre un sistema. Reemplaza Update / FixedUpdate / LateUpdate.</summary>
    public enum UpdatePhase
    {
        Update = 0,
        FixedUpdate = 1,
        LateUpdate = 2
    }
}
