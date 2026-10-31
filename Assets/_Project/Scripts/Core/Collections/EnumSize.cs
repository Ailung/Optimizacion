using System;

namespace Opti.Core.Collections
{
    /// <summary>
    /// Tamaño necesario para un array indexado por el valor de un enum (valor máximo + 1).
    /// Permite reemplazar un Dictionary&lt;Enum, T&gt; por un array: acceso O(1) sin hashing.
    /// Se calcula una sola vez por tipo de enum.
    /// </summary>
    public static class EnumSize<TEnum> where TEnum : struct, Enum
    {
        public static readonly int Count = Compute();

        private static int Compute()
        {
            var max = -1;
            foreach (var value in Enum.GetValues(typeof(TEnum)))
                max = Math.Max(max, Convert.ToInt32(value));
            return max + 1;
        }
    }
}
