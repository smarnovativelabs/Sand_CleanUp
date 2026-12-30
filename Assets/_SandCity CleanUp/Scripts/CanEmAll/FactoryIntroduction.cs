using UnityEngine;

namespace CanEmAll
{
    /// <summary>First-shift introduction, timed from entry into the production area.</summary>
    public sealed class FactoryIntroduction : MonoBehaviour
    {
        public FactorySession session;
        public GameObject panel;
        public RectTransform layout;
        public float delay = 3f;
        public bool IsOpen => panel && panel.activeSelf;
        float elapsed, savedTimeScale;
        bool shown, ownsPause, savedAudioPause;
        CursorLockMode savedLock;
        bool savedVisible;

        void Awake() { if (panel) panel.SetActive(false); }
        void Update()
        {
            if (shown || !session || session.Tutorial || session.Day != 1 || session.Phase != ShiftPhase.Working) return;
            // Scaled time also defers the introduction while another modal is pausing play.
            if (Time.timeScale <= 0 || session.player.input.Blocked) return;
            elapsed += Time.deltaTime;
            if (elapsed >= delay) Show();
        }
        void LateUpdate() { Fit(); }
        public void Fit()
        {
            if (!layout || !(layout.parent is RectTransform area)) return;
            // Keep the requested scale; only shrink further if the safe area is smaller.
            layout.localScale = Vector3.one * Mathf.Min(.85f, area.rect.width / 1672f, area.rect.height / 941f);
        }
        void Show()
        {
            if (!panel || ownsPause) return;
            shown = true;
            savedTimeScale = Time.timeScale;
            savedAudioPause = AudioListener.pause;
            savedLock = Cursor.lockState; savedVisible = Cursor.visible;
            ownsPause = true;
            session.player.input.Blocked = true;
            session.player.input.ResetTouch();
            Time.timeScale = 0; AudioListener.pause = true;
            Cursor.lockState = CursorLockMode.None; Cursor.visible = true;
            panel.transform.SetAsLastSibling(); panel.SetActive(true); Fit();
        }
        public void Continue()
        {
            if (!ownsPause) return;
            if (panel) panel.SetActive(false);
            ownsPause = false;
            Time.timeScale = savedTimeScale; AudioListener.pause = savedAudioPause;
            if (session && session.player && session.player.input)
            {
                session.player.input.ResetTouch();
                session.player.input.Blocked = session.InputLocked;
            }
            Cursor.lockState = savedLock; Cursor.visible = savedVisible;
        }
        void OnDisable() { Continue(); }
    }
}
