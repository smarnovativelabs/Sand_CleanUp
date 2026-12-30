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
        internal OutpostCampaign campaign;
        [SerializeField] Mesh shovel,wideHead,discHead;
        MeshFilter viewMesh;
        Mesh starter;
        internal bool AwaitingIssue;
        internal Mesh DisplayHead(int index)=>index==0?starter:index==1?wideHead:discHead;
        Vector3 starterPosition,starterLip;
        Quaternion starterRotation,starterLipRotation;
        int equipped=-1, audioTier=-1;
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
        public OutpostTruck truck;
        Vector3 truckAimLocal;

        // The driving colliders stop short of the roof, bed lip and bottom of the tyres.
        // Test these local volumes only for aiming, without adding physics obstacles.
        static readonly Bounds cabAim=new(new Vector3(0,2.65f,2.25f),new Vector3(3.7f,2.3f,3.3f));
        static readonly Bounds bedAim=new(new Vector3(0,2.65f,-1.5f),new Vector3(3.75f,2f,5.3f));
        static readonly Bounds tyreArea=new(new Vector3(0,.82f,-.15f),new Vector3(3.3f,1.64f,6.8f));
        bool AimAtTruck(Transform view, ref float limit)
        {
            var root=truck.transform;
            if((root.position-view.position).sqrMagnitude>(limit+6f)*(limit+6f))return false;
            var ray=new Ray(root.InverseTransformPoint(view.position),root.InverseTransformDirection(view.forward));
            float nearest=float.PositiveInfinity;
            if(cabAim.IntersectRay(ray,out float d))nearest=d;
            if(bedAim.IntersectRay(ray,out d))nearest=Mathf.Min(nearest,d);
            if(truck.wheels!=null && tyreArea.IntersectRay(ray,out d) && d<=limit && d<nearest)
            {
                foreach(var wheel in truck.wheels)
                {
                    if(!wheel)continue;
                    var tyre=new Bounds(wheel.localPosition,new Vector3(.8f,1.62f,1.63f));
                    if(tyre.IntersectRay(ray,out d))nearest=Mathf.Min(nearest,d);
                }
            }
            if(nearest>limit)return false;
            limit=nearest;
            truckAimLocal=ray.GetPoint(nearest);
            return true;
        }
        Collider intakeTray;
        bool Accepts(DumpsterZone zone) => zone && zone.isActiveAndEnabled &&
            (!truck || zone == truck.machine || (zone == truck.bed && truck.CanLoad));
        bool InDumpRange(DumpsterZone zone)
        {
            if(!truck)return zone.Contains(original.player.transform.position);
            Vector3 target=zone.outlet ? zone.outlet.position : zone.transform.position;
            if(zone==truck.bed && DumpTarget==zone)target=truck.transform.TransformPoint(truckAimLocal);
            float reach=Range;
            return (target-original.player.view.transform.position).sqrMagnitude<=reach*reach;
        }
        public Material particleMaterial;
        public float Stored;
        readonly Collider[] seams=new Collider[16];
        public bool autoVacuum=false;
        public bool touchHeld;
        public bool DumpHeld { get; set; }
        public DumpsterZone DumpTarget { get; private set; }
        internal bool ManualSuctionHeld { get; private set; }
        internal bool ManualDumpHeld { get; private set; }
        internal bool SandCircleVisible { get; private set; }
        internal float ShortTapAt { get; private set; } = -10f;
        internal float ShortDumpTapAt { get; private set; } = -10f;
        internal bool NearDumper
        {
            get
            {
                if(!original || !original.player || !original.player.view)return false;
                Vector3 eye=original.player.view.transform.position;
                if(truck)
                {
                    if(truck.isActiveAndEnabled && truck.CanLoad)
                    {
                        var root=truck.transform;
                        Vector3 local=root.InverseTransformPoint(eye);
                        Vector3 clamped=new(Mathf.Clamp(local.x,-1.9f,1.9f),Mathf.Clamp(local.y,0f,3.8f),Mathf.Clamp(local.z,-4.15f,3.9f));
                        if((local-clamped).sqrMagnitude<=Range*Range)return true;
                    }
                    if(truck.machine && Accepts(truck.machine) && InDumpRange(truck.machine))return true;
                    return false;
                }
                var bin=NearestBin();
                return bin && Accepts(bin) && InDumpRange(bin);
            }
        }
        const float HoldThreshold=.14f;
        float suctionHoldTime,dumpHoldTime;
        bool rightHeld;
        public enum Mode { Ready, Suction, Full, Dumping, Digging }
        public Mode State {get;private set;}
        public SandSurface Target {get;private set;}
        public DeepSandBurial BurialTarget {get;private set;}
        // Match the HUD's one decimal place without adding sand or rounding sale credits.
        public bool TankFull=>Stored>=Capacity-.05f;
        public float Capacity=>upgrades.TankCapacity(upgrades.VacuumTier);
        GunLocker Locker=>upgrades.locker;
        public float Range=>Locker?Locker.Reach(Locker.Equipped):(UsingShovel?4.5f:upgrades.tool.range*(upgrades.VacuumTier==1?.5f:1f))*upgrades.Stat(0);
        public float Radius=>Locker?Locker.BrushRadius:UsingShovel?1.5f:upgrades.tool.radius*Mathf.Sqrt(upgrades.Stat(0));
        bool campEnabled;
        Transform cityRoot;
        void Awake()
        {
            campEnabled=MinerCamp.Active(this);
            if(campEnabled)cityRoot=GameObject.Find("Sand_City/Sand_City")?.transform;
        }
        bool Protected(Vector3 point)=>campEnabled && MinerCamp.Protected(point);
        public float RemovedLastStroke {get;private set;}
        Material viewMaterial;
        float blockedSince;
        internal bool TooClose=>blockedSince>0 && Time.time-blockedSince>.75f;
        void OnDestroy()
        {
            if(viewMaterial)Destroy(viewMaterial);
        }
        SandVacuumEffects effects;
        internal void TipSand(Transform hinge,Vector3 destination)
        {
            if(effects)effects.TipSand(hinge,destination);
        }
        AudioSource dumpAudio;
        float nextStroke,nextHaptic,activeSeconds;
        int lastContactFrame=-2;
        // Only consecutive valid contact contributes. One bounded brush pass per frame.
        internal float StrokeSeconds(int frame,float dt)
        {
            if(frame!=lastContactFrame+1 || dt<=0)activeSeconds=0;
            lastContactFrame=frame;
            activeSeconds+=Mathf.Clamp(dt,0,.1f);
            if(activeSeconds<.05f-.000001f)return 0;
            float elapsed=Mathf.Min(.1f,Mathf.Floor((activeSeconds+.000001f)/.05f)*.05f);
            activeSeconds=Mathf.Max(0,activeSeconds-elapsed);
            return elapsed;
        }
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
        static readonly int AxisId=Shader.PropertyToID("_VacuumBrushAxis");
        Vector3 BrushAxis()=>BrushAxis(original.player.view.transform.forward);
        internal Vector3 BrushAxis(Vector3 ahead)
        {
            if(!Locker || Locker.Current.depthRatio>=1)return Vector3.zero;
            float ratio=Locker.Current.depthRatio;
            return new Vector3(ahead.x,0,ahead.z).normalized*Mathf.Sqrt(1/(ratio*ratio)-1);
        }
        void ShowBrush(bool visible)
        {
            if(visible)Shader.SetGlobalVector(AxisId,BrushAxis());
            bool terrain=visible && BurialTarget;
            if(terrain || terrainRingVisible)Shader.SetGlobalVector(TerrainRing,terrain?brush:Vector4.zero);
            terrainRingVisible=terrain;
            // Only the hit mesh participates in SandSurface.Remove. Preserve its sand mask.
            var renderer=visible && !terrain && Target?Target.GetComponent<Renderer>():null;
            if(ringRenderer && renderer!=ringRenderer)SetMeshRing(Vector4.zero);
            ringRenderer=renderer;
            if(ringRenderer)SetMeshRing(brush);
            SandCircleVisible=visible && (terrain || ringRenderer);
        }
        public int QueryMask=>Physics.DefaultRaycastLayers & ~(1<<original.player.gameObject.layer) & ~(1<<8);
        IEnumerator Start()
        {
            // The intake tray is a trigger so it doesn't obstruct the truck's route.
            if(truck && truck.machine)
                foreach(var c in truck.machine.GetComponentsInChildren<BoxCollider>())
                    if(c.isTrigger){intakeTray=c;break;}
            viewMesh=original.visual.GetComponent<MeshFilter>();
            // The shelf and world props share the atlas. Only override the held mesh.
            if(viewMesh && viewMesh.TryGetComponent<MeshRenderer>(out var renderer))
            {
                var shader=Resources.Load<Shader>("FirstPersonVacuum");
                if(shader && shader.isSupported && renderer.sharedMaterial)
                {
                    viewMaterial=new Material(renderer.sharedMaterial){shader=shader,renderQueue=2010};
                    renderer.sharedMaterial=viewMaterial;
                }
            }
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
            yield return null;if(!AwaitingIssue)original.Select(true);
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
                         :Vector3.Lerp(new Vector3(.272f,-.245f,.80f),new Vector3(.21f,-.164f,.79f),t);
            var centre=disc?Vector3.down*1.15f:new Vector3(-.002f,0,1.327f);
            original.SetSandPose(head-rotation*Vector3.Scale(centre,original.visual.localScale),rotation);
        }
        void LateUpdate()
        {
            ShowBrush(brush.w!=0 && !original.player.input.Blocked && Time.timeScale>0 && original.visual.gameObject.activeInHierarchy);
            UpdateHead();
            // Reuse the motor and pour loops with distinct tuning per head.
            if(audioTier!=equipped)
            {
                audioTier=equipped;
                original.SandMotorPitch=equipped==2?.89f:equipped==3?1.11f:1f;
                if(dumpAudio)dumpAudio.pitch=equipped==2?1.09f:equipped==3?.90f:1f;
            }
            if(dumpAudio && sandPour)
            {
                bool pouring=State==Mode.Dumping && Time.timeScale>0 && !AudioListener.pause && CanEmAll.FactoryVacuumAudio.SoundEnabled;
                if(pouring && !dumpAudio.isPlaying)dumpAudio.Play();
                if(dumpAudio.isPlaying)
                {
                    dumpAudio.volume=Mathf.MoveTowards(dumpAudio.volume,pouring?.32f:0f,
                        Time.unscaledDeltaTime*(pouring?4f:2f));
                    if(!pouring && dumpAudio.volume<=0)dumpAudio.Stop();
                }
            }
            effects.Wide=equipped==2;
            effects.Airflow(effects.Wide && (State==Mode.Suction || State==Mode.Dumping),State==Mode.Dumping);
            if(!seal)return;
            bool running=!effects.Wide && !UsingShovel && (State==Mode.Suction || State==Mode.Dumping);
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
            if(Time.time>nextStroke+.15f || TankFull || original.player.input.Blocked)blockedSince=0;
            original.SandSuction=false;
            Target=null;
            BurialTarget=null;
            State=TankFull?Mode.Full:Mode.Ready;
            if(AwaitingIssue)
            {
                DumpHeld=touchHeld=ManualSuctionHeld=ManualDumpHeld=false;
                suctionHoldTime=dumpHoldTime=0;
                DumpTarget=null;
                return;
            }
            var input=original.player.input;
            var mouse=Mouse.current;
            var right=mouse?.rightButton;
            if(right==null || !right.isPressed)rightHeld=false;
            // Aim selects the bin. Leaving its range cancels the hold until a new press.
            if(DumpTarget && (DumpHeld || rightHeld) && Stored>0 &&
               Accepts(DumpTarget) && InDumpRange(DumpTarget))
            {
                ManualSuctionHeld=false;
                suctionHoldTime=0;
                ManualDumpHeld=true;
                dumpHoldTime+=Time.deltaTime;
                if(Time.timeScale>0 && dumpHoldTime>=HoldThreshold)Pour(DumpTarget);
                return;
            }
            if(dumpHoldTime>0 && dumpHoldTime<HoldThreshold && DumpTarget && Stored>0 && !input.Blocked)
                ShortDumpTapAt=Time.time;
            dumpHoldTime=0;
            ManualDumpHeld=false;
            DumpHeld=rightHeld=false;
            if(input.Blocked || Time.timeScale<=0)
            {
                DumpTarget=null;
                touchHeld=rightHeld=ManualSuctionHeld=false;
                suctionHoldTime=0;
                State=Mode.Ready;
                return;
            }
            var view=original.player.view.transform;
            bool hasHit=Physics.Raycast(view.position,view.forward,out var hit,Range,QueryMask,QueryTriggerInteraction.Ignore);
            var bin=hasHit ? hit.collider.GetComponentInParent<DumpsterZone>() : null;
            float aimLimit=hasHit?hit.distance:Range;
            if(truck && truck.isActiveAndEnabled && truck.CanLoad && (!bin || bin!=truck.machine))
            {
                if(hasHit && hit.collider.transform.IsChildOf(truck.transform))
                {
                    truckAimLocal=truck.transform.InverseTransformPoint(hit.point);
                    bin=truck.bed;
                }
                else if(AimAtTruck(view,ref aimLimit))bin=truck.bed;
            }
            if(intakeTray && truck && bin!=truck.machine && InDumpRange(truck.machine) &&
               intakeTray.Raycast(new Ray(view.position,view.forward),out _,aimLimit))
                bin=truck.machine;
            // Truck hits are already limited by gun reach, even if the bed outlet is farther away.
            if(bin && (!Accepts(bin) || ((!truck || bin!=truck.bed) && !InDumpRange(bin))))bin=null;
            // A held SUCK must never turn into a dump when the reticle crosses a bin.
            if(bin!=DumpTarget)
            {
                DumpTarget=bin;
                touchHeld=rightHeld=ManualSuctionHeld=false;
                suctionHoldTime=dumpHoldTime=0;
            }
            if(bin)
            {
                suctionHoldTime=0;
                ManualSuctionHeld=false;
                if(right!=null && right.wasPressedThisFrame && right.isPressed &&
                   (input.DesktopWorldPointer || (Application.isEditor && input.previewTouchControls)))rightHeld=true;
                if(Stored>0 && rightHeld)
                {
                    ManualDumpHeld=true;
                    dumpHoldTime+=Time.deltaTime;
                    if(dumpHoldTime>=HoldThreshold)Pour(bin);
                }
                return;
            }
            bool pressingSuction=!autoVacuum && !TankFull &&
                (touchHeld || (mouse!=null && mouse.leftButton.isPressed && input.DesktopWorldPointer));
            if(pressingSuction)
            {
                ManualSuctionHeld=true;
                suctionHoldTime+=Time.deltaTime;
            }
            else
            {
                if(suctionHoldTime>0 && suctionHoldTime<HoldThreshold && !autoVacuum && !TankFull)
                    ShortTapAt=Time.time;
                suctionHoldTime=0;
                ManualSuctionHeld=false;
            }
            bool suctionActive=autoVacuum || (ManualSuctionHeld && suctionHoldTime>=HoldThreshold);
            if(hasHit && (Protected(hit.point) || OutsideFinalArea(hit.point))){scoopTerrain=null;return;}
            if(!hasHit || hit.distance>Range)
            {
                // The scoop can lower the ground beyond reach before the blade comes back.
                // Keep only its footprint, never grant a longer cleaning range.
                if(UsingShovel && scoopTerrain && Time.time-lastScoop<ScoopInterval && suctionActive &&
                   Vector3.Dot(view.forward,scoopDirection)>.998f && (!hasHit || hit.collider.gameObject==scoopTerrain.gameObject))
                {
                    if(PileBlocksAim(new Ray(view.position,view.forward),Range))return;
                    brush=scoopBrush;
                    if(State==Mode.Full)brush.w=-brush.w;
                    BurialTarget=scoopTerrain;
                }
                return;
            }
            Target=hit.collider.GetComponent<SandSurface>();
            BurialTarget=hit.collider.GetComponent<DeepSandBurial>();
            if(Target && Target.VacuumOnly && UsingShovel){Target=null;return;}
            if(!(Target||BurialTarget) && !RockContact(hit))return;
            // Deposited heaps are render-only meshes. Don't preview or dig through them.
            var aim=new Ray(view.position,view.forward);
            if(PileBlocksAim(aim,hit.distance))return;
            if(BurialTarget?hit.point.y>BurialTarget.excavationFloor+.01f:Target && Target.RemainingMass>0)
            {
                float radius=BurialTarget?BurialTarget.BrushRadius(Radius,UsingShovel):Radius;
                brush=new Vector4(hit.point.x,hit.point.y,hit.point.z,radius*radius);
                if(State==Mode.Full)brush.w=-brush.w;
            }
            if(State==Mode.Full)return;
            if(!suctionActive)return;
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
                        effects.Scoop(hit.point,hit.normal);
                        Haptic();
                    }
                }
                if(Time.time-lastScoop<ScoopInterval)State=Mode.Digging;
                return;
            }
            float elapsed=StrokeSeconds(Time.frameCount,Time.deltaTime);
            if(elapsed>0)
            {
                nextStroke=Time.time+.05f;
                float mass=CleanAt(hit,(Locker?Locker.Power(Locker.Equipped):upgrades.tool.kilogramsPerSecond*upgrades.Stat(1))*elapsed);
                if(mass>.01f || hit.distance>1.15f)blockedSince=0;
                else if(blockedSince==0)blockedSince=Time.time;
                if(mass>0){effects.Collect(hit.point,hit.normal,Radius);Haptic();}
            }
            if(!TankFull&&Time.time<nextStroke&&RemovedLastStroke>0)
            {State=Mode.Suction;original.SandSuction=true;}
        }
        bool PileBlocksAim(Ray aim,float distance)
        {
            if(truck)
                return truck.bed.PileBlocksAim(aim,distance) || truck.machine.PileBlocksAim(aim,distance);
            foreach(var zone in bins)
                if(zone && zone.PileBlocksAim(aim,distance))return true;
            return false;
        }
        void Pour(DumpsterZone bin)
        {
            if(UnloadInto(bin,Time.deltaTime*(Locker?Mathf.Max(upgrades.tool.dumpPerSecond,Capacity*.25f):upgrades.tool.dumpPerSecond))<=0)return;
            State=Mode.Dumping;
            effects.Dump(bin.SandLandingPoint,Time.deltaTime);
            Haptic();
            if(Stored<=0)DumpHeld=rightHeld=false;
        }
        // The cliff and base floor can intercept the brush at a sand seam.
        bool RockContact(RaycastHit hit)
        {
            if(UsingShovel || !(hit.collider is MeshCollider) || hit.rigidbody)return false;
            if(cityRoot && hit.collider.transform.parent==cityRoot)return true;
            if(!campaign || !campaign.HasPin)return false;
            if(campaign.FinalPin)return !OutsideFinalArea(hit.point);
            var site=campaign.Active;
            return site && (site.Code=="D1" || site.Code=="D2") && site.Contains(hit.point,.25f);
        }
        bool OutsideFinalArea(Vector3 point)=>campaign && campaign.FinalPending &&
            !OutpostCampaign.Nearby(original.player.view.transform.position,point);
        public float CleanAt(RaycastHit hit,float budget)
        {
            if(AwaitingIssue)return 0;
            // Only collider hits in range enter here; geometry blocks suction behind walls.
            var surface=hit.collider?hit.collider.GetComponent<SandSurface>():null;
            var burial=hit.collider?hit.collider.GetComponent<DeepSandBurial>():null;
            if((!surface&&!burial&&!RockContact(hit))||Protected(hit.point)||OutsideFinalArea(hit.point)||(surface && surface.VacuumOnly && UsingShovel)||
               Vector3.Distance(original.player.view.transform.position,hit.point)>Range+.1f){RemovedLastStroke=0;return 0;}
            float available=Mathf.Min(budget,Mathf.Max(0,Capacity-Stored));
            // The bar spans camera-right. Normalize inside the original mass budget.
            Vector3 axis=BrushAxis();
            float amount=burial?burial.Remove(hit.point,Radius,available,UsingShovel,axis):surface?surface.Remove(hit.point,Radius,available,axis):0;
            if(surface && !UsingShovel && amount<=0)
                amount+=surface.RemoveContact(hit,available);
            // A vacuum stroke also lifts trapped sand from the same site footprint.
            // The main hit, stacked geometry and terrain share one tank and stroke budget.
            var job=campaign && campaign.HasPin?campaign.Active:null;
            bool cleanup=job && job.rule==ContractSite.Rule.Cleanup && !UsingShovel && amount<available && job.Contains(hit.point,.25f);
            // At roads, roofs and verges the visible dune can be beside the
            // first collider. Limit incidental terrain pickup to the contact height.
            if(!burial && !UsingShovel && amount<available && campaign && campaign.Terrain)
                amount+=campaign.Terrain.Remove(hit.point,Radius,available-amount,false,axis,!cleanup);
            if(cleanup)
            {
                if(amount<available)amount+=job.Sweep(hit.point,Radius,axis,available-amount);
                if(surface && amount<available)
                {
                    // A thin coating can consume a fraction of every stroke while
                    // keeping the buried plot inaccessible behind a shared wall.
                    bool housing=job.Chapter>0 && campaign.IsHousing(surface);
                    if(amount<=0 || (housing && job.LastPatch))
                        amount+=job.ExtractInside(surface,campaign.Terrain,original.player.view.transform.position,
                            hit.point,Range,Radius,available-amount,housing);
                }
            }
            // At a seam the first collider can be a clean curb, hiding the
            // remaining coating on the adjacent post, wall or paving.
            if(!UsingShovel && amount<available)
            {
                float reach=Mathf.Min(4f,Radius);
                int count=Physics.OverlapSphereNonAlloc(hit.point,reach,seams,QueryMask,QueryTriggerInteraction.Ignore);
                for(int i=0;i<count;i++)
                {
                    if(seams[i]==hit.collider || !seams[i].TryGetComponent<SandSurface>(out var other) ||
                        other==surface || other.RemainingMass<=0)continue;
                    amount+=other.Remove(hit.point,reach,available-amount,axis);
                    if(amount>=available)break;
                }
            }
            if(!UsingShovel && amount<available && campaign && campaign.FinalPin)
                amount+=campaign.LiftResidue(original.player.view.transform.position,hit.point,Radius,available-amount);
            if(cleanup && job.LastPatch && job.remaining<=2 && amount<available)
                amount+=job.FinishTrace(campaign.Terrain,available-amount);
            Stored+=amount;RemovedLastStroke=amount;return amount;
        }
        public float Unload(float budget)
        {
            var bin=DumpTarget ? DumpTarget : NearestBin();
            if(!bin||!InDumpRange(bin))return 0;
            return UnloadInto(bin,budget);
        }
        float UnloadInto(DumpsterZone bin,float budget)
        {
            if(!float.IsFinite(budget)||budget<=0)return 0;
            if(!Accepts(bin))return 0;
            float amount=Mathf.Min(Stored,budget);
            bool loadingTruck=truck && bin==truck.bed;
            if(loadingTruck)amount=Mathf.Min(amount,truck.Capacity-truck.Cargo);
            else if(campaign)campaign.Sale(amount,false);
            else upgrades.ChangeCoins(amount*upgrades.tool.coinsPerKg);
            Stored-=amount;
            bin.Deposit(amount);
            if(loadingTruck)truck.DispatchIfFull();
            return amount;
        }
        public DumpsterZone NearestBin()
        {
            if(truck)
            {
                if(DumpTarget && Accepts(DumpTarget))return DumpTarget;
                var machine=truck.machine;
                var eye=original.player.view.transform.position;
                if(Accepts(machine) && InDumpRange(machine) && (!truck.CanLoad || !InDumpRange(truck.bed) ||
                   (machine.transform.position-eye).sqrMagnitude<(truck.bed.transform.position-eye).sqrMagnitude))
                    return machine;
                return truck.bed;
            }
            DumpsterZone best=null;float distance=float.MaxValue;
            foreach(var bin in bins){if(!bin)continue;float d=(bin.transform.position-original.player.transform.position).sqrMagnitude;if(d<distance){best=bin;distance=d;}}
            return best;
        }
        void Haptic()
        {
            if(!Application.isMobilePlatform||Time.time<nextHaptic)return;nextHaptic=Time.time+2;
            CandyCoded.HapticFeedback.HapticFeedback.LightFeedback();
        }
        internal void CancelToolInput()
        {
            touchHeld=DumpHeld=rightHeld=ManualSuctionHeld=ManualDumpHeld=false;
            suctionHoldTime=dumpHoldTime=0;
            State=Mode.Ready;
            if(original)original.SandSuction=false;
        }
        void OnDisable()
        {
            scoopTerrain=null;
            ShowBrush(false);
            SandCircleVisible=false;
            DumpTarget=null;
            CancelToolInput();
            if(dumpAudio){dumpAudio.Stop();dumpAudio.volume=0;}
            if(effects)effects.Clear();
            if(seal)seal.SetActive(false);
        }
    }
}
