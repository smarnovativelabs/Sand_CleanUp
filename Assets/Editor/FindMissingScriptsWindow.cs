using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;

public class FindMissingScriptsWindow : EditorWindow
{
    private List<GameObject> objectsWithMissingScripts = new List<GameObject>();
    private Vector2 scrollPosition;

    [MenuItem("Tools/Find Missing Scripts in Scene")]
    public static void ShowWindow()
    {
        GetWindow<FindMissingScriptsWindow>("Missing Scripts Finder");
    }

    private void OnGUI()
    {
        GUILayout.Label("Find Missing Scripts in Active Scene", EditorStyles.boldLabel);

        if (GUILayout.Button("Search Active Scene", GUILayout.Height(30)))
        {
            FindMissingScripts();
        }

        EditorGUILayout.Space();

        if (objectsWithMissingScripts.Count > 0)
        {
            GUILayout.Label($"Found {objectsWithMissingScripts.Count} GameObject(s) with missing scripts:", EditorStyles.boldLabel);
            
            scrollPosition = EditorGUILayout.BeginScrollView(scrollPosition);
            foreach (GameObject go in objectsWithMissingScripts)
            {
                EditorGUILayout.BeginHorizontal();
                
                // Ping or select object on click
                if (GUILayout.Button(go.name, EditorStyles.label))
                {
                    EditorGUIUtility.PingObject(go);
                    Selection.activeGameObject = go;
                }

                if (GUILayout.Button("Select", GUILayout.Width(60)))
                {
                    Selection.activeGameObject = go;
                }

                EditorGUILayout.EndHorizontal();
            }
            EditorGUILayout.EndScrollView();
        }
        else
        {
            GUILayout.Label("No missing scripts detected in the current scene.", EditorStyles.helpBox);
        }
    }

    private void FindMissingScripts()
    {
        objectsWithMissingScripts.Clear();
        
        // Get all root GameObjects in the active scene
        Scene activeScene = SceneManager.GetActiveScene();
        GameObject[] rootObjects = activeScene.GetRootGameObjects();

        foreach (GameObject root in rootObjects)
        {
            // Include inactive gameobjects and children
            Transform[] allTransforms = root.GetComponentsInChildren<Transform>(true);

            foreach (Transform t in allTransforms)
            {
                Component[] components = t.GetComponents<Component>();

                for (int i = 0; i < components.Length; i++)
                {
                    // A missing script manifests as a null Component entry in Unity
                    if (components[i] == null)
                    {
                        objectsWithMissingScripts.Add(t.gameObject);
                        break; // Stop checking this GameObject once one missing component is found
                    }
                }
            }
        }
    }
}