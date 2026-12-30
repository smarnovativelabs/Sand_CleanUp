using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.Pool;
using AmbientMode = UnityEngine.Rendering.AmbientMode;

namespace CanEmAll
{
    public enum ShiftPhase { Working, Closing, Upgrades, LiftTravel, AwaitingExit, Returning }
    public enum DeliveryPhase { Idle, OpeningDoor, ReversingIn, Unloading, DrivingOut, ClosingDoor, ClosingCargo }
    [DefaultExecutionOrder(-200)]
    public sealed class FactorySession : MonoBehaviour
    {
        public FactoryPlayer player;
        public FactoryFeedback feedback;
        public FactoryItem[] creaturePrefabs;
        public FactoryItem canPrefab;
        [Tooltip("Labelled can model per creature, in the same order as Creature Prefabs. Empty = plain placeholder can.")]
        public Mesh[] canMeshes;
        public Material canMaterial;
        [Tooltip("Scale applied to the can model so it fills the can prefab's collider.")]
        public float canMeshScale = 1.0f;
        [Tooltip("Local Y of the can collider's base, where the model's bottom is placed.")]
        public float canBottomY = -0.11f;
        public FactoryUpgrade[] upgrades;
        public Transform deliveryPoint, canOutlet, elevator, truckDoor, liftDoor;
        public FactoryCanBelt canBelt;
        public FactoryMachineAudio machineAudio;
        public FactoryTutorial Tutorial { get; private set; }
        public Transform[] blades;
        public Light[] shiftLights;
        public float shiftSeconds = 80, waveInterval = 12, processSeconds = 8f;
        [Tooltip("World-space pen the creatures roam and flee inside (drawn as a gizmo when the session is selected).")]
        public Bounds creatureArea = new Bounds(new Vector3(-5.5f, .3f, 21.5f), new Vector3(25, 4, 13));
        [Header("Shift loop")]
        [Min(1)] public int shiftCreatureLimit = 10;
        [Tooltip("Creatures delivered from the start (Creature Prefabs order); each New Creature upgrade level adds the next one.")]
        [Min(1)] public int startingCreatureTypes = 2;
        [Tooltip("Sale price of a can, per creature type (Creature Prefabs order). Missing entries sell for $1.")]
        public int[] creatureCanValues = { 1, 1, 2, 3, 5 };
        [Tooltip("Shiny creatures: their cans are worth this many times their normal price.")]
        public int shinyCanMultiplier = 5;
        public int UnlockedCreatureTypes => Mathf.Clamp(startingCreatureTypes + Mathf.RoundToInt(Value(UpgradeEffect.CreatureTypes)), 1, Mathf.Max(1, creatures.Count > 0 ? creatures.Count : creaturePrefabs.Length));
        public int CanValue(int type, bool shiny)
        {
            int value = creatureCanValues != null && type >= 0 && type < creatureCanValues.Length ? Mathf.Max(1, creatureCanValues[type]) : 1;
            if (shiny) value *= Mathf.Max(1, shinyCanMultiplier);
            // Premium Cans: +100% per level (x2, x3, x4).
            return value * (1 + Mathf.RoundToInt(Value(UpgradeEffect.CanValueBonus)));
        }
        [Tooltip("CanEmAll/Shiny Glow materials appended to shiny creatures and their cans.")]
        public Material shinyCreatureMaterial, shinyCanMaterial;
        // Delivery upgrades on top of the base values above.
        public float ShiftSeconds => shiftSeconds + Value(UpgradeEffect.ShiftTime);
        public int CreatureLimit => shiftCreatureLimit + Mathf.RoundToInt(Value(UpgradeEffect.CreatureCount));
        public float ShinyChance => Value(UpgradeEffect.ShinyChance);
        /// <summary>The last sold can paid double (Double Dip).</summary>
        public bool LastSaleDoubled { get; private set; }
        /// <summary>Flag carried with a creature type through grinder, pipe and can machine: the meat came from a shiny creature.</summary>
        public const int ShinyMeat = 1 << 8;
        public Vector3 liftInteriorSize = new Vector3(2.8f, 4, 4);
        public float liftTravelSeconds = 4f, doorSpeed = .85f;
        [Tooltip("Threshold facing out of the lift. Timer begins only after the player crosses it.")]
        public Transform liftExitThreshold;
        public float liftDoorOpenAngle = -110;
        Quaternion liftClosedRotation;
        public float LiftDoorOpen => liftOpen;
        // Use the same timing as cabin motion, including closing the door before the return trip.
        public bool LiftMoving => Phase == ShiftPhase.LiftTravel
            || (Phase == ShiftPhase.Returning && phaseElapsed >= 1 / Mathf.Max(.1f, doorSpeed))
            || (Phase == ShiftPhase.Closing && phaseElapsed < liftArrivalSeconds);
        public bool HasExitedLift => liftExitThreshold
            ? Vector3.Dot(player.transform.position - liftExitThreshold.position, liftExitThreshold.forward) > .15f
            : !InLift;
        public Light liftLight;
        public Renderer liftLampRenderer;
        Color[] liftLampEmission;
        bool? liftLightsOn;
        public Renderer[] shiftLampRenderers = Array.Empty<Renderer>();
        Color[][] lampEmission;
        bool? lightsOn;
        public Texture2D workingLightmap, closedLightmap;
        public GameObject workingLightGroup, closedLightGroup;
        [Header("Posters")]
        [Tooltip("Renderer holding the posters mesh and the material slot whose atlas swaps between day and night.")]
        public Renderer posterRenderer;
        public int posterMaterialIndex = 1;
        public Material workingPosterMaterial, closedPosterMaterial;
        [Tooltip("Board that is only visible while the factory is closed (shift ended).")]
        public GameObject shiftEndBoard;
        [Tooltip("Board that is only visible while the factory is working (lights on).")]
        public GameObject factoryBoard;
        public float liftArrivalSeconds = 6;
        LightmapData[] originalLightmaps;
        LightmapData[] workingLightmaps, closedLightmaps;
        AmbientMode originalAmbientMode;
        bool hasOriginalAmbientMode;
        MaterialPropertyBlock lampBlock;
        public Transform truck;
        public Transform cargoShutter;
        Vector3 cargoClosed;
        float cargoOpen;
        public float CargoDoorOpen => cargoOpen;
        public int StagedCreatures => stagedCreatures.Count;
        readonly List<FactoryCreature> stagedCreatures = new List<FactoryCreature>();
        readonly List<Vector3> stagedLandings = new List<Vector3>();
        bool cargoDelivered;
        FactoryCreature unloadingCreature;
        float nextUnload;
        public Vector3 truckAwayOffset = new Vector3(0, 0, 18);
        [Tooltip("When true, the truck's placed scene position is its idle position inside the tunnel and it reverses in by Truck Away Offset to deliver.")]
        public bool truckStartsAway;
        public float truckTravelSeconds = 2, truckUnloadSeconds = 1.2f;
        [Tooltip("The factory bay shutter stays fixed to the building while the truck moves.")]
        public float deliveryDoorSeconds = .9f, deliveryDoorHeight = 3.1f;
        [Tooltip("World-space offset from the truck pivot to its rear cargo opening.")]
        public Vector3 truckUnloadOffset = new Vector3(0, .85f, -3.5f);
        public DeliveryPhase DeliveryState { get; private set; }
        public float DeliveryDoorOpen { get; private set; }
        public int DeliveredThisShift { get; private set; }
        public int SlaughterCapacity => Mathf.Clamp(1 + Mathf.RoundToInt(Value(UpgradeEffect.DeliveryCount)), 1, 24);
        public int LivingCreatures {
            get { int count = 0; foreach (var item in activeCreatures)
                if (item && item.TryGetComponent<FactoryCreature>(out var creature) && creature.Health > 0) count++;
                return count; }
        }
        public float ProcessingSeconds => Mathf.Max(.1f, processSeconds / (1 + Value(UpgradeEffect.ProcessingSpeed)));
        public bool MachinesRunning => Phase == ShiftPhase.Working && Remaining > 0;
        public bool InLift => elevator && new Bounds(elevator.position, liftInteriorSize).Contains(player.transform.position);
        public bool LiftLookAllowed => Time.timeScale > 0 && (Phase == ShiftPhase.LiftTravel || Phase == ShiftPhase.Returning || Phase == ShiftPhase.AwaitingExit);
        public bool InputLocked => Phase == ShiftPhase.Upgrades || Phase == ShiftPhase.LiftTravel || Phase == ShiftPhase.Returning || (Phase == ShiftPhase.AwaitingExit && liftOpen < .99f);
        public int AdCountdown => shiftAdPending ? Mathf.Max(1, Mathf.CeilToInt(shiftAdDeadline - Time.unscaledTime)) : 0;
        bool shiftAdPending;
        float shiftAdDeadline;
        float phaseElapsed, liftOpen, deliveryElapsed;
        Vector3 departureStart;
        Vector3 truckParked;
        FactoryReceiver[] receivers;
        public bool lowGore = true;
        public ShiftPhase Phase { get; private set; }
        PlayerDataManager wallet;
        int localMoney;
        public int Money
        {
            get => PersistProgress && wallet ? wallet.playerData.playerCash : localMoney;
            private set
            {
                localMoney = Mathf.Max(0, value);
                if (PersistProgress && wallet) wallet.UpdateCash(localMoney - wallet.playerData.playerCash);
            }
        }
        public int Day { get; private set; } = 1;
        public int Processed { get; private set; }
        public int Sold { get; private set; }
        public float Remaining { get; private set; }
        public bool CanQueue => queuedTypes.Count < 30;
        public int Queued => queuedTypes.Count;
        public int ActiveCreatures => activeCreatures.Count;
        public int ActiveCans => activeCans.Count;
        public bool PersistProgress = true;
        [Tooltip("Testing: bat, knife, pistol, uzi, AK47 and shotgun are usable without buying their unlock upgrades.")]
        public bool unlockAllWeapons;
        [Tooltip("Rewarded-video weapon trial: total shifts it lasts (including the shift it was watched in).")]
        public int weaponTrialShifts = 2;
        /// <summary>A weapon is usable once its unlock upgrade has been bought, or while a rewarded-video trial runs.</summary>
        public bool WeaponUnlocked(UpgradeEffect unlock) => unlockAllWeapons || WeaponOnTrial(unlock) || Value(unlock) > 0;
        // Each trial owns its remaining shifts, grant session, and whether a shift is in progress.
        readonly Dictionary<UpgradeEffect, int> trialWeapons = new Dictionary<UpgradeEffect, int>();
        readonly Dictionary<UpgradeEffect, int> trialSessions = new Dictionary<UpgradeEffect, int>();
        readonly HashSet<UpgradeEffect> trialShiftStarted = new HashSet<UpgradeEffect>();
        int currentSession;
        public int CurrentSession => currentSession;
        public bool WeaponOnTrial(UpgradeEffect unlock) =>
            trialWeapons.TryGetValue(unlock, out var left) && left > 0;
        public int TrialShiftsLeft(UpgradeEffect unlock) => WeaponOnTrial(unlock) ? trialWeapons[unlock] : 0;
        public int TrialSession(UpgradeEffect unlock) => trialSessions.TryGetValue(unlock, out var session) ? session : 0;
        /// <summary>Current shift plus the remaining shifts, which carry across sessions.</summary>
        public void GrantWeaponTrial(UpgradeEffect unlock)
        {
            trialWeapons[unlock] = Mathf.Max(1, weaponTrialShifts);
            trialSessions[unlock] = currentSession;
            if (Phase == ShiftPhase.Working) trialShiftStarted.Add(unlock);
            Save();
        }
        void EndShiftForTrials()
        {
            foreach (var key in new List<UpgradeEffect>(trialWeapons.Keys))
            {
                if (!trialShiftStarted.Remove(key)) continue;
                if (--trialWeapons[key] <= 0)
                {
                    trialWeapons.Remove(key);
                    trialSessions.Remove(key);
                }
            }
        }
        readonly List<FactoryItem> activeCreatures = new List<FactoryItem>();
        readonly List<FactoryItem> activeCans = new List<FactoryItem>();
        readonly Dictionary<string, int> levels = new Dictionary<string, int>();
        readonly List<ObjectPool<FactoryItem>> creatures = new List<ObjectPool<FactoryItem>>();
        ObjectPool<FactoryItem> cans;
        float nextWave;
        public float ProcessingProgress { get; private set; }
        public bool HasMeatEntering
        {
            get { if(receivers!=null) foreach(var receiver in receivers) if(receiver && !receiver.sellsCans && receiver.HasMeatEntering) return true; return false; }
        }
        public bool HasProcessingWork => pendingCans > 0 || queuedTypes.Count > 0;
        // Creature type of every batch of meat that has reached the can machine, in arrival order.
        readonly Queue<int> queuedTypes = new Queue<int>();
        int pendingCans, pendingType;
        Vector3 liftClosed;
        Transform deliveryGateScalePivot;
        float[] lightIntensity;
        const string SaveKey = "CanEmAll.Factory.v1";
        const string SessionCountKey = "CanEmAll.Factory.SessionCount";
        [Serializable] class SaveData { public int money, day = 1, processed, sold, sessionCount, trialSaveVersion; public List<string> ids = new List<string>(); public List<int> ranks = new List<int>();
            public List<int> trialWeapons = new List<int>(), trialShifts = new List<int>(), trialSessions = new List<int>(), trialStartedShifts = new List<int>(); }

        void Awake()
        {
            originalLightmaps = LightmapSettings.lightmaps;
            originalAmbientMode = RenderSettings.ambientMode;
            hasOriginalAmbientMode = true;
            workingLightmaps = BuildLightmaps(workingLightmap);
            closedLightmaps = BuildLightmaps(closedLightmap);
            lampBlock = new MaterialPropertyBlock();
            Application.targetFrameRate = 60;
            wallet = PlayerDataManager.EnsureLoaded();
            localMoney = wallet.playerData.playerCash;
            currentSession = PlayerPrefs.GetInt(SessionCountKey, 0) + 1;
            PlayerPrefs.SetInt(SessionCountKey, currentSession);
            PlayerPrefs.Save();
            Load();
            // Persist reconciliation before another restart can charge the same interrupted shift again.
            Save();
            Tutorial = GetComponent<FactoryTutorial>();
            if (!Tutorial) Tutorial = gameObject.AddComponent<FactoryTutorial>();
            foreach (var prefab in creaturePrefabs) creatures.Add(MakePool(prefab, activeCreatures));
            cans = MakePool(canPrefab, activeCans);
            if (cargoShutter) cargoClosed = cargoShutter.localPosition;
            if (truckDoor)
            {
                // The imported gate is rotated -90 degrees. A world-aligned pivot makes Y
                // scaling vertical and keeps the top edge anchored in its housing.
                var renderer = truckDoor.GetComponentInChildren<Renderer>();
                Vector3 top = truckDoor.position;
                if (renderer) top.y = renderer.bounds.max.y;
                deliveryGateScalePivot = new GameObject("Delivery Gate Y Scale").transform;
                deliveryGateScalePivot.SetParent(truckDoor.parent, false);
                deliveryGateScalePivot.SetPositionAndRotation(top, Quaternion.identity);
                truckDoor.SetParent(deliveryGateScalePivot, true);
            }
            if (liftDoor) { liftClosed = liftDoor.localPosition; liftClosedRotation = liftDoor.localRotation; }
            lightIntensity = new float[shiftLights.Length];
            for (int i = 0; i < shiftLights.Length; i++) if (shiftLights[i]) lightIntensity[i] = shiftLights[i].intensity;
            if (liftLampRenderer)
            {
                var materials = liftLampRenderer.sharedMaterials;
                liftLampEmission = new Color[materials.Length];
                for (int i = 0; i < materials.Length; i++)
                    if (materials[i] && materials[i].HasProperty("_EmissionColor"))
                        liftLampEmission[i] = materials[i].GetColor("_EmissionColor");
            }
            lampEmission = new Color[shiftLampRenderers.Length][];
            for (int i = 0; i < shiftLampRenderers.Length; i++)
            {
                var materials = shiftLampRenderers[i].sharedMaterials;
                lampEmission[i] = new Color[materials.Length];
                for (int j = 0; j < materials.Length; j++)
                    if (materials[j] && materials[j].HasProperty("_EmissionColor")) lampEmission[i][j] = materials[j].GetColor("_EmissionColor");
            }
        }
        void Start()
        {
            receivers = FindObjectsByType<FactoryReceiver>(FindObjectsSortMode.None);
            if (truck)
            {
                if (truckStartsAway) truckParked = truck.position - truckAwayOffset;
                else { truckParked = truck.position; truck.position = truckParked + truckAwayOffset; }
            }
            ApplyUpgrades(); Remaining = ShiftSeconds; ShowUpgrades();
            // The first shift goes straight into lift travel without opening the upgrade screen.
            if (Day == 1) StartShift();
            // The menu's persistent loading canvas must release input once the factory is ready.
            if (GameManager.instance && GameManager.instance.loadingPanel)
                GameManager.instance.loadingPanel.gameObject.SetActive(false);
        }
        ObjectPool<FactoryItem> MakePool(FactoryItem prefab, List<FactoryItem> active)
        {
            ObjectPool<FactoryItem> pool = null;
            pool = new ObjectPool<FactoryItem>(() =>
            {
                var item = Instantiate(prefab, transform); item.gameObject.SetActive(false);
                item.ReturnToPool = value => { active.Remove(value); pool.Release(value); };
                return item;
            }, item => active.Add(item), item => { item.gameObject.SetActive(false); item.transform.SetParent(transform); }, item => Destroy(item.gameObject), true, 12, 48);
            return pool;
        }
        void Update()
        {
            if (LaunchInternetGate.IsBlocking)
            {
                if (shiftAdPending) shiftAdDeadline += Time.unscaledDeltaTime;
                return;
            }
            if (shiftAdPending && Time.unscaledTime >= shiftAdDeadline)
            {
                FinishShiftAdCountdown();
                var ads = AdsMediation.AdsMediationManager.instance;
                if (ads != null && ads.CanShowInterstitial()) ads.ShowInterstitial();
            }
            if (Phase == ShiftPhase.Upgrades) { Time.timeScale = 0; return; }
            if (Time.timeScale == 0) return;
            phaseElapsed += Time.deltaTime;
            if (Phase == ShiftPhase.LiftTravel || Phase == ShiftPhase.Returning)
            {
                PlaceInLift();
                if (phaseElapsed >= liftTravelSeconds + (Phase == ShiftPhase.Returning ? 1 / Mathf.Max(.1f, doorSpeed) : 0))
                {
                    if (Phase == ShiftPhase.Returning) { Day++; EndShiftForTrials(); Remaining = ShiftSeconds; ShowUpgrades(); return; }
                    Phase = ShiftPhase.AwaitingExit; player.input.Blocked = true;
                }
            }
            if (Phase == ShiftPhase.AwaitingExit && liftOpen >= .99f)
            {
                player.input.Blocked = false;
                if (HasExitedLift) BeginWork();
            }
            if (Phase == ShiftPhase.Closing && liftOpen >= .99f && InLift) EnterUpgrades();
            if (Phase == ShiftPhase.Working)
            {
                if (!Tutorial.HoldTimer) Remaining = Mathf.Max(0, Remaining - Time.deltaTime);
                if (Remaining <= 0) EndShift();
                else
                {
                    if (activeCans.Count < 40)
                    {
                        if (pendingCans == 0 && queuedTypes.Count > 0) { pendingType = queuedTypes.Dequeue(); pendingCans = 1 + Mathf.RoundToInt(Value(UpgradeEffect.CanYield)); }
                        if (pendingCans > 0)
                        {
                            ProcessingProgress = Mathf.Min(1, ProcessingProgress + Time.deltaTime / ProcessingSeconds);
                            if (ProcessingProgress >= 1)
                            {
                                ProduceCan(pendingType); pendingCans--; ProcessingProgress = 0;
                            }
                        }
                    }
                    foreach (var blade in blades) if (blade) blade.Rotate(Vector3.right, Time.deltaTime * 240, Space.Self);
                }
            }
            UpdateDelivery();
            bool open = Phase == ShiftPhase.AwaitingExit || (Phase == ShiftPhase.Closing && phaseElapsed >= liftArrivalSeconds);
            liftOpen = Mathf.MoveTowards(liftOpen, open ? 1 : 0, Time.deltaTime * doorSpeed);
            ApplyLiftDoor();
            if (deliveryGateScalePivot)
            {
                deliveryGateScalePivot.localScale = new Vector3(1,
                    Mathf.Lerp(1, .01f, Mathf.SmoothStep(0, 1, DeliveryDoorOpen)), 1);
            }
            cargoOpen = Mathf.MoveTowards(cargoOpen, DeliveryState == DeliveryPhase.Unloading ? 1 : 0, Time.deltaTime * 2);
            if (cargoShutter)
            {
                // Compress the roller shutter upward into its housing, leaving the lower cargo bay open.
                Vector3 scale = Vector3.one; scale.y = Mathf.Lerp(1, .25f, cargoOpen);
                cargoShutter.localScale = scale;
                cargoShutter.localPosition = cargoClosed;
            }
            SetLights(Phase == ShiftPhase.Working);
            RescueFallen(activeCreatures); RescueFallen(activeCans); RescuePlayer();
        }
        void ApplyLiftDoor()
        {
            if (!liftDoor) return;
            Vector3 axis = liftDoor.parent ? liftDoor.parent.InverseTransformDirection(Vector3.up) : Vector3.up;
            liftDoor.localPosition = liftClosed;
            liftDoor.localRotation = Quaternion.AngleAxis(liftDoorOpenAngle * Mathf.SmoothStep(0, 1, liftOpen), axis) * liftClosedRotation;
        }
        void FaceLiftExit()
        {
            Quaternion facing = liftExitThreshold ? liftExitThreshold.rotation : elevator.rotation;
            player.transform.rotation = facing;
            var look = player.view.GetComponentInParent<RFPSFull.SmoothMouseLook>();
            if (look)
            {
                look.originalRotation = facing; look.rotationX = look.rotationY = look.recoilX = look.recoilY = 0;
                look.transform.rotation = facing;
            }
        }
        LightmapData[] BuildLightmaps(Texture2D color)
        {
            if (!color) return originalLightmaps;
            var maps = new LightmapData[Mathf.Max(1, originalLightmaps.Length)];
            for (int i = 0; i < maps.Length; i++)
            {
                var original = i < originalLightmaps.Length ? originalLightmaps[i] : null;
                maps[i] = new LightmapData { lightmapColor = i == 0 ? color : original.lightmapColor,
                    lightmapDir = original != null ? original.lightmapDir : null,
                    shadowMask = original != null ? original.shadowMask : null };
            }
            return maps;
        }
        void SetPosterMaterial(bool on)
        {
            var material = on ? workingPosterMaterial : closedPosterMaterial;
            if (!posterRenderer || !material) return;
            var materials = posterRenderer.sharedMaterials;
            if (posterMaterialIndex < 0 || posterMaterialIndex >= materials.Length) return;
            materials[posterMaterialIndex] = material;
            posterRenderer.sharedMaterials = materials;
        }
        void SetLights(bool on)
        {
            bool cabinOn = Phase != ShiftPhase.Working && (Phase != ShiftPhase.Closing || phaseElapsed >= liftArrivalSeconds);
            if (liftLight) liftLight.enabled = cabinOn;
            // Arrival changes the cabin independently while the hall remains dark.
            if (liftLampRenderer && liftLightsOn != cabinOn)
            {
                liftLightsOn = cabinOn;
                for (int i = 0; i < liftLampEmission.Length; i++)
                {
                    if (liftLampEmission[i].maxColorComponent <= 0) continue;
                    liftLampRenderer.GetPropertyBlock(lampBlock, i);
                    // Material emission is already linear HDR; SetColor would convert it again.
                    lampBlock.SetVector("_EmissionColor", (Vector4)(cabinOn ? liftLampEmission[i] : Color.black));
                    liftLampRenderer.SetPropertyBlock(lampBlock, i);
                }
            }
            if (lightsOn == on) return;
            lightsOn = on;
            LightmapSettings.lightmaps = on ? workingLightmaps : closedLightmaps;
            RenderSettings.ambientMode = on ? AmbientMode.Flat : AmbientMode.Skybox;
            DynamicGI.UpdateEnvironment();
            SetPosterMaterial(on);
            if (shiftEndBoard) shiftEndBoard.SetActive(!on);
            if (factoryBoard) factoryBoard.SetActive(on);
            if (workingLightGroup) workingLightGroup.SetActive(on);
            if (closedLightGroup) closedLightGroup.SetActive(!on);
            for (int i = 0; i < shiftLights.Length; i++) if (shiftLights[i] && shiftLights[i] != liftLight)
            {
                // Group activation selects these authored lighting setups; preserve their intensities.
                bool grouped = (workingLightGroup && shiftLights[i].transform.IsChildOf(workingLightGroup.transform))
                    || (closedLightGroup && shiftLights[i].transform.IsChildOf(closedLightGroup.transform));
                shiftLights[i].intensity = grouped || on ? lightIntensity[i] : 0;
            }
            for (int i = 0; i < shiftLampRenderers.Length; i++)
                for (int j = 0; j < lampEmission[i].Length; j++)
                {
                    if (lampEmission[i][j].maxColorComponent <= 0) continue;
                    shiftLampRenderers[i].GetPropertyBlock(lampBlock, j);
                    lampBlock.SetVector("_EmissionColor", (Vector4)(on ? lampEmission[i][j] : Color.black));
                    shiftLampRenderers[i].SetPropertyBlock(lampBlock, j);
                }
        }
        void PlaceInLift(bool snapCamera = false)
        {
            Vector3 position = elevator.position;
            if (Phase == ShiftPhase.LiftTravel || Phase == ShiftPhase.Returning)
            {
                float travel = Mathf.Max(0, phaseElapsed - (Phase == ShiftPhase.Returning ? 1 / Mathf.Max(.1f, doorSpeed) : 0));
                float envelope = Mathf.Sin(Mathf.Clamp01(travel / Mathf.Max(.1f, liftTravelSeconds)) * Mathf.PI);
                position += new Vector3(Mathf.Sin(travel * 39), Mathf.Sin(travel * 31), 0) * (.025f * envelope);
            }
            player.transform.position = position;
            if (player.TryGetComponent<Rigidbody>(out var body)) { body.position = position; body.linearVelocity = Vector3.zero; body.angularVelocity = Vector3.zero; }
            if(snapCamera)
            {
                var cameraControl=player.view.GetComponent<RFPSFull.CameraControl>();
                if(cameraControl)cameraControl.SnapToPlayer();
            }
            lastSafePlayer = elevator.position;
        }
        void ClearPreviousShift()
        {
            if(player.vacuum)player.vacuum.ClearCreaturesForNewShift();
            if(player.Held)player.Drop();
            CancelStagedCreatures(); unloadingCreature=null;
            // Returning an item to its pool removes it from activeCreatures, so iterate a snapshot.
            foreach(var item in activeCreatures.ToArray())
            {
                if(!item)continue;
                if(item.Container)item.Container.Remove(item);
                item.Claimed=false;
                if(item.ReturnToPool!=null)item.ReturnToPool(item);
                else item.gameObject.SetActive(false);
            }
            FactoryBlood.ClearAll();
        }
        void ShowUpgrades()
        {
            ClearPreviousShift();
            Phase = ShiftPhase.Upgrades; player.input.Blocked = true; player.input.ResetTouch();
            PlaceInLift(true); SetLights(false);
            Cursor.lockState = CursorLockMode.None; Cursor.visible = true;
            Time.timeScale = 0; Save();
        }
        void BeginWork()
        {
            Phase = ShiftPhase.Working; Remaining = ShiftSeconds; DeliveredThisShift = 0;
            nextWave = Time.time;
            foreach (var weapon in trialWeapons.Keys) trialShiftStarted.Add(weapon);
            // Save on entry: force-closing the app need not deliver a pause/quit callback.
            Save();
        }
        public void EndShiftFromPit()
        {
            if (Phase != ShiftPhase.Working) return;
            EndShift();
            player.Drop();
            Phase = ShiftPhase.Returning; phaseElapsed = 0;
            player.input.Blocked = true; player.input.ResetTouch();
            FaceLiftExit(); PlaceInLift(true); Save();
        }
        public void FinishTutorialShift() { if (Tutorial.Active) EndShift(); }
        void EndShift()
        {
            if (Phase != ShiftPhase.Working) return;
            Phase = ShiftPhase.Closing; Remaining = 0; phaseElapsed = 0;
            FactoryUIAudio.ShiftEnded();
            CancelStagedCreatures();
            // Stop deliveries immediately, but let a truck already in the bay leave before closing the shutter.
            if (DeliveryState == DeliveryPhase.ReversingIn || DeliveryState == DeliveryPhase.Unloading) BeginDeparture();
            else if (DeliveryState == DeliveryPhase.OpeningDoor) DeliveryState = DeliveryPhase.ClosingDoor;
            queuedTypes.Clear(); pendingCans = 0; pendingType = 0; ProcessingProgress = 0;
            foreach (var receiver in receivers) if (receiver && !receiver.sellsCans) receiver.ClearProcessing();
            foreach (var motion in FindObjectsByType<FactoryProcessingMotion>(FindObjectsSortMode.None))
                if (motion.session == this) motion.ResetProcessing();
            foreach (var display in FindObjectsByType<FactoryProcessingDisplay>(FindObjectsSortMode.None))
                if (display.session == this) display.ResetProcessing();
            if (canBelt) canBelt.ClearProcessing();
            SetLights(false); Save();
            var ads = AdsMediation.AdsMediationManager.instance;
            if (!Tutorial.Active && ads != null && ads.CanShowInterstitial())
            {
                shiftAdPending = true;
                shiftAdDeadline = Time.unscaledTime + 5f;
            }
        }
        void FinishShiftAdCountdown()
        {
            if (!shiftAdPending) return;
            shiftAdPending = false;
        }
        void OnDisable() => FinishShiftAdCountdown();
        void BeginDeparture()
        {
            departureStart = truck ? truck.position : truckParked;
            DeliveryState = DeliveryPhase.ClosingCargo; deliveryElapsed = 0;
        }
        void UpdateDelivery()
        {
            if (DeliveryState == DeliveryPhase.Idle)
            {
                if (Tutorial.Active && (!Tutorial.AllowDelivery || DeliveredThisShift >= 1)) return;
                if (!MachinesRunning || Time.time < nextWave || DeliveredThisShift >= CreatureLimit || LivingCreatures >= SlaughterCapacity || activeCreatures.Count >= 24) return;
                SpawnCreatures(true);
                DeliveryState = DeliveryPhase.OpeningDoor; deliveryElapsed = 0;
            }
            deliveryElapsed += Time.deltaTime;
            switch (DeliveryState)
            {
                case DeliveryPhase.OpeningDoor:
                    DeliveryDoorOpen = Mathf.MoveTowards(DeliveryDoorOpen, 1, Time.deltaTime / Mathf.Max(.1f, deliveryDoorSeconds));
                    if (DeliveryDoorOpen >= 1) { DeliveryState = DeliveryPhase.ReversingIn; deliveryElapsed = 0; }
                    break;
                case DeliveryPhase.ReversingIn:
                    float arrival = Mathf.Clamp01(deliveryElapsed / Mathf.Max(.1f, truckTravelSeconds));
                    if (truck) truck.position = Vector3.Lerp(truckParked + truckAwayOffset, truckParked, Mathf.SmoothStep(0, 1, arrival));
                    if (arrival >= 1)
                    {
                        DeliveryState = DeliveryPhase.Unloading; deliveryElapsed = 0;
                        cargoDelivered = false; unloadingCreature = null; nextUnload = 0;
                    }
                    break;
                case DeliveryPhase.Unloading:
                    if (!cargoDelivered && cargoOpen >= .99f && Time.time >= nextUnload && (!unloadingCreature || !unloadingCreature.Delivering)) UnloadStagedCreatures();
                    if (cargoDelivered && (!unloadingCreature || !unloadingCreature.Delivering) && deliveryElapsed >= .5f + Mathf.Max(truckUnloadSeconds, .8f + SlaughterCapacity * .15f)) BeginDeparture();
                    break;
                case DeliveryPhase.ClosingCargo:
                    if (cargoOpen <= 0)
                    {
                        DeliveryState = DeliveryPhase.DrivingOut;
                        deliveryElapsed = 0;
                    }
                    break;
                case DeliveryPhase.DrivingOut:
                    float departure = Mathf.Clamp01(deliveryElapsed / Mathf.Max(.1f, truckTravelSeconds));
                    if (truck) truck.position = Vector3.Lerp(departureStart, truckParked + truckAwayOffset, Mathf.SmoothStep(0, 1, departure));
                    if (departure >= 1) { DeliveryState = DeliveryPhase.ClosingDoor; deliveryElapsed = 0; }
                    break;
                case DeliveryPhase.ClosingDoor:
                    DeliveryDoorOpen = Mathf.MoveTowards(DeliveryDoorOpen, 0, Time.deltaTime / Mathf.Max(.1f, deliveryDoorSeconds));
                    if (DeliveryDoorOpen <= 0) { DeliveryState = DeliveryPhase.Idle; nextWave = Time.time + waveInterval; }
                    break;
            }
        }
        Vector3 lastSafePlayer; float nextSafeSample;
        /// <summary>Safety net: if the player ever drops out of the level, put them back where they last stood.</summary>
        void RescuePlayer()
        {
            if (!player) return;
            var body = player.GetComponent<Rigidbody>();
            Vector3 position = body ? body.position : player.transform.position;
            if (position.y < -4)
            {
                if (lastSafePlayer == Vector3.zero) lastSafePlayer = elevator ? elevator.position + Vector3.up : new Vector3(0, 1, 0);
                if (body) { body.position = lastSafePlayer; body.linearVelocity = Vector3.zero; }
                player.transform.position = lastSafePlayer;
                return;
            }
            if (Time.time < nextSafeSample) return;
            nextSafeSample = Time.time + .5f;
            // Only remember spots with solid floor right under the feet.
            if (Physics.Raycast(position + Vector3.up * .2f, Vector3.down, out var hit, 1.6f, FactoryBarrierLayer.QueryMask & ~LayerMask.GetMask("Player Clip") & ~(1 << player.gameObject.layer), QueryTriggerInteraction.Ignore) && hit.point.y > -.5f)
                lastSafePlayer = hit.point + Vector3.up * (position.y - hit.point.y);
        }
        void RescueFallen(List<FactoryItem> items)
        {
            foreach (var item in items)
                if (!item.isPlayerPicked && item.transform.position.y < -12)
                {
                    item.transform.position = item.kind == FactoryItemKind.Can ? canOutlet.position : deliveryPoint.position;
                    if (!item.Body.isKinematic) item.Body.linearVelocity = Vector3.zero;
                }
        }
        public void SpawnWave() => SpawnCreatures(false);
        void SpawnCreatures(bool fromTruck)
        {
            if (Phase != ShiftPhase.Working) return;
            if (creatures.Count == 0) return;
            int amount = Mathf.Min(SlaughterCapacity - LivingCreatures, CreatureLimit - DeliveredThisShift - stagedCreatures.Count);
            if (Tutorial.Active)
                amount = Tutorial.AllowDelivery ? Mathf.Min(Mathf.Max(0, 1 - DeliveredThisShift - stagedCreatures.Count), amount) : 0;
            if (fromTruck) amount = Mathf.Min(amount, 8); // Two columns, four rows fit the cargo bed.
            for (int i = 0; i < amount && activeCreatures.Count < 24; i++)
            {
                var position = deliveryPoint.position + new Vector3(UnityEngine.Random.Range(-1f, 1f), 0, -i * .7f);
                if (!NavMesh.SamplePosition(position, out var hit, 3, NavMesh.AllAreas)) continue;
                int type = (Day - 1 + i) % UnlockedCreatureTypes; // only the creatures unlocked so far
                var item = creatures[type].Get();
                item.transform.position = hit.position; item.transform.rotation = Quaternion.identity;
                item.gameObject.SetActive(true); item.ResetForSpawn();
                var creature = item.GetComponent<FactoryCreature>();
                creature.Spawn(this, type);
                creature.SetShiny(!Tutorial.Active && UnityEngine.Random.value < ShinyChance);
                Tutorial.RegisterCreature(creature);
                if (fromTruck && truck)
                {
                    int columns = Mathf.Min(2, amount);
                    Vector3 slot = truck.position + truckUnloadOffset
                        + Vector3.right * ((i % columns - (columns - 1) * .5f) * 1.05f)
                        + Vector3.forward * (.6f + i / columns * 1.15f);
                    creature.StageInTruck(truck, slot);
                    stagedCreatures.Add(creature);
                    stagedLandings.Add(hit.position);
                }
                else DeliveredThisShift++;
            }
        }
        void UnloadStagedCreatures()
        {
            // Tutorial uses one creature only, even if a truck already had extra cargo queued.
            if (Tutorial.Active && DeliveredThisShift >= 1)
            {
                CancelStagedCreatures();
                cargoDelivered = true;
                return;
            }
            if (stagedCreatures.Count == 0) { cargoDelivered = true; return; }
            var creature = stagedCreatures[0];
            creature.transform.SetParent(transform, true);
            creature.DeliverFromTruck(creature.transform.position, stagedLandings[0], 0);
            unloadingCreature = creature;
            nextUnload = Time.time + .8f;
            DeliveredThisShift++;
            stagedCreatures.RemoveAt(0);
            stagedLandings.RemoveAt(0);
            cargoDelivered = stagedCreatures.Count == 0;
        }
        void CancelStagedCreatures()
        {
            foreach (var creature in stagedCreatures)
            {
                var item = creature.GetComponent<FactoryItem>();
                item.ReturnToPool?.Invoke(item);
            }
            stagedCreatures.Clear();
            stagedLandings.Clear();
        }
        /// <summary>The can machine finished a can: Shiny Cans may make it shiny, Copy Can may make an extra one.</summary>
        public void ProduceCan(int type)
        {
            if ((type & ShinyMeat) == 0 && UnityEngine.Random.value < Value(UpgradeEffect.ShinyCanChance)) type |= ShinyMeat;
            SpawnCan(type);
            if (UnityEngine.Random.value < Value(UpgradeEffect.CopyCanChance)) SpawnCan(type);
        }
        /// <param name="type">Creature type index (Creature Prefabs order) the can was made from; -1 = first.</param>
        public FactoryItem SpawnCan(int type = -1)
        {
            bool shiny = type >= 0 && (type & ShinyMeat) != 0;
            if (type >= 0) type &= ~ShinyMeat;
            var item = cans.Get(); item.transform.position = canOutlet.position;
            item.transform.rotation = Quaternion.identity; item.gameObject.SetActive(true); item.ResetForSpawn();
            if (canMeshes != null && canMeshes.Length > 0)
            {
                int variant = Mathf.Clamp(type, 0, canMeshes.Length - 1);
                if (!item.TryGetComponent<FactoryCanSkin>(out var skin)) skin = item.gameObject.AddComponent<FactoryCanSkin>();
                skin.Apply(variant, canMeshes[variant], canMaterial, canMeshScale, canBottomY);
                skin.SetShiny(shiny, shinyCanMaterial);
            }
            item.Body.isKinematic = false; item.Body.linearVelocity = new Vector3(UnityEngine.Random.Range(-.4f, .4f), .5f, -1.5f);
            item.Body.angularVelocity = Vector3.right * 2;
            if (canBelt) { item.Body.linearVelocity = Vector3.zero; item.Body.angularVelocity = Vector3.zero; canBelt.Register(item); }
            if (machineAudio) machineAudio.EjectCan();
            return item;
        }
        /// <summary>A corpse went through the grinder (counts towards the board immediately).</summary>
        public void CreatureGround() { Processed++; Save(); }
        /// <summary>That creature's meat has reached the can machine: it will be canned in its own label.</summary>
        public void QueueMeat(int type)
        {
            queuedTypes.Enqueue(type);
        }
        /// <param name="type">Creature type the can was made from (its label); later creatures sell for more.</param>
        public void SellCan(bool shiny = false, int type = 0)
        {
            int value = CanValue(type, shiny);
            bool doubled = UnityEngine.Random.value < Value(UpgradeEffect.DoubleDipChance); // Double Dip
            if (doubled) value *= 2;
            LastSaleDoubled = doubled;
            Money += value; Sold++; Save();
            if (player && player.ActionAudio) player.ActionAudio.Sold();
            feedback.Show(player.view.transform.position + player.view.transform.forward * 1.5f, (doubled ? "x2 +$" : "+$") + value,
                shiny || doubled ? new Color(1, .82f, .2f) : new Color(.3f, 1, .6f), doubled ? 1.2f : 1);
        }
        public bool EnterUpgrades()
        {
            if (Phase != ShiftPhase.Closing || !InLift || liftOpen < .99f) return false;
            player.Drop(); Phase = ShiftPhase.Returning; phaseElapsed = 0;
            player.input.Blocked = true; player.input.ResetTouch(); Save(); return true;
        }
        // Continue starts lift travel. Only leaving the cabin starts the timer.
        public void StartShift(bool advance = true)
        {
            if (!Application.isPlaying) return;
            if (Phase != ShiftPhase.Upgrades) return;
            if (Tutorial.AwaitingUpgradePurchase) return;
            Tutorial.TryStartRequested();
            ApplyUpgrades(); Remaining = ShiftSeconds; // the lift timer already shows a bought Longer Shift
            Phase = ShiftPhase.LiftTravel; phaseElapsed = 0;
            liftOpen = 0; ApplyLiftDoor(); FaceLiftExit();
            PlaceInLift(true); player.input.Blocked = true; player.input.ResetTouch();
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
            Time.timeScale = 1; Save();
        }
        public void NextShiftButton() => StartShift();
        public int Level(FactoryUpgrade upgrade) => levels.TryGetValue(upgrade.id, out var level) ? level : 0;
        public float Value(UpgradeEffect effect)
        {
            float value = 0;
            foreach (var u in upgrades) if (u.effect == effect) value += u.Bonus(Level(u));
            return value;
        }
        public void GrantCashReward(int amount)
        {
            if (amount <= 0) return;
            Money += amount;
            Save();
        }
        public bool CanBuy(FactoryUpgrade u) => Phase == ShiftPhase.Upgrades && Level(u) < u.maxLevel && Money >= u.Cost(Level(u)) && (!u.prerequisite || Level(u.prerequisite) > 0);
        public bool Buy(FactoryUpgrade u)
        {
            if (!CanBuy(u)) return false;
            Money -= u.Cost(Level(u)); levels[u.id] = Level(u) + 1; ApplyUpgrades(); Save();
            FactoryUIAudio.UpgradeSucceeded();
            Tutorial.UpgradePurchased(u);
            return true;
        }
        void ApplyUpgrades()
        {
            if(player.vacuum)
            {
                player.vacuum.shotSpeed = 9 * (1 + Value(UpgradeEffect.VacuumThrowForce));
                player.vacuum.range = 6 + Value(UpgradeEffect.VacuumRange);
                player.vacuum.capacity = 20 + Mathf.RoundToInt(Value(UpgradeEffect.VacuumCapacity));
            }
            // Gun upgrades cover every gun: extra damage, and extra ammo per shift as a share of each gun's base ammo.
            int gunDamage = Mathf.RoundToInt(Value(UpgradeEffect.GunDamage));
            float gunAmmo = Value(UpgradeEffect.GunAmmo);
            foreach (var gun in player.Guns)
                if (gun) gun.ApplyUpgrades(gunDamage, Mathf.RoundToInt(gunAmmo * gun.ammoPerShift));
            player.damage = 1 + Mathf.RoundToInt(Value(UpgradeEffect.Damage));
            player.punchCooldown = .5f / (1 + Value(UpgradeEffect.PunchSpeed));
            player.throwSpeed = 4 * (1 + Value(UpgradeEffect.ThrowForce));
            player.reach = 2 * (1 + Value(UpgradeEffect.ThrowForce));
            player.punchReach = 1.25f + .2f * Value(UpgradeEffect.Damage);
            player.batReach = 1.7f + .2f * Value(UpgradeEffect.Damage);
            player.maxStamina = 100 + Value(UpgradeEffect.Stamina);
            player.staminaRegenPerSecond = 10 * (1 + Value(UpgradeEffect.Stamina) / 50f);
            float movementMultiplier=1+Value(UpgradeEffect.Movement);
            var fullController=player.GetComponent<RFPSFull.FPSRigidBodyWalker>();
            if(fullController)fullController.moveSpeedMult=movementMultiplier;
            else if(player.TryGetComponent<RFPS.FPSRigidBodyWalker>(out var legacyController))legacyController.moveSpeedMult=movementMultiplier;
        }
        public void Save()
        {
            if (!PersistProgress) return;
            var data = new SaveData { money = Money, day = Day, processed = Processed, sold = Sold, sessionCount = currentSession, trialSaveVersion = 1 };
            foreach (var pair in levels) { data.ids.Add(pair.Key); data.ranks.Add(pair.Value); }
            foreach (var pair in trialWeapons)
            {
                if (pair.Value <= 0 || !trialSessions.TryGetValue(pair.Key, out var session)) continue;
                data.trialWeapons.Add((int)pair.Key);
                data.trialShifts.Add(pair.Value);
                data.trialSessions.Add(session);
                data.trialStartedShifts.Add(trialShiftStarted.Contains(pair.Key) ? 1 : 0);
            }
            PlayerPrefs.SetString(SaveKey, JsonUtility.ToJson(data)); PlayerPrefs.Save();
        }
        void Load()
        {
            if (!PlayerPrefs.HasKey(SaveKey)) return;
            try
            {
                var data = JsonUtility.FromJson<SaveData>(PlayerPrefs.GetString(SaveKey));
                // Legacy money is migrated by PlayerDataManager once; never overwrite the shared wallet here.
                Day = Mathf.Max(1, data.day); Processed = data.processed; Sold = data.sold;
                for (int i = 0; i < Math.Min(data.ids.Count, data.ranks.Count); i++) levels[data.ids[i]] = Mathf.Clamp(data.ranks[i], 0, 10);
                int maxShifts = Mathf.Max(1, weaponTrialShifts);
                for (int i = 0; i < Math.Min(data.trialWeapons.Count, data.trialShifts.Count); i++)
                {
                    int savedSession = i < data.trialSessions.Count ? data.trialSessions[i] : -1;
                    int left = Mathf.Min(data.trialShifts[i], maxShifts);
                    // Old saves lack an in-progress marker; count their saved current shift once.
                    bool started = data.trialSaveVersion == 0 ||
                        (data.trialStartedShifts != null && i < data.trialStartedShifts.Count && data.trialStartedShifts[i] != 0);
                    if (started && data.sessionCount != currentSession) left--;
                    if (left > 0)
                    {
                        var weapon = (UpgradeEffect)data.trialWeapons[i];
                        trialWeapons[weapon] = left;
                        trialSessions[weapon] = savedSession;
                        if (started && data.sessionCount == currentSession) trialShiftStarted.Add(weapon);
                    }
                }
            }
            catch (Exception e) { Debug.LogWarning("Factory save could not be read: " + e.Message); }
        }
        void OnDrawGizmosSelected()
        {
            Gizmos.color = new Color(1, .55f, .1f, .8f);
            Gizmos.DrawWireCube(creatureArea.center, creatureArea.size);
        }
        void OnApplicationPause(bool paused) { if (paused) Save(); }
        void OnDestroy()
        {
            if (originalLightmaps != null) LightmapSettings.lightmaps = originalLightmaps;
            if (hasOriginalAmbientMode)
            {
                RenderSettings.ambientMode = originalAmbientMode;
                DynamicGI.UpdateEnvironment();
            }
            SetPosterMaterial(true);
            Time.timeScale = 1; Cursor.lockState = CursorLockMode.None; Cursor.visible = true;
        }
    }
}
