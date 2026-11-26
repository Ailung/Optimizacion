using System;
using UnityEngine;

namespace Opti.Game.Config
{
    /// <summary>
    /// Almas de XP: tamaños según el valor, fusión de almas chicas en grandes y cómo vuelan hacia el jugador.
    /// El alma chica usa <see cref="ProgressionConfig.experienceGemPrefab"/>; sin prefab mediano o grande,
    /// ese tamaño no existe y las almas no se funden en él.
    /// </summary>
    [Serializable]
    public sealed class GemSettings
    {
        [Tooltip("Vista del alma mediana. Opcional.")]
        public GameObject mediumPrefab;
        [Tooltip("Vista del alma grande. Opcional.")]
        public GameObject largePrefab;
        [Tooltip("XP desde la que un alma es mediana.")]
        [Min(2)] public int mediumValue = 5;
        [Tooltip("XP desde la que un alma es grande.")]
        [Min(3)] public int largeValue = 25;
        [Tooltip("Almas quietas del mismo tamaño en una celda de 2 m que se funden en una del tamaño siguiente. 0 o 1 = sin fusión.")]
        [Min(0)] public int fuseCount = 5;
        [Tooltip("Segundos entre una pasada de fusión y la siguiente.")]
        [Min(0.05f)] public float fuseInterval = 0.5f;
        [Tooltip("Segundos del arco con el que el alma sale del enemigo (o del barril).")]
        [Min(0f)] public float dropDuration = 0.3f;
        [Tooltip("Velocidad con la que el alma arranca a volar hacia el jugador. La máxima es ProgressionConfig.magnetSpeed.")]
        [Min(0f)] public float startSpeed = 3f;
        [Tooltip("Aceleración del vuelo hacia el jugador (m/s²).")]
        [Min(0f)] public float acceleration = 40f;
        [Tooltip("Segundos entre dos almas para que el sonido siga la cadena y suba un semitono.")]
        [Min(0f)] public float chainWindow = 0.4f;
    }
}
