using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering;

namespace SandstormCleanup
{
    // One reusable mesh, no rung colliders and throttled proximity checks.
    [DefaultExecutionOrder(-300)]
    public sealed class RescueLadder : MonoBehaviour
    {
        public PlayerController controller;
        public float reach=24,maximumRise=65,climbSpeed=1.5f;
        const float rungSpacing=.38f;
        public bool UsesImportedMesh=>railMesh && rungMesh && topMesh;
        Mesh railMesh,rungMesh,topMesh;
        Vector3 ladderBottom,ladderAxis,ladderForward;
        float ladderLength;
        BoxCollider deck;
        Vector3 bottomMount,topMount,roofExit;
        bool onPlatform;
        bool mountOnApproach,downHeld;
        float platformGrace;
        bool nearSurface,cityBounds;
        float nextSurfaceCheck;
        public bool OnPlatform=>onPlatform;
        internal float PlacementErrorUntil {get;private set;}
        internal bool Traversed {get;private set;}
        public Vector3 TopMount=>topMount;
        public Vector3 RoofExit=>roofExit;
        public bool CanUse=>IsClimbing || (body && (IsPlaced
            ?Vector3.Distance(body.position,onPlatform?topMount:bottomMount)<=1.5f
            :nearSurface));
        public Vector3 TraversalEnd=>IsDescent?bottomMount:topMount;
        public bool IsClimbing {get;private set;}
        public bool IsPlaced=>visual && visual.activeSelf;
        public float Height {get;private set;}
        public Vector3 Landing {get;private set;}
        public bool IsDescent {get;private set;}
        public string Message {get;private set;}="Aim at a ledge to climb; look down over an edge to descend";
        public string ButtonText=>IsClimbing?"UNMOUNT":IsPlaced?"":"PLACE LADDER";
        public bool AtDestination=>routeDistance>=routeLength-.001f;
        public bool AtStart=>routeDistance<=.001f;
        float routeDistance,routeLength,shaftLength,oldFov;
        Rigidbody body; CapsuleCollider capsule; RFPSFull.FPSRigidBodyWalker walker;
        GameObject visual; Mesh mesh; Material material;
        Vector3 start,apex,centerOffset; float radius,half,feetOffset;
        bool oldGravity,oldKinematic,oldWalker,oldBlocked;
        bool handsWereActive,handsWereEnabled,handAnimatorWasEnabled;
        int mask;
        RFPSFull.Ironsights sights;bool sightsWereEnabled;
        readonly List<Vector3> vertices=new List<Vector3>(5000);
        readonly List<int> triangles=new List<int>(7500);
        static readonly float[] retreats={0,.8f,1.5f,2.5f,4,6,8,12,18,24};
        readonly HashSet<Collider> blockedSupports=new HashSet<Collider>();
        void Exclude(Transform root)
        {
            if(root)foreach(var c in root.GetComponentsInChildren<Collider>(true))blockedSupports.Add(c);
        }
        bool Blocked(RaycastHit hit)=>blockedSupports.Contains(hit.collider);
        bool AimingAtBlockedSurface()
        {
            var view=controller.player.view.transform;
            return Physics.Raycast(view.position,view.forward,out var hit,reach,mask,QueryTriggerInteraction.Ignore) && Blocked(hit);
        }
        void Start()
        {
            body=controller.player.GetComponent<Rigidbody>();capsule=controller.player.GetComponent<CapsuleCollider>();
            walker=controller.player.GetComponent<RFPSFull.FPSRigidBodyWalker>();sights=controller.player.GetComponentInChildren<RFPSFull.Ironsights>(true);mask=controller.vacuum.QueryMask;
            var truck=controller.vacuum.truck;
            if(truck)
            {
                Exclude(truck.transform);
                if(truck.machine)Exclude(truck.machine.transform);
                foreach(var surface in truck.save.surfaces)
                    if(surface && surface.id=="miner-entry-tunnel")Exclude(surface.transform);
            }
            // The camp flag and steps are children of the imported container building.
            cityBounds=MinerCamp.Active(this);
            if(cityBounds)
            {
                Exclude(GameObject.Find("Countainer_House")?.transform);
                var city=GameObject.Find("Sand_City");
                if(city)foreach(var rock in city.GetComponentsInChildren<MeshCollider>(true))
                    if(rock.name.StartsWith("Rocky Cliff",System.StringComparison.OrdinalIgnoreCase))
                        blockedSupports.Add(rock);
            }
        }
        void Update()
        {
            if(Time.timeScale<=0)return;
            if(!IsPlaced && Time.unscaledTime>=nextSurfaceCheck)
            {
                nextSurfaceCheck=Time.unscaledTime+.35f;
                nearSurface=NearWallOrEdge();
            }
            if(Keyboard.current!=null && Keyboard.current.lKey.wasPressedThisFrame)Use();
            if(IsClimbing)controller.player.input.Blocked=true;
            else if(IsPlaced)
            {
                if(onPlatform)
                {
                    platformGrace-=Time.deltaTime;
                    var local=deck.transform.InverseTransformPoint(body.position-Vector3.up*feetOffset);
                    var size=deck.size*.5f;
                    bool above=Mathf.Abs(local.x)<size.x+.3f && Mathf.Abs(local.z)<size.z+.3f && local.y>-.4f && local.y<2;
                    if(platformGrace<=0 && !above)Stow();
                }
                else if((body.position-start).sqrMagnitude>9 || body.position.y<start.y-1.5f)Stow();
                if(!IsPlaced || controller.player.input.Blocked)return;
                // Arriving at the top must leave the player free to walk onto
                // the roof. Re-enter the opening or deliberately pull down.
                bool down=controller.player.input.moveY<-.2f;
                if(!CanUse)mountOnApproach=true;
                else if(mountOnApproach || (onPlatform && down && !downHeld))
                {
                    mountOnApproach=false;
                    BeginClimb();
                }
                downHeld=down;
            }
        }
        // The exterior fire escape is part of the combined Houses mesh, so
        // excluding its whole collider would disable ladders across the district.
        bool ByStairs()
        {
            if(!MinerCamp.Active(this))return false;
            Vector3 p=body.position;
            return stairApproach.Contains(p) || stairApproach.Contains(p+
                Vector3.ProjectOnPlane(controller.player.view.transform.forward,Vector3.up)*2.5f);
        }
        [SerializeField] Bounds stairApproach=new Bounds(new Vector3(42.5f,3f,31.5f),new Vector3(5,6,10));
        // Narrow courtyards can lack a supported landing for the ladder.
        // Probe only on jump input. Keep the normal jump at stairs, cliffs and tall walls.
        internal bool FacingLowWall()
        {
            if(!cityBounds || !body || IsClimbing || ByStairs() || AimingAtBlockedSurface())return false;
            var bounds=capsule.bounds;
            var forward=Vector3.ProjectOnPlane(controller.player.view.transform.forward,Vector3.up).normalized;
            var feet=bounds.center-Vector3.up*bounds.extents.y;
            if(!Physics.Raycast(feet+Vector3.up*1.25f,forward,out var wall,1.8f,mask,QueryTriggerInteraction.Ignore)
               || Blocked(wall) || Mathf.Abs(wall.normal.y)>.2f)return false;
            var over=feet+forward*(wall.distance+.08f)+Vector3.up*2.65f;
            return MinerCamp.Playable(over.x,over.z)
                && Physics.Raycast(over,Vector3.down,out var lip,1.4f,mask,QueryTriggerInteraction.Ignore)
                && lip.collider==wall.collider && lip.normal.y>.8f;
        }
        bool NearWallOrEdge()
        {
            if(!body || controller.player.input.Blocked || ByStairs() || AimingAtBlockedSurface())return false;
            var bounds=capsule.bounds;
            var forward=Vector3.ProjectOnPlane(controller.player.view.transform.forward,Vector3.up).normalized;
            if(forward.sqrMagnitude<.5f)forward=Vector3.forward;
            var right=Vector3.Cross(Vector3.up,forward);
            // Short, allocation-free probes at ~3 Hz, never a full placement search each frame.
            bool grounded=Physics.Raycast(bounds.center,Vector3.down,out var ground,bounds.extents.y+.5f,mask,QueryTriggerInteraction.Ignore);
            if(grounded && Blocked(ground))return false;
            for(int i=0;i<8;i++)
            {
                var direction=i==0?forward:i==1?-forward:i==2?right:i==3?-right
                    :i==4?(forward+right)*.7071068f:i==5?(forward-right)*.7071068f
                    :i==6?(-forward+right)*.7071068f:(-forward-right)*.7071068f;
                if(Physics.SphereCast(bounds.center,.12f,direction,out var wall,4.5f,mask,QueryTriggerInteraction.Ignore))
                {
                    if(Blocked(wall))continue;
                    if(wall.normal.y<.65f)return true;
                }
                if(grounded && i<4)
                {
                    var sample=ground.point+direction*2.5f+Vector3.up*.5f;
                    if(!Physics.Raycast(sample,Vector3.down,out var edge,2.1f,mask,QueryTriggerInteraction.Ignore) ||
                       (!Blocked(edge) && ground.point.y-edge.point.y>1.25f))return true;
                }
            }
            return false;
        }
        public void Use()
        {
            if(!body)return;
            if(IsClimbing){TryUnmount();return;}
            if(controller.player.input.Blocked)return;
            if(IsPlaced)return;
            if(!nearSurface)return;
            if(!Place())
            {
                Message="No safe ledge nearby. Move closer or aim elsewhere.";
                PlacementErrorUntil=Time.time+3;
            }
            else PlacementErrorUntil=0;
        }
        public bool Place()
        {
            if(!body || IsClimbing || ByStairs())return false;
            Stow();
            controller.burial?.Flush();Physics.SyncTransforms();
            var bounds=capsule.bounds;
            if(AimingAtBlockedSurface() ||
               (Physics.Raycast(bounds.center,Vector3.down,out var ground,bounds.extents.y+.5f,mask,QueryTriggerInteraction.Ignore) && Blocked(ground)))return false;
            centerOffset=bounds.center-body.position;radius=Mathf.Max(bounds.extents.x,bounds.extents.z)+.025f;
            half=Mathf.Max(0,bounds.extents.y-radius);feetOffset=body.position.y-bounds.min.y;
            start=body.position+Vector3.up*.12f;
            // Casts do not report an initial overlap against a fence or wall.
            // Allow a small step back before searching for a safe ladder route.
            if(!Free(start))
            {
                var back=-Vector3.ProjectOnPlane(controller.player.view.transform.forward,Vector3.up).normalized;
                var offset=start+back*.12f;
                if(!Free(offset) || !Clear(start,offset))return false;
                start=offset;
            }
            var forward=Vector3.ProjectOnPlane(controller.player.view.transform.forward,Vector3.up).normalized;
            if(forward.sqrMagnitude<.5f)forward=controller.player.transform.forward;
            bool preferDown=controller.player.view.transform.forward.y<-.15f;
            // Try both heights along the line of sight before looking to
            // either side. A ledge behind the player is never a valid target.
            return Search(forward,preferDown) || Search(forward,!preferDown)
                || SearchSides(forward,preferDown) || SearchSides(forward,!preferDown);
        }
        bool Search(Vector3 forward,bool down)
        {
            // Look down to prioritize lower ground; otherwise prefer the original upward rescue.
            for(int distance=2;distance<=reach;distance+=2)
                if(Candidate(start+forward*distance,down)){Build(forward);return true;}
            return false;
        }
        bool SearchSides(Vector3 forward,bool down)
        {
            for(int angle=30;angle<=60;angle+=30)
                for(int sign=-1;sign<=1;sign+=2)
                {
                    var heading=Quaternion.AngleAxis(sign*angle,Vector3.up)*forward;
                    if(Search(heading,down))return true;
                }
            return false;
        }
        bool Candidate(Vector3 point,bool down)
        {
            if(cityBounds && !MinerCamp.Playable(point.x,point.z) && !MinerCamp.Contains(point))return false;
            // Ray hits real roof colliders as well as the deformed sand collider.
            point.y=down?start.y+.5f:start.y+maximumRise+3;
            if(!Physics.Raycast(point,Vector3.down,out var hit,maximumRise+4,mask,QueryTriggerInteraction.Ignore) || hit.normal.y<.78f || Blocked(hit))return false;
            float rise=hit.point.y-(start.y-feetOffset);
            if(down?(rise> -1.25f || rise< -maximumRise):(rise<1.25f || rise>maximumRise))return false;
            var landing=hit.point+Vector3.up*(feetOffset+.15f);
            if(!Free(landing))return false;
            // Reject narrow/unsupported lips: the entire capsule must have a safe place to stand.
            for(int i=0;i<4;i++)
            {
                var offset=i==0?Vector3.right:i==1?Vector3.left:i==2?Vector3.forward:Vector3.back;
                if(!Physics.Raycast(hit.point+offset*radius+Vector3.up*.45f,Vector3.down,out var support,.9f,mask,QueryTriggerInteraction.Ignore) || support.normal.y<.7f || Blocked(support))return false;
            }
            var outward=Vector3.ProjectOnPlane(landing-start,Vector3.up);float distance=outward.magnitude;outward/=distance;
            foreach(float retreat in retreats)
            {
                var top=(down?start+outward*Mathf.Min(retreat,distance):landing-outward*Mathf.Min(retreat,distance))+Vector3.up*.25f;
                if(!Free(top) || !Clear(start,top) || !Clear(top,landing))continue;
                var heading=down?-outward:outward;
                var bottom=down?landing:start;
                var rails=RailOffset(bottom,top,heading);
                var mount=top+rails+Vector3.up*.18f+heading*.35f;
                if(!Free(mount)||!Clear(bottom,top)||!Clear(top,mount))continue;
                Landing=landing;apex=top;IsDescent=down;Height=apex.y-(down?Landing.y:start.y)+1;return true;
            }
            return false;
        }
        bool Free(Vector3 position)=>!Physics.CheckCapsule(position+centerOffset+Vector3.up*half,position+centerOffset-Vector3.up*half,radius,mask,QueryTriggerInteraction.Ignore);
        bool Clear(Vector3 from,Vector3 to)
        {
            var delta=to-from;float length=delta.magnitude;if(length<.001f)return true;
            return !Physics.CapsuleCast(from+centerOffset+Vector3.up*half,from+centerOffset-Vector3.up*half,radius,delta/length,length,mask,QueryTriggerInteraction.Ignore);
        }
        void BeginClimb()
        {
            if(onPlatform)
            {
                if(!CanUse)return;
                IsDescent=true;
            }
            var mount=IsDescent?topMount:bottomMount;
            if(Vector3.Distance(body.position,mount)>1.5f)return;
            controller.burial?.Flush();Physics.SyncTransforms();
            deck.enabled=false;
            if(!Free(bottomMount)||!Free(topMount)||!Clear(bottomMount,apex)||!Clear(apex,topMount))
            {
                deck.enabled=true;
                if(!onPlatform)Stow();
                Message=onPlatform?"Route blocked. Walk off the platform.":"Route changed. Place the ladder again.";
                return;
            }
            onPlatform=false;
            oldWalker=walker.enabled;oldGravity=body.useGravity;oldKinematic=body.isKinematic;oldBlocked=controller.player.input.Blocked;
            var input=controller.player.input;
            var heldMove=input.TouchMove;
            controller.vacuum.touchHeld=false;input.ResetTouch();input.Blocked=true;input.LadderMounted=true;
            // Keep a held climbing gesture, but don't treat a walk toward
            // the roof opening as an immediate request to step back off.
            if(heldMove.y*(IsDescent?-1:1)>0)input.TouchMove=heldMove;
            oldFov=controller.player.view.fieldOfView;
            if(sights){sightsWereEnabled=sights.enabled;sights.enabled=false;}
            controller.player.view.fieldOfView=78;
            body.linearVelocity=Vector3.zero;walker.enabled=false;body.useGravity=false;body.isKinematic=true;
            var look=controller.player.view.transform.parent.GetComponent<RFPSFull.SmoothMouseLook>();
            if(look)
            {
                look.originalRotation=Quaternion.identity;
                look.rotationX=Mathf.Atan2(ladderForward.x,ladderForward.z)*Mathf.Rad2Deg;
                var aim=(ladderForward-ladderAxis*.08f).normalized;
                look.rotationY=Mathf.Atan2(aim.y,new Vector2(aim.x,aim.z).magnitude)*Mathf.Rad2Deg;
            }
            start=IsDescent?topMount:bottomMount;
            routeDistance=0;shaftLength=Vector3.Distance(bottomMount,apex);routeLength=shaftLength+Vector3.Distance(apex,topMount);
            body.position=start;
            IsClimbing=true;Message="Joystick up/down or W/S to climb. Step off automatically at the ends.";
            var hands=controller.player.hands;
            if(hands)
            {
                handsWereActive=hands.gameObject.activeSelf;handsWereEnabled=hands.enabled;
                handAnimatorWasEnabled=hands.animator.enabled;
                // No climbing viewmodel or pose updates: keep both arms fully inactive.
                hands.gameObject.SetActive(false);
            }
            // Hide immediately, including the frame before the vacuum's next Update.
            if(controller.vacuum.original.visual)controller.vacuum.original.visual.gameObject.SetActive(false);
        }
        void LateUpdate()
        {
            if(IsClimbing)controller.player.view.fieldOfView=78;
        }
        Vector3 RoutePoint(float distance)
        {
            float along=IsDescent?routeLength-distance:distance;
            return along<=shaftLength
                ?Vector3.Lerp(bottomMount,apex,along/Mathf.Max(.001f,shaftLength))
                :Vector3.Lerp(apex,topMount,(along-shaftLength)/Mathf.Max(.001f,routeLength-shaftLength));
        }
        void FinishAtEnd(bool destination)
        {
            if(destination)Traversed=true;
            bool atTop=destination?!IsDescent:IsDescent;
            body.position=atTop?topMount:bottomMount;
            StopTraversal();
            if(atTop)
            {
                onPlatform=true;platformGrace=.6f;deck.enabled=true;
                mountOnApproach=false;downHeld=true;
                Message="Walk onto the roof or pull down to descend";
            }
            else {Stow();Message="Safely on the ground";}
        }
        void FixedUpdate()
        {
            if(!IsClimbing)return;
            float input=controller.player.input.LadderMoveY;
            if(Mathf.Abs(input)<.08f || (AtStart && input*(IsDescent?-1:1)<0))return;
            float nextDistance=Mathf.Clamp(routeDistance+input*(IsDescent?-1:1)*climbSpeed*Time.fixedDeltaTime,0,routeLength);
            var next=RoutePoint(nextDistance);
            if(!Clear(body.position+Vector3.up*.015f,next+Vector3.up*.015f))
            {Message="Route blocked. Move back toward a safe end.";return;}
            routeDistance=nextDistance;body.MovePosition(next);
            if(AtDestination){FinishAtEnd(true);return;}
            if(AtStart){FinishAtEnd(false);return;}
            Message="Joystick up/down or W/S to climb";
        }
        void TryUnmount()
        {
            if(!AtStart && !AtDestination){Message="Move to either end before unmounting safely";return;}
            FinishAtEnd(AtDestination);
        }
        public void StopTraversal()
        {
            if(!IsClimbing)return;
            IsClimbing=false;body.isKinematic=oldKinematic;walker.enabled=oldWalker;body.useGravity=oldGravity;
            if(!oldKinematic)body.linearVelocity=Vector3.zero;
            controller.player.input.LadderMounted=false;controller.player.input.ResetTouch();controller.player.input.Blocked=oldBlocked;
            controller.player.view.fieldOfView=oldFov;
            if(sights)sights.enabled=sightsWereEnabled;
            var hands=controller.player.hands;
            if(hands)
            {
                hands.animator.enabled=handAnimatorWasEnabled;
                hands.enabled=handsWereEnabled;hands.gameObject.SetActive(handsWereActive);
            }
            var gun=controller.vacuum.original;
            if(gun.visual)gun.visual.gameObject.SetActive(gun.Ready);
        }
        public void Stow(){if(IsClimbing)return;onPlatform=false;nearSurface=false;nextSurfaceCheck=0;if(visual)visual.SetActive(false);}
        Vector3 RailOffset(Vector3 bottom,Vector3 top,Vector3 heading)
        {
            var normal=Vector3.ProjectOnPlane(heading,(top-bottom).normalized).normalized;
            var offset=heading*.6f-Vector3.up*feetOffset;
            var eye=controller.player.view.transform.position-body.position;
            return offset+normal*(.55f-Vector3.Dot(offset-eye,normal));
        }
        void Build(Vector3 heading)
        {
            if(!visual)
            {
                visual=new GameObject("Portable rescue ladder",typeof(MeshFilter),typeof(MeshRenderer));
                var support=new GameObject("Walkable platform");support.transform.SetParent(visual.transform,false);
                deck=support.AddComponent<BoxCollider>();
                mesh=new Mesh{name="Adjustable rescue ladder"};visual.GetComponent<MeshFilter>().sharedMesh=mesh;
                railMesh=Resources.Load<Mesh>("Ladder/MetalRail");rungMesh=Resources.Load<Mesh>("Ladder/MetalRung");topMesh=Resources.Load<Mesh>("Ladder/MetalTop");
                material=Resources.Load<Material>("Ladder/DustyYellow");
                var renderer=visual.GetComponent<MeshRenderer>();renderer.sharedMaterial=material;renderer.shadowCastingMode=ShadowCastingMode.Off;renderer.receiveShadows=false;
            }
            visual.SetActive(true);deck.enabled=false;vertices.Clear();triangles.Clear();mesh.Clear();
            if(IsDescent)heading=-heading;
            Vector3 bottom=IsDescent?Landing:start,top=apex;
            // Align the ladder plane to the climber's shoulders, even on sloping pit routes.
            // A foot-offset alone leaves the hands far behind a leaning ladder.
            var axis=(top-bottom).normalized;
            var shift=RailOffset(bottom,top,heading);
            float groundY=bottom.y-feetOffset;bottom+=shift;top+=shift;
            bottom+=axis*((groundY-bottom.y)/Mathf.Max(.05f,axis.y));
            ladderBottom=bottom;ladderAxis=(top-bottom).normalized;ladderLength=Vector3.Distance(bottom,top);
            ladderForward=Vector3.ProjectOnPlane(heading,ladderAxis).normalized;
            Vector3 right=Vector3.Cross(ladderAxis,ladderForward).normalized*.468f;
            var rotation=Quaternion.LookRotation(ladderForward,ladderAxis);
            int sections=Mathf.Max(1,Mathf.CeilToInt((ladderLength-.7f)/rungSpacing));
            for(int i=0;i<sections;i++)
            {
                var point=bottom+ladderAxis*(i*rungSpacing);
                Append(railMesh,Matrix4x4.TRS(point,rotation,Vector3.one));
                Append(railMesh,Matrix4x4.TRS(point-right*2,rotation,Vector3.one));
                Append(rungMesh,Matrix4x4.TRS(point+ladderAxis*rungSpacing*.5f,rotation,Vector3.one));
            }
            Append(topMesh,Matrix4x4.TRS(bottom+ladderAxis*(sections*rungSpacing),rotation*Quaternion.Euler(0,180,0),Vector3.one));
            // A short top walkway clears steep pit rims / roof edges without an oversized ladder.
            var exit=(IsDescent?start:Landing)-Vector3.up*feetOffset;
            bottomMount=IsDescent?Landing:start;
            topMount=top+Vector3.up*(feetOffset+.18f)+heading*.35f;
            roofExit=IsDescent?start:Landing;
            // The deck starts at the ladder rails; nothing projects toward the climber.
            var deckStart=top;
            var deckEnd=exit+heading*.45f;
            var deckAxis=deckEnd-deckStart;
            deck.transform.SetPositionAndRotation((deckStart+deckEnd)*.5f,Quaternion.LookRotation(deckAxis,Vector3.up));
            deck.size=new Vector3(1.05f,.16f,deckAxis.magnitude);
            deck.enabled=true;
            onPlatform=IsDescent;platformGrace=1;
            if(Vector3.Distance(top,exit)>.8f)
            {
                // A framed bridge, rather than disconnected slats and floating handrails.
                Beam(top-right,exit-right,.12f);Beam(top+right,exit+right,.12f);
                Beam(top-right+Vector3.up*.9f,exit-right+Vector3.up*.9f,.065f);
                Beam(top+right+Vector3.up*.9f,exit+right+Vector3.up*.9f,.065f);
                int bays=Mathf.Max(1,Mathf.CeilToInt(Vector3.Distance(top,exit)/1.0f));
                for(int i=0;i<=bays;i++)
                {
                    var point=Vector3.Lerp(top,exit,(float)i/bays);
                    Beam(point-right,point-right+Vector3.up*.9f,.065f);
                    Beam(point+right,point+right+Vector3.up*.9f,.065f);
                    if(i<bays)
                    {
                        var end=Vector3.Lerp(top,exit,(float)(i+1)/bays);
                        Beam(point-right,end-right+Vector3.up*.9f,.04f);
                        Beam(point+right,end+right+Vector3.up*.9f,.04f);
                    }
                }
                // Connect the platform to the imported ladder rails with triangular brackets.
                Beam(top-right-ladderAxis*.65f,Vector3.Lerp(top,exit,.25f)-right,.07f);
                Beam(top+right-ladderAxis*.65f,Vector3.Lerp(top,exit,.25f)+right,.07f);
                int slats=Mathf.CeilToInt(Vector3.Distance(top,exit)/.16f);
                for(int i=0;i<=slats;i++){var slat=Vector3.Lerp(top,exit,(float)i/slats);Beam(slat-right,slat+right,.15f);}
                // End posts physically meet the surface and terminate in broad foot plates.
                foreach(int side in new[]{-1,1})
                {
                    var end=exit+right*side;
                    if(Physics.Raycast(end+Vector3.up*.3f,Vector3.down,out var foot,2.5f,mask,QueryTriggerInteraction.Ignore) && !Blocked(foot))
                    {
                        Beam(end,foot.point,.09f);
                        Beam(foot.point-right*.25f+Vector3.up*.035f,foot.point+right*.25f+Vector3.up*.035f,.14f);
                    }
                }
            }
            mesh.SetVertices(vertices);mesh.SetTriangles(triangles,0);mesh.RecalculateNormals();mesh.RecalculateBounds();
            mountOnApproach=true;
            Message="Walk to the ladder opening";
        }
        void Append(Mesh source,Matrix4x4 matrix)
        {
            if(!source)return;
            int offset=vertices.Count;
            foreach(var v in source.vertices)vertices.Add(matrix.MultiplyPoint3x4(v));
            foreach(int t in source.triangles)triangles.Add(offset+t);
        }
        void Beam(Vector3 a,Vector3 b,float width)
        {
            var up=(b-a).normalized;var right=Vector3.Cross(up,Mathf.Abs(up.y)>.95f?Vector3.forward:Vector3.up).normalized*width*.5f;var forward=Vector3.Cross(up,right).normalized*width*.5f;
            int n=vertices.Count;
            vertices.Add(a-right-forward);vertices.Add(a+right-forward);vertices.Add(a+right+forward);vertices.Add(a-right+forward);
            vertices.Add(b-right-forward);vertices.Add(b+right-forward);vertices.Add(b+right+forward);vertices.Add(b-right+forward);
            Face(n,0,3,2,1);Face(n,4,5,6,7);Face(n,0,1,5,4);Face(n,1,2,6,5);Face(n,2,3,7,6);Face(n,3,0,4,7);
        }
        void Face(int n,int a,int b,int c,int d){triangles.Add(n+a);triangles.Add(n+b);triangles.Add(n+c);triangles.Add(n+a);triangles.Add(n+c);triangles.Add(n+d);}
        void OnDisable(){StopTraversal();Stow();}
        void OnDestroy(){if(visual)Destroy(visual);if(mesh)Destroy(mesh);}
    }
}
