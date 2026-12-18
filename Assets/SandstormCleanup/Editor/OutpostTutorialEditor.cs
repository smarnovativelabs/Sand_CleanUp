using UnityEditor;
using UnityEngine;
using SandstormCleanup;

[CustomEditor(typeof(OutpostTutorial))]
internal sealed class OutpostTutorialEditor : Editor
{
    static readonly string[] Cards={"equipment","artifacts","collectables","detail","map"};
    static readonly string[] Names={"Equipment","Artifacts","Collectables","Find details","City map"};
    [MenuItem("Tools/Sand Miner/Select Outpost tutorial")]
    static void SelectTutorial()
    {
        var lesson=Object.FindFirstObjectByType<OutpostTutorial>(FindObjectsInactive.Include);
        if(lesson)Selection.activeGameObject=lesson.gameObject;
        else Debug.Log("Open Sand_Miner to edit the Outpost tutorial.");
    }

    Transform Node(string key)=> (serializedObject.FindProperty(key).objectReferenceValue as Component)?.transform;
    void Show(string key,bool visible)
    {
        var go=Node(key).gameObject;
        if(go.activeSelf==visible)return;
        Undo.RecordObject(go,"Preview Outpost tutorial");
        go.SetActive(visible);
    }
    void Frame(string key,float size)
    {
        var view=SceneView.lastActiveSceneView;
        if(view)view.Frame(new Bounds(Node(key).position,Vector3.one*size),false);
    }
    void Card(string key)
    {
        Show("panel",key!=null);
        Show("lessonHud",key==null);
        Show("action",key==null);
        foreach(var id in Cards)Show(id,key==id);
        SceneView.RepaintAll();
    }
    int previewLine,previewItem;
    float scanPosition=.4f,rotation;
    static readonly string[] Shots={"Equipment","Artifacts","Collectables","City map"};
    Texture2D still;
    int activeShot=-1;
    float scrub=1;
    void OnDisable(){if(still)DestroyImmediate(still);}
    void Capture(int index)
    {
        bool equip=index==4;
        var shot=(Transform)serializedObject.FindProperty("shots").GetArrayElementAtIndex(equip?0:index).objectReferenceValue;
        var player=Object.FindFirstObjectByType<SaveSystem>();
        if(!shot || !player || !player.player || !player.player.player.view)return;
        var source=player.player.player.view;
        var temp=new GameObject("Outpost shot preview"){hideFlags=HideFlags.HideAndDontSave};
        var cam=temp.AddComponent<Camera>();
        var rt=RenderTexture.GetTemporary(640,360,24);
        var previous=RenderTexture.active;
        try
        {
            cam.CopyFrom(source);cam.enabled=false;cam.targetTexture=rt;cam.aspect=16f/9;
            var u=serializedObject.FindProperty("blend").animationCurveValue.Evaluate(scrub);
            Vector3 point=shot.position+shot.forward*(index==3?3.2f:3.95f);
            var from=point-shot.forward*2.1f+shot.right*.39f;
            cam.transform.SetPositionAndRotation(Vector3.Lerp(from,shot.position,u),Quaternion.Slerp(Quaternion.LookRotation(point-from),shot.rotation,u));
            var fov=Mathf.Lerp(source.fieldOfView,serializedObject.FindProperty("lens").floatValue,u);
            var matrix=Matrix4x4.Perspective(fov,cam.aspect,cam.nearClipPlane,cam.farClipPlane);
            matrix.m02=.505f*u;
            cam.projectionMatrix=matrix;
            if(equip)
            {
                cam.transform.SetPositionAndRotation(shot.position,shot.rotation);
                cam.ResetProjectionMatrix();
                cam.fieldOfView=source.fieldOfView;
                var visual=player.vacuum.original.visual;
                var model=new GameObject("Draw preview"){hideFlags=HideFlags.HideAndDontSave};
                model.transform.SetParent(cam.transform,false);
                float lift=1-serializedObject.FindProperty("equipLift").animationCurveValue.Evaluate(scrub);
                model.transform.localPosition=visual.localPosition+serializedObject.FindProperty("drawOffset").vector3Value*lift;
                model.transform.localRotation=visual.localRotation*Quaternion.Euler(serializedObject.FindProperty("drawAngle").vector3Value*lift);
                model.transform.localScale=visual.localScale;
                model.AddComponent<MeshFilter>().sharedMesh=visual.GetComponent<MeshFilter>().sharedMesh;
                model.AddComponent<MeshRenderer>().sharedMaterials=visual.GetComponent<MeshRenderer>().sharedMaterials;
            }
            cam.Render();
            RenderTexture.active=rt;
            if(!still)still=new Texture2D(640,360,TextureFormat.RGB24,false){hideFlags=HideFlags.HideAndDontSave};
            still.ReadPixels(new Rect(0,0,640,360),0,0);still.Apply();
            activeShot=index;
        }
        finally
        {
            RenderTexture.active=previous;cam.targetTexture=null;
            RenderTexture.ReleaseTemporary(rt);DestroyImmediate(temp);
        }
    }


    void PreviewShot(int id)
    {
        var shot=(Transform)serializedObject.FindProperty("shots").GetArrayElementAtIndex(id).objectReferenceValue;
        var scene=SceneView.lastActiveSceneView;
        if(scene && shot)
        {
            var lens=serializedObject.FindProperty("lens").floatValue;
            var config=scene.cameraSettings;
            config.fieldOfView=lens;
            scene.cameraSettings=config;
            var aim=shot.rotation;
            float distance=2;
            scene.orthographic=false;
            scene.LookAtDirect(shot.position+aim*Vector3.forward*distance,aim,distance*Mathf.Sin(lens*.5f*Mathf.Deg2Rad));
            scene.Repaint();
        }
        Card(id==3?"map":Cards[id]);
        Capture(id);
    }
    void EffectsInspector()
    {
        if(!Node("speaker"))return;
        EditorGUILayout.Space();
        EditorGUILayout.LabelField("Interaction shots • Scene view",EditorStyles.boldLabel);
        int shot=GUILayout.SelectionGrid(-1,Shots,2);
        if(shot>=0)PreviewShot(shot);
        if(GUILayout.Button("Preview Gun 1 pickup"))Capture(4);
        if(still && activeShot>=0)
        {
            EditorGUILayout.LabelField(activeShot==4?"16:9 preview • gun lift":"16:9 preview • sample approach");
            var r=GUILayoutUtility.GetAspectRect(16f/9);GUI.DrawTexture(r,still,ScaleMode.ScaleToFit);
            EditorGUI.BeginChangeCheck();
            scrub=EditorGUILayout.Slider("Blend",scrub,0,1);
            if(EditorGUI.EndChangeCheck() || GUILayout.Button("Refresh framing"))Capture(activeShot);
        }
        using(new EditorGUILayout.HorizontalScope())
        {
            if(GUILayout.Button("Shot anchors"))Selection.activeTransform=((Transform)serializedObject.FindProperty("shots").GetArrayElementAtIndex(0).objectReferenceValue).parent;
            if(GUILayout.Button("Hide effects"))
            {
                if(still)DestroyImmediate(still);activeShot=-1;
                Show("specimen",false);Show("scanner",false);Show("captions",false);Show("gesture",false);
                Card(null);Show("lessonHud",false);
            }
        }
        EditorGUI.BeginChangeCheck();
        scanPosition=EditorGUILayout.Slider("Projection sweep",scanPosition,0,1);
        if(EditorGUI.EndChangeCheck())
        {
            var scan=Node("scanner");Show("scanner",true);
            Undo.RecordObject(scan,"Preview scan");
            scan.localPosition=Vector3.up*(.025f+.52f*scanPosition);
            Frame("projection",3);
        }
        EditorGUILayout.LabelField("Recovery turntable",EditorStyles.boldLabel);
        var list=serializedObject.FindProperty("items");
        string[] choices=new string[list.arraySize];
        for(int i=0;i<choices.Length;i++)choices[i]=((Transform)list.GetArrayElementAtIndex(i).FindPropertyRelative("field").objectReferenceValue).name;
        EditorGUI.BeginChangeCheck();
        previewItem=EditorGUILayout.Popup("Find",previewItem,choices);
        rotation=EditorGUILayout.Slider("Rotation",rotation,-180,180);
        if(EditorGUI.EndChangeCheck() || GUILayout.Button("Frame model in Scene view"))
        {
            var model=Node("specimen").GetComponent<MeshFilter>();
            var source=(Transform)list.GetArrayElementAtIndex(previewItem).FindPropertyRelative("field").objectReferenceValue;
            Undo.RecordObjects(new Object[]{model,model.transform},"Preview find");
            model.sharedMesh=source.GetComponent<MeshFilter>().sharedMesh;
            model.transform.localRotation=Quaternion.Euler(8,rotation,0);
            Show("specimen",true);Frame("specimen",.92f);
        }
        var cues=serializedObject.FindProperty("radio");
        previewLine=EditorGUILayout.IntSlider("Mara line",previewLine+1,1,cues.arraySize)-1;
        var cue=cues.GetArrayElementAtIndex(previewLine);
        var clip=(AudioClip)cue.FindPropertyRelative("audio").objectReferenceValue;
        EditorGUILayout.PropertyField(cue,true);
        using(new EditorGUILayout.HorizontalScope())
        {
            if(GUILayout.Button("Preview subtitle"))
            {
                Show("captions",true);
                var text=Node("dialogue").GetComponent<TMPro.TMP_Text>();
                Undo.RecordObject(text,"Preview subtitle");
                text.text=cue.FindPropertyRelative("subtitle").stringValue;
            }
            if(clip && GUILayout.Button("Select voice clip")){Selection.activeObject=clip;EditorGUIUtility.PingObject(clip);}
        }
        serializedObject.ApplyModifiedProperties();
    }


    public override void OnInspectorGUI()
    {
        serializedObject.Update();
        if(!Application.isPlaying && serializedObject.FindProperty("world").objectReferenceValue)
        {
            EffectsInspector();
            EditorGUILayout.LabelField("Scene preview",EditorStyles.boldLabel);
            EditorGUILayout.HelpBox("Preview visibility is editable and supports Undo. Play Mode restores the correct state. Select the buried find handles in Scene view to move them.",MessageType.Info);
            using(new EditorGUILayout.HorizontalScope())
            {
                if(GUILayout.Button("City hologram")){Show("city",true);Show("ramp",false);Frame("projection",3);}
                if(GUILayout.Button("A1 hologram")){Show("city",false);Show("ramp",true);Frame("projection",3);}
                if(GUILayout.Button("A1 site"))Frame("emblem",4);
            }
            using(new EditorGUILayout.HorizontalScope())
            {
                if(GUILayout.Button("Guns"))Frame("gunRack",4);
                if(GUILayout.Button("Artifacts"))Frame("archiveRack",4);
                if(GUILayout.Button("Collectables"))Frame("keepsakeRack",4);
            }
            EditorGUILayout.LabelField("Game view",EditorStyles.boldLabel);
            int choice=GUILayout.SelectionGrid(-1,Names,3);
            if(choice>=0)Card(Cards[choice]);
            using(new EditorGUILayout.HorizontalScope())
            {
                if(GUILayout.Button("Objectives + action"))Card(null);
                if(GUILayout.Button("Hide UI preview")){Card(null);Show("lessonHud",false);}
            }
            using(new EditorGUILayout.HorizontalScope())
            {
                if(GUILayout.Button("Select HUD"))Selection.activeTransform=Node("lessonHud");
                if(GUILayout.Button("Select cards"))Selection.activeTransform=Node("panel");
            }
        }
        DrawDefaultInspector();
    }
    void OnSceneGUI()
    {
        if(Application.isPlaying)return;
        serializedObject.Update();
        var list=serializedObject.FindProperty("items");
        using(new Handles.DrawingScope(new Color(1,.78f,.18f)))
        {
            for(int i=0;i<list.arraySize;i++)
            {
                var item=list.GetArrayElementAtIndex(i);
                var field=item.FindPropertyRelative("field").objectReferenceValue as Transform;
                if(!field)continue;
                float s=HandleUtility.GetHandleSize(field.position)*.085f;
                if(Handles.Button(field.position,Quaternion.identity,s,s,Handles.SphereHandleCap))
                    Selection.activeTransform=field;
                Handles.Label(field.position+Vector3.up*s*1.5f,item.FindPropertyRelative("code").stringValue);
            }
        }
        foreach(string key in new[]{"approach","flag","entrance","stairBottom","stairTop","upperExit","upperTurn","lowerTurn","emblem"})
        {
            var node=Node(key);
            if(!node)continue;
            Handles.Label(node.position,node.name);
        }
    }
}

