using UnityEngine;

namespace Opti.Game.Config
{
    /// <summary>
    /// Configuración propia del nivel (mapa, luces y cámara). Va aparte de <see cref="GameConfig"/>, que ya tiene
    /// sus 10 campos, y se asigna en el Bootstrap. Es opcional: sin ella los enemigos vuelven al raycast al piso
    /// y no hay parpadeo de luces ni corte de decoración por distancia.
    /// </summary>
    [CreateAssetMenu(menuName = "Opti/Level Config", fileName = "LevelConfig")]
    public sealed class LevelConfig : ScriptableObject
    {
        public NavigationSettings navigation = new NavigationSettings();
        public LightFlickerSettings flicker = new LightFlickerSettings();
        [Tooltip("Capa de la decoración chica (props). La cámara la deja de dibujar más allá de decorCullDistance. -1 = sin corte.")]
        public int decorLayer = 8;
        [Tooltip("Distancia (profundidad de cámara) a partir de la cual no se dibuja la capa de decoración. 0 = sin corte.")]
        public float decorCullDistance = 40f;
    }
}
