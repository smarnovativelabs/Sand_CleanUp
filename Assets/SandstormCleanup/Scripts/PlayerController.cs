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
        RFPSFull.FPSRigidBodyWalker walker;
        bool captured=true;
        void Awake(){walker=player.GetComponent<RFPSFull.FPSRigidBodyWalker>();}
        void Update()
        {
            var input=player.input;var mouse=Mouse.current;var kb=Keyboard.current;
            if(kb!=null&&kb.escapeKey.wasPressedThisFrame)captured=false;
            if(kb!=null&&kb.rKey.wasPressedThisFrame&&!input.Blocked)ReturnToCamp();
            if(mouse!=null&&mouse.leftButton.wasPressedThisFrame&&input.DesktopWorldPointer)captured=true;
            if(!input.UseTouchControls&&captured&&!input.Blocked&&mouse!=null&&!mouse.middleButton.isPressed)
            {var d=mouse.delta.ReadValue()*.035f;input.lookX=d.x;input.lookY=d.y;}
            if(!captured&&!input.UseTouchControls){input.lookX=input.lookY=0;}
            if(walker){walker.walkSpeed=upgrades.tool.walkSpeed*upgrades.Stat(3);walker.sprintSpeed=walker.walkSpeed*1.5f;}
            if(player.transform.position.y < -20)Teleport(spawn);
        }
        void LateUpdate(){if(!player.input.UseTouchControls){Cursor.lockState=captured&&!player.input.Blocked?CursorLockMode.Locked:CursorLockMode.None;Cursor.visible=Cursor.lockState!=CursorLockMode.Locked;}}
        public void Teleport(Vector3 position)
        {
            player.transform.position=position;var body=player.GetComponent<Rigidbody>();body.position=position;body.linearVelocity=Vector3.zero;
            player.view.GetComponent<RFPSFull.CameraControl>()?.SnapToPlayer();
        }
        public void ReturnToCamp()
        {
            var bin=vacuum?vacuum.NearestBin():null;
            var point=bin?bin.transform.position+Vector3.right*3:spawn;
            if(burial)point.y=burial.SurfaceHeight(point)+1.4f;
            Teleport(point);
        }
    }
}
