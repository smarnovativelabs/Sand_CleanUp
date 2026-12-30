using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace CanEmAll
{
    /// <summary>
    /// Spawns locked weapon trial pickups across up to four points on one side of the sci-fi barrier,
    /// rotates weapons each shift (randomly selecting points when fewer than 4 weapons are locked),
    /// and shows a "Watch AD / Try this for Free for 2 Shifts" hover panel.
    /// </summary>
    [DefaultExecutionOrder(310)]
    public sealed class FactoryTrialPickupManager : MonoBehaviour
    {
        static readonly UpgradeEffect[] AllWeapons =
        {
            UpgradeEffect.UnlockBat,
            UpgradeEffect.UnlockKnife,
            UpgradeEffect.UnlockPistol,
            UpgradeEffect.UnlockUzi,
            UpgradeEffect.UnlockAK47,
            UpgradeEffect.UnlockShotgun,
            UpgradeEffect.UnlockFlamethrower
        };

        struct SpawnedEntry
        {
            public Transform point;
            public GameObject instance;
            public UpgradeEffect weapon;
        }

        [Header("References")]
        public FactorySession session;
        public FactoryWeaponSelection weaponSelection;
        public FactoryHUD hud;

        [Header("Spawn Points (4 points on barrier side)")]
        public Transform[] spawnPoints;

        [Header("Pickup Prefabs")]
        public GameObject batPickupPrefab;
        public GameObject vacuumPickupPrefab;
        public GameObject knifePickupPrefab;
        public GameObject pistolPickupPrefab;
        public GameObject uziPickupPrefab;
        public GameObject ak47PickupPrefab;
        public GameObject shotgunPickupPrefab;
        public GameObject flamethrowerPickupPrefab;

        [Header("Weapon Icons")]
        public Sprite batIcon;
        public Sprite vacuumIcon;
        public Sprite knifeIcon;
        public Sprite pistolIcon;
        public Sprite uziIcon;
        public Sprite ak47Icon;
        public Sprite shotgunIcon;
        public Sprite flamethrowerIcon;

        [Header("Hover Settings")]
        public float hoverDistance = 4.5f;
        public float hoverSphereRadius = 0.3f;

        [Header("Hover Panel UI (Scene or Auto-Created)")]
        public GameObject hoverPanel;
        public Image hoverIconImage;
        public TextMeshProUGUI hoverTitleText;
        public TextMeshProUGUI hoverDescText;
        public Button hoverWatchButton;
        public Button hoverTryItButton;

        readonly List<UpgradeEffect> lockedBuffer = new List<UpgradeEffect>(4);
        readonly List<Transform> validPoints = new List<Transform>(4);
        readonly List<Transform> pointPool = new List<Transform>(4);
        readonly List<SpawnedEntry> spawnedEntries = new List<SpawnedEntry>(4);
        readonly Dictionary<Transform, UpgradeEffect> lastAssignment = new Dictionary<Transform, UpgradeEffect>(4);
        readonly RaycastHit[] hits = new RaycastHit[16];

        int lastRefreshedDay = -1;
        bool wasWorking;
        bool clickWired;

        FactoryTrialPickup hoveredPickup;

        void Start()
        {
            if (!session) session = FindFirstObjectByType<FactorySession>();
            if (!weaponSelection) weaponSelection = FindFirstObjectByType<FactoryWeaponSelection>();
            if (!hud) hud = FindFirstObjectByType<FactoryHUD>();
            EnsureHoverPanel();
            if (hoverPanel) hoverPanel.SetActive(false);
        }

        void Update()
        {
            if (!session || !session.player)
            {
                HideHoverPanel();
                return;
            }

            bool working = session.Phase == ShiftPhase.Working;
            if (working && (!wasWorking || lastRefreshedDay != session.Day))
            {
                lastRefreshedDay = session.Day;
                RefreshPickupsForShift();
            }
            else if (!working && (wasWorking || spawnedEntries.Count > 0))
            {
                ClearSpawned();
            }
            wasWorking = working;

            // Remove any spawned weapon immediately once unlocked (trial started or upgrade purchased).
            for (int i = spawnedEntries.Count - 1; i >= 0; i--)
            {
                var entry = spawnedEntries[i];
                if (!entry.instance)
                {
                    spawnedEntries.RemoveAt(i);
                    continue;
                }
                if (session.WeaponUnlocked(entry.weapon))
                {
                    Destroy(entry.instance);
                    spawnedEntries.RemoveAt(i);
                }
            }

            UpdateHover();
        }

        public void RefreshPickupsForShift()
        {
            ClearSpawned();

            if (!session) return;

            validPoints.Clear();
            if (spawnPoints != null)
            {
                for (int i = 0; i < spawnPoints.Length; i++)
                    if (spawnPoints[i]) validPoints.Add(spawnPoints[i]);
            }
            if (validPoints.Count == 0) return;

            lockedBuffer.Clear();
            for (int i = 0; i < AllWeapons.Length; i++)
            {
                var w = AllWeapons[i];
                if (!session.WeaponUnlocked(w) && PrefabFor(w) != null)
                    lockedBuffer.Add(w);
            }

            int lockedCount = lockedBuffer.Count;
            if (lockedCount == 0)
            {
                lastAssignment.Clear();
                return;
            }

            // Select active points:
            // - If lockedCount >= total points (4+), all points stay active (fixed).
            // - If lockedCount < total points (1..3), randomly pick lockedCount points each shift.
            pointPool.Clear();
            pointPool.AddRange(validPoints);

            int activeCount = Mathf.Min(lockedCount, validPoints.Count);
            if (lockedCount < validPoints.Count)
                Shuffle(pointPool);

            // Shuffle locked weapons so weapons change across shifts.
            Shuffle(lockedBuffer);

            // Avoid repeating the exact same point -> weapon mapping across consecutive shifts when possible.
            if (activeCount >= 2 && MatchesLastAssignment(pointPool, lockedBuffer, activeCount))
            {
                if (lockedCount > activeCount)
                {
                    // Swap one active weapon with an unused locked weapon.
                    (lockedBuffer[0], lockedBuffer[activeCount]) = (lockedBuffer[activeCount], lockedBuffer[0]);
                }
                else
                {
                    // Rotate assigned weapons by 1 slot so every point gets a different weapon.
                    var first = lockedBuffer[0];
                    for (int i = 0; i < activeCount - 1; i++)
                        lockedBuffer[i] = lockedBuffer[i + 1];
                    lockedBuffer[activeCount - 1] = first;
                }
            }

            lastAssignment.Clear();
            for (int i = 0; i < activeCount; i++)
            {
                var pt = pointPool[i];
                var w = lockedBuffer[i];
                var instance = SpawnAt(w, pt);
                if (instance)
                {
                    spawnedEntries.Add(new SpawnedEntry { point = pt, instance = instance, weapon = w });
                    lastAssignment[pt] = w;
                }
            }
        }

        bool MatchesLastAssignment(List<Transform> points, List<UpgradeEffect> weapons, int count)
        {
            if (lastAssignment.Count != count) return false;
            for (int i = 0; i < count; i++)
            {
                if (!lastAssignment.TryGetValue(points[i], out var prev) || prev != weapons[i])
                    return false;
            }
            return true;
        }

        void ClearSpawned()
        {
            for (int i = 0; i < spawnedEntries.Count; i++)
            {
                if (spawnedEntries[i].instance)
                    Destroy(spawnedEntries[i].instance);
            }
            spawnedEntries.Clear();
            hoveredPickup = null;
            HideHoverPanel();
        }

        GameObject SpawnAt(UpgradeEffect weapon, Transform point)
        {
            var prefab = PrefabFor(weapon);
            if (!prefab || !point) return null;
            var instance = Instantiate(prefab, point.position, point.rotation, point);
            if (instance.TryGetComponent<FactoryTrialPickup>(out var pickup))
                pickup.weapon = weapon;
            return instance;
        }

        GameObject PrefabFor(UpgradeEffect weapon) => weapon switch
        {
            UpgradeEffect.UnlockBat => batPickupPrefab,
            UpgradeEffect.UnlockKnife => knifePickupPrefab,
            UpgradeEffect.UnlockPistol => pistolPickupPrefab,
            UpgradeEffect.UnlockUzi => uziPickupPrefab,
            UpgradeEffect.UnlockAK47 => ak47PickupPrefab,
            UpgradeEffect.UnlockShotgun => shotgunPickupPrefab,
            UpgradeEffect.UnlockFlamethrower => flamethrowerPickupPrefab,
            _ => null
        };

        Sprite IconFor(UpgradeEffect weapon) => weapon switch
        {
            UpgradeEffect.UnlockBat => batIcon,
            UpgradeEffect.UnlockKnife => knifeIcon,
            UpgradeEffect.UnlockPistol => pistolIcon,
            UpgradeEffect.UnlockUzi => uziIcon,
            UpgradeEffect.UnlockAK47 => ak47Icon,
            UpgradeEffect.UnlockShotgun => shotgunIcon,
            UpgradeEffect.UnlockFlamethrower => flamethrowerIcon,
            _ => null
        };

        static void Shuffle<T>(List<T> list)
        {
            for (int i = list.Count - 1; i > 0; i--)
            {
                int j = Random.Range(0, i + 1);
                (list[i], list[j]) = (list[j], list[i]);
            }
        }

        void UpdateHover()
        {
            var player = session.player;
            if (session.Phase != ShiftPhase.Working
                || !player.view
                || !player.input
                || player.input.Blocked
                || player.TutorialEquipmentLocked
                || Time.timeScale <= 0f
                || (weaponSelection && weaponSelection.TrialAdPending)
                || spawnedEntries.Count == 0)
            {
                hoveredPickup = null;
                HideHoverPanel();
                return;
            }

            FactoryTrialPickup found = RaycastPickup(new Ray(player.view.transform.position, player.view.transform.forward));
            if (!found && player.input.DesktopWorldPointer && Mouse.current != null)
            {
                found = RaycastPickup(player.view.ScreenPointToRay(Mouse.current.position.ReadValue()));
            }

            hoveredPickup = found;
            if (!hoveredPickup || session.WeaponUnlocked(hoveredPickup.weapon))
            {
                HideHoverPanel();
                return;
            }

            ShowHoverPanel(hoveredPickup.weapon);

            if (Keyboard.current != null && Keyboard.current.eKey.wasPressedThisFrame)
                OnWatchAdClicked();
        }

        FactoryTrialPickup RaycastPickup(Ray ray)
        {
            int count = Physics.RaycastNonAlloc(ray, hits, hoverDistance, FactoryBarrierLayer.QueryMask, QueryTriggerInteraction.Collide);
            FactoryTrialPickup best = FindClosestPickup(count, out float nearest);
            if (best) return best;

            count = Physics.SphereCastNonAlloc(ray, hoverSphereRadius, hits, nearest, FactoryBarrierLayer.QueryMask, QueryTriggerInteraction.Collide);
            return FindClosestPickup(count, out _);
        }

        FactoryTrialPickup FindClosestPickup(int count, out float nearest)
        {
            nearest = hoverDistance;
            FactoryTrialPickup best = null;
            var playerTransform = session.player.transform;
            for (int i = 0; i < count; i++)
            {
                var hit = hits[i];
                if (!hit.collider || hit.collider.transform.IsChildOf(playerTransform) || hit.distance >= nearest)
                    continue;
                var pickup = hit.collider.GetComponentInParent<FactoryTrialPickup>();
                if (pickup)
                {
                    nearest = hit.distance;
                    best = pickup;
                }
                else if (!hit.collider.isTrigger)
                {
                    nearest = hit.distance;
                    best = null;
                }
            }
            return best;
        }

        void OnWatchAdClicked()
        {
            if (!hoveredPickup || !weaponSelection) return;
            var weapon = hoveredPickup.weapon;
            if (session.WeaponUnlocked(weapon)) return;
            weaponSelection.OfferTrial(weapon);
        }

        void ShowHoverPanel(UpgradeEffect weapon)
        {
            if (!hoverPanel) EnsureHoverPanel();
            if (!hoverPanel) return;

            if (!hoverPanel.activeSelf)
                hoverPanel.SetActive(true);

            if (hoverIconImage)
            {
                var sprite = IconFor(weapon);
                hoverIconImage.sprite = sprite;
                hoverIconImage.enabled = sprite != null;
            }
            if (hoverTitleText) hoverTitleText.text = "Watch AD";
            if (hoverDescText) hoverDescText.text = "Try this for Free for 2 Shifts";
        }

        void HideHoverPanel()
        {
            if (hoverPanel && hoverPanel.activeSelf)
                hoverPanel.SetActive(false);
        }

        void EnsureHoverPanel()
        {
            if (hoverPanel)
            {
                if (!hoverIconImage) hoverIconImage = hoverPanel.transform.Find("WeaponIcon")?.GetComponent<Image>();
                if (!hoverTitleText) hoverTitleText = hoverPanel.transform.Find("Title")?.GetComponent<TextMeshProUGUI>();
                if (!hoverDescText) hoverDescText = hoverPanel.transform.Find("Description")?.GetComponent<TextMeshProUGUI>();
                if (!hoverWatchButton) hoverWatchButton = hoverPanel.GetComponent<Button>();
                if (!hoverTryItButton)
                {
                    foreach (var btn in hoverPanel.GetComponentsInChildren<Button>(true))
                    {
                        if (btn != hoverWatchButton) { hoverTryItButton = btn; break; }
                    }
                }
                if (!clickWired)
                {
                    foreach (var btn in hoverPanel.GetComponentsInChildren<Button>(true))
                    {
                        if (btn.targetGraphic) btn.targetGraphic.raycastTarget = true;
                        btn.onClick.AddListener(OnWatchAdClicked);
                    }
                    clickWired = true;
                }
                return;
            }
            BuildHoverPanel();
        }

        void BuildHoverPanel()
        {
            if (hoverPanel) return;

            Transform parent = hud ? hud.transform : null;
            if (!parent)
            {
                var canvas = FindFirstObjectByType<Canvas>();
                if (canvas) parent = canvas.transform;
            }
            if (!parent) return;

            TMP_FontAsset font = hud && hud.objective ? hud.objective.font : null;

            hoverPanel = new GameObject("TrialWeaponHoverPanel", typeof(RectTransform), typeof(Image), typeof(Button));
            hoverPanel.transform.SetParent(parent, false);

            var panelRect = (RectTransform)hoverPanel.transform;
            panelRect.anchorMin = new Vector2(0.5f, 0.5f);
            panelRect.anchorMax = new Vector2(0.5f, 0.5f);
            panelRect.pivot = new Vector2(0.5f, 0.5f);
            panelRect.anchoredPosition = new Vector2(0f, -155f);
            panelRect.sizeDelta = new Vector2(460f, 128f);

            var bg = hoverPanel.GetComponent<Image>();
            if (hud && hud.buttonDark)
            {
                bg.sprite = hud.buttonDark;
                bg.type = Image.Type.Sliced;
                bg.color = new Color(0.12f, 0.14f, 0.19f, 0.94f);
            }
            else
            {
                bg.color = new Color(0.08f, 0.1f, 0.14f, 0.92f);
            }

            hoverWatchButton = hoverPanel.GetComponent<Button>();
            hoverWatchButton.targetGraphic = bg;
            hoverWatchButton.onClick.AddListener(OnWatchAdClicked);
            clickWired = true;

            var iconGo = new GameObject("WeaponIcon", typeof(RectTransform), typeof(Image));
            iconGo.transform.SetParent(hoverPanel.transform, false);
            var iconRect = (RectTransform)iconGo.transform;
            iconRect.anchorMin = new Vector2(0f, 0.5f);
            iconRect.anchorMax = new Vector2(0f, 0.5f);
            iconRect.pivot = new Vector2(0.5f, 0.5f);
            iconRect.anchoredPosition = new Vector2(64f, 0f);
            iconRect.sizeDelta = new Vector2(88f, 88f);
            hoverIconImage = iconGo.GetComponent<Image>();
            hoverIconImage.preserveAspect = true;
            hoverIconImage.raycastTarget = false;

            var titleGo = new GameObject("Title", typeof(RectTransform), typeof(TextMeshProUGUI));
            titleGo.transform.SetParent(hoverPanel.transform, false);
            var titleRect = (RectTransform)titleGo.transform;
            titleRect.anchorMin = new Vector2(0f, 0.5f);
            titleRect.anchorMax = new Vector2(1f, 1f);
            titleRect.offsetMin = new Vector2(122f, 4f);
            titleRect.offsetMax = new Vector2(-18f, -14f);
            hoverTitleText = titleGo.GetComponent<TextMeshProUGUI>();
            if (font) hoverTitleText.font = font;
            hoverTitleText.fontSize = 32f;
            hoverTitleText.fontStyle = FontStyles.Bold;
            hoverTitleText.color = new Color(0.95f, 1f, 0.36f, 1f);
            hoverTitleText.alignment = TextAlignmentOptions.BottomLeft;
            hoverTitleText.text = "Watch AD";
            hoverTitleText.raycastTarget = false;

            var descGo = new GameObject("Description", typeof(RectTransform), typeof(TextMeshProUGUI));
            descGo.transform.SetParent(hoverPanel.transform, false);
            var descRect = (RectTransform)descGo.transform;
            descRect.anchorMin = new Vector2(0f, 0f);
            descRect.anchorMax = new Vector2(1f, 0.5f);
            descRect.offsetMin = new Vector2(122f, 14f);
            descRect.offsetMax = new Vector2(-18f, -2f);
            hoverDescText = descGo.GetComponent<TextMeshProUGUI>();
            if (font) hoverDescText.font = font;
            hoverDescText.fontSize = 22f;
            hoverDescText.fontStyle = FontStyles.Normal;
            hoverDescText.color = Color.white;
            hoverDescText.alignment = TextAlignmentOptions.TopLeft;
            hoverDescText.text = "Try this for Free for 2 Shifts";
            hoverDescText.raycastTarget = false;
        }
    }
}
