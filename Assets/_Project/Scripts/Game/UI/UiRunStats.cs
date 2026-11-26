namespace Opti.Game.UI
{
    /// <summary>
    /// Números de la partida que muestran varias pantallas (HUD, pausa, resultado).
    /// Los actualiza <see cref="GameUiPresenter"/> desde los eventos; las pantallas solo los leen.
    /// </summary>
    public sealed class UiRunStats
    {
        public int Kills;
        public float Health = 1f;
        public float MaxHealth = 1f;
        public int Experience;
        public int ExperienceRequired = 1;
        public int Level = 1;

        /// <summary>Algo cambió desde el último refresco del HUD.</summary>
        public bool Dirty = true;
    }
}
