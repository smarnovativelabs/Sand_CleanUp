#if UNITY_EDITOR
using UnityEngine;using UnityEngine.AI;using System.Collections;using System.IO;using System.Reflection;
namespace CanEmAll.Editor{
public class FactoryGaitPlaytest:MonoBehaviour{
[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]static void Launch(){if(!File.Exists("Temp/RunGait.flag"))return;File.Delete("Temp/RunGait.flag");var s=FindFirstObjectByType<FactorySession>();if(!s)return;s.PersistProgress=false;new GameObject("Gait verification").AddComponent<FactoryGaitPlaytest>().StartCoroutine(Run(s));}
static IEnumerator Run(FactorySession s){yield return new WaitForSecondsRealtime(1);s.NextShiftButton();var intro=FindFirstObjectByType<FactoryIntroduction>();if(intro)intro.enabled=false;Time.timeScale=1;File.WriteAllText("Temp/GaitVerification.txt","");foreach(var name in new[]{"Red","Blue","Pink","Orange","Creepy"}){
var prefab=UnityEditor.AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Can Em All/Prefabs/Can Em All/"+name+"Creature.prefab");var go=Instantiate(prefab,new Vector3(-7,.3f,20),Quaternion.identity);var c=go.GetComponent<FactoryCreature>();c.Spawn(s);var a=go.GetComponent<NavMeshAgent>();var animator=go.GetComponentInChildren<Animator>();
NavMesh.SamplePosition(go.transform.position,out var hit,3,NavMesh.AllAreas);a.Warp(hit.position);typeof(FactoryCreature).GetField("nextDecision",BindingFlags.Instance|BindingFlags.NonPublic).SetValue(c,Time.time+30);a.speed=c.walkSpeed;a.SetDestination(hit.position+Vector3.forward*5);
yield return new WaitForSeconds(1);var pos=go.transform.position;float distance=0,expected=0,angle=0;int n=0;float until=Time.time+2;while(Time.time<until){yield return null;yield return new WaitForEndOfFrame();distance+=Vector3.Distance(pos,go.transform.position);pos=go.transform.position;expected+=a.velocity.magnitude*Time.deltaTime;angle+=Vector3.Angle(go.transform.forward,a.velocity);n++;}
File.AppendAllText("Temp/GaitVerification.txt",(Mathf.Abs(distance-expected)<expected*.1f?"PASS: ":"FAIL: ")+name+" actual="+distance+" agent="+expected+" angle="+angle/n+" anim="+animator.speed+" interpolation="+go.GetComponent<Rigidbody>().interpolation+"\n");Destroy(go);yield return null;}
}}
}
#endif

