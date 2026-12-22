using UnityEngine;
using UnityEditor;
using System.Linq;
using SandstormCleanup;

[CustomEditor(typeof(OutpostCampaign))]
public sealed class OutpostCampaignEditor : Editor
{
    [MenuItem("Tools/Sand Miner/Select mission system")]
    static void Locate()
    {
        var system=Object.FindFirstObjectByType<OutpostCampaign>();
        if(system)Selection.activeGameObject=system.gameObject;
        else Debug.LogWarning("Open Sand_Miner to inspect the campaign.");
    }
    [MenuItem("Tools/Sand Miner/Validate mission system")]
    static void Validate()
    {
        var c=Object.FindFirstObjectByType<OutpostCampaign>();
        var save=Object.FindFirstObjectByType<SaveSystem>();
        if(!c || !save || save.campaign!=c || c.jobs.Length!=25 || c.jobs.Any(j=>!j))
            throw new System.InvalidOperationException("Expected a linked campaign with 25 sites in Sand_Miner.");
        var ids=new System.Collections.Generic.HashSet<string>();
        foreach(var j in c.jobs)
        {
            if(string.IsNullOrEmpty(j.key) || !j.miniature || j.requires.Any(r=>!r || !ids.Contains(r.key))
                || !ids.Add(j.key) || j.zones.Any(z=>!z.centre || string.IsNullOrWhiteSpace(z.action))
                || (j.rule!=ContractSite.Rule.Sale && j.zones.Length==0))
                throw new System.InvalidOperationException("Check ID, mesh, anchors and preceding dependencies on "+j.name);
        }
        if(c.jobs.Sum(j=>j.reward)!=1630000)Debug.LogWarning("Contract total differs from the design plan.",c);
        Debug.Log($"Validated {ids.Count} contracts, {c.jobs.Sum(j=>j.zones.Length)} anchors and {c.jobs.Sum(j=>j.reward):N0} coins.",c);
    }
    int index;
    static void Show(GameObject go,bool visible)
    {
        if(!go || go.activeSelf==visible)return;
        Undo.RecordObject(go,"Preview missions");go.SetActive(visible);
    }
    static void Frame(Transform t,float size)
    {
        if(SceneView.lastActiveSceneView)SceneView.lastActiveSceneView.Frame(new Bounds(t.position,Vector3.one*size),true);
    }
    public override void OnInspectorGUI()
    {
        var c=(OutpostCampaign)target;
        if(c.jobs==null || c.jobs.Any(x=>!x) || c.jobs.Length==0){DrawDefaultInspector();return;}
        EditorGUILayout.LabelField($"{c.jobs.Length} contracts   /   {c.jobs.Sum(j=>j.reward):N0} coins",EditorStyles.boldLabel);
        if(Application.isPlaying)EditorGUILayout.LabelField(c.Active?c.Active.title:"No pin");
        else
        {
            index=EditorGUILayout.Popup("Preview",Mathf.Clamp(index,0,c.jobs.Length-1),c.jobs.Select(j=>j.Code+"   "+j.title).ToArray());
            var job=c.jobs[index];
            EditorGUILayout.HelpBox(job.objective+"\n"+job.story,MessageType.Info);
            if(GUILayout.Button("Edit contract and gates"))Selection.activeGameObject=job.gameObject;
            foreach(var zone in job.zones)if(zone.centre && GUILayout.Button("Frame • "+zone.action))Frame(zone.centre,6);
            var t=Object.FindFirstObjectByType<OutpostTutorial>();
            if(t)
            {
                var so=new SerializedObject(t);
                void Toggle(string id,bool active)=>Show(((Transform)so.FindProperty(id).objectReferenceValue).gameObject,active);
                if(GUILayout.Button("Preview on Outpost table"))
                {
                    Toggle("world",true);Toggle("exhibits",true);Toggle("ramp",false);Toggle("route",false);
                    Show(c.city.gameObject,false);Show(c.focus.gameObject,true);
                    Undo.RecordObjects(new Object[]{c.focus,c.focus.transform,c.indicator},"Preview site");
                    c.focus.sharedMesh=job.miniature;
                    c.focus.transform.localRotation=Quaternion.identity;
                    c.focus.transform.localPosition=Vector3.up*OutpostCampaign.SiteHeight;
                    c.indicator.localPosition=job.highlight;
                    Frame(c.focus.transform,2.3f);
                }
                if(GUILayout.Button("Preview mission browser"))
                {
                    Toggle("panel",true);
                    foreach(var key in new[]{"equipment","artifacts","collectables","detail","map"})Toggle(key,false);
                    Show(c.board,true);
                    Show(c.mode.transform.parent.gameObject,false);
                    var group=(RectTransform)c.pin.transform.parent;
                    Undo.RecordObject(group,"Center mission board");
                    group.anchorMin=group.anchorMax=new Vector2(.5f,.5f);
                    group.anchoredPosition=Vector2.zero;
                    group.localScale=Vector3.one;
                    var action=c.pin.GetComponentInChildren<TMPro.TMP_Text>(true);
                    var close=c.close.GetComponentInChildren<TMPro.TMP_Text>(true);
                    Undo.RecordObjects(new Object[]{action,close,c.title,c.brief,c.status,c.chapter},"Mission card");
                    action.text="Current "+job.Code;
                    close.text="Close";
                    c.title.text=job.Code+"   /   "+job.title;c.brief.text=job.objective;
                    c.chapter.text=c.chapters[job.Chapter];c.status.text=$"{job.reward:N0} coins";
                    var list=c.jobs.Where(x=>x.Chapter==job.Chapter).ToArray();
                    for(int k=0;k<c.cards.Length;k++)
                    {
                        Show(c.cards[k].gameObject,k<list.Length);
                        if(k>=list.Length)continue;
                        var label=c.cards[k].GetComponentInChildren<TMPro.TMP_Text>(true);
                        Undo.RecordObject(label,"Mission label");label.text=list[k].Code;
                    }
                }
                if(job.presentation && GUILayout.Button("Edit cleaning area and dialogue"))
                    Selection.activeGameObject=job.gameObject;
                if(GUILayout.Button("Return to city preview"))
                {
                    Toggle("panel",false);Show(c.board,false);Show(c.focus.gameObject,false);Show(c.city.gameObject,true);
                }
            }
        }
        DrawDefaultInspector();
    }
}
