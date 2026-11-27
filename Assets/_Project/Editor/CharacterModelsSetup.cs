using System.Collections.Generic;
using Opti.Game.Config;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;

namespace Opti.Editor
{
    /// <summary>
    /// Menú "Opti > Personajes > Aplicar modelos a la escena": configura el import de los FBX de
    /// Content/Models/Personajes (modelados en Art/Personajes/Personajes.blend), genera el material compartido,
    /// los Animator Controllers y los prefabs de enemigos, los asigna a todos los EnemyConfig del proyecto
    /// y reemplaza el cuerpo del jugador en la escena abierta. Los assets generados quedan en
    /// Content/Personajes, fuera de lo que borra "Crear escena de prueba" (que también los usa si existen).
    /// </summary>
    internal static class CharacterModelsSetup
    {
        private const string MenuPath = "Opti/Personajes/Aplicar modelos a la escena";
        private const string ModelsPath = "Assets/_Project/Content/Models/Personajes";
        private const string Root = "Assets/_Project/Content/Personajes";
        private const string AnimationPath = Root + "/Animation";
        private const string PrefabsPath = Root + "/Prefabs";
        private const string MaterialPath = Root + "/M_Personajes.mat";
        private const string PalettePath = ModelsPath + "/T_PaletaPersonajes.png";
        private const string PlayerModel = "Caballero";
        private const int IgnoreRaycastLayer = 2;

        private static readonly string[] LoopingClips = { "Caminar", "Quieto" };

        /// <summary>Modelo de cada tipo de enemigo.</summary>
        private static readonly Dictionary<EnemyKind, string> EnemyModels = new Dictionary<EnemyKind, string>
        {
            { EnemyKind.Melee, "Esqueleto" },
            { EnemyKind.Ranged, "Hechicero" },
            { EnemyKind.Kamikaze, "Goblin" }
        };

        /// <summary>Los FBX están en el proyecto (si no, el resto del editor sigue con primitivas).</summary>
        public static bool IsAvailable => LoadModel(PlayerModel) != null;

        [MenuItem(MenuPath)]
        public static void ApplyToProjectAndScene()
        {
            if (!IsAvailable)
            {
                EditorUtility.DisplayDialog("Opti", $"No encontré los modelos en {ModelsPath}.", "OK");
                return;
            }

            CreateAssets();

            var assigned = 0;
            foreach (var guid in AssetDatabase.FindAssets("t:" + nameof(EnemyConfig)))
            {
                var config = AssetDatabase.LoadAssetAtPath<EnemyConfig>(AssetDatabase.GUIDToAssetPath(guid));
                var prefab = config != null ? EnemyPrefab(config.kind) : null;
                if (prefab == null)
                    continue;
                config.prefab = prefab;
                EditorUtility.SetDirty(config);
                assigned++;
            }
            AssetDatabase.SaveAssets();

            var bootstrap = Object.FindFirstObjectByType<Bootstrap.Bootstrap>();
            var player = bootstrap != null
                ? new SerializedObject(bootstrap).FindProperty("references.player").objectReferenceValue as CharacterController
                : null;
            if (player != null)
            {
                ReplacePlayerBody(player.transform);
                EditorSceneManager.MarkSceneDirty(player.gameObject.scene);
                EditorSceneManager.SaveScene(player.gameObject.scene);
            }

            Debug.Log($"[Opti] Modelos aplicados: {assigned} EnemyConfig actualizados" +
                      (player != null ? " y cuerpo del jugador reemplazado." : "; la escena abierta no tiene Bootstrap con jugador."));
        }

        [MenuItem(MenuPath, true)]
        private static bool CanApply() => !EditorApplication.isPlayingOrWillChangePlaymode;

        /// <summary>Configura el import y (re)genera material, controllers y prefabs en Content/Personajes.</summary>
        public static void CreateAssets()
        {
            EditorFolders.Ensure(AnimationPath);
            EditorFolders.Ensure(PrefabsPath);

            ConfigurePalette();
            var material = CreateMaterial();
            ConfigureModel(PlayerModel, material);
            foreach (var model in EnemyModels.Values)
                ConfigureModel(model, material);

            var mask = CreateUpperBodyMask(PlayerModel);
            CreateController(PlayerModel, true, mask);
            foreach (var pair in EnemyModels)
                CreateEnemyPrefab(pair.Key, pair.Value, CreateController(pair.Value, false, null));

            AssetDatabase.SaveAssets();
        }

        /// <summary>
        /// Material de paleta compartido por personajes y armas (Lit con T_PaletaPersonajes, con instancing).
        /// Lo crea si todavía no existe.
        /// </summary>
        public static Material PaletteMaterial()
        {
            EditorFolders.Ensure(Root);
            ConfigurePalette();
            return CreateMaterial();
        }

        /// <summary>Prefab de vista para ese tipo de enemigo, o null si todavía no se generó.</summary>
        public static GameObject EnemyPrefab(EnemyKind kind) =>
            EnemyModels.TryGetValue(kind, out var model)
                ? AssetDatabase.LoadAssetAtPath<GameObject>($"{PrefabsPath}/Enemy_{model}.prefab")
                : null;

        /// <summary>
        /// Pone el caballero como "Body" del jugador (raíz en los pies, mirando +Z) y borra el cuerpo anterior.
        /// Todo queda en la capa Ignore Raycast, igual que el resto del jugador.
        /// </summary>
        public static void ReplacePlayerBody(Transform player)
        {
            for (var i = player.childCount - 1; i >= 0; i--)
            {
                var child = player.GetChild(i);
                if (child.name == "Body")
                    Object.DestroyImmediate(child.gameObject);
            }

            var body = (GameObject)PrefabUtility.InstantiatePrefab(LoadModel(PlayerModel));
            PrefabUtility.UnpackPrefabInstance(body, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
            body.name = "Body";
            body.transform.SetParent(player, false);
            body.transform.localPosition = Vector3.zero;
            body.transform.localRotation = Quaternion.identity;
            foreach (var t in body.GetComponentsInChildren<Transform>(true))
                t.gameObject.layer = IgnoreRaycastLayer;

            var animator = SetupAnimator(body, LoadController(PlayerModel));
            animator.cullingMode = AnimatorCullingMode.AlwaysAnimate; // La cámara siempre lo ve.
            SetupRenderers(body, ShadowCastingMode.On);
        }

        // ---------------------------------------------------------------- import

        private static void ConfigurePalette()
        {
            if (!(AssetImporter.GetAtPath(PalettePath) is TextureImporter importer))
                return;
            // Textura paleta de 4x4: cada pieza muestrea el centro de una celda, así que sin filtrado ni mipmaps.
            importer.filterMode = FilterMode.Point;
            importer.mipmapEnabled = false;
            importer.wrapMode = TextureWrapMode.Clamp;
            importer.textureCompression = TextureImporterCompression.Uncompressed;
            importer.sRGBTexture = true;
            importer.SaveAndReimport();
        }

        private static Material CreateMaterial()
        {
            var material = AssetDatabase.LoadAssetAtPath<Material>(MaterialPath);
            if (material == null)
            {
                material = new Material(Shader.Find("Universal Render Pipeline/Lit"));
                AssetDatabase.CreateAsset(material, MaterialPath);
            }
            material.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>(PalettePath));
            material.SetColor("_BaseColor", Color.white);
            material.SetFloat("_Smoothness", 0.15f);
            material.enableInstancing = true;
            EditorUtility.SetDirty(material);
            return material;
        }

        private static void ConfigureModel(string model, Material material)
        {
            var path = $"{ModelsPath}/{model}.fbx";
            if (!(AssetImporter.GetAtPath(path) is ModelImporter importer))
                return;

            importer.importCameras = false;
            importer.importLights = false;
            importer.importBlendShapes = false;
            importer.animationType = ModelImporterAnimationType.Generic;
            importer.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
            // Sin la jerarquía de huesos como GameObjects: con cientos de enemigos ahorra mucho CPU.
            importer.optimizeGameObjects = true;
            importer.animationCompression = ModelImporterAnimationCompression.Optimal;

            var clips = importer.defaultClipAnimations;
            foreach (var clip in clips)
                clip.loopTime = System.Array.IndexOf(LoopingClips, clip.name) >= 0;
            importer.clipAnimations = clips;

            // Todos los personajes comparten el mismo material de paleta.
            foreach (var source in importer.GetExternalObjectMap())
            {
                if (source.Key.type == typeof(Material))
                    importer.RemoveRemap(source.Key);
            }
            foreach (var name in MaterialNames(path))
                importer.AddRemap(new AssetImporter.SourceAssetIdentifier(typeof(Material), name), material);

            importer.SaveAndReimport();
        }

        private static IEnumerable<string> MaterialNames(string modelPath)
        {
            foreach (var asset in AssetDatabase.LoadAllAssetRepresentationsAtPath(modelPath))
            {
                if (asset is Material m)
                    yield return m.name;
            }
            yield return "M_Personajes";
        }

        // ---------------------------------------------------------------- animación

        private static AnimationClip Clip(string model, string name)
        {
            foreach (var asset in AssetDatabase.LoadAllAssetRepresentationsAtPath($"{ModelsPath}/{model}.fbx"))
            {
                if (asset is AnimationClip clip && clip.name == name)
                    return clip;
            }
            Debug.LogWarning($"[Opti] {model}.fbx no tiene el clip {name}.");
            return null;
        }

        /// <summary>
        /// Capa base: Quieto ⇄ Caminar con el parámetro Moving, Atacar (vuelve solo al terminar) y Morir (final).
        /// En el jugador, Atacar va en una segunda capa con máscara de torso para no frenar las piernas.
        /// </summary>
        private static AnimatorController CreateController(string model, bool isPlayer, AvatarMask upperBody)
        {
            var path = $"{AnimationPath}/AC_{model}.controller";
            AssetDatabase.DeleteAsset(path);
            var controller = AnimatorController.CreateAnimatorControllerAtPath(path);
            controller.AddParameter("Moving", AnimatorControllerParameterType.Bool);
            var parameters = controller.parameters;
            parameters[0].defaultBool = !isPlayer; // Los enemigos aparecen caminando; el jugador, quieto.
            controller.parameters = parameters;

            var machine = controller.layers[0].stateMachine;
            var walk = machine.AddState("Caminar", new Vector3(300f, 0f));
            walk.motion = Clip(model, "Caminar");
            var idle = machine.AddState("Quieto", new Vector3(300f, 120f));
            idle.motion = Clip(model, "Quieto");
            var die = machine.AddState("Morir", new Vector3(600f, 240f));
            die.motion = Clip(model, "Morir");
            machine.defaultState = isPlayer ? idle : walk;

            Transition(walk, idle, AnimatorConditionMode.IfNot);
            Transition(idle, walk, AnimatorConditionMode.If);

            if (isPlayer)
            {
                controller.AddLayer("Ataque");
                var layers = controller.layers;
                layers[1].defaultWeight = 1f;
                layers[1].avatarMask = upperBody;
                layers[1].blendingMode = AnimatorLayerBlendingMode.Override;
                controller.layers = layers;

                var attackMachine = controller.layers[1].stateMachine;
                var none = attackMachine.AddState("Nada", new Vector3(300f, 0f));
                var attack = attackMachine.AddState("Atacar", new Vector3(300f, 120f));
                attack.motion = Clip(model, "Atacar");
                attackMachine.defaultState = none;
                var back = attack.AddTransition(none);
                back.hasExitTime = true;
                back.exitTime = 0.9f;
                back.duration = 0.1f;
            }
            else
            {
                var attack = machine.AddState("Atacar", new Vector3(600f, 60f));
                attack.motion = Clip(model, "Atacar");
                var toWalk = Transition(attack, walk, AnimatorConditionMode.If);
                var toIdle = Transition(attack, idle, AnimatorConditionMode.IfNot);
                foreach (var t in new[] { toWalk, toIdle })
                {
                    t.hasExitTime = true;
                    t.exitTime = 0.9f;
                }
            }

            EditorUtility.SetDirty(controller);
            return controller;
        }

        private static AnimatorStateTransition Transition(AnimatorState from, AnimatorState to, AnimatorConditionMode mode)
        {
            var transition = from.AddTransition(to);
            transition.AddCondition(mode, 0f, "Moving");
            transition.hasExitTime = false;
            transition.duration = 0.15f;
            return transition;
        }

        /// <summary>Máscara de torso para el jugador: columna, cabeza y brazos (sin cadera ni piernas).</summary>
        private static AvatarMask CreateUpperBodyMask(string model)
        {
            var path = $"{AnimationPath}/Mask_Torso.mask";
            AssetDatabase.DeleteAsset(path);
            var mask = new AvatarMask();
            var instance = (GameObject)Object.Instantiate(LoadModel(model));
            try
            {
                // Con optimizeGameObjects la instancia no tiene huesos: se toma la lista de rutas del avatar.
                var avatar = instance.GetComponent<Animator>().avatar;
                var paths = BonePaths(avatar);
                if (paths.Count == 0)
                {
                    Debug.LogWarning("[Opti] No pude leer los huesos del avatar: el ataque del jugador va a usar el cuerpo entero.");
                    return null;
                }
                mask.transformCount = paths.Count;
                for (var i = 0; i < paths.Count; i++)
                {
                    mask.SetTransformPath(i, paths[i]);
                    mask.SetTransformActive(i, paths[i].Contains("/Spine"));
                }
            }
            finally
            {
                Object.DestroyImmediate(instance);
            }
            AssetDatabase.CreateAsset(mask, path);
            return mask;
        }

        /// <summary>Rutas de los huesos del modelo tal como las guarda el avatar genérico.</summary>
        private static List<string> BonePaths(Avatar avatar)
        {
            var result = new List<string>();
            var serialized = new SerializedObject(avatar);
            var tos = serialized.FindProperty("m_TOS");
            if (tos != null)
            {
                for (var i = 0; i < tos.arraySize; i++)
                {
                    var path = tos.GetArrayElementAtIndex(i).FindPropertyRelative("second").stringValue;
                    if (!string.IsNullOrEmpty(path))
                        result.Add(path);
                }
            }
            return result;
        }

        // ---------------------------------------------------------------- prefabs

        private static void CreateEnemyPrefab(EnemyKind kind, string model, RuntimeAnimatorController controller)
        {
            // Raíz vacía en escala 1 (el élite la escala) con el modelo de hijo: pivote en los pies, frente en +Z.
            var root = new GameObject($"Enemy_{model}");
            var view = (GameObject)PrefabUtility.InstantiatePrefab(LoadModel(model));
            view.transform.SetParent(root.transform, false);
            var animator = SetupAnimator(view, controller);
            // Fuera de cámara no se evalúa nada: cientos de enemigos solo cuestan los que se ven.
            animator.cullingMode = AnimatorCullingMode.CullCompletely;
            SetupRenderers(view, ShadowCastingMode.Off);

            PrefabUtility.SaveAsPrefabAsset(root, $"{PrefabsPath}/Enemy_{model}.prefab");
            Object.DestroyImmediate(root);
        }

        private static Animator SetupAnimator(GameObject view, RuntimeAnimatorController controller)
        {
            var animator = view.GetComponent<Animator>();
            if (animator == null)
                animator = view.AddComponent<Animator>();
            animator.runtimeAnimatorController = controller;
            animator.applyRootMotion = false; // La posición la maneja el código del juego.
            animator.updateMode = AnimatorUpdateMode.Normal; // Se congela con la pausa (timeScale = 0).
            return animator;
        }

        private static void SetupRenderers(GameObject view, ShadowCastingMode shadows)
        {
            foreach (var renderer in view.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                renderer.shadowCastingMode = shadows;
                // Pesos rígidos: cada vértice sigue a un solo hueso.
                renderer.quality = SkinQuality.Bone1;
                renderer.updateWhenOffscreen = false;
                renderer.skinnedMotionVectors = false;
                renderer.lightProbeUsage = LightProbeUsage.BlendProbes;
            }
        }

        private static GameObject LoadModel(string model) =>
            AssetDatabase.LoadAssetAtPath<GameObject>($"{ModelsPath}/{model}.fbx");

        private static RuntimeAnimatorController LoadController(string model) =>
            AssetDatabase.LoadAssetAtPath<RuntimeAnimatorController>($"{AnimationPath}/AC_{model}.controller");
    }
}
