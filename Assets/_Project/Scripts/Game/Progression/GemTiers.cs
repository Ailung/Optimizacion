using Opti.Game.Config;

namespace Opti.Game.Progression
{
    /// <summary>Tamaño del alma de XP según lo que vale: 0 = chica, 1 = mediana, 2 = grande.</summary>
    public static class GemTiers
    {
        public const int Count = 3;
        public const int Small = 0;
        public const int Medium = 1;
        public const int Large = 2;

        public static int For(int experience, GemSettings settings)
        {
            if (settings == null)
                return Small;
            if (experience >= settings.largeValue)
                return Large;
            return experience >= settings.mediumValue ? Medium : Small;
        }
    }
}
