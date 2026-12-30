using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;
using TMPro;

namespace CanEmAll
{
    [DefaultExecutionOrder(150)]
    public sealed class FactoryBat : MonoBehaviour
    {
        public FactoryPlayer player;
        public Transform rightWrist, visual;
        public FactoryKatanaBat katanaRig;
        [Tooltip("Reference stance: bat held in the right hand at the lower-right of the view. Off = two-handed RFPS Katana stance.")]
        public bool oneHandStance = true;
        /// <summary>The Katana rig only when the two-handed stance is in use.</summary>
        public FactoryKatanaBat Katana => oneHandStance ? null : katanaRig;
        public Button equipButton;
        public TextMeshProUGUI equipLabel;
        FactoryWeaponSelection weaponSelection;
        public float equipSeconds=.28f, unequipSeconds=.28f;
        public AudioClip impactClip;
        [Range(0,1)] public float impactVolume=.8f;
        AudioSource impactSource;
        public int ImpactCount { get; private set; }
        public void PlayImpact(Vector3 position)
        {
            if(!impactClip || !FactoryAudioState.GameplayOn) return;
            if(!impactSource)
            {
                var sound=new GameObject("Bat impact audio");
                sound.transform.SetParent(transform);
                impactSource=sound.AddComponent<AudioSource>();
                impactSource.playOnAwake=false;impactSource.spatialBlend=1;
                impactSource.minDistance=3;impactSource.maxDistance=18;
                impactSource.rolloffMode=AudioRolloffMode.Linear;impactSource.dopplerLevel=0;
            }
            impactSource.transform.position=position;
            impactSource.pitch=Random.Range(.94f,1.06f);
            impactSource.PlayOneShot(impactClip,impactVolume);ImpactCount++;
        }
        [Tooltip("Handle centre in the RFPS wrist's local space; weapon scale is independent.")]
        public Vector3 palmGrip = new Vector3(-.078f,.023f,0);
        public bool Selected { get; private set; }
        public bool Visible { get; private set; }
        public bool Attacking => Time.time < attackStart+attackDuration;
        public bool Ready => Selected && amount>=.999f && !Attacking && !player.Held && !player.input.Blocked;
        public int SwingCount { get; private set; }
        Renderer[] renderers;
        float amount, attackStart=-10, attackDuration;
        Transform[][] fingers;
        Transform thumb1,thumb2,thumb3;
        Quaternion palmBasis;
        public float GripError => Katana?Katana.GripError:Vector3.Distance(visual.position,rightWrist.TransformPoint(palmGrip));
        Transform Bone(string name)
        {
            foreach(var bone in rightWrist.GetComponentsInChildren<Transform>())if(bone.name==name)return bone;
            return null;
        }
        void Awake() => InitializeGrip();
        void Start() => weaponSelection = FindFirstObjectByType<FactoryWeaponSelection>();
        void OnEnable() { if(fingers==null)InitializeGrip(); }
        void InitializeGrip()
        {
            renderers=visual.GetComponentsInChildren<Renderer>(true);
            if(Katana){Show(false);return;}
            if(katanaRig)
            {
                // One-hand stance: keep the Katana arms hidden and carry the bat with the hand rig
                // (its RFPS weapon object may be inactive). World scale is preserved by the reparent.
                katanaRig.Present(0);
                if(player && player.hands && visual.parent!=player.hands.transform) visual.SetParent(player.hands.transform,true);
            }
            fingers=new Transform[4][];string[] names={"Index","Mid","Ring","Pinky"};
            for(int i=0;i<names.Length;i++)fingers[i]=new[]{Bone("RArm"+names[i]+"1"),Bone("RArm"+names[i]+"2"),Bone("RArm"+names[i]+"3")};
            thumb1=Bone("RArmThumb1");thumb2=Bone("RArmThumb2");thumb3=Bone("RArmThumb3");
            // Local -X follows the fingers; +Z runs from little finger toward index finger.
            palmBasis=Quaternion.LookRotation(Vector3.left,Vector3.forward);
            Show(false);
        }
        void Aim(Transform bone,Vector3 from,Vector3 target,float weight)
        {
            var rotation=Quaternion.FromToRotation(from-bone.position,target-bone.position)*bone.rotation;
            bone.rotation=Quaternion.Slerp(bone.rotation,rotation,weight);
        }
        void ApplyGrip(Quaternion batRotation,float weight)
        {
            var up=batRotation*Vector3.up;
            var forward=Vector3.ProjectOnPlane(batRotation*Vector3.forward,up).normalized;
            var wristRotation=Quaternion.LookRotation(forward,up)*Quaternion.Inverse(palmBasis);
            rightWrist.rotation=Quaternion.Slerp(rightWrist.rotation,wristRotation,weight);
            foreach(var finger in fingers)
            {
                float z=rightWrist.InverseTransformPoint(finger[0].position).z;
                float ratio=Mathf.Clamp(Vector3.Distance(finger[0].position,finger[1].position)/.055f,.55f,1.1f);
                var second=rightWrist.TransformPoint(new Vector3(palmGrip.x-.005f,palmGrip.y+.025f*ratio,z));
                Aim(finger[0],finger[1].position,second,weight);
                var third=rightWrist.TransformPoint(new Vector3(palmGrip.x+.020f,palmGrip.y+.010f,z));
                Aim(finger[1],finger[2].position,third,weight);
                Aim(finger[2],finger[2].TransformPoint(Vector3.left*.02f),rightWrist.TransformPoint(new Vector3(palmGrip.x+.018f,palmGrip.y-.012f,z)),weight);
            }
            Aim(thumb1,thumb2.position,rightWrist.TransformPoint(new Vector3(-.045f,.015f,.03f)),weight);
            Aim(thumb2,thumb3.position,rightWrist.TransformPoint(new Vector3(-.075f,.028f,.012f)),weight);
            Aim(thumb3,thumb3.TransformPoint(Vector3.left*.02f),rightWrist.TransformPoint(new Vector3(-.078f,.020f,-.012f)),weight);
        }
        // Bat.mp4: one-handed low-right grip, short right wind-up, downward centre strike,
        // low follow-through, then a smooth return. Contact remains at 32% of the cycle.
        public static readonly Vector3 ReadyAngles=new Vector3(4,0,-14);
        static Quaternion SwingPose(float t)
        {
            var idle=Quaternion.Euler(ReadyAngles);
            var windup=Quaternion.Euler(-24,18,-38);
            var impact=Quaternion.Euler(62,-14,8);
            var follow=Quaternion.Euler(100,-20,12);
            if(t<.18f)return Quaternion.Slerp(idle,windup,Mathf.SmoothStep(0,1,t/.18f));
            if(t<.32f)return Quaternion.Slerp(windup,impact,Mathf.SmoothStep(0,1,(t-.18f)/.14f));
            if(t<.52f)return Quaternion.Slerp(impact,follow,Mathf.SmoothStep(0,1,(t-.32f)/.20f));
            return Quaternion.Slerp(follow,idle,Mathf.SmoothStep(0,1,(t-.52f)/.48f));
        }
        void Show(bool show) { Visible=show; foreach(var r in renderers)r.enabled=show; }
        public void Toggle() => Select(!Selected);
        public void Select(bool selected)
        {
            if (selected && (player.TutorialEquipmentLocked || !player.BatUnlocked)) return;
            bool forceOff = !selected && !player.BatUnlocked; // trial ended: put it away even mid-action
            if(!player.TutorialEquipmentLocked && !forceOff && (player.Held || player.input.Blocked || player.PunchPending || Attacking || player.MeleeAttacking)) return;
            if (Selected == selected) return;
            player.ActionAudio.EquipmentChanged();
            if(selected && player.vacuum && player.vacuum.Selected)player.vacuum.Select(false);
            if(selected && player.knife && player.knife.Selected)player.knife.Select(false);
            if(selected)player.DeselectGuns();
            Selected=selected;player.input.PunchHeld=false;
            player.hands.SetWeaponEquipped(selected && !Katana);
        }
        public void Swing(float duration)
        {
            attackStart=Time.time;attackDuration=duration;SwingCount++;
            player.ActionAudio.Swing(true);
            if(Katana)Katana.Attack(duration);else player.hands.PlayBatAttack(duration);
        }
        public void SuppressForCarry()
        {
            amount=0;attackDuration=0;attackStart=-10;
            player.hands.SetWeaponEquipped(false);Show(false);
            if(Katana)Katana.Present(0);
        }
        void Update()
        {
            if (Selected && (player.TutorialEquipmentLocked || !player.BatUnlocked)) Select(false);
            if (impactSource && !FactoryAudioState.GameplayOn) impactSource.Stop();
            var kb=Keyboard.current;
            if(kb!=null)
            {
                if(kb.bKey.wasPressedThisFrame)Toggle();
                if(kb.digit1Key.wasPressedThisFrame){if(player.vacuum)player.vacuum.Select(false);Select(false);}
                if(kb.digit2Key.wasPressedThisFrame)Select(true);
            }
            player.hands.SetWeaponEquipped(!Katana && Selected && !player.Held && !player.input.Blocked);
            // The carousel owns its slot's visibility, scale and interaction state. The legacy
            // toggle must not hide it during carry and restart its show animation every frame.
            if(equipButton && (!weaponSelection || weaponSelection.batButton != equipButton))
            {
                equipButton.gameObject.SetActive(!player.Held);
                equipButton.interactable=!player.TutorialEquipmentLocked && !player.input.Blocked && !player.PunchPending && !Attacking;
                if (equipLabel) equipLabel.text=Selected?"FISTS":"BAT";
            }
        }
        void LateUpdate()
        {
            if(player.Held || player.input.Blocked) { SuppressForCarry();return; }
            amount=Mathf.MoveTowards(amount,Selected?1:0,Time.deltaTime/Mathf.Max(.01f,Selected?equipSeconds:unequipSeconds));
            if(Katana){Katana.Present(amount);Show(amount>.001f);return;}
            float t=Attacking?Mathf.Clamp01((Time.time-attackStart)/attackDuration):1;
            var camera=player.view.transform;
            var rotation=camera.rotation*(Attacking?SwingPose(t):Quaternion.Euler(ReadyAngles));
            if(amount>0)ApplyGrip(rotation,Mathf.SmoothStep(0,1,Mathf.Clamp01(amount*5)));
            visual.position=rightWrist.TransformPoint(palmGrip);
            visual.rotation=rotation;

            Show(amount>.001f);
        }
        void OnDisable() { if(impactSource)impactSource.Stop(); if(renderers!=null)Show(false);if(player && player.hands)player.hands.SetWeaponEquipped(false); }
    }
}

