using UnityEngine;

namespace Opti.Game.Config
{
    /// <summary>Raíz de la configuración. Bootstrap solo necesita esta referencia.</summary>
    [CreateAssetMenu(menuName = "Opti/Game Config", fileName = "GameConfig")]
    public sealed class GameConfig : ScriptableObject
    {
        public PlayerConfig player;
        public EnemyConfig[] enemies;
        public WaveConfig waves;
        public UpgradeCatalog upgrades;
        public ProgressionConfig progression;
        public VfxConfig vfx;
        [Tooltip("Opcional: sin LootConfig no aparecen barriles ni power-ups.")]
        public LootConfig loot;
        [Tooltip("Opcional: sin AudioConfig el juego corre en silencio.")]
        public AudioConfig audio;
        [Tooltip("Vista del proyectil enemigo.")]
        public GameObject enemyProjectilePrefab;
        public float enemyProjectileRadius = 0.3f;
    }
}
