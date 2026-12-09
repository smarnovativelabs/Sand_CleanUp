using System.Linq;
using UnityEditor;
using UnityEngine;

public class InvertHierarchyOrder : MonoBehaviour
{
    // % = Ctrl/Cmd, # = Shift, & = Alt, r = key R
    [MenuItem("GameObject/Invert Selection Order &r", false, 0)]
    private static void InvertOrder()
    {
        // Get selected objects and sort them by their current sibling index
        GameObject[] selected = Selection.gameObjects;

        if (selected == null || selected.Length < 2)
        {
            Debug.LogWarning("Please select at least 2 GameObjects to invert order.");
            return;
        }

        // Filter and sort by parent to handle root or child objects cleanly
        var sortedObjects = selected
            .OrderBy(go => go.transform.GetSiblingIndex())
            .ToList();

        // Register undo so you can Ctrl+Z if needed
        Undo.RegisterCompleteObjectUndo(
            sortedObjects.Select(go => go.transform.parent ? (Object)go.transform.parent : go).ToArray(),
            "Invert Hierarchy Order"
        );

        // Store original sibling indices
        int[] indices = sortedObjects.Select(go => go.transform.GetSiblingIndex()).ToArray();

        // Assign indices in reverse order
        for (int i = 0; i < sortedObjects.Count; i++)
        {
            sortedObjects[i].transform.SetSiblingIndex(indices[indices.Length - 1 - i]);
        }
    }

    // Validate menu item (disables option if fewer than 2 items selected)
    [MenuItem("GameObject/Invert Selection Order &r", true)]
    private static bool ValidateInvertOrder()
    {
        return Selection.gameObjects != null && Selection.gameObjects.Length > 1;
    }
}