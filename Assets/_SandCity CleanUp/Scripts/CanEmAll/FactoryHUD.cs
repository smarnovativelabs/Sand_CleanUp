using UnityEngine;
using TMPro;

namespace CanEmAll
{
    public sealed class FactoryHUD : MonoBehaviour
    {
        public FactorySession session;
        public TextMeshProUGUI money, timer, prompt, objective, stats, upgradeMoney;
        public TextMeshProUGUI shiftCount;
        public FactoryUpgradeScreen upgradeScreenView;
        public TextMeshPro worldBoard;
        public UnityEngine.UI.Image stamina;
        public GameObject controls, upgradePanel;
        public UnityEngine.UI.Button punch, grab, drop, throwing, rotate;
        public UnityEngine.UI.Button[] upgradeButtons;
        public TextMeshProUGUI[] upgradeLabels;
        public RectTransform safeArea;
        [Header("Pause screen sprites (FactoryUI sheet)")]
        public Sprite buttonCream, buttonTeal, buttonDark, iconPlay, iconGear, iconBack, iconPause;
        [Tooltip("Icons scattered faintly over the pause background as a pattern.")]
        public Sprite[] patternSprites;
        const string BoardLabel = "<size=70%>PROCESSED</size>\n<color=#F2FF5C>";
        const string BoardMid = "</color>\n<size=70%>CANS SOLD</size>\n<color=#F2FF5C>";
        const string BoardEnd = "</color>";
        TextMeshProUGUI punchCaption;
        Transform punchIcon;
        public GameObject vacuumSuckIcon;
        bool punchCaptionEnabled;
        float punchCaptionSize;
        UnityEngine.UI.Image punchIconImage;
        Sprite punchIconSprite;
        void Start(){punchCaption=punch.GetComponentInChildren<TextMeshProUGUI>(true);punchIcon=punch.transform.Find("Action Icon");punchCaptionEnabled=punchCaption.enabled;punchCaptionSize=punchCaption.fontSize;if(punchIcon && punchIcon.TryGetComponent(out punchIconImage))punchIconSprite=punchIconImage.sprite;}
        Rect lastSafe;
        float nextRefresh;
        bool cashAdPending;
        float cashAdTimeScale;
        bool cashAdInputBlocked;
        GameObject adCountdownOverlay;
        TextMeshProUGUI adCountdownText;
        int displayedAdCountdown;

        void LateUpdate()
        {
            int countdown = session ? session.AdCountdown : 0;
            if (countdown <= 0)
            {
                if (adCountdownOverlay) adCountdownOverlay.SetActive(false);
                displayedAdCountdown = 0;
                return;
            }
            if (!adCountdownOverlay) CreateAdCountdownOverlay();
            adCountdownOverlay.SetActive(true);
            if (displayedAdCountdown != countdown)
            {
                adCountdownText.text = "Display Ad in\n<size=170%><color=#F2FF5C>" + countdown + "</color></size>";
                displayedAdCountdown = countdown;
            }
        }

        void CreateAdCountdownOverlay()
        {
            adCountdownOverlay = new GameObject("AdCountdownOverlay", typeof(RectTransform), typeof(Canvas),
                typeof(UnityEngine.UI.CanvasScaler), typeof(UnityEngine.UI.GraphicRaycaster));
            // A root canvas fills the screen; nesting this under the HUD leaves a 100x100 rect.
            var canvas = adCountdownOverlay.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.overrideSorting = true;
            canvas.sortingOrder = 30000;
            var scaler = adCountdownOverlay.GetComponent<UnityEngine.UI.CanvasScaler>();
            scaler.uiScaleMode = UnityEngine.UI.CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920, 1080);
            scaler.matchWidthOrHeight = .5f;

            var backdrop = new GameObject("Backdrop", typeof(RectTransform), typeof(UnityEngine.UI.Image));
            backdrop.transform.SetParent(adCountdownOverlay.transform, false);
            var backgroundRect = (RectTransform)backdrop.transform;
            backgroundRect.anchorMin = Vector2.zero;
            backgroundRect.anchorMax = Vector2.one;
            backgroundRect.offsetMin = backgroundRect.offsetMax = Vector2.zero;
            var background = backdrop.GetComponent<UnityEngine.UI.Image>();
            background.color = new Color(0, 0, 0, .25f);
            background.raycastTarget = false;

            var label = new GameObject("Countdown", typeof(RectTransform), typeof(TextMeshProUGUI));
            label.transform.SetParent(adCountdownOverlay.transform, false);
            adCountdownText = label.GetComponent<TextMeshProUGUI>();
            if (objective && objective.font) adCountdownText.font = objective.font;
            adCountdownText.fontSize = 64;
            adCountdownText.fontStyle = FontStyles.Bold;
            adCountdownText.color = Color.white;
            adCountdownText.alignment = TextAlignmentOptions.Center;
            adCountdownText.raycastTarget = false;
            var textRect = adCountdownText.rectTransform;
            textRect.anchorMin = new Vector2(.1f, .3f);
            textRect.anchorMax = new Vector2(.9f, .7f);
            textRect.offsetMin = textRect.offsetMax = Vector2.zero;
        }

        void OnDisable()
        {
            if (adCountdownOverlay) adCountdownOverlay.SetActive(false);
            displayedAdCountdown = 0;
        }
        public void ShowCashRewardAd()
        {
            if (cashAdPending || !session) return;
            var ads = AdsMediation.AdsMediationManager.instance;
            var store = StoreManager.Instance;
            if (!ads || !store) { Debug.LogWarning("Cash reward ad is unavailable."); return; }
            int reward = store.GetCashRVAmount();
            cashAdPending = true;
            cashAdTimeScale = Time.timeScale;
            cashAdInputBlocked = session.player.input.Blocked;
            session.player.input.Blocked = true;
            Time.timeScale = 0;
            try
            {
                ads.ShowRewardedVideo(message =>
                {
                    if (!this || !cashAdPending) return;
                    session.GrantCashReward(reward);
                    FinishCashRewardAd();
                }, message =>
                {
                    if (!this || !cashAdPending) return;
                    Debug.Log("Cash reward: " + message);
                    FinishCashRewardAd();
                });
            }
            catch (System.Exception exception)
            {
                FinishCashRewardAd();
                Debug.LogException(exception);
            }
        }
        void FinishCashRewardAd()
        {
            if (!cashAdPending) return;
            cashAdPending = false;
            Time.timeScale = cashAdTimeScale;
            if (session && session.player) session.player.input.Blocked = cashAdInputBlocked || session.InputLocked;
        }
        void OnDestroy()
        {
            FinishCashRewardAd();
            if (adCountdownOverlay) Destroy(adCountdownOverlay);
        }
        void Update()
        {
            // HUD values change slowly; avoid allocating formatted strings at render frequency.
            if (Time.unscaledTime < nextRefresh) return;
            nextRefresh = Time.unscaledTime + .1f;
            bool upgrades = session.Phase == ShiftPhase.Upgrades;
            controls.SetActive(!session.InputLocked || session.LiftLookAllowed); upgradePanel.SetActive(upgrades);
            money.text = "$" + session.Money;
            int seconds = Mathf.CeilToInt(session.Remaining);
            timer.text = (seconds / 60).ToString("00") + ":" + (seconds % 60).ToString("00");
            if (session.Tutorial && session.Tutorial.HoldTimer) timer.text = "TUTORIAL";
            if (shiftCount) shiftCount.text = "SHIFT " + session.Day.ToString("00");
            timer.color = session.Phase == ShiftPhase.Closing ? new Color(1, .67f, .3f) : Color.white;
            prompt.text = session.player.Prompt;
            objective.text = session.Phase == ShiftPhase.Working ? "CREATURES  " + session.LivingCreatures + "/" + session.SlaughterCapacity + "    DELIVERED  " + session.DeliveredThisShift + "/" + session.CreatureLimit
                : session.Phase == ShiftPhase.AwaitingExit ? "STEP OUT OF THE LIFT TO START YOUR SHIFT"
                : session.Phase == ShiftPhase.Closing ? "SHIFT CLOSED - SELL REMAINING CANS, THEN WALK INTO THE LIFT"
                : upgrades ? "UPGRADE YOUR FACTORY, THEN CONTINUE" : "LIFT IN TRANSIT";
            stats.text = "PROCESSED  " + session.Processed + "     SOLD  " + session.Sold + "     QUEUE  " + session.Queued;
            // Scoreboard style: small white label, big lime value underneath.
            if (worldBoard) worldBoard.text = BoardLabel + session.Processed.ToString("N0") + BoardMid + session.Sold.ToString("N0") + BoardEnd;
            stamina.fillAmount = session.player.Stamina / session.player.maxStamina;
            bool held = session.player.Held;
            bool vacuum=session.player.vacuum && session.player.vacuum.Selected;
            if(punchIcon)punchIcon.gameObject.SetActive(!vacuum);
            var gun=session.player.ActiveGun;
            if(punchIconImage){var icon=gun && gun.hudIcon?gun.hudIcon:punchIconSprite;if(punchIconImage.sprite!=icon)punchIconImage.sprite=icon;}
            if(vacuumSuckIcon)vacuumSuckIcon.SetActive(vacuum);
            if(punchCaption){punchCaption.enabled=vacuum?!vacuumSuckIcon:punchCaptionEnabled;punchCaption.fontSize=vacuum?28:punchCaptionSize;}
            grab.gameObject.SetActive(!vacuum || (session.Phase==ShiftPhase.Closing && session.InLift));
            punch.GetComponentInChildren<TextMeshProUGUI>().text=session.player.vacuum && session.player.vacuum.Selected?"SUCK":session.player.bat && session.player.bat.Selected?"SWING":session.player.knife && session.player.knife.Selected?"STAB":session.player.ActiveGun?"SHOOT":"PUNCH";
            punch.gameObject.SetActive(!held); throwing.gameObject.SetActive(held);
            // Drop is temporarily hidden; keep its binding available for later use.
            drop.gameObject.SetActive(false); rotate.gameObject.SetActive(held);
            grab.interactable = held || session.player.Target || (session.Tutorial && session.Tutorial.PickupTarget) || (session.Phase == ShiftPhase.Closing && session.InLift);
            grab.GetComponentInChildren<TextMeshProUGUI>().text = held ? "PLACE" : session.Phase == ShiftPhase.Closing && session.InLift ? "END SHIFT" : "GRAB";
            if (upgrades)
            {
                if (upgradeScreenView) upgradeScreenView.Refresh(session);
                else
                {
                upgradeMoney.text = "SHIFT " + session.Day.ToString("00") + "  /  $" + session.Money;
                for (int i = 0; i < session.upgrades.Length; i++)
                {
                    var u = session.upgrades[i]; int level = session.Level(u);
                    upgradeButtons[i].interactable = session.CanBuy(u);
                    upgradeLabels[i].text = u.title + "  " + level + "/" + u.maxLevel + "\n" + u.description + "\n" + (level >= u.maxLevel ? "MAXED" : "$" + u.Cost(level));
                }
                }
            }
            if (safeArea && Screen.safeArea != lastSafe)
            {
                lastSafe = Screen.safeArea;
                safeArea.anchorMin = new Vector2(lastSafe.xMin / Screen.width, lastSafe.yMin / Screen.height);
                safeArea.anchorMax = new Vector2(lastSafe.xMax / Screen.width, lastSafe.yMax / Screen.height);
                safeArea.offsetMin = safeArea.offsetMax = Vector2.zero;
            }
        }
    }
}
