using Opti.Game.Config;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace Opti.Editor
{
    /// <summary>
    /// Prefabs de los pickups para la escena de prueba: almas de XP en tres tamaños y pergaminos sellados.
    /// Usan el shader <c>Opti/PickupGlow</c> (vaivén y giro en el vertex shader, sin luces ni sombras, con
    /// GPU Instancing). Cada prefab es un solo objeto con el pivote en el centro: el shader toma la fase del
    /// origen del objeto, así que el núcleo y el halo, y el rollo y el sello, se mueven juntos.
    /// Sin Collider: la recolección se resuelve por distancia.
    /// </summary>
    internal static class PickupPrefabBuilder
    {
        private const string ShaderName = "Opti/PickupGlow";
        private static readonly Color Parchment = new Color32(222, 204, 165, 255);

        private readonly struct Glow
        {
            public readonly Color Base;
            public readonly Color Core;
            public readonly float CorePower;
            public readonly float EdgePower;
            public readonly float Intensity;
            public readonly float BobHeight;
            public readonly float Spin;
            public readonly bool Additive;

            public Glow(Color baseColor, Color core, float corePower, float edgePower, float intensity, float bobHeight,
                float spin, bool additive)
            {
                Base = baseColor;
                Core = core;
                CorePower = corePower;
                EdgePower = edgePower;
                Intensity = intensity;
                BobHeight = bobHeight;
                Spin = spin;
                Additive = additive;
            }
        }

        /// <summary>
        /// Alma de XP: un núcleo estirado (llamita) que se aclara al centro, y un halo aditivo alrededor.
        /// <paramref name="tier"/> 0, 1 o 2 cambia tamaño y color (azul, celeste, casi blanca).
        /// </summary>
        public static GameObject CreateSoul(string name, int tier, string materials, string prefabs)
        {
            var color = tier == 0 ? new Color(0.18f, 0.4f, 0.95f) : tier == 1 ? new Color(0.25f, 0.65f, 1f) : new Color(0.6f, 0.85f, 1f);
            var size = tier == 0 ? 0.22f : tier == 1 ? 0.34f : 0.5f;

            var core = GlowMaterial($"{name}_Core", materials,
                new Glow(color, Color.white, tier == 2 ? 1.5f : 3f, 0f, 1.6f, 0.08f, 0f, false));
            var halo = GlowMaterial($"{name}_Halo", materials,
                new Glow(color * 0.6f, color, 1f, 2.5f, 1f, 0.08f, 0f, true));

            var root = Primitive(PrimitiveType.Sphere, name, core, new Vector3(size * 0.7f, size, size * 0.7f));
            AddHalo(root.transform, halo, 2.4f);
            return Save(root, prefabs, name);
        }

        /// <summary>
        /// Pergamino: un rollo acostado con un sello de lacre del color del efecto, en una sola malla con dos
        /// submallas (una por material), y un halo aditivo del mismo color para verlo detrás de la horda.
        /// </summary>
        public static GameObject CreateScroll(string name, Color seal, string materials, string meshes, string prefabs)
        {
            var paper = GlowMaterial($"{name}_Paper", materials,
                new Glow(Parchment * 0.75f, Parchment, 1.5f, 0f, 1.1f, 0.1f, 0.9f, false));
            var wax = GlowMaterial($"{name}_Seal", materials,
                new Glow(seal, Color.Lerp(seal, Color.white, 0.5f), 2f, 0f, 1.4f, 0.1f, 0.9f, false));
            var halo = GlowMaterial($"{name}_Halo", materials,
                new Glow(seal * 0.5f, seal, 1f, 2.5f, 0.9f, 0.1f, 0f, true));

            var mesh = ScrollMesh(meshes);
            var root = new GameObject(name);
            root.AddComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = root.AddComponent<MeshRenderer>();
            renderer.sharedMaterials = new[] { paper, wax };
            Configure(renderer);

            AddHalo(root.transform, halo, 0.9f);
            return Save(root, prefabs, name);
        }

        /// <summary>La malla del rollo se crea una vez y la comparten todos los pergaminos.</summary>
        private static Mesh ScrollMesh(string folder)
        {
            var path = $"{folder}/Pickup_Scroll.asset";
            var existing = AssetDatabase.LoadAssetAtPath<Mesh>(path);
            if (existing != null)
                return existing;

            var cylinder = BuiltinMesh(PrimitiveType.Cylinder);
            var sphere = BuiltinMesh(PrimitiveType.Sphere);
            var combine = new[]
            {
                // Rollo de 0,6 m acostado sobre X.
                new CombineInstance
                {
                    mesh = cylinder,
                    transform = Matrix4x4.TRS(Vector3.zero, Quaternion.Euler(0f, 0f, 90f), new Vector3(0.2f, 0.3f, 0.2f))
                },
                // Sello de lacre achatado, al frente y un poco arriba.
                new CombineInstance
                {
                    mesh = sphere,
                    transform = Matrix4x4.TRS(new Vector3(0f, 0.04f, -0.09f), Quaternion.Euler(-20f, 0f, 0f), new Vector3(0.17f, 0.17f, 0.07f))
                }
            };
            var mesh = new Mesh { name = "Pickup_Scroll" };
            mesh.CombineMeshes(combine, false, true);
            mesh.RecalculateBounds();
            AssetDatabase.CreateAsset(mesh, path);
            return mesh;
        }

        private static Mesh BuiltinMesh(PrimitiveType type)
        {
            var temp = GameObject.CreatePrimitive(type);
            var mesh = temp.GetComponent<MeshFilter>().sharedMesh;
            Object.DestroyImmediate(temp);
            return mesh;
        }

        /// <summary>Halo aditivo hijo, en el mismo origen. Sin el shader propio no hay halo (taparía el núcleo).</summary>
        private static void AddHalo(Transform parent, Material halo, float scale)
        {
            if (halo == null)
                return;
            var view = Primitive(PrimitiveType.Sphere, "Halo", halo, Vector3.one * scale);
            view.transform.SetParent(parent, false);
        }

        private static GameObject Primitive(PrimitiveType type, string name, Material material, Vector3 scale)
        {
            var go = GameObject.CreatePrimitive(type);
            go.name = name;
            Object.DestroyImmediate(go.GetComponent<Collider>());
            go.transform.localScale = scale;
            var renderer = go.GetComponent<Renderer>();
            renderer.sharedMaterial = material;
            Configure(renderer);
            return go;
        }

        /// <summary>Objetos chicos: sin sombras, sin probes y sin lightmap.</summary>
        private static void Configure(Renderer renderer)
        {
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            renderer.lightProbeUsage = LightProbeUsage.Off;
            renderer.reflectionProbeUsage = ReflectionProbeUsage.Off;
        }

        private static Material GlowMaterial(string name, string folder, Glow glow)
        {
            var shader = Shader.Find(ShaderName);
            Material material;
            if (shader != null)
            {
                material = new Material(shader) { enableInstancing = true };
                material.SetColor("_BaseColor", glow.Base);
                material.SetColor("_CoreColor", glow.Core);
                material.SetFloat("_CorePower", glow.CorePower);
                material.SetFloat("_EdgePower", glow.EdgePower);
                material.SetFloat("_Intensity", glow.Intensity);
                material.SetFloat("_BobHeight", glow.BobHeight);
                material.SetFloat("_SpinSpeed", glow.Spin);
                if (glow.Additive)
                {
                    material.SetFloat("_SrcBlend", (float)BlendMode.One);
                    material.SetFloat("_DstBlend", (float)BlendMode.One);
                    material.SetFloat("_ZWrite", 0f);
                    material.renderQueue = (int)RenderQueue.Transparent;
                }
            }
            else if (glow.Additive)
            {
                return null;
            }
            else
            {
                // Sin el shader (no compiló o se borró): material Lit emisivo como antes, sin vaivén.
                Debug.LogWarning($"[Opti] No se encontró el shader {ShaderName}: los pickups usan URP/Lit sin vaivén.");
                material = new Material(Shader.Find("Universal Render Pipeline/Lit")) { enableInstancing = true };
                material.SetColor("_BaseColor", glow.Base);
                material.EnableKeyword("_EMISSION");
                material.SetColor("_EmissionColor", glow.Base * glow.Intensity);
                material.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;
            }

            AssetDatabase.CreateAsset(material, $"{folder}/{name}.mat");
            return material;
        }

        private static GameObject Save(GameObject root, string folder, string name)
        {
            var prefab = PrefabUtility.SaveAsPrefabAsset(root, $"{folder}/{name}.prefab");
            Object.DestroyImmediate(root);
            return prefab;
        }
    }
}
