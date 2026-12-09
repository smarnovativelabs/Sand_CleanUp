#if UNITY_EDITOR
using UnityEngine;using System;using System.Collections;using System.Linq;using System.IO;
namespace CanEmAll.Editor {
public sealed class FactoryBasketPlaytest:MonoBehaviour{
FactorySession s;string report="";
[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]static void Launch(){if(!File.Exists("Temp/RunBasket.flag"))return;File.Delete("Temp/RunBasket.flag");var s=FindFirstObjectByType<FactorySession>();if(!s)return;s.PersistProgress=false;typeof(FactorySession).GetProperty("Day").SetValue(s,1);var t=new GameObject("Basket verification").AddComponent<FactoryBasketPlaytest>();t.s=s;t.StartCoroutine(t.Guard());}
void Check(bool ok,string label){report+=(ok?"PASS: ":"FAIL: ")+label+"\n";File.WriteAllText("Temp/BasketVerification.txt",report);if(!ok)throw new Exception(label);}
IEnumerator Guard(){var r=Run();while(true){bool next;try{next=r.MoveNext();}catch(Exception e){report+=e;File.WriteAllText("Temp/BasketVerification.txt",report);break;}if(!next)break;yield return r.Current;}}
IEnumerator Run(){yield return null;Time.timeScale=1;if(s.Phase==ShiftPhase.Upgrades)s.NextShiftButton();yield return new WaitForSeconds(5.6f);var p=s.player;p.transform.position=s.elevator.position+Vector3.forward*4;p.GetComponent<Rigidbody>().position=p.transform.position;yield return new WaitForSeconds(.3f);var basket=FindObjectsByType<FactoryCrate>(FindObjectsSortMode.None)[0];basket.transform.position=new Vector3(-10,.2f,14);basket.Item.Body.position=basket.transform.position;basket.transform.rotation=Quaternion.identity;yield return new WaitForSeconds(.5f);
var can=s.SpawnCan();can.transform.position=basket.transform.TransformPoint(new Vector3(.15f,1,0));can.Body.position=can.transform.position;can.transform.rotation=Quaternion.Euler(75,15,10);can.Body.linearVelocity=Vector3.zero;yield return new WaitForSeconds(2);
Check(can.Container==basket&&basket.Contents.Count==1,"Dropped can settles inside basket and is tracked");Check(!can.Body.isKinematic,"Stored can retains natural physics instead of grid snapping");
var local=basket.transform.InverseTransformPoint(can.transform.position);Check(p.Pick(basket.Item),"Filled basket can be picked up");yield return new WaitForSeconds(.7f);Check(can.transform.parent==basket.transform&&can.Body.isKinematic&&Vector3.Distance(local,can.transform.localPosition)<.02f,"Filled basket carries actual can pose without spilling");
p.RotateHeld();yield return new WaitForSeconds(.5f);p.Throw();float tilt=0;float until=Time.time+2;while(Time.time<until){tilt=Mathf.Max(tilt,Vector3.Angle(basket.transform.up,Vector3.up));yield return null;}Check(tilt<1,"Thrown basket remains upright throughout flight and landing");Check(!can.Consumed,"Throw keeps can available");
if(can.Container==basket){Check(p.Pick(can),"Can can be selected individually from basket");Check(!can.Container&&!basket.Contents.Contains(can),"Individual pickup removes basket membership");p.Drop();}
var funnel=FindObjectsByType<FactoryReceiver>(FindObjectsSortMode.None).First(x=>x.sellsCans);int money=s.Money;Check(funnel.Accept(can)&&s.Money==money+1,"Can still sells exactly once at funnel");Check(!funnel.Accept(can)&&s.Money==money+1,"Repeated contact cannot pay twice");
}}
}
#endif
