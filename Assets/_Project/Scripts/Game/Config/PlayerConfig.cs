using UnityEngine;

namespace Opti.Game.Config
{
    [CreateAssetMenu(menuName = "Opti/Player Config", fileName = "PlayerConfig")]
    public sealed class PlayerConfig : ScriptableObject
    {
        public float moveSpeed = 6f;
        public float jumpHeight = 1.6f;
        public float gravity = -25f;
        public float maxHealth = 100f;
        public float pickupRadius = 3f;
        [Tooltip("Segundos de invulnerabilidad después de recibir daño.")]
        public float invulnerability = 0.35f;
        public float radius = 0.5f;
    }
}
