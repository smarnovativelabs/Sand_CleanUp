#if UNITY_EDITOR
using System.Collections;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using UnityEditor;

namespace SandstormCleanup.Editor
{
    // Explicit opt-in Play Mode check; never included in a player build.
    public sealed class BinPileVerification : MonoBehaviour
    {
        const string Key="SandBinVerificationPhase";
        const string Report="Documentation/Bin Pile Play Verification.txt";
        const string Slot="SandstormCity-bin-pile-test-only";
        VacuumGun vacuum; SaveSystem save; DumpsterZone bin;
        Camera testCamera;
        readonly List<float> frameTimes=new List<float>();
        bool sampling;
        [MenuItem("Sandstorm/Verify Bin Piles (two play sessions)")]
        static void Run()
        {
            if(EditorApplication.isPlaying || UnityEngine.SceneManagement.SceneManager.GetActiveScene().name!="Sand_Miner")
            {Debug.LogWarning("Open Sand_Miner in Edit Mode first.");return;}
            Directory.CreateDirectory("Documentation");
            File.WriteAllText(Report,"Bin pile verification, Unity Editor, "+System.DateTime.Now+"\n");
            SessionState.SetInt(Key,1);EditorApplication.isPlaying=true;
        }
        [InitializeOnLoadMethod]
        static void Register()
        {
            EditorApplication.playModeStateChanged-=Changed;
            EditorApplication.playModeStateChanged+=Changed;
        }
        static void Changed(PlayModeStateChange state)
        {
            if(state==PlayModeStateChange.EnteredEditMode && SessionState.GetInt(Key,0)==2)
                EditorApplication.delayCall+=()=>EditorApplication.isPlaying=true;
        }
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Setup()
        {
            if(SessionState.GetInt(Key,0)==0)return;
            var s=FindFirstObjectByType<SaveSystem>();
            if(!s)return;
            // Before Start/Load: never read or write the player's normal save.
            s.persistence=false;s.saveSlot=Slot;
            var v=FindFirstObjectByType<VacuumGun>();v.autoVacuum=false;v.Stored=0;
            new GameObject("Bin pile verification (editor only)").AddComponent<BinPileVerification>();
        }
        void Check(bool condition,string text)
        {
            File.AppendAllText(Report,(condition?"PASS: ":"FAIL: ")+text+"\n");
            if(!condition){SessionState.SetInt(Key,0);sampling=false;throw new System.Exception(text);}
        }
        void Update(){if(sampling)frameTimes.Add(Time.unscaledDeltaTime*1000);}
        IEnumerator Start()
        {
            yield return new WaitForSeconds(2);
            vacuum=FindFirstObjectByType<VacuumGun>();save=FindFirstObjectByType<SaveSystem>();bin=vacuum.truck.machine;
            Check(bin.DepositedKg==0 && bin.GetComponent<SandBinPile>()==null,"Fresh Play session starts with an empty bin.");
            if(SessionState.GetInt(Key,0)==2)
            {
                save.Load();
                Check(bin.DepositedKg==0 && bin.GetComponent<SandBinPile>()==null,"Next Play session ignores legacy saved bin amounts.");
                Check(Mathf.Abs(vacuum.upgrades.Coins-198000)<5,"Economy still restores independently of piles.");
                File.AppendAllText(Report,"COMPLETE: two actual Play sessions; Android device not connected, editor timing is not mobile performance.\n");
                SessionState.SetInt(Key,0);EditorApplication.isPlaying=false;yield break;
            }
            vacuum.upgrades.Coins=0;
            // Pile growth is calibrated against ten 9,000 kg Gun 1 loads.
            vacuum.upgrades.levels[1]=UpgradeManager.FirstVacuumLevel;
            Check(vacuum.Capacity==9000,"Gun 1 holds 9,000 kg before tank upgrades.");
            save.player.Teleport(bin.transform.position+new Vector3(0,1.5f,-3));
            var look=vacuum.original.player.view.transform.parent.GetComponent<RFPSFull.SmoothMouseLook>();
            look.originalRotation=Quaternion.identity;look.rotationX=0;look.rotationY=-16;
            var originalCamera=vacuum.original.player.view.GetComponent<Camera>();
            testCamera=new GameObject("Pile verification camera").AddComponent<Camera>();
            testCamera.CopyFrom(originalCamera);testCamera.enabled=true;
            // RFPS weapon scripts query Camera.main every frame: retain that camera.
            testCamera.depth=originalCamera.depth+1;originalCamera.cullingMask=0;
            testCamera.transform.position=bin.transform.position+new Vector3(3,6,-5);
            testCamera.transform.LookAt(bin.transform.position+Vector3.up*.8f);
            testCamera.fieldOfView=48;
            yield return new WaitForSeconds(1);
            ScreenCapture.CaptureScreenshot("Documentation/Bin-empty.png");
            yield return new WaitForSeconds(.3f);
            Check(bin.Contains(vacuum.original.player.transform.position),"Player is inside drop-off range.");
            Check(vacuum.DumpTarget==bin,"Reticle selects the bin.");
            var control=FindFirstObjectByType<CitySuctionButton>();
            var pointer=new UnityEngine.EventSystems.PointerEventData(UnityEngine.EventSystems.EventSystem.current){pointerId=41};
            vacuum.Stored=9000;
            yield return new WaitForSeconds(.3f);
            Check(vacuum.Stored==9000,"Aiming alone does not unload.");
            control.OnPointerDown(pointer);sampling=true;
            yield return new WaitForSeconds(1);
            float first=bin.DepositedKg;var mound=bin.transform.Find("Deposited sand pile");
            Check(first>0 && first<9000 && mound,"Holding DUMP creates a partial pile.");
            float firstHeight=mound.localScale.y;
            ScreenCapture.CaptureScreenshot("Documentation/Bin-partial.png");
            look.rotationX=145;
            yield return new WaitForSeconds(.25f);
            Check(vacuum.DumpTarget==bin && bin.DepositedKg>first,"Turning away in range keeps dumping.");
            save.player.Teleport(bin.transform.position+new Vector3(0,1.5f,-bin.radius-2));
            yield return null;
            float remaining=vacuum.Stored;
            yield return new WaitForSeconds(.25f);
            Check(remaining>0 && vacuum.Stored==remaining && !vacuum.DumpHeld,"Leaving range cancels dumping.");
            save.player.Teleport(bin.transform.position+new Vector3(0,1.5f,-3));
            look.rotationX=0;look.rotationY=-16;
            yield return new WaitForSeconds(.6f);
            Check(vacuum.DumpTarget==bin && vacuum.Stored==remaining,"Returning requires a fresh press.");
            control.OnPointerUp(pointer);
            control.OnPointerDown(pointer);
            yield return new WaitForSeconds(5);
            sampling=false;
            control.OnPointerUp(pointer);
            Check(Mathf.Abs(bin.DepositedKg-9000)<1 && vacuum.Stored<.01f,"Full tank transfers 9,000kg exactly once.");
            Check(mound.localScale.y>firstHeight && mound.localScale.y<.65f,"One tank grows the pile gradually, below half its maximum height.");
            Check(Mathf.Abs(vacuum.upgrades.Coins-18000)<1,"Dump rewards exactly 18,000 coins.");
            Check(mound.GetComponent<Collider>()==null,"Pile adds no collider cooking.");
            var mesh=mound.GetComponent<MeshFilter>().sharedMesh;
            Check(mesh.vertexCount==221 && mesh.GetIndexCount(0)==1152,"Merging heaps use one 221-vertex / 384-triangle grid.");
            float earlyValley=mesh.vertices[110].y*mound.localScale.y;
            var pile=bin.GetComponent<SandBinPile>();pile.SetAmount(9000,bin.pileFullAtKg);
            var timer=new System.Diagnostics.Stopwatch();
            long bytes=System.GC.GetAllocatedBytesForCurrentThread();timer.Start();
            for(int i=0;i<10000;i++)pile.SetAmount(1+i%9000,bin.pileFullAtKg);
            timer.Stop();long allocated=System.GC.GetAllocatedBytesForCurrentThread()-bytes;
            pile.SetAmount(9000,bin.pileFullAtKg);
            File.AppendAllText(Report,$"EDITOR warmed pile transform update: 10,000 calls, {timer.Elapsed.TotalMilliseconds:F3}ms total, {allocated} managed bytes. Excludes first mesh/material creation and GPU rendering.\n");
            timer.Reset();bytes=System.GC.GetAllocatedBytesForCurrentThread();timer.Start();
            for(int i=0;i<1000;i++)pile.SetAmount((i%2==0?.1f:.9f)*bin.pileFullAtKg,bin.pileFullAtKg);
            timer.Stop();allocated=System.GC.GetAllocatedBytesForCurrentThread()-bytes;
            File.AppendAllText(Report,$"EDITOR forced shape rebuild: 1,000 updates, {timer.Elapsed.TotalMilliseconds:F3}ms total ({timer.Elapsed.TotalMilliseconds/1000:F4}ms/update), {allocated} managed bytes. Includes vertices/normals/bounds, excludes GPU.\n");
            pile.SetAmount(9000,bin.pileFullAtKg);
            ScreenCapture.CaptureScreenshot("Documentation/Bin-one-tank.png");
            frameTimes.Sort();float sum=0;foreach(float t in frameTimes)sum+=t;
            File.AppendAllText(Report,$"EDITOR dump sample: {frameTimes.Count} frames, mean {sum/frameTimes.Count:F2}ms, p95 {frameTimes[Mathf.Min(frameTimes.Count-1,(int)(frameTimes.Count*.95f))]:F2}ms. Includes scene, VFX, editor, screenshots; not isolated pile cost.\n");
            Check(bin.pileFullAtKg==90000,"Bin uses ten Gun 1 tanks (90,000kg) to reach full size.");
            float previousHeight=mound.localScale.y;
            for(int tank=2;tank<=11;tank++)
            {
                vacuum.Stored=9000;
                control.OnPointerDown(pointer);
                float deadline=Time.realtimeSinceStartup+15;
                while(vacuum.Stored>.01f && Time.realtimeSinceStartup<deadline)yield return null;
                control.OnPointerUp(pointer);
                Check(vacuum.Stored<.01f && Mathf.Abs(bin.DepositedKg-tank*9000)<5,$"Manual dump accepts tank {tank}; total {bin.DepositedKg:F0}kg.");
                if(tank<=10)Check(mound.localScale.y>previousHeight,$"All three peaks grow further after tank {tank}.");
                if(tank==5)
                {
                    Check(mesh.vertices[110].y*mound.localScale.y>earlyValley+.2f,"Sand fills the valley between heaps by five tanks.");
                    ScreenCapture.CaptureScreenshot("Documentation/Bin-five-tanks.png");
                }
                if(tank==10)
                {
                    Check(Mathf.Abs(mound.localScale.y-1.3f)<.001f,"Ten tanks reach full visual height.");
                    ScreenCapture.CaptureScreenshot("Documentation/Bin-ten-tanks.png");
                }
                if(tank==11)
                {
                    Check(Mathf.Abs(mound.localScale.y-previousHeight)<.001f,"Extra tank leaves full visual size capped.");
                    Check(Mathf.Abs(vacuum.upgrades.Coins-198000)<5,"Eleventh tank still awards coins: 198,000 total.");
                    ScreenCapture.CaptureScreenshot("Documentation/Bin-eleven-tanks.png");
                }
                File.AppendAllText(Report,$"Tank {tank}: mound vertical scale {mound.localScale.y:F3}m.\n");
                previousHeight=mound.localScale.y;
                yield return new WaitForSeconds(.3f);
            }
            save.persistence=true;save.Save();save.persistence=false;
            var data=JsonUtility.FromJson<SaveSystem.Data>(File.ReadAllText(save.FilePath));
            Check(data.bins==null || data.bins.Length==0,"New save omits deposited piles.");
            // Simulate the previous persistent-bin format to check compatibility next session.
            data.bins=new[]{new SaveSystem.BinRecord{id=bin.SaveId,kilograms=9000}};
            File.WriteAllText(save.FilePath,JsonUtility.ToJson(data));
            yield return new WaitForSeconds(1);
            SessionState.SetInt(Key,2);EditorApplication.isPlaying=false;
        }
    }
}
#endif
