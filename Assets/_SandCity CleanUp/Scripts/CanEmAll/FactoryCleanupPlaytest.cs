#if UNITY_EDITOR
using UnityEngine;using System;using System.Collections;using System.Linq;using System.IO;
namespace CanEmAll.Editor{
public sealed class FactoryCleanupPlaytest:MonoBehaviour{
FactorySession s;string report="";
[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]static void Launch(){if(!File.Exists("Temp/RunCleanup.flag"))return;File.Delete("Temp/RunCleanup.flag");var s=FindFirstObjectByType<FactorySession>();if(!s)return;s.PersistProgress=false;var t=new GameObject("Shift cleanup test").AddComponent<FactoryCleanupPlaytest>();t.s=s;t.StartCoroutine(t.Guard());}
void Check(bool ok,string text){report+=(ok?"PASS: ":"FAIL: ")+text+"\n";File.WriteAllText("Temp/CleanupVerification.txt",report);if(!ok)throw new Exception(text);}
IEnumerator Guard(){var r=Run();while(true){bool n;try{n=r.MoveNext();}catch(Exception e){File.AppendAllText("Temp/CleanupVerification.txt",e.ToString());break;}if(!n)break;yield return r.Current;}}
IEnumerator Run(){yield return null;Time.timeScale=1;if(s.Phase==ShiftPhase.Upgrades)s.NextShiftButton();yield return new WaitForSeconds(5.6f);s.player.transform.position=s.elevator.position+Vector3.forward*4;s.player.GetComponent<Rigidbody>().position=s.player.transform.position;yield return new WaitForSeconds(.3f);
s.SpawnWave();yield return new WaitForSeconds(6);var dead=FindObjectsByType<FactoryCreature>(FindObjectsSortMode.None).First(c=>!c.Delivering);dead.Hit(999,Vector3.forward);s.SpawnWave();yield return new WaitForSeconds(.2f);
Check(FindObjectsByType<FactoryCreature>(FindObjectsSortMode.None).Any(c=>c.Health>0)&&dead.Health==0,"Previous shift contains living creature and corpse");
FactoryBlood.Splat(new Vector3(-6,1,18),Vector3.forward,1,.1f,false);FactoryBlood.Spray(new Vector3(-6,1,18),Vector3.up,12,false);
var blood=FindFirstObjectByType<FactoryBlood>();Check(blood.GetComponentsInChildren<MeshRenderer>().Any(r=>r.enabled),"Visible blood stains exist before reset");
var can=s.SpawnCan();int cash=s.Money;int day=s.Day;s.EndShiftFromPit();yield return new WaitForSecondsRealtime(6);
Check(s.Day==day+1&&s.Phase==ShiftPhase.Upgrades,"Actual shift transition reaches next upgrades");Check(s.ActiveCreatures==0&&s.LivingCreatures==0&&FindObjectsByType<FactoryCreature>(FindObjectsSortMode.None).Length==0,"All previous alive, dead and staged creatures removed");Check(blood.GetComponentsInChildren<MeshRenderer>().All(r=>!r.enabled)&&blood.GetComponentsInChildren<ParticleSystem>().All(p=>p.particleCount==0),"All blood stains and spray cleared");Check(!can.Consumed&&can.gameObject.activeInHierarchy&&s.Money==cash,"Existing cans and money preserved");
s.NextShiftButton();yield return new WaitForSeconds(5.6f);s.player.transform.position=s.elevator.position+Vector3.forward*4;s.player.GetComponent<Rigidbody>().position=s.player.transform.position;yield return new WaitForSeconds(.2f);s.SpawnWave();Check(s.ActiveCreatures>0,"New shift can deliver fresh pooled creatures");FactoryBlood.Splat(new Vector3(-6,1,18),Vector3.forward,1,.1f,false);Check(blood.GetComponentsInChildren<MeshRenderer>().Any(r=>r.enabled),"Fresh blood effects still work after cleanup");}
}}
#endif
