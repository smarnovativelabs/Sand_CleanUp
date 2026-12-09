#if UNITY_EDITOR
using System.IO;
using UnityEngine;
using UnityEditor;
using UnityEditor.SceneManagement;
using CanEmAll;
[InitializeOnLoad]
static class FactorySeparateMachineSetup
{
    static FactorySeparateMachineSetup(){EditorApplication.delayCall+=Apply;}
    static void Apply()
    {
        const string flag="Temp/ApplySeparateMachine.flag";
        if(!File.Exists(flag)||EditorApplication.isPlayingOrWillChangePlaymode)return;
        var root=GameObject.Find("Game_Env/Can_Machine_Separatefbx");
        if(!root)return;
        try {
            var s=Object.FindFirstObjectByType<FactorySession>();
            var body=root.transform.Find("Can_Machine").gameObject;
            var belt=root.transform.Find("Machine_Belt").gameObject;
            var old=GameObject.Find("Game_Env/Can_Em_All_Env/Can_Machine");
            var pos=s.liftDoor.localPosition;var scale=s.liftDoor.localScale;
            var motion=body.GetComponent<FactoryProcessingMotion>();
            if(!motion)motion=Undo.AddComponent<FactoryProcessingMotion>(body);
            if(old && old.GetComponent<FactoryProcessingMotion>())EditorUtility.CopySerialized(old.GetComponent<FactoryProcessingMotion>(),motion);
            motion.session=s;
            if(old){Undo.RecordObject(old,"Replace old machine");old.SetActive(false);}
            GameObjectUtility.SetStaticEditorFlags(body,0);GameObjectUtility.SetStaticEditorFlags(belt,0);
            var filter=belt.GetComponent<MeshFilter>();
            var importer=AssetImporter.GetAtPath(AssetDatabase.GetAssetPath(filter.sharedMesh)) as ModelImporter;
            if(importer&&!importer.isReadable){importer.isReadable=true;importer.SaveAndReimport();}
            var conveyor=belt.GetComponent<FactoryCanBelt>();if(!conveyor)conveyor=Undo.AddComponent<FactoryCanBelt>(belt);
            conveyor.session=s;conveyor.beltRenderer=belt.GetComponent<Renderer>();
            var collider=belt.GetComponent<BoxCollider>();if(!collider)collider=Undo.AddComponent<BoxCollider>(belt);
            collider.center=filter.sharedMesh.bounds.center;collider.size=filter.sharedMesh.bounds.size;
            Undo.RecordObject(s,"Connect replacement conveyor");s.canBelt=conveyor;
            var bounds=conveyor.beltRenderer.bounds;
            Undo.RecordObject(s.canOutlet,"Drop cans onto conveyor");
            s.canOutlet.position=new Vector3(bounds.center.x,bounds.max.y+.5f,bounds.max.z-.45f);
            if(s.liftDoor.localPosition!=pos||s.liftDoor.localScale!=scale)throw new System.Exception("Lift transform changed");
            EditorUtility.SetDirty(s);EditorUtility.SetDirty(motion);EditorUtility.SetDirty(conveyor);
            EditorSceneManager.MarkSceneDirty(root.scene);EditorSceneManager.SaveScene(root.scene);
            File.WriteAllText("Temp/SeparateMachineSetup.txt","PASS: new body, belt and stand active; old machine disabled. Belt collider and can drop connected. Lift transform preserved.\nBelt bounds: "+bounds);
            File.Delete(flag);
        }catch(System.Exception e){File.WriteAllText("Temp/SeparateMachineSetup.txt","FAIL: "+e);}
    }
}
#endif
