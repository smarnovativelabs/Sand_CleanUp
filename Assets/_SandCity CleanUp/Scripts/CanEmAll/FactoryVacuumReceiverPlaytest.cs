#if UNITY_EDITOR
using UnityEngine;using System;using System.Collections;using System.IO;using System.Linq;
namespace CanEmAll.Editor{
public sealed class FactoryVacuumReceiverPlaytest:MonoBehaviour{
FactorySession s;FactoryPlayer p;FactoryVacuumGun g;string report="";
[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]static void Launch(){if(!File.Exists("Temp/RunVacuumReceivers.flag"))return;File.Delete("Temp/RunVacuumReceivers.flag");var s=FindFirstObjectByType<FactorySession>();if(!s)return;s.PersistProgress=false;var t=new GameObject("Actual vacuum receiver verification").AddComponent<FactoryVacuumReceiverPlaytest>();t.s=s;t.StartCoroutine(t.Guard());}
void Check(bool ok,string msg){report+=(ok?"PASS: ":"FAIL: ")+msg+"\n";File.WriteAllText("Temp/VacuumReceiverVerification.txt",report);if(!ok)throw new Exception(msg);}
IEnumerator Guard(){var r=Run();while(true){bool more;try{more=r.MoveNext();}catch(Exception e){File.AppendAllText("Temp/VacuumReceiverVerification.txt",e.ToString());yield break;}if(!more)yield break;yield return r.Current;}}
void Position(Vector3 position,Vector3 target){p.transform.position=position;p.GetComponent<Rigidbody>().position=position;p.view.GetComponent<RFPSFull.CameraControl>().SnapToPlayer();Aim(target);}
void Aim(Vector3 target){p.view.GetComponentInParent<RFPSFull.SmoothMouseLook>().transform.rotation=Quaternion.LookRotation(target-p.view.transform.position);}
void Tap(){var button=FindFirstObjectByType<FactoryVacuumHold>();var e=new UnityEngine.EventSystems.PointerEventData(UnityEngine.EventSystems.EventSystem.current);button.OnPointerDown(e);button.OnPointerUp(e);}
IEnumerator Run(){yield return new WaitForSecondsRealtime(1);var intro=FindFirstObjectByType<FactoryIntroduction>();if(intro)intro.enabled=false;s.shiftSeconds=180;if(s.Phase==ShiftPhase.Upgrades)s.NextShiftButton();Time.timeScale=1;yield return new WaitForSeconds(6);p=s.player;p.transform.position=s.elevator.position+Vector3.forward*4;p.GetComponent<Rigidbody>().position=p.transform.position;yield return new WaitForSeconds(1);p.GetComponent<Rigidbody>().isKinematic=true;p.view.GetComponentInParent<RFPSFull.SmoothMouseLook>().enabled=false;g=p.vacuum;p.input.Blocked=false;g.Select(true);
for(int type=0;type<s.creaturePrefabs.Length;type++){
Position(new Vector3(-6.14f,1,16.3f),new Vector3(-6.14f,1.68f,10));yield return null;
var item=Instantiate(s.creaturePrefabs[type],new Vector3(-6,.3f,18),Quaternion.identity);var creature=item.GetComponent<FactoryCreature>();creature.Spawn(s,type);creature.Hit(999,Vector3.back);yield return new WaitForSeconds(.12f);item.transform.position=p.view.transform.position+p.view.transform.forward*1.6f;item.Body.position=item.transform.position;item.Body.isKinematic=true;
g.TouchSuck=true;Check(g.BeginCollect(item),"Collect corpse type "+type);yield return new WaitForSeconds(.75f);g.TouchSuck=false;Check(g.Count==1,"Corpse reaches barrel storage "+type);
Aim(new Vector3(-6.14f,-.3f,11.5f));yield return null;var rest=g.visual.localPosition;var rotation=g.visual.localRotation;int before=s.Processed;Tap();Check(g.Count==0,"Grinder shot accepted from factory floor "+type);
Check(Vector3.Distance(g.visual.localPosition,rest)>.06f&&Quaternion.Angle(g.visual.localRotation,rotation)>4,"Immediate visible recoil "+type);
yield return new WaitForSeconds(.3f);Check(Vector3.Distance(g.visual.localPosition,rest)<.004f,"Recoil recovers "+type);float until=Time.time+6;while(item.gameObject.activeSelf&&Time.time<until)yield return null;
Check(item.Consumed&&!item.gameObject.activeSelf,"Physical shot entered actual grinder and was consumed "+type+" pos="+item.transform.position);
}
for(int shot=0;shot<3;shot++){
Position(new Vector3(5.5f,1,5.6f),new Vector3(12.65f,2.5f,5.6f));yield return null;var can=s.SpawnCan(shot);can.transform.position=p.view.transform.position+p.view.transform.forward*1.4f;can.Body.position=can.transform.position;can.Body.isKinematic=true;g.TouchSuck=true;Check(g.BeginCollect(can),"Collect can for funnel "+shot);yield return new WaitForSeconds(.75f);g.TouchSuck=false;int sold=s.Sold,money=s.Money;Aim(new Vector3(12.65f,2.5f,5.6f));yield return null;Tap();Check(g.Count==0,"Funnel shot accepted "+shot);float until=Time.time+5;while(s.Sold==sold&&Time.time<until)yield return null;Check(s.Sold==sold+1&&s.Money>money ,"Physical shot reaches actual sales funnel once "+shot);yield return new WaitForSeconds(.25f);Check(s.Sold==sold+1,"No duplicate funnel payment "+shot);
}
Check(true,"Actual receiver and recoil verification complete");}
}}
#endif
