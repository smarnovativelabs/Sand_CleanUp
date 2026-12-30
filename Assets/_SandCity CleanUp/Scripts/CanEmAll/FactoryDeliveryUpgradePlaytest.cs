#if UNITY_EDITOR
using System;
using System.Collections;
using System.IO;
using System.Linq;
using UnityEngine;
namespace CanEmAll.Editor
{
    public sealed class FactoryDeliveryUpgradePlaytest : MonoBehaviour
    {
        FactorySession session;
        string report = "";
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Launch()
        {
            const string flag = "Temp/RunDeliveryUpgradePlaytest.flag";
            if (!File.Exists(flag)) return;
            File.Delete(flag);
            var s = FindFirstObjectByType<FactorySession>(); s.PersistProgress = false; typeof(FactorySession).GetProperty("Day").SetValue(s,2);
            var test = new GameObject("Delivery upgrade check").AddComponent<FactoryDeliveryUpgradePlaytest>();
            test.session = s; test.StartCoroutine(test.Guarded());
        }
        void Check(bool value, string message) { if (!value) throw new Exception(message); report += "PASS: " + message + "\n"; }
        IEnumerator Guarded()
        {
            if (!Application.isPlaying) yield break;
            var run = Run();
            while (true)
            {
                bool next;
                try { next = run.MoveNext(); } catch(Exception e) { report += "FAIL: " + e; break; }
                if (!next) break;
                yield return run.Current;
            }
            File.WriteAllText("Temp/DeliveryUpgradePlaytest.txt", report); Debug.Log(report);
        }
        IEnumerator Run()
        {
            yield return null;
            var levels = (System.Collections.IDictionary)typeof(FactorySession).GetField("levels", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance).GetValue(session);
            levels.Clear();
            typeof(FactorySession).GetProperty("Money").SetValue(session, 1000);
            Check(Mathf.Approximately(session.ProcessingSeconds, 8), "Base processing cycle is 8 seconds");
            var speed = session.upgrades.First(u => u.effect == UpgradeEffect.ProcessingSpeed);
            var hud = FindFirstObjectByType<FactoryHUD>();
            int index = Array.IndexOf(session.upgrades, speed);
            session.Buy(speed);
            Check(session.Level(speed) == 1 && Mathf.Approximately(session.ProcessingSeconds, 8f/1.5f), "Purchase first processing improvement: 5.33 seconds");
            Check(session.Buy(speed) && Mathf.Approximately(session.ProcessingSeconds, 4f), "Second processing upgrade: 4 seconds");
            Check(session.Buy(speed) && Mathf.Approximately(session.ProcessingSeconds, 3.2f), "Third processing upgrade: 3.2 seconds");
            var capacity = session.upgrades.First(u => u.effect == UpgradeEffect.DeliveryCount);
            if(capacity.prerequisite) levels[capacity.prerequisite.id] = 1;
            for(int i=0;i<capacity.maxLevel;i++) Check(session.Buy(capacity), "Purchase slaughter capacity level " + (i+1));
            Check(session.SlaughterCapacity == 4, "Max upgrade delivers four creatures");
            yield return new WaitForSecondsRealtime(.2f);
            ScreenCapture.CaptureScreenshot("Temp/DeliveryReview/ProcessingUpgradeUI.png");
            session.shiftSeconds = 90; session.shiftCreatureLimit = 5;
            session.liftTravelSeconds=.2f; session.liftArrivalSeconds=.2f; session.doorSpeed=5;
            session.truckTravelSeconds=.5f; session.deliveryDoorSeconds=.3f;
            session.NextShiftButton(); yield return new WaitForSeconds(1);
            var pos=session.elevator.position+Vector3.forward*4;
            session.player.transform.position=pos; session.player.GetComponent<Rigidbody>().position=pos; Physics.SyncTransforms();
            bool checkedCargo=false; int maxFlying=0; int lastDelivered=0;
            float timeout=Time.time+15;
            while(Time.time<timeout)
            {
                var all=FindObjectsByType<FactoryCreature>(FindObjectsSortMode.None);
                var waiting=all.Where(c=>c.WaitingInTruck).ToArray();
                int flying=all.Count(c=>c.Delivering&&!c.WaitingInTruck);
                maxFlying=Mathf.Max(maxFlying,flying);
                if(session.DeliveredThisShift-lastDelivered > 1) throw new Exception("Multiple creatures released in one frame");
                lastDelivered=session.DeliveredThisShift;
                if(!checkedCargo && session.DeliveryState==DeliveryPhase.Unloading && session.CargoDoorOpen>.8f && waiting.Length==4)
                {
                    for(int a=0;a<waiting.Length;a++) for(int b=a+1;b<waiting.Length;b++)
                    {
                        var ba=waiting[a].GetComponentInChildren<SkinnedMeshRenderer>().bounds;
                        var bb=waiting[b].GetComponentInChildren<SkinnedMeshRenderer>().bounds;
                        Check(!ba.Intersects(bb), "Cargo visual bounds separated: " + a + "/" + b);
                    }
                    Check(session.truckDoor.parent.name=="Delivery Gate Y Scale" && session.truckDoor.parent.localScale.y<=.011f, "Delivery gate opens by scaling Y down");
                    Check(session.truckDoor.GetComponent<Renderer>().bounds.size.y<.04f, "Open gate is vertically compressed into housing");
                    CaptureTruck("FourCreaturesLoaded"); checkedCargo=true;
                }
                if(flying>0 && session.DeliveryState!=DeliveryPhase.Unloading) throw new Exception("Truck closes before creature lands");
                if(session.DeliveredThisShift==4 && session.DeliveryState==DeliveryPhase.Idle) break;
                yield return null;
            }
            Check(checkedCargo, "Four creatures visible inside cargo before first exit");
            yield return null;
            Check(Mathf.Approximately(session.truckDoor.parent.localScale.y,1) && session.truckDoor.GetComponent<Renderer>().bounds.size.y>2.5f, "Closed gate restores full Y height");
            Check(maxFlying==1, "Only one creature exits at a time");
            Check(session.DeliveredThisShift==4 && session.LivingCreatures==4, "All four creatures land; capacity is maintained");
            levels[speed.id]=0;
            int before=session.ActiveCans;
            var entryGrinder=FindObjectsByType<FactoryReceiver>(FindObjectsSortMode.None).First(r=>!r.sellsCans);
            typeof(FactoryReceiver).GetMethod("SendMeat",System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic).Invoke(entryGrinder,new object[]{entryGrinder.meatPath[0],0});
            bool sawEntryDisplay=false;float entryDeadline=Time.time+15;
            while(!session.HasProcessingWork && Time.time<entryDeadline){yield return new WaitForEndOfFrame();if(entryGrinder.HasMeatEntering && FindFirstObjectByType<FactoryProcessingDisplay>().content.alpha==1)sawEntryDisplay=true;yield return null;}
            Check(sawEntryDisplay,"Display turns on when first chunk enters before batch finishes");
            yield return new WaitForSeconds(7.2f);
            Check(session.ActiveCans==before, "Base machine does not output before 8 seconds");
            yield return new WaitForEndOfFrame();
            var baseMotion=FindFirstObjectByType<FactoryProcessingMotion>();
            Check(session.ProcessingProgress>.85f && session.ProcessingProgress<1 &&
                Mathf.Abs(baseMotion.ShownProgress-session.ProcessingProgress)<.001f, "Base animation and processing share the 8-second cycle");
            yield return new WaitForSeconds(.65f);yield return new WaitForEndOfFrame();
            Check(session.ActiveCans==before && FindFirstObjectByType<FactoryProcessingDisplay>().content.alpha==0,"Display turns off just before can output");
            yield return new WaitForSeconds(.3f);
            Check(session.ActiveCans==before+1, "Base machine outputs after 8 seconds");
            levels[speed.id]=3; before=session.ActiveCans; session.QueueMeat(0);
            yield return new WaitForSeconds(2.8f);
            Check(session.ActiveCans==before, "Upgraded machine waits for its cycle");
            yield return new WaitForSeconds(.55f);
            Check(session.ActiveCans==before+1, "Max upgrade outputs after 3.2 seconds");
            var victim=FindObjectsByType<FactoryCreature>(FindObjectsSortMode.None).First(c=>c.Health>0);
            victim.Hit(999,Vector3.forward);
            yield return new WaitForSeconds(7);
            Check(session.DeliveredThisShift==5 && session.LivingCreatures==4, "Truck replenishes only one missing creature without exceeding quota");
            var motion=FindFirstObjectByType<FactoryProcessingMotion>();
            Check(motion && motion.session==session, "Machine animation is connected to processing cycle");
            before=session.ActiveCans; session.QueueMeat(0);
            yield return new WaitForSeconds(2.24f);
            yield return new WaitForEndOfFrame();
            var display=FindFirstObjectByType<FactoryProcessingDisplay>();
            Check(display && display.content.alpha==1 && Mathf.Abs(display.ShownProgress-session.ProcessingProgress)<.001f,"Processing display is visible and synchronized");
            var iconPose=display.canIcon.localRotation;
            float progress=session.ProcessingProgress;
            Vector3 pose=motion.transform.localPosition;
            Check(progress>.6f && progress<.85f && Mathf.Abs(motion.ShownProgress-progress)<.001f, "Upgraded machine motion follows the actual production progress");
            var grinder=FindObjectsByType<FactoryReceiver>(FindObjectsSortMode.None).First(r=>!r.sellsCans);
            typeof(FactoryReceiver).GetMethod("SendMeat",System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic).Invoke(grinder,new object[]{grinder.meatPath[0],0});
            Check(grinder.ChunksInTransit>0,"Meat is in pipe before shift ends");
            session.QueueMeat(0);
            typeof(FactorySession).GetProperty("Remaining").SetValue(session, .001f);
            yield return null; yield return new WaitForEndOfFrame();
            Check(session.Phase==ShiftPhase.Closing && session.ProcessingProgress==0 && !session.HasProcessingWork, "Shift expiry clears unfinished processing and queue");
            Check(motion.ShownProgress==0, "Shift expiry resets machine pose");
            Check(display.ShownProgress==0 && display.content.alpha==0,"Shift expiry clears processing display");
            Check(grinder.ChunksInTransit==0 && grinder.FallingCount==0,"Shift expiry clears grinder and pipe meat");
            yield return new WaitForSeconds(1);
            Check(session.ActiveCans==before && session.ProcessingProgress==0 && !session.HasProcessingWork, "No animation movement or can output after shift end");
            while(session.LiftDoorOpen<.99f) yield return null;
            session.player.transform.position=session.elevator.position;
            session.player.GetComponent<Rigidbody>().position=session.elevator.position;
            yield return new WaitForSecondsRealtime(1);
            while(session.Phase!=ShiftPhase.Upgrades) yield return null;
            session.NextShiftButton(); yield return new WaitForSeconds(1);
            pos=session.elevator.position+Vector3.forward*4;
            session.player.transform.position=pos;session.player.GetComponent<Rigidbody>().position=pos;
            yield return new WaitForSeconds(1.3f);
            Check(session.ActiveCans==before && !session.HasProcessingWork, "Next shift starts empty without output from discarded work");
            session.QueueMeat(0);yield return new WaitForSeconds(session.ProcessingSeconds+.2f);
            Check(session.ActiveCans==before+1,"Fresh meat produces one can in the new shift");

        }
        void CaptureTruck(string name)
        {
            var go = new GameObject("Delivery check camera");
            var camera = go.AddComponent<Camera>();
            camera.enabled = false;
            camera.transform.position = new Vector3(-11.2f, 2.7f, 24.5f);
            camera.transform.LookAt(new Vector3(-7.3f, 1.8f, 30));
            camera.fieldOfView = 58;
            var rt = new RenderTexture(1000, 750, 24);
            var previous = RenderTexture.active;
            camera.targetTexture = rt; camera.Render(); RenderTexture.active = rt;
            var image = new Texture2D(1000, 750, TextureFormat.RGB24, false);
            image.ReadPixels(new Rect(0, 0, 1000, 750), 0, 0); image.Apply();
            Directory.CreateDirectory("Temp/DeliveryReview");
            File.WriteAllLines("Temp/DeliveryReview/Positions.txt",
                FindObjectsByType<FactoryCreature>(FindObjectsSortMode.None).Select(c =>
                    c.name + " waiting=" + c.WaitingInTruck + " pos=" + c.transform.position +
                    " render=" + c.GetComponentInChildren<SkinnedMeshRenderer>().bounds.center));

            File.WriteAllBytes("Temp/DeliveryReview/" + name + ".png", image.EncodeToPNG());
            RenderTexture.active = previous; camera.targetTexture = null;
            Destroy(image); Destroy(rt); Destroy(go);
        }
    }
}
#endif
