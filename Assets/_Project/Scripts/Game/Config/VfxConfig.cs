using System;
using UnityEngine;

namespace Opti.Game.Config
{
    [Serializable]
    public sealed class VfxEntry
    {
        public VfxKind kind;
        [Tooltip("Prefab con un ParticleSystem en la raíz (Play On Awake desactivado).")]
        public GameObject prefab;
        public float lifetime = 1f;
        public int poolSize = 32;
    }

    [CreateAssetMenu(menuName = "Opti/Vfx Config", fileName = "VfxConfig")]
    public sealed class VfxConfig : ScriptableObject
    {
        public VfxEntry[] entries;
    }
}
