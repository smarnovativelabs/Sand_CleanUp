#if UNITY_EDITOR
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.SceneManagement;

namespace CanEmAll.Editor
{
    public sealed class FactoryUIAudioPlaytest : MonoBehaviour
    {
        string report;
        bool originalSound, originalPause;
        float originalTime;
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Launch()
        {
            if (!File.Exists("Temp/RunUIAudioPlaytest.flag")) return;
            File.Delete("Temp/RunUIAudioPlaytest.flag");
            var session = FindFirstObjectByType<FactorySession>(); if (session) session.PersistProgress = false;
            var test = new GameObject("UI audio verification").AddComponent<FactoryUIAudioPlaytest>();
            test.report = "Temp/UIAudio-" + SceneManager.GetActiveScene().name + ".txt";
            File.WriteAllText(test.report, ""); test.StartCoroutine(test.Guard());
        }
        void Check(bool ok, string text)
        {
            File.AppendAllText(report, (ok ? "PASS: " : "FAIL: ") + text + "\n");
            if (!ok) throw new Exception(text);
        }
        IEnumerator Guard()
        {
            var routine = Run();
            while (true)
            {
                bool more;
                try { more = routine.MoveNext(); }
                catch (Exception e) { File.AppendAllText(report, e.ToString()); break; }
                if (!more) break;
                yield return routine.Current;
            }
            if (SoundController.instance) SoundController.instance.isSoundOn = originalSound;
            AudioListener.pause = originalPause; Time.timeScale = originalTime;
        }
        IEnumerator Run()
        {
            yield return new WaitForSecondsRealtime(1);
            originalTime = Time.timeScale; originalPause = AudioListener.pause;
            if (!SoundController.instance) new GameObject("Test sound settings").AddComponent<SoundController>();
            originalSound = SoundController.instance.isSoundOn; SoundController.instance.isSoundOn = true;
            var audio = FindFirstObjectByType<FactoryUIAudio>();
            audio.BindControls();
            var controls = FindObjectsByType<Selectable>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            Check(controls.All(s => s.GetComponents<FactoryUIFeedback>().Length == 1), "All " + controls.Length + " UI controls covered exactly once in " + SceneManager.GetActiveScene().name);
            Check(audio.GetComponentsInChildren<AudioSource>().All(s => s.clip && s.ignoreListenerPause && s.spatialBlend == 0), "UI clips assigned, 2D and audible while gameplay audio is paused");
            var go = new GameObject("Test runtime UI button", typeof(RectTransform), typeof(Button));
            var button = go.GetComponent<Button>(); button.onClick.AddListener(FactoryUIAudio.Click);
            audio.BindControls(); audio.BindControls();
            Time.timeScale = 0; AudioListener.pause = true;
            int clicks = audio.ClickSounds;
            button.onClick.Invoke(); yield return new WaitForEndOfFrame();
            Check(audio.ClickSounds == clicks + 1, "Legacy callback and generic feedback produce one click while paused");
            Check(audio.GetComponentsInChildren<AudioSource>().First(s => s.name == "UI click audio").isPlaying, "Click actually plays with AudioListener.pause");
            yield return null; button.interactable = false; clicks = audio.ClickSounds;
            // Use Button's own submit path: disabled controls should not dispatch onClick.
            button.OnSubmit(new UnityEngine.EventSystems.BaseEventData(UnityEngine.EventSystems.EventSystem.current));
            yield return new WaitForEndOfFrame(); Check(audio.ClickSounds == clicks, "Disabled button stays silent");
            button.interactable = true;
            SoundController.instance.isSoundOn = false; button.onClick.Invoke();
            yield return new WaitForEndOfFrame(); Check(audio.ClickSounds == clicks, "UI respects sound-off");
            SoundController.instance.isSoundOn = true; Destroy(go);
            var session = FindFirstObjectByType<FactorySession>();
            if (session)
            {
                var intro = FindFirstObjectByType<FactoryIntroduction>(); if (intro) intro.enabled = false;
                var flags = BindingFlags.Instance | BindingFlags.NonPublic;
                var levels = (Dictionary<string,int>)typeof(FactorySession).GetField("levels",flags).GetValue(session);
                levels.Clear(); session.GrantCashReward(1000);
                var ui = FindFirstObjectByType<FactoryHUD>().upgradeScreenView; ui.Refresh(session); audio.BindControls();
                var card = ui.cards[0]; var binding = card.button.GetComponent<FactoryUpgradeButton>();
                int rewards = audio.SuccessfulUpgradeSounds; clicks = audio.ClickSounds;
                card.button.onClick.Invoke(); yield return new WaitForEndOfFrame();
                Check(session.Level(binding.upgrade) == 1 && audio.SuccessfulUpgradeSounds == rewards+1 && audio.ClickSounds == clicks, "Successful real upgrade button plays achievement only, once");
                Check(audio.GetComponentsInChildren<AudioSource>().First(s => s.name == "Upgrade achievement audio").isPlaying, "Achievement plays in paused upgrade menu");
                yield return null; rewards = audio.SuccessfulUpgradeSounds;
                levels[binding.upgrade.id] = binding.upgrade.maxLevel;
                Check(!session.Buy(binding.upgrade) && audio.SuccessfulUpgradeSounds == rewards, "Maxed upgrade has no success sound");
                levels.Clear();
                typeof(FactorySession).GetField("<Money>k__BackingField",flags).SetValue(session,0);
                Check(!session.Buy(binding.upgrade) && audio.SuccessfulUpgradeSounds == rewards, "Unaffordable upgrade has no success sound");
                var locked = session.upgrades.FirstOrDefault(u => u.prerequisite);
                session.GrantCashReward(1000);
                if (locked) Check(!session.Buy(locked) && audio.SuccessfulUpgradeSounds == rewards, "Locked upgrade has no success sound");
                SoundController.instance.isSoundOn = false;
                Check(session.Buy(binding.upgrade) && audio.SuccessfulUpgradeSounds == rewards, "Successful upgrade stays silent when sound is disabled");
            }
            Check(true, "UI sound verification complete");
        }
    }
}
#endif
