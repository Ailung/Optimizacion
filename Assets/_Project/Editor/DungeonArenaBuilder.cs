using Opti.Game.Config;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;

namespace Opti.Editor
{
    /// <summary>
    /// Arma el mapa "Santuario central" (opción B del plan) con los modelos del Fantastic Dungeon Pack:
    /// una plataforma de 16 x 16 m a 2 m de altura en el centro con cuatro escaleras, un anillo de barandas a ±16 m
    /// con huecos frente a cada escalera, grupos de columnas en las esquinas, paredes con columnas en el borde,
    /// decoración y la iluminación (braseros en tiempo real, antorchas baked, light probes y reflection probe).
    /// Se usa desde "Opti > Crear escena de prueba" (si el pack está importado) y desde
    /// "Opti > Mapa > Reconstruir mapa dungeon", que reemplaza solo el objeto "Arena" de la escena abierta.
    /// La geometría es estática: el static batching del build la junta en pocos draw calls y el lightmap la ilumina.
    /// </summary>
    internal static class DungeonArenaBuilder
    {
        private const string MenuPath = "Opti/Mapa/Reconstruir mapa dungeon";
        private const string PackRoot = "Assets/Fantastic Dungeon Pack";
        private const string ArenaName = "Arena";

        /// <summary>Medida de la grilla del pack: el piso y las paredes "med" miden 4 m.</summary>
        private const float Tile = 4f;
        /// <summary>Altura de los bloques Base "small" (y de la escalera straight_3, que baja 2 m).</summary>
        private const float PlatformHeight = 2f;
        /// <summary>Media plataforma central: 16 x 16 m (4 x 4 bloques).</summary>
        private const float SanctuaryHalf = 8f;
        /// <summary>El anillo de barandas va a ±16 m del centro.</summary>
        private const float RingHalf = 16f;
        /// <summary>Medio hueco del anillo frente a cada escalera: 8 m de paso (dos tramos de baranda de 4 m).</summary>
        private const float RingGapHalf = 4f;
        /// <summary>Centro de los grupos de columnas de las esquinas.</summary>
        private const float CornerCluster = 28f;
        private const int Seed = 1234;

        /// <summary>Capa de la decoración chica: la cámara la corta por distancia (LevelConfig.decorLayer).</summary>
        public const int DecorLayer = 8;

        /// <summary>El jugador arranca arriba del santuario.</summary>
        public static readonly Vector3 PlayerSpawn = new Vector3(0f, PlatformHeight + 0.1f, 0f);

        private static readonly System.Collections.Generic.Dictionary<string, GameObject> Cache =
            new System.Collections.Generic.Dictionary<string, GameObject>();

        // Ojo: "straight_med_2" usa la misma malla pero con el material de pila de huesos, no sirve de piso.
        private static readonly string[] FloorTiles = { "P_MOD_Floor_01_O_straight_med" };
        private const string Wall = "P_MOD_Wall_01_M_straight_med";
        private const string Column = "P_MOD_Column_01_med";
        private const string PlatformBlock = "P_MOD_Base_01_straight_small";
        private const string Stairs = "P_MOD_Stairs_01_E_straight_3";
        private const string Railing = "P_MOD_Railing_01_straight";
        private const string RailingPost = "P_MOD_Railing_01_column";
        private const string Brazier = "P_PROP_brazier_dungeon_01";
        private const string BrazierFire = "P_FX_fire_v2_dungeon";
        private const string Torch = "P_PROP_torch_standing_dungeon";

        /// <summary>Props sin luces ni partículas, para decorar el borde sin sumar costo de iluminación.</summary>
        private static readonly string[] WallProps =
        {
            // Sin barriles: el barril es el objeto rompible del juego y la decoración no tiene que confundirse con él.
            "P_PROP_crate_dungeon_01",
            "P_PROP_box_dungeon_01", "P_PROP_box_dungeon_03", "P_PROP_sack_dungeon_01", "P_PROP_sack_dungeon_03",
            "P_PROP_pot_dungeon_01", "P_PROP_pot_dungeon_04", "P_PROP_skeleton_bonepile_dungeon_01",
            "P_PROP_skeleton_skull_dungeon_01", "P_PROP_debris_stones_dungeon_01", "P_PROP_debris_stones_dungeon_03",
            "P_PROP_dirtpile_dungeon_01", "COMP_PROP_skeleton_dungeon_01"
        };

        /// <summary>Tesoro del santuario: lo que el jugador defiende arriba de la plataforma.</summary>
        private static readonly string[] SanctuaryProps =
        {
            "P_PROP_chest_dungeon_01", "P_PROP_goldpile_dungeon_01", "P_PROP_box_dungeon_01", "P_PROP_box_dungeon_05",
            "COMP_PROP_skeleton_skull_dungeon"
        };

        /// <summary>Escombros al pie de los grupos de columnas de las esquinas.</summary>
        private static readonly string[] RubbleProps =
        {
            "P_PROP_debris_stones_dungeon_01", "P_PROP_debris_stones_dungeon_03", "P_PROP_skeleton_bonepile_dungeon_01"
        };

        /// <summary>Barril del pack que se usa como objeto rompible que suelta power-ups.</summary>
        private const string BreakableBarrel = "P_PROP_barrel_dungeon_01";

        /// <summary>
        /// Instancia el modelo del barril rompible listo para meter en un prefab de pool: desempacado, sin colliders
        /// (los golpes se resuelven por distancia) y sin flags estáticos, porque el pool lo mueve en runtime.
        /// Devuelve null si el pack no está importado.
        /// </summary>
        public static GameObject CreateBreakableBarrelModel()
        {
            var prefab = Load(BreakableBarrel);
            if (prefab == null)
                return null;

            var instance = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
            StripColliders(instance);
            foreach (var child in instance.GetComponentsInChildren<Transform>())
                GameObjectUtility.SetStaticEditorFlags(child.gameObject, 0);
            return instance;
        }

        /// <summary>True si el pack está importado en el proyecto.</summary>
        public static bool IsAvailable => AssetDatabase.IsValidFolder(PackRoot) && Load(Wall) != null;

        [MenuItem(MenuPath)]
        private static void RebuildInOpenScene()
        {
            if (!IsAvailable)
            {
                EditorUtility.DisplayDialog("Opti", $"No encontré el pack en {PackRoot}.", "OK");
                return;
            }

            var scene = EditorSceneManager.GetActiveScene();
            Bootstrap.Bootstrap bootstrap = null;
            GameConfig config = null;
            Light sun = null;
            foreach (var root in scene.GetRootGameObjects())
            {
                var light = root.GetComponent<Light>();
                if (light != null && light.type == LightType.Directional)
                    sun = light;

                var candidate = root.GetComponent<Bootstrap.Bootstrap>();
                if (candidate == null)
                    continue;
                bootstrap = candidate;
                config = new SerializedObject(candidate).FindProperty("references.config").objectReferenceValue as GameConfig;
            }

            if (bootstrap == null || config == null || config.waves == null)
            {
                EditorUtility.DisplayDialog("Opti", "La escena abierta no tiene un Bootstrap con GameConfig y WaveConfig asignados.", "OK");
                return;
            }

            foreach (var root in scene.GetRootGameObjects())
                if (root.name == ArenaName)
                    Undo.DestroyObjectImmediate(root);

            var arena = Build(config.waves.arenaHalfExtents);
            Undo.RegisterCreatedObjectUndo(arena, "Reconstruir mapa dungeon");

            // El Bootstrap necesita las luces nuevas para el parpadeo, y el jugador ya no puede quedar adentro de la plataforma.
            var serialized = new SerializedObject(bootstrap);
            Undo.RecordObject(bootstrap, "Reconstruir mapa dungeon");
            AssignLights(serialized.FindProperty("references.flickerLights"), CollectFlickerLights(arena));
            serialized.ApplyModifiedProperties();
            if (serialized.FindProperty("references.level").objectReferenceValue == null)
                Debug.LogWarning("[Opti] El Bootstrap no tiene LevelConfig: sin él no hay flow field ni parpadeo. Crealo con Create > Opti > Level Config.");

            var player = serialized.FindProperty("references.player").objectReferenceValue as CharacterController;
            if (player != null)
            {
                Undo.RecordObject(player.transform, "Reconstruir mapa dungeon");
                player.transform.position = PlayerSpawn;
            }

            if (sun != null)
                SanctuaryLighting.ConfigureScene(sun);

            EditorSceneManager.MarkSceneDirty(scene);
            Debug.Log("[Opti] Mapa dungeon reconstruido. Guardá la escena y corré Opti > Mapa > Bakear luces y oclusión.");
        }

        /// <summary>Crea el objeto "Arena" con el santuario, el borde, la decoración y la iluminación. Devuelve la raíz.</summary>
        public static GameObject Build(Vector2 halfExtents)
        {
            var random = new System.Random(Seed);
            var arena = new GameObject(ArenaName);
            var parent = arena.transform;

            // Igual que el placeholder: el área jugable más 2 m de margen por lado, redondeado a la grilla de 4 m.
            var tilesX = Mathf.CeilToInt((halfExtents.x * 2f + 4f) / Tile);
            var tilesZ = Mathf.CeilToInt((halfExtents.y * 2f + 4f) / Tile);
            var half = new Vector2(tilesX * Tile * 0.5f, tilesZ * Tile * 0.5f);

            BuildFloor(Group("Floor", parent), tilesX, tilesZ, half, random);
            BuildWalls(Group("Walls", parent), tilesX, tilesZ, half);
            BuildSanctuary(Group("Sanctuary", parent), random);
            BuildRailingRing(Group("Railings", parent));
            BuildCornerClusters(Group("CornerColumns", parent), random);
            BuildWallProps(Group("Props", parent), half, random);
            BuildTorches(Group("Torches", parent), half);
            AddSafetyGround(parent, half);
            SanctuaryLighting.AddProbes(Group("Probes", parent), halfExtents, SanctuaryHalf, PlatformHeight);
            return arena;
        }

        /// <summary>Luces en tiempo real del mapa (las de los braseros): son las que parpadean desde LightFlickerSystem.</summary>
        public static Light[] CollectFlickerLights(GameObject arena)
        {
            var result = new System.Collections.Generic.List<Light>();
            foreach (var light in arena.GetComponentsInChildren<Light>())
                if (light.type == LightType.Point && light.lightmapBakeType == LightmapBakeType.Realtime)
                    result.Add(light);
            return result.ToArray();
        }

        /// <summary>Carga un array de luces en la propiedad serializada SceneReferences.flickerLights.</summary>
        public static void AssignLights(SerializedProperty property, Light[] lights)
        {
            property.arraySize = lights.Length;
            for (var i = 0; i < lights.Length; i++)
                property.GetArrayElementAtIndex(i).objectReferenceValue = lights[i];
        }

        // ---------------------------------------------------------------- partes

        private static void BuildFloor(Transform parent, int tilesX, int tilesZ, Vector2 half, System.Random random)
        {
            for (var x = 0; x < tilesX; x++)
            for (var z = 0; z < tilesZ; z++)
            {
                var center = new Vector3(-half.x + (x + 0.5f) * Tile, 0f, -half.y + (z + 0.5f) * Tile);
                if (UnderPlatform(center))
                    continue; // Tapada por un bloque: no se ve y solo sumaría vértices.

                // Rotar de a 90° con la misma semilla rompe la repetición del patrón sin perder la grilla.
                var tile = Place(Pick(FloorTiles, random), parent, 90f * random.Next(4), center, Anchor.Top);
                if (tile == null)
                    continue;
                tile.name = $"Floor_{x}_{z}";
                // El GroundCollider de seguridad ya cubre todo el piso: 400 MeshColliders más serían redundantes.
                StripColliders(tile);
                // El piso es plano y no tapa nada: no sirve como oclusor, solo como oclusionado.
                RemoveStaticFlags(tile, StaticEditorFlags.OccluderStatic);
            }
        }

        private static bool UnderPlatform(Vector3 point)
            => Mathf.Abs(point.x) < SanctuaryHalf && Mathf.Abs(point.z) < SanctuaryHalf;

        private static void BuildWalls(Transform parent, int tilesX, int tilesZ, Vector2 half)
        {
            for (var x = 0; x < tilesX; x++)
            {
                var px = -half.x + (x + 0.5f) * Tile;
                Place(Wall, parent, 0f, new Vector3(px, 0f, half.y), Anchor.Bottom);
                Place(Wall, parent, 0f, new Vector3(px, 0f, -half.y), Anchor.Bottom);
            }

            for (var z = 0; z < tilesZ; z++)
            {
                var pz = -half.y + (z + 0.5f) * Tile;
                Place(Wall, parent, 90f, new Vector3(half.x, 0f, pz), Anchor.Bottom);
                Place(Wall, parent, 90f, new Vector3(-half.x, 0f, pz), Anchor.Bottom);
            }

            // Columnas en las esquinas y cada 8 m del lado de adentro, para tapar las uniones y dar ritmo.
            for (var x = 0; x <= tilesX; x += 2)
            {
                var px = -half.x + x * Tile;
                Place(Column, parent, 0f, new Vector3(px, 0f, half.y - 0.25f), Anchor.Bottom);
                Place(Column, parent, 0f, new Vector3(px, 0f, -half.y + 0.25f), Anchor.Bottom);
            }

            for (var z = 2; z < tilesZ; z += 2)
            {
                var pz = -half.y + z * Tile;
                Place(Column, parent, 0f, new Vector3(half.x - 0.25f, 0f, pz), Anchor.Bottom);
                Place(Column, parent, 0f, new Vector3(-half.x + 0.25f, 0f, pz), Anchor.Bottom);
            }
        }

        /// <summary>
        /// Plataforma central de 16 x 16 m (4 x 4 bloques Base de 2 m) con una escalera de 4 m de ancho en el centro de
        /// cada lado, un brasero con fuego y luz en tiempo real en cada esquina y el tesoro en el medio.
        /// </summary>
        private static void BuildSanctuary(Transform parent, System.Random random)
        {
            for (var bx = 0; bx < 4; bx++)
            for (var bz = 0; bz < 4; bz++)
            {
                var blockCenter = new Vector3(-SanctuaryHalf + (bx + 0.5f) * Tile, 0f, -SanctuaryHalf + (bz + 0.5f) * Tile);
                Place(PlatformBlock, parent, 0f, blockCenter, Anchor.Bottom);
                // Los bloques Base del pack son solo las 4 caras laterales (sin tapa): se cubren con una baldosa.
                // Va sin collider porque el BoxCollider del bloque ya llega a esa altura.
                var cap = Place(FloorTiles[0], parent, 90f * random.Next(4), blockCenter + Vector3.up * PlatformHeight, Anchor.Top);
                StripColliders(cap);
                RemoveStaticFlags(cap, StaticEditorFlags.OccluderStatic);
            }

            PlaceStairs(parent, new Vector3(0f, 0f, -SanctuaryHalf), Vector3.forward);
            PlaceStairs(parent, new Vector3(0f, 0f, SanctuaryHalf), Vector3.back);
            PlaceStairs(parent, new Vector3(SanctuaryHalf, 0f, 0f), Vector3.left);
            PlaceStairs(parent, new Vector3(-SanctuaryHalf, 0f, 0f), Vector3.right);

            // Braseros en las 4 esquinas, a 1,5 m del borde: son las únicas luces dinámicas del mapa.
            const float inset = SanctuaryHalf - 1.5f;
            for (var sx = -1; sx <= 1; sx += 2)
            for (var sz = -1; sz <= 1; sz += 2)
                PlaceBrazier(parent, new Vector3(sx * inset, PlatformHeight, sz * inset));

            // El tesoro en el centro, separado para que no tape al jugador que arranca ahí.
            var treasure = new[] { new Vector3(-2.5f, 0f, 2.5f), new Vector3(2.5f, 0f, 2.5f), new Vector3(0f, 0f, 4f) };
            foreach (var offset in treasure)
                PlaceDecor(Pick(SanctuaryProps, random), parent, (float)random.NextDouble() * 360f,
                    offset + Vector3.up * PlatformHeight);
        }

        /// <summary>
        /// Brasero del pack (sin luz propia) con el fuego de partículas encima y una luz puntual en tiempo real:
        /// sin sombras (con 4 luces que se mueven, las sombras dinámicas costarían 4 shadow maps más) y con el
        /// parpadeo a cargo de LightFlickerSystem, no de un Animator.
        /// </summary>
        private static void PlaceBrazier(Transform parent, Vector3 position)
        {
            var brazier = Place(Brazier, parent, 0f, position, Anchor.Bottom);
            if (brazier == null)
                return;
            var top = WorldBounds(brazier).max.y;

            var fire = Load(BrazierFire);
            if (fire != null)
            {
                var fx = (GameObject)PrefabUtility.InstantiatePrefab(fire, brazier.transform);
                fx.transform.position = new Vector3(position.x, top, position.z);
                RemoveStaticFlags(fx, (StaticEditorFlags)~0);
            }

            var lightObject = new GameObject("BrazierLight");
            lightObject.transform.SetParent(brazier.transform, false);
            lightObject.transform.position = new Vector3(position.x, top + 0.6f, position.z);
            var light = lightObject.AddComponent<Light>();
            light.type = LightType.Point;
            light.lightmapBakeType = LightmapBakeType.Realtime;
            light.shadows = LightShadows.None;
            light.color = new Color(1f, 0.6f, 0.25f);
            light.intensity = 3f;
            light.range = 9f;
        }

        /// <summary>
        /// Anillo de barandas a ±16 m (1,25 m de alto: el jugador la salta, los enemigos la rodean) con un hueco de 8 m
        /// frente a cada escalera. Postes en las esquinas y en los bordes de cada hueco para tapar las uniones.
        /// Conservan su collider: el jugador choca contra ellas y el flow field las mide como bloqueadas.
        /// </summary>
        private static void BuildRailingRing(Transform parent)
        {
            for (var side = 0; side < 4; side++)
            {
                var alongX = side < 2;
                var sign = side % 2 == 0 ? 1f : -1f;
                for (var along = -RingHalf + Tile * 0.5f; along < RingHalf; along += Tile)
                {
                    if (Mathf.Abs(along) < RingGapHalf)
                        continue;
                    var position = alongX ? new Vector3(along, 0f, sign * RingHalf) : new Vector3(sign * RingHalf, 0f, along);
                    PlaceAlong(Railing, parent, alongX, position);
                }

                foreach (var post in new[] { -RingGapHalf, RingGapHalf })
                {
                    var position = alongX ? new Vector3(post, 0f, sign * RingHalf) : new Vector3(sign * RingHalf, 0f, post);
                    Place(RailingPost, parent, 0f, position, Anchor.Bottom);
                }
            }

            for (var sx = -1; sx <= 1; sx += 2)
            for (var sz = -1; sz <= 1; sz += 2)
                Place(RailingPost, parent, 0f, new Vector3(sx * RingHalf, 0f, sz * RingHalf), Anchor.Bottom);
        }

        /// <summary>
        /// Coloca una pieza larga (baranda) con su lado largo sobre X o sobre Z. El eje largo se mide con los bounds
        /// en lugar de suponerlo, porque Unity da vuelta ejes al importar los FBX del pack.
        /// </summary>
        private static void PlaceAlong(string prefabName, Transform parent, bool alongX, Vector3 position)
        {
            var piece = Place(prefabName, parent, alongX ? 0f : 90f, position, Anchor.Bottom);
            if (piece == null)
                return;
            var size = WorldBounds(piece).size;
            if (alongX == size.x >= size.z)
                return;
            Object.DestroyImmediate(piece);
            Place(prefabName, parent, alongX ? 90f : 0f, position, Anchor.Bottom);
        }

        /// <summary>Tres columnas en L con escombros en cada esquina del área de juego: obstáculos para rodear.</summary>
        private static void BuildCornerClusters(Transform parent, System.Random random)
        {
            for (var sx = -1; sx <= 1; sx += 2)
            for (var sz = -1; sz <= 1; sz += 2)
            {
                var center = new Vector3(sx * CornerCluster, 0f, sz * CornerCluster);
                // La L abre hacia el centro del mapa: una columna en la esquina y dos hacia los lados.
                Place(Column, parent, 0f, center + new Vector3(sx * 1.5f, 0f, sz * 1.5f), Anchor.Bottom);
                Place(Column, parent, 0f, center + new Vector3(-sx * 1.5f, 0f, sz * 1.5f), Anchor.Bottom);
                Place(Column, parent, 0f, center + new Vector3(sx * 1.5f, 0f, -sz * 1.5f), Anchor.Bottom);
                PlaceDecor(Pick(RubbleProps, random), parent, (float)random.NextDouble() * 360f, center);
            }
        }

        /// <summary>
        /// Un prop por tramo de pared, centrado entre dos columnas (que van cada 8 m) y apoyado contra la cara interna.
        /// La posición se ajusta con los bounds del prop ya rotado, así ninguno atraviesa la pared ni las columnas.
        /// </summary>
        private static void BuildWallProps(Transform parent, Vector2 half, System.Random random)
        {
            const float wallFace = 0.25f;     // media pared: la cara interna está a 0,25 m del eje.
            const float columnRadius = 0.55f; // las columnas med miden ~1,04 m de ancho.
            const float gap = 0.1f;
            var span = 2f * Tile;              // distancia entre columnas

            for (var side = 0; side < 4; side++)
            {
                var alongX = side < 2;
                var length = alongX ? half.x : half.y;
                var slots = Mathf.RoundToInt(length * 2f / span);
                for (var i = 0; i < slots; i++)
                {
                    var slotCenter = -length + (i + 0.5f) * span;
                    var prop = PlaceDecor(Pick(WallProps, random), parent, (float)random.NextDouble() * 360f, Vector3.zero);
                    if (prop == null)
                        continue;

                    var size = WorldBounds(prop).extents;
                    var alongExtent = alongX ? size.x : size.z;
                    var acrossExtent = alongX ? size.z : size.x;
                    var room = Mathf.Max(0f, span * 0.5f - columnRadius - gap - alongExtent);
                    var along = slotCenter + ((float)random.NextDouble() * 2f - 1f) * room;
                    var across = (alongX ? half.y : half.x) - wallFace - gap - acrossExtent;

                    Vector3 position;
                    switch (side)
                    {
                        case 0: position = new Vector3(along, 0f, across); break;
                        case 1: position = new Vector3(along, 0f, -across); break;
                        case 2: position = new Vector3(across, 0f, along); break;
                        default: position = new Vector3(-across, 0f, along); break;
                    }

                    // PlaceDecor dejó el centro de los bounds en el origen: alcanza con mover la instancia.
                    prop.transform.position += position;
                }
            }
        }

        /// <summary>
        /// Ocho antorchas de pie contra las paredes (dos por lado). Su luz pasa a Baked: ilumina el lightmap y las
        /// light probes y en runtime no cuesta nada. Se quita el Animator que anima la intensidad (en una luz baked no
        /// hace nada y sería un componente más por frame); el fuego de partículas queda.
        /// </summary>
        private static void BuildTorches(Transform parent, Vector2 half)
        {
            const float fromWall = 1.2f;
            for (var side = 0; side < 4; side++)
            {
                var alongX = side < 2;
                var sign = side % 2 == 0 ? 1f : -1f;
                var across = sign * ((alongX ? half.y : half.x) - fromWall);
                foreach (var along in new[] { -Tile * 3f, Tile * 3f })
                {
                    // Entre dos columnas (van cada 8 m), para no chocar con ellas.
                    var position = alongX ? new Vector3(along, 0f, across) : new Vector3(across, 0f, along);
                    var torch = Place(Torch, parent, 0f, position, Anchor.Bottom);
                    if (torch == null)
                        continue;
                    PrefabUtility.UnpackPrefabInstance(torch, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
                    foreach (var animator in torch.GetComponentsInChildren<Animator>())
                        Object.DestroyImmediate(animator);
                    foreach (var light in torch.GetComponentsInChildren<Light>())
                    {
                        light.lightmapBakeType = LightmapBakeType.Baked;
                        light.shadows = LightShadows.Soft; // Las sombras baked son gratis en runtime.
                        light.intensity = 2.5f;
                        light.range = 8f;
                    }
                }
            }
        }

        /// <summary>
        /// Collider de seguridad justo debajo del piso: si un raycast de enemigos o barriles cae en la unión entre
        /// dos baldosas, igual encuentra el suelo a la misma altura.
        /// </summary>
        private static void AddSafetyGround(Transform parent, Vector2 half)
        {
            var ground = new GameObject("GroundCollider");
            ground.transform.SetParent(parent, false);
            ground.transform.position = new Vector3(0f, -0.5f, 0f);
            var box = ground.AddComponent<BoxCollider>();
            box.size = new Vector3(half.x * 2f, 1f, half.y * 2f);
            GameObjectUtility.SetStaticEditorFlags(ground, StaticEditorFlags.BatchingStatic);
        }

        /// <summary>
        /// Coloca un prop de decoración: sin colliders (los enemigos no los esquivan y no tienen que trabar al jugador),
        /// en la capa Decor (la cámara la corta por distancia), sin sombras (son chicos: su sombra casi no se ve y
        /// cada caster suma draw calls al shadow map), iluminado por light probes en lugar de ocupar lightmap y sin
        /// flag de oclusor (un prop chico no tapa nada).
        /// </summary>
        private static GameObject PlaceDecor(string prefabName, Transform parent, float yaw, Vector3 position)
        {
            var prop = Place(prefabName, parent, yaw, position, Anchor.Bottom);
            if (prop == null)
                return null;
            StripColliders(prop);
            RemoveStaticFlags(prop, StaticEditorFlags.OccluderStatic);
            foreach (var child in prop.GetComponentsInChildren<Transform>())
                child.gameObject.layer = DecorLayer;
            foreach (var renderer in prop.GetComponentsInChildren<MeshRenderer>())
            {
                renderer.shadowCastingMode = ShadowCastingMode.Off;
                renderer.receiveGI = ReceiveGI.LightProbes;
            }
            return prop;
        }

        private static void RemoveStaticFlags(GameObject instance, StaticEditorFlags flags)
        {
            if (instance == null)
                return;
            foreach (var child in instance.GetComponentsInChildren<Transform>())
            {
                var current = GameObjectUtility.GetStaticEditorFlags(child.gameObject);
                GameObjectUtility.SetStaticEditorFlags(child.gameObject, current & ~flags);
            }
        }

        // ---------------------------------------------------------------- colocación

        private enum Anchor
        {
            /// <summary>La base del modelo queda a la altura pedida (paredes, props, bloques).</summary>
            Bottom,
            /// <summary>La cara de arriba queda a la altura pedida (baldosas de piso).</summary>
            Top
        }

        /// <summary>
        /// Instancia el prefab rotado en Y y lo mueve según sus bounds, no según su pivote: el pack mezcla pivotes
        /// en la esquina, en el borde y en el medio, y así cada pieza queda centrada en la posición pedida.
        /// </summary>
        private static GameObject Place(string prefabName, Transform parent, float yaw, Vector3 position, Anchor anchor)
        {
            var prefab = Load(prefabName);
            if (prefab == null)
                return null;

            var instance = (GameObject)PrefabUtility.InstantiatePrefab(prefab, parent);
            instance.transform.SetPositionAndRotation(Vector3.zero, Quaternion.Euler(0f, yaw, 0f));
            var bounds = WorldBounds(instance);
            var height = anchor == Anchor.Top ? bounds.max.y : bounds.min.y;
            instance.transform.position = new Vector3(position.x - bounds.center.x, position.y - height, position.z - bounds.center.z);
            return instance;
        }

        /// <summary>
        /// Coloca la escalera con el escalón de arriba contra la plataforma. La dirección de subida se calcula con
        /// los vértices del modelo (donde están los más altos), así no depende de cómo convierte Unity los ejes del FBX.
        /// </summary>
        /// <param name="topEdgeCenter">Centro del borde de la plataforma donde apoya la escalera.</param>
        /// <param name="up">Dirección horizontal en la que se sube (de la escalera hacia la plataforma).</param>
        private static void PlaceStairs(Transform parent, Vector3 topEdgeCenter, Vector3 up)
        {
            var prefab = Load(Stairs);
            if (prefab == null)
                return;

            var instance = (GameObject)PrefabUtility.InstantiatePrefab(prefab, parent);
            instance.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
            var climb = ClimbDirection(instance);
            // Solo yaw: FromToRotation con vectores opuestos puede girar sobre otro eje y dar vuelta la escalera.
            instance.transform.rotation = Quaternion.Euler(0f, Vector3.SignedAngle(climb, up, Vector3.up), 0f);

            var bounds = WorldBounds(instance);
            var depth = Vector3.Scale(bounds.extents, new Vector3(Mathf.Abs(up.x), 0f, Mathf.Abs(up.z))).magnitude;
            // El centro de los bounds queda a media profundidad de la escalera, alejándose de la plataforma.
            var targetCenter = topEdgeCenter - up * depth;
            instance.transform.position = new Vector3(targetCenter.x - bounds.center.x, -bounds.min.y, targetCenter.z - bounds.center.z);
        }

        /// <summary>Dirección horizontal (en mundo) desde el centro del modelo hacia sus vértices más altos.</summary>
        private static Vector3 ClimbDirection(GameObject instance)
        {
            var bounds = WorldBounds(instance);
            var sum = Vector3.zero;
            var count = 0;
            foreach (var filter in instance.GetComponentsInChildren<MeshFilter>())
            {
                if (filter.sharedMesh == null)
                    continue;
                var matrix = filter.transform.localToWorldMatrix;
                foreach (var vertex in filter.sharedMesh.vertices)
                {
                    var world = matrix.MultiplyPoint3x4(vertex);
                    if (world.y < bounds.max.y - 0.25f)
                        continue;
                    sum += world;
                    count++;
                }
            }

            if (count == 0)
                return Vector3.right; // Medido en el FBX: el escalón alto está del lado +X local una vez importado.

            var direction = sum / count - bounds.center;
            direction.y = 0f;
            // Redondear al eje dominante: la escalera es recta y tiene que quedar alineada a la grilla.
            return Mathf.Abs(direction.x) >= Mathf.Abs(direction.z)
                ? new Vector3(Mathf.Sign(direction.x), 0f, 0f)
                : new Vector3(0f, 0f, Mathf.Sign(direction.z));
        }

        private static Bounds WorldBounds(GameObject instance)
        {
            var renderers = instance.GetComponentsInChildren<Renderer>();
            if (renderers.Length == 0)
                return new Bounds(instance.transform.position, Vector3.zero);
            var bounds = renderers[0].bounds;
            for (var i = 1; i < renderers.Length; i++)
                bounds.Encapsulate(renderers[i].bounds);
            return bounds;
        }

        /// <summary>
        /// Los props de decoración no colisionan: los enemigos no tienen física y bajan al suelo con un raycast,
        /// así que un collider de prop los haría "subirse" a los barriles. Se desempaca el prefab para poder quitarlos.
        /// </summary>
        private static void StripColliders(GameObject instance)
        {
            if (instance == null)
                return;
            PrefabUtility.UnpackPrefabInstance(instance, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
            foreach (var collider in instance.GetComponentsInChildren<Collider>())
                Object.DestroyImmediate(collider);
        }

        private static Transform Group(string name, Transform parent)
        {
            var group = new GameObject(name).transform;
            group.SetParent(parent, false);
            return group;
        }

        private static string Pick(string[] names, System.Random random) => names[random.Next(names.Length)];

        private static GameObject Load(string prefabName)
        {
            // Se cachea porque el piso solo ya pide cientos de instancias del mismo prefab.
            if (Cache.TryGetValue(prefabName, out var cached) && cached != null)
                return cached;

            foreach (var guid in AssetDatabase.FindAssets($"{prefabName} t:Prefab", new[] { PackRoot }))
            {
                var path = AssetDatabase.GUIDToAssetPath(guid);
                if (System.IO.Path.GetFileNameWithoutExtension(path) == prefabName)
                {
                    var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
                    Cache[prefabName] = prefab;
                    return prefab;
                }
            }

            Debug.LogWarning($"[Opti] No encontré el prefab {prefabName} en {PackRoot}.");
            return null;
        }
    }
}
