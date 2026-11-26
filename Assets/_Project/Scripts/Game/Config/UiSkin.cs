using TMPro;
using UnityEngine;

namespace Opti.Game.Config
{
    /// <summary>
    /// Todo lo que la UI necesita para dibujarse: sprites (empaquetados en un único SpriteAtlas),
    /// fuentes TextMeshPro, colores y tamaños de los pools. La UI se arma por código a partir de este
    /// asset, así la escena no guarda referencias a cada botón ni hace falta un MonoBehaviour para la UI.
    /// Lo genera el menú <c>Opti &gt; UI &gt; Generar skin de UI</c>.
    /// </summary>
    [CreateAssetMenu(menuName = "Opti/UI Skin", fileName = "UiSkin")]
    public sealed class UiSkin : ScriptableObject
    {
        [Tooltip("Sprites de la UI, buscados por nombre (ver UiSpriteId). Tienen que estar todos en el mismo " +
                 "SpriteAtlas para que las imágenes compartan textura y se agrupen en pocos draw calls.")]
        public Sprite[] sprites;
        [Tooltip("Fuente de títulos (IM Fell English SC). Sin asignar se usa la fuente por defecto de TextMeshPro.")]
        public TMP_FontAsset titleFont;
        [Tooltip("Fuente de textos (Crimson Pro). Sin asignar se usa la fuente por defecto de TextMeshPro.")]
        public TMP_FontAsset bodyFont;
        public UiPalette palette = new UiPalette();
        [Tooltip("Resolución de referencia del CanvasScaler.")]
        public Vector2 referenceResolution = new Vector2(1280f, 720f);
        [Tooltip("Avisos flotantes simultáneos (ronda nueva, élite, curación). Se crean al inicio y se reciclan.")]
        public int toastPoolSize = 6;
        [Tooltip("Segundos que dura un aviso flotante.")]
        public float toastDuration = 2.4f;
        [Tooltip("Segundos que tarda en desvanecerse el borde rojo al recibir daño.")]
        public float damageFlashDuration = 0.35f;
    }
}
