using System.Collections.Generic;
using Opti.Game.Config;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Opti.Editor
{
    /// <summary>
    /// Menú "Opti > Mapa > Conectar gameplay a la escena abierta": le agrega el juego completo (Bootstrap, jugador,
    /// cámara, oleadas, enemigos, pickups, barriles, UI y audio) a un nivel armado a mano, como Game_2.
    /// No toca la geometría ni la iluminación del nivel, salvo lo mínimo que el gameplay necesita:
    /// <list type="bullet">
    /// <item>Colliders en las piezas de estructura que vienen directo de un FBX (paredes y barandas sin prefab):
    /// el jugador choca con ellas y el flow field de los enemigos las mide como bloqueadas.</item>
    /// <item>Los props del pack pasan a la capa Decor, que la cámara deja de dibujar por distancia.</item>
    /// <item>El modelo de referencia del caballero (si quedó en la escena) se apaga: el jugador real aparece ahí.</item>
    /// </list>
    /// Usa los mismos configs que Game.unity (Generated/Config/GameConfig y UI/Skin/UiSkin), así el balance es uno solo.
    /// Se puede volver a correr cuando se quiera: reutiliza lo que ya existe y reconecta las referencias (por ejemplo
    /// después de "Opti > Crear escena de prueba", que regenera Generated/ y rompe las referencias viejas).
    /// </summary>
    internal static class LevelGameplaySetup
    {
        private const string MenuPath = "Opti/Mapa/Conectar gameplay a la escena abierta";
        private const string GameConfigPath = "Assets/_Project/Generated/Config/GameConfig.asset";
        private const string UiSkinPath = "Assets/_Project/UI/Skin/UiSkin.asset";
        private const string LevelsPath = "Assets/_Project/Content/Levels";
        private const string MainScenePath = "Assets/_Project/Scenes/Game.unity";

        /// <summary>Si la escena tiene un objeto raíz con este nombre, el jugador aparece ahí.</summary>
        private const string SpawnMarker = "PlayerSpawn";
        /// <summary>Nombre del modelo de referencia del caballero que se suele dejar para medir la escala.</summary>
        private const string ReferenceKnight = "Caballero";
        private const string BootstrapName = "Bootstrap";
        private const float SpawnProbeHeight = 30f;
        private const string UndoName = "Conectar gameplay";

        /// <summary>Mismo encuadre que la escena principal (ver PlaceholderSceneBuilder).</summary>
        private static readonly Vector3 CameraOffset = new Vector3(0f, 17.9f, -13f);
        private static readonly Quaternion CameraRotation = Quaternion.Euler(55f, 0f, 0f);

        [MenuItem(MenuPath)]
        private static void ConnectOpenScene()
        {
            var scene = EditorSceneManager.GetActiveScene();
            if (string.IsNullOrEmpty(scene.path))
            {
                EditorUtility.DisplayDialog("Opti", "Guardá la escena antes de conectarle el gameplay.", "OK");
                return;
            }

            if (scene.path == MainScenePath)
            {
                EditorUtility.DisplayDialog("Opti", "Game.unity ya tiene el gameplay: este menú es para los niveles hechos a mano.", "OK");
                return;
            }

            var config = AssetDatabase.LoadAssetAtPath<GameConfig>(GameConfigPath);
            if (config == null)
            {
                EditorUtility.DisplayDialog("Opti",
                    $"No encontré {GameConfigPath}.\n\nCorré primero Opti > Crear escena de prueba (genera configs y prefabs), " +
                    "después abrí de nuevo este nivel y volvé a correr este menú.", "OK");
                return;
            }

            var skin = AssetDatabase.LoadAssetAtPath<UiSkin>(UiSkinPath);
            if (skin == null)
            {
                if (!UiSkinBuilder.EnsureTextMeshProEssentials())
                    return;
                skin = UiSkinBuilder.Create();
            }

            Connect(scene, config, skin);
        }

        [MenuItem(MenuPath, true)]
        private static bool CanConnect() => !EditorApplication.isPlayingOrWillChangePlaymode;

        private static void Connect(Scene scene, GameConfig config, UiSkin skin)
        {
            var bootstrap = FindRootComponent<Bootstrap.Bootstrap>(scene);
            if (bootstrap == null)
            {
                bootstrap = new GameObject(BootstrapName).AddComponent<Bootstrap.Bootstrap>();
                Undo.RegisterCreatedObjectUndo(bootstrap.gameObject, UndoName);
            }

            var serialized = new SerializedObject(bootstrap);
            var level = serialized.FindProperty("references.level").objectReferenceValue as LevelConfig;
            if (level == null)
                level = LoadOrCreateLevelConfig(scene.name);

            HideReferenceKnight(scene);
            var colliders = AddStructureColliders(scene);
            var decor = MovePropsToDecorLayer(scene, level.decorLayer);

            // El jugador se reutiliza si ya estaba conectado; si no, se crea sobre el piso del punto de spawn.
            var player = serialized.FindProperty("references.player").objectReferenceValue as CharacterController;
            if (player == null)
            {
                player = PlaceholderSceneBuilder.BuildPlayer(FindSpawn(scene));
                Undo.RegisterCreatedObjectUndo(player.gameObject, UndoName);
            }

            var camera = SetupCamera(scene, player.transform.position);
            var sun = EnsureShadowedSun(scene);
            var flickerLights = CollectRealtimePointLights(scene);

            Undo.RecordObject(bootstrap, UndoName);
            serialized.FindProperty("references.config").objectReferenceValue = config;
            serialized.FindProperty("references.player").objectReferenceValue = player;
            serialized.FindProperty("references.camera").objectReferenceValue = camera;
            serialized.FindProperty("references.ui").objectReferenceValue = skin;
            serialized.FindProperty("references.level").objectReferenceValue = level;
            DungeonArenaBuilder.AssignLights(serialized.FindProperty("references.flickerLights"), flickerLights);
            serialized.ApplyModifiedProperties();

            // GameFlow.Restart recarga la escena por buildIndex: el nivel tiene que estar en Build Settings.
            if (AssetDatabase.LoadAssetAtPath<SceneAsset>(MainScenePath) != null)
                AddToBuildSettings(MainScenePath, true);
            AddToBuildSettings(scene.path, false);

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            AssetDatabase.SaveAssets();
            Selection.activeObject = bootstrap.gameObject;

            Debug.Log($"[Opti] Gameplay conectado a {scene.path}: jugador en {player.transform.position}, " +
                      $"{colliders} piezas de estructura con collider nuevo, {decor} props en la capa Decor, " +
                      $"{flickerLights.Length} luces que parpadean, sol {(sun != null ? "con sombras" : "no encontrado")}.");
        }

        // ---------------------------------------------------------------- configs

        /// <summary>
        /// Cada nivel tiene su LevelConfig (navegación, parpadeo y corte de decoración) fuera de Generated/,
        /// para que regenerar la escena de prueba no lo borre.
        /// </summary>
        private static LevelConfig LoadOrCreateLevelConfig(string sceneName)
        {
            var path = $"{LevelsPath}/{sceneName}_LevelConfig.asset";
            var level = AssetDatabase.LoadAssetAtPath<LevelConfig>(path);
            if (level != null)
                return level;

            EditorFolders.Ensure(LevelsPath);
            level = ScriptableObject.CreateInstance<LevelConfig>();
            level.decorLayer = DungeonArenaBuilder.DecorLayer;
            AssetDatabase.CreateAsset(level, path);
            return level;
        }

        /// <summary>Agrega la escena a Build Settings sin perder las que ya estaban. Con <paramref name="first"/> queda en el índice 0.</summary>
        internal static void AddToBuildSettings(string path, bool first)
        {
            var scenes = new List<EditorBuildSettingsScene>();
            foreach (var entry in EditorBuildSettings.scenes)
                if (entry.path != path && AssetDatabase.LoadAssetAtPath<SceneAsset>(entry.path) != null)
                    scenes.Add(entry);

            var scene = new EditorBuildSettingsScene(path, true);
            if (first)
                scenes.Insert(0, scene);
            else
                scenes.Add(scene);
            EditorBuildSettings.scenes = scenes.ToArray();
        }

        // ---------------------------------------------------------------- escena

        /// <summary>Punto sobre el piso: el objeto "PlayerSpawn" si existe, si no el centro del mapa (los configs asumen el mapa centrado en el origen).</summary>
        private static Vector3 FindSpawn(Scene scene)
        {
            var origin = Vector3.zero;
            foreach (var root in scene.GetRootGameObjects())
                if (root.name == SpawnMarker)
                    origin = root.transform.position;

            Physics.SyncTransforms();
            var probe = new Vector3(origin.x, origin.y + SpawnProbeHeight, origin.z);
            if (Physics.Raycast(probe, Vector3.down, out var hit, SpawnProbeHeight * 2f,
                    Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
                return hit.point + Vector3.up * 0.1f;

            Debug.LogWarning($"[Opti] No encontré piso debajo de {origin}: el jugador queda ahí. Poné un objeto \"{SpawnMarker}\" sobre el piso y volvé a correr el menú.");
            return origin + Vector3.up * 0.1f;
        }

        /// <summary>El caballero estático que se usa para medir la escala taparía al jugador real: se apaga (no se borra).</summary>
        private static void HideReferenceKnight(Scene scene)
        {
            foreach (var root in scene.GetRootGameObjects())
            {
                if (root.name != ReferenceKnight || !root.activeSelf || root.GetComponent<CharacterController>() != null)
                    continue;
                Undo.RecordObject(root, UndoName);
                root.SetActive(false);
                Debug.Log($"[Opti] Se apagó el modelo de referencia \"{ReferenceKnight}\": el jugador aparece en su lugar.");
            }
        }

        /// <summary>
        /// Las piezas puestas directo desde un FBX (sin prefab del pack) no traen collider. A las de estructura
        /// (paredes, barandas, columnas) se les agrega un MeshCollider: el jugador choca y el flow field las bloquea.
        /// Los props quedan como están. Devuelve cuántas piezas se tocaron.
        /// </summary>
        private static int AddStructureColliders(Scene scene)
        {
            var count = 0;
            foreach (var root in scene.GetRootGameObjects())
            foreach (var transform in root.GetComponentsInChildren<Transform>(true))
            {
                var go = transform.gameObject;
                if (!go.activeInHierarchy || !PrefabUtility.IsAnyPrefabInstanceRoot(go) || IsProp(go) || IsGameplayObject(go))
                    continue;
                var source = PrefabUtility.GetCorrespondingObjectFromSource(go);
                if (source == null || PrefabUtility.GetPrefabAssetType(source) != PrefabAssetType.Model)
                    continue;
                if (go.GetComponentInChildren<Collider>(true) != null)
                    continue;

                var added = false;
                foreach (var filter in go.GetComponentsInChildren<MeshFilter>(true))
                {
                    if (filter.sharedMesh == null)
                        continue;
                    var collider = Undo.AddComponent<MeshCollider>(filter.gameObject);
                    collider.sharedMesh = filter.sharedMesh;
                    added = true;
                }
                if (added)
                    count++;
            }
            return count;
        }

        /// <summary>
        /// Los props del pack pasan a la capa de decoración: la cámara no los dibuja más allá de
        /// LevelConfig.decorCullDistance. Siguen teniendo collider (los raycasts usan todas las capas menos Ignore Raycast).
        /// </summary>
        private static int MovePropsToDecorLayer(Scene scene, int layer)
        {
            if (layer < 0 || layer > 31)
                return 0;

            var count = 0;
            foreach (var root in scene.GetRootGameObjects())
            foreach (var transform in root.GetComponentsInChildren<Transform>(true))
            {
                var go = transform.gameObject;
                if (!PrefabUtility.IsOutermostPrefabInstanceRoot(go) || !IsProp(go) || go.layer == layer)
                    continue;
                foreach (var child in go.GetComponentsInChildren<Transform>(true))
                {
                    Undo.RecordObject(child.gameObject, UndoName);
                    child.gameObject.layer = layer;
                }
                count++;
            }
            return count;
        }

        private static bool IsProp(GameObject go) => go.name.Contains("PROP_");

        /// <summary>Lo que arma este menú (jugador, cámara, Bootstrap) no se trata como parte del mapa.</summary>
        private static bool IsGameplayObject(GameObject go) =>
            go.GetComponentInParent<CharacterController>(true) != null || go.GetComponentInParent<Bootstrap.Bootstrap>(true) != null;

        /// <summary>Usa la cámara del nivel (o crea una) con el mismo encuadre que la escena principal.</summary>
        private static Camera SetupCamera(Scene scene, Vector3 playerPosition)
        {
            Camera camera = null;
            foreach (var root in scene.GetRootGameObjects())
            {
                var candidate = root.GetComponent<Camera>();
                if (candidate != null && (camera == null || root.CompareTag("MainCamera")))
                    camera = candidate;
            }

            if (camera == null)
            {
                camera = new GameObject("Main Camera") { tag = "MainCamera" }.AddComponent<Camera>();
                Undo.RegisterCreatedObjectUndo(camera.gameObject, UndoName);
            }

            // CameraFollowSystem toma como offset la distancia inicial entre la cámara y el jugador.
            Undo.RecordObject(camera.transform, UndoName);
            camera.transform.SetPositionAndRotation(playerPosition + CameraOffset, CameraRotation);
            Undo.RecordObject(camera, UndoName);
            camera.farClipPlane = LevelRenderOptimizer.CameraFarClip;
            if (camera.GetComponent<AudioListener>() == null)
                Undo.AddComponent<AudioListener>(camera.gameObject);
            return camera;
        }

        /// <summary>La consigna pide luces y sombras: si el sol no tiene sombras se le activan (si no hay sol, se crea).</summary>
        private static Light EnsureShadowedSun(Scene scene)
        {
            Light sun = null;
            foreach (var root in scene.GetRootGameObjects())
            {
                var light = root.GetComponent<Light>();
                if (light != null && light.type == LightType.Directional)
                    sun = light;
            }

            if (sun == null)
            {
                sun = new GameObject("Directional Light").AddComponent<Light>();
                sun.type = LightType.Directional;
                sun.intensity = 0.9f;
                sun.transform.rotation = Quaternion.Euler(50f, -30f, 0f);
                Undo.RegisterCreatedObjectUndo(sun.gameObject, UndoName);
            }

            if (sun.shadows == LightShadows.None)
            {
                Undo.RecordObject(sun, UndoName);
                sun.shadows = LightShadows.Soft;
            }
            return sun;
        }

        /// <summary>Las luces puntuales en tiempo real parpadean como fuego (LightFlickerSystem). Las baked no se pueden animar.</summary>
        private static Light[] CollectRealtimePointLights(Scene scene)
        {
            var result = new List<Light>();
            foreach (var root in scene.GetRootGameObjects())
            foreach (var light in root.GetComponentsInChildren<Light>(true))
                if (light.type == LightType.Point && light.lightmapBakeType == LightmapBakeType.Realtime)
                    result.Add(light);
            return result.ToArray();
        }

        private static T FindRootComponent<T>(Scene scene) where T : Component
        {
            foreach (var root in scene.GetRootGameObjects())
            {
                var component = root.GetComponent<T>();
                if (component != null)
                    return component;
            }
            return null;
        }
    }
}
