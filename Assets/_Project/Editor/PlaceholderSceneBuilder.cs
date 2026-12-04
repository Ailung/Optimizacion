using Opti.Game.Config;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

namespace Opti.Editor
{
    /// <summary>
    /// Menú "Opti > Crear escena de prueba": genera una escena jugable con primitivas, materiales,
    /// prefabs, partículas, sonidos placeholder y configs por defecto, todo ya conectado al Bootstrap.
    /// Sirve para probar la arquitectura antes de importar los assets definitivos de la Asset Store:
    /// después alcanza con reemplazar los prefabs en las configs.
    /// </summary>
    public static class PlaceholderSceneBuilder
    {
        private const string Root = "Assets/_Project/Generated";
        private const string MaterialsPath = Root + "/Materials";
        private const string PrefabsPath = Root + "/Prefabs";
        private const string ConfigPath = Root + "/Config";
        private const string AudioPath = Root + "/Audio";
        /// <summary>AudioConfig con los sonidos elegidos por el equipo (fuera de Generated, no se borra al regenerar).</summary>
        private const string CustomAudioConfigPath = "Assets/_Project/Audio/Placeholder/Config/AudioConfig.asset";
        private const string MeshesPath = Root + "/Meshes";
        private const string ScenePath = "Assets/_Project/Scenes/Game.unity";
        private const int IgnoreRaycastLayer = 2;

        [MenuItem("Opti/Crear escena de prueba")]
        public static void Build()
        {
            // La UI usa TextMeshPro: sin sus recursos esenciales no se pueden crear las fuentes.
            if (!UiSkinBuilder.EnsureTextMeshProEssentials())
                return;

            if (AssetDatabase.IsValidFolder(Root) &&
                !EditorUtility.DisplayDialog("Opti", $"Se va a regenerar {Root} y {ScenePath}. Los cambios hechos a mano en esos assets se pierden.", "Regenerar", "Cancelar"))
                return;

            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
                return;

            AssetDatabase.DeleteAsset(Root);
            EditorFolders.Ensure(MaterialsPath);
            EditorFolders.Ensure(PrefabsPath);
            EditorFolders.Ensure(ConfigPath);
            EditorFolders.Ensure(AudioPath);
            EditorFolders.Ensure(MeshesPath);
            EditorFolders.Ensure("Assets/_Project/Scenes");

            // La escena se crea antes que los prefabs para que las primitivas temporales
            // no ensucien la escena que el usuario tenía abierta.
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var config = CreateConfigs();
            var level = Save(New<LevelConfig>(), "LevelConfig");
            level.decorLayer = DungeonArenaBuilder.DecorLayer;
            PopulateScene(scene, config, level);

            AssetDatabase.SaveAssets();
            Debug.Log($"[Opti] Escena de prueba creada en {ScenePath}.");
        }

        // ---------------------------------------------------------------- configs

        private static GameConfig CreateConfigs()
        {
            // El audio va primero: importa decenas de WAV y cada import refresca el AssetDatabase. Si eso pasa
            // con configs ya creados, Unity puede recargarlos desde disco y perder lo asignado en memoria.
            // Si ya existe el AudioConfig propio (Audio/Placeholder), se usa ese: así regenerar la escena no pisa
            // los sonidos que se cambiaron a mano. Los placeholder sintetizados solo se crean si no hay uno.
            var audio = AssetDatabase.LoadAssetAtPath<AudioConfig>(CustomAudioConfigPath);
            if (audio != null)
                Debug.Log($"[Opti] Se usa el audio propio de {CustomAudioConfigPath}.");
            else
                audio = PlaceholderAudioBuilder.Create(AudioPath, ConfigPath);

            // Con los modelos de Content/Models/Personajes importados se usan sus prefabs animados; si no, primitivas.
            var models = CharacterModelsSetup.IsAvailable;
            if (models)
                CharacterModelsSetup.CreateAssets();
            var meleeView = (models ? CharacterModelsSetup.EnemyPrefab(EnemyKind.Melee) : null)
                ?? CreateEnemyPrefab("Enemy_Melee", PrimitiveType.Capsule, new Color(0.85f, 0.2f, 0.2f), new Vector3(0.9f, 0.9f, 0.9f), 0.9f);
            var rangedView = (models ? CharacterModelsSetup.EnemyPrefab(EnemyKind.Ranged) : null)
                ?? CreateEnemyPrefab("Enemy_Ranged", PrimitiveType.Cylinder, new Color(0.55f, 0.25f, 0.85f), new Vector3(0.8f, 0.9f, 0.8f), 0.9f);
            var kamikazeView = (models ? CharacterModelsSetup.EnemyPrefab(EnemyKind.Kamikaze) : null)
                ?? CreateEnemyPrefab("Enemy_Kamikaze", PrimitiveType.Sphere, new Color(1f, 0.55f, 0.1f), new Vector3(0.8f, 0.8f, 0.8f), 0.45f);

            // Armas "caballero sagrado": comparten el material de paleta de los personajes (ver WeaponPrefabBuilder).
            var palette = CharacterModelsSetup.PaletteMaterial();
            var knifeView = WeaponPrefabBuilder.CreateKnife("Projectile_Knife", palette, PrefabsPath)
                ?? CreateGlowPrefab("Projectile_Knife", PrimitiveType.Cube, new Color(0.8f, 0.9f, 1f), new Vector3(0.12f, 0.12f, 0.7f));
            var orbView = WeaponPrefabBuilder.CreateShield("Projectile_Orb", palette, MeshesPath, PrefabsPath);
            // Proyectil del hechicero: esquirla maldita roja (el azul es del jugador), ver PickupPrefabBuilder.
            var enemyShotView = PickupPrefabBuilder.CreateCursedShard("Projectile_Enemy", MaterialsPath, MeshesPath, PrefabsPath);
            // Almas de XP (3 tamaños) y pergaminos: un rollo con el sello del color de cada efecto (los mismos de la UI).
            var soulSmall = PickupPrefabBuilder.CreateSoul("Pickup_Soul_Small", 0, MaterialsPath, PrefabsPath);
            var soulMedium = PickupPrefabBuilder.CreateSoul("Pickup_Soul_Medium", 1, MaterialsPath, PrefabsPath);
            var soulLarge = PickupPrefabBuilder.CreateSoul("Pickup_Soul_Large", 2, MaterialsPath, PrefabsPath);
            var seals = new PowerUpColors();
            var healView = PickupPrefabBuilder.CreateScroll("Pickup_Heal", seals.heal, MaterialsPath, MeshesPath, PrefabsPath);
            var magnetView = PickupPrefabBuilder.CreateScroll("Pickup_Magnet", seals.magnet, MaterialsPath, MeshesPath, PrefabsPath);
            var shieldView = PickupPrefabBuilder.CreateScroll("Pickup_Shield", seals.shield, MaterialsPath, MeshesPath, PrefabsPath);
            var holyWaterView = PickupPrefabBuilder.CreateScroll("Pickup_HolyWater", seals.holyWater, MaterialsPath, MeshesPath, PrefabsPath);
            var hourglassView = PickupPrefabBuilder.CreateScroll("Pickup_Hourglass", seals.hourglass, MaterialsPath, MeshesPath, PrefabsPath);
            var barrelView = CreateBarrelPrefab("Destructible_Barrel", new Color(0.55f, 0.35f, 0.18f));
            // Azul, el acento del jugador (antes era amarillo).
            var shieldAura = CreateShieldAuraPrefab("Shield_Aura", new Color(0.35f, 0.55f, 1f, 0.25f));

            // Radios de colisión (en el plano) medidos sobre los modelos de Content/Personajes: cubren ~el 90% de los
            // vértices del cuerpo; quedan afuera solo las puntas de espada, escudo y bastón. Antes: 0,5/0,5/0,5/0,4.
            var player = New<PlayerConfig>();
            player.radius = models ? 0.4f : 0.5f;
            Save(player, "PlayerConfig");

            var melee = Enemy("Enemy_Melee", EnemyKind.Melee, meleeView, 10f, 3f, 8f, 0.6f, 1f, 1, 0f, models ? 0.35f : 0.5f);
            var ranged = Enemy("Enemy_Ranged", EnemyKind.Ranged, rangedView, 8f, 2.5f, 6f, 10f, 2.5f, 2, 9f, models ? 0.4f : 0.5f);
            var kamikaze = Enemy("Enemy_Kamikaze", EnemyKind.Kamikaze, kamikazeView, 5f, 6.5f, 20f, 0.8f, 0f, 2, 2.5f, models ? 0.35f : 0.4f);

            var bladeView = WeaponPrefabBuilder.CreateSlashArc("Projectile_Slash", MaterialsPath, MeshesPath, PrefabsPath)
                ?? CreateBladePrefab("Projectile_Slash", new Color(0.85f, 0.95f, 1f));

            var slash = Weapon("Weapon_Melee", WeaponKind.Melee, "Tajo", "Golpe automático en semicírculo hacia el enemigo más cercano.", bladeView, 12f, 2.5f, 2.8f, 0f, 1);
            var knife = Weapon("Weapon_Knife", WeaponKind.Knife, "Cuchillos", "Lanza cuchillos al enemigo más cercano.", knifeView, 8f, 1.2f, 0f, 18f, 1);
            var orbit = Weapon("Weapon_Orbit", WeaponKind.Orbit, "Escudos", "Escudos guardianes que giran a tu alrededor.", orbView, 6f, 0.5f, 2.6f, 180f, 2);
            var lightning = Weapon("Weapon_Lightning", WeaponKind.Lightning, "Rayo", "Lanzas de luz sobre los enemigos cercanos.", null, 20f, 3f, 14f, 0f, 2);

            var catalog = New<UpgradeCatalog>();
            catalog.startingWeapon = slash;
            catalog.weapons = new[] { slash, knife, orbit, lightning };
            catalog.passives = new[]
            {
                Passive("Passive_MoveSpeed", PassiveKind.MoveSpeed, "Botas", "+10% velocidad de movimiento.", 0.1f),
                Passive("Passive_MaxHealth", PassiveKind.MaxHealth, "Corazón", "+20 de vida máxima.", 20f),
                Passive("Passive_AttackSpeed", PassiveKind.AttackSpeed, "Furia", "+12% velocidad de ataque.", 0.12f),
                Passive("Passive_Damage", PassiveKind.Damage, "Filo", "+15% de daño.", 0.15f),
                Passive("Passive_Pickup", PassiveKind.PickupRadius, "Imán", "+25% radio de recolección.", 0.25f),
                // 5 niveles x 0.2 = suerte 1: los barriles pasan de 34/12/12/8/8/26 a 40/15/15/15/15/0
                // (curación/imán/escudo/agua bendita/reloj/nada).
                Passive("Passive_Luck", PassiveKind.Luck, "Trébol", "Los barriles sueltan más y mejores objetos.", 0.2f)
            };
            Save(catalog, "UpgradeCatalog");

            var progression = New<ProgressionConfig>();
            progression.experienceGemPrefab = soulSmall;
            progression.healPickupPrefab = healView;
            progression.gems.mediumPrefab = soulMedium;
            progression.gems.largePrefab = soulLarge;
            Save(progression, "ProgressionConfig");

            var loot = New<LootConfig>();
            loot.barrelPrefab = barrelView;
            loot.magnetPickupPrefab = magnetView;
            loot.shieldPickupPrefab = shieldView;
            loot.shieldVisualPrefab = shieldAura;
            loot.powerUps.holyWaterPrefab = holyWaterView;
            loot.powerUps.hourglassPrefab = hourglassView;
            Save(loot, "LootConfig");

            var vfx = New<VfxConfig>();
            vfx.entries = new[]
            {
                Vfx(VfxKind.Hit, CreateBurst("Vfx_Hit", new Color(1f, 0.9f, 0.5f), 8, 4f, 0.25f, 0.12f, ParticleSystemShapeType.Sphere, false), 0.4f, 96),
                Vfx(VfxKind.Death, CreateBurst("Vfx_Death", new Color(0.9f, 0.15f, 0.15f), 18, 5f, 0.5f, 0.2f, ParticleSystemShapeType.Sphere, false), 0.7f, 64),
                Vfx(VfxKind.Explosion, CreateBurst("Vfx_Explosion", new Color(1f, 0.5f, 0.1f), 40, 9f, 0.6f, 0.35f, ParticleSystemShapeType.Sphere, true), 0.8f, 16),
                Vfx(VfxKind.Slash, CreateBurst("Vfx_Slash", new Color(0.9f, 0.95f, 1f), 30, 7f, 0.25f, 0.18f, ParticleSystemShapeType.Cone, false), 0.4f, 8),
                Vfx(VfxKind.Lightning, CreateLightning(), 0.7f, 16),
                Vfx(VfxKind.LevelUp, CreateBurst("Vfx_LevelUp", new Color(1f, 0.85f, 0.2f), 60, 6f, 1f, 0.25f, ParticleSystemShapeType.Sphere, false), 1.2f, 2),
                Vfx(VfxKind.Collect, CreateBurst("Vfx_Collect", new Color(0.45f, 0.7f, 1f), 12, 3f, 0.35f, 0.12f, ParticleSystemShapeType.Sphere, false), 0.5f, 24),
                Vfx(VfxKind.HolyBurst, CreateBurst("Vfx_HolyBurst", new Color(0.7f, 0.9f, 1f), 80, 16f, 0.6f, 0.3f, ParticleSystemShapeType.Circle, true), 0.8f, 2)
            };
            Save(vfx, "VfxConfig");

            var game = New<GameConfig>();
            game.player = player;
            game.enemies = new[] { melee, ranged, kamikaze };
            game.waves = Save(New<WaveConfig>(), "WaveConfig");
            game.upgrades = catalog;
            game.progression = progression;
            game.vfx = vfx;
            game.loot = loot;
            game.audio = audio;
            game.enemyProjectilePrefab = enemyShotView;
            return Save(game, "GameConfig");
        }

        private static EnemyConfig Enemy(string name, EnemyKind kind, GameObject prefab, float health, float speed, float damage,
            float range, float cooldown, int experience, float special, float radius)
        {
            var config = New<EnemyConfig>();
            config.kind = kind;
            config.prefab = prefab;
            config.maxHealth = health;
            config.moveSpeed = speed;
            config.damage = damage;
            config.attackRange = range;
            config.attackCooldown = cooldown;
            config.experience = experience;
            config.special = special;
            config.radius = radius;
            return Save(config, name);
        }

        private static WeaponConfig Weapon(string name, WeaponKind kind, string displayName, string description, GameObject prefab,
            float damage, float cooldown, float range, float speed, int count)
        {
            var config = New<WeaponConfig>();
            config.kind = kind;
            config.displayName = displayName;
            config.description = description;
            config.projectilePrefab = prefab;
            config.damage = damage;
            config.cooldown = cooldown;
            config.range = range;
            config.speed = speed;
            config.count = count;
            return Save(config, name);
        }

        private static PassiveConfig Passive(string name, PassiveKind kind, string displayName, string description, float value)
        {
            var config = New<PassiveConfig>();
            config.kind = kind;
            config.displayName = displayName;
            config.description = description;
            config.valuePerLevel = value;
            return Save(config, name);
        }

        private static VfxEntry Vfx(VfxKind kind, GameObject prefab, float lifetime, int poolSize)
            => new VfxEntry { kind = kind, prefab = prefab, lifetime = lifetime, poolSize = poolSize };

        private static T New<T>() where T : ScriptableObject => ScriptableObject.CreateInstance<T>();

        /// <summary>
        /// Guarda el config en disco. Se llama recién después de completar todos sus campos: así el .asset
        /// se escribe con los valores finales, aunque algún refresh posterior del AssetDatabase lo recargue.
        /// </summary>
        private static T Save<T>(T asset, string name) where T : ScriptableObject
        {
            AssetDatabase.CreateAsset(asset, $"{ConfigPath}/{name}.asset");
            return asset;
        }

        // ---------------------------------------------------------------- prefabs

        private static GameObject CreateEnemyPrefab(string name, PrimitiveType shape, Color color, Vector3 scale, float height)
        {
            var root = new GameObject(name);
            var body = CreatePrimitive(shape, root.transform, GetMaterial(name, color, false), scale, new Vector3(0f, height, 0f));
            // Los ojos dan dirección a la primitiva y suman un material más (y un draw call más) por enemigo,
            // a propósito, para tener algo que optimizar.
            CreatePrimitive(PrimitiveType.Cube, body.transform, GetMaterial("Eyes", Color.black, false),
                new Vector3(0.6f, 0.15f, 0.2f), new Vector3(0f, 0.25f, 0.45f));
            return SavePrefab(root, name);
        }

        private static GameObject CreateGlowPrefab(string name, PrimitiveType shape, Color color, Vector3 scale)
        {
            var root = new GameObject(name);
            var visual = CreatePrimitive(shape, root.transform, GetMaterial(name, color, true), scale, Vector3.zero);
            visual.GetComponent<Renderer>().shadowCastingMode = ShadowCastingMode.Off;
            return SavePrefab(root, name);
        }

        /// <summary>
        /// Barril con el pivote en la base, sin Collider: los golpes se resuelven por distancia.
        /// Con el Fantastic Dungeon Pack importado usa su barril de madera; si no, un cilindro.
        /// </summary>
        private static GameObject CreateBarrelPrefab(string name, Color color)
        {
            var root = new GameObject(name);
            var model = DungeonArenaBuilder.CreateBreakableBarrelModel();
            if (model != null)
            {
                // El barril del pack mide ~0,85 m: se agranda para que se lea como objetivo entre los enemigos.
                model.transform.SetParent(root.transform, false);
                model.transform.localScale = Vector3.one * 1.3f;
                return SavePrefab(root, name);
            }

            CreatePrimitive(PrimitiveType.Cylinder, root.transform, GetMaterial("Barrel", color, false),
                new Vector3(0.9f, 0.6f, 0.9f), new Vector3(0f, 0.6f, 0f));
            return SavePrefab(root, name);
        }

        /// <summary>Esfera transparente alrededor del jugador mientras dura el escudo.</summary>
        private static GameObject CreateShieldAuraPrefab(string name, Color color)
        {
            var root = new GameObject(name);
            var sphere = CreatePrimitive(PrimitiveType.Sphere, root.transform, TrailMaterial(name, color),
                Vector3.one * 2.2f, new Vector3(0f, 1f, 0f));
            sphere.GetComponent<Renderer>().shadowCastingMode = ShadowCastingMode.Off;
            return SavePrefab(root, name);
        }

        /// <summary>
        /// Hoja del tajo: el pivote está en el jugador y la hoja apunta a +Z con largo 1
        /// (MeleeWeapon la escala en Z según el rango). La punta lleva un TrailRenderer.
        /// </summary>
        private static GameObject CreateBladePrefab(string name, Color color)
        {
            const float bladeHeight = 1f;
            const float bladeStart = 0.25f;

            var root = new GameObject(name);
            var blade = CreatePrimitive(PrimitiveType.Cube, root.transform, GetMaterial(name, color, true),
                new Vector3(0.12f, 0.06f, 1f - bladeStart), new Vector3(0f, bladeHeight, (1f + bladeStart) * 0.5f));
            blade.GetComponent<Renderer>().shadowCastingMode = ShadowCastingMode.Off;

            var tip = new GameObject("Tip");
            tip.transform.SetParent(root.transform, false);
            tip.transform.localPosition = new Vector3(0f, bladeHeight, 1f);

            var trail = tip.AddComponent<TrailRenderer>();
            trail.time = 0.15f;
            trail.startWidth = 0.45f;
            trail.endWidth = 0f;
            trail.minVertexDistance = 0.05f;
            trail.startColor = color;
            trail.endColor = new Color(color.r, color.g, color.b, 0f);
            trail.sharedMaterial = TrailMaterial(name + "_Trail", color);
            trail.shadowCastingMode = ShadowCastingMode.Off;
            trail.receiveShadows = false;
            trail.emitting = false;

            return SavePrefab(root, name);
        }

        /// <summary>Rayo: chispas que suben, más la lanza de luz y el círculo rúnico. Sin luz puntual.</summary>
        private static GameObject CreateLightning()
        {
            var root = BuildBurst("Vfx_Lightning", new Color(0.6f, 0.8f, 1f), 24, 12f, 0.3f, 0.15f, ParticleSystemShapeType.Cone, false);
            WeaponPrefabBuilder.AddLightningBeam(root, MaterialsPath, MeshesPath);
            return SavePrefab(root, "Vfx_Lightning");
        }

        private static GameObject CreateBurst(string name, Color color, int count, float speed, float lifetime, float size,
            ParticleSystemShapeType shapeType, bool withLight)
            => SavePrefab(BuildBurst(name, color, count, speed, lifetime, size, shapeType, withLight), name);

        private static GameObject BuildBurst(string name, Color color, int count, float speed, float lifetime, float size,
            ParticleSystemShapeType shapeType, bool withLight)
        {
            var root = new GameObject(name);
            var particles = root.AddComponent<ParticleSystem>();
            particles.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

            var main = particles.main;
            main.playOnAwake = false;
            main.loop = false;
            main.duration = lifetime;
            main.startLifetime = lifetime;
            main.startSpeed = speed;
            main.startSize = size;
            main.startColor = color;
            main.maxParticles = count;
            main.simulationSpace = ParticleSystemSimulationSpace.World;

            var emission = particles.emission;
            emission.rateOverTime = 0f;
            emission.SetBursts(new[] { new ParticleSystem.Burst(0f, (short)count) });

            var shape = particles.shape;
            shape.shapeType = shapeType;
            shape.radius = 0.3f;
            shape.angle = 35f;
            if (name == "Vfx_Lightning")
                shape.rotation = new Vector3(-90f, 0f, 0f); // El cono apunta hacia arriba.
            else if (shapeType == ParticleSystemShapeType.Circle)
                shape.rotation = new Vector3(90f, 0f, 0f); // Anillo acostado en el piso: la onda sale hacia los costados.

            var renderer = root.GetComponent<ParticleSystemRenderer>();
            renderer.sharedMaterial = ParticleMaterial(name, color);
            renderer.shadowCastingMode = ShadowCastingMode.Off;

            if (withLight)
            {
                var lightObject = new GameObject("Flash");
                lightObject.transform.SetParent(root.transform, false);
                lightObject.transform.localPosition = Vector3.up;
                var light = lightObject.AddComponent<Light>();
                light.type = LightType.Point;
                light.color = color;
                light.range = 6f;
                light.intensity = 3f;
                light.shadows = LightShadows.None;
            }

            return root;
        }

        private static GameObject CreatePrimitive(PrimitiveType type, Transform parent, Material material, Vector3 scale, Vector3 position)
        {
            var primitive = GameObject.CreatePrimitive(type);
            primitive.transform.SetParent(parent, false);
            primitive.transform.localPosition = position;
            primitive.transform.localScale = scale;
            Object.DestroyImmediate(primitive.GetComponent<Collider>()); // Las colisiones se resuelven por distancia.
            primitive.GetComponent<Renderer>().sharedMaterial = material;
            return primitive;
        }

        private static GameObject SavePrefab(GameObject root, string name)
        {
            var prefab = PrefabUtility.SaveAsPrefabAsset(root, $"{PrefabsPath}/{name}.prefab");
            Object.DestroyImmediate(root);
            return prefab;
        }

        private static Material GetMaterial(string name, Color color, bool emissive)
        {
            var path = $"{MaterialsPath}/{name}.mat";
            var existing = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (existing != null)
                return existing;

            var material = new Material(Shader.Find("Universal Render Pipeline/Lit")) { enableInstancing = true };
            material.SetColor("_BaseColor", color);
            if (emissive)
            {
                material.EnableKeyword("_EMISSION");
                material.SetColor("_EmissionColor", color * 2f);
                material.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;
            }
            AssetDatabase.CreateAsset(material, path);
            return material;
        }

        private static Material ParticleMaterial(string name, Color color)
        {
            var material = new Material(Shader.Find("Universal Render Pipeline/Particles/Unlit"));
            material.SetColor("_BaseColor", color);
            AssetDatabase.CreateAsset(material, $"{MaterialsPath}/{name}.mat");
            return material;
        }

        private static Material TrailMaterial(string name, Color color)
        {
            // Partículas Unlit en modo transparente para que el trail se desvanezca con el alpha del color.
            var material = new Material(Shader.Find("Universal Render Pipeline/Particles/Unlit"));
            material.SetColor("_BaseColor", color);
            material.SetFloat("_Surface", 1f);
            material.SetFloat("_Blend", 0f);
            material.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
            material.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
            material.SetFloat("_ZWrite", 0f);
            material.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            material.renderQueue = (int)RenderQueue.Transparent;
            AssetDatabase.CreateAsset(material, $"{MaterialsPath}/{name}.mat");
            return material;
        }

        // ---------------------------------------------------------------- escena

        private static void PopulateScene(Scene scene, GameConfig config, LevelConfig level)
        {
            var dungeon = DungeonArenaBuilder.IsAvailable;
            // Misma iluminación que el nivel Game_2: ambiente desde el skybox y luz de luna azul-violeta con mucho rebote.
            RenderSettings.ambientMode = dungeon ? AmbientMode.Skybox : AmbientMode.Flat;
            RenderSettings.ambientLight = dungeon ? new Color(0.212f, 0.227f, 0.259f) : new Color(0.35f, 0.38f, 0.45f);

            var sun = new GameObject("Directional Light").AddComponent<Light>();
            sun.type = LightType.Directional;
            sun.shadows = LightShadows.Soft;
            sun.intensity = dungeon ? 0.83f : 1.3f;
            if (dungeon)
            {
                sun.color = new Color(0.137f, 0.09f, 1f);
                sun.bounceIntensity = 5.86f;
            }
            sun.transform.rotation = Quaternion.Euler(50f, -30f, 0f);
            SanctuaryLighting.ConfigureScene(sun);

            // Con el dungeon el jugador arranca arriba del santuario: la cámara mantiene el mismo encuadre relativo.
            var spawn = dungeon ? DungeonArenaBuilder.PlayerSpawn : new Vector3(0f, 0.1f, 0f);

            var cameraObject = new GameObject("Main Camera") { tag = "MainCamera" };
            var camera = cameraObject.AddComponent<Camera>();
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = new Color(0.1f, 0.12f, 0.16f);
            camera.farClipPlane = LevelRenderOptimizer.CameraFarClip;
            cameraObject.AddComponent<AudioListener>();
            cameraObject.transform.SetPositionAndRotation(spawn + new Vector3(0f, 17.9f, -13f), Quaternion.Euler(55f, 0f, 0f));

            var flickerLights = BuildArena(config.waves.arenaHalfExtents);
            var player = BuildPlayer(spawn);
            var ui = UiSkinBuilder.Create();

            var bootstrap = new GameObject("Bootstrap").AddComponent<Bootstrap.Bootstrap>();
            var serialized = new SerializedObject(bootstrap);
            serialized.FindProperty("references.config").objectReferenceValue = config;
            serialized.FindProperty("references.player").objectReferenceValue = player;
            serialized.FindProperty("references.camera").objectReferenceValue = camera;
            serialized.FindProperty("references.ui").objectReferenceValue = ui;
            serialized.FindProperty("references.level").objectReferenceValue = level;
            DungeonArenaBuilder.AssignLights(serialized.FindProperty("references.flickerLights"), flickerLights);
            serialized.ApplyModifiedPropertiesWithoutUndo();

            EditorSceneManager.SaveScene(scene, ScenePath);
            // Game.unity va primera; se conservan las otras escenas (por ejemplo los niveles hechos a mano).
            LevelGameplaySetup.AddToBuildSettings(ScenePath, true);
        }

        /// <summary>Arma el mapa y devuelve las luces que parpadean (vacío en el mapa de primitivas).</summary>
        private static Light[] BuildArena(Vector2 halfExtents)
        {
            // Con el Fantastic Dungeon Pack importado se arma el Santuario con sus modelos.
            if (DungeonArenaBuilder.IsAvailable)
                return DungeonArenaBuilder.CollectFlickerLights(DungeonArenaBuilder.Build(halfExtents));

            var parent = new GameObject("Arena").transform;
            var ground = GetMaterial("Ground", new Color(0.32f, 0.42f, 0.3f), false);
            var stone = GetMaterial("Stone", new Color(0.5f, 0.5f, 0.55f), false);
            var size = new Vector3(halfExtents.x * 2f + 4f, 1f, halfExtents.y * 2f + 4f);

            Block("Ground", parent, ground, new Vector3(0f, -0.5f, 0f), size, Quaternion.identity);

            const float wallHeight = 3f;
            Block("Wall_N", parent, stone, new Vector3(0f, wallHeight * 0.5f, size.z * 0.5f), new Vector3(size.x, wallHeight, 1f), Quaternion.identity);
            Block("Wall_S", parent, stone, new Vector3(0f, wallHeight * 0.5f, -size.z * 0.5f), new Vector3(size.x, wallHeight, 1f), Quaternion.identity);
            Block("Wall_E", parent, stone, new Vector3(size.x * 0.5f, wallHeight * 0.5f, 0f), new Vector3(1f, wallHeight, size.z), Quaternion.identity);
            Block("Wall_W", parent, stone, new Vector3(-size.x * 0.5f, wallHeight * 0.5f, 0f), new Vector3(1f, wallHeight, size.z), Quaternion.identity);

            // Plataformas con rampas: dan variaciones de altura al mapa.
            var platforms = new[]
            {
                new Vector3(-18f, 0f, 14f), new Vector3(18f, 0f, 16f), new Vector3(-16f, 0f, -18f),
                new Vector3(20f, 0f, -14f), new Vector3(0f, 0f, 24f)
            };
            for (var i = 0; i < platforms.Length; i++)
            {
                var height = 1f + (i % 3) * 0.6f;
                var center = platforms[i];
                Block($"Platform_{i}", parent, stone, center + Vector3.up * (height * 0.5f), new Vector3(8f, height, 8f), Quaternion.identity);
                var rampLength = height * 3f;
                var angle = Mathf.Atan2(height, rampLength) * Mathf.Rad2Deg;
                Block($"Ramp_{i}", parent, stone,
                    center + new Vector3(0f, height * 0.5f - 0.25f, -4f - rampLength * 0.5f + 0.3f),
                    new Vector3(4f, 0.5f, Mathf.Sqrt(rampLength * rampLength + height * height)),
                    Quaternion.Euler(-angle, 0f, 0f));
            }

            return new Light[0];
        }

        /// <summary>Crea el jugador en la escena activa. También lo usa <see cref="LevelGameplaySetup"/> para los niveles hechos a mano.</summary>
        internal static CharacterController BuildPlayer(Vector3 spawn)
        {
            var player = new GameObject("Player") { layer = IgnoreRaycastLayer };
            player.transform.position = spawn;
            var controller = player.AddComponent<CharacterController>();
            controller.center = new Vector3(0f, 1f, 0f);
            controller.height = 2f;
            controller.radius = 0.5f;

            var body = GameObject.CreatePrimitive(PrimitiveType.Capsule);
            body.name = "Body";
            body.layer = IgnoreRaycastLayer;
            body.transform.SetParent(player.transform, false);
            body.transform.localPosition = new Vector3(0f, 1f, 0f);
            Object.DestroyImmediate(body.GetComponent<Collider>());
            body.GetComponent<Renderer>().sharedMaterial = GetMaterial("Player", new Color(0.2f, 0.45f, 0.95f), false);

            var visor = GameObject.CreatePrimitive(PrimitiveType.Cube);
            visor.name = "Visor";
            visor.layer = IgnoreRaycastLayer;
            visor.transform.SetParent(body.transform, false);
            visor.transform.localPosition = new Vector3(0f, 0.4f, 0.4f);
            visor.transform.localScale = new Vector3(0.7f, 0.2f, 0.3f);
            Object.DestroyImmediate(visor.GetComponent<Collider>());
            visor.GetComponent<Renderer>().sharedMaterial = GetMaterial("Eyes", Color.black, false);

            // El caballero animado reemplaza la cápsula cuando sus modelos están en el proyecto.
            if (CharacterModelsSetup.IsAvailable)
                CharacterModelsSetup.ReplacePlayerBody(player.transform);
            return controller;
        }

        private static void Block(string name, Transform parent, Material material, Vector3 position, Vector3 scale, Quaternion rotation)
        {
            var block = GameObject.CreatePrimitive(PrimitiveType.Cube);
            block.name = name;
            block.transform.SetParent(parent, false);
            block.transform.SetPositionAndRotation(position, rotation);
            block.transform.localScale = scale;
            block.GetComponent<Renderer>().sharedMaterial = material;
        }
    }
}
