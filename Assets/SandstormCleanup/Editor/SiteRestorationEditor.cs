using UnityEditor;
using UnityEngine;
using SandstormCleanup;

[CustomEditor(typeof(SiteRestoration))]
public sealed class SiteRestorationEditor : Editor
{
    public override void OnInspectorGUI()
    {
        var job=((SiteRestoration)target).site;
        if(job && job.rule==ContractSite.Rule.Cleanup)
        {
            EditorGUILayout.HelpBox("All terrain and coating samples must be clean. Yellow boxes show the original structures with perimeter. Cyan boxes extend the work area. Edit these on Contract Site.",MessageType.Info);
            if(job.landmarks!=null)foreach(var layer in job.landmarks)
                if(layer && GUILayout.Button("Frame original • "+layer.name) && SceneView.lastActiveSceneView)
                {
                    var bounds=layer.GetComponent<Renderer>().bounds;
                    bounds.Expand(new Vector3(job.perimeter*2,0,job.perimeter*2));
                    SceneView.lastActiveSceneView.Frame(bounds,true);
                }
        }
        DrawDefaultInspector();
    }
}
