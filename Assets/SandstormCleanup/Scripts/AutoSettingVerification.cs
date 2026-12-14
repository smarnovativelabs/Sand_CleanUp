#if UNITY_EDITOR
using System.Collections;
using System.IO;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;
using TMPro;

namespace SandstormCleanup.Editor
{
    public sealed class AutoSettingVerification : MonoBehaviour
    {
        const string Phase="AutoSettingVerification.Phase",SlotKey="AutoSettingVerification.Slot";
        const string Report="Documentation/Auto Setting Play Verification.txt";
        [MenuItem("Sandstorm/Verify Auto Setting (three play sessions)")]
        static void Run()
        {
            if(EditorApplication.isPlaying)return;
            var scene=UnityEngine.SceneManagement.SceneManager.GetActiveScene();
            if(scene.name!="City Environment")
            {
                if(scene.isDirty){Debug.LogWarning("Save your open scene before running the Auto setting test.");return;}
                UnityEditor.SceneManagement.EditorSceneManager.OpenScene("Assets/SandstormCleanup/Scenes/City Environment.unity");
            }
            Directory.CreateDirectory("Documentation");
            File.WriteAllText(Report,"Auto setting three-session Play Mode verification\n");
            SessionState.SetString(SlotKey,"AutoSettingTest-"+System.Guid.NewGuid().ToString("N"));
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
            if(SessionState.GetInt(Phase,0)==0)return;
            var save=FindFirstObjectByType<SaveSystem>();
            save.saveSlot=SessionState.GetString(SlotKey,"");
            save.persistence=true;
            new GameObject("Auto setting verification (editor only)").AddComponent<AutoSettingVerification>();
        }
        void Check(bool passed,string text)
        {
            File.AppendAllText(Report,(passed?"PASS: ":"FAIL: ")+text+"\n");
            if(!passed){SessionState.SetInt(Phase,0);EditorApplication.isPlaying=false;throw new System.Exception(text);}
        }
        IEnumerator Start()
        {
            yield return new WaitForSeconds(.5f);
            var save=FindFirstObjectByType<SaveSystem>();var gun=save.vacuum;
            save.CancelInvoke("Save"); // This test needs only the preference, not terrain snapshots.
            Button auto=null;
            foreach(var button in FindObjectsByType<Button>(FindObjectsSortMode.None))
            {var label=button.GetComponentInChildren<TMP_Text>();if(label && label.text.StartsWith("AUTO:")){auto=button;break;}}
            Check(auto,"Auto HUD button exists.");
            var text=auto.GetComponentInChildren<TMP_Text>();
            int phase=SessionState.GetInt(Phase,0);
            if(phase==1)
            {
                Check(!PlayerPrefs.HasKey(save.saveSlot+".AutoVacuum") && !gun.autoVacuum && text.text=="AUTO: OFF","Fresh setting defaults OFF in gameplay and HUD.");
                auto.onClick.Invoke();
                Check(gun.autoVacuum && text.text=="AUTO: ON" && PlayerPrefs.GetInt(save.saveSlot+".AutoVacuum",-1)==1,"HUD button switches ON and immediately saves ON.");
                SessionState.SetInt(Phase,2);
            }
            else if(phase==2)
            {
                Check(gun.autoVacuum && text.text=="AUTO: ON","Second Play session restores ON in gameplay and HUD.");
                auto.onClick.Invoke();
                Check(!gun.autoVacuum && text.text=="AUTO: OFF" && PlayerPrefs.GetInt(save.saveSlot+".AutoVacuum",-1)==0,"HUD button switches OFF and immediately saves OFF.");
                SessionState.SetInt(Phase,3);
            }
            else
            {
                Check(!gun.autoVacuum && text.text=="AUTO: OFF","Third Play session restores OFF in gameplay and HUD.");
                PlayerPrefs.DeleteKey(save.saveSlot+".AutoVacuum");PlayerPrefs.Save();
                File.AppendAllText(Report,"COMPLETE: three Play sessions passed; isolated test preference removed. User save/settings untouched.\n");
                SessionState.SetInt(Phase,0);
            }
            save.persistence=false;
            EditorApplication.isPlaying=false;
        }
    }
}
#endif
