using UnityEngine;

namespace CanEmAll
{
    // The skeletal strike supplies contact motion; per-arm presentation raises and stows it.
    [DefaultExecutionOrder(100)]
    public sealed class FactoryHands : MonoBehaviour
    {
        public Animator animator;
        public FactoryPlayer player;
        public Transform motionRoot;
        public float leftClipLength = .5f, rightClipLength = .5f;
        public float impactFraction = .28f;
        public float runCycleSeconds = .6f, runEnterSeconds = .12f, runExitSeconds = .2f;
        public bool LastWasLeft { get; private set; }
        public int PunchCount { get; private set; }
        bool handsVisible;
        public bool HandsVisible => handsVisible || (player && player.bat && player.bat.Katana && player.bat.Katana.Visible) || (player && player.knife && player.knife.Visible) || (player && player.GunVisible);
        public float RunBlend => runBlend;
        public float EquipBlend => equipBlend;
        public float PunchProgress => punching ? Mathf.Clamp01((Time.time-punchStart)/punchDuration) : 1;
        Vector3 restPosition;
        Quaternion restRotation;
        float punchStart, punchDuration, impactKick, runPhase, runBlend, equipBlend;
        Vector3 sway;
        bool punching, weaponEquipped, batStrike;
        Renderer[] handRenderers;
        Transform leftCollar, rightCollar;
        Vector3 leftRest, rightRest;
        // Reference run: open "blade" hands with straight fingers; punches stay fists.
        [Range(0,1)] public float runFingerCurl = .15f, runThumbCurl = .55f;
        Transform[] fingers;
        Quaternion[] fingerRest, fingerOpen;
        bool[] isThumb;
        float openBlend;
        [Range(0,1)] public float runFingerClose = .8f; // pull spread fingers together into a blade hand
        Transform[] splayBones, splayGuides;
        static readonly int Idle = Animator.StringToHash("Idle");
        static readonly int Left = Animator.StringToHash("PunchLeft");
        static readonly int Right = Animator.StringToHash("PunchRight");
        void Awake()
        {
            restPosition=motionRoot.localPosition; restRotation=motionRoot.localRotation;
            handRenderers=motionRoot.GetComponentsInChildren<Renderer>(true);
            foreach(var t in motionRoot.GetComponentsInChildren<Transform>())
            {
                if(t.name=="LArmCollarbone") leftCollar=t;
                if(t.name=="RArmCollarbone") rightCollar=t;
            }
            leftRest=leftCollar.localPosition; rightRest=rightCollar.localPosition;
            CacheFingerPoses();
            Stow();
        }
        void CacheFingerPoses()
        {
            // The mesh's bind pose has straight fingers; use it as the open-hand target.
            var skin=motionRoot.GetComponentInChildren<SkinnedMeshRenderer>(true);
            var list=new System.Collections.Generic.List<Transform>();
            foreach(var t in motionRoot.GetComponentsInChildren<Transform>(true))
                if(t.parent && (t.parent.name.EndsWith("ArmHand")||IsFinger(t.parent.name)) && IsFinger(t.name)) list.Add(t);
            fingers=list.ToArray();
            fingerRest=new Quaternion[fingers.Length]; fingerOpen=new Quaternion[fingers.Length]; isThumb=new bool[fingers.Length];
            for(int i=0;i<fingers.Length;i++)
            {
                fingerRest[i]=fingers[i].localRotation; fingerOpen[i]=fingerRest[i]; isThumb[i]=fingers[i].name.Contains("Thumb");
                if(!skin) continue;
                int self=System.Array.IndexOf(skin.bones,fingers[i]), parent=System.Array.IndexOf(skin.bones,fingers[i].parent);
                var binds=skin.sharedMesh.bindposes;
                if(self<0||parent<0||self>=binds.Length||parent>=binds.Length) continue;
                Quaternion selfWorld=binds[self].inverse.rotation, parentWorld=binds[parent].inverse.rotation;
                fingerOpen[i]=Quaternion.Inverse(parentWorld)*selfWorld;
            }
            // Index/ring/pinky bases are steered towards the middle finger's line.
            var bones=new System.Collections.Generic.List<Transform>(); var guides=new System.Collections.Generic.List<Transform>();
            foreach(var hand in motionRoot.GetComponentsInChildren<Transform>(true))
            {
                if(!hand.name.EndsWith("ArmHand")) continue;
                string side=hand.name.Substring(0,1);
                var mid=hand.Find(side+"ArmMid1");
                if(!mid) continue;
                foreach(var n in new[]{"Index1","Ring1","Pinky1"}){var b=hand.Find(side+"Arm"+n);if(b&&b.childCount>0){bones.Add(b);guides.Add(mid);}}
            }
            splayBones=bones.ToArray(); splayGuides=guides.ToArray();
        }
        static bool IsFinger(string name) => name.Contains("Index")||name.Contains("Mid")||name.Contains("Ring")||name.Contains("Pinky")||name.Contains("Thumb");
        void PoseFingers(float open)
        {
            if(fingers==null) return;
            for(int i=0;i<fingers.Length;i++)
            {
                if(!fingers[i]) continue;
                float curl=isThumb[i]?runThumbCurl:runFingerCurl;
                // Current (animated fist) -> mostly-straight bind pose, keeping a slight natural curl.
                var target=Quaternion.Slerp(fingerOpen[i],fingers[i].localRotation,curl);
                fingers[i].localRotation=Quaternion.Slerp(fingers[i].localRotation,target,open);
            }
            if(splayBones==null||open<=0) return;
            for(int i=0;i<splayBones.Length;i++)
            {
                var b=splayBones[i]; var guide=splayGuides[i];
                if(!b||!guide||guide.childCount==0) continue;
                Vector3 dir=b.GetChild(0).position-b.position, line=guide.GetChild(0).position-guide.position;
                if(dir.sqrMagnitude<1e-8f||line.sqrMagnitude<1e-8f) continue;
                Vector3 closed=Vector3.Slerp(dir.normalized,line.normalized,runFingerClose*open);
                b.rotation=Quaternion.FromToRotation(dir.normalized,closed)*b.rotation;
            }
        }
        public void SetWeaponEquipped(bool equipped) => weaponEquipped=equipped;
        public void HideForCarry() => Stow();
        void SetVisible(bool visible)
        {
            handsVisible=visible;
            if(handRenderers==null) return;
            foreach(var renderer in handRenderers) if(renderer) renderer.enabled=visible;
        }
        void Update()
        {
            // Restore the authoring pose before Animator; never accumulate additive offsets.
            leftCollar.localPosition=leftRest; rightCollar.localPosition=rightRest;
            if(fingers!=null) for(int i=0;i<fingers.Length;i++) if(fingers[i]) fingers[i].localRotation=fingerRest[i];
        }
        [Tooltip("Extra height/closeness of each pumping hand at the top of the run cycle (reference: hands rise to mid-screen).")]
        public float runPeakRaise = .13f, runPeakCloser = .05f;
        [Tooltip("Camera-space shift of the right hand while the bat is held (reference: hand low at the right edge).")]
        public Vector3 batHoldOffset = new Vector3(.045f,.035f,-.02f);
        public Vector3 batWindupLift = new Vector3(.10f,.07f,-.08f), batStrikeDrive = new Vector3(-.16f,-.11f,.10f);
        void Present(Transform collar,Vector3 rest,float amount,float swing,Vector3 extra=default)
        {
            var camera=player.view.transform;
            float run=punching?0:runBlend;
            var offset=new Vector3(0,Mathf.Lerp(-.65f,.025f+runPeakRaise*run,amount),swing-runPeakCloser*run*amount)+extra*amount;
            collar.localPosition=rest+collar.parent.InverseTransformVector(camera.TransformVector(offset));
        }
        void Stow()
        {
            runBlend=equipBlend=0; punching=false;
            if(leftCollar && player) { Present(leftCollar,leftRest,0,0); Present(rightCollar,rightRest,0,0); }
            SetVisible(false);
        }
        public void PlayPunch(float duration)
        {
            batStrike=false;
            LastWasLeft=!LastWasLeft; PunchCount++;
            punchStart=Time.time; punchDuration=Mathf.Max(.05f,duration);
            animator.speed=(LastWasLeft?leftClipLength:rightClipLength)/punchDuration;
            animator.CrossFadeInFixedTime(LastWasLeft?Left:Right,.025f,0,0);
            punching=true;
            SetVisible(!player.Held && !player.input.Blocked);
        }
        public void PlayBatAttack(float duration)
        {
            LastWasLeft=false; batStrike=true;
            punchStart=Time.time; punchDuration=Mathf.Max(.05f,duration);
            animator.speed=rightClipLength/punchDuration;
            animator.CrossFadeInFixedTime(Right,.035f,0,0);
            punching=true;
        }
        public void HitFeedback() => impactKick=.025f;
        void LateUpdate()
        {
            if(!player || player.input.Blocked || player.Held || (player.vacuum && player.vacuum.Selected) || (player.bat && player.bat.Katana && (player.bat.Selected || player.bat.Visible)) || (player.knife && (player.knife.Selected || player.knife.Visible)) || player.GunShownOrSelected)
            {
                // The RFPS knife, pistol and Uzi viewmodels carry their own arm; the generic hands stay away while one is shown.
                Stow(); animator.speed=1; return;
            }
            float dt=Time.deltaTime;
            float movement=new Vector2(player.input.moveX,player.input.moveY).magnitude;
            bool running=player.input.Sprint && movement>.1f && !punching && !weaponEquipped;
            runBlend=Mathf.MoveTowards(runBlend,running?1:0,dt/Mathf.Max(.01f,running?runEnterSeconds:runExitSeconds));
            equipBlend=Mathf.MoveTowards(equipBlend,weaponEquipped?1:0,dt/.28f);
            if(runBlend>0) runPhase+=dt*Mathf.PI*2/Mathf.Max(.2f,runCycleSeconds);
            float leftAmount=0,rightAmount=0;
            if(punching)
            {
                float t=PunchProgress;
                // Raise before impact (28%), then lower fully during the recovery part of the clip.
                float envelope=Mathf.SmoothStep(0,1,Mathf.Clamp01(t/.22f))*(1-Mathf.SmoothStep(0,1,Mathf.InverseLerp(.58f,1,t)));
                if(batStrike) rightAmount=equipBlend;
                else if(LastWasLeft) leftAmount=envelope; else rightAmount=envelope;
                if(t>=1) { punching=false; animator.speed=1; animator.Play(Idle,0,0); }
            }
            else
            {
                leftAmount=runBlend*Mathf.Pow(Mathf.Max(0,Mathf.Sin(runPhase)),.65f);
                rightAmount=Mathf.Max(Mathf.SmoothStep(0,1,equipBlend),runBlend*Mathf.Pow(Mathf.Max(0,-Mathf.Sin(runPhase)),.65f));
            }
            var desired=new Vector3(Mathf.Clamp(-player.input.lookX*.01f,-.025f,.025f),Mathf.Clamp(-player.input.lookY*.008f,-.02f,.02f),0);
            sway=Vector3.Lerp(sway,desired,1-Mathf.Exp(-18*dt));
            impactKick=Mathf.MoveTowards(impactKick,0,dt*.22f);
            float tremor=(Mathf.PerlinNoise(Time.time*8.5f,4.1f)-.5f)*2;
            float visibleMotion=Mathf.Max(runBlend,punching?1:0);
            motionRoot.localPosition=restPosition+sway+new Vector3(tremor*.002f,Mathf.Sin(runPhase*2)*.008f*runBlend,-impactKick);
            motionRoot.localRotation=restRotation*Quaternion.Euler(sway.y*35+tremor*.35f*visibleMotion,-sway.x*35,-player.input.moveX*runBlend+Mathf.Sin(runPhase)*.7f*runBlend);
            Present(leftCollar,leftRest,leftAmount,punching?0:Mathf.Sin(runPhase)*.055f*runBlend);
            Vector3 batHold=batHoldOffset*Mathf.SmoothStep(0,1,equipBlend);
            if(punching && batStrike)
            {
                // Reference swing: hand lifts at the right edge for the wind-up, then is driven towards the
                // centre and forward for contact before settling back to the low right hold.
                float t=PunchProgress;
                float lift=Mathf.Sin(Mathf.PI*Mathf.Clamp01(t/.32f));
                float drive=t<.42f?Mathf.SmoothStep(0,1,Mathf.InverseLerp(.18f,.42f,t)):1-Mathf.SmoothStep(0,1,Mathf.InverseLerp(.52f,1,t));
                batHold+=batWindupLift*lift+batStrikeDrive*drive;
            }
            Present(rightCollar,rightRest,rightAmount,punching?0:-Mathf.Sin(runPhase)*.055f*runBlend,batHold);
            openBlend=Mathf.MoveTowards(openBlend,punching||weaponEquipped?0:runBlend,dt/.08f);
            PoseFingers(openBlend);
            SetVisible(punching || runBlend>.001f || equipBlend>.001f);
        }
        void OnDisable() { Stow(); if(animator) animator.speed=1; }
    }
}

