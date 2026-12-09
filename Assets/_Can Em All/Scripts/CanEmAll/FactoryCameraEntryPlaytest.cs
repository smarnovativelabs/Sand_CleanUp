#if UNITY_EDITOR
using UnityEngine;using System;using System.Collections;using System.IO;
namespace CanEmAll.Editor{
public sealed class FactoryCameraEntryPlaytest:MonoBehaviour{
FactorySession s;string report="";
[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]static void Launch(){if(!File.Exists("Temp/RunCameraEntry.flag"))return;File.Delete("Temp/RunCameraEntry.flag");var s=FindFirstObjectByType<FactorySession>();if(!s)return;s.PersistProgress=false;typeof(FactorySession).GetProperty("Day").SetValue(s,2);var t=new GameObject("Camera entry verification").AddComponent<FactoryCameraEntryPlaytest>();t.s=s;t.StartCoroutine(t.Run());}
void Check(bool ok,string message){report+=(ok?"PASS: ":"FAIL: ")+message+"\n";File.WriteAllText("Temp/CameraEntryVerification.txt",report);}
IEnumerator Run(){yield return null;yield return new WaitForEndOfFrame();var c=s.player.view.GetComponent<RFPSFull.CameraControl>();Check(c!=null,"RFPS camera snap reference resolved");Check(Vector3.Distance(s.player.view.transform.position,s.elevator.position)<2,"First rendered frame starts inside lift even with upgrades paused");
for(int session=0;session<2;session++){
typeof(FactorySession).GetMethod("ShowUpgrades",System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic).Invoke(s,null);
c.tempLerpPos=new Vector3(200,100,200);c.transform.parent.position=c.tempLerpPos;c.transform.position=c.tempLerpPos;
s.NextShiftButton();Check(Vector3.Distance(c.tempLerpPos,s.player.transform.position)<.001f&&Vector3.Distance(c.transform.position,s.elevator.position)<2,"Continue instantly resets stale outside-camera origin, run "+session);
float worst=0;for(int frame=0;frame<30;frame++){yield return new WaitForEndOfFrame();worst=Mathf.Max(worst,Vector3.Distance(c.transform.position,s.elevator.position));yield return null;}
Check(worst<2,"Every entry frame stays inside cabin, run "+session);
}
Check(c.camSmoothSpeed>0,"Normal movement smoothing remains configured");}
}}
#endif
