using UnityEngine;

namespace Opti.Game.Spatial
{
    /// <summary>
    /// Lo que los sistemas de gameplay necesitan saber del terreno para moverse sin colliders:
    /// por dónde se llega al jugador, qué pasos son válidos y a qué altura está el piso.
    /// </summary>
    public interface INavigationField
    {
        /// <summary>
        /// Dirección planar normalizada que sigue el camino más corto hacia el jugador (rodeando barandas, columnas
        /// y el borde de la plataforma). Devuelve false si no hay camino o si ya está al lado: ahí conviene ir directo.
        /// </summary>
        bool TryGetDirection(Vector3 position, out Vector3 direction);

        /// <summary>True si la recta entre los dos puntos no cruza celdas bloqueadas ni escalones más altos que el máximo.</summary>
        bool HasLineOfSight(Vector3 from, Vector3 to);

        /// <summary>
        /// Limita un movimiento de <paramref name="from"/> a <paramref name="to"/>: si el paso sube o baja más de lo permitido
        /// prueba deslizar por cada eje y, si tampoco puede, se queda donde estaba. No toca la altura.
        /// </summary>
        Vector3 ConstrainMove(Vector3 from, Vector3 to);

        /// <summary>Altura del piso caminable en ese punto (interpolada entre celdas vecinas), o <paramref name="fallback"/>.</summary>
        float HeightAt(Vector3 position, float fallback);

        /// <summary>Punto caminable y alcanzable más cercano, con la altura del piso. Para spawns de enemigos y barriles.</summary>
        Vector3 NearestWalkable(Vector3 position);
    }
}
