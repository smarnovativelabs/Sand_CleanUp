#if UNITY_EDITOR
using System.Collections;
using System.IO;
using UnityEditor;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using TMPro;

namespace SandstormCleanup.Editor
{
    public sealed class RestartProgressVerification : MonoBehaviour
    {
        const string Phase="RestartProgressTest.Phase",Slot="RestartProgressTest.Slot";
        const string Report="Documentation/Restart Progress Play Verification.txt",Expected="Temp/RestartProgressExpected.json";
        [MenuItem("Sandstorm/Verify Progress across Play Stop and Restart")]
        static void Run()
        {
            if(EditorApplication.isPlaying || UnityEngine.SceneManagement.SceneManager.GetActiveScene().isDirty)return;
            UnityEditor.SceneManagement.EditorSceneManager.OpenScene("Assets/SandstormCleanup/Scenes/City Environment.unity");
            Directory.CreateDirectory("Documentation");
            File.WriteAllText(Report,"Play stop/restart persistence verification\nIsolated save slot; no manual Save call; automatic timer disabled to exercise OnApplicationQuit.\n");
            SessionState.SetString(Slot,"RestartProgressTest-"+System.Guid.NewGuid().ToString("N"));
            SessionState.SetInt(Phase,1);EditorApplication.isPlaying=true;
        }
        [InitializeOnLoadMethod] static void Register()
        {
            EditorApplication.playModeStateChanged-=Changed;
            EditorApplication.playModeStateChanged+=Changed;
        }
        static void Changed(PlayModeStateChange state)
        {
            if(state==PlayModeStateChange.EnteredEditMode && SessionState.GetInt(Phase,0)>1)
                EditorApplication.delayCall+=()=>EditorApplication.isPlaying=true;
        }
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)] static void Setup()
        {
            int phase=SessionState.GetInt(Phase,0);if(phase==0)return;
            var save=FindFirstObjectByType<SaveSystem>();
            save.saveSlot=SessionState.GetString(Slot,"");save.persistence=true;
            save.vacuum.original.player.input.previewTouchControls=true;
            // Freeze gameplay during restore checks so saved Auto ON cannot collect extra sand.
            if(phase>1)save.vacuum.enabled=false;
            new GameObject("Restart persistence verification (editor only)").AddComponent<RestartProgressVerification>();
        }
        static Button AutoButton()
        {
            foreach(var b in FindObjectsByType<Button>(FindObjectsSortMode.None))
            {var label=b.GetComponentInChildren<TMP_Text>();if(label && label.text.StartsWith("AUTO:"))return b;}
            return null;
        }
        void Check(bool pass,string message)
        {
            File.AppendAllText(Report,(pass?"PASS: ":"FAIL: ")+message+"\n");
            if(!pass){SessionState.SetInt(Phase,0);EditorApplication.isPlaying=false;throw new System.Exception(message);}
        }
        IEnumerator Start()
        {
            yield return new WaitForSeconds(.7f);
            var save=FindFirstObjectByType<SaveSystem>();var gun=save.vacuum;
            save.CancelInvoke("Save");int phase=SessionState.GetInt(Phase,0);
            if(phase==1)
            {
                Check(!gun.autoVacuum,"New save defaults Auto OFF.");
                var p=new Vector3(20,0,20);p.y=save.burial.SurfaceHeight(p)+1.4f;save.player.Teleport(p);
                gun.original.player.view.transform.parent.GetComponent<RFPSFull.SmoothMouseLook>().rotationY=-45;
                yield return new WaitForSeconds(.5f);
                var suction=FindFirstObjectByType<CitySuctionButton>();
                var pointer=new PointerEventData(EventSystem.current){pointerId=42};
                double before=save.burial.RemainingMass;
                ExecuteEvents.Execute(suction.gameObject,pointer,ExecuteEvents.pointerDownHandler);
                yield return new WaitForSeconds(1.5f);
                ExecuteEvents.Execute(suction.gameObject,pointer,ExecuteEvents.pointerUpHandler);
                gun.enabled=false;save.burial.Flush();
                Check(gun.Stored>0 && save.burial.RemainingMass<before,"SUCK hold cleaned terrain and filled tank.");
                bool seeded=false;
                foreach(var s in save.surfaces){var bounds=s.GetComponent<Renderer>().bounds;float removed=s.Remove(bounds.center,bounds.size.magnitude+1,10);if(removed>0){gun.Stored+=removed;seeded=true;break;}}
                Check(seeded,"Supplemental mesh mask changed via Remove.");
                var data=new SaveSystem.Data{tank=gun.Stored,burial=save.burial.Capture(),surfaces=new SaveSystem.SurfaceRecord[save.surfaces.Length]};
                for(int i=0;i<save.surfaces.Length;i++)data.surfaces[i]=new SaveSystem.SurfaceRecord{id=save.surfaces[i].id,mask=save.surfaces[i].Capture()};
                File.WriteAllText(Expected,JsonUtility.ToJson(data));
                AutoButton().onClick.Invoke();Check(gun.autoVacuum,"Auto switched ON through HUD before stopping Play.");
                Check(!File.Exists(save.FilePath),"No progress file exists before stop: quit callback must write it.");
                File.AppendAllText(Report,$"Baseline tank={gun.Stored:F4}kg; masks={data.surfaces.Length}.\n");
                SessionState.SetInt(Phase,2);
            }
            else
            {
                Check(File.Exists(save.FilePath),$"Session {phase}: previous Play stop created progress file.");
                var expected=JsonUtility.FromJson<SaveSystem.Data>(File.ReadAllText(Expected));
                Check(Mathf.Abs(expected.tank-gun.Stored)<.001f,$"Session {phase}: tank restored {gun.Stored:F4}kg.");
                Check(JsonUtility.ToJson(expected.burial)==JsonUtility.ToJson(save.burial.Capture()),$"Session {phase}: every terrain change restored exactly.");
                var masks=new System.Collections.Generic.Dictionary<string,string>();foreach(var s in expected.surfaces)masks.Add(s.id,s.mask);
                bool same=masks.Count==save.surfaces.Length;foreach(var s in save.surfaces)same &= masks.TryGetValue(s.id,out var mask)&&mask==s.Capture();
                Check(same,$"Session {phase}: all {masks.Count} surface masks restored exactly.");
                bool on=phase==2;
                Check(gun.autoVacuum==on && AutoButton().GetComponentInChildren<TMP_Text>().text==(on?"AUTO: ON":"AUTO: OFF"),$"Session {phase}: Auto {(on?"ON":"OFF")} restored in gameplay and HUD.");
                if(phase==2){AutoButton().onClick.Invoke();Check(!gun.autoVacuum,"Switched OFF through HUD before second stop.");SessionState.SetInt(Phase,3);}
                else
                {
                    save.persistence=false;SessionState.SetInt(Phase,0);
                    PlayerPrefs.DeleteKey(save.saveSlot+".AutoVacuum");PlayerPrefs.Save();
                    File.AppendAllText(Report,"COMPLETE: three separate Play sessions; two stop/restart cycles passed. Original player save untouched. Editor-only harness adds no player-build cost.\n");
                }
            }
            EditorApplication.isPlaying=false;
        }
    }
}
#endif
