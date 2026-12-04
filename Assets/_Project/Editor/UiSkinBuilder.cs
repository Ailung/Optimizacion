using System.Collections.Generic;
using Opti.Game.Config;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEditor.U2D;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TextCore.LowLevel;
using UnityEngine.U2D;

namespace Opti.Editor
{
    /// <summary>
    /// Menú "Opti &gt; UI &gt; Generar skin de UI": prepara los assets de la UI estilo "Pergamino de guerra"
    /// y los asigna al Bootstrap de la escena abierta.
    /// <list type="bullet">
    /// <item>Configura los PNG de <c>UI/Sprites</c> como sprites (con bordes 9-slice donde corresponde).</item>
    /// <item>Crea el SpriteAtlas que los empaqueta en una sola textura.</item>
    /// <item>Crea las fuentes TextMeshPro (SDF) con los caracteres del español precargados y atlas estático.</item>
    /// <item>Crea el <see cref="UiSkin"/> que usa <c>GameUiPresenter</c> para armar la UI por código.</item>
    /// </list>
    /// Todo queda en <c>Assets/_Project/UI/Skin</c>, fuera de <c>Generated/</c>.
    /// </summary>
    internal static class UiSkinBuilder
    {
        private const string MenuPath = "Opti/UI/Generar skin de UI";
        private const string SpritesPath = "Assets/_Project/UI/Sprites";
        private const string FontsPath = "Assets/_Project/UI/Fonts";
        private const string SkinPath = "Assets/_Project/UI/Skin";
        private const string AtlasPath = SkinPath + "/UiAtlas.spriteatlasv2";
        private const string SkinAssetPath = SkinPath + "/UiSkin.asset";

        private static readonly Vector2 LegacyReferenceResolution = new Vector2(1280f, 720f);

        /// <summary>Caracteres que se hornean en las fuentes: ASCII + acentos y signos del español.</summary>
        private const string ExtraCharacters = "áéíóúÁÉÍÓÚñÑüÜ¡¿·«»–—…ºª";

        /// <summary>Bordes 9-slice en píxeles (izquierda, abajo, derecha, arriba). El resto de los sprites es Simple.</summary>
        private static readonly Dictionary<string, Vector4> Borders = new Dictionary<string, Vector4>
        {
            { "Parchment", new Vector4(28f, 28f, 28f, 28f) },
            { "Banner", new Vector4(40f, 30f, 40f, 30f) },
            { "InkFrame", new Vector4(4f, 4f, 4f, 4f) },
            { "WaxButton", new Vector4(32f, 0f, 32f, 0f) }
        };

        [MenuItem(MenuPath)]
        public static void CreateAndAssign()
        {
            if (!EnsureTextMeshProEssentials())
                return;
            var skin = Create();
            AssignToOpenScene(skin);
            Selection.activeObject = skin;
            EditorGUIUtility.PingObject(skin);
        }

        [MenuItem(MenuPath, true)]
        private static bool CanCreate() => !EditorApplication.isPlayingOrWillChangePlaymode;

        /// <summary>
        /// TextMeshPro necesita sus "Essential Resources" (settings y shaders SDF) importados en el proyecto.
        /// Si faltan, se avisa: el import lo hace Unity desde su menú y tarda unos segundos.
        /// </summary>
        public static bool EnsureTextMeshProEssentials()
        {
            if (Resources.Load<TMP_Settings>("TMP Settings") != null)
                return true;
            EditorUtility.DisplayDialog("Opti",
                "Falta importar los recursos de TextMeshPro.\n\nAndá a Window > TextMeshPro > Import TMP Essential Resources, " +
                "esperá a que termine y volvé a correr este menú.", "OK");
            return false;
        }

        /// <summary>Genera (o regenera) todos los assets de la UI y devuelve el skin.</summary>
        public static UiSkin Create()
        {
            EditorFolders.Ensure(SkinPath);
            var sprites = ImportSprites();
            CreateAtlas();
            var titleFont = CreateFont($"{FontsPath}/IMFellEnglishSC-Regular.ttf", $"{SkinPath}/IMFellEnglishSC SDF.asset");
            var bodyFont = CreateFont($"{FontsPath}/CrimsonPro-Regular.ttf", $"{SkinPath}/CrimsonPro SDF.asset");

            // Se reutiliza el asset si ya existe, así las escenas que lo referencian no pierden la referencia.
            var skin = AssetDatabase.LoadAssetAtPath<UiSkin>(SkinAssetPath);
            var isNew = skin == null;
            if (isNew)
                skin = ScriptableObject.CreateInstance<UiSkin>();
            skin.sprites = sprites;
            skin.titleFont = titleFont;
            skin.bodyFont = bodyFont;
            // Los skins creados antes de achicar la UI guardaron 1280x720: se pasan a la escala nueva.
            if (skin.referenceResolution == LegacyReferenceResolution)
                skin.referenceResolution = new Vector2(1600f, 900f);
            AssignMaps(skin, sprites);
            if (isNew)
                AssetDatabase.CreateAsset(skin, SkinAssetPath);
            EditorUtility.SetDirty(skin);
            AssetDatabase.SaveAssets();
            Debug.Log($"[Opti] Skin de UI generado en {SkinPath} ({sprites.Length} sprites en un atlas).");
            return skin;
        }

        /// <summary>
        /// Mapas del menú principal: si el skin no tiene, se cargan los dos del juego. El plano de cada uno es el sprite
        /// "Map_&lt;escena&gt;" de UI/Sprites (entra en el mismo atlas que el resto de la UI).
        /// </summary>
        private static void AssignMaps(UiSkin skin, Sprite[] sprites)
        {
            if (skin.maps == null || skin.maps.Length == 0)
            {
                skin.maps = new[]
                {
                    new MapEntry { displayName = "El Santuario", sceneName = "Game",
                        description = "Plataforma central con braseros y un anillo de barandas que frena a la horda." },
                    new MapEntry { displayName = "Las Catacumbas", sceneName = "Game_2",
                        description = "Dos fosos con escaleras y candelabros: la horda llega por varios frentes." }
                };
            }

            foreach (var map in skin.maps)
            {
                if (map == null || map.preview != null)
                    continue;
                foreach (var sprite in sprites)
                    if (sprite.name == "Map_" + map.sceneName)
                        map.preview = sprite;
            }
        }

        private static Sprite[] ImportSprites()
        {
            var guids = AssetDatabase.FindAssets("t:Texture2D", new[] { SpritesPath });
            var sprites = new List<Sprite>(guids.Length);
            foreach (var guid in guids)
            {
                var path = AssetDatabase.GUIDToAssetPath(guid);
                var importer = (TextureImporter)AssetImporter.GetAtPath(path);
                var name = System.IO.Path.GetFileNameWithoutExtension(path);
                importer.textureType = TextureImporterType.Sprite;
                importer.spriteImportMode = SpriteImportMode.Single;
                importer.mipmapEnabled = false;
                importer.alphaIsTransparency = true;
                importer.wrapMode = TextureWrapMode.Clamp;
                importer.filterMode = FilterMode.Bilinear;
                importer.spriteBorder = Borders.TryGetValue(name, out var border) ? border : Vector4.zero;
                importer.SaveAndReimport();

                var sprite = AssetDatabase.LoadAssetAtPath<Sprite>(path);
                if (sprite != null)
                    sprites.Add(sprite);
            }
            return sprites.ToArray();
        }

        /// <summary>
        /// SpriteAtlas (V2) con toda la carpeta de sprites: todas las imágenes de la UI comparten una textura,
        /// así uGUI las agrupa en el mismo batch. El modo V2 se activa para que el atlas también se use en Play Mode.
        /// </summary>
        private static void CreateAtlas()
        {
            EditorSettings.spritePackerMode = SpritePackerMode.SpriteAtlasV2;

            AssetDatabase.DeleteAsset(AtlasPath);
            var atlas = new SpriteAtlasAsset();
            atlas.Add(new Object[] { AssetDatabase.LoadAssetAtPath<DefaultAsset>(SpritesPath) });
            SpriteAtlasAsset.Save(atlas, AtlasPath);
            AssetDatabase.ImportAsset(AtlasPath);

            var importer = (SpriteAtlasImporter)AssetImporter.GetAtPath(AtlasPath);
            importer.includeInBuild = true;
            importer.packingSettings = new SpriteAtlasPackingSettings
            {
                enableRotation = false,
                enableTightPacking = false,
                padding = 4,
                blockOffset = 1
            };
            importer.textureSettings = new SpriteAtlasTextureSettings
            {
                readable = false,
                generateMipMaps = false,
                sRGB = true,
                filterMode = FilterMode.Bilinear
            };
            importer.SaveAndReimport();
            SpriteAtlasUtility.PackAllAtlases(EditorUserBuildSettings.activeBuildTarget);
        }

        /// <summary>
        /// Fuente SDF con los caracteres del juego ya cargados y el atlas en modo estático:
        /// en runtime TextMeshPro nunca agrega glifos ni reescribe la textura de la fuente.
        /// </summary>
        private static TMP_FontAsset CreateFont(string ttfPath, string assetPath)
        {
            var font = AssetDatabase.LoadAssetAtPath<Font>(ttfPath);
            if (font == null)
            {
                Debug.LogWarning($"[Opti] No encontré {ttfPath}: la UI va a usar la fuente por defecto de TextMeshPro.");
                return null;
            }

            var characters = new System.Text.StringBuilder(128);
            for (var c = 32; c < 127; c++)
                characters.Append((char)c);
            characters.Append(ExtraCharacters);

            // 1024x1024 y una sola textura: a 64 pt los ~120 glifos no entran en 512x512 y los últimos en
            // agregarse (los acentos y signos del español) quedaban afuera. Una sola textura = un solo material.
            var asset = TMP_FontAsset.CreateFontAsset(font, 64, 8, GlyphRenderMode.SDFAA, 1024, 1024, AtlasPopulationMode.Dynamic, false);
            asset.name = System.IO.Path.GetFileNameWithoutExtension(assetPath);
            asset.TryAddCharacters(characters.ToString(), out var missing);
            if (!string.IsNullOrEmpty(missing))
                Debug.LogWarning($"[Opti] {font.name}: no se pudieron agregar los caracteres \"{missing}\" " +
                                 "(la fuente no los tiene o no entran en el atlas).");
            asset.atlasPopulationMode = AtlasPopulationMode.Static;

            AssetDatabase.DeleteAsset(assetPath);
            AssetDatabase.CreateAsset(asset, assetPath);
            foreach (var texture in asset.atlasTextures)
            {
                texture.name = asset.name + " Atlas";
                AssetDatabase.AddObjectToAsset(texture, asset);
            }
            asset.material.name = asset.name + " Material";
            AssetDatabase.AddObjectToAsset(asset.material, asset);
            EditorUtility.SetDirty(asset);
            return asset;
        }

        /// <summary>
        /// Asigna el skin al Bootstrap de la escena abierta y borra el objeto de la UI vieja (UI Toolkit), si quedó.
        /// Recorre los objetos raíz de la escena: es una herramienta de editor, no código de runtime.
        /// </summary>
        private static void AssignToOpenScene(UiSkin skin)
        {
            var scene = SceneManager.GetActiveScene();
            Bootstrap.Bootstrap bootstrap = null;
            foreach (var root in scene.GetRootGameObjects())
            {
                if (bootstrap == null)
                    bootstrap = root.GetComponentInChildren<Bootstrap.Bootstrap>(true);
                if (root.GetComponent<UnityEngine.UIElements.UIDocument>() != null)
                    Undo.DestroyObjectImmediate(root);
            }

            if (bootstrap == null)
            {
                Debug.Log("[Opti] La escena abierta no tiene Bootstrap: asigná el UiSkin a mano en references.ui.");
                return;
            }

            var serialized = new SerializedObject(bootstrap);
            serialized.FindProperty("references.ui").objectReferenceValue = skin;
            serialized.ApplyModifiedProperties();
            EditorSceneManager.MarkSceneDirty(scene);
            Debug.Log($"[Opti] UiSkin asignado al Bootstrap de {scene.name}. Guardá la escena.");
        }
    }
}
