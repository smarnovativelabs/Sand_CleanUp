#if UNITY_EDITOR
using System;using System.Collections;using System.IO;using UnityEngine;
namespace CanEmAll.Editor {
public sealed class FactoryProductionLoopPlaytest:MonoBehaviour {
FactorySession s;string report="";Vector3 doorScale;Quaternion doorRotation;
[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]static void Launch(){if(!File.Exists("Temp/RunProductionLoop.flag"))return;File.Delete("Temp/RunProductionLoop.flag");var s=FindFirstObjectByType<FactorySession>();if(!s)return;s.PersistProgress=false;typeof(FactorySession).GetProperty("Day").SetValue(s,1);var t=new GameObject("Production loop verification").AddComponent<FactoryProductionLoopPlaytest>();t.s=s;t.doorScale=s.liftDoor.localScale;t.doorRotation=s.liftDoor.localRotation;t.StartCoroutine(t.Guarded());}
void Check(bool pass,string label){report+=(pass?"PASS: ":"FAIL: ")+label+"\n";File.WriteAllText("Temp/ProductionLoopVerification.txt",report);if(!pass)throw new Exception(label);}
IEnumerator Guarded(){var r=Run();while(true){bool next;try{next=r.MoveNext();}catch(Exception e){report+="ERROR: "+e;File.WriteAllText("Temp/ProductionLoopVerification.txt",report);break;}if(!next)break;yield return r.Current;}}
void Move(Vector3 pos){s.player.transform.position=pos;s.player.GetComponent<Rigidbody>().position=pos;Physics.SyncTransforms();}
IEnumerator Run(){yield return null;yield return new WaitForEndOfFrame();
Check(s.shiftSeconds==80&&s.shiftCreatureLimit==10&&s.liftTravelSeconds==4&&s.liftArrivalSeconds==6&&s.doorSpeed==.85f&&s.truckTravelSeconds==2&&s.deliveryDoorSeconds==.9f,"Production timings and quota are normal");
Check(s.Phase==ShiftPhase.LiftTravel&&s.LiftDoorOpen==0,"First shift starts with closed lift during travel");
var r=s.liftDoor.GetComponent<Renderer>();Check(r.enabled&&r.gameObject.activeInHierarchy&&Vector3.Distance(r.bounds.center,s.elevator.position)<3&&r.bounds.size.y>1.5f,"Lift door visible at cabin with full height");
var look=s.player.view.GetComponentInParent<RFPSFull.SmoothMouseLook>();
float initialYaw=look.rotationX;
for(int i=0;i<10;i++){s.player.input.AddLook(new Vector2(30,0));yield return null;}
Check(Mathf.Abs(look.rotationX-initialYaw)>1 && s.player.input.moveX==0,"Player can rotate during lift travel while movement stays blocked");
yield return new WaitForSeconds(5.6f);
Check(s.Phase==ShiftPhase.AwaitingExit&&s.LiftDoorOpen>.99f&&s.Remaining==80,"Lift opens on arrival; timer waits for player exit");
Move(s.elevator.position+Vector3.forward*4);yield return new WaitForSeconds(1.5f);
Check(s.Phase==ShiftPhase.Working&&s.LiftDoorOpen==0&&s.Remaining<80,"Exit starts timer and closes lift door");
Check(Quaternion.Angle(s.liftDoor.localRotation,doorRotation)<.01f,"Closed door restores original rotation");
typeof(FactorySession).GetProperty("Remaining").SetValue(s,.001f);yield return null;yield return new WaitForEndOfFrame();
Check(s.Phase==ShiftPhase.Closing&&!s.MachinesRunning&&s.LiftDoorOpen==0,"Shift expiry stops production while lift is away");
yield return new WaitForSeconds(7.6f);
Check(s.LiftDoorOpen>.99f,"Lift arrives and opens after normal return delay");
Move(s.elevator.position);yield return new WaitForSecondsRealtime(6);
Check(s.Phase==ShiftPhase.Upgrades&&s.Day==2,"Entering lift returns to next-shift upgrades");
s.NextShiftButton();
Check(Mathf.Approximately(look.rotationX,0)&&Mathf.Approximately(look.rotationY,0),"New shift resets view toward lift door");
yield return new WaitForSeconds(5.6f);
Check(s.Phase==ShiftPhase.AwaitingExit&&s.LiftDoorOpen>.99f,"Continue repeats lift travel and arrival");
Check(s.liftDoor.localScale==doorScale&&Mathf.Approximately(doorScale.z,1.82f),"User-authored lift door height stays unchanged");
}}
}
#endif
