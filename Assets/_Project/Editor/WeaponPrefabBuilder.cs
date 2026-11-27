using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace Opti.Editor
{
    /// <summary>
    /// Vistas de las armas para la escena de prueba ("caballero sagrado"):
    /// <list type="bullet">
    /// <item>Tajo: media luna de acero (malla de arco + shader <c>Opti/SlashArc</c>), sin TrailRenderer.</item>
    /// <item>Orbes: escudos guardianes facetados con la paleta 4x4 de los personajes (mismo material).</item>
    /// <item>Cuchillos: la daga de Content/Models/Armas/Daga.fbx (modelada en Art/Armas/Armas.blend) con el mismo material.</item>
    /// <item>Rayo: lanza de luz y círculo rúnico como sistemas de partículas de malla, sin luces puntuales.</item>
    /// </list>
    /// Las mallas se generan por código con caras planas (vértices duplicados por triángulo) y UV al centro
    /// de una celda de la paleta. Todo sin sombras: son objetos chicos o efectos.
    /// </summary>
    internal static class WeaponPrefabBuilder
    {
        private const string SlashShader = "Opti/SlashArc";
        private const string ParticleShader = "Universal Render Pipeline/Particles/Unlit";
        private const string KnifeModelPath = "Assets/_Project/Content/Models/Armas/Daga.fbx";
        private const float KnifeScale = 1.5f;

        // Celdas de T_PaletaPersonajes (4x4): UV al centro de cada una. La fila 0 de la imagen es v = 0,875.
        private static readonly Vector2 Blue = Cell(2, 3);
        private static readonly Vector2 Steel = Cell(0, 3);
        private static readonly Vector2 DarkSteel = Cell(1, 3);
        private static readonly Vector2 Leather = Cell(3, 3);
        private static readonly Vector2 Bone = Cell(1, 2);

        private static Vector2 Cell(int column, int row) => new Vector2((column + 0.5f) / 4f, 1f - (row + 0.5f) / 4f);

        // ---------------------------------------------------------------- Tajo

        /// <summary>
        /// Media luna del tajo: arco de 180° de radio 1 centrado en +Z, a la altura de la cintura. MeleeWeapon la
        /// escala al rango del golpe y anima el shader. Sin el shader propio devuelve null (queda la hoja vieja).
        /// </summary>
        public static GameObject CreateSlashArc(string name, string materials, string meshes, string prefabs)
        {
            var shader = Shader.Find(SlashShader);
            if (shader == null)
            {
                Debug.LogWarning($"[Opti] No se encontró el shader {SlashShader}: el Tajo usa la hoja con trail.");
                return null;
            }

            var material = new Material(shader) { enableInstancing = true };
            material.SetColor("_BaseColor", new Color(0.92f, 0.95f, 1f, 1f));
            material.SetColor("_EdgeColor", new Color(0.36f, 0.55f, 1f, 1f));
            AssetDatabase.CreateAsset(material, $"{materials}/{name}.mat");

            var root = new GameObject(name);
            var view = new GameObject("Arc");
            view.transform.SetParent(root.transform, false);
            view.AddComponent<MeshFilter>().sharedMesh = SaveMesh(ArcMesh(name), meshes);
            var renderer = view.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            Configure(renderer);
            return Save(root, prefabs, name);
        }

        private static Mesh ArcMesh(string name)
        {
            const int segments = 16;
            const float height = 1f;
            const float maxWidth = 0.38f;

            var vertices = new List<Vector3>();
            var uvs = new List<Vector2>();
            var triangles = new List<int>();
            for (var i = 0; i <= segments; i++)
            {
                var t = i / (float)segments;
                var angle = Mathf.Lerp(-90f, 90f, t) * Mathf.Deg2Rad;
                var direction = new Vector3(Mathf.Sin(angle), 0f, Mathf.Cos(angle));
                // Más gruesa en el centro y en punta en los extremos.
                var inner = 1f - maxWidth * Mathf.Sin(Mathf.PI * t) - 0.02f;
                vertices.Add(direction * inner + Vector3.up * height);
                uvs.Add(new Vector2(t, 0f));
                vertices.Add(direction + Vector3.up * height);
                uvs.Add(new Vector2(t, 1f));

                if (i == segments)
                    continue;
                var a = i * 2;
                triangles.Add(a); triangles.Add(a + 1); triangles.Add(a + 3);
                triangles.Add(a); triangles.Add(a + 3); triangles.Add(a + 2);
            }

            var mesh = new Mesh { name = name };
            mesh.SetVertices(vertices);
            mesh.SetUVs(0, uvs);
            mesh.SetTriangles(triangles, 0);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }

        // ---------------------------------------------------------------- Orbes

        /// <summary>
        /// Escudo redondo low-poly (octógono): frente abombado azul, aro y canto de acero, dorso de cuero y un
        /// umbo en punta. El frente mira a +Z (OrbitWeapon lo orienta hacia afuera). Unos 52 triángulos.
        /// </summary>
        public static GameObject CreateShield(string name, Material palette, string meshes, string prefabs)
        {
            var root = new GameObject(name);
            var view = new GameObject("Shield");
            view.transform.SetParent(root.transform, false);
            view.AddComponent<MeshFilter>().sharedMesh = SaveMesh(ShieldMesh(name), meshes);
            var renderer = view.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = palette;
            Configure(renderer);
            return Save(root, prefabs, name);
        }

        private static Mesh ShieldMesh(string name)
        {
            const int sides = 8;
            const float radius = 0.45f;
            var faceted = new FacetedMesh();

            var centerFront = new Vector3(0f, 0f, 0.08f);
            var centerBack = new Vector3(0f, 0f, -0.03f);
            var bossTip = new Vector3(0f, 0f, 0.17f);
            for (var i = 0; i < sides; i++)
            {
                var a0 = (i + 0.5f) * Mathf.PI * 2f / sides;
                var a1 = (i + 1.5f) * Mathf.PI * 2f / sides;
                var d0 = new Vector3(Mathf.Cos(a0), Mathf.Sin(a0), 0f);
                var d1 = new Vector3(Mathf.Cos(a1), Mathf.Sin(a1), 0f);

                var inner0 = d0 * (radius * 0.78f) + Vector3.forward * 0.05f;
                var inner1 = d1 * (radius * 0.78f) + Vector3.forward * 0.05f;
                var outer0 = d0 * radius + Vector3.forward * 0.025f;
                var outer1 = d1 * radius + Vector3.forward * 0.025f;
                var back0 = d0 * radius + Vector3.back * 0.03f;
                var back1 = d1 * radius + Vector3.back * 0.03f;

                faceted.Triangle(centerFront, inner0, inner1, Blue);          // Frente abombado.
                faceted.Quad(outer0, outer1, inner1, inner0, Steel);           // Aro.
                faceted.Quad(outer0, back0, back1, outer1, DarkSteel);         // Canto.
                faceted.Triangle(centerBack, back1, back0, Leather);           // Dorso.
            }

            // Umbo: pirámide de 4 caras en el centro del frente.
            const float boss = 0.09f;
            for (var i = 0; i < 4; i++)
            {
                var a0 = i * Mathf.PI * 0.5f;
                var a1 = (i + 1) * Mathf.PI * 0.5f;
                var b0 = new Vector3(Mathf.Cos(a0) * boss, Mathf.Sin(a0) * boss, 0.07f);
                var b1 = new Vector3(Mathf.Cos(a1) * boss, Mathf.Sin(a1) * boss, 0.07f);
                faceted.Triangle(bossTip, b0, b1, Bone);
            }

            return faceted.Build(name);
        }

        // ---------------------------------------------------------------- Cuchillos

        /// <summary>
        /// Daga arrojadiza desde Content/Models/Armas/Daga.fbx con la punta hacia +Z (así la orienta el sistema de
        /// proyectiles). Devuelve null si el FBX no está, y la escena de prueba sigue con el placeholder.
        /// </summary>
        public static GameObject CreateKnife(string name, Material palette, string prefabs)
        {
            if (!(AssetImporter.GetAtPath(KnifeModelPath) is ModelImporter importer))
                return null;

            importer.importCameras = false;
            importer.importLights = false;
            importer.importBlendShapes = false;
            importer.importAnimation = false;
            importer.animationType = ModelImporterAnimationType.None;
            foreach (var asset in AssetDatabase.LoadAllAssetRepresentationsAtPath(KnifeModelPath))
            {
                if (asset is Material m)
                    importer.AddRemap(new AssetImporter.SourceAssetIdentifier(typeof(Material), m.name), palette);
            }
            importer.SaveAndReimport();

            var model = AssetDatabase.LoadAssetAtPath<GameObject>(KnifeModelPath);
            if (model == null)
                return null;

            var root = new GameObject(name);
            var view = (GameObject)PrefabUtility.InstantiatePrefab(model);
            PrefabUtility.UnpackPrefabInstance(view, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
            view.name = "Daga";
            view.transform.SetParent(root.transform, false);
            // El FBX mide 0,6 m: desde la cámara cenital quedaba de unos pocos píxeles. Así mide ~0,9 m.
            view.transform.localScale = Vector3.one * KnifeScale;
            foreach (var renderer in view.GetComponentsInChildren<Renderer>(true))
            {
                renderer.sharedMaterial = palette;
                Configure(renderer);
            }
            return Save(root, prefabs, name);
        }

        // ---------------------------------------------------------------- Rayo

        /// <summary>
        /// Suma al efecto del rayo (raíz con las chispas) la lanza de luz y el círculo rúnico del piso. Son
        /// sistemas de partículas de una sola partícula: VfxService los reproduce y los devuelve al pool como
        /// cualquier efecto, y el brillo lo da el material aditivo (sin luces puntuales).
        /// </summary>
        public static void AddLightningBeam(GameObject root, string materials, string meshes)
        {
            // La lanza se apaga hacia arriba (degradé en V): sin eso se veía el corte del tubo a 9 m.
            var fadeTexture = BeamFadeTexture("Vfx_Lightning_Fade", materials);
            var beamMaterial = AdditiveMaterial("Vfx_Lightning_Beam", materials, fadeTexture);
            var tube = SaveMesh(TubeMesh("Vfx_Lightning_Tube"), meshes);

            // Chispas: punto suave y aditivo en vez del cuadrado blanco por defecto del shader de partículas.
            var sparks = root.GetComponent<ParticleSystemRenderer>();
            if (sparks != null)
                sparks.sharedMaterial = AdditiveMaterial("Vfx_Lightning_Sparks", materials, SoftDotTexture("Vfx_Lightning_Dot", materials));

            // Núcleo blanco y finito, y alrededor un halo azul más ancho y tenue.
            Beam(root.transform, "Beam", tube, beamMaterial, 0.35f, new Color(0.9f, 0.95f, 1f, 1f), 0.35f);
            Beam(root.transform, "Glow", tube, beamMaterial, 1f, new Color(0.35f, 0.55f, 1f, 0.45f), 0.45f);

            var circleTexture = RuneCircleTexture("Vfx_Lightning_Runes", materials);
            var circleMaterial = AdditiveMaterial("Vfx_Lightning_Circle", materials, circleTexture);
            Circle(root.transform, circleMaterial);
        }

        private static void Beam(Transform parent, string name, Mesh mesh, Material material, float width, Color color, float lifetime)
        {
            var particles = NewParticles(parent, name, lifetime, color);
            var main = particles.main;
            main.startSize3D = true;
            main.startSizeX = width;
            main.startSizeY = 9f;
            main.startSizeZ = width;

            // Se afina hasta desaparecer: X y Z bajan a 0, el alto queda igual.
            var size = particles.sizeOverLifetime;
            size.enabled = true;
            size.separateAxes = true;
            size.x = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.EaseInOut(0f, 1f, 1f, 0f));
            size.y = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Constant(0f, 1f, 1f));
            size.z = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.EaseInOut(0f, 1f, 1f, 0f));

            var renderer = particles.GetComponent<ParticleSystemRenderer>();
            renderer.renderMode = ParticleSystemRenderMode.Mesh;
            renderer.mesh = mesh;
            renderer.alignment = ParticleSystemRenderSpace.World;
            renderer.enableGPUInstancing = true;
            renderer.sharedMaterial = material;
            Configure(renderer);
        }

        private static void Circle(Transform parent, Material material)
        {
            var particles = NewParticles(parent, "Circle", 0.6f, new Color(0.55f, 0.75f, 1f, 1f));
            particles.transform.localPosition = Vector3.up * 0.05f;
            var main = particles.main;
            // Diámetro 3 m = el área de daño del rayo (radio 1,5 en LightningWeapon).
            main.startSize = 3f;

            var size = particles.sizeOverLifetime;
            size.enabled = true;
            size.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.EaseInOut(0f, 0.7f, 0.3f, 1f));

            var renderer = particles.GetComponent<ParticleSystemRenderer>();
            renderer.renderMode = ParticleSystemRenderMode.HorizontalBillboard;
            renderer.sharedMaterial = material;
            Configure(renderer);
        }

        /// <summary>Sistema de una partícula quieta en el origen, que se apaga con el alpha.</summary>
        private static ParticleSystem NewParticles(Transform parent, string name, float lifetime, Color color)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var particles = go.AddComponent<ParticleSystem>();
            particles.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

            var main = particles.main;
            main.playOnAwake = false;
            main.loop = false;
            main.duration = lifetime;
            main.startLifetime = lifetime;
            main.startSpeed = 0f;
            main.startColor = color;
            main.maxParticles = 1;
            main.simulationSpace = ParticleSystemSimulationSpace.Local;

            var emission = particles.emission;
            emission.rateOverTime = 0f;
            emission.SetBursts(new[] { new ParticleSystem.Burst(0f, (short)1) });

            var shape = particles.shape;
            shape.enabled = false;

            var fade = new Gradient();
            fade.SetKeys(
                new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(1f, 0.25f), new GradientAlphaKey(0f, 1f) });
            var colorOverLifetime = particles.colorOverLifetime;
            colorOverLifetime.enabled = true;
            colorOverLifetime.color = fade;
            return particles;
        }

        /// <summary>
        /// Tubo hexagonal sin tapas, de radio 0,5 y alto 1 con el pivote en la base (12 triángulos). UV.y va de
        /// 0 (base) a 1 (punta) para que la textura de degradé lo apague hacia arriba.
        /// </summary>
        private static Mesh TubeMesh(string name)
        {
            const int sides = 6;
            var vertices = new List<Vector3>();
            var uvs = new List<Vector2>();
            var triangles = new List<int>();
            for (var i = 0; i < sides; i++)
            {
                var a0 = i * Mathf.PI * 2f / sides;
                var a1 = (i + 1) * Mathf.PI * 2f / sides;
                var b0 = new Vector3(Mathf.Cos(a0), 0f, Mathf.Sin(a0)) * 0.5f;
                var b1 = new Vector3(Mathf.Cos(a1), 0f, Mathf.Sin(a1)) * 0.5f;
                var start = vertices.Count;
                vertices.Add(b0); vertices.Add(b0 + Vector3.up); vertices.Add(b1 + Vector3.up); vertices.Add(b1);
                uvs.Add(new Vector2(0.5f, 0f)); uvs.Add(new Vector2(0.5f, 1f)); uvs.Add(new Vector2(0.5f, 1f)); uvs.Add(new Vector2(0.5f, 0f));
                triangles.Add(start); triangles.Add(start + 1); triangles.Add(start + 2);
                triangles.Add(start); triangles.Add(start + 2); triangles.Add(start + 3);
            }

            var mesh = new Mesh { name = name };
            mesh.SetVertices(vertices);
            mesh.SetUVs(0, uvs);
            mesh.SetTriangles(triangles, 0);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }

        /// <summary>Degradé vertical de 4x64: alpha 1 en la base y 0 en la punta (curva suave). Blanco; el color lo pone la partícula.</summary>
        private static Texture2D BeamFadeTexture(string name, string folder)
        {
            const int width = 4;
            const int height = 64;
            var pixels = new Color32[width * height];
            for (var y = 0; y < height; y++)
            {
                var v = y / (float)(height - 1);
                // Pleno hasta la mitad y se apaga del todo antes de la punta.
                var alpha = 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.35f, 0.95f, v));
                for (var x = 0; x < width; x++)
                    pixels[y * width + x] = new Color32(255, 255, 255, (byte)(alpha * 255f));
            }
            return SaveTexture(name, folder, width, height, pixels);
        }

        /// <summary>Punto redondo de 32x32 con borde suave, para las chispas.</summary>
        private static Texture2D SoftDotTexture(string name, string folder)
        {
            const int size = 32;
            var pixels = new Color32[size * size];
            for (var y = 0; y < size; y++)
            {
                for (var x = 0; x < size; x++)
                {
                    var px = (x + 0.5f) / size * 2f - 1f;
                    var py = (y + 0.5f) / size * 2f - 1f;
                    var r = Mathf.Sqrt(px * px + py * py);
                    var alpha = Mathf.Clamp01(1f - r);
                    pixels[y * size + x] = new Color32(255, 255, 255, (byte)(alpha * alpha * 255f));
                }
            }
            return SaveTexture(name, folder, size, size, pixels);
        }

        private static Texture2D SaveTexture(string name, string folder, int width, int height, Color32[] pixels)
        {
            var texture = new Texture2D(width, height, TextureFormat.RGBA32, false)
            {
                name = name,
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear
            };
            texture.SetPixels32(pixels);
            texture.Apply(false, false);
            AssetDatabase.CreateAsset(texture, $"{folder}/{name}.asset");
            return texture;
        }

        /// <summary>
        /// Círculo rúnico de 128x128 dibujado por código: aro exterior, aro punteado y 8 marcas. Blanco con
        /// alpha; el color lo pone la partícula.
        /// </summary>
        private static Texture2D RuneCircleTexture(string name, string folder)
        {
            const int size = 128;
            var pixels = new Color32[size * size];
            for (var y = 0; y < size; y++)
            {
                for (var x = 0; x < size; x++)
                {
                    var px = (x + 0.5f) / size * 2f - 1f;
                    var py = (y + 0.5f) / size * 2f - 1f;
                    var r = Mathf.Sqrt(px * px + py * py);
                    var angle = Mathf.Atan2(py, px) / (Mathf.PI * 2f) + 0.5f;

                    var alpha = Band(r, 0.9f, 0.97f);
                    if (Mathf.Repeat(angle * 16f, 1f) < 0.6f)
                        alpha = Mathf.Max(alpha, Band(r, 0.7f, 0.75f) * 0.8f);
                    // 8 runas: rombos chicos entre los dos aros.
                    var rune = Mathf.Repeat(angle * 8f, 1f) - 0.5f;
                    var runeShape = Mathf.Abs(rune) * 6f + Mathf.Abs(r - 0.82f) * 18f;
                    if (runeShape < 1f)
                        alpha = Mathf.Max(alpha, 1f - runeShape * runeShape);
                    // Relleno muy tenue para marcar el área.
                    if (r < 0.9f)
                        alpha = Mathf.Max(alpha, 0.08f);

                    pixels[y * size + x] = new Color32(255, 255, 255, (byte)(Mathf.Clamp01(alpha) * 255f));
                }
            }

            return SaveTexture(name, folder, size, size, pixels);
        }

        /// <summary>1 dentro de la franja [from, to] del radio, con un borde suave de un pixel.</summary>
        private static float Band(float r, float from, float to)
        {
            const float soft = 0.02f;
            return Mathf.Clamp01((r - from) / soft + 1f) * Mathf.Clamp01((to - r) / soft + 1f);
        }

        private static Material AdditiveMaterial(string name, string folder, Texture texture)
        {
            var material = new Material(Shader.Find(ParticleShader)) { enableInstancing = true };
            material.SetColor("_BaseColor", Color.white);
            if (texture != null)
                material.SetTexture("_BaseMap", texture);
            material.SetFloat("_Surface", 1f);
            material.SetFloat("_Blend", 2f); // Aditivo.
            material.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
            material.SetFloat("_DstBlend", (float)BlendMode.One);
            material.SetFloat("_ZWrite", 0f);
            material.SetFloat("_Cull", (float)CullMode.Off);
            material.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            material.renderQueue = (int)RenderQueue.Transparent;
            AssetDatabase.CreateAsset(material, $"{folder}/{name}.mat");
            return material;
        }

        // ---------------------------------------------------------------- comunes

        /// <summary>Objetos chicos y efectos: sin sombras, sin probes y sin lightmap.</summary>
        private static void Configure(Renderer renderer)
        {
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            renderer.lightProbeUsage = LightProbeUsage.Off;
            renderer.reflectionProbeUsage = ReflectionProbeUsage.Off;
        }

        private static Mesh SaveMesh(Mesh mesh, string folder)
        {
            AssetDatabase.CreateAsset(mesh, $"{folder}/{mesh.name}.asset");
            return mesh;
        }

        private static GameObject Save(GameObject root, string folder, string name)
        {
            var prefab = PrefabUtility.SaveAsPrefabAsset(root, $"{folder}/{name}.prefab");
            Object.DestroyImmediate(root);
            return prefab;
        }

        /// <summary>Junta triángulos con vértices propios (caras planas, como los personajes) y una UV fija por cara.</summary>
        private sealed class FacetedMesh
        {
            private readonly List<Vector3> _vertices = new List<Vector3>();
            private readonly List<Vector2> _uvs = new List<Vector2>();
            private readonly List<int> _triangles = new List<int>();

            /// <summary>Triángulo que se ve del lado hacia donde apunta cross(b - a, c - a) (horario visto de frente).</summary>
            public void Triangle(Vector3 a, Vector3 b, Vector3 c, Vector2 uv)
            {
                var start = _vertices.Count;
                _vertices.Add(a); _vertices.Add(b); _vertices.Add(c);
                _uvs.Add(uv); _uvs.Add(uv); _uvs.Add(uv);
                _triangles.Add(start); _triangles.Add(start + 1); _triangles.Add(start + 2);
            }

            public void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector2 uv)
            {
                Triangle(a, b, c, uv);
                Triangle(a, c, d, uv);
            }

            public Mesh Build(string name)
            {
                var mesh = new Mesh { name = name };
                mesh.SetVertices(_vertices);
                mesh.SetUVs(0, _uvs);
                mesh.SetTriangles(_triangles, 0);
                mesh.RecalculateNormals();
                mesh.RecalculateBounds();
                return mesh;
            }
        }
    }
}
