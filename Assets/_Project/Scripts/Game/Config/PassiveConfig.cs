using UnityEngine;

namespace Opti.Game.Config
{
    [CreateAssetMenu(menuName = "Opti/Passive Config", fileName = "PassiveConfig")]
    public sealed class PassiveConfig : ScriptableObject
    {
        public PassiveKind kind;
        public string displayName = "Pasiva";
        [TextArea] public string description;
        [Tooltip("Bonus por nivel. 0.1 = +10% (velocidad, daño, ataque, radio) o +10 de vida máxima. " +
                 "En Suerte, la suerte va de 0 a 1: con 0.2 y 5 niveles se llega al máximo.")]
        public float valuePerLevel = 0.1f;
    }
}
