#if UNITY_EDITOR
using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
namespace CanEmAll.Editor
{
    public sealed class FactoryReferencePlaytest : MonoBehaviour
    {
        readonly List<string> passed=new List<string>();
        public void Begin()=>StartCoroutine(Guard());
        void Check(bool value,string message){if(!value)throw new Exception(message);passed.Add(message);}
        IEnumerator Guard(){var test=Run();while(true){bool more;try{more=test.MoveNext();}catch(Exception e){System.IO.File.WriteAllText("Documentation/ReferencePolish/checks.txt",string.Join("\n",passed)+"\nFAIL "+e);Debug.LogException(e);yield break;}if(!more)break;yield return test.Current;}System.IO.File.WriteAllText("Documentation/ReferencePolish/checks.txt","PASS\n"+string.Join("\n",passed));Debug.Log("Reference polish PASS: "+passed.Count+" checks");}
        IEnumerator Run()
        {
            var session=FindFirstObjectByType<FactorySession>();session.PersistProgress=false;var p=session.player;
            foreach(string name in new[]{"Orange","Blue","Pink","Red","Creepy"})
            {
                var prefab=UnityEditor.AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Can Em All/Prefabs/Can Em All/"+name+"Creature.prefab");
                var go=Instantiate(prefab,new Vector3(-10,.1f,21),Quaternion.identity);
                var c=go.GetComponent<FactoryCreature>();var item=go.GetComponent<FactoryItem>();var r=go.GetComponent<FactoryCreatureRagdoll>();
                c.Spawn(session);yield return new WaitForSeconds(.6f);
                Check(r.JointCount==9&&!r.Active&&!r.EyesVisible,name+" starts animated with nine inactive limb bodies");
                Check(go.GetComponentsInChildren<Rigidbody>().All(b=>Vector3.Distance(b.transform.position,go.transform.position)<1.5f),name+" live locomotion keeps limb bodies with the skeleton");
                var arm=go.GetComponentsInChildren<Transform>().First(t=>t.name=="UpperArm.L");var rotation=arm.localRotation;
                var origin=go.transform.position;c.Hit(100,Vector3.forward,true);
                Check(r.Active&&r.Simulating&&r.EyesVisible,name+" knockout enables ragdoll and X eyes");
                yield return new WaitForSeconds(.3f);
                Check(go.transform.position.z>origin.z+.5f&&go.transform.position.y>origin.y+.1f,name+" launches backward/upward");
                Check(Quaternion.Angle(rotation,arm.localRotation)>3,name+" limb articulates independently");
                yield return new WaitForSeconds(1.7f);
                Check(go.GetComponentsInChildren<Rigidbody>().All(b=>!float.IsNaN(b.position.x)&&Vector3.Distance(b.position,go.transform.position)<2),name+" joints remain attached after landing");
                Check(p.Pick(item),name+" ragdoll can be picked up");yield return new WaitForSeconds(.4f);
                Check(!r.Simulating&&r.EyesVisible&&go.GetComponentsInChildren<Rigidbody>().All(b=>b.isKinematic),name+" carry freezes all limb bodies and retains expression");
                p.Drop();yield return new WaitForSeconds(.2f);Check(r.Simulating,name+" drop resumes ragdoll");
                var crate=FindFirstObjectByType<FactoryCrate>();Check(crate.TryStore(item),name+" can be packed in crate");yield return null;Check(!r.Simulating,name+" crate disables limb simulation");crate.Remove(item);
                go.transform.position=origin;item.ResetForSpawn();c.Spawn(session);yield return null;
                Check(!r.Active&&!r.EyesVisible&&!r.Simulating&&c.Health==c.maxHealth,name+" respawn restores animation and normal eyes");
                Destroy(go);yield return null;
            }
        }
    }
}
#endif
