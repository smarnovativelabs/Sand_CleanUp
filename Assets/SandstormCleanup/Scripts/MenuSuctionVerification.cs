#if UNITY_EDITOR
using System.Collections;
using System.IO;
using UnityEditor;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using TMPro;

namespace SandstormCleanup.Editor
{
    public sealed class MenuSuctionVerification : MonoBehaviour
    {
        const string Active="MenuSuctionTest.Active",Slot="MenuSuctionTest.Slot";
        const string Report="Documentation/Menu Suction Play Verification.txt";
        [MenuItem("Sandstorm/Verify Menu and Hold Suction")]
        static void Run()
        {
            SessionState.SetBool("MenuSuctionTest.Progress",false);Begin();
        }
        [MenuItem("Sandstorm/Verify Cleaning Progress through Main Menu")]
        static void RunProgress()
        {
            SessionState.SetBool("MenuSuctionTest.Progress",true);Begin();
        }
        static void Begin()
        {
            if(EditorApplication.isPlaying)return;
            if(SceneManager.GetActiveScene().isDirty){Debug.LogWarning("Save the open scene before this test.");return;}
            Directory.CreateDirectory("Documentation");File.WriteAllText(Report,"Main menu / hold suction Play Mode verification\n");
            SessionState.SetString(Slot,"MenuSuctionTest-"+System.Guid.NewGuid().ToString("N"));
            SessionState.SetBool(Active,true);
            UnityEditor.SceneManagement.EditorSceneManager.OpenScene("Assets/_Can Em All/Scenes/MainMenu.unity");
            EditorApplication.isPlaying=true;
        }
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void Setup()
        {
            if(!SessionState.GetBool(Active,false))return;
            SceneManager.sceneLoaded-=Prepare;SceneManager.sceneLoaded+=Prepare;
            var go=new GameObject("Menu suction verification (editor only)");
            DontDestroyOnLoad(go);go.AddComponent<MenuSuctionVerification>();
        }
        static void Prepare(Scene scene,LoadSceneMode mode)
        {
            if(scene.name!="City Environment")return;
            var save=FindFirstObjectByType<SaveSystem>();
            save.saveSlot=SessionState.GetString(Slot,"");save.persistence=true;
            save.vacuum.original.player.input.previewTouchControls=true;
        }
        void Check(bool pass,string message)
        {
            File.AppendAllText(Report,(pass?"PASS: ":"FAIL: ")+message+"\n");
            if(!pass){Finish();throw new System.Exception(message);}
        }
        void Finish()
        {
            var save=FindFirstObjectByType<SaveSystem>();if(save)save.persistence=false;
            SceneManager.sceneLoaded-=Prepare;
            PlayerPrefs.DeleteKey(SessionState.GetString(Slot,"")+".AutoVacuum");PlayerPrefs.Save();
            SessionState.SetBool(Active,false);EditorApplication.isPlaying=false;
        }
        IEnumerator EnterFromMenu()
        {
            float deadline=Time.realtimeSinceStartup+45;
            while((!MainMenu.instance || !LaunchInternetGate.HasConnection || !MainMenu.instance.playButton.activeInHierarchy) && Time.realtimeSinceStartup<deadline)yield return null;
            Check(MainMenu.instance && LaunchInternetGate.HasConnection,"Main menu launch flow is ready.");
            yield return new WaitForSeconds(2);
            var menu=MainMenu.instance;
            if(menu.qualityPanel && menu.qualityPanel.activeSelf)menu.OnCloseQltyPnael();
            var button=menu.playButton.GetComponent<Button>();
            if(!button)button=menu.playButton.GetComponentInChildren<Button>();
            Check(button,"Main menu Play button exists.");
            button.onClick.Invoke();
            deadline=Time.realtimeSinceStartup+45;
            while(SceneManager.GetActiveScene().name!="City Environment" && Time.realtimeSinceStartup<deadline)yield return null;
            Check(SceneManager.GetActiveScene().name=="City Environment","Actual main menu Play button loads City Environment.");
            yield return new WaitForSeconds(1);
        }
        static Button AutoButton()
        {
            foreach(var b in FindObjectsByType<Button>(FindObjectsSortMode.None))
            {var t=b.GetComponentInChildren<TMP_Text>();if(t && t.text.StartsWith("AUTO:"))return b;}
            return null;
        }
        IEnumerator Start()
        {
            yield return EnterFromMenu();
            var save=FindFirstObjectByType<SaveSystem>();var gun=save.vacuum;
            gun.original.player.input.previewTouchControls=true;
            Check(!gun.autoVacuum,"Fresh gameplay entered through menu starts Auto OFF.");
            var p=new Vector3(20,0,20);p.y=save.burial.SurfaceHeight(p)+1.4f;
            save.player.Teleport(p);
            gun.original.player.view.transform.parent.GetComponent<RFPSFull.SmoothMouseLook>().rotationY=-45;
            gun.Stored=0;
            yield return new WaitForSeconds(.5f);
            var view=gun.original.player.view.transform;
            Check(Physics.Raycast(view.position,view.forward,out var hit,gun.Range,gun.QueryMask,QueryTriggerInteraction.Ignore) && hit.collider.GetComponent<DeepSandBurial>(),"Aim hits reachable deep sand.");
            Check(!gun.NearestBin().Contains(gun.original.player.transform.position),"Hold test is away from automatic drop-off range.");
            Check(gun.Stored==0,$"Auto OFF does not clean without holding SUCK (stored={gun.Stored}, auto={gun.autoVacuum}, held={gun.touchHeld}).");
            var suction=FindFirstObjectByType<CitySuctionButton>();
            var pointer=new PointerEventData(EventSystem.current){pointerId=41};
            double mass=save.burial.RemainingMass;
            ExecuteEvents.Execute(suction.gameObject,pointer,ExecuteEvents.pointerDownHandler);
            yield return new WaitForSeconds(1.5f);
            Check(gun.touchHeld && gun.Stored>0 && save.burial.RemainingMass<mass,"Holding SUCK removes sand and fills the tank through normal gameplay Update.");
            float held=gun.Stored;
            ExecuteEvents.Execute(suction.gameObject,pointer,ExecuteEvents.pointerUpHandler);
            yield return null;
            Check(!gun.touchHeld && !gun.original.SandSuction && gun.State!=VacuumGun.Mode.Suction,"Release clears held input and stops suction by the next frame.");
            yield return new WaitForSeconds(.6f);
            Check(Mathf.Abs(gun.Stored-held)<.001f,"No extra sand is collected after release.");
            ExecuteEvents.Execute(suction.gameObject,pointer,ExecuteEvents.pointerDownHandler);
            yield return new WaitForSeconds(.3f);
            ExecuteEvents.Execute(suction.gameObject,pointer,ExecuteEvents.pointerExitHandler);
            yield return null;held=gun.Stored;
            yield return new WaitForSeconds(.3f);
            Check(!gun.touchHeld && Mathf.Abs(gun.Stored-held)<.001f,"Dragging off SUCK also stops collection.");
            if(SessionState.GetBool("MenuSuctionTest.Progress",false))
            {
                yield return VerifyProgress(save,hit.point);
                Finish();yield break;
            }
            AutoButton().onClick.Invoke();Check(gun.autoVacuum,"Auto button turns ON before returning to menu.");
            FindFirstObjectByType<CityHUD>().ReturnToMainMenu();
            yield return EnterFromMenu();
            gun=FindFirstObjectByType<VacuumGun>();
            Check(gun.autoVacuum && AutoButton().GetComponentInChildren<TMP_Text>().text=="AUTO: ON","Main menu -> Play restores saved ON.");
            AutoButton().onClick.Invoke();Check(!gun.autoVacuum,"Auto button turns OFF before returning to menu.");
            FindFirstObjectByType<CityHUD>().ReturnToMainMenu();
            yield return EnterFromMenu();
            gun=FindFirstObjectByType<VacuumGun>();
            Check(!gun.autoVacuum && AutoButton().GetComponentInChildren<TMP_Text>().text=="AUTO: OFF","Main menu -> Play restores saved OFF.");
            File.AppendAllText(Report,"COMPLETE: actual menu Play callbacks, hold/release/exit events, ON and OFF scene round-trips passed. Isolated save slot used.\n");
            Finish();
        }
        IEnumerator VerifyProgress(SaveSystem save,Vector3 cleanedPoint)
        {
            const string progressReport="Documentation/Cleaning Progress Menu Verification.txt";
            File.WriteAllText(progressReport,"Cleaning and tank persistence via actual main menu Play\n");
            // Also seed one mesh-surface mask to verify its independent persistence path.
            SandSurface surface=null;
            foreach(var candidate in save.surfaces)
            {
                var bounds=candidate.GetComponent<Renderer>().bounds;
                float removed=candidate.Remove(bounds.center,bounds.size.magnitude+1,10);
                if(removed>0){surface=candidate;save.vacuum.Stored+=removed;break;}
            }
            Check(surface,"Supplemental mesh surface cleaning changes its mask.");
            save.burial.Flush();
            float tank=save.vacuum.Stored,height=save.burial.SurfaceHeight(cleanedPoint);
            string terrain=JsonUtility.ToJson(save.burial.Capture());
            double removedMass=save.burial.InitialMass-save.burial.RemainingMass;
            var masks=new System.Collections.Generic.Dictionary<string,string>();
            foreach(var s in save.surfaces)masks[s.id]=s.Capture();
            Check(tank>0 && removedMass>0,"Real SUCK-hold gameplay produced nonzero tank and terrain cleaning progress.");
            File.AppendAllText(progressReport,$"Before menu: tank={tank:F4}kg, terrain removed={removedMass:F4}kg, sampled height={height:F4}m; {masks.Count} surface masks captured.\n");
            for(int trip=1;trip<=2;trip++)
            {
                string path=save.FilePath;
                FindFirstObjectByType<CityHUD>().ReturnToMainMenu();
                Check(File.Exists(path),"Returning to main menu writes the progress save.");
                yield return EnterFromMenu();
                save=FindFirstObjectByType<SaveSystem>();
                bool sameTank=Mathf.Abs(save.vacuum.Stored-tank)<.001f;
                bool sameTerrain=JsonUtility.ToJson(save.burial.Capture())==terrain;
                bool sameMasks=save.surfaces.Length==masks.Count;
                foreach(var s in save.surfaces)sameMasks &= masks.TryGetValue(s.id,out var mask) && mask==s.Capture();
                bool sameHeight=Mathf.Abs(save.burial.SurfaceHeight(cleanedPoint)-height)<.01f;
                Check(sameTank && sameTerrain && sameMasks && sameHeight,$"Menu round-trip {trip} preserves tank, every terrain change, surface masks and dune height.");
                File.AppendAllText(progressReport,$"PASS round-trip {trip}: tank={save.vacuum.Stored:F4}kg; terrain snapshot identical; all {masks.Count} masks identical; height={save.burial.SurfaceHeight(cleanedPoint):F4}m.\n");
            }
            File.AppendAllText(progressReport,"COMPLETE: two main menu -> Play round-trips passed. Terrain cleaned by SUCK hold; one supplemental mesh mask seeded via Remove. Original player save untouched.\n");
            File.AppendAllText(Report,"COMPLETE: hold/release and cleaning/tank menu persistence passed.\n");
        }
    }
}
#endif
