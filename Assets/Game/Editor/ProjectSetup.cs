using System.Text;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering.Universal;

namespace EndlessCrowd.EditorTools
{
    /// <summary>
    /// Player, render pipeline and texture settings for a portrait mobile game. Safe to run again.
    /// The content itself (materials, prefabs, scene) is authored by <see cref="GameContentBuilder"/>.
    /// </summary>
    public static class ProjectSetup
    {
        [MenuItem("EndlessCrowd/Apply Mobile Project Settings")]
        public static void RunFromMenu()
        {
            var log = new StringBuilder();
            ApplyProjectSettings(log);
            Debug.Log(log.ToString());
        }

        public static void ApplyProjectSettings(StringBuilder log)
        {
            // Portrait only
            PlayerSettings.defaultInterfaceOrientation = UIOrientation.Portrait;
            PlayerSettings.allowedAutorotateToPortrait = true;
            PlayerSettings.allowedAutorotateToPortraitUpsideDown = false;
            PlayerSettings.allowedAutorotateToLandscapeLeft = false;
            PlayerSettings.allowedAutorotateToLandscapeRight = false;

            // Memory and frame-time smoothness
            PlayerSettings.gcIncremental = true;          // spreads GC work across frames
            PlayerSettings.bakeCollisionMeshes = true;    // cook MeshColliders at build time, not on load
            PlayerSettings.stripUnusedMeshComponents = true;
            log.AppendLine("Player: portrait, incremental GC, prebaked collision meshes, unused mesh channels stripped");

            foreach (var guid in AssetDatabase.FindAssets("t:UniversalRenderPipelineAsset"))
            {
                var path = AssetDatabase.GUIDToAssetPath(guid);
                var asset = AssetDatabase.LoadAssetAtPath<UniversalRenderPipelineAsset>(path);
                if (!asset) continue;
                bool mobile = path.Contains("Mobile");
                // Long soft shadows from the low sun; mobile keeps one cascade over a shorter range.
                asset.shadowDistance = mobile ? 70f : 90f;
                asset.shadowCascadeCount = mobile ? 1 : 2;
                asset.msaaSampleCount = 4; // cheap on tile-based mobile GPUs, keeps low-poly edges clean
                var so = new SerializedObject(asset);
                SetInt(so, "m_MainLightShadowmapResolution", mobile ? 1024 : 2048);
                SetBool(so, "m_SoftShadowsSupported", true);
                SetBool(so, "m_MainLightShadowsSupported", true);
                if (mobile)
                {
                    SetInt(so, "m_SoftShadowQuality", 1);              // low: fewest shadow taps
                    SetInt(so, "m_AdditionalLightsRenderingMode", 0);  // the scene has one directional light
                    SetBool(so, "m_AdditionalLightShadowsSupported", false);
                    SetBool(so, "m_RequireDepthTexture", false);
                    SetBool(so, "m_RequireOpaqueTexture", false);
                    SetBool(so, "m_SupportsHDR", true);                // bloom on the coin's HDR emission
                    SetInt(so, "m_HDRColorBufferPrecision", 0);        // 32-bit HDR buffer
                }
                so.ApplyModifiedPropertiesWithoutUndo();
                EditorUtility.SetDirty(asset);
                log.AppendLine("URP asset tuned: " + path);
            }

            const string grass = "Assets/Game/Art/Textures/MeadowGrass.png";
            if (AssetImporter.GetAtPath(grass) is TextureImporter grassImporter)
            {
                grassImporter.mipmapEnabled = true;
                grassImporter.isReadable = false;
                grassImporter.SetPlatformTextureSettings(new TextureImporterPlatformSettings
                {
                    name = "Android", overridden = true, maxTextureSize = 1024, format = TextureImporterFormat.ASTC_6x6,
                });
                grassImporter.SaveAndReimport();
                log.AppendLine("MeadowGrass: mipmaps, Android ASTC 6x6 at 1024");
            }
        }

        static void SetInt(SerializedObject so, string prop, int value)
        {
            var p = so.FindProperty(prop);
            if (p != null) p.intValue = value;
        }

        static void SetBool(SerializedObject so, string prop, bool value)
        {
            var p = so.FindProperty(prop);
            if (p != null) p.boolValue = value;
        }
    }
}
