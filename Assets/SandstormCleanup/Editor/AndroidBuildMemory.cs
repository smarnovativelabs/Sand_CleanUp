#if UNITY_ANDROID
using UnityEditor;
using UnityEditor.Android;
using UnityEngine;

namespace SandstormCleanup.EditorTools
{
    internal sealed class AndroidBuildMemory : IPostGenerateGradleAndroidProject
    {
        public int callbackOrder => int.MaxValue;

        public void OnPostGenerateGradleAndroidProject(string path)
        {
            if (EditorUserBuildSettings.exportAsGoogleAndroidProject)
                return;

            // Imports are done. Return idle workers' memory to the OS before Gradle
            // starts, then let Unity start workers on demand for future imports.
            int desired = AssetDatabase.DesiredWorkerCount;
            try
            {
                AssetDatabase.DesiredWorkerCount = 0;
                AssetDatabase.ForceToDesiredWorkerCount();
            }
            finally
            {
                AssetDatabase.DesiredWorkerCount = desired;
            }

            Debug.Log("[AndroidBuildMemory] Released idle import workers before Gradle.");
        }
    }
}
#endif
