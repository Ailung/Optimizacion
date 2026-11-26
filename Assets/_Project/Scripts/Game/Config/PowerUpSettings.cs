using System;
using UnityEngine;

namespace Opti.Game.Config
{
    /// <summary>Pergaminos de los barriles: vistas de los nuevos, cuánto duran en el piso y el efecto de cada uno.</summary>
    [Serializable]
    public sealed class PowerUpSettings
    {
        public GameObject holyWaterPrefab;
        public GameObject hourglassPrefab;
        [Tooltip("Segundos que un pergamino (o la curación) queda en el piso antes de desaparecer. 0 = no desaparece.")]
        [Min(0f)] public float floorLifetime = 30f;
        [Tooltip("Radio de la explosión del agua bendita.")]
        [Min(0f)] public float holyWaterRadius = 8f;
        [Tooltip("Daño del agua bendita a cada enemigo dentro del radio.")]
        [Min(0f)] public float holyWaterDamage = 60f;
        [Tooltip("Segundos que el reloj de arena congela a los enemigos.")]
        [Min(0f)] public float freezeDuration = 4f;
    }
}
