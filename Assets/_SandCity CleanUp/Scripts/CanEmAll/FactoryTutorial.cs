using UnityEngine;
using UnityEngine.UI;
using TMPro;

namespace CanEmAll
{
    [DefaultExecutionOrder(-150)]
    public sealed class FactoryTutorial : MonoBehaviour
    {
        public enum Step { Explore, Look, Delivery, Approach, Knockout, Pickup, ApproachGrinder, Grinder, Processing, Collect, ApproachSales, Sell, Celebrate, Return, Upgrade, Complete }
        public const string DoneKey = "CanEmAll.Tutorial.v1.Done";
        public const string ReplayKey = "CanEmAll.Tutorial.v1.Replay";
        const string BonusKey = "CanEmAll.Tutorial.v1.StarterBonus";
        public bool Active { get; private set; }
        public Step Current { get; private set; }
        public bool HoldTimer => Active && Current < Step.Return;
        public bool AllowDelivery => Current == Step.Delivery && !creature;
        public FactoryUpgrade SuggestedUpgrade { get; private set; }
        public FactoryCreature TargetCreature => creature;
        public bool AwaitingUpgradePurchase => Active && (Current == Step.Return || Current == Step.Upgrade);
        public FactoryItem PickupTarget => Active && Current == Step.Pickup && creature && creature.Health <= 0 ? creature.GetComponent<FactoryItem>() : null;
        FactorySession session;
        FactoryHUD hud;
        FactoryCreature creature;
        Transform creatureHead;
        FactoryItem can;
        FactoryReceiver grinder, sales;
        [Header("Scene UI (edit these objects in the Hierarchy)")]
        [SerializeField] Canvas canvas;
        [SerializeField] RectTransform safe, panel;
        [SerializeField] TextMeshProUGUI heading, instruction, marker;
        [SerializeField] Image markerBackground;
        [SerializeField] Button skip;
        [SerializeField] Button continueButton;
        [Header("Animated button pointer")]
        [SerializeField] Image handPointer;
        [SerializeField] float handBounceDistance = 18f;
        [SerializeField] float handAnimationSpeed = 4f;
        RectTransform pointedControl;
        readonly Vector3[] controlCorners = new Vector3[4];
        [SerializeField] string tutorialTitle = "Tutorial";
        [Tooltip("Offset from the panel's authored position while the upgrade screen is open.")]
        [SerializeField] Vector2 upgradePanelOffset = new Vector2(0, 100);
        Vector2 panelPosition;
        Vector3 authoredPanelScale;
        readonly Vector3[] hintCorners = new Vector3[4];
        public float UpgradeHintBottomScreenY
        {
            get
            {
                if (!panel) return Screen.safeArea.yMax;
                panel.GetWorldCorners(hintCorners);
                return RectTransformUtility.WorldToScreenPoint(null, hintCorners[0]).y;
            }
        }
        GameObject moveControl;
        UnityEngine.UI.Outline highlight;
        Transform target;
        Vector3 startPosition;
        Quaternion startLook;
        bool explored, granted;
        int processedAtStart, soldAtStart;
        float celebrationAt, toastUntil;
        string toast;
        readonly Color accent = new Color(1f, .86f, .12f);

        void Awake() { session = GetComponent<FactorySession>(); }
        void Start()
        {
            hud = FindFirstObjectByType<FactoryHUD>();
            foreach (var r in FindObjectsByType<FactoryReceiver>(FindObjectsSortMode.None))
                if (r.sellsCans) sales = r; else grinder = r;
            BuildUI();
            CreateMarkerBackground();
            CreateHandPointer();
            panelPosition = panel.anchoredPosition;
            authoredPanelScale = panel.localScale;
            skip.onClick.AddListener(Skip);
            foreach (var area in FindObjectsByType<FactoryTouchArea>(FindObjectsSortMode.None))
                if (area.isJoystick) { moveControl = area.gameObject; break; }
            if (session.PersistProgress && ((session.Day == 1 && PlayerPrefs.GetInt(DoneKey, 0) == 0) || PlayerPrefs.GetInt(ReplayKey, 0) == 1)) Begin();
        }
        public void TryStartRequested()
        {
            if (!Active && session.PersistProgress && PlayerPrefs.GetInt(ReplayKey, 0) == 1) Begin();
        }
        public void Begin()
        {
            Active = true; creature = null; creatureHead = null; can = null; explored = false; granted = false;
            SuggestedUpgrade = null;
            processedAtStart = session.Processed; soldAtStart = session.Sold;
            if (session.PersistProgress) { PlayerPrefs.DeleteKey(ReplayKey); PlayerPrefs.Save(); }
            SetStep(Step.Explore);
        }
        public void RegisterCreature(FactoryCreature value)
        {
            if (!Active || creature) return;
            creature = value;
            foreach (var bone in value.GetComponentsInChildren<Transform>(true))
                if (bone.name == "Head") { creatureHead = bone; break; }
        }
        public void UpgradePurchased(FactoryUpgrade upgrade)
        {
            if (Active && Current == Step.Upgrade) Finish(false);
        }
        public void Skip() => Finish(true);
        void Finish(bool skipped)
        {
            if (!Active) return;
            Active = false; Current = Step.Complete; ClearHighlight(); target = null;
            if (continueButton) continueButton.interactable = true;
            if (session.PersistProgress) { PlayerPrefs.SetInt(DoneKey, skipped ? 2 : 1); PlayerPrefs.Save(); }
            toast = skipped ? "Tutorial skipped. You're ready to play!" : "Tutorial complete! You're ready for your next shift.";
            toastUntil = Time.unscaledTime + 4;
        }
        void SetStep(Step next)
        {
            Current = next; ClearHighlight(); target = null;
        }
        void Update()
        {
            if (!canvas) return;
            if (continueButton) continueButton.interactable = !AwaitingUpgradePurchase;
            bool modal = (GameManager.instance && GameManager.instance.SettingPanel && GameManager.instance.SettingPanel.activeInHierarchy);
            var pause = FindFirstObjectByType<FactoryPause>();
            modal |= pause && pause.panel && pause.panel.activeInHierarchy;
            if (Active && Current != Step.Upgrade && !modal && UnityEngine.InputSystem.Keyboard.current != null && UnityEngine.InputSystem.Keyboard.current.f1Key.wasPressedThisFrame) Skip();
            canvas.enabled = !modal && (Active || Time.unscaledTime < toastUntil);
            skip.gameObject.SetActive(Active && Current != Step.Upgrade);
            marker.gameObject.SetActive(false);
            if (markerBackground) markerBackground.gameObject.SetActive(false);
            if (!Active) { FirstUseHints(); heading.text = "GOOD TO KNOW"; instruction.text = toast; return; }
            heading.text = tutorialTitle;
            target = null;
            if (Current == Step.Upgrade)
            {
                PrepareUpgrade();
                if (!Active) return;
                instruction.text = SuggestedUpgrade
                    ? "Buy " + SuggestedUpgrade.title + (SuggestedUpgrade.effect == UpgradeEffect.Damage
                        ? " for stronger punches and longer hit range."
                        : ". " + SuggestedUpgrade.description)
                    : "All available upgrades are complete. You're ready!";
                if (!SuggestedUpgrade) Finish(false);
                else HighlightUpgrade();
                return;
            }
            if (Current == Step.Return && session.Phase == ShiftPhase.Upgrades) { SetStep(Step.Upgrade); return; }
            if (session.Phase == ShiftPhase.Upgrades && Current < Step.Return)
            {
                // A pit fall can end the practice shift. Restart the lesson without resetting the save.
                Begin(); session.NextShiftButton();
            }
            if (session.Phase == ShiftPhase.LiftTravel || session.Phase == ShiftPhase.AwaitingExit)
            {
                instruction.text = "Welcome! Leave the lift when its doors open.";
                target = session.liftExitThreshold; return;
            }
            if (Time.timeScale <= 0 || modal || session.player.input.Blocked) return;
            var player = session.player;
            if (Current >= Step.Processing && Current <= Step.Sell && session.Sold > soldAtStart)
            {
                SetStep(Step.Celebrate); celebrationAt = Time.time;
            }
            switch (Current)
            {
                case Step.Explore:
                    HighlightObject(moveControl);
                    instruction.text = "Use the joystick to move.";
                    if (!explored) { startPosition = player.transform.position; explored = true; }
                    if (Vector3.Distance(startPosition, player.transform.position) > 1)
                    {
                        startLook = player.view.transform.rotation;
                        SetStep(Step.Look);
                    }
                    break;
                case Step.Look:
                    instruction.text = "Swipe to look around.";
                    if (Quaternion.Angle(startLook, player.view.transform.rotation) > 25) SetStep(Step.Delivery);
                    break;
                case Step.Delivery:
                    instruction.text = "Your first creature is arriving. Watch the truck!"; target = session.truck;
                    if (creature && !creature.Delivering) SetStep(Step.Approach);
                    break;
                case Step.Approach:
                    instruction.text = "Get close to hit it and knock it out";
                    target = creature ? creature.transform : null;
                    if (creature && creature.Health <= 0) SetStep(Step.Pickup);
                    else if (creature && CreatureDistance() <= player.punchReach + .4f) SetStep(Step.Knockout);
                    break;
                case Step.Knockout:
                    instruction.text = "Tap the punch button to knock out the creature."; target = creature ? creature.transform : null; Highlight(hud.punch);
                    if (creature && creature.Health <= 0) SetStep(Step.Pickup);
                    else if (creature && CreatureDistance() > player.punchReach + .8f) SetStep(Step.Approach);
                    break;
                case Step.Pickup:
                    instruction.text = "Tap the pick button to pick up the creature."; target = creature ? creature.transform : null; Highlight(hud.grab);
                    if (player.Held && player.Held.GetComponent<FactoryCreature>() == creature) SetStep(Step.ApproachGrinder);
                    if (session.Processed > processedAtStart) SetStep(Step.Processing);
                    break;
                case Step.ApproachGrinder:
                    instruction.text = "Carry the creature to the grinder."; target = grinder ? grinder.transform : null;
                    if (session.Processed > processedAtStart) SetStep(Step.Processing);
                    else if (!player.Held) SetStep(Step.Pickup);
                    else if (ReceiverDistance(grinder) <= 1.5f) SetStep(Step.Grinder);
                    break;
                case Step.Grinder:
                    instruction.text = "Aim into the grinder opening and throw the creature in."; target = grinder ? grinder.transform : null; Highlight(hud.throwing);
                    if (session.Processed > processedAtStart) SetStep(Step.Processing);
                    else if (player.Held && ReceiverDistance(grinder) > 2.2f) SetStep(Step.ApproachGrinder);
                    break;
                case Step.Processing:
                    instruction.text = "Nice! The machine turns the creature into a can. Watch the outlet."; target = session.canOutlet;
                    can = FindCan(); if (can) SetStep(Step.Collect);
                    break;
                case Step.Collect:
                    instruction.text = "Pick it up, your can is ready to sell"; if (!can || !can.gameObject.activeInHierarchy) can = FindCan(); target = can ? can.transform : session.canOutlet; Highlight(hud.grab);
                    if (player.Held && player.Held.kind == FactoryItemKind.Can) { can = player.Held; SetStep(Step.ApproachSales); }
                    break;
                case Step.ApproachSales:
                    instruction.text = "Get near the sales funnel"; target = sales ? sales.transform : null;
                    if (!player.Held) SetStep(Step.Collect);
                    else if (ReceiverDistance(sales) <= 2f) SetStep(Step.Sell);
                    break;
                case Step.Sell:
                    instruction.text = "Drop or throw the can into the sales funnel to sell it"; target = sales ? sales.transform : null; Highlight(hud.throwing);
                    if (player.Held && ReceiverDistance(sales) > 2.7f) SetStep(Step.ApproachSales);
                    break;
                case Step.Celebrate:
                    instruction.text = "FIRST SALE! Great work — let's finish your training shift.";
                    if (Time.time - celebrationAt > 2) { SetStep(Step.Return); session.FinishTutorialShift(); }
                    break;
                case Step.Return:
                    instruction.text = session.Phase == ShiftPhase.Returning ? "Heading back. Next: your first upgrade!" : "Shift complete! Return to the lift when the door opens.";
                    target = session.elevator;
                    break;
            }
        }
        float ReceiverDistance(FactoryReceiver receiver)
        {
            if (!receiver) return float.PositiveInfinity;
            var collider = receiver.GetComponent<Collider>();
            var position = session.player.transform.position;
            if (collider) return Vector3.Distance(position, collider.bounds.ClosestPoint(position));
            return Vector3.Distance(position, receiver.transform.position);
        }
        float CreatureDistance()
        {
            var delta = creature.transform.position - session.player.transform.position;
            delta.y = 0;
            return delta.magnitude;
        }
        FactoryItem FindCan()
        {
            foreach (var item in FindObjectsByType<FactoryItem>(FindObjectsSortMode.None))
                if (item.kind == FactoryItemKind.Can && !item.Consumed) return item;
            return null;
        }
        void PrepareUpgrade()
        {
            if (granted) return; granted = true;
            foreach (var u in session.upgrades)
            {
                if (session.Level(u) >= u.maxLevel || (u.prerequisite && session.Level(u.prerequisite) == 0)) continue;
                if (!SuggestedUpgrade || u.Cost(session.Level(u)) < SuggestedUpgrade.Cost(session.Level(SuggestedUpgrade))) SuggestedUpgrade = u;
            }
            if (!SuggestedUpgrade) return;
            int missing = Mathf.Max(0, SuggestedUpgrade.Cost(session.Level(SuggestedUpgrade)) - session.Money);
            if (missing > 0 && PlayerPrefs.GetInt(BonusKey, 0) == 0)
            {
                session.GrantCashReward(missing);
                if (session.PersistProgress) { PlayerPrefs.SetInt(BonusKey, 1); PlayerPrefs.Save(); }
            }
            else if (missing > 0)
            {
                // Replays cannot farm starter money or leave a player trapped without funds.
                Finish(false); toast = "Training complete! Save cash from future shifts to buy your next upgrade.";
            }
        }
        void HighlightUpgrade()
        {
            var screen = hud.upgradeScreenView;
            if (!screen) return;
            var category = FactoryUpgradeScreen.CategoryFor(SuggestedUpgrade.effect);
            if (screen.SelectedCategory != category)
            {
                instruction.text = "Open " + category.ToString().ToUpperInvariant() + " to find " + SuggestedUpgrade.title + ".";
                Highlight(screen.categoryButtons[(int)category]);
                return;
            }
            var button = screen.RevealUpgrade(SuggestedUpgrade);
            if (button) Highlight(button);
        }
        void Highlight(Button button)
        {
            if (button) HighlightObject(button.gameObject);
        }
        void HighlightObject(GameObject control)
        {
            if (!control || pointedControl == control.transform) return;
            ClearHighlight(); pointedControl = control.transform as RectTransform;
            if (!control.GetComponent<Graphic>()) return;
            highlight = control.AddComponent<UnityEngine.UI.Outline>();
            highlight.effectColor = accent; highlight.effectDistance = new Vector2(5, -5); highlight.useGraphicAlpha = false;
        }
        void ClearHighlight() { if (highlight) Destroy(highlight); highlight = null; pointedControl = null; if (handPointer) handPointer.gameObject.SetActive(false); }
        [ContextMenu("Create Animated Hand Pointer")]
        public void CreateHandPointer()
        {
            if (handPointer || !safe) return;
            var go = new GameObject("Animated Hand Pointer", typeof(RectTransform), typeof(Image));
            go.transform.SetParent(safe, false);
            handPointer = go.GetComponent<Image>();
            var style = FactoryTutorialStyle.Load();
            handPointer.sprite = style ? style.hand : null;
            handPointer.preserveAspect = true;
            handPointer.raycastTarget = false;
            var r = handPointer.rectTransform;
            r.sizeDelta = new Vector2(115, 84);
            r.pivot = new Vector2(.96f, .58f);
            var shadow = go.AddComponent<Shadow>();
            shadow.effectColor = new Color(0, 0, 0, .8f); shadow.effectDistance = new Vector2(3, -3);
            go.SetActive(false);
        }
        void AnimateHandPointer()
        {
            if (!handPointer) return;
            bool swipe = Current == Step.Look && session.Phase == ShiftPhase.Working && !session.player.input.Blocked;
            bool visible = Active && canvas.enabled && (swipe || (pointedControl && pointedControl.gameObject.activeInHierarchy));
            handPointer.gameObject.SetActive(visible);
            if (!visible) return;
            if (swipe)
            {
                // Demonstrate a horizontal swipe in the clear camera-look area, away from action buttons.
                var rect = safe.rect;
                var pointer = handPointer.rectTransform;
                pointer.anchoredPosition = new Vector2(rect.center.x + Mathf.Sin(Time.unscaledTime * 2f) * rect.width * .06f, rect.yMin + rect.height * .6f);
                pointer.localScale = Vector3.one;
                pointer.localRotation = Quaternion.Euler(0, 0, 90);
                return;
            }
            var sourceCanvas = pointedControl.GetComponentInParent<Canvas>();
            var camera = sourceCanvas && sourceCanvas.renderMode != RenderMode.ScreenSpaceOverlay ? sourceCanvas.worldCamera : null;
            pointedControl.GetWorldCorners(controlCorners);
            Vector2 left = RectTransformUtility.WorldToScreenPoint(camera, (controlCorners[0] + controlCorners[1]) * .5f);
            Vector2 right = RectTransformUtility.WorldToScreenPoint(camera, (controlCorners[2] + controlCorners[3]) * .5f);
            bool fromRight = (left.x + right.x) * .5f < Screen.safeArea.center.x;
            if (Current == Step.Upgrade) fromRight = !fromRight;
            float handSpace = (handPointer.rectTransform.rect.width * 1.06f + handBounceDistance + 12) * canvas.scaleFactor;
            if (fromRight && right.x + handSpace > Screen.safeArea.xMax) fromRight = false;
            else if (!fromRight && left.x - handSpace < Screen.safeArea.xMin) fromRight = true;
            RectTransformUtility.ScreenPointToLocalPointInRectangle(safe, fromRight ? right : left, null, out var edge);
            float wave = .5f + .5f * Mathf.Sin(Time.unscaledTime * handAnimationSpeed);
            var r = handPointer.rectTransform;
            r.localRotation = Quaternion.identity;
            r.anchoredPosition = edge + Vector2.right * (fromRight ? 1 : -1) * (6 + handBounceDistance * wave);
            // Mirror the existing right-pointing hand so its fingertip always faces the button.
            float pulse = 1 + .06f * (1 - wave);
            r.localScale = new Vector3((fromRight ? -1 : 1) * pulse, pulse, 1);
        }
        void LateUpdate()
        {
            if (!canvas) return;
            Rect area = Screen.safeArea;
            panel.anchoredPosition = panelPosition + (session.Phase == ShiftPhase.Upgrades ? upgradePanelOffset : Vector2.zero);
            safe.anchorMin = new Vector2(area.xMin / Screen.width, area.yMin / Screen.height);
            safe.anchorMax = new Vector2(area.xMax / Screen.width, area.yMax / Screen.height);
            float panelWidth = panel.rect.width * authoredPanelScale.x;
            float availableWidth = Mathf.Max(1, area.width / canvas.scaleFactor - 40);
            panel.localScale = authoredPanelScale * Mathf.Min(1, availableWidth / Mathf.Max(1, panelWidth));
            if (highlight) highlight.effectColor = Color.Lerp(accent, Color.white, .5f + .5f * Mathf.Sin(Time.unscaledTime * 5));
            AnimateHandPointer();
            if (!Active || !target || !canvas.enabled || session.Phase == ShiftPhase.Upgrades) return;
            bool creatureMarker = creature && target == creature.transform;
            Vector3 anchor = target.position + Vector3.up * .7f;
            if (creatureMarker && creatureHead) anchor = creatureHead.position + Vector3.up * .25f;
            Vector3 point = session.player.view.WorldToScreenPoint(anchor);
            if (creatureMarker && point.z > 0)
            {
                // Keep the whole label above the animated head, even when viewed from far away.
                var labelRect = markerBackground ? markerBackground.rectTransform : marker.rectTransform;
                point.y += (labelRect.rect.height * .5f + 10) * canvas.scaleFactor;
            }
            if (point.z < 0) { point.x = Screen.width - point.x; point.y = area.center.y; }
            float inset = Mathf.Min(area.width * .25f, 230 * canvas.scaleFactor);
            point.x = Mathf.Clamp(point.x, area.xMin + inset, area.xMax - inset);
            float bottomInset = Mathf.Min(area.height * .25f, 130 * canvas.scaleFactor);
            float topInset = Mathf.Min(area.height * .35f, 260 * canvas.scaleFactor);
            point.y = Mathf.Clamp(point.y, area.yMin + bottomInset, area.yMax - topInset);
            RectTransformUtility.ScreenPointToLocalPointInRectangle(safe, point, null, out var local);
            marker.rectTransform.anchoredPosition = local;
            marker.text = "▼  " + TargetLabel() + "  " + Mathf.RoundToInt(Vector3.Distance(session.player.transform.position, target.position)) + "m";
            marker.gameObject.SetActive(true);
            if (markerBackground)
            {
                markerBackground.rectTransform.anchoredPosition = local;
                markerBackground.gameObject.SetActive(true);
            }
        }
        string TargetLabel() => Current == Step.Explore ? "LIFT EXIT" : Current == Step.Return ? "LIFT" : Current == Step.Grinder || Current == Step.ApproachGrinder ? "GRINDER" : Current == Step.Sell || Current == Step.ApproachSales ? "SELL HERE" : Current == Step.Processing ? "CAN OUTLET" : Current == Step.Collect ? "CAN" : Current == Step.Delivery ? "TRUCK" : "CREATURE";
        [ContextMenu("Create Readable Target Marker")]
        public void CreateMarkerBackground()
        {
            if (markerBackground || !marker) return;
            var go = new GameObject("Target Marker Background", typeof(RectTransform), typeof(Image));
            go.transform.SetParent(marker.transform.parent, false);
            go.transform.SetSiblingIndex(marker.transform.GetSiblingIndex());
            markerBackground = go.GetComponent<Image>();
            markerBackground.color = new Color(.025f, .055f, .12f, .94f);
            markerBackground.raycastTarget = false;
            var rect = markerBackground.rectTransform;
            rect.anchorMin = marker.rectTransform.anchorMin;
            rect.anchorMax = marker.rectTransform.anchorMax;
            rect.pivot = marker.rectTransform.pivot;
            rect.anchoredPosition = marker.rectTransform.anchoredPosition;
            rect.sizeDelta = marker.rectTransform.sizeDelta + new Vector2(20, 8);
            marker.color = Color.white;
            marker.fontStyle = FontStyles.Bold;
            marker.outlineWidth = .15f;
            marker.outlineColor = new Color32(0, 0, 0, 255);
            go.SetActive(marker.gameObject.activeSelf);
        }
        void FirstUseHints()
        {
            if (Time.unscaledTime < toastUntil || session.Phase != ShiftPhase.Working || session.player.input.Blocked) return;
            if (session.player.bat && session.player.bat.Selected) Hint("Bat", "BAT: stronger hits. Watch your stamina between swings.");
            else if (session.player.vacuum && session.player.vacuum.Selected) Hint("Vacuum", "VACUUM: hold suction to collect cans or knocked-out creatures. Fire to eject.");
            else if (session.player.Held && session.player.Held.kind == FactoryItemKind.Crate) Hint("Crate", "CRATE: load loose cans or knocked-out creatures, then carry them together.");
        }
        void Hint(string key, string text)
        {
            key = "CanEmAll.Tutorial.Hint." + key;
            if (PlayerPrefs.GetInt(key, 0) == 1) return;
            toast = text; toastUntil = Time.unscaledTime + 6;
            if (session.PersistProgress) { PlayerPrefs.SetInt(key, 1); PlayerPrefs.Save(); }
        }
        [ContextMenu("Create Tutorial Scene UI")]
        public void BuildUI()
        {
            if (canvas) return;
            var root = new GameObject("Playable Tutorial", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            root.transform.SetParent(transform, false); canvas = root.GetComponent<Canvas>(); canvas.renderMode = RenderMode.ScreenSpaceOverlay; canvas.sortingOrder = 150;
            var scaler = root.GetComponent<CanvasScaler>(); scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize; scaler.referenceResolution = new Vector2(1920, 1080); scaler.matchWidthOrHeight = .5f;
            safe = new GameObject("Safe Area", typeof(RectTransform)).GetComponent<RectTransform>(); safe.SetParent(root.transform, false); safe.anchorMin = Vector2.zero; safe.anchorMax = Vector2.one; safe.offsetMin = safe.offsetMax = Vector2.zero;
            panel = new GameObject("Instruction", typeof(RectTransform), typeof(Image)).GetComponent<RectTransform>(); panel.SetParent(safe, false);
            panel.anchorMin = panel.anchorMax = new Vector2(.5f, 1); panel.pivot = new Vector2(.5f, 1); panel.anchoredPosition = new Vector2(0, -105); panel.sizeDelta = new Vector2(720, 142);
            var bg = panel.GetComponent<Image>(); var style = FactoryTutorialStyle.Load();
            bg.sprite = style ? style.panel : null; bg.color = Color.white; bg.type = Image.Type.Sliced; bg.raycastTarget = false;
            heading = Label(panel, "Heading", 25); heading.color = accent; Place(heading.rectTransform, new Vector2(30, -16), new Vector2(490, 32));
            instruction = Label(panel, "Instruction", 27); instruction.enableAutoSizing = true; instruction.fontSizeMin = 21; instruction.fontSizeMax = 27; Place(instruction.rectTransform, new Vector2(30, -54), new Vector2(660, 70));
            skip = MakeButton(panel, "SKIP", null); Place((RectTransform)skip.transform, new Vector2(552, -10), new Vector2(140, 44));
            marker = Label(safe, "Target marker", 25); marker.alignment = TextAlignmentOptions.Center; marker.color = accent; marker.rectTransform.sizeDelta = new Vector2(330, 48);
            marker.outlineWidth = .18f; marker.outlineColor = Color.black;
            heading.text = tutorialTitle;
            instruction.text = "Use the joystick to move.";
            marker.text = "▼  TARGET  10m";
            marker.gameObject.SetActive(false);
        }
        static TextMeshProUGUI Label(Transform parent, string name, int size)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(TextMeshProUGUI)); go.transform.SetParent(parent, false);
            var text = go.GetComponent<TextMeshProUGUI>(); var style = FactoryTutorialStyle.Load(); text.font = style && style.font ? style.font : TMP_Settings.defaultFontAsset; text.fontSize = size; text.fontStyle = FontStyles.Bold; text.color = Color.white; text.raycastTarget = false; return text;
        }
        static void Place(RectTransform r, Vector2 pos, Vector2 size) { r.anchorMin = r.anchorMax = r.pivot = new Vector2(0, 1); r.anchoredPosition = pos; r.sizeDelta = size; }
        static Button MakeButton(Transform parent, string caption, UnityEngine.Events.UnityAction action)
        {
            var go = new GameObject(caption, typeof(RectTransform), typeof(Image), typeof(Button)); go.transform.SetParent(parent, false);
            var style = FactoryTutorialStyle.Load(); var image = go.GetComponent<Image>(); image.sprite = style ? style.button : null; image.color = Color.white; image.type = Image.Type.Sliced;
            var b = go.GetComponent<Button>(); if (action != null) b.onClick.AddListener(action);
            var text = Label(go.transform, "Label", 20); text.text = caption; text.alignment = TextAlignmentOptions.Center;
            text.rectTransform.anchorMin = Vector2.zero; text.rectTransform.anchorMax = Vector2.one; text.rectTransform.offsetMin = text.rectTransform.offsetMax = Vector2.zero;
            go.AddComponent<FactoryUIFeedback>(); return b;
        }
        public static void AddReplayButton(Transform settings)
        {
            if (settings.GetComponentInChildren<FactoryTutorialReplayButton>(true)) return;
            var existing = settings.Find("REPLAY TUTORIAL NEXT SHIFT");
            if (existing) { existing.gameObject.AddComponent<FactoryTutorialReplayButton>(); return; }
            var button = MakeButton(settings, "REPLAY TUTORIAL NEXT SHIFT", null);
            var r = (RectTransform)button.transform; r.anchorMin = r.anchorMax = new Vector2(.5f, 0); r.pivot = new Vector2(.5f, 0); r.anchoredPosition = new Vector2(0, 28); r.sizeDelta = new Vector2(430, 58);
            button.gameObject.AddComponent<FactoryTutorialReplayButton>();
        }
        void OnDestroy() { ClearHighlight(); }
    }
}
