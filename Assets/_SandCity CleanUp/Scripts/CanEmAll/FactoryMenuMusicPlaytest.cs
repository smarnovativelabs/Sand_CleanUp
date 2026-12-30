#if UNITY_EDITOR
using System;
using System.Collections;
using System.IO;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace CanEmAll.Editor
{
    public sealed class FactoryMenuMusicPlaytest : MonoBehaviour
    {
        const string Report = "Temp/MenuMusicPlaytest.txt";
        int originalMusic;
        bool hadPreference;
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Launch()
        {
            if (!File.Exists("Temp/RunMenuMusicPlaytest.flag") || SceneManager.GetActiveScene().name != "MainMenu") return;
            File.Delete("Temp/RunMenuMusicPlaytest.flag");
            var test = new GameObject("Menu music verification").AddComponent<FactoryMenuMusicPlaytest>();
            DontDestroyOnLoad(test.gameObject); File.WriteAllText(Report, "");test.StartCoroutine(test.Guard());
        }
        void Check(bool ok,string text)
        {
            File.AppendAllText(Report,(ok?"PASS: ":"FAIL: ")+text+"\n");if(!ok)throw new Exception(text);
        }
        IEnumerator Guard()
        {
            hadPreference=PlayerPrefs.HasKey("Music");originalMusic=PlayerPrefs.GetInt("Music",1);
            var routine=Run();
            while(true)
            {
                bool more;try{more=routine.MoveNext();}catch(Exception e){File.AppendAllText(Report,e.ToString());break;}
                if(!more)break;yield return routine.Current;
            }
            if(SoundController.instance)SoundController.instance.OnMusicChanged(originalMusic);
            if(!hadPreference)PlayerPrefs.DeleteKey("Music");
        }
        IEnumerator Run()
        {
            yield return new WaitForSecondsRealtime(1);
            var sound=SoundController.instance;var source=sound.bgMusicPlayer;
            sound.OnMusicChanged(1);yield return new WaitForSecondsRealtime(.8f);
            Check(source.clip&&source.clip.length>30&&source.loop&&source.spatialBlend==0,"Original stereo menu track assigned as loop");
            Check(source.isPlaying&&Mathf.Approximately(source.volume,sound.menuMusicVolume),"Menu BGM plays at quiet target volume");
            float t=source.time;sound.OnMusicChanged(1);yield return new WaitForSecondsRealtime(.2f);
            Check(source.time>t,"Repeated music-on does not restart song");
            sound.OnMusicChanged(0);Check(!source.isPlaying,"Music-off stops BGM");
            sound.OnMusicChanged(1);yield return new WaitForSecondsRealtime(.1f);
            Check(source.isPlaying&&source.volume<sound.menuMusicVolume,"Music-on fades in smoothly");
            // Avoid creating game progression while verifying scene transitions.
            SceneManager.sceneLoaded+=DisablePersistence;
            yield return SceneManager.LoadSceneAsync("Can_Em_All");
            yield return null;
            Check(!source.isPlaying,"Main menu music stops on entering gameplay");
            sound.OnMusicChanged(1);Check(!source.isPlaying,"Gameplay music toggle cannot restart menu BGM");
            yield return SceneManager.LoadSceneAsync("MainMenu");
            yield return new WaitForSecondsRealtime(1);
            SceneManager.sceneLoaded-=DisablePersistence;
            Check(SoundController.instance==sound&&source.isPlaying,"Returning to menu resumes existing music source");
            Check(FindObjectsByType<SoundController>(FindObjectsSortMode.None).Length==1,"No duplicate persistent music controllers");
            Check(true,"Menu music verification complete");
        }
        void DisablePersistence(Scene scene,LoadSceneMode mode)
        {
            var session=FindFirstObjectByType<FactorySession>();if(session)session.PersistProgress=false;
        }
        void OnDestroy(){SceneManager.sceneLoaded-=DisablePersistence;}
    }
}
#endif
