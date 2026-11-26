using System;
using UnityEngine;

namespace Opti.Game.Config
{
    /// <summary>Probabilidad relativa de cada resultado al romper un barril. No hace falta que sumen 1.</summary>
    [Serializable]
    public sealed class DropChances
    {
        public float heal;
        public float magnet;
        public float shield;
        public float holyWater;
        public float hourglass;
        [Tooltip("Chance de no soltar nada.")]
        public float nothing;

        public DropChances(float heal, float magnet, float shield, float holyWater, float hourglass, float nothing)
        {
            this.heal = heal;
            this.magnet = magnet;
            this.shield = shield;
            this.holyWater = holyWater;
            this.hourglass = hourglass;
            this.nothing = nothing;
        }
    }

    [Serializable]
    public sealed class BarrelSettings
    {
        [Tooltip("Segundos entre la aparición de un barril y el siguiente.")]
        public float spawnInterval = 10f;
        [Tooltip("Barriles que puede haber a la vez en el mapa. Es también el tamaño del pool.")]
        public int maxAlive = 6;
        [Tooltip("Distancia mínima y máxima al jugador a la que aparecen.")]
        public Vector2 spawnDistance = new Vector2(12f, 22f);
        [Tooltip("Un barril más lejos que esto vuelve al pool, para que no se acumulen donde el jugador ya no va.")]
        public float despawnDistance = 40f;
    }

    /// <summary>
    /// Barriles que aparecen con el tiempo y lo que sueltan al romperse: curación (se aplica al tomarla) o un
    /// pergamino que va a la ranura del HUD y se usa con Q: imán (atrae todas las almas de XP), escudo
    /// (invulnerabilidad temporal), agua bendita (daño en área) o reloj de arena (congela a los enemigos).
    /// La suerte del jugador (0 a 1) interpola entre <see cref="chancesNoLuck"/> y <see cref="chancesMaxLuck"/>.
    /// </summary>
    [CreateAssetMenu(menuName = "Opti/Loot Config", fileName = "LootConfig")]
    public sealed class LootConfig : ScriptableObject
    {
        public GameObject barrelPrefab;
        public GameObject magnetPickupPrefab;
        public GameObject shieldPickupPrefab;
        [Tooltip("Vista del escudo alrededor del jugador mientras dura. Opcional.")]
        public GameObject shieldVisualPrefab;
        public BarrelSettings barrels = new BarrelSettings();
        [Tooltip("Probabilidades sin suerte.")]
        public DropChances chancesNoLuck = new DropChances(0.34f, 0.12f, 0.12f, 0.08f, 0.08f, 0.26f);
        [Tooltip("Probabilidades con la suerte al máximo (pasiva Suerte en su último nivel).")]
        public DropChances chancesMaxLuck = new DropChances(0.40f, 0.15f, 0.15f, 0.15f, 0.15f, 0f);
        [Tooltip("Segundos de invulnerabilidad que da el escudo.")]
        public float shieldDuration = 6f;
        [Tooltip("Pergaminos nuevos, cuánto duran en el piso y sus efectos.")]
        public PowerUpSettings powerUps = new PowerUpSettings();
    }
}
