using UnityEngine;

namespace Opti.Game.Config
{
    [CreateAssetMenu(menuName = "Opti/Progression Config", fileName = "ProgressionConfig")]
    public sealed class ProgressionConfig : ScriptableObject
    {
        [Tooltip("Vista del alma chica de XP.")]
        public GameObject experienceGemPrefab;
        public GameObject healPickupPrefab;
        [Tooltip("XP para pasar de nivel 1 a 2.")]
        public int baseExperience = 5;
        [Tooltip("XP extra que se suma por cada nivel.")]
        public int experiencePerLevel = 6;
        [Tooltip("Velocidad máxima de vuelo de las almas y los pergaminos hacia el jugador.")]
        public float magnetSpeed = 14f;
        public float healAmount = 25f;
        public int maxPickups = 600;
        [Tooltip("Vida de los objetos destructibles del mapa.")]
        public float destructibleHealth = 15f;
        [Tooltip("Tamaños, fusión y vuelo de las almas de XP.")]
        public GemSettings gems = new GemSettings();
    }
}
