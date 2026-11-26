using Opti.Game.Config;

namespace Opti.Game.Progression
{
    /// <summary>Aplica el efecto de un pergamino. PickupSystem lo llama apenas el jugador lo toma.</summary>
    public interface IPowerUpEffects
    {
        void Apply(PickupKind kind);
    }
}
