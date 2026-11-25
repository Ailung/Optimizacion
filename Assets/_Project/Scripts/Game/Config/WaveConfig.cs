using System;
using UnityEngine;

namespace Opti.Game.Config
{
    /// <summary>Curvas de dificultad. El eje X va de 0 (primera ronda) a 1 (última ronda).</summary>
    [Serializable]
    public sealed class DifficultyCurves
    {
        public AnimationCurve spawnsPerSecond = AnimationCurve.Linear(0f, 1f, 1f, 12f);
        public AnimationCurve healthMultiplier = AnimationCurve.Linear(0f, 1f, 1f, 6f);
        public AnimationCurve speedMultiplier = AnimationCurve.Linear(0f, 1f, 1f, 1.6f);
        public AnimationCurve meleeWeight = AnimationCurve.Linear(0f, 1f, 1f, 0.5f);
        public AnimationCurve rangedWeight = AnimationCurve.Linear(0f, 0f, 1f, 0.3f);
        public AnimationCurve kamikazeWeight = AnimationCurve.Linear(0f, 0f, 1f, 0.3f);
    }

    [Serializable]
    public sealed class EliteSettings
    {
        [Tooltip("Aparece un élite al empezar cada N rondas.")]
        public int everyRounds = 5;
        public float healthMultiplier = 15f;
        public float scale = 2f;
        public int experienceMultiplier = 20;
    }

    /// <summary>
    /// Respawn de enemigos que quedaron muy lejos del jugador: en lugar de seguirlo en una
    /// "pelota" infinita, se ocultan y la misma instancia reaparece en el anillo de spawn,
    /// usando los turnos del spawner (al mismo ritmo que los spawns nuevos, nunca de golpe).
    /// </summary>
    [Serializable]
    public sealed class RecycleSettings
    {
        public bool enabled = true;
        [Tooltip("Distancia al jugador (plano XZ) a partir de la cual el enemigo se oculta y espera su respawn. " +
                 "Se fuerza a ser mayor que spawnDistance.y para que no reaparezca y vuelva a ocultarse en loop.")]
        public float distance = 28f;
        [Tooltip("Arco en grados, centrado hacia donde mira el jugador, en el que reaparecen. 360 = cualquier lado.")]
        public float aheadArcDegrees = 120f;
        [Tooltip("Cada cuántos frames se revisa a cada enemigo (el chequeo se reparte entre frames).")]
        public int checkStride = 8;
    }

    [CreateAssetMenu(menuName = "Opti/Wave Config", fileName = "WaveConfig")]
    public sealed class WaveConfig : ScriptableObject
    {
        public int roundCount = 20;
        [Tooltip("Duración de cada ronda en segundos. Bajarla para probar o perfilar rondas avanzadas rápido.")]
        public float roundDuration = 60f;
        [Tooltip("Tope de enemigos vivos. Protege el framerate y el tamaño de los pools.")]
        public int maxAliveEnemies = 400;
        public Vector2 spawnDistance = new Vector2(18f, 26f);
        [Tooltip("Mitad del tamaño del mapa en X/Z, centrado en el origen.")]
        public Vector2 arenaHalfExtents = new Vector2(38f, 38f);
        public DifficultyCurves difficulty = new DifficultyCurves();
        public EliteSettings elite = new EliteSettings();
        public RecycleSettings recycle = new RecycleSettings();
    }
}
