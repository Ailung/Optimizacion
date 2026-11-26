using UnityEngine;

namespace Opti.Game.Config
{
    /// <summary>
    /// Datos de un arma. Los campos genéricos (count, range, speed) se interpretan según el tipo:
    /// Knife = cuchillos por disparo, Orbit = cantidad de orbes, Lightning = rayos por descarga.
    /// </summary>
    [CreateAssetMenu(menuName = "Opti/Weapon Config", fileName = "WeaponConfig")]
    public sealed class WeaponConfig : ScriptableObject
    {
        public WeaponKind kind;
        public string displayName = "Arma";
        [TextArea] public string description;
        [Tooltip("Vista del arma: proyectil (Knife), orbe (Orbit) o media luna del tajo (Melee: arco de radio 1 centrado en +Z, se escala al rango). El rayo no la usa.")]
        public GameObject projectilePrefab;
        public float damage = 10f;
        public float cooldown = 1f;
        public float range = 2f;
        public float speed = 14f;
        public int count = 1;
        [Tooltip("Multiplicador de daño que se suma por cada nivel extra (0.25 = +25% por nivel).")]
        public float damagePerLevel = 0.25f;
    }
}
