using System;
using UnityEngine;

namespace Opti.Game.Config
{
    /// <summary>
    /// Un mapa elegible desde el menú principal. Cada mapa es una escena con su propio Bootstrap:
    /// elegir otro mapa carga esa escena, que arranca en el menú con su ficha ya marcada.
    /// </summary>
    [Serializable]
    public sealed class MapEntry
    {
        [Tooltip("Nombre que se muestra en la ficha del menú.")]
        public string displayName;
        [Tooltip("Una o dos líneas que describen el mapa.")]
        [TextArea(2, 3)]
        public string description;
        [Tooltip("Nombre de la escena (sin .unity). Tiene que estar en Build Settings.")]
        public string sceneName;
        [Tooltip("Plano del mapa para la ficha. Va en UI/Sprites para que entre en el SpriteAtlas de la UI.")]
        public Sprite preview;
    }
}
