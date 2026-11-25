using System;
using UnityEngine;

namespace Opti.Game.Config
{
    /// <summary>Parpadeo de las luces de fuego dinámicas (braseros). Ver <see cref="Opti.Game.View.LightFlickerSystem"/>.</summary>
    [Serializable]
    public sealed class LightFlickerSettings
    {
        [Tooltip("Segundos entre actualizaciones. 0,05 = 20 veces por segundo: el ojo no nota la diferencia con cada frame.")]
        public float interval = 0.05f;
        [Tooltip("Variación de intensidad, en proporción de la intensidad original (0,25 = ±25 %).")]
        [Range(0f, 1f)] public float intensityAmplitude = 0.25f;
        [Tooltip("Variación del rango, en proporción del rango original.")]
        [Range(0f, 0.5f)] public float rangeAmplitude = 0.06f;
        [Tooltip("Velocidad del ruido. Más alto = fuego más nervioso.")]
        public float speed = 7f;
    }
}
