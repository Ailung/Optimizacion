using UnityEditor;

namespace Opti.Editor
{
    /// <summary>Utilidades de carpetas para las herramientas de editor.</summary>
    internal static class EditorFolders
    {
        /// <summary>Crea la carpeta y las que falten en el camino (por ejemplo "Assets/_Project/Audio/Clips").</summary>
        public static void Ensure(string path)
        {
            if (AssetDatabase.IsValidFolder(path))
                return;
            var slash = path.LastIndexOf('/');
            var parent = path.Substring(0, slash);
            Ensure(parent);
            AssetDatabase.CreateFolder(parent, path.Substring(slash + 1));
        }
    }
}
