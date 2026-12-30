using UnityEngine;

namespace CanEmAll
{
    /// <summary>
    /// Pause logic for the factory. The UI itself (button, panel, buttons, pattern) lives in the scene under the HUD canvas
    /// ("PauseUI" / "PauseButton") so it can be edited freely; rebuild it with Tools > Can Em All > Build Pause UI.
    /// </summary>
    public sealed class FactoryPause : MonoBehaviour
    {
        public FactorySession session;
        [Tooltip("The pause button shown in the HUD.")]
        public GameObject pauseButton;
        [Tooltip("The full-screen pause panel (starts disabled).")]
        public GameObject panel;
        public FactoryRemoveAds removeAdsPanel;
        public FactoryIntroduction introduction;
        public FactoryCashRewardPanel cashRewardPanel;
        bool paused;
        bool PauseInputBlocked => !session || LaunchInternetGate.IsBlocking || (introduction && introduction.IsOpen) || session.AdCountdown > 0 ||
            (AdsMediation.AdsMediationManager.instance && AdsMediation.AdsMediationManager.instance.BlocksPauseInput);
        CursorLockMode savedLock; bool savedVisible;

        void Awake()
        {
            if (!session) session = FindFirstObjectByType<FactorySession>();
            if (panel) panel.SetActive(false);
        }

        void Update()
        {
            if (!session) return;
            if (cashRewardPanel && cashRewardPanel.IsOpen) return;
            if (PauseInputBlocked)
            {
                if (pauseButton) pauseButton.SetActive(false);
                return;
            }
            if (removeAdsPanel && removeAdsPanel.IsOpen)
            {
                var key = UnityEngine.InputSystem.Keyboard.current;
                if (key != null && key.escapeKey.wasPressedThisFrame) removeAdsPanel.Close();
                return;
            }
            // Hide the button while the shift-end upgrade screen (its own freeze) is open.
            bool upgrades = session.Phase == ShiftPhase.Upgrades;
            if (pauseButton && !paused && pauseButton.activeSelf == upgrades) pauseButton.SetActive(!upgrades);
            var kb = UnityEngine.InputSystem.Keyboard.current;
            if (kb != null && kb.escapeKey.wasPressedThisFrame && !upgrades) { if (paused) Resume(); else Pause(); }
        }

        public void Pause()
        {
            if (paused || PauseInputBlocked || (cashRewardPanel && cashRewardPanel.IsOpen) || session.Phase == ShiftPhase.Upgrades) return;
            paused = true;
            FactoryUIAudio.Click();
            savedLock = Cursor.lockState; savedVisible = Cursor.visible;
            Cursor.lockState = CursorLockMode.None; Cursor.visible = true;
            session.player.input.Blocked = true; session.player.input.ResetTouch();
            Time.timeScale = 0; AudioListener.pause = true;
            panel.transform.SetAsLastSibling(); // draw above the rest of the HUD
            panel.SetActive(true);
        }

        public void Resume()
        {
            if (!paused) return;
            paused = false;
            FactoryUIAudio.Click();
            panel.SetActive(false);
            Time.timeScale = 1; AudioListener.pause = false;
            session.player.input.Blocked = session.InputLocked;
            Cursor.lockState = savedLock; Cursor.visible = savedVisible;
        }

        public void OpenSettings()
        {
            if (GameManager.instance) GameManager.instance.OnPressSettings();
        }

        public void Home()
        {
            session.Save(); Release();
            UnityEngine.SceneManagement.SceneManager.LoadScene(0);
        }

        void Release() { paused = false; Time.timeScale = 1; AudioListener.pause = false; }
        void OnDestroy() { if (paused) { Time.timeScale = 1; AudioListener.pause = false; } }
    }
}
