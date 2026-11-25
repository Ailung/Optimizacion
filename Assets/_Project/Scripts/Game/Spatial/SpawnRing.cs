using UnityEngine;

namespace Opti.Game.Spatial
{
    /// <summary>
    /// Elige puntos en un anillo alrededor de un centro (el jugador), dentro del mapa.
    /// Lo usan el spawner de rondas y la reubicación de enemigos lejanos. No aloca memoria.
    /// </summary>
    public static class SpawnRing
    {
        /// <summary>Punto en el anillo con un ángulo al azar.</summary>
        public static Vector3 Sample(Vector3 center, Vector2 distanceRange, Vector2 arenaHalfExtents)
        {
            return SampleAtAngle(center, Random.value * Mathf.PI * 2f, distanceRange, arenaHalfExtents);
        }

        /// <summary>
        /// Punto en el anillo dentro de un arco centrado en <paramref name="forward"/> (plano XZ).
        /// Con <paramref name="arcDegrees"/> = 360 equivale a <see cref="Sample"/>.
        /// </summary>
        public static Vector3 SampleInArc(Vector3 center, Vector3 forward, float arcDegrees,
            Vector2 distanceRange, Vector2 arenaHalfExtents)
        {
            if (arcDegrees >= 360f || forward.x * forward.x + forward.z * forward.z < 0.0001f)
                return Sample(center, distanceRange, arenaHalfExtents);

            var baseAngle = Mathf.Atan2(forward.z, forward.x);
            var halfArc = Mathf.Max(0f, arcDegrees) * 0.5f * Mathf.Deg2Rad;
            return SampleAtAngle(center, baseAngle + Random.Range(-halfArc, halfArc), distanceRange, arenaHalfExtents);
        }

        /// <summary>
        /// Si el punto cae fuera del mapa en un eje, se espeja al otro lado del centro en ese eje:
        /// así conserva la distancia al jugador en lugar de quedar pegado al borde (y a la vista).
        /// Solo se recorta si el mapa es más chico que el anillo.
        /// </summary>
        private static Vector3 SampleAtAngle(Vector3 center, float angle, Vector2 distanceRange, Vector2 arenaHalfExtents)
        {
            var distance = Random.Range(distanceRange.x, distanceRange.y);
            var x = Fit(center.x, Mathf.Cos(angle) * distance, arenaHalfExtents.x);
            var z = Fit(center.z, Mathf.Sin(angle) * distance, arenaHalfExtents.y);
            return new Vector3(x, center.y, z);
        }

        private static float Fit(float center, float offset, float halfExtent)
        {
            var value = center + offset;
            if (value < -halfExtent || value > halfExtent)
                value = center - offset;
            return Mathf.Clamp(value, -halfExtent, halfExtent);
        }
    }
}
