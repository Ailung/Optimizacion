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
        [Tooltip("Los hijos de este objeto son los destructibles del mapa.")]
        public Transform destructibles;
    }
}
