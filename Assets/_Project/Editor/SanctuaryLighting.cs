using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;

namespace Opti.Editor
{
    /// <summary>
    /// Iluminación del mapa pensada para que casi todo salga del bake:
    /// sol Mixed en modo Shadowmask (la geometría estática recibe sombras baked y el shadow map en tiempo real solo
    /// dibuja lo que se mueve), GI y AO baked en lightmaps, light probes para iluminar enemigos, jugador y props chicos,
    /// y una sola reflection probe baked. El bake se corre a mano desde "Opti > Mapa > Bakear luces y oclusión".
    /// </summary>
    internal static class SanctuaryLighting
    {
        private const string MenuPath = "Opti/Mapa/Bakear luces y oclusión";
        private const string SettingsPath = "Assets/_Project/Generated/Config/LightingSettings.lighting";
        /// <summary>Separación de la grilla de light probes en el piso.</summary>
        private const float ProbeSpacing = 8f;

        /// <summary>Deja el sol en Mixed y la escena con un LightingSettings de bake barato. No bakea.</summary>
        public static void ConfigureScene(Light sun)
        {
            sun.lightmapBakeType = LightmapBakeType.Mixed;
            sun.shadows = LightShadows.Soft;

            var settings = AssetDatabase.LoadAssetAtPath<LightingSettings>(SettingsPath);
            if (settings == null)
            {
                settings = new LightingSettings { name = "LightingSettings" };
                EditorFolders.Ensure(System.IO.Path.GetDirectoryName(SettingsPath).Replace('\\', '/'));
                AssetDatabase.CreateAsset(settings, SettingsPath);
            }

            settings.bakedGI = true;
            settings.realtimeGI = false;
            settings.mixedBakeMode = MixedLightingMode.Shadowmask;
            settings.lightmapper = LightingSettings.Lightmapper.ProgressiveGPU;
            // 8 texels por metro alcanza con la cámara a ~20 m: más resolución solo agranda los lightmaps en memoria.
            settings.lightmapResolution = 8f;
            settings.lightmapMaxSize = 1024;
            settings.directionalityMode = LightmapsMode.NonDirectional;
            settings.ao = true;
            settings.aoMaxDistance = 1f;
            EditorUtility.SetDirty(settings);
            Lightmapping.lightingSettings = settings;

            // Shadowmask (no Distance Shadowmask): los objetos estáticos no entran al shadow map en tiempo real.
            QualitySettings.shadowmaskMode = ShadowmaskMode.Shadowmask;
        }

        /// <summary>
        /// Light probes en grilla cada 8 m (a la altura de enemigos y jugador), más un anillo cada 4 m alrededor de la
        /// plataforma y sobre ella, donde la luz cambia rápido por los braseros y el borde. Una reflection probe baked
        /// cubre todo el mapa con resolución baja: alcanza para el brillo de los materiales Lit.
        /// </summary>
        public static void AddProbes(Transform parent, Vector2 halfExtents, float sanctuaryHalf, float platformHeight)
        {
            var positions = new List<Vector3>();
            for (var x = -halfExtents.x + ProbeSpacing * 0.5f; x < halfExtents.x; x += ProbeSpacing)
            for (var z = -halfExtents.y + ProbeSpacing * 0.5f; z < halfExtents.y; z += ProbeSpacing)
            {
                if (Mathf.Abs(x) < sanctuaryHalf + 0.5f && Mathf.Abs(z) < sanctuaryHalf + 0.5f)
                    continue; // Adentro de los bloques de la plataforma no sirven.
                positions.Add(new Vector3(x, 0.6f, z));
                positions.Add(new Vector3(x, 2.6f, z));
            }

            // Anillo alrededor de la plataforma (abajo) y sobre ella.
            var ring = sanctuaryHalf + 2f;
            for (var a = -ring; a <= ring + 0.01f; a += 4f)
            {
                AddRingPoint(positions, a, ring);
                AddRingPoint(positions, a, -ring);
                if (Mathf.Abs(a) < ring - 0.01f)
                {
                    AddRingPoint(positions, ring, a);
                    AddRingPoint(positions, -ring, a);
                }
            }

            for (var x = -sanctuaryHalf + 2f; x <= sanctuaryHalf - 2f + 0.01f; x += 4f)
            for (var z = -sanctuaryHalf + 2f; z <= sanctuaryHalf - 2f + 0.01f; z += 4f)
            {
                positions.Add(new Vector3(x, platformHeight + 0.6f, z));
                positions.Add(new Vector3(x, platformHeight + 2.6f, z));
            }

            var probes = new GameObject("LightProbes").AddComponent<LightProbeGroup>();
            probes.transform.SetParent(parent, false);
            probes.probePositions = positions.ToArray();

            var reflection = new GameObject("ReflectionProbe").AddComponent<ReflectionProbe>();
            reflection.transform.SetParent(parent, false);
            reflection.transform.position = new Vector3(0f, 3f, 0f);
            reflection.mode = ReflectionProbeMode.Baked;
            reflection.size = new Vector3(halfExtents.x * 2f + 4f, 10f, halfExtents.y * 2f + 4f);
            reflection.resolution = 128;
            reflection.boxProjection = false;
        }

        private static void AddRingPoint(List<Vector3> positions, float x, float z)
        {
            positions.Add(new Vector3(x, 0.6f, z));
            positions.Add(new Vector3(x, 2.6f, z));
        }

        /// <summary>
        /// Calcula el occlusion culling (sincrónico, unos segundos) y lanza el bake de luces en segundo plano.
        /// La escena tiene que estar guardada: Unity guarda el LightingData y el OcclusionCullingData al lado.
        /// </summary>
        [MenuItem(MenuPath)]
        private static void Bake()
        {
            var scene = EditorSceneManager.GetActiveScene();
            if (string.IsNullOrEmpty(scene.path))
            {
                EditorUtility.DisplayDialog("Opti", "Guardá la escena antes de bakear.", "OK");
                return;
            }
            if (!EditorSceneManager.SaveScene(scene))
                return;

            // Las paredes miden 3,7 m y las columnas ~1 m: oclusores más chicos que 2 m no tapan nada desde arriba.
            StaticOcclusionCulling.smallestOccluder = 2f;
            StaticOcclusionCulling.smallestHole = 0.25f;
            StaticOcclusionCulling.backfaceThreshold = 100f;
            StaticOcclusionCulling.Compute();

            if (!Lightmapping.TryGetLightingSettings(out _))
                Debug.LogWarning("[Opti] La escena no tiene LightingSettings: corré Opti > Mapa > Reconstruir mapa dungeon o la escena de prueba.");
            Lightmapping.BakeAsync();
            Debug.Log("[Opti] Occlusion culling calculado. Bake de luces en curso (barra de progreso abajo a la derecha). Guardá la escena al terminar.");
        }
    }
}
