#if UNITY_EDITOR
using System;
using System.Collections;
using System.IO;
using System.Linq;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace CanEmAll.Editor
{
    // Opt-in integration check: create Temp/RunShiftPlaytest.flag, then play the factory scene.
    public sealed class FactoryShiftPlaytest : MonoBehaviour
    {
        FactorySession session;
        string report = "";
        Vector3 authoredDoorPosition, authoredDoorScale;
        bool sawStagedCargo, sawClosingCargo, sawClosedDeparture;
        bool truckHeldDuringClosure = true;
        DeliveryPhase previousDelivery;
        Vector3 previousTruck;
        void Update()
        {
            if (!session || !session.truck) return;
            var state = session.DeliveryState;
            if (state == DeliveryPhase.Unloading && session.CargoDoorOpen > .1f && session.CargoDoorOpen < .9f)
            {
                sawStagedCargo |= session.StagedCreatures > 0 &&
                    FindObjectsByType<FactoryCreature>(FindObjectsSortMode.None).Any(c => c.WaitingInTruck && c.transform.IsChildOf(session.truck));
                if (session.CargoDoorOpen > .8f && !File.Exists("Temp/DeliveryReview/CargoReadyVerified.png")) CaptureTruck("CargoReadyVerified");
            }
            if (state == DeliveryPhase.ClosingCargo)
            {
                sawClosingCargo = true;
                if (previousDelivery == DeliveryPhase.ClosingCargo)
                    truckHeldDuringClosure &= Vector3.Distance(previousTruck, session.truck.position) < .0001f;
            }
            if (state == DeliveryPhase.DrivingOut)
            {
                sawClosedDeparture |= session.CargoDoorOpen == 0;
                truckHeldDuringClosure &= session.CargoDoorOpen == 0;
                if (!File.Exists("Temp/DeliveryReview/ClosedDeparture.png")) CaptureTruck("ClosedDeparture");
            }
            previousTruck = session.truck.position; previousDelivery = state;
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
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Launch()
        {
            const string flag = "Temp/RunShiftPlaytest.flag";
            if (!File.Exists(flag)) return;
            File.Delete(flag);
            var s = FindFirstObjectByType<FactorySession>();
            if (!s) return;
            s.PersistProgress = false;
            var runner = new GameObject("Shift loop integration check").AddComponent<FactoryShiftPlaytest>();
            runner.session = s; runner.StartCoroutine(runner.Guarded());
        }
        void Check(bool value, string message)
        {
            if (!value) throw new Exception(message);
            report += "PASS: " + message + "\n";
        }
        IEnumerator Guarded()
        {
            var run = Run();
            while (true)
            {
                bool next;
                try { next = run.MoveNext(); }
                catch (Exception e) { report += "FAIL: " + e; break; }
                if (!next) break;
                yield return run.Current;
            }
            File.WriteAllText("Temp/ShiftPlaytest.txt", report);
            Debug.Log(report);
        }
        void Move(Vector3 position)
        {
            session.player.transform.position = position;
            var body = session.player.GetComponent<Rigidbody>();
            body.position = position; body.linearVelocity = Vector3.zero;
            Physics.SyncTransforms();
        }
        void VerifyRenderedEmission()
        {
            var go = new GameObject("Emission comparison camera");
            var camera = go.AddComponent<Camera>(); camera.enabled = false;
            camera.transform.position = new Vector3(-3, 2, 22);
            camera.transform.LookAt(new Vector3(0, 6, 8)); camera.fieldOfView = 75;
            camera.GetUniversalAdditionalCameraData().renderPostProcessing = true;
            var rt = new RenderTexture(640, 360, 24, RenderTextureFormat.ARGBHalf);
            var previous = RenderTexture.active; camera.targetTexture = rt;
            var textures = new Texture2D[2];
            var saved = new System.Collections.Generic.List<MaterialPropertyBlock>();
            for(int pass=0;pass<2;pass++)
            {
                if(pass==1) foreach(var renderer in session.shiftLampRenderers)
                    for(int i=0;i<renderer.sharedMaterials.Length;i++)
                    {
                        var block = new MaterialPropertyBlock(); renderer.GetPropertyBlock(block,i); saved.Add(block);
                        renderer.SetPropertyBlock(null,i);
                    }
                camera.Render(); RenderTexture.active = rt;
                var texture = new Texture2D(640,360,TextureFormat.RGBAFloat,false,true);
                texture.ReadPixels(new Rect(0,0,640,360),0,0);texture.Apply();textures[pass]=texture;
                var png = new Texture2D(640,360,TextureFormat.RGB24,false);
                png.SetPixels(texture.GetPixels());png.Apply();
                Directory.CreateDirectory("Temp/LightingReview");
                File.WriteAllBytes("Temp/LightingReview/"+(pass==0?"Gameplay":"AuthoredMaterials")+".png",png.EncodeToPNG());
                Destroy(png);
            }
            int at=0;
            foreach(var renderer in session.shiftLampRenderers)
                for(int i=0;i<renderer.sharedMaterials.Length;i++) renderer.SetPropertyBlock(saved[at++],i);
            var a=textures[0].GetPixels();var b=textures[1].GetPixels();float max=0;
            for(int i=0;i<a.Length;i++) max=Mathf.Max(max,Mathf.Abs(a[i].r-b[i].r),Mathf.Abs(a[i].g-b[i].g),Mathf.Abs(a[i].b-b[i].b));
            RenderTexture.active=previous;camera.targetTexture=null;
            foreach(var t in textures)Destroy(t);Destroy(rt);Destroy(go);
            Check(max<.005f,"Gameplay emission matches authored-material render with Bloom; max pixel difference "+max);
        }
        void CheckLiftEmission(bool on)
        {
            Check(session.liftLight.enabled == on, "Lift light " + (on ? "ON at arrival" : "OFF before arrival"));
            var renderer = session.liftLampRenderer;
            Check(renderer != null, "Lift emission renderer assigned");
            var block = new MaterialPropertyBlock();
            for (int i = 0; i < renderer.sharedMaterials.Length; i++)
            {
                var material = renderer.sharedMaterials[i];
                if (!material || !material.HasProperty("_EmissionColor") || material.GetColor("_EmissionColor").maxColorComponent <= 0) continue;
                renderer.GetPropertyBlock(block, i);
                Check(block.GetVector("_EmissionColor") == (Vector4)(on ? material.GetColor("_EmissionColor") : Color.black),
                    "Lift " + material.name + " emission " + (on ? "ON" : "OFF"));
            }
        }
        void CheckEmission(bool on)
        {
            var block = new MaterialPropertyBlock();
            foreach (var renderer in session.shiftLampRenderers)
                for (int i = 0; i < renderer.sharedMaterials.Length; i++)
                {
                    var material = renderer.sharedMaterials[i];
                    if (!material || !material.HasProperty("_EmissionColor") || material.GetColor("_EmissionColor").maxColorComponent <= 0) continue;
                    renderer.GetPropertyBlock(block, i);
                    Check(block.GetVector("_EmissionColor") == (Vector4)(on ? material.GetColor("_EmissionColor") : Color.black),
                        renderer.name + " / " + material.name + " emission " + (on ? "ON" : "OFF"));
                }
        }
        IEnumerator Run()
        {
            authoredDoorPosition = session.liftDoor.localPosition; authoredDoorScale = session.liftDoor.localScale;
            yield return null;
            Check(session.Phase == ShiftPhase.Upgrades && Time.timeScale == 0, "Initial upgrades freeze timer");
            var levels = (System.Collections.IDictionary)typeof(FactorySession).GetField("levels", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance).GetValue(session);
            levels.Clear();
            session.shiftSeconds = 60; session.shiftCreatureLimit = 2;
            session.liftArrivalSeconds = .2f; session.liftTravelSeconds = .2f; session.doorSpeed = 5;
            session.deliveryDoorSeconds = .1f; session.truckTravelSeconds = .1f; session.truckUnloadSeconds = .1f; session.waveInterval = .1f;
            session.NextShiftButton();
            Check(session.Phase == ShiftPhase.LiftTravel && session.player.input.Blocked, "Continue starts blocked lift travel");
            yield return new WaitForSeconds(1);
            Check(session.Phase == ShiftPhase.AwaitingExit && session.DeliveredThisShift == 0, "No shift or delivery before exit");
            float remaining = session.Remaining;
            yield return new WaitForSeconds(.3f);
            Check(session.Remaining == remaining, "Waiting in cabin does not spend shift time");
            Check(session.shiftLights.All(l => !l || l == session.liftLight || l.intensity == 0), "Factory stays dark while player waits in open lift");
            Check(RenderSettings.ambientMode == AmbientMode.Skybox, "Factory uses Skybox environment lighting while closed");
            Check(session.liftLight.enabled && session.LiftDoorOpen >= .99f, "Cabin stays lit with door fully open");
            Check(!session.player.input.Blocked, "Player can look and move after door opens");
            Move(session.liftExitThreshold.position - Vector3.forward * .25f);
            yield return null;
            Check(session.Phase == ShiftPhase.AwaitingExit, "Inside threshold does not start shift");
            Move(session.elevator.position + Vector3.forward * 4);
            yield return new WaitForSeconds(1.5f);
            Check(session.Phase == ShiftPhase.Working && session.Remaining < session.shiftSeconds, "Exiting cabin starts timer");
            Check(session.shiftLights.Any(l => l && l.intensity > 0), "Exit switches factory lights on");
            Check(LightmapSettings.lightmaps[0].lightmapColor == session.workingLightmap, "Exit restores supplied day_Start bake");
            Check(RenderSettings.ambientMode == AmbientMode.Flat, "Exit switches environment lighting back to Color");
            CheckEmission(true);
            VerifyRenderedEmission();
            Check(session.LiftDoorOpen == 0, "Door closes after player clears threshold");
            Check(session.LivingCreatures == 1 && session.DeliveredThisShift == 1, "Truck delivers initial capacity of one");
            Check(session.truck.name == "Creature_Delivery_Truck" && session.truck.gameObject.activeInHierarchy, "Requested delivery truck is active");
            Check(!session.truckDoor.IsChildOf(session.truck), "Factory shutter stays attached to building");
            Check(session.DeliveryDoorOpen == 1, "Shutter stays fully open while truck occupies bay");
            var creature = FindObjectsByType<FactoryCreature>(FindObjectsSortMode.None).First(c => c.Health > 0);
            creature.Hit(999, Vector3.forward);
            yield return new WaitForSeconds(3);
            Check(session.LivingCreatures == 1 && session.DeliveredThisShift == 2, "Truck replenishes a knocked-out creature");
            creature = FindObjectsByType<FactoryCreature>(FindObjectsSortMode.None).First(c => c.Health > 0);
            creature.Hit(999, Vector3.forward);
            yield return new WaitForSeconds(3);
            Check(session.LivingCreatures == 0 && session.DeliveredThisShift == 2, "Delivery quota is never exceeded");
            Check(session.DeliveryState == DeliveryPhase.Idle && session.DeliveryDoorOpen == 0, "Truck leaves and shutter closes after delivery");
            Check(sawStagedCargo, "Creatures already occupy cargo while shutter opens");
            Check(sawClosingCargo && truckHeldDuringClosure, "Truck waits stationary for cargo shutter to close fully");
            Check(sawClosedDeparture, "Truck departs only with cargo shutter fully closed");
            var grinder = FindObjectsByType<FactoryReceiver>(FindObjectsSortMode.None).First(r => !r.sellsCans);
            var funnel = FindObjectsByType<FactoryReceiver>(FindObjectsSortMode.None).First(r => r.sellsCans);
            int cash = session.Money;
            session.QueueMeat(0);
            typeof(FactorySession).GetProperty("Remaining").SetValue(session, .001f);
            yield return null; yield return null;
            Check(session.Phase == ShiftPhase.Closing && grinder.RollerSpeed == 0, "Shift expiry immediately stops cutters");
            CheckLiftEmission(false);
            Check(session.LiftDoorOpen == 0, "Lift remains closed before arrival");
            int cans = session.ActiveCans, processed = session.Processed;
            Check(!grinder.Accept(creature.GetComponent<FactoryItem>()), "Closed grinder refuses new corpses");
            yield return new WaitForSeconds(.4f);
            Check(session.ActiveCans == cans && session.Processed == processed && session.Queued == 0, "Closing clears queued meat without canning");
            Check(session.Money == cash, "No cash from expiry or processing");
            var can = session.SpawnCan();
            Check(funnel.Accept(can) && session.Money == cash + 1, "Funnel pays while shift is closed");
            Check(!funnel.Accept(can) && session.Money == cash + 1, "Same can cannot pay twice");
            Check(LightmapSettings.lightmaps[0].lightmapColor == session.closedLightmap, "Closing uses supplied Day_End bake");
            Check(RenderSettings.ambientMode == AmbientMode.Skybox, "Closing switches environment lighting to Skybox");
            CheckEmission(false);
            CheckLiftEmission(true);
            Check(session.LiftDoorOpen > 0, "Lift opens after arrival while hall remains dark");
            int day = session.Day;
            Move(session.elevator.position);
            yield return new WaitForSeconds(.1f);
            Check(session.Phase == ShiftPhase.Returning, "Walking into cabin starts return trip");
            yield return new WaitForSecondsRealtime(1);
            Check(session.Phase == ShiftPhase.Upgrades && session.Day == day + 1, "Return trip opens next shift upgrades exactly once");
            session.NextShiftButton();
            yield return new WaitForSeconds(1);
            Move(session.elevator.position + Vector3.forward * 4);
            yield return new WaitForSeconds(1.5f);
            Check(session.Phase == ShiftPhase.Working && session.DeliveredThisShift == 1, "Second shift resets quota on exit");
            yield return new WaitForSeconds(session.ProcessingSeconds + .2f);
            Check(session.Queued == 0 && session.ActiveCans == cans, "Next shift has no leftover production");
            Check(session.liftDoor.localPosition == authoredDoorPosition && session.liftDoor.localScale == authoredDoorScale, "Lift door authored position and scale including Z remain unchanged");
        }
    }
}
#endif
