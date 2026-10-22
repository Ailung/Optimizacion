using UnityEngine;

namespace Opti.Game.Config
{
    /// <summary>Datos de un tipo de enemigo. La lógica vive en EnemySystem y en los IEnemyBehaviour.</summary>
    [CreateAssetMenu(menuName = "Opti/Enemy Config", fileName = "EnemyConfig")]
    public sealed class EnemyConfig : ScriptableObject
    {
        public EnemyKind kind;
        public GameObject prefab;
        public float maxHealth = 10f;
        public float moveSpeed = 3f;
        [Tooltip("Daño por golpe (melee), por proyectil (ranged) o por explosión (kamikaze).")]
        public float damage = 5f;
        [Tooltip("Distancia a la que ataca (melee/ranged) o explota (kamikaze).")]
        public float attackRange = 1.2f;
        public float attackCooldown = 1f;
        public int experience = 1;
        [Tooltip("Velocidad del proyectil (ranged) o radio de la explosión (kamikaze).")]
        public float special = 8f;
        public float radius = 0.5f;
    }
}
