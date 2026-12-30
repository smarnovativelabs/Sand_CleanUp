// Temporary batch-mode build entry for on-device testing. Safe to delete.
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace SandstormCleanup.EditorTools
{
    public static class DeviceTestBuild
    {
        public static void BuildAndroidTest() => BuildAndroidTest(false);

        public static void BuildAndroidTest(bool development)
        {
            string root = Path.GetFullPath(Path.Combine(Application.dataPath, ".."));
            string outDir = Path.Combine(root, "Builds", "DeviceTest");
            Directory.CreateDirectory(outDir);
            string status = Path.Combine(outDir, "build_status.txt");
            File.WriteAllText(status, "RUNNING " + System.DateTime.Now + "\n");

            bool oldKeystore = PlayerSettings.Android.useCustomKeystore;
            bool oldAab = EditorUserBuildSettings.buildAppBundle;
            bool oldTiming = PlayerSettings.enableFrameTimingStats;
            int exitCode = 1;
            try
            {
                // Debug signing: the release keystore passwords are not stored in the project.
                PlayerSettings.Android.useCustomKeystore = false;
                EditorUserBuildSettings.buildAppBundle = false;
                // GPU frame times for DevGfxToggle measurements (test builds only; restored below).
                PlayerSettings.enableFrameTimingStats = development;

                var scenes = EditorBuildSettings.scenes.Where(s => s.enabled).Select(s => s.path).ToArray();
                var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
                {
                    scenes = scenes,
                    locationPathName = Path.Combine(outDir, "SandstormCleanup_test.apk"),
                    target = BuildTarget.Android,
                    targetGroup = BuildTargetGroup.Android,
                    extraScriptingDefines = development ? new[] { "SAND_DEVICE_TESTS" } : System.Array.Empty<string>(),
                    options = development ? BuildOptions.Development : BuildOptions.None
                });
                var s = report.summary;
                string text = "DONE " + s.result + " time=" + s.totalTime + " size=" + s.totalSize +
                              " errors=" + s.totalErrors + " warnings=" + s.totalWarnings +
                              "\nscenes=" + string.Join(";", scenes) + "\n";
                foreach (var step in report.steps)
                    foreach (var m in step.messages)
                        if (m.type == LogType.Error || m.type == LogType.Exception)
                            text += "ERR [" + step.name + "] " + m.content + "\n";
                File.WriteAllText(status, text);
                exitCode = s.result == BuildResult.Succeeded ? 0 : 1;
            }
            catch (System.Exception e)
            {
                File.WriteAllText(status, "EXCEPTION " + e + "\n");
            }
            finally
            {
                PlayerSettings.Android.useCustomKeystore = oldKeystore;
                EditorUserBuildSettings.buildAppBundle = oldAab;
                PlayerSettings.enableFrameTimingStats = oldTiming;
                AssetDatabase.SaveAssets();
                File.AppendAllText(status, "RESTORED keystore=" + oldKeystore + "\n");
            }
            if (Application.isBatchMode) EditorApplication.Exit(exitCode);
        }
    }
}
