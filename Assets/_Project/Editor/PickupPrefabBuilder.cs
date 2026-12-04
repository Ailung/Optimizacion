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

        /// <summary>
        /// Proyectil del hechicero, "esquirla maldita": un cristal facetado rojo oscuro con el centro rojo-anaranjado,
        /// que gira sobre su eje largo, con una estela corta que es parte de la misma malla (sin TrailRenderer).
        /// Rojo y nunca azul: el azul es el acento del jugador. Vuela hacia +Z del prefab
        /// (ProjectileSystem usa LookRotation(dirección)). La malla se modela sobre +Y, que es el eje de giro del
        /// shader, y el hijo "Shard" se rota 90° en X para que ese eje quede sobre +Z. Unos 18 triángulos.
        /// Un solo renderer y un solo material opaco: con muchas balas en pantalla se agrupan en pocos batches
        /// (antes eran tres renderers por bala, dos de ellos transparentes, que cortaban el batching).
        /// </summary>
        public static GameObject CreateCursedShard(string name, string materials, string meshes, string prefabs)
        {
            var crystal = GlowMaterial($"{name}_Crystal", materials,
                new Glow(new Color(0.38f, 0.02f, 0.05f), new Color(1f, 0.45f, 0.2f), 2.2f, 0f, 1.6f, 0f, 6f, false));

            var root = new GameObject(name);
            var shard = MeshView("Shard", root.transform, SaveMesh(ShardWithTrailMesh($"{name}_Shard"), meshes), crystal);
            shard.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            return Save(root, prefabs, name);
        }

        /// <summary>Cristal y estela en una sola malla (la estela es simétrica sobre Y, así que girar con el cristal no se nota).</summary>
        private static Mesh ShardWithTrailMesh(string name)
        {
            var shard = ShardMesh($"{name}_Crystal");
            var trail = TrailMesh($"{name}_Trail");
            var mesh = new Mesh { name = name };
            mesh.CombineMeshes(new[]
            {
                new CombineInstance { mesh = shard, transform = Matrix4x4.identity },
                new CombineInstance { mesh = trail, transform = Matrix4x4.identity }
            }, true, true);
            mesh.RecalculateBounds();
            Object.DestroyImmediate(shard);
            Object.DestroyImmediate(trail);
            return mesh;
        }

        private static GameObject MeshView(string name, Transform parent, Mesh mesh, Material material)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = go.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            Configure(renderer);
            return go;
        }

        /// <summary>Octaedro estirado de 6 lados sobre Y: punta larga en +Y (frente), corta en -Y. 12 triángulos.</summary>
        private static Mesh ShardMesh(string name)
        {
            const int sides = 6;
            const float radius = 0.1f;
            var front = new Vector3(0f, 0.38f, 0f);
            var back = new Vector3(0f, -0.16f, 0f);
            var faceted = new FacetedTriangles();
            for (var i = 0; i < sides; i++)
            {
                var r0 = Ring(i, sides, radius, 0.04f);
                var r1 = Ring(i + 1, sides, radius, 0.04f);
                faceted.Add(front, r0, r1);
                faceted.Add(back, r1, r0);
            }
            return faceted.Build(name);
        }

        /// <summary>Cono de 6 lados hacia -Y (detrás de la esquirla): la estela. 6 triángulos.</summary>
        private static Mesh TrailMesh(string name)
        {
            const int sides = 6;
            var tip = new Vector3(0f, -0.85f, 0f);
            var faceted = new FacetedTriangles();
            for (var i = 0; i < sides; i++)
                faceted.Add(tip, Ring(i + 1, sides, 0.075f, 0f), Ring(i, sides, 0.075f, 0f));
            return faceted.Build(name);
        }

        private static Vector3 Ring(int i, int sides, float radius, float y)
        {
            var angle = i * Mathf.PI * 2f / sides;
            return new Vector3(Mathf.Cos(angle) * radius, y, Mathf.Sin(angle) * radius);
        }

        private static Mesh SaveMesh(Mesh mesh, string folder)
        {
            AssetDatabase.CreateAsset(mesh, $"{folder}/{mesh.name}.asset");
            return mesh;
        }

        /// <summary>
        /// Triángulos con vértices propios (caras planas) de una malla convexa centrada en el eje Y: cada
        /// triángulo se da vuelta si hace falta para que su normal apunte hacia afuera del eje.
        /// </summary>
        private sealed class FacetedTriangles
        {
            private readonly System.Collections.Generic.List<Vector3> _vertices = new System.Collections.Generic.List<Vector3>();
            private readonly System.Collections.Generic.List<int> _triangles = new System.Collections.Generic.List<int>();

            public void Add(Vector3 a, Vector3 b, Vector3 c)
            {
                var center = (a + b + c) / 3f;
                var outward = new Vector3(center.x, 0f, center.z);
                // Unity usa caras horarias: la normal visible es cross(b - a, c - a).
                if (Vector3.Dot(Vector3.Cross(b - a, c - a), outward) < 0f)
                    (b, c) = (c, b);
                var start = _vertices.Count;
                _vertices.Add(a); _vertices.Add(b); _vertices.Add(c);
                _triangles.Add(start); _triangles.Add(start + 1); _triangles.Add(start + 2);
            }

            public Mesh Build(string name)
            {
                var mesh = new Mesh { name = name };
                mesh.SetVertices(_vertices);
                mesh.SetTriangles(_triangles, 0);
                mesh.RecalculateNormals();
                mesh.RecalculateBounds();
                return mesh;
            }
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
