namespace Opti.Game.UI
{
    /// <summary>
    /// Textos fijos de la UI precalculados: los números romanos de los niveles de mejora y los
    /// subtítulos "del II al III". Así mostrar una mejora no concatena strings.
    /// </summary>
    public static class UiText
    {
        private static readonly string[] Roman = { "", "I", "II", "III", "IV", "V", "VI", "VII", "VIII", "IX", "X" };
        private static readonly string[] Steps =
        {
            "", "", "del I al II", "del II al III", "del III al IV", "del IV al V",
            "del V al VI", "del VI al VII", "del VII al VIII", "del VIII al IX", "del IX al X"
        };

        public static string ToRoman(int level) => level > 0 && level < Roman.Length ? Roman[level] : string.Empty;

        /// <summary>Subtítulo de la carta de mejora para pasar al nivel <paramref name="nextLevel"/>.</summary>
        public static string Step(int nextLevel) => nextLevel > 1 && nextLevel < Steps.Length ? Steps[nextLevel] : string.Empty;
    }
}
