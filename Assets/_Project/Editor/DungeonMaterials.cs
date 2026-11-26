using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace Opti.Editor
{
    /// <summary>
    /// Variantes de material para el piso y las paredes del pack. El pack trae texturas de piso v1, v2 y v3 y de pared
    /// v1, v2 y v3, pero solo materiales para piso v3 y pared v1/v3: acá se crean los que faltan (copiando el material
    /// original y cambiando las texturas) y unos pocos tintes. Son pocos materiales a propósito: cada material distinto
    /// es un lote más del static batching, así que la variedad sale de mezclar 6 u 8 materiales, no cientos.
    /// Todos con GPU Instancing. Se guardan en Generated/Materials/Dungeon y se reusan si ya existen.
    /// </summary>
    internal static class DungeonMaterials
    {
        private const string Folder = "Assets/_Project/Generated/Materials/Dungeon";
        private const string PackRoot = "Assets/Fantastic Dungeon Pack";
        private const string FloorBase = "M_MOD_Floor_01_v3";
        private const string WallBase = "M_MOD_Wall_01_v1";

        private static readonly Dictionary<string, Material> Cache = new Dictionary<string, Material>();

        /// <summary>Piso con la textura v1, v2 o v3 del pack y un tinte (blanco = sin tinte).</summary>
        public static Material Floor(int version, string tintName, Color tint)
            => Variant(FloorBase, "Floor", version, tintName, tint);

        /// <summary>Pared con la textura v1, v2 o v3 del pack y un tinte.</summary>
        public static Material Wall(int version, string tintName, Color tint)
            => Variant(WallBase, "Wall", version, tintName, tint);

        /// <summary>Material original del pack que usan las baldosas o paredes, para saber qué reemplazar.</summary>
        public static Material Original(bool floor) => LoadPack<Material>(floor ? FloorBase : WallBase, "t:Material");

        /// <summary>Reemplaza en todos los renderers de la instancia el material <paramref name="from"/> por <paramref name="to"/>.</summary>
        public static void Swap(GameObject instance, Material from, Material to)
        {
            if (instance == null || from == null || to == null)
                return;
            foreach (var renderer in instance.GetComponentsInChildren<Renderer>())
            {
                var materials = renderer.sharedMaterials;
                var changed = false;
                for (var i = 0; i < materials.Length; i++)
                {
                    if (materials[i] != from)
                        continue;
                    materials[i] = to;
                    changed = true;
                }
                if (changed)
                    renderer.sharedMaterials = materials;
            }
        }

        private static Material Variant(string baseName, string kind, int version, string tintName, Color tint)
        {
            var name = $"M_{kind}_v{version}_{tintName}";
            if (Cache.TryGetValue(name, out var cached) && cached != null)
                return cached;

            var path = $"{Folder}/{name}.mat";
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material == null)
            {
                var source = LoadPack<Material>(baseName, "t:Material");
                if (source == null)
                    return null;

                material = new Material(source) { name = name, enableInstancing = true };
                var prefix = $"T_ENV_MOD_{kind}_01_v{version}";
                SetTexture(material, "_BaseMap", prefix + "_BC");
                SetTexture(material, "_BumpMap", prefix + "_N");
                SetTexture(material, "_MetallicGlossMap", prefix + "_MTSM");
                material.SetColor("_BaseColor", tint);
                EditorFolders.Ensure(Folder);
                AssetDatabase.CreateAsset(material, path);
            }

            Cache[name] = material;
            return material;
        }

        private static void SetTexture(Material material, string property, string textureName)
        {
            var texture = LoadPack<Texture2D>(textureName, "t:Texture2D");
            if (texture != null)
                material.SetTexture(property, texture);
        }

        private static T LoadPack<T>(string assetName, string filter) where T : Object
        {
            foreach (var guid in AssetDatabase.FindAssets($"{assetName} {filter}", new[] { PackRoot }))
            {
                var path = AssetDatabase.GUIDToAssetPath(guid);
                if (System.IO.Path.GetFileNameWithoutExtension(path) == assetName)
                    return AssetDatabase.LoadAssetAtPath<T>(path);
            }
            Debug.LogWarning($"[Opti] No encontré {assetName} en {PackRoot}.");
            return null;
        }
    }
}
