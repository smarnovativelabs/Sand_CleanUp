using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.EventSystems;

namespace CanEmAll
{
    [DefaultExecutionOrder(-400)]
    public sealed class FactoryInput : MonoBehaviour
    {
        public float moveX, moveY, lookX, lookY;
        public bool Blocked, Sprint;
        public bool LadderMounted {get;set;}
        public float LadderMoveY {get;private set;}
        /// <summary>Set by the player while out of stamina; suppresses sprint for every consumer (RFPS walker, hands).</summary>
        public bool SprintLocked;
        public float touchSensitivity = .035f;
        public Vector2 TouchMove;
        Vector2 pendingLook;
        bool jump;
        public bool JumpQueued => jump;
        FactoryPlayer owner;
        void Awake(){owner=GetComponent<FactoryPlayer>();}
        public bool CanLook => !Blocked || LadderMounted || (owner && owner.session && owner.session.LiftLookAllowed);
        public bool TouchSprint;
        public bool PunchHeld;
        public bool previewTouchControls;
        public bool UseTouchControls => Application.isMobilePlatform || previewTouchControls;
        public bool DesktopWorldPointer => !UseTouchControls &&
            (EventSystem.current == null || !EventSystem.current.IsPointerOverGameObject());
        public void AddLook(Vector2 delta) => pendingLook += delta;
        public void Jump() => jump = true;
        public bool ConsumeJump() { bool value = jump; jump = false; return value; }
        void Update()
        {
            var kb = Keyboard.current;
            var mouse = Mouse.current;
            Vector2 move = TouchMove;
            if (kb != null)
            {
                move += new Vector2((kb.dKey.isPressed ? 1 : 0) - (kb.aKey.isPressed ? 1 : 0),
                    (kb.wKey.isPressed ? 1 : 0) - (kb.sKey.isPressed ? 1 : 0));
                if (kb.spaceKey.wasPressedThisFrame) jump = true;
            }
            move = Vector2.ClampMagnitude(move, 1);
            LadderMoveY = LadderMounted ? move.y : 0;
            moveX = Blocked ? 0 : move.x; moveY = Blocked ? 0 : move.y;
            Sprint = !Blocked && !SprintLocked && (TouchSprint || (kb != null && kb.leftShiftKey.isPressed));
            Vector2 look = pendingLook * touchSensitivity;
            pendingLook = Vector2.zero;
            if (DesktopWorldPointer && mouse != null && mouse.middleButton.isPressed)
                look += mouse.delta.ReadValue() * .035f;
            lookX = CanLook ? look.x : 0; lookY = CanLook ? look.y : 0;
        }
        void LateUpdate()
        {
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
        }
        void OnApplicationFocus(bool focus) { if (!focus) ResetTouch(); }
        void OnApplicationPause(bool paused) { if (paused) ResetTouch(); }
        void OnDisable() => ResetTouch();
        public void ResetTouch() { if(owner && owner.vacuum){owner.vacuum.TouchSuck=false;owner.vacuum.TouchFire=false;} TouchMove = pendingLook = Vector2.zero; LadderMoveY=0; moveX = moveY = lookX = lookY = 0; TouchSprint = jump = PunchHeld = false; }
    }
}
