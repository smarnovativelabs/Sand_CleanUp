using UnityEngine;

namespace CanEmAll
{
    // Input adapter only. The complete RFPS walker and camera retain authority over movement.
    [DefaultExecutionOrder(-350)]
    public sealed class FactoryRFPSInput : MonoBehaviour
    {
        public FactoryInput source;
        public RFPSFull.InputControl target;
        public RFPSFull.FPSPlayer fps;
        bool moved;
        Vector2 sampledTouch;
        void Awake() { target.externalInput=true; }
        void Update()
        {
            sampledTouch=source.TouchMove;
            target.touchMovement=source.UseTouchControls;
            target.moveX=source.moveX; target.moveY=source.moveY;
            target.lookX=source.lookX; target.lookY=source.lookY;
            bool moving=source.moveX*source.moveX+source.moveY*source.moveY>(target.touchMovement ? 0f : .01f);
            target.movePress=moving&&!moved;target.moveHold=moving;moved=moving;
            target.sprintHold=source.Sprint;
            target.jumpPress=source.ConsumeJump()&&!source.Blocked;
            target.jumpHold=target.jumpPress;
            // FactoryPlayer resolves interaction and melee damage once, at animation contact.
            target.fireHold=target.firePress=target.useHold=target.usePress=false;
            if(fps)fps.menuDisplayed=source.Blocked;
        }
        // UI drag events run after Update. Feed the latest sample to the next physics step.
        void LateUpdate()
        {
            if(!target.touchMovement || sampledTouch.Equals(source.TouchMove)) return;
            Vector2 move=source.Blocked ? Vector2.zero : source.TouchMove;
            target.moveX=move.x; target.moveY=move.y;
            target.sprintHold=!source.Blocked && !source.SprintLocked && source.TouchSprint;
        }
        void OnDisable()
        {
            if(!target)return;
            target.touchMovement=moved=target.moveHold=target.movePress=false;
            target.moveX=target.moveY=target.lookX=target.lookY=0;
            target.sprintHold=target.jumpPress=target.jumpHold=false;
        }
    }
}
