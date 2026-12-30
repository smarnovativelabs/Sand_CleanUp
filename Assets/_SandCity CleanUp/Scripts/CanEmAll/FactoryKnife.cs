using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace CanEmAll
{
    /// <summary>
    /// Knife weapon built on the original RFPS Knife viewmodel (soldier arm + knife rig and its own
    /// Ready / MeleeSwingRight / MeleeSwingLeft animation clips, as in the RFPS demo). Attacks alternate
    /// between the right and left swing; hits are resolved by FactoryPlayer at the swing's contact point.
    /// </summary>
    [DefaultExecutionOrder(151)]
    public sealed class FactoryKnife : MonoBehaviour
    {
        public FactoryPlayer player;
        [Tooltip("The original RFPS 'Knife' weapon object (kept inactive until the knife is equipped).")]
        public Transform rig;
        public Animator animator;
        public Button equipButton;
        [Tooltip("Seconds the draw animation takes; the original Ready clip is retimed to this.")]
        public float equipSeconds = .5f, unequipSeconds = .18f;
        [Tooltip("Length of the visible part of the original swing clips, and the fraction of it at which the blade lands.")]
        public float swingClipSeconds = .8f, contactFraction = .38f, readyClipSeconds = .75f;
        [Tooltip("Lowers the viewmodel while it is being put away.")]
        public float stowDrop = .45f;
        public AudioClip impactClip;
        [Range(0, 1)] public float impactVolume = .9f;
        [Tooltip("Seconds after a swing ends in which the next attack chains into the combo finisher.")]
        public float comboWindow = .45f;

        public bool Selected { get; private set; }
        public bool Visible { get; private set; }
        public bool Attacking => Time.time < attackStart + attackDuration;
        public bool Ready => Selected && Time.time >= equipStart + equipSeconds && !Attacking && !player.Held && !player.input.Blocked;
        public int SwingCount { get; private set; }
        public int ImpactCount { get; private set; }
        /// <summary>The left swing is the combo finisher (hits harder).</summary>
        public bool SlashActive { get; private set; }
        /// <summary>Combo: a fresh attack is the right swing, the attack chained right after it the left one.</summary>
        public bool NextIsSlash => chain == 1 && Time.time < lastSwingEnd + comboWindow;

        static readonly int Right = Animator.StringToHash("MeleeSwingRight");
        static readonly int Left = Animator.StringToHash("MeleeSwingLeft");
        static readonly int Ready_ = Animator.StringToHash("Ready");
        MonoBehaviour weaponLogic;
        Vector3 restPosition;
        float attackStart = -10, attackDuration, lastSwingEnd = -10, equipStart = -10, stow = 1;
        int chain;
        bool shown;
        AudioSource impactSource;

        void Awake() => Initialize();
        void OnEnable() { if (!weaponLogic) Initialize(); }
        void Initialize()
        {
            if (!rig) return;
            // The RFPS weapon manager must not drive this object: only the animator below does.
            weaponLogic = rig.GetComponent<MonoBehaviour>();
            if (weaponLogic) weaponLogic.enabled = false;
            restPosition = rig.localPosition;
            rig.gameObject.SetActive(false);
        }
        public void Toggle() => Select(!Selected);
        public void Select(bool selected)
        {
            if (selected && (player.TutorialEquipmentLocked || !player.KnifeUnlocked)) return;
            bool forceOff = !selected && !player.KnifeUnlocked; // trial ended: put it away even mid-action
            if (!player.TutorialEquipmentLocked && !forceOff && (player.Held || player.input.Blocked || player.PunchPending || player.MeleeAttacking)) return;
            if (Selected == selected) return;
            player.ActionAudio.EquipmentChanged();
            if (selected)
            {
                if (player.vacuum && player.vacuum.Selected) player.vacuum.Select(false);
                if (player.bat && player.bat.Selected) player.bat.Select(false);
                player.DeselectGuns();
            }
            Selected = selected; player.input.PunchHeld = false;
            player.hands.SetWeaponEquipped(false);
            if (selected) BeginEquip();
        }
        void BeginEquip()
        {
            equipStart = Time.time; chain = 0; stow = 0;
            Show(true);
            animator.speed = readyClipSeconds / Mathf.Max(.1f, equipSeconds);
            animator.Play(Ready_, 0, 0);
            animator.Update(0);
        }
        void Show(bool show)
        {
            if (shown == show) return;
            shown = show; Visible = show;
            if (!rig) return;
            rig.gameObject.SetActive(show);
            if (weaponLogic) weaponLogic.enabled = false;
            if (!show) rig.localPosition = restPosition;
        }
        public void Swing(float duration, bool slash = false)
        {
            chain = slash ? 0 : 1; // the right swing arms the left finisher; the finisher resets the combo
            SlashActive = slash;
            attackStart = Time.time; attackDuration = duration; SwingCount++;
            lastSwingEnd = Time.time + duration;
            player.ActionAudio.Swing(true);
            animator.speed = swingClipSeconds / Mathf.Max(.1f, duration);
            animator.Play(slash ? Left : Right, 0, 0);
        }
        public void PlayImpact(Vector3 position)
        {
            ImpactCount++;
            if (impactClip && FactoryAudioState.GameplayOn)
            {
                if (!impactSource)
                {
                    var sound = new GameObject("Knife impact audio");
                    sound.transform.SetParent(transform);
                    impactSource = sound.AddComponent<AudioSource>();
                    impactSource.playOnAwake = false; impactSource.spatialBlend = 1;
                    impactSource.minDistance = 3; impactSource.maxDistance = 18;
                    impactSource.rolloffMode = AudioRolloffMode.Linear; impactSource.dopplerLevel = 0;
                }
                impactSource.transform.position = position;
                impactSource.pitch = Random.Range(.94f, 1.06f);
                impactSource.PlayOneShot(impactClip, impactVolume);
            }
            else player.ActionAudio.PunchHit(position);
        }
        public void SuppressForCarry()
        {
            attackDuration = 0; attackStart = -10; stow = 1;
            Show(false);
        }
        void Update()
        {
            if (Selected && (player.TutorialEquipmentLocked || !player.KnifeUnlocked)) Select(false);
            if (impactSource && !FactoryAudioState.GameplayOn) impactSource.Stop();
            var kb = Keyboard.current;
            if (kb != null)
            {
                if (kb.digit4Key.wasPressedThisFrame) Toggle();
                if (kb.digit1Key.wasPressedThisFrame) Select(false);
            }
        }
        void LateUpdate()
        {
            if (!rig) return;
            if (player.Held || player.input.Blocked) { if (Visible) SuppressForCarry(); return; }
            // Resume after a carry: draw the knife again.
            if (Selected && !Visible) { stow = 1; BeginEquip(); }
            if (!Visible) return;
            stow = Mathf.MoveTowards(stow, Selected ? 0 : 1, Time.deltaTime / Mathf.Max(.01f, Selected ? .12f : unequipSeconds));
            rig.localPosition = restPosition + Vector3.down * (Mathf.SmoothStep(0, 1, stow) * stowDrop);
            if (!Selected && stow >= 1) Show(false);
            if (weaponLogic && weaponLogic.enabled) weaponLogic.enabled = false;
        }
        void OnDisable()
        {
            if (impactSource) impactSource.Stop();
            Show(false);
        }
    }
}
