using UnityEngine;
using UnityEngine.UI;

namespace CanEmAll
{
    [DefaultExecutionOrder(300)]
    public sealed class FactoryWeaponSelection : MonoBehaviour
    {
        public FactoryPlayer player;
        public Button batButton, vacuumButton, knifeButton, pistolButton, emptyHandsButton;
        [Tooltip("Uzi slot in the carousel (after the pistol). Empty = Uzi not in the carousel.")]
        public Button uziButton;
        [Tooltip("AK47 slot in the carousel (after the Uzi). Empty = AK47 not in the carousel.")]
        public Button ak47Button;
        [Tooltip("Shotgun slot in the carousel (after the AK47). Empty = shotgun not in the carousel.")]
        public Button shotgunButton;
        [Tooltip("Flamethrower slot in the carousel (after the shotgun). Empty = flamethrower not in the carousel.")]
        public Button flamethrowerButton;
        public Button previousButton, nextButton;
        public GameObject batHighlight, vacuumHighlight;
        public Sprite normalSprite, selectedSprite;
        [Tooltip("Lock overlays shown on a slot while its weapon is still locked (unlocked in the upgrade screen).")]
        public GameObject batLock, knifeLock, pistolLock, uziLock, ak47Lock, shotgunLock, flamethrowerLock;
        [Tooltip("Tint of a locked slot's weapon icon.")]
        public Color lockedIconTint = new Color(.35f, .35f, .4f, .8f);
        [Header("Locked weapon trial")]
        [Tooltip("Shown while a locked weapon is selected in the carousel: plays a rewarded video for a weapon trial.")]
        public Button trialButton;
        [Tooltip("Weapon icon on the trial button (updated to the active weapon icon, or used as fallback when per-weapon icon objects are not set).")]
        public Image trialIcon;
        [Tooltip("Separate per-weapon icon objects under the trial button (activated for the previewed weapon).")]
        public GameObject trialBatIcon, trialVacuumIcon, trialKnifeIcon, trialPistolIcon, trialUziIcon, trialAK47Icon, trialShotgunIcon, trialFlamethrowerIcon;
        const int SlotCount = 9; // 0 fists, 1 bat, 2 vacuum, 3 knife, 4 pistol, 5 uzi, 6 ak47, 7 shotgun, 8 flamethrower
        bool Attacking => player.MeleeAttacking;

        // A locked weapon chosen in the carousel: the slot is centred, nothing is equipped and the trial button shows.
        int previewSlot = -1;
        public int PreviewSlot => previewSlot;

        void Awake()
        {
            ResolveTrialIcons();
            if (trialButton) trialButton.onClick.AddListener(OfferPreviewTrial);
        }

        static UpgradeEffect UnlockFor(int slot) =>
            slot == 1 ? UpgradeEffect.UnlockBat : slot == 3 ? UpgradeEffect.UnlockKnife : slot == 4 ? UpgradeEffect.UnlockPistol : slot == 6 ? UpgradeEffect.UnlockAK47 : slot == 7 ? UpgradeEffect.UnlockShotgun : slot == 8 ? UpgradeEffect.UnlockFlamethrower : UpgradeEffect.UnlockUzi;
        bool SlotLocked(int slot) => slot switch
        {
            1 => player.bat && !player.BatUnlocked,
            3 => player.knife && !player.KnifeUnlocked,
            4 => player.pistol && !player.GunUnlocked(player.pistol),
            5 => player.uzi && uziButton && !player.GunUnlocked(player.uzi),
            6 => player.ak47 && ak47Button && !player.GunUnlocked(player.ak47),
            7 => player.shotgun && shotgunButton && !player.GunUnlocked(player.shotgun),
            8 => player.flamethrower && flamethrowerButton && !player.GunUnlocked(player.flamethrower),
            _ => false
        };
        bool CanSwitch => player && player.input && !player.input.Blocked && !player.Held && !player.PunchPending && !Attacking && Time.timeScale > 0;
        bool AnyWeaponSelected => (player.bat && player.bat.Selected) || (player.vacuum && player.vacuum.Selected) || (player.knife && player.knife.Selected) ||
            (player.pistol && player.pistol.Selected) || (player.uzi && player.uzi.Selected) || (player.ak47 && player.ak47.Selected) || (player.shotgun && player.shotgun.Selected) ||
            (player.flamethrower && player.flamethrower.Selected);
        /// <summary>Selecting a locked weapon: put everything away and show its trial button.</summary>
        bool Preview(int slot)
        {
            if (!SlotLocked(slot)) return false;
            if (!CanSwitch || player.TutorialEquipmentLocked) return true;
            PutAway();
            previewSlot = slot;
            return true;
        }

        bool trialAdPending;
        float trialTimeScale;
        bool trialInputBlocked;
        public bool TrialAdPending => trialAdPending;
        public void OfferPreviewTrial() { if (previewSlot >= 0 && SlotLocked(previewSlot)) OfferTrial(UnlockFor(previewSlot)); }
        public void OfferTrial(UpgradeEffect unlock)
        {
            var session = player ? player.session : null;
            if (trialAdPending || !session || player.TutorialEquipmentLocked || player.input.Blocked || Time.timeScale <= 0) return;
            var ads = AdsMediation.AdsMediationManager.instance;
            if (!ads) { TrialMessage("AD NOT AVAILABLE", new Color(1, .45f, .35f)); return; }
            trialAdPending = true;
            trialTimeScale = Time.timeScale;
            trialInputBlocked = player.input.Blocked;
            player.input.Blocked = true;
            Time.timeScale = 0;
            try
            {
                ads.ShowRewardedVideo(message =>
                {
                    if (!this || !trialAdPending) return;
                    FinishTrialAd();
                    GrantTrial(unlock);
                }, message =>
                {
                    if (!this || !trialAdPending) return;
                    FinishTrialAd();
                    // Closed before the end: no reward, no "not available" message.
                    bool closedEarly = message != null && (message.Contains("Early") || message.Contains("Reward Failed"));
                    if (!closedEarly) TrialMessage("AD NOT AVAILABLE", new Color(1, .45f, .35f));
                });
            }
            catch (System.Exception exception)
            {
                FinishTrialAd();
                Debug.LogException(exception);
            }
        }
        /// <summary>Unlocks the weapon for the trial and equips it.</summary>
        public void GrantTrial(UpgradeEffect unlock)
        {
            player.session.GrantWeaponTrial(unlock);
            previewSlot = -1;
            switch (unlock)
            {
                case UpgradeEffect.UnlockBat: SelectBat(); break;
                case UpgradeEffect.UnlockKnife: SelectKnife(); break;
                case UpgradeEffect.UnlockPistol: SelectPistol(); break;
                case UpgradeEffect.UnlockUzi: SelectUzi(); break;
                case UpgradeEffect.UnlockAK47: SelectAK47(); break;
                case UpgradeEffect.UnlockShotgun: SelectShotgun(); break;
                case UpgradeEffect.UnlockFlamethrower: SelectFlamethrower(); break;
            }
            string name = unlock == UpgradeEffect.UnlockBat ? "BAT" : unlock == UpgradeEffect.UnlockKnife ? "KNIFE" : unlock == UpgradeEffect.UnlockPistol ? "PISTOL" : unlock == UpgradeEffect.UnlockAK47 ? "AK47" : unlock == UpgradeEffect.UnlockShotgun ? "SHOTGUN" : unlock == UpgradeEffect.UnlockFlamethrower ? "FLAMETHROWER" : "UZI";
            TrialMessage(name + " TRIAL!", new Color(1, .85f, .3f));
        }
        void FinishTrialAd()
        {
            if (!trialAdPending) return;
            trialAdPending = false;
            Time.timeScale = trialTimeScale;
            var session = player.session;
            player.input.Blocked = trialInputBlocked || (session && session.InputLocked);
        }
        void TrialMessage(string text, Color color)
        {
            var session = player.session;
            // Short text, small and a bit further away: the popup is sized for "+$1" numbers.
            if (session && session.feedback) session.feedback.Show(player.view.transform.position + player.view.transform.forward * 3f + player.view.transform.up * .4f, text, color, .45f);
        }
        void OnDestroy() => FinishTrialAd();

        // Slot buttons call these; a locked weapon is previewed instead of equipped.
        public void SelectBat() { if (!player || !player.bat || Preview(1)) return; previewSlot = -1; player.bat.Select(true); }
        public void SelectVacuum() { if (!player || !player.vacuum) return; previewSlot = -1; player.vacuum.Select(true); }
        public void SelectKnife() { if (!player || !player.knife || Preview(3)) return; previewSlot = -1; player.knife.Select(true); }
        public void SelectPistol() { if (!player || !player.pistol || Preview(4)) return; previewSlot = -1; player.pistol.Select(true); }
        public void SelectUzi() { if (!player || !player.uzi || !uziButton || Preview(5)) return; previewSlot = -1; player.uzi.Select(true); }
        public void SelectAK47() { if (!player || !player.ak47 || !ak47Button || Preview(6)) return; previewSlot = -1; player.ak47.Select(true); }
        public void SelectShotgun() { if (!player || !player.shotgun || !shotgunButton || Preview(7)) return; previewSlot = -1; player.shotgun.Select(true); }
        public void SelectFlamethrower() { if (!player || !player.flamethrower || !flamethrowerButton || Preview(8)) return; previewSlot = -1; player.flamethrower.Select(true); }
        public void PreviousWeapon() { Cycle(-1); }
        public void NextWeapon() { Cycle(1); }
        void Cycle(int direction)
        {
            if (!player || player.TutorialEquipmentLocked || !CanSwitch) return;
            int current = CurrentSlot();
            for (int step = 1; step <= SlotCount; step++)
            {
                int target = (current + direction * step + SlotCount * 2) % SlotCount;
                // Locked weapons are not skipped: landing on one previews it (with its trial button).
                if (target == 0) { SelectEmptyHands(); return; }
                if (target == 1 && player.bat) { SelectBat(); return; }
                if (target == 2 && player.vacuum) { SelectVacuum(); return; }
                if (target == 3 && player.knife) { SelectKnife(); return; }
                if (target == 4 && player.pistol) { SelectPistol(); return; }
                if (target == 5 && player.uzi && uziButton) { SelectUzi(); return; }
                if (target == 6 && player.ak47 && ak47Button) { SelectAK47(); return; }
                if (target == 7 && player.shotgun && shotgunButton) { SelectShotgun(); return; }
                if (target == 8 && player.flamethrower && flamethrowerButton) { SelectFlamethrower(); return; }
            }
        }
        int CurrentSlot()
        {
            if (previewSlot >= 0) return previewSlot;
            return player.vacuum && player.vacuum.Selected ? 2 : player.flamethrower && player.flamethrower.Selected ? 8 : player.shotgun && player.shotgun.Selected ? 7 : player.ak47 && player.ak47.Selected ? 6 : player.uzi && player.uzi.Selected ? 5 : player.pistol && player.pistol.Selected ? 4 : player.knife && player.knife.Selected ? 3 : player.bat && player.bat.Selected ? 1 : 0;
        }
        void PutAway()
        {
            if (player.bat) player.bat.Select(false);
            if (player.vacuum) player.vacuum.Select(false);
            if (player.knife) player.knife.Select(false);
            if (player.pistol) player.pistol.Select(false);
            if (player.uzi) player.uzi.Select(false);
            if (player.ak47) player.ak47.Select(false);
            if (player.shotgun) player.shotgun.Select(false);
            if (player.flamethrower) player.flamethrower.Select(false);
        }
        public void SelectEmptyHands()
        {
            if (!CanSwitch) return;
            previewSlot = -1;
            PutAway();
        }

        void LateUpdate()
        {
            FitLayout();
            if (!player || !player.input) return;
            // The preview ends once that weapon is usable (trial, purchase) or another weapon is equipped.
            if (previewSlot >= 0 && (!SlotLocked(previewSlot) || AnyWeaponSelected || player.TutorialEquipmentLocked)) previewSlot = -1;
            ArrangeCarousel();
            bool available = !player.input.Blocked && !player.Held && !player.PunchPending &&
                !Attacking && Time.timeScale > 0;
            bool batOpen = player.BatUnlocked, knifeOpen = player.KnifeUnlocked;
            bool pistolOpen = player.GunUnlocked(player.pistol), uziOpen = player.GunUnlocked(player.uzi), ak47Open = player.GunUnlocked(player.ak47), shotgunOpen = player.GunUnlocked(player.shotgun), flamethrowerOpen = player.GunUnlocked(player.flamethrower);
            // Locked slots stay tappable: the tap selects (previews) the weapon.
            batButton.interactable = available && !player.TutorialEquipmentLocked && player.bat && !trialAdPending;
            vacuumButton.interactable = available && !player.TutorialEquipmentLocked && player.vacuum;
            if (knifeButton) knifeButton.interactable = available && !player.TutorialEquipmentLocked && player.knife && !trialAdPending;
            if (pistolButton) pistolButton.interactable = available && !player.TutorialEquipmentLocked && player.pistol && !trialAdPending;
            if (uziButton) uziButton.interactable = available && !player.TutorialEquipmentLocked && player.uzi && !trialAdPending;
            if (ak47Button) ak47Button.interactable = available && !player.TutorialEquipmentLocked && player.ak47 && !trialAdPending;
            if (shotgunButton) shotgunButton.interactable = available && !player.TutorialEquipmentLocked && player.shotgun && !trialAdPending;
            if (flamethrowerButton) flamethrowerButton.interactable = available && !player.TutorialEquipmentLocked && player.flamethrower && !trialAdPending;
            ShowLock(batButton, batLock, batOpen);
            ShowLock(knifeButton, knifeLock, knifeOpen);
            ShowLock(pistolButton, pistolLock, pistolOpen);
            ShowLock(uziButton, uziLock, uziOpen);
            ShowLock(ak47Button, ak47Lock, ak47Open);
            ShowLock(shotgunButton, shotgunLock, shotgunOpen);
            ShowLock(flamethrowerButton, flamethrowerLock, flamethrowerOpen);
            if (previousButton) previousButton.interactable = available && !player.TutorialEquipmentLocked;
            if (nextButton) nextButton.interactable = available && !player.TutorialEquipmentLocked;
            if (emptyHandsButton)
            {
                emptyHandsButton.interactable = available;
                emptyHandsButton.image.sprite = previewSlot < 0 && !AnyWeaponSelected ? selectedSprite : normalSprite;
            }
            batHighlight.SetActive(false);
            vacuumHighlight.SetActive(false);
            batButton.image.sprite = (player.bat && player.bat.Selected) || previewSlot == 1 ? selectedSprite : normalSprite;
            vacuumButton.image.sprite = player.vacuum && player.vacuum.Selected ? selectedSprite : normalSprite;
            if (knifeButton) knifeButton.image.sprite = (player.knife && player.knife.Selected) || previewSlot == 3 ? selectedSprite : normalSprite;
            if (pistolButton) pistolButton.image.sprite = (player.pistol && player.pistol.Selected) || previewSlot == 4 ? selectedSprite : normalSprite;
            if (uziButton) uziButton.image.sprite = (player.uzi && player.uzi.Selected) || previewSlot == 5 ? selectedSprite : normalSprite;
            if (ak47Button) ak47Button.image.sprite = (player.ak47 && player.ak47.Selected) || previewSlot == 6 ? selectedSprite : normalSprite;
            if (shotgunButton) shotgunButton.image.sprite = (player.shotgun && player.shotgun.Selected) || previewSlot == 7 ? selectedSprite : normalSprite;
            if (flamethrowerButton) flamethrowerButton.image.sprite = (player.flamethrower && player.flamethrower.Selected) || previewSlot == 8 ? selectedSprite : normalSprite;
            UpdateTrialButton();
        }

        void UpdateTrialButton()
        {
            if (!trialButton) return;
            bool show = previewSlot >= 0 && !player.TutorialEquipmentLocked && !player.input.Blocked && Time.timeScale > 0;
            if (trialButton.gameObject.activeSelf != show) trialButton.gameObject.SetActive(show);
            if (!show) return;
            trialButton.interactable = !trialAdPending;
            var activeIcon = TrialIconFor(previewSlot);
            bool hasPerWeaponIcons = trialBatIcon || trialVacuumIcon || trialKnifeIcon || trialPistolIcon || trialUziIcon || trialAK47Icon || trialShotgunIcon || trialFlamethrowerIcon;
            if (hasPerWeaponIcons)
            {
                SetIconActive(trialBatIcon, activeIcon == trialBatIcon);
                SetIconActive(trialVacuumIcon, activeIcon == trialVacuumIcon);
                SetIconActive(trialKnifeIcon, activeIcon == trialKnifeIcon);
                SetIconActive(trialPistolIcon, activeIcon == trialPistolIcon);
                SetIconActive(trialUziIcon, activeIcon == trialUziIcon);
                SetIconActive(trialAK47Icon, activeIcon == trialAK47Icon);
                SetIconActive(trialShotgunIcon, activeIcon == trialShotgunIcon);
                SetIconActive(trialFlamethrowerIcon, activeIcon == trialFlamethrowerIcon);
                if (activeIcon && activeIcon.TryGetComponent<Image>(out var activeImage)) trialIcon = activeImage;
                if (activeIcon) return;
            }
            var slot = Slots()[previewSlot];
            if (trialIcon && slot)
                foreach (Transform child in slot.transform)
                    if (child.TryGetComponent<Image>(out var icon) && child.gameObject != LockFor(previewSlot)) { trialIcon.sprite = icon.sprite; break; }
        }
        GameObject TrialIconFor(int slot) => slot switch
        {
            1 => trialBatIcon,
            2 => trialVacuumIcon,
            3 => trialKnifeIcon,
            4 => trialPistolIcon,
            5 => trialUziIcon,
            6 => trialAK47Icon,
            7 => trialShotgunIcon,
            8 => trialFlamethrowerIcon,
            _ => null
        };
        static void SetIconActive(GameObject icon, bool active)
        {
            if (icon && icon.activeSelf != active) icon.SetActive(active);
        }
        void ResolveTrialIcons()
        {
            if (!trialButton) return;
            if (!trialBatIcon) trialBatIcon = FindTrialIconChild("Bat Icon");
            if (!trialVacuumIcon) trialVacuumIcon = FindTrialIconChild("Vacuum Gun Icon");
            if (!trialKnifeIcon) trialKnifeIcon = FindTrialIconChild("Knife Icon");
            if (!trialPistolIcon) trialPistolIcon = FindTrialIconChild("Pistol Icon");
            if (!trialUziIcon) trialUziIcon = FindTrialIconChild("Uzi Icon");
            if (!trialAK47Icon) trialAK47Icon = FindTrialIconChild("AK47 Icon");
            if (!trialShotgunIcon) trialShotgunIcon = FindTrialIconChild("Shotgun Icon");
            if (!trialFlamethrowerIcon) trialFlamethrowerIcon = FindTrialIconChild("Flamethrower Icon");
        }
        GameObject FindTrialIconChild(string iconName)
        {
            foreach (Transform child in trialButton.transform)
                if (string.Equals(child.name, iconName, System.StringComparison.OrdinalIgnoreCase))
                    return child.gameObject;
            return null;
        }
        GameObject LockFor(int slot) => slot == 1 ? batLock : slot == 3 ? knifeLock : slot == 4 ? pistolLock : slot == 6 ? ak47Lock : slot == 7 ? shotgunLock : slot == 8 ? flamethrowerLock : uziLock;

        // Locked slot: lock overlay on, weapon icon (first child image) dimmed.
        readonly System.Collections.Generic.Dictionary<Image, Color> iconColors = new System.Collections.Generic.Dictionary<Image, Color>();
        void ShowLock(Button slot, GameObject overlay, bool unlocked)
        {
            if (!slot) return;
            if (overlay && overlay.activeSelf == unlocked) overlay.SetActive(!unlocked);
            foreach (Transform child in slot.transform)
            {
                if (overlay && child.gameObject == overlay) continue;
                if (!child.TryGetComponent<Image>(out var icon)) continue;
                if (!iconColors.TryGetValue(icon, out var original)) iconColors[icon] = original = icon.color;
                icon.color = unlocked ? original : lockedIconTint;
                break;
            }
        }

        // Only three slots show: the previous weapon, the selected one (larger, centre) and the next. The arrows rotate the rest in.
        public float slotSpacing = 200f, centreScale = 1.18f, sideScale = .88f;
        Button[] Slots() => new[] { emptyHandsButton, batButton, vacuumButton, knifeButton, pistolButton, uziButton, ak47Button, shotgunButton, flamethrowerButton };
        void ArrangeCarousel()
        {
            var slots = Slots();
            int n = slots.Length, current = Mathf.Min(CurrentSlot(), n - 1);
            float blend = 1 - Mathf.Exp(-16 * Time.unscaledDeltaTime);
            for (int i = 0; i < n; i++)
            {
                if (!slots[i]) continue;
                int offset = ((i - current + n + n / 2) % n) - n / 2; // -1, 0, 1 are visible; further slots hide
                bool visible = Mathf.Abs(offset) <= 1;
                float x = Mathf.Clamp(offset, -1, 1) * slotSpacing;
                float scale = !visible ? 0f : offset == 0 ? centreScale : sideScale;
                var rt = (RectTransform)slots[i].transform;
                if (!slots[i].gameObject.activeSelf && visible) { slots[i].gameObject.SetActive(true); rt.anchoredPosition = new Vector2(x, rt.anchoredPosition.y); rt.localScale = Vector3.zero; }
                rt.anchoredPosition = Vector2.Lerp(rt.anchoredPosition, new Vector2(x, rt.anchoredPosition.y), blend);
                rt.localScale = Vector3.Lerp(rt.localScale, Vector3.one * scale, blend);
                if (!visible && rt.localScale.x < .03f) slots[i].gameObject.SetActive(false);
                if (offset == 0) rt.SetAsLastSibling();
            }
            if (previousButton) ((RectTransform)previousButton.transform).SetAsLastSibling();
            if (nextButton) ((RectTransform)nextButton.transform).SetAsLastSibling();
        }

        public void FitLayout()
        {
            if (!batButton) return;
            var strip = batButton.transform.parent as RectTransform;
            if (!strip || !(strip.parent is RectTransform area)) return;
            // Reserve the side regions for movement and interaction controls on tablets.
            // The strip holds the previous/next arrows plus one 200-unit slot per weapon.
            float stripWidth = 750f; // arrows plus three visible slots
            strip.localScale = Vector3.one * Mathf.Clamp((area.rect.width - 800f) / (stripWidth + 10f), .1f, 1f);
        }
    }
}
