using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

namespace Opti.Editor
{
    /// <summary>
    /// Menú "Opti > Mapa > Optimizar render del nivel": baja los draw calls de la escena abierta sin cambiar cómo se
    /// juega. Se puede volver a correr (por ejemplo después de mover decoración o de reconstruir el mapa):
    /// <list type="bullet">
    /// <item>Cámara de juego con far plane de <see cref="CameraFarClip"/> m: con el encuadre cenital no se ve más lejos,
    /// y el culling descarta antes lo que queda fuera.</item>
    /// <item>Los objetos estáticos chicos (lado mayor menor a <see cref="SmallShadowSize"/> m: velas, libros, botellas,
    /// cascotes) dejan de proyectar sombra. Paredes, columnas, pisos y props grandes la mantienen.</item>
    /// <item>La decoración estática sin lightmap (por ejemplo las piedras sueltas del piso) se combina en una malla por
    /// material y por celda de <see cref="CellSize"/> m. Unity no la agrupaba: cada piedra era un batch propio.
    /// Las mallas combinadas se guardan en Content/Levels/&lt;escena&gt;/ y los renderers originales se apagan
    /// (los GameObjects y sus colliders quedan como estaban).</item>
    /// </list>
    /// Lo que tiene (o va a tener en el bake, por ContributeGI) lightmap no se combina: perdería su lugar en el atlas
    /// de lightmaps y su luz baked. Conviene correrlo después de bakear.
    /// </summary>
    internal static class LevelRenderOptimizer
    {
        private const string MenuPath = "Opti/Mapa/Optimizar render del nivel";
        private const string LevelsPath = "Assets/_Project/Content/Levels";
        private const string CombinedRootName = "Decoracion_Combinada";
        private const string UndoName = "Optimizar render del nivel";

        /// <summary>Far plane de la cámara de juego (también lo usan los menús que crean la cámara).</summary>
        internal const float CameraFarClip = 80f;

        /// <summary>Lado mayor (en metros) por debajo del cual un objeto estático deja de proyectar sombra.</summary>
        private const float SmallShadowSize = 2f;

        /// <summary>Tamaño de celda de la combinación: chico para que el frustum culling siga recortando y la luz de los probes no cambie.</summary>
        private const float CellSize = 16f;

        [MenuItem(MenuPath)]
        private static void OptimizeOpenScene()
        {
            var scene = EditorSceneManager.GetActiveScene();
            if (string.IsNullOrEmpty(scene.path))
            {
                EditorUtility.DisplayDialog("Opti", "Guardá la escena antes de optimizarla.", "OK");
                return;
            }

            var camera = SetCameraFarClip(scene);
            var shadows = DisableSmallShadows(scene);
            var restored = Uncombine(scene);
            var combined = CombineUnlitDecor(scene, out var sources);

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            AssetDatabase.SaveAssets();

            Debug.Log($"[Opti] Render optimizado en {scene.path}: cámara {(camera ? $"con far plane {CameraFarClip} m" : "no encontrada")}, " +
                      $"{shadows} objetos chicos sin sombra, {sources} renderers de decoración combinados en {combined} mallas" +
                      (restored > 0 ? $" (se rehizo la combinación anterior de {restored})." : "."));
        }

        [MenuItem(MenuPath, true)]
        private static bool CanOptimize() => !EditorApplication.isPlayingOrWillChangePlaymode;

        // ---------------------------------------------------------------- cámara

        private static bool SetCameraFarClip(Scene scene)
        {
            var found = false;
            foreach (var root in scene.GetRootGameObjects())
            {
                var camera = root.GetComponent<Camera>();
                if (camera == null)
                    continue;
                Undo.RecordObject(camera, UndoName);
                camera.farClipPlane = CameraFarClip;
                found = true;
            }
            return found;
        }

        // ---------------------------------------------------------------- sombras

        private static int DisableSmallShadows(Scene scene)
        {
            var count = 0;
            foreach (var renderer in SceneMeshRenderers(scene))
            {
                if (!renderer.enabled || renderer.shadowCastingMode == ShadowCastingMode.Off || !IsBatchingStatic(renderer))
                    continue;
                var size = renderer.bounds.size;
                if (Mathf.Max(size.x, Mathf.Max(size.y, size.z)) >= SmallShadowSize)
                    continue;
                Undo.RecordObject(renderer, UndoName);
                renderer.shadowCastingMode = ShadowCastingMode.Off;
                count++;
            }
            return count;
        }

        // ---------------------------------------------------------------- combinación

        /// <summary>Clave de agrupado: solo se combinan renderers que se dibujarían igual.</summary>
        private readonly struct GroupKey : System.IEquatable<GroupKey>
        {
            private readonly Material _material;
            private readonly ShadowCastingMode _shadows;
            private readonly bool _receiveShadows;
            private readonly int _layer;
            private readonly LightProbeUsage _probes;
            private readonly Vector2Int _cell;

            public GroupKey(MeshRenderer renderer, Vector2Int cell)
            {
                _material = renderer.sharedMaterial;
                _shadows = renderer.shadowCastingMode;
                _receiveShadows = renderer.receiveShadows;
                _layer = renderer.gameObject.layer;
                _probes = renderer.lightProbeUsage;
                _cell = cell;
            }

            public Vector2Int Cell => _cell;

            public bool Equals(GroupKey other) =>
                _material == other._material && _shadows == other._shadows && _receiveShadows == other._receiveShadows &&
                _layer == other._layer && _probes == other._probes && _cell == other._cell;

            public override bool Equals(object obj) => obj is GroupKey other && Equals(other);

            public override int GetHashCode()
            {
                unchecked
                {
                    var hash = _material != null ? _material.GetInstanceID() : 0;
                    hash = hash * 31 + (int)_shadows;
                    hash = hash * 31 + (_receiveShadows ? 1 : 0);
                    hash = hash * 31 + _layer;
                    hash = hash * 31 + (int)_probes;
                    return hash * 31 + _cell.GetHashCode();
                }
            }
        }

        private static int CombineUnlitDecor(Scene scene, out int sources)
        {
            sources = 0;
            var groups = new Dictionary<GroupKey, List<MeshRenderer>>();
            foreach (var renderer in SceneMeshRenderers(scene))
            {
                if (!renderer.enabled || !IsCombinable(renderer))
                    continue;
                var center = renderer.bounds.center;
                var cell = new Vector2Int(Mathf.FloorToInt(center.x / CellSize), Mathf.FloorToInt(center.z / CellSize));
                var key = new GroupKey(renderer, cell);
                if (!groups.TryGetValue(key, out var list))
                    groups.Add(key, list = new List<MeshRenderer>());
                list.Add(renderer);
            }

            var assetPath = CombinedAssetPath(scene);
            GameObject root = null;
            var meshIndex = 0;
            foreach (var pair in groups)
            {
                var renderers = pair.Value;
                if (renderers.Count < 2)
                    continue;

                if (root == null)
                {
                    EditorFolders.Ensure($"{LevelsPath}/{scene.name}");
                    root = new GameObject(CombinedRootName);
                    SceneManager.MoveGameObjectToScene(root, scene);
                    Undo.RegisterCreatedObjectUndo(root, UndoName);
                }

                var cell = pair.Key.Cell;
                var origin = new Vector3((cell.x + 0.5f) * CellSize, 0f, (cell.y + 0.5f) * CellSize);
                var mesh = BuildMesh(renderers, origin, $"{scene.name}_Decor_{meshIndex}");
                if (meshIndex == 0)
                    AssetDatabase.CreateAsset(mesh, assetPath);
                else
                    AssetDatabase.AddObjectToAsset(mesh, assetPath);

                CreateCombinedView(root.transform, mesh, renderers[0], origin);
                foreach (var source in renderers)
                {
                    Undo.RecordObject(source, UndoName);
                    source.enabled = false;
                }
                sources += renderers.Count;
                meshIndex++;
            }
            return meshIndex;
        }

        private static Mesh BuildMesh(List<MeshRenderer> renderers, Vector3 origin, string name)
        {
            var toLocal = Matrix4x4.Translate(-origin);
            var combine = new CombineInstance[renderers.Count];
            var vertices = 0;
            for (var i = 0; i < renderers.Count; i++)
            {
                var mesh = renderers[i].GetComponent<MeshFilter>().sharedMesh;
                vertices += mesh.vertexCount;
                combine[i] = new CombineInstance { mesh = mesh, transform = toLocal * renderers[i].localToWorldMatrix };
            }

            var combined = new Mesh { name = name };
            if (vertices > 65535)
                combined.indexFormat = IndexFormat.UInt32;
            combined.CombineMeshes(combine, true, true);
            combined.RecalculateBounds();
            return combined;
        }

        /// <summary>El objeto combinado copia la configuración de render del primero del grupo (todos son iguales por la clave).</summary>
        private static void CreateCombinedView(Transform parent, Mesh mesh, MeshRenderer template, Vector3 origin)
        {
            var go = new GameObject(mesh.name) { layer = template.gameObject.layer };
            go.transform.SetParent(parent, false);
            go.transform.position = origin;
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = go.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = template.sharedMaterial;
            renderer.shadowCastingMode = template.shadowCastingMode;
            renderer.receiveShadows = template.receiveShadows;
            renderer.lightProbeUsage = template.lightProbeUsage;
            renderer.reflectionProbeUsage = template.reflectionProbeUsage;
            // Static batching (para que las mallas combinadas sigan juntándose entre sí) y sin ContributeGI:
            // si se vuelve a bakear sigue iluminado por probes, igual que las piezas sueltas.
            GameObjectUtility.SetStaticEditorFlags(go, StaticEditorFlags.BatchingStatic | StaticEditorFlags.OccludeeStatic);
        }

        /// <summary>
        /// Deshace la combinación anterior: borra el objeto y el asset combinados y vuelve a prender los renderers que
        /// se habían apagado (los estáticos combinables que están apagados).
        /// </summary>
        private static int Uncombine(Scene scene)
        {
            var root = FindRoot(scene, CombinedRootName);
            if (root == null)
                return 0;

            var count = 0;
            foreach (var renderer in SceneMeshRenderers(scene))
            {
                // Sin mirar la GI: así también vuelven las piezas que una versión anterior combinaba de más.
                if (renderer.enabled || !IsCombinableShape(renderer))
                    continue;
                Undo.RecordObject(renderer, UndoName);
                renderer.enabled = true;
                count++;
            }

            Undo.DestroyObjectImmediate(root);
            AssetDatabase.DeleteAsset(CombinedAssetPath(scene));
            return count;
        }

        /// <summary>
        /// Combinable: además de la forma, no usa lightmap. Se mira el flag ContributeGI con ReceiveGI = Lightmaps
        /// (lo que va a tener lightmap en el próximo bake) y no solo el lightmap actual: si la escena todavía no se
        /// bakeó, o perdió su LightingData, ninguna pieza tiene lightmap y se combinaría el mapa entero.
        /// </summary>
        private static bool IsCombinable(MeshRenderer renderer)
        {
            if (IsLightmapped(renderer) || UsesLightmapInBake(renderer))
                return false;
            return IsCombinableShape(renderer);
        }

        private static bool UsesLightmapInBake(MeshRenderer renderer) =>
            (GameObjectUtility.GetStaticEditorFlags(renderer.gameObject) & StaticEditorFlags.ContributeGI) != 0 &&
            renderer.receiveGI == ReceiveGI.Lightmaps;

        /// <summary>Estático, con una sola malla y un solo material, y fuera de los objetos de gameplay.</summary>
        private static bool IsCombinableShape(MeshRenderer renderer)
        {
            if (!renderer.gameObject.activeInHierarchy || !IsBatchingStatic(renderer))
                return false;
            if (renderer.sharedMaterials.Length != 1 || renderer.sharedMaterial == null)
                return false;
            var filter = renderer.GetComponent<MeshFilter>();
            if (filter == null || filter.sharedMesh == null || filter.sharedMesh.subMeshCount != 1)
                return false;
            return renderer.GetComponentInParent<LODGroup>(true) == null && renderer.transform.root.name != CombinedRootName;
        }

        private static bool IsLightmapped(Renderer renderer) => renderer.lightmapIndex >= 0 && renderer.lightmapIndex < 0xFFFE;

        private static bool IsBatchingStatic(Renderer renderer) =>
            (GameObjectUtility.GetStaticEditorFlags(renderer.gameObject) & StaticEditorFlags.BatchingStatic) != 0;

        private static string CombinedAssetPath(Scene scene) => $"{LevelsPath}/{scene.name}/{scene.name}_DecorCombinada.asset";

        // ---------------------------------------------------------------- utilidades

        /// <summary>MeshRenderers del mapa: deja afuera lo que arma el gameplay (jugador, Bootstrap).</summary>
        private static IEnumerable<MeshRenderer> SceneMeshRenderers(Scene scene)
        {
            foreach (var root in scene.GetRootGameObjects())
            {
                if (root.GetComponentInChildren<CharacterController>(true) != null || root.GetComponent<Bootstrap.Bootstrap>() != null)
                    continue;
                foreach (var renderer in root.GetComponentsInChildren<MeshRenderer>(true))
                    yield return renderer;
            }
        }

        private static GameObject FindRoot(Scene scene, string name)
        {
            foreach (var root in scene.GetRootGameObjects())
                if (root.name == name)
                    return root;
            return null;
        }
    }
}
