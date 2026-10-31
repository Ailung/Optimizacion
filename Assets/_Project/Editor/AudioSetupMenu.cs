using Opti.Game.Config;
using UnityEditor;
using UnityEngine;

namespace Opti.Editor
{
    /// <summary>
    /// Menú "Opti > Audio > Agregar sonidos de prueba": crea solo el audio (clips sintetizados, SoundCues y AudioConfig)
    /// y lo asigna al GameConfig del proyecto. No toca la escena ni la carpeta Generated, así sirve para la escena actual.
    /// Los assets quedan en Assets/_Project/Audio/Placeholder, fuera de lo que borra "Crear escena de prueba".
    /// </summary>
    internal static class AudioSetupMenu
    {
        private const string MenuPath = "Opti/Audio/Agregar sonidos de prueba";
        private const string Root = "Assets/_Project/Audio/Placeholder";
        private const string ClipsPath = Root + "/Clips";
        private const string ConfigPath = Root + "/Config";

        [MenuItem(MenuPath)]
        public static void AddPlaceholderAudio()
        {
            var gameConfig = FindGameConfig();
            if (gameConfig == null)
            {
                EditorUtility.DisplayDialog("Opti",
                    "No pude elegir un GameConfig (no hay ninguno o hay varios). Seleccioná en la ventana Project el que usa tu escena y volvé a correr este menú.",
                    "OK");
                return;
            }

            if (AssetDatabase.IsValidFolder(Root) &&
                !EditorUtility.DisplayDialog("Opti", $"Ya existe {Root}. Se va a regenerar y se pierden los cambios hechos en esa carpeta.", "Regenerar", "Cancelar"))
                return;

            AssetDatabase.DeleteAsset(Root);
            EditorFolders.Ensure(ClipsPath);
            EditorFolders.Ensure(ConfigPath);

            var audio = PlaceholderAudioBuilder.Create(ClipsPath, ConfigPath);
            gameConfig.audio = audio;
            EditorUtility.SetDirty(gameConfig);
            AssetDatabase.SaveAssets();

            // Deja seleccionado el AudioConfig para que se vea directamente en el Inspector.
            Selection.activeObject = audio;
            EditorGUIUtility.PingObject(audio);
            Debug.Log($"[Opti] Audio de prueba creado en {Root} y asignado a {AssetDatabase.GetAssetPath(gameConfig)}.");
        }

        /// <summary>Durante Play Mode el menú aparece deshabilitado: crear assets en ese momento no es seguro.</summary>
        [MenuItem(MenuPath, true)]
        private static bool CanAddPlaceholderAudio() => !EditorApplication.isPlayingOrWillChangePlaymode;

        /// <summary>El GameConfig seleccionado en Project o, si no hay ninguno seleccionado, el único del proyecto.</summary>
        private static GameConfig FindGameConfig()
        {
            if (Selection.activeObject is GameConfig selected)
                return selected;

            var guids = AssetDatabase.FindAssets("t:" + nameof(GameConfig));
            return guids.Length == 1
                ? AssetDatabase.LoadAssetAtPath<GameConfig>(AssetDatabase.GUIDToAssetPath(guids[0]))
                : null;
        }
    }
}
