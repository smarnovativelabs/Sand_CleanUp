#if UNITY_EDITOR
using System;
using System.IO;
using System.Collections;
using System.Linq;
using UnityEngine;
namespace CanEmAll.Editor {
public sealed class FactoryPitPlaytest:MonoBehaviour {
FactorySession s;string report="";
[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]static void Launch(){if(!File.Exists("Temp/RunPitPlaytest.flag"))return;File.Delete("Temp/RunPitPlaytest.flag");var s=FindFirstObjectByType<FactorySession>();if(!s)return;s.PersistProgress=false;var t=new GameObject("Pit verification").AddComponent<FactoryPitPlaytest>();t.s=s;t.StartCoroutine(t.RunGuarded());}
void Check(bool ok,string text){if(!ok)throw new Exception(text);report+="PASS: "+text+"\n";}
IEnumerator RunGuarded(){var r=Run();while(true){bool next;try{next=r.MoveNext();}catch(Exception e){report+="FAIL: "+e;break;}if(!next)break;yield return r.Current;}File.WriteAllText("Temp/PitPlaytest.txt",report);Debug.Log(report);}
void Move(Vector3 p){s.player.transform.position=p;s.player.GetComponent<Rigidbody>().position=p;s.player.GetComponent<Rigidbody>().linearVelocity=Vector3.zero;Physics.SyncTransforms();}
IEnumerator Run(){
yield return null;
var levels=(System.Collections.IDictionary)typeof(FactorySession).GetField("levels",System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic).GetValue(s);levels.Clear();
var apply=typeof(FactorySession).GetMethod("ApplyUpgrades",System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic);apply.Invoke(s,null);
Check(s.ProcessingSeconds==8 && s.player.throwSpeed==4 && s.player.staminaRegenPerSecond==10,"Base processing, throw and stamina balance");
foreach(var u in s.upgrades)levels[u.id]=3;apply.Invoke(s,null);
Check(s.ProcessingSeconds==3.2f && Mathf.Approximately(s.player.throwSpeed,8.2f) && s.player.staminaRegenPerSecond==25 && s.player.damage==4,"Maximum upgrades improve processing, throw, stamina and damage");
levels.Clear();apply.Invoke(s,null);
s.liftTravelSeconds=.2f;s.doorSpeed=5;s.NextShiftButton();yield return new WaitForSeconds(1);Move(s.elevator.position+Vector3.forward*4);yield return new WaitForSeconds(.2f);
Check(!GameObject.Find("Grinder Player Lid"),"Player-blocking pit lid removed");
var hazard=FindFirstObjectByType<FactoryPitHazard>();Check(hazard && hazard.maxStaySeconds==4,"Pit timeout configured to four seconds");
var origin=new Vector3(-6.14f,-1.3f,11.12f);
var probes=new System.Collections.Generic.List<Rigidbody>();
foreach(var direction in new[]{Vector3.left,Vector3.right,Vector3.forward,Vector3.back}){
Check(Physics.Raycast(origin,direction,out var hit,3,~0,QueryTriggerInteraction.Ignore),"Pit wall blocks "+direction);
var go=GameObject.CreatePrimitive(PrimitiveType.Sphere);go.transform.position=origin;go.transform.localScale=Vector3.one*.15f;var rb=go.AddComponent<Rigidbody>();rb.useGravity=false;rb.collisionDetectionMode=CollisionDetectionMode.ContinuousDynamic;rb.linearVelocity=direction*12;probes.Add(rb);
}
yield return new WaitForSeconds(.7f);
foreach(var rb in probes){Check(rb.position.x>-7.7f&&rb.position.x<-4.5f&&rb.position.z>9.1f&&rb.position.z<13.2f,"Thrown physics object stays inside pit walls");Destroy(rb.gameObject);}
s.SpawnWave();var c=FindObjectsByType<FactoryCreature>(FindObjectsSortMode.None).First(c=>c.Health>0);
Check(!c.IsGroundRoute(new Vector3(0,5,20)),"Creature navigation rejects stairs / upper floor");
while(c.Delivering)yield return null;
for(int i=0;i<4;i++)c.Hit(s.player.damage,Vector3.forward);
Check(c.Health==1,"Creature survives four base punches");c.Hit(s.player.damage,Vector3.forward);Check(c.Health==0,"Fifth base punch knocks creature out");
var walker=s.player.GetComponent<RFPSFull.FPSRigidBodyWalker>();float normalJump=walker.jumpSpeed;
Move(new Vector3(-6.14f,-2.5f,11.12f));yield return new WaitForSeconds(1);
Check(walker.jumpSpeed>=6,"Pit jump boost activates");report+="Ground="+walker.grounded+" start="+s.player.transform.position+" jump="+walker.jumpSpeed+"\n";s.player.input.Jump();
float peak=-100;float until=Time.time+1.5f;while(Time.time<until){if(walker.grounded && s.player.GetComponent<Rigidbody>().linearVelocity.y<1)s.player.input.Jump();peak=Mathf.Max(peak,s.player.transform.position.y);yield return null;}
Check(peak>.2f,"Actual jump clears pit rim, peak="+peak);Move(new Vector3(-3,1,11));yield return null;yield return null;
Check(walker.jumpSpeed==normalJump,"Normal jump restored outside pit");
int day=s.Day;Move(new Vector3(-6.14f,.6f,11.12f));yield return new WaitForSeconds(.9f);
Check(s.player.transform.position.y<-.5f,"Player physically falls through pit opening");
yield return new WaitForSecondsRealtime(4.8f);
Check(s.Day==day+1&&s.Phase==ShiftPhase.Upgrades,"Staying in pit ends shift and opens next shift upgrades");
Check(!s.MachinesRunning,"Machines remain stopped after pit timeout");
}
}}
#endif
