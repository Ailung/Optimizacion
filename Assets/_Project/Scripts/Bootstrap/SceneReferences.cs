using System;
using Opti.Game.Config;
using UnityEngine;
using UnityEngine.UIElements;

namespace Opti.Bootstrap
{
    /// <summary>Las únicas referencias que la escena le pasa al código. Se asignan en el Bootstrap.</summary>
    [Serializable]
    public struct SceneReferences
    {
        public GameConfig config;
        public CharacterController player;
        public Camera camera;
        public UIDocument ui;
        [Tooltip("Opcional: navegación de enemigos, parpadeo de luces y corte de decoración del mapa.")]
        public LevelConfig level;
        [Tooltip("Luces de fuego en tiempo real que parpadean (los braseros). Las antorchas de pared son Baked y no van acá.")]
        public Light[] flickerLights;
    }
}
