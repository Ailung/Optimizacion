using System;
using UnityEngine;

namespace Opti.Game.Config
{
    /// <summary>
    /// Atenuación de los sonidos 3D. El AudioListener está en la cámara cenital (unos 20 m sobre el jugador),
    /// por eso la distancia mínima es grande: lo que pasa cerca del jugador suena a volumen completo.
    /// </summary>
    [Serializable]
    public sealed class SpatialSettings
    {
        [Min(0f)] public float minDistance = 22f;
        [Min(0f)] public float maxDistance = 55f;
        public AudioRolloffMode rolloff = AudioRolloffMode.Linear;
        [Tooltip("0 desactiva el efecto Doppler, que en una cámara que sigue al jugador suena raro.")]
        [Range(0f, 5f)] public float dopplerLevel;
    }
}
