using System.Collections;
using UnityEngine;
using UnityEngine.InputSystem;
using CanEmAll;
namespace SandstormCleanup
{
    [DefaultExecutionOrder(-100)]
    public sealed class VacuumGun : MonoBehaviour
    {
        public FactoryVacuumGun original;
        [SerializeField] Mesh shovel,wideHead,discHead;
        MeshFilter viewMesh;
        Mesh starter;
        Vector3 starterPosition,starterLip;
        Quaternion starterRotation,starterLipRotation;
        int equipped=-1;
        const float ScoopInterval=.55f;
        float lastScoop=-1;
        public bool UsingShovel=>shovel && upgrades.VacuumTier==0;
        float raised;
        [SerializeField] GameObject funnelSeal;
        [SerializeField] AudioClip sandPour;
        GameObject seal;
        ParticleSystem rings;
        ParticleSystem.MinMaxCurve inwardSize,outwardSize;
        const float RingTravel=10f, RingLifetime=.85f;
        bool ringsOutward;
        public UpgradeManager upgrades;
        public DumpsterZone[] bins;
        public Material particleMaterial;
        public float Stored;
        public bool autoVacuum=false;
        public bool touchHeld;
        public bool DumpHeld { get; set; }
        public DumpsterZone DumpTarget { get; private set; }
        bool rightHeld;
        public enum Mode { Ready, Suction, Full, Dumping, Digging }
        public Mode State {get;private set;}
        public SandSurface Target {get;private set;}
        public DeepSandBurial BurialTarget {get;private set;}
        public float Capacity=>upgrades.TankCapacity(upgrades.VacuumTier);
        public float Range=>(UsingShovel?4.5f:upgrades.tool.range)*upgrades.Stat(0);
        public float Radius=>(UsingShovel?2f:upgrades.tool.radius)*Mathf.Sqrt(upgrades.Stat(0));
        public float RemovedLastStroke {get;private set;}
        SandVacuumEffects effects;
        AudioSource dumpAudio;
        float nextStroke,nextHaptic;
        static readonly int TerrainRing=Shader.PropertyToID("_SandDigRing");
        static readonly int MeshRing=Shader.PropertyToID("_MeshDigRing");
        MaterialPropertyBlock ringBlock;
        Renderer ringRenderer;
        Vector4 brush;
        Vector4 scoopBrush;
        Vector3 scoopDirection;
        DeepSandBurial scoopTerrain;
        bool terrainRingVisible;
        void SetMeshRing(Vector4 value)
        {
            ringBlock??=new MaterialPropertyBlock();
            ringRenderer.GetPropertyBlock(ringBlock);
            ringBlock.SetVector(MeshRing,value);
            ringRenderer.SetPropertyBlock(ringBlock);
        }
        void ShowBrush(bool visible)
        {
            bool terrain=visible && BurialTarget;
            if(terrain || terrainRingVisible)Shader.SetGlobalVector(TerrainRing,terrain?brush:Vector4.zero);
            terrainRingVisible=terrain;
            // Only the hit mesh participates in SandSurface.Remove. Preserve its sand mask.
            var renderer=visible && !terrain && Target?Target.GetComponent<Renderer>():null;
            if(ringRenderer && renderer!=ringRenderer)SetMeshRing(Vector4.zero);
            ringRenderer=renderer;
            if(ringRenderer)SetMeshRing(brush);
        }
        public int QueryMask=>Physics.DefaultRaycastLayers & ~(1<<original.player.gameObject.layer) & ~(1<<8);
        IEnumerator Start()
        {
            viewMesh=original.visual.GetComponent<MeshFilter>();
            if(viewMesh && wideHead && discHead)
            {
                starter=viewMesh.sharedMesh;
                starterPosition=original.visual.localPosition;
                starterRotation=original.visual.localRotation;
                starterLip=original.muzzle.localPosition;
                starterLipRotation=original.muzzle.localRotation;
                equipped=1;
            }
            var go=new GameObject("Natural sand vacuum effects");go.transform.SetParent(transform,false);
            effects=go.AddComponent<SandVacuumEffects>();effects.Initialize(original.muzzle);
            if(funnelSeal && original.muzzle)SetupSeal();
            dumpAudio=go.AddComponent<AudioSource>();
            dumpAudio.clip=sandPour;
            dumpAudio.loop=true;
            dumpAudio.playOnAwake=false;
            dumpAudio.volume=0;
            yield return null;original.Select(true);
        }
        void SetupSeal()
        {
            seal=Instantiate(funnelSeal,original.muzzle,false);
            seal.SetActive(false);
            seal.transform.localPosition=Vector3.up*.02f;
            seal.transform.localRotation=Quaternion.Euler(-7f,0f,0f);
            seal.transform.localScale=Vector3.one*.24f;
            var origin=seal.transform.Find("Pos");
            origin.Find("up_air").gameObject.SetActive(false);
            origin.Find("Ray").gameObject.SetActive(false);
            origin.Find("Glow").gameObject.SetActive(false);
            rings=origin.Find("up").GetComponent<ParticleSystem>();
            var properties=new MaterialPropertyBlock();
            properties.SetFloat("_Brightness",1f);
            rings.GetComponent<ParticleSystemRenderer>().SetPropertyBlock(properties);
            var main=rings.main;
            main.simulationSpace=ParticleSystemSimulationSpace.Local;
            main.startLifetime=RingLifetime;
            main.startSize=14f;
            // The ring texture already contains tan pigment. Tint it toward the dune ochre.
            main.startColor=new Color(.94f,.74f,.46f,.42f);
            main.startRotation=new ParticleSystem.MinMaxCurve(0,Mathf.PI*2);
            main.maxParticles=8;
            // The diffuse sand band spans roughly 40% of the quad.
            float lipScale=.226f*.8f/(14f*.4f*seal.transform.localScale.x*origin.localScale.x);
            inwardSize=new ParticleSystem.MinMaxCurve(1f,AnimationCurve.Linear(0,1,1,lipScale));
            outwardSize=new ParticleSystem.MinMaxCurve(1f,AnimationCurve.Linear(0,lipScale,1,1));
            var size=rings.sizeOverLifetime;
            size.enabled=true;
            SetRingDirection(false);
        }
        void SetRingDirection(bool outward)
        {
            // GreenSeal's local Z points along the vacuum's +Y axis.
            ringsOutward=outward;
            rings.transform.localPosition=outward ? Vector3.zero : Vector3.up*RingTravel;
            var main=rings.main;
            main.startSpeed=(outward ? RingTravel : -RingTravel)/RingLifetime;
            var size=rings.sizeOverLifetime;
            size.size=outward ? outwardSize : inwardSize;
        }
        void UpdateHead()
        {
            if(equipped<0)return;
            int tier=shovel?upgrades.VacuumTier:Mathf.Max(1,upgrades.VacuumTier);
            if(tier==0)
            {
                if(equipped!=0)
                {
                    equipped=0;
                    viewMesh.sharedMesh=shovel;
                    original.muzzle.SetLocalPositionAndRotation(new Vector3(0,-.80f,.05f),Quaternion.identity);
                }
                // Push the blade forward, then lift it back towards the player.
                float phase=Mathf.Clamp01((Time.time-lastScoop)/ScoopInterval);
                float reach=Mathf.Sin(phase*Mathf.PI);
                float lift=-Mathf.Sin(phase*2*Mathf.PI)*reach;
                raised=Mathf.MoveTowards(raised,State==Mode.Dumping?1:0,Time.deltaTime*5);
                var angle=Quaternion.Euler(-113+lift*9+raised*17,-24+raised*9,-8+raised*50);
                var blade=new Vector3(.205f-reach*.115f,-.21f+lift*.095f+raised*.06f,.56f+reach*.16f);
                original.SetSandPose(blade-angle*Vector3.down*(.65f*original.visual.localScale.y),angle);
                return;
            }
            float target=State==Mode.Suction||State==Mode.Dumping?1:0;
            if(tier==equipped && (tier==1 || raised==target))return;
            bool disc=tier==3;
            // The wide bar extends along local +Z, the disc along local -Y.
            Quaternion rotation=disc?Quaternion.Euler(-91,-8,0):Quaternion.Euler(-6,-5,0);
            if(equipped!=tier)
            {
                equipped=tier;
                viewMesh.sharedMesh=tier==1?starter:disc?discHead:wideHead;
                if(tier==1)
                {
                    original.SetSandPose(starterPosition,starterRotation);
                    original.muzzle.SetLocalPositionAndRotation(starterLip,starterLipRotation);
                    raised=0;
                    return;
                }
                var lip=disc?Vector3.down*1.20f:new Vector3(-.002f,0,1.39f);
                original.muzzle.SetLocalPositionAndRotation(lip,Quaternion.Inverse(rotation)*Quaternion.Euler(83,-9,0));
            }
            raised=Mathf.MoveTowards(raised,target,Time.deltaTime*5f);
            float t=Mathf.SmoothStep(0,1,raised);
            var head=disc?Vector3.Lerp(new Vector3(.245f,-.32f,.92f),new Vector3(.207f,-.174f,.90f),t)
                         :Vector3.Lerp(new Vector3(.145f,-.292f,.76f),new Vector3(.095f,-.19f,.75f),t);
            var centre=disc?Vector3.down*1.15f:new Vector3(-.002f,0,1.327f);
            original.SetSandPose(head-rotation*Vector3.Scale(centre,original.visual.localScale),rotation);
        }
        void LateUpdate()
        {
            ShowBrush(brush.w!=0 && !original.player.input.Blocked && Time.timeScale>0 && original.visual.gameObject.activeInHierarchy);
            UpdateHead();
            if(dumpAudio && sandPour)
            {
                bool pouring=State==Mode.Dumping && Time.timeScale>0;
                if(pouring && !dumpAudio.isPlaying)dumpAudio.Play();
                if(dumpAudio.isPlaying)
                {
                    dumpAudio.volume=Mathf.MoveTowards(dumpAudio.volume,pouring?.32f:0f,
                        Time.unscaledDeltaTime*(pouring?4f:2f));
                    if(!pouring && dumpAudio.volume<=0)dumpAudio.Stop();
                }
            }
            if(!seal)return;
            bool running=!UsingShovel && (State==Mode.Suction || State==Mode.Dumping);
            if(running && ringsOutward!=(State==Mode.Dumping))
            {
                // Clear the old stream before moving its local emitter.
                rings.Clear(false);
                SetRingDirection(State==Mode.Dumping);
            }
            if(seal.activeSelf!=running)seal.SetActive(running);
        }
        void Update()
        {
            brush=Vector4.zero;
            if(!effects)return;
            original.SandSuction=false;
            Target=null;
            BurialTarget=null;
            State=Stored>=Capacity-.001f?Mode.Full:Mode.Ready;
            var input=original.player.input;
            var mouse=Mouse.current;
            var right=mouse?.rightButton;
            if(right==null || !right.isPressed)rightHeld=false;
            // Aim selects the bin. Leaving its range cancels the hold until a new press.
            if(DumpTarget && (DumpHeld || rightHeld) && Stored>0 &&
               DumpTarget.isActiveAndEnabled && DumpTarget.Contains(original.player.transform.position))
            {
                if(Time.timeScale>0)Pour(DumpTarget);
                return;
            }
            DumpHeld=rightHeld=false;
            if(input.Blocked || Time.timeScale<=0)
            {
                DumpTarget=null;
                touchHeld=rightHeld=false;
                State=Mode.Ready;
                return;
            }
            var view=original.player.view.transform;
            // Keep the bin interaction independent of the shovel's shorter reach.
            bool hasHit=Physics.Raycast(view.position,view.forward,out var hit,UsingShovel?Mathf.Max(6,Range):Range,QueryMask,QueryTriggerInteraction.Ignore);
            var bin=hasHit ? hit.collider.GetComponentInParent<DumpsterZone>() : null;
            if(bin && (!bin.isActiveAndEnabled || !bin.Contains(original.player.transform.position)))bin=null;
            // A held SUCK must never turn into a dump when the reticle crosses a bin.
            if(bin!=DumpTarget)
            {
                DumpTarget=bin;
                touchHeld=rightHeld=false;
            }
            if(bin)
            {
                if(right!=null && right.wasPressedThisFrame && right.isPressed &&
                   (input.DesktopWorldPointer || (Application.isEditor && input.previewTouchControls)))rightHeld=true;
                if(Stored>0 && rightHeld)Pour(bin);
                return;
            }
            if(!hasHit || hit.distance>Range)
            {
                // The scoop can lower the ground beyond reach before the blade comes back.
                // Keep only its footprint, never grant a longer cleaning range.
                if(UsingShovel && scoopTerrain && Time.time-lastScoop<ScoopInterval &&
                   (touchHeld || autoVacuum || (mouse!=null && mouse.leftButton.isPressed && input.DesktopWorldPointer)) &&
                   Vector3.Dot(view.forward,scoopDirection)>.998f && (!hasHit || hit.collider.gameObject==scoopTerrain.gameObject))
                {
                    foreach(var zone in bins)
                        if(zone && zone.PileBlocksAim(new Ray(view.position,view.forward),Range))return;
                    brush=scoopBrush;
                    if(State==Mode.Full)brush.w=-brush.w;
                    BurialTarget=scoopTerrain;
                }
                return;
            }
            Target=hit.collider.GetComponent<SandSurface>();
            BurialTarget=hit.collider.GetComponent<DeepSandBurial>();
            if(!(Target||BurialTarget))return;
            // Deposited heaps are render-only meshes. Don't preview or dig through them.
            var aim=new Ray(view.position,view.forward);
            foreach(var zone in bins)
                if(zone && zone.PileBlocksAim(aim,hit.distance))return;
            if(BurialTarget?hit.point.y>BurialTarget.excavationFloor+.01f:Target.RemainingMass>0)
            {
                float radius=BurialTarget?BurialTarget.BrushRadius(Radius):Radius;
                brush=new Vector4(hit.point.x,hit.point.y,hit.point.z,radius*radius);
                if(State==Mode.Full)brush.w=-brush.w;
            }
            if(State==Mode.Full)return;
            if(!autoVacuum && !touchHeld && !(mouse!=null && mouse.leftButton.isPressed && input.DesktopWorldPointer))return;
            if(UsingShovel)
            {
                if(Time.time>=nextStroke)
                {
                    nextStroke=Time.time+ScoopInterval;
                    if(CleanAt(hit,upgrades.tool.kilogramsPerSecond*ScoopInterval*.5f)>0)
                    {
                        lastScoop=Time.time;
                        scoopBrush=brush;
                        scoopDirection=view.forward;
                        scoopTerrain=BurialTarget;
                        effects.Collect(hit.point,hit.normal,Radius);
                        Haptic();
                    }
                }
                if(Time.time-lastScoop<ScoopInterval)State=Mode.Digging;
                return;
            }
            if(Time.time>=nextStroke)
            {
                nextStroke=Time.time+.05f;
                float mass=CleanAt(hit,upgrades.tool.kilogramsPerSecond*upgrades.Stat(1)*.05f);
                if(mass>0){effects.Collect(hit.point,hit.normal,Radius);Haptic();}
            }
            if(Stored<Capacity-.001f&&Time.time<nextStroke&&RemovedLastStroke>0)
            {State=Mode.Suction;original.SandSuction=true;}
        }
        void Pour(DumpsterZone bin)
        {
            if(UnloadInto(bin,Time.deltaTime*upgrades.tool.dumpPerSecond)<=0)return;
            State=Mode.Dumping;
            effects.Dump(bin.SandLandingPoint,Time.deltaTime);
            Haptic();
            if(Stored<=0)DumpHeld=rightHeld=false;
        }
        public float CleanAt(RaycastHit hit,float budget)
        {
            // Only collider hits in range enter here; geometry blocks suction behind walls.
            var surface=hit.collider?hit.collider.GetComponent<SandSurface>():null;
            var burial=hit.collider?hit.collider.GetComponent<DeepSandBurial>():null;
            if((!surface&&!burial)||Vector3.Distance(original.player.view.transform.position,hit.point)>Range+.1f){RemovedLastStroke=0;return 0;}
            float available=Mathf.Min(budget,Mathf.Max(0,Capacity-Stored));
            float amount=burial?burial.Remove(hit.point,Radius,available):surface.Remove(hit.point,Radius,available);
            Stored+=amount;RemovedLastStroke=amount;return amount;
        }
        public float Unload(float budget)
        {
            var bin=NearestBin();if(!bin||!bin.Contains(original.player.transform.position))return 0;
            return UnloadInto(bin,budget);
        }
        float UnloadInto(DumpsterZone bin,float budget)
        {
            if(!float.IsFinite(budget)||budget<=0)return 0;
            float amount=Mathf.Min(Stored,Mathf.Max(0,budget));Stored-=amount;upgrades.Coins+=amount*upgrades.tool.coinsPerKg;
            bin.Deposit(amount);return amount;
        }
        public DumpsterZone NearestBin()
        {
            DumpsterZone best=null;float distance=float.MaxValue;
            foreach(var bin in bins){if(!bin)continue;float d=(bin.transform.position-original.player.transform.position).sqrMagnitude;if(d<distance){best=bin;distance=d;}}
            return best;
        }
        void Haptic()
        {
            if(!Application.isMobilePlatform||Time.time<nextHaptic)return;nextHaptic=Time.time+2;
            CandyCoded.HapticFeedback.HapticFeedback.LightFeedback();
        }
        void OnDisable()
        {
            scoopTerrain=null;
            ShowBrush(false);
            DumpTarget=null;
            touchHeld=DumpHeld=rightHeld=false;
            if(original)original.SandSuction=false;
            if(dumpAudio){dumpAudio.Stop();dumpAudio.volume=0;}
            if(effects)effects.Clear();
            if(seal)seal.SetActive(false);
        }
    }
}
