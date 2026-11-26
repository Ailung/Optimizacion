using System;
using UnityEngine;

namespace Opti.Game.Config
{
    /// <summary>
    /// Parámetros del campo de navegación de los enemigos (<see cref="Opti.Game.Spatial.NavigationField"/>):
    /// una grilla de alturas que se mide una sola vez al empezar y un flow field hacia el jugador.
    /// </summary>
    [Serializable]
    public sealed class NavigationSettings
    {
        public bool enabled = true;
        [Tooltip("Lado de cada celda en metros. 1 m alcanza para barandas y escalones del pack.")]
        public float cellSize = 1f;
        [Tooltip("Diferencia de altura máxima que un enemigo puede subir o bajar entre celdas. " +
                 "Las escaleras suben ~0,5 m por metro; el borde de la plataforma (2 m) y las barandas (1,25 m) no se pasan.")]
        public float maxStep = 0.6f;
        [Tooltip("Segundos entre recálculos del flow field. Solo se recalcula si el jugador cambió de celda.")]
        public float repathInterval = 0.25f;
        [Tooltip("Altura desde la que se tiran los raycasts al medir el mapa. Tiene que quedar arriba de todo lo caminable.")]
        public float probeHeight = 12f;
        [Tooltip("Más cerca que esto del jugador (y con camino directo) el enemigo va en línea recta.")]
        public float directRange = 2.5f;
    }
}
