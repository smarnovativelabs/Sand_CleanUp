using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

/// <summary>
/// Fixes URP serialization mismatch crash on Android.
/// Error: "A scripted object has a different serialization layout when loading"
/// Root cause: URP assets were not reserialized after Unity 6000.3.18f1 upgrade.
/// Fix: Force reimport + mark dirty + save all URP assets so they get proper byte layout.
/// </summary>
namespace CrimeCity.Editor
{
    public static class URPSerializationFixer
    {
        [MenuItem("Tools/Crime World/Rendering/Fix URP Serialization Crash")]
        public static void FixURPSerializationCrash()
        {
            Debug.Log("[URPFix] ========== Starting URP Serialization Fix ==========");

            int fixedCount = 0;

            // Step 1: Force reimport all settings folders
            string[] foldersToReimport = new[]
            {
                "Assets/Settings",
                "Assets/Art/Env 2/Optimization_Settings",
                "Assets/UnityTechnologies/ParticlePack/Settings",
                "Assets/UnityTechnologies/ParticlePack"
            };

            foreach (var folder in foldersToReimport)
            {
                if (AssetDatabase.IsValidFolder(folder))
                {
                    AssetDatabase.ImportAsset(folder,
                        ImportAssetOptions.ImportRecursive | ImportAssetOptions.ForceUpdate);
                    Debug.Log("[URPFix] Reimported: " + folder);
                }
            }

            // Step 2: Find and mark all URP Pipeline Assets dirty
            string[] pipelineGuids = AssetDatabase.FindAssets("t:UniversalRenderPipelineAsset");
            Debug.Log("[URPFix] Found " + pipelineGuids.Length + " UniversalRenderPipelineAsset(s)");

            foreach (var guid in pipelineGuids)
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                var asset = AssetDatabase.LoadAssetAtPath<UniversalRenderPipelineAsset>(path);
                if (asset != null)
                {
                    EditorUtility.SetDirty(asset);
                    fixedCount++;
                    Debug.Log("[URPFix] Fixed RPAsset: " + path);
                }
            }

            // Step 3: Find and mark all UniversalRendererData dirty
            string[] rendererGuids = AssetDatabase.FindAssets("t:UniversalRendererData");
            Debug.Log("[URPFix] Found " + rendererGuids.Length + " UniversalRendererData(s)");

            foreach (var guid in rendererGuids)
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                var asset = AssetDatabase.LoadAssetAtPath<UniversalRendererData>(path);
                if (asset != null)
                {
                    EditorUtility.SetDirty(asset);
                    fixedCount++;
                    Debug.Log("[URPFix] Fixed RendererData: " + path);
                }
            }

            // Step 4: Save everything
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh(ImportAssetOptions.ForceUpdate);

            Debug.Log("[URPFix] ========== DONE! Fixed " + fixedCount + " assets ==========");
            Debug.Log("[URPFix] Now rebuild the Android APK: File > Build Settings > Build");

            EditorUtility.DisplayDialog(
                "URP Fix Complete",
                $"Fixed {fixedCount} URP assets!\n\nNow rebuild the APK:\nFile > Build Settings > Build\n\nor use: Tools > Crime World > Build Android APK",
                "OK"
            );
        }

        [MenuItem("Tools/Crime World/Rendering/Build Android APK (After Fix)")]
        public static void BuildAndroidAPK()
        {
            // First fix the serialization
            FixURPSerializationCrash();

            // Then build
            var buildOptions = new BuildPlayerOptions
            {
                scenes = EditorBuildSettingsScene.GetActiveSceneList(EditorBuildSettings.scenes),
                locationPathName = "Builds/Android/CrimeCity-URPFixed.apk",
                target = BuildTarget.Android,
                options = BuildOptions.None
            };

            Debug.Log("[URPFix] Starting Android Build...");
            var report = BuildPipeline.BuildPlayer(buildOptions);
            Debug.Log("[URPFix] Build result: " + report.summary.result);
        }
    }
}
