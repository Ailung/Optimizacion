using System;
using Opti.Game.Config;
using UnityEngine;

namespace Opti.Bootstrap
{
    /// <summary>Las únicas referencias que la escena le pasa al código. Se asignan en el Bootstrap.</summary>
    [Serializable]
    public struct SceneReferences
    {
        public GameConfig config;
        public CharacterController player;
        public Camera camera;
        [Tooltip("Skin de la UI (sprites del atlas, fuentes y colores). La UI se arma por código con esto.")]
        public UiSkin ui;
        [Tooltip("Opcional: navegación de enemigos, parpadeo de luces y corte de decoración del mapa.")]
        public LevelConfig level;
        [Tooltip("Luces de fuego en tiempo real que parpadean (los braseros). Las antorchas de pared son Baked y no van acá.")]
        public Light[] flickerLights;
    }
}
