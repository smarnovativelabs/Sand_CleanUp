using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering.Universal;
using CanEmAll;
namespace SandstormCleanup
{
    // City input policy only: the existing RFPS walker still owns locomotion/physics.
    [DefaultExecutionOrder(-375)]
    public sealed class PlayerController : MonoBehaviour
    {
        public FactoryPlayer player;
        public UpgradeManager upgrades;
        public Vector3 spawn;
        public DeepSandBurial burial;
        public VacuumGun vacuum;
        public RescueLadder Ladder {get;private set;}
        RFPSFull.FPSRigidBodyWalker walker;
        float normalJump,normalLimit;
        bool wallJump;
        bool captured=true;
        UniversalAdditionalCameraData reducedShadows;
        float sampleTime;
        int sampleFrames;
        void CheckShadowBudget(bool blocked)
        {
            if(!Application.isMobilePlatform) return;
            if(CityQuality.Level!=CityQuality.Medium)
            {
                RestoreShadows();
                return;
            }
            if(reducedShadows || !player.view) return;
            float dt=Time.unscaledDeltaTime;
            if(blocked || Time.timeScale==0 || dt>.15f)
            {
                sampleTime=0;
                sampleFrames=0;
                return;
            }
            sampleTime+=dt;
            sampleFrames++;
            if(sampleTime<3f) return;
            // Stay on the cheaper path until a profile or scene change to avoid flicker.
            if(sampleFrames<28f*sampleTime)
            {
                var cameraData=player.view.GetUniversalAdditionalCameraData();
                if(cameraData.renderShadows)
                {
                    reducedShadows=cameraData;
                    cameraData.renderShadows=false;
                }
            }
            sampleTime=0;
            sampleFrames=0;
        }
        void RestoreShadows()
        {
            if(reducedShadows) reducedShadows.renderShadows=true;
            reducedShadows=null;
            sampleTime=0;
            sampleFrames=0;
        }
        void Awake()
        {
            walker=player.GetComponent<RFPSFull.FPSRigidBodyWalker>();
            if(walker && burial)walker.sandTerrain=burial.GetComponent<TerrainCollider>();
            // The camera follows the player transform between 50 Hz physics steps.
            // Interpolate the body instead of making the camera chase each discrete step.
            if(player.TryGetComponent<Rigidbody>(out var body))
            {
                body.interpolation=RigidbodyInterpolation.Interpolate;
                if(player.view && player.view.TryGetComponent<RFPSFull.CameraControl>(out var cameraControl))
                    cameraControl.camSmoothSpeed=Mathf.Min(cameraControl.camSmoothSpeed,.025f);
            }
            // Cleanup has neither a health HUD nor a respawn flow. Dropping off
            // excavated sand or a roof must not trigger RFPS combat death.
            if(walker)walker.fallDamageMultiplier=0f;
            Ladder=gameObject.AddComponent<RescueLadder>();
            Ladder.controller=this;
        }
        void Update()
        {
            var input=player.input;var mouse=Mouse.current;var kb=Keyboard.current;
            CheckShadowBudget(input.Blocked);
            // FactoryRFPSInput consumes the queued tap later this frame.
            if(walker && wallJump && !input.JumpQueued && walker.grounded && !walker.jumping)
                RestoreJump();
            if(walker && !wallJump && input.JumpQueued && !input.Blocked && walker.grounded && Ladder && Ladder.FacingLowWall())
            {
                normalJump=walker.jumpSpeed;
                normalLimit=walker.verticalSpeedLimit;
                walker.jumpSpeed=Mathf.Max(normalJump,6.5f);
                walker.verticalSpeedLimit=Mathf.Max(normalLimit,11.5f);
                wallJump=true;
            }
            if(kb!=null&&kb.escapeKey.wasPressedThisFrame)captured=false;
            if(kb!=null&&kb.rKey.wasPressedThisFrame&&!input.Blocked)ReturnToCamp();
            if(mouse!=null&&mouse.leftButton.wasPressedThisFrame&&input.DesktopWorldPointer)captured=true;
            if(!input.UseTouchControls&&captured&&input.CanLook&&mouse!=null&&!mouse.middleButton.isPressed)
            {var d=mouse.delta.ReadValue()*.035f;input.lookX=d.x;input.lookY=d.y;}
            if(!captured&&!input.UseTouchControls){input.lookX=input.lookY=0;}
            if(walker){walker.walkSpeed=upgrades.tool.walkSpeed*upgrades.Stat(3);walker.sprintSpeed=walker.walkSpeed*1.5f;}
            if(walker && walker.grounded && !walker.jumping && !Ladder.IsClimbing && !input.Blocked &&
               !MinerCamp.Contains(player.transform.position))
            {
                lastFooting=player.transform.position;
                footingTime=Time.time;
                hasFooting=true;
            }
            if(player.transform.position.y < -20)Teleport(spawn);
        }
        void LateUpdate(){if(!player.input.UseTouchControls){Cursor.lockState=captured&&player.input.CanLook?CursorLockMode.Locked:CursorLockMode.None;Cursor.visible=Cursor.lockState!=CursorLockMode.Locked;}}
        void RestoreJump()
        {
            if(!wallJump || !walker)return;
            walker.jumpSpeed=normalJump;
            walker.verticalSpeedLimit=normalLimit;
            wallJump=false;
        }
        void OnDisable(){RestoreJump();RestoreShadows();}
        public void Teleport(Vector3 position)
        {
            RestoreJump();
            hasFooting=false;
            player.transform.position=position;var body=player.GetComponent<Rigidbody>();body.position=position;body.linearVelocity=Vector3.zero;
            player.view.GetComponent<RFPSFull.CameraControl>()?.SnapToPlayer();
        }
        Vector3 returnPoint,lastFooting;
        float footingTime;
        bool hasFooting;
        bool RecordReturn()
        {
            var position=player.transform.position;
            // Camera bob and movement over crumbling sand can leave the eye
            // temporarily above the old 2.5 m probe. Probe over the body instead.
            if(walker && walker.grounded)
            {
                returnPoint=position;
                return true;
            }
            if(hasFooting && Time.time-footingTime<2 && (lastFooting-position).sqrMagnitude<100)
            {
                returnPoint=lastFooting;
                return true;
            }
            if(!Physics.Raycast(position+Vector3.up,Vector3.down,out var hit,5f,vacuum.QueryMask,QueryTriggerInteraction.Ignore)
                || hit.normal.y<.6f || hit.collider.GetComponentInParent<OutpostTruck>())return false;
            returnPoint=hit.point+Vector3.up*(player.TryGetComponent<CapsuleCollider>(out var capsule)?capsule.height*.5f-capsule.center.y:1f);
            return true;
        }
        bool hasReturn;
        internal bool CanReturn => hasReturn && MinerCamp.Contains(player.transform.position) &&
            vacuum && vacuum.truck && (vacuum.truck.transform.position-returnPoint).sqrMagnitude>36;
        internal void ReturnToSite()
        {
            if(!CanReturn || player.input.Blocked || Time.timeScale<=0 || (Ladder && Ladder.IsClimbing))return;
            hasReturn=false;
            Teleport(returnPoint);
        }
        public void ReturnToCamp()
        {
            if(vacuum && vacuum.truck && !MinerCamp.Contains(player.transform.position))
            {
                hasReturn=false;
                var job=vacuum.campaign ? vacuum.campaign.Active:null;
                bool atSite=job ? job.rule==ContractSite.Rule.Cleanup || job.rule==ContractSite.Rule.Timetable
                    : vacuum.campaign && vacuum.campaign.FinalPending;
                if(atSite && !(Ladder && Ladder.IsClimbing))
                    hasReturn=RecordReturn();
            }
            if(Ladder){Ladder.StopTraversal();Ladder.Stow();}
            if(vacuum && vacuum.truck){Teleport(spawn);return;}
            var bin=vacuum?vacuum.NearestBin():null;
            var point=bin?bin.transform.position+Vector3.right*3:spawn;
            if(burial)point.y=burial.SurfaceHeight(point)+1.4f;
            if(bin&&Physics.Raycast(point+Vector3.up*80,Vector3.down,out var support,120,vacuum.QueryMask,QueryTriggerInteraction.Ignore))
                point.y=Mathf.Max(point.y,support.point.y+1.4f);
            Teleport(point);
        }
    }
}
