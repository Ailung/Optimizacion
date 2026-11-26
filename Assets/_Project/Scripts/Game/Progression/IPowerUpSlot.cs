using Opti.Game.Config;

namespace Opti.Game.Progression
{
    /// <summary>Ranura de un pergamino. PickupSystem guarda acá lo que no se aplica al tomarlo.</summary>
    public interface IPowerUpSlot
    {
        /// <summary>Pergamino guardado, o <see cref="PickupKind.None"/>.</summary>
        PickupKind Stored { get; }

        /// <summary>Guarda el pergamino. Si ya había uno, ese se usa en el acto para dejarle lugar.</summary>
        void Store(PickupKind kind);
    }
}
