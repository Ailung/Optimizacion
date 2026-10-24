using System;
using UnityEngine;

namespace Opti.Game.Config
{
    [Serializable]
    public sealed class DamageFeedbackSettings
    {
        [Tooltip("Color al que se tiñe el jugador en el instante del golpe.")]
        public Color flashColor = new Color(1f, 0.15f, 0.15f);
        public float flashDuration = 0.15f;
        [Tooltip("Cada cuántos segundos parpadea el jugador mientras es invulnerable.")]
        public float blinkInterval = 0.06f;
        [Tooltip("Desplazamiento máximo de la cámara en metros.")]
        public float cameraShake = 0.25f;
        public float shakeDuration = 0.2f;
    }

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
        public DamageFeedbackSettings damageFeedback = new DamageFeedbackSettings();
    }
}
