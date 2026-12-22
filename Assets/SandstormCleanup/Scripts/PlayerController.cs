using UnityEngine;
using UnityEngine.InputSystem;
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
        void Awake()
        {
            walker=player.GetComponent<RFPSFull.FPSRigidBodyWalker>();
            // Cleanup has neither a health HUD nor a respawn flow. Dropping off
            // excavated sand or a roof must not trigger RFPS combat death.
            if(walker)walker.fallDamageMultiplier=0f;
            Ladder=gameObject.AddComponent<RescueLadder>();
            Ladder.controller=this;
        }
        void Update()
        {
            var input=player.input;var mouse=Mouse.current;var kb=Keyboard.current;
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
        void OnDisable()=>RestoreJump();
        public void Teleport(Vector3 position)
        {
            RestoreJump();
            player.transform.position=position;var body=player.GetComponent<Rigidbody>();body.position=position;body.linearVelocity=Vector3.zero;
            player.view.GetComponent<RFPSFull.CameraControl>()?.SnapToPlayer();
        }
        public void ReturnToCamp()
        {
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
