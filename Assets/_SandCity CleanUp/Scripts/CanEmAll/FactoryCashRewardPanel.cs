using UnityEngine;
using UnityEngine.UI;

namespace CanEmAll
{
    public sealed class FactoryCashRewardPanel : MonoBehaviour
    {
        public GameObject panel;
        public Button watchButton, closeButton;
        public RectTransform rewardImage;
        [SerializeField] Text rewardAmount;
        public RectTransform[] floatingCans;
        public FactorySession session;
        public MainMenu menu;
        public float hoverHeight = 9f, hoverSpeed = 1.6f, hoverTilt = 2f;
        public bool IsOpen { get; private set; }
        bool pending, inputWasBlocked;
        float previousTimeScale, openedAt;
        Vector2[] canPositions;
        Quaternion[] canRotations;
        CursorLockMode previousLock;
        bool previousCursor;
        void Awake()
        {
            int count = floatingCans == null ? 0 : floatingCans.Length;
            canPositions = new Vector2[count];
            canRotations = new Quaternion[count];
            for (int i = 0; i < count; i++)
                if (floatingCans[i])
                {
                    canPositions[i] = floatingCans[i].anchoredPosition;
                    canRotations[i] = floatingCans[i].localRotation;
                }
            if (panel) panel.SetActive(false);
        }
        public void Open()
        {
            if (IsOpen || !panel || (session && session.AdCountdown > 0)) return;
            IsOpen = true; openedAt = Time.unscaledTime;
            previousTimeScale = Time.timeScale;
            previousLock = Cursor.lockState; previousCursor = Cursor.visible;
            if (session)
            {
                inputWasBlocked = session.player.input.Blocked;
                session.player.input.Blocked = true;
                session.player.input.ResetTouch();
                Time.timeScale = 0;
            }
            Cursor.lockState = CursorLockMode.None; Cursor.visible = true;
            if (rewardAmount)
            {
                var store = StoreManager.Instance;
                rewardAmount.text = store ? store.GetCashRVAmount().ToString("N0") : "";
            }
            panel.transform.SetAsLastSibling(); panel.SetActive(true);
            SetButtons(true);
            FactoryUIAudio.Click();
        }
        public void Close()
        {
            if (!IsOpen || pending) return;
            IsOpen = false;
            if (panel) panel.SetActive(false);
            for (int i = 0; canPositions != null && i < canPositions.Length; i++)
                if (floatingCans[i])
                {
                    floatingCans[i].anchoredPosition = canPositions[i];
                    floatingCans[i].localRotation = canRotations[i];
                }
            if (session)
            {
                Time.timeScale = previousTimeScale;
                session.player.input.Blocked = inputWasBlocked || session.InputLocked;
            }
            Cursor.lockState = previousLock; Cursor.visible = previousCursor;
        }
        public void WatchAd()
        {
            if (!IsOpen || pending) return;
            var ads = AdsMediation.AdsMediationManager.instance;
            var store = StoreManager.Instance;
            if (!ads || !store) return;
            int amount = store.GetCashRVAmount();
            pending = true; SetButtons(false);
            try
            {
                ads.ShowRewardedVideo(_ =>
                {
                    if (!this || !pending) return;
                    pending = false;
                    if (session) session.GrantCashReward(amount);
                    else PlayerDataManager.EnsureLoaded().UpdateCash(amount);
                    if (menu) menu.RefreshCashText();
                    SetButtons(true); Close();
                }, _ =>
                {
                    if (!this || !pending) return;
                    pending = false; SetButtons(true);
                });
            }
            catch (System.Exception e) { pending = false; SetButtons(true); Debug.LogException(e); }
        }
        void SetButtons(bool enabled)
        {
            if (watchButton) watchButton.interactable = enabled;
            if (closeButton) closeButton.interactable = enabled;
        }
        void Update()
        {
            if (!IsOpen) return;
            for (int i = 0; canPositions != null && i < canPositions.Length; i++)
            {
                if (!floatingCans[i]) continue;
                float elapsed = Time.unscaledTime - openedAt;
                float phase = elapsed * hoverSpeed * (1f + i * .12f) + i * 2.0944f;
                float fade = Mathf.SmoothStep(0, 1, elapsed / .4f);
                floatingCans[i].anchoredPosition = canPositions[i] + Vector2.up * Mathf.Sin(phase) * hoverHeight * fade;
                floatingCans[i].localRotation = canRotations[i] * Quaternion.Euler(0, 0, Mathf.Sin(phase * .7f) * hoverTilt * fade);
            }
            var keyboard = UnityEngine.InputSystem.Keyboard.current;
            if (keyboard != null && keyboard.escapeKey.wasPressedThisFrame) Close();
        }
        void OnDisable() { pending = false; Close(); }
    }
}
