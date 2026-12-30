#if UNITY_EDITOR
using UnityEngine;
using System;
using System.Collections;
using System.IO;
namespace CanEmAll.Editor
{
    public sealed class FactoryBeltPlaytest : MonoBehaviour
    {
        FactorySession session; string report="";
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Launch(){
            if(!File.Exists("Temp/RunBeltPlaytest.flag"))return;
            File.Delete("Temp/RunBeltPlaytest.flag");
            var s=FindFirstObjectByType<FactorySession>();s.PersistProgress=false;
            var t=new GameObject("Belt check").AddComponent<FactoryBeltPlaytest>();t.session=s;t.StartCoroutine(t.Guarded());
        }
        void Check(bool ok,string text){if(!ok)throw new Exception(text);report+="PASS: "+text+"\n";}
        IEnumerator Guarded(){var r=Run();while(true){bool next;try{next=r.MoveNext();}catch(Exception e){report+="FAIL: "+e;break;}if(!next)break;yield return r.Current;}File.WriteAllText("Temp/BeltPlaytest.txt",report);Debug.Log(report);}
        IEnumerator Run(){
            yield return null;
            var belt=session.canBelt;Check(belt,"Replacement belt connected");
            session.shiftSeconds=60;session.liftTravelSeconds=.2f;session.doorSpeed=5;
            session.NextShiftButton();yield return new WaitForSeconds(1);
            var pos=session.elevator.position+Vector3.forward*4;session.player.transform.position=pos;session.player.GetComponent<Rigidbody>().position=pos;
            yield return new WaitForSeconds(.2f);
            var authoredMesh=belt.GetComponent<MeshFilter>().sharedMesh;
            var material=belt.beltRenderer.sharedMaterials[belt.beltMaterialIndex];
            var authoredOffset=material.mainTextureOffset;
            var offsetBefore=belt.SurfaceOffset;
            var can=session.SpawnCan();var start=can.transform.position;
            Check(belt.CompletedSteps==0,"Belt waits for can landing");
            yield return new WaitForSeconds(1.5f);
            Check(belt.CompletedSteps==1,"One landing drives exactly one belt step");
            Check(belt.GetComponent<MeshFilter>().sharedMesh==authoredMesh,"Belt mesh stays unchanged");
            Check(belt.SurfaceOffset!=offsetBefore,"Landing step scrolls belt material offset");
            Check(material.mainTextureOffset==authoredOffset,"Shared material authored offset stays unchanged");
            var propertyBlock=new MaterialPropertyBlock();belt.beltRenderer.GetPropertyBlock(propertyBlock,belt.beltMaterialIndex);
            Check(Mathf.Abs(propertyBlock.GetVector("_BaseMap_ST").w-belt.SurfaceOffset.y)<.00001f,"Renderer receives scrolling texture offset");
            Check(Mathf.Abs(can.transform.position.z-(start.z-belt.stepDistance))<.08f,"Can advances with the belt");
            var settled=can.transform.position;yield return new WaitForSeconds(.5f);
            Check(Vector3.Distance(settled,can.transform.position)<.03f,"Belt stops between cans");
            var can2=session.SpawnCan();
            while(!belt.Moving)yield return null;
            typeof(FactorySession).GetProperty("Remaining").SetValue(session,.001f);
            yield return null;yield return new WaitForFixedUpdate();
            var frozen=can2.transform.position;int steps=belt.CompletedSteps;var frozenOffset=belt.SurfaceOffset;
            yield return new WaitForSeconds(.6f);
            Check(!belt.Moving && belt.CompletedSteps==0 && !can2.Consumed,"Shift end cancels belt steps and preserves completed cans");
            Check(belt.SurfaceOffset==frozenOffset,"Shift end freezes texture scrolling immediately");
            Capture();
            session.SendMessage("BeginWork");
            yield return new WaitForSeconds(.8f);
            Check(belt.CompletedSteps==0,"Next shift does not resume an old belt step");
            var levels=(System.Collections.IDictionary)typeof(FactorySession).GetField("levels",System.Reflection.BindingFlags.NonPublic|System.Reflection.BindingFlags.Instance).GetValue(session);
            levels["ProcessingSpeed"]=3;
            session.SpawnCan();yield return new WaitForSeconds(.8f);
            Check(belt.CompletedSteps==1,"Upgraded belt completes one step for the next can");
            session.SpawnCan();yield return new WaitForSeconds(1);
            Check(belt.CompletedSteps==2,"Repeated drops produce one step each");
            Check(!can.Body.isKinematic && !can.Consumed,"Previous shift can remains a physical saleable item");
        }
        void Capture(){
            var go=new GameObject("Machine test camera");var c=go.AddComponent<Camera>();c.enabled=false;c.transform.position=new Vector3(-8.5f,2.1f,3.5f);c.transform.LookAt(new Vector3(-6.15f,.8f,6));c.fieldOfView=58;
            var rt=new RenderTexture(1000,750,24);var prev=RenderTexture.active;c.targetTexture=rt;c.Render();RenderTexture.active=rt;var tex=new Texture2D(1000,750,TextureFormat.RGB24,false);tex.ReadPixels(new Rect(0,0,1000,750),0,0);tex.Apply();File.WriteAllBytes("Temp/SeparateMachineBelt.png",tex.EncodeToPNG());RenderTexture.active=prev;c.targetTexture=null;Destroy(tex);Destroy(rt);Destroy(go);
        }
    }
}
#endif
