using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace CanEmAll
{
    // Persistent, unpaused UI channel shared by menus, settings and the factory HUD.
    public sealed class FactoryUIAudio : MonoBehaviour
    {
        static FactoryUIAudio instance;
        AudioSource clickSource, rewardSource, shiftEndSource;
        AudioClip switchOn, switchOff;
        float nextScan;
        int pendingClick = -1, feedbackFrame = -1;
        public int SuccessfulUpgradeSounds { get; private set; }
        public int ClickSounds { get; private set; }
        public int ShiftEndSounds { get; private set; }
        bool SoundEnabled => SoundController.instance ? SoundController.instance.isSoundOn : PlayerPrefs.GetInt("Sound", 1) == 1;
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatic() => instance = null;
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void Bootstrap()
        {
            if (!instance) new GameObject("UI Audio").AddComponent<FactoryUIAudio>();
        }
        void Awake()
        {
            if (instance && instance != this) { Destroy(gameObject); return; }
            instance = this; DontDestroyOnLoad(gameObject);
            clickSource = Source("UI click audio", "FactoryAudio/UI Click", .32f);
            switchOn = Resources.Load<AudioClip>("FactoryAudio/Switch On");
            switchOff = Resources.Load<AudioClip>("FactoryAudio/Switch Off");
            rewardSource = Source("Upgrade achievement audio", "FactoryAudio/Upgrade Success", .45f);
            shiftEndSource = Source("Shift completion audio", "FactoryAudio/Shift Complete", .5f);
            SceneManager.sceneLoaded += SceneLoaded;
        }
        AudioSource Source(string name, string resource, float volume)
        {
            var go = new GameObject(name); go.transform.SetParent(transform, false);
            var source = go.AddComponent<AudioSource>(); source.playOnAwake = false;
            source.spatialBlend = 0; source.ignoreListenerPause = true; source.priority = 32;
            source.clip = Resources.Load<AudioClip>(resource); source.volume = volume;
            return source;
        }
        void SceneLoaded(Scene scene, LoadSceneMode mode) => BindControls();
        public void BindControls()
        {
            foreach (var selectable in FindObjectsByType<Selectable>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                if (!selectable.GetComponent<FactoryUIFeedback>()) selectable.gameObject.AddComponent<FactoryUIFeedback>();
        }
        void Update()
        {
            // Runtime-created language, quality, level and upgrade-page controls are covered too.
            if (Time.unscaledTime >= nextScan) { nextScan = Time.unscaledTime + .5f; BindControls(); }
            if (!SoundEnabled) { clickSource.Stop(); rewardSource.Stop(); shiftEndSource.Stop(); pendingClick = -1; }
        }
        void LateUpdate()
        {
            if (pendingClick < 0) return;
            if (SoundEnabled && feedbackFrame != pendingClick && clickSource.clip)
            {
                clickSource.Play(); ClickSounds++;
            }
            pendingClick = -1;
        }
        public static void Click()
        {
            if (!instance || !instance.SoundEnabled) return;
            // Existing menu callbacks and generic feedback may both request this same click.
            instance.pendingClick = Time.frameCount;
        }
        public static void Switch(bool on)
        {
            if (!instance || !instance.SoundEnabled) return;
            var clip = on ? instance.switchOn : instance.switchOff;
            if (!clip) { Click(); return; }
            instance.feedbackFrame = Time.frameCount;
            instance.clickSource.Stop();
            instance.clickSource.PlayOneShot(clip);
            instance.ClickSounds++;
        }
        public static void UpgradeSucceeded()
        {
            if (!instance || !instance.SoundEnabled || !instance.rewardSource.clip) return;
            instance.feedbackFrame = Time.frameCount; instance.pendingClick = -1;
            instance.clickSource.Stop(); instance.rewardSource.Play();
            instance.SuccessfulUpgradeSounds++;
        }
        public static void ShiftEnded()
        {
            if (!instance || !instance.SoundEnabled || !instance.shiftEndSource.clip) return;
            instance.shiftEndSource.Play(); instance.ShiftEndSounds++;
        }
        void OnDestroy()
        {
            SceneManager.sceneLoaded -= SceneLoaded;
            if (instance == this) instance = null;
        }
    }
}
