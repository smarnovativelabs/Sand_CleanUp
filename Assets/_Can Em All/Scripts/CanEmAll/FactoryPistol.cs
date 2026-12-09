using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;

namespace CanEmAll
{
    /// <summary>
    /// Pistol built on the original RFPS M1911 viewmodel (soldier arm + pistol rig with its own Ready / Fire / Reload
    /// clips, sounds, muzzle flash and light, as in the RFPS Commando project). Shots are hitscan from the crosshair.
    /// Ammo is limited per shift (reference: "Pistol 70" counting down); the 10-round magazine reloads with the RFPS clip.
    /// The same component also drives the Uzi (MP9 mesh on a copy of the M1911 rig with the RFPS UZI controller,
    /// as in the Fps_Shooting_Commando project): full-auto fire rate, shot spread and light hits with a heavy knockout round.
    /// A third instance drives the native RFPS AK47 rig: full auto, one big ammo pool without reloads, muzzle smoke.
    /// A fourth drives the native RFPS pump Shotgun rig: several pellets per shot (each can hit a different creature),
    /// the RFPS Fire clip (shot + pump) squeezed into the fire interval, heavy hits that launch the creatures.
    /// A fifth drives the flamethrower (FactoryFlamethrower): no RFPS rig or animator, each fire interval burns a cone.
    /// </summary>
    [DefaultExecutionOrder(151)]
    public sealed class FactoryPistol : MonoBehaviour
    {
        public FactoryPlayer player;
        [Tooltip("Name on the ammo panel (PISTOL, UZI).")]
        public string displayName = "PISTOL";
        [Tooltip("Keyboard key that equips / stows this gun.")]
        public Key equipKey = Key.Digit5;
        [Tooltip("The original RFPS 'M1911' weapon object (kept inactive until the pistol is equipped).")]
        public Transform rig;
        [Tooltip("Animator on M1911_Anim (M1911 controller: Ready / Fire / Reload).")]
        public Animator animator;
        public Renderer muzzleFlash;
        public Light muzzleLight;
        public AudioClip fireClip, readyClip, reloadClip, emptyClip;
        [Range(0, 1)] public float fireVolume = .8f;

        [Header("Ammo")]
        [Tooltip("Rounds available each shift (reference HUD starts at 70).")]
        public int ammoPerShift = 70;
        [Tooltip("Rounds per magazine; the RFPS reload plays when it runs dry. 0 = no reloads.")]
        public int magazineSize = 10;

        [Header("Shooting")]
        [Tooltip("Seconds between shots (semi-auto; holding the button repeats at this rate).")]
        public float fireInterval = .24f;
        public float range = 30f;
        [Tooltip("Extra damage over the player's base damage.")]
        public int damageBonus = 2;
        [Tooltip("Radius of the forgiving aim cast (thumb aiming).")]
        public float aimRadius = .12f;
        [Tooltip("Random cone around the crosshair per shot (tangent; RFPS MP9 used .035). 0 = dead accurate.")]
        public float shotSpread = 0;
        [Tooltip("Every hit uses the heavy (bat-like) effects. Off: light hits, only the knockout round is heavy (full-auto guns).")]
        public bool heavyHits = true;
        [Tooltip("Pellets per shot (shotgun). Each pellet takes its own random direction inside shotSpread and does the full damage; " +
                 "pellets on the same creature add up into one hit. 1 = a single bullet.")]
        [Min(1)] public int pellets = 1;
        [Tooltip("Seconds the RFPS Fire state should take (the shotgun's clip includes the pump). 0 = play it at its own speed.")]
        public float fireAnimSeconds = 0;
        [Tooltip("Visible length of the RFPS Fire state at speed 1 (state speed already applied). Used with fireAnimSeconds.")]
        public float fireClipSeconds = 0;

        [Header("Timing")]
        public float equipSeconds = .55f, unequipSeconds = .18f, reloadSeconds = 1.6f;
        [Tooltip("Visible length of the original Ready / Reload clips (state speed already applied).")]
        public float readyClipSeconds = 1.2f, reloadClipSeconds = 2.4f;
        [Tooltip("Lowers the viewmodel while it is being put away.")]
        public float stowDrop = .45f;
        [Tooltip("Draw with the RFPS Ready clip (pistol slide rack) and ready sound. Off: the gun just rises into the idle pose.")]
        public bool playReadyClip = true;
        [Tooltip("Seconds to raise the viewmodel from the stowed position when drawn.")]
        public float raiseSeconds = .12f;

        [Header("Recoil")]
        public float kickBack = .035f, kickPitch = 5f, kickRecover = 12f, flashSeconds = .05f;
        [Tooltip("Random sideways twist per shot (degrees); makes sustained fire shake.")]
        public float kickYaw = 0;
        [Tooltip("Brief flash light on the arm and surroundings; the RFPS light (range 15) overexposes the arm when bright.")]
        public float muzzleLightIntensity = .45f, muzzleLightRange = 4f;

        [Header("Smoke")]
        [Tooltip("RFPS muzzle smoke (FPS Effects/MuzzleSmoke), puffed at the barrel on every shot. Empty = no smoke.")]
        public ParticleSystem muzzleSmoke;
        [Tooltip("Particles emitted per shot.")]
        public int smokePerShot = 2;
        [Tooltip("Barrel position from the camera (right, up, forward), as RFPS WeaponBehavior.muzzleSmokeOffset.")]
        public Vector3 smokeOffset = new Vector3(.04f, -.04f, .65f);

        [Header("Flamethrower")]
        [Tooltip("Set on the flamethrower: every fire interval burns the cone in front of the crosshair instead of firing a bullet " +
                 "(no RFPS animator needed; the rig is just the viewmodel). Empty = a normal gun.")]
        public FactoryFlamethrower flamethrower;

        [Header("HUD")]
        public GameObject ammoPanel;
        public TextMeshProUGUI ammoLabel;
        public Sprite hudIcon;

        public bool Selected { get; private set; }
        public bool Visible { get; private set; }
        public bool Reloading { get; private set; }
        public bool Ready => Selected && Time.time >= equipStart + equipSeconds && !Reloading && !player.Held && !player.input.Blocked;
        /// <summary>Rounds left this shift, including the ones in the magazine.</summary>
        public int Ammo { get; private set; }
        public int InMagazine { get; private set; }
        public int ShotCount { get; private set; }
        public int HitCount { get; private set; }

        static readonly int FireState = Animator.StringToHash("Fire");
        static readonly int ReloadState = Animator.StringToHash("Reload");
        static readonly int ReadyState = Animator.StringToHash("Ready");
        static readonly int IdleState = Animator.StringToHash("Idle");
        MonoBehaviour weaponLogic;
        Vector3 restPosition; Quaternion restRotation;
        float equipStart = -10, nextShot, flashUntil, nextEmptyClick, stow = 1, kick, kickTwist;
        int shiftDay = -1;
        bool shown, initialized;
        AudioSource source;
        readonly RaycastHit[] hits = new RaycastHit[24];

        void Awake() => Initialize();
        void OnEnable() { if (!initialized) Initialize(); }
        void Initialize()
        {
            if (!rig || initialized) return;
            initialized = true;
            // The RFPS weapon manager must not drive this object: only the animator below does.
            weaponLogic = rig.GetComponent<MonoBehaviour>();
            if (weaponLogic) weaponLogic.enabled = false;
            restPosition = rig.localPosition; restRotation = rig.localRotation;
            if (muzzleFlash) muzzleFlash.enabled = false;
            if (muzzleLight) { muzzleLight.enabled = false; muzzleLight.range = muzzleLightRange; }
            rig.gameObject.SetActive(false);
            Refill();
        }
        /// <summary>Set by the session's upgrades: extra damage per hit and extra rounds per shift.</summary>
        public int UpgradeDamage { get; private set; }
        public int UpgradeAmmo { get; private set; }
        public int AmmoPerShift => ammoPerShift + UpgradeAmmo;
        /// <summary>Damage of one bullet / pellet / flame tick: player damage + damageBonus + Gun Damage upgrade.</summary>
        public int Damage => player.damage + damageBonus + UpgradeDamage;
        public void CountHit() => HitCount++;
        public void ApplyUpgrades(int extraDamage, int extraAmmo)
        {
            UpgradeDamage = Mathf.Max(0, extraDamage);
            int gained = Mathf.Max(0, extraAmmo) - UpgradeAmmo;
            UpgradeAmmo = Mathf.Max(0, extraAmmo);
            // Rounds bought mid-session are added straight away instead of waiting for the next refill.
            if (initialized && gained > 0) Ammo += gained;
        }
        public void Refill()
        {
            Ammo = AmmoPerShift;
            InMagazine = magazineSize > 0 ? Mathf.Min(magazineSize, Ammo) : Ammo;
        }
        public void Toggle() => Select(!Selected);
        public void Select(bool selected)
        {
            if (selected && (player.TutorialEquipmentLocked || !player.GunUnlocked(this))) return;
            bool forceOff = !selected && !player.GunUnlocked(this); // trial ended: put it away even mid-action
            if (!player.TutorialEquipmentLocked && !forceOff && (player.Held || player.input.Blocked || player.PunchPending || player.MeleeAttacking)) return;
            if (Selected == selected) return;
            player.ActionAudio.EquipmentChanged();
            if (selected)
            {
                if (player.vacuum && player.vacuum.Selected) player.vacuum.Select(false);
                if (player.bat && player.bat.Selected) player.bat.Select(false);
                if (player.knife && player.knife.Selected) player.knife.Select(false);
                player.DeselectGuns(this);
            }
            Selected = selected; player.input.PunchHeld = false;
            player.hands.SetWeaponEquipped(false);
            if (selected) BeginEquip();
            else { Reloading = false; StopAllCoroutines(); }
        }
        void BeginEquip()
        {
            equipStart = Time.time; kick = 0;
            Show(true);
            if (playReadyClip && animator)
            {
                stow = 0;
                animator.speed = readyClipSeconds / Mathf.Max(.1f, equipSeconds);
                animator.Play(ReadyState, 0, 0);
                Play(readyClip, .6f);
            }
            else
            {
                // No load animation: hold the idle pose and slide the gun up from below.
                stow = 1;
                rig.localPosition = restPosition + Vector3.down * stowDrop; // already lowered on the first frame
                if (animator) { animator.speed = 1; animator.Play(IdleState, 0, 0); }
            }
            if (animator) animator.Update(0);
            // A magazine emptied before switching away is reloaded on the next draw.
            if (magazineSize > 0 && InMagazine == 0 && Ammo > 0) InMagazine = Mathf.Min(magazineSize, Ammo);
        }
        void Show(bool show)
        {
            if (shown == show) return;
            shown = show; Visible = show;
            if (!rig) return;
            rig.gameObject.SetActive(show);
            if (weaponLogic) weaponLogic.enabled = false;
            if (!show)
            {
                rig.localPosition = restPosition; rig.localRotation = restRotation;
                if (muzzleFlash) muzzleFlash.enabled = false;
                if (muzzleLight) muzzleLight.enabled = false;
            }
        }
        /// <summary>Fires one round from the crosshair. Returns false when the pistol cannot shoot right now.</summary>
        public bool Fire()
        {
            if (!Ready || Time.time < nextShot) return false;
            if (InMagazine <= 0)
            {
                if (Ammo > 0) { BeginReload(); return false; }
                if (Time.time >= nextEmptyClick) { nextEmptyClick = Time.time + .35f; Play(emptyClip, .8f); }
                return false;
            }
            nextShot = Time.time + fireInterval;
            InMagazine--; Ammo--; ShotCount++;
            if (flamethrower)
            {
                // Flame tick: no bullet, no animation clip; the stream, light and sound live on the flamethrower.
                kick = 1; kickTwist = Random.Range(-kickYaw, kickYaw);
                flamethrower.Tick();
                return true;
            }
            animator.speed = fireAnimSeconds > 0 && fireClipSeconds > 0 ? fireClipSeconds / fireAnimSeconds : 1;
            animator.Play(FireState, 0, 0);
            Play(fireClip, fireVolume, Random.Range(.96f, 1.04f));
            flashUntil = Time.time + flashSeconds;
            if (muzzleFlash)
            {
                muzzleFlash.enabled = true;
                muzzleFlash.transform.localRotation = Quaternion.Euler(0, 0, Random.Range(0, 360f)) * Quaternion.identity;
            }
            if (muzzleLight) { muzzleLight.enabled = true; muzzleLight.intensity = muzzleLightIntensity; }
            EmitSmoke();
            kick = 1; kickTwist = Random.Range(-kickYaw, kickYaw);
            ResolveShot();
            if (magazineSize > 0 && InMagazine == 0 && Ammo > 0) BeginReload(fireInterval);
            return true;
        }
        void EmitSmoke()
        {
            if (!muzzleSmoke || smokePerShot <= 0) return;
            var view = player.view.transform;
            muzzleSmoke.transform.position = view.position + view.right * smokeOffset.x + view.up * smokeOffset.y + view.forward * smokeOffset.z;
            muzzleSmoke.Emit(smokePerShot);
        }
        readonly System.Collections.Generic.List<FactoryCreature> struck = new System.Collections.Generic.List<FactoryCreature>();
        readonly System.Collections.Generic.List<int> struckPellets = new System.Collections.Generic.List<int>();
        readonly System.Collections.Generic.List<Vector3> struckDirection = new System.Collections.Generic.List<Vector3>();
        void ResolveShot()
        {
            var view = player.view.transform;
            Vector3 origin = view.position;
            struck.Clear(); struckPellets.Clear(); struckDirection.Clear();
            for (int pellet = 0; pellet < Mathf.Max(1, pellets); pellet++)
            {
                Vector3 direction = view.forward;
                if (shotSpread > 0)
                {
                    Vector2 cone = Random.insideUnitCircle * shotSpread;
                    direction = (direction + view.right * cone.x + view.up * cone.y).normalized;
                }
                var target = Trace(origin, direction);
                if (!target) continue;
                int index = struck.IndexOf(target);
                if (index < 0) { struck.Add(target); struckPellets.Add(1); struckDirection.Add(direction); }
                else struckPellets[index]++;
            }
            int damage = Damage;
            for (int i = 0; i < struck.Count; i++)
            {
                var target = struck[i];
                int total = damage * struckPellets[i];
                Vector3 direction = struckDirection[i];
                // Light guns still finish with a heavy round: big number, blood spray and the knockout launch.
                if (!target.Hit(total, direction, heavyHits || target.Health <= total)) continue;
                HitCount++;
                if (i == 0 && player.hands) player.hands.HitFeedback();
                if (i < 3) player.ActionAudio.PunchHit(target.transform.position + Vector3.up * .55f);
            }
        }
        /// <summary>The creature one bullet / pellet hits first, or null (missed or stopped by a wall).</summary>
        FactoryCreature Trace(Vector3 origin, Vector3 direction)
        {
            // Line of fire: the first solid surface stops the bullet.
            float wall = range;
            if (Physics.Raycast(origin, direction, out var solid, range, FactoryBarrierLayer.QueryMask, QueryTriggerInteraction.Ignore) &&
                !solid.collider.GetComponentInParent<FactoryCreature>() && !solid.collider.transform.IsChildOf(player.transform))
                wall = solid.distance;
            int count = Physics.SphereCastNonAlloc(origin, aimRadius, direction, hits, wall, FactoryBarrierLayer.QueryMask, QueryTriggerInteraction.Ignore);
            FactoryCreature target = null; float nearest = float.MaxValue;
            for (int i = 0; i < count; i++)
            {
                var creature = hits[i].collider.GetComponentInParent<FactoryCreature>();
                if (!creature || creature.Health <= 0 || hits[i].distance >= nearest) continue;
                target = creature; nearest = hits[i].distance;
            }
            return target;
        }
        public void Reload() { if (Ready && magazineSize > 0 && InMagazine < magazineSize && Ammo > InMagazine) BeginReload(); }
        void BeginReload(float delay = 0)
        {
            if (Reloading) return;
            Reloading = true;
            StartCoroutine(PlayReload(delay));
        }
        System.Collections.IEnumerator PlayReload(float delay)
        {
            if (delay > 0) yield return new WaitForSeconds(delay);
            if (!Selected || !Visible || !animator) { Reloading = false; yield break; }
            animator.speed = reloadClipSeconds / Mathf.Max(.1f, reloadSeconds);
            animator.Play(ReloadState, 0, 0);
            Play(reloadClip, .8f);
            yield return new WaitForSeconds(reloadSeconds);
            Reloading = false;
            if (!Selected) yield break;
            InMagazine = Mathf.Min(magazineSize, Ammo);
            animator.speed = 1;
        }
        void Play(AudioClip clip, float volume, float pitch = 1)
        {
            if (!clip || !FactoryAudioState.GameplayOn) return;
            if (!source)
            {
                source = gameObject.AddComponent<AudioSource>();
                source.playOnAwake = false; source.spatialBlend = 0; source.dopplerLevel = 0;
            }
            source.pitch = pitch;
            source.PlayOneShot(clip, volume);
        }
        public void SuppressForCarry()
        {
            Reloading = false; StopAllCoroutines();
            stow = 1; Show(false);
        }
        void Update()
        {
            if (Selected && (player.TutorialEquipmentLocked || !player.GunUnlocked(this))) Select(false);
            if (source && !FactoryAudioState.GameplayOn) source.Stop();
            var session = player.session;
            if (session && session.Day != shiftDay) { shiftDay = session.Day; Refill(); }
            var kb = Keyboard.current;
            if (kb != null)
            {
                if (equipKey != Key.None && kb[equipKey].wasPressedThisFrame) Toggle();
                if (kb.digit1Key.wasPressedThisFrame) Select(false);
                if (Selected && !player.Held && kb.rKey.wasPressedThisFrame) Reload();
            }
            var activeGun = player ? player.ActiveGun : null;
            bool panel = ammoPanel && !player.Held && (Selected || (activeGun && activeGun.ammoPanel == ammoPanel));
            if (ammoPanel && ammoPanel.activeSelf != panel) ammoPanel.SetActive(panel);
            if (ammoLabel && Selected)
            {
                string text = Ammo.ToString();
                if (ammoLabel.text != text) ammoLabel.text = text;
            }
        }
        void LateUpdate()
        {
            if (!rig) return;
            if (player.Held || player.input.Blocked) { if (Visible) SuppressForCarry(); return; }
            // Resume after a carry: draw the pistol again.
            if (Selected && !Visible) { stow = 1; BeginEquip(); }
            if (!Visible) return;
            if (Time.time >= flashUntil)
            {
                if (muzzleFlash && muzzleFlash.enabled) muzzleFlash.enabled = false;
                if (muzzleLight && muzzleLight.enabled) muzzleLight.enabled = false;
            }
            else if (muzzleLight) muzzleLight.intensity = Mathf.MoveTowards(muzzleLight.intensity, 0, Time.deltaTime * muzzleLightIntensity / Mathf.Max(.01f, flashSeconds));
            stow = Mathf.MoveTowards(stow, Selected ? 0 : 1, Time.deltaTime / Mathf.Max(.01f, Selected ? raiseSeconds : unequipSeconds));
            kick = Mathf.MoveTowards(kick, 0, Time.deltaTime * kickRecover * Mathf.Max(.25f, kick));
            float k = Mathf.SmoothStep(0, 1, kick);
            rig.localPosition = restPosition + Vector3.down * (Mathf.SmoothStep(0, 1, stow) * stowDrop) + Vector3.forward * (-kickBack * k);
            rig.localRotation = restRotation * Quaternion.Euler(-kickPitch * k, kickTwist * k, 0);
            if (!Selected && stow >= 1) Show(false);
            if (weaponLogic && weaponLogic.enabled) weaponLogic.enabled = false;
        }
        void OnDisable()
        {
            if (source) source.Stop();
            Reloading = false; StopAllCoroutines();
            Show(false);
        }
    }
}
