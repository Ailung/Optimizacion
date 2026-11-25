using Opti.Game.Config;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Opti.Editor
{
    /// <summary>
    /// Arma la arena con los modelos del Fantastic Dungeon Pack siguiendo la misma estructura que el mapa placeholder:
    /// piso, cuatro paredes en el borde y cinco plataformas elevadas con escaleras en su lado sur.
    /// Se usa desde "Opti > Crear escena de prueba" (si el pack está importado) y desde
    /// "Opti > Mapa > Reconstruir mapa dungeon", que reemplaza solo el objeto "Arena" de la escena abierta.
    /// Todo es estático y usa los colliders del pack: el static batching del build junta el mapa en pocos draw calls.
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
        private const int Seed = 1234;

        private static readonly System.Collections.Generic.Dictionary<string, GameObject> Cache =
            new System.Collections.Generic.Dictionary<string, GameObject>();

        // Ojo: "straight_med_2" usa la misma malla pero con el material de pila de huesos, no sirve de piso.
        private static readonly string[] FloorTiles = { "P_MOD_Floor_01_O_straight_med" };
        private const string Wall = "P_MOD_Wall_01_M_straight_med";
        private const string Column = "P_MOD_Column_01_med";
        private const string PlatformBlock = "P_MOD_Base_01_straight_small";
        private const string Stairs = "P_MOD_Stairs_01_E_straight_3";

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

        private static readonly string[] PlatformProps =
        {
            "P_PROP_chest_dungeon_01", "P_PROP_goldpile_dungeon_01", "P_PROP_box_dungeon_01", "P_PROP_box_dungeon_05",
            "COMP_PROP_skeleton_skull_dungeon"
        };

        /// <summary>Mismas posiciones que las plataformas del mapa placeholder.</summary>
        private static readonly Vector3[] Platforms =
        {
            new Vector3(-18f, 0f, 14f), new Vector3(18f, 0f, 16f), new Vector3(-16f, 0f, -18f),
            new Vector3(20f, 0f, -14f), new Vector3(0f, 0f, 24f)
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
            Vector2? halfExtents = null;
            foreach (var root in scene.GetRootGameObjects())
            {
                var bootstrap = root.GetComponent<Bootstrap.Bootstrap>();
                if (bootstrap == null)
                    continue;
                var config = new SerializedObject(bootstrap).FindProperty("references.config").objectReferenceValue as GameConfig;
                if (config != null && config.waves != null)
                    halfExtents = config.waves.arenaHalfExtents;
            }

            if (halfExtents == null)
            {
                EditorUtility.DisplayDialog("Opti", "La escena abierta no tiene un Bootstrap con GameConfig y WaveConfig asignados.", "OK");
                return;
            }

            foreach (var root in scene.GetRootGameObjects())
                if (root.name == ArenaName)
                    Undo.DestroyObjectImmediate(root);

            var arena = Build(halfExtents.Value);
            Undo.RegisterCreatedObjectUndo(arena, "Reconstruir mapa dungeon");
            EditorSceneManager.MarkSceneDirty(scene);
            Debug.Log("[Opti] Mapa dungeon reconstruido. Guardá la escena para conservarlo.");
        }

        /// <summary>Crea el objeto "Arena" con piso, paredes, plataformas, escaleras y props. Devuelve la raíz.</summary>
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
            BuildPlatforms(Group("Platforms", parent), random);
            BuildWallProps(Group("Props", parent), half, random);
            AddSafetyGround(parent, half);
            return arena;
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
            }
        }

        private static bool UnderPlatform(Vector3 point)
        {
            foreach (var platform in Platforms)
                if (Mathf.Abs(point.x - platform.x) < Tile && Mathf.Abs(point.z - platform.z) < Tile)
                    return true;
            return false;
        }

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
        /// Cada plataforma es un cuadrado de 8 x 8 m (2 x 2 bloques Base de 2 m de alto) con una escalera de 4 m
        /// de ancho en el lado sur, como la rampa del placeholder.
        /// </summary>
        private static void BuildPlatforms(Transform parent, System.Random random)
        {
            for (var i = 0; i < Platforms.Length; i++)
            {
                var group = Group($"Platform_{i}", parent);
                var center = Platforms[i];
                for (var bx = -1; bx <= 1; bx += 2)
                for (var bz = -1; bz <= 1; bz += 2)
                {
                    var blockCenter = center + new Vector3(bx * Tile * 0.5f, 0f, bz * Tile * 0.5f);
                    Place(PlatformBlock, group, 0f, blockCenter, Anchor.Bottom);
                    // Los bloques Base del pack son solo las 4 caras laterales (sin tapa): se cubren con una baldosa.
                    // Va sin collider porque el BoxCollider del bloque ya llega a esa altura.
                    StripColliders(Place(FloorTiles[0], group, 90f * random.Next(4), blockCenter + Vector3.up * PlatformHeight, Anchor.Top));
                }

                PlaceStairs(group, center + new Vector3(0f, 0f, -Tile), Vector3.forward);

                // Un par de props arriba, contra el borde norte, para que la plataforma se lea como lugar especial.
                for (var p = 0; p < 2; p++)
                {
                    var prop = Place(Pick(PlatformProps, random), group, (float)random.NextDouble() * 360f,
                        center + Vector3.up * PlatformHeight, Anchor.Bottom);
                    if (prop == null)
                        continue;
                    // Igual que en las paredes: se corre según los bounds ya rotados para no pasarse del borde.
                    var extents = WorldBounds(prop).extents;
                    prop.transform.position += new Vector3((p == 0 ? -1f : 1f) * 2f, 0f, Tile - 0.2f - extents.z);
                    StripColliders(prop);
                }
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
                    var prop = Place(Pick(WallProps, random), parent, (float)random.NextDouble() * 360f, Vector3.zero, Anchor.Bottom);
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

                    // Place dejó el centro de los bounds en el origen: alcanza con mover la instancia.
                    prop.transform.position += position;
                    StripColliders(prop);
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
