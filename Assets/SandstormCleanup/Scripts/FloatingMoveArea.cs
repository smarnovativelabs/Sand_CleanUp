using CanEmAll;
using UnityEngine;
using UnityEngine.EventSystems;

namespace SandstormCleanup
{
    // A stationary hit area keeps the drag captured while the joystick artwork moves.
    public sealed class FloatingMoveArea : MonoBehaviour, IPointerDownHandler, IDragHandler, IPointerUpHandler, IInitializePotentialDragHandler
    {
        public FactoryTouchArea stick;

        public void OnInitializePotentialDrag(PointerEventData e) => e.useDragThreshold = false;
        public void OnPointerDown(PointerEventData e) => stick.BeginFloatingDrag(e);
        public void OnDrag(PointerEventData e) => stick.OnDrag(e);
        public void OnPointerUp(PointerEventData e) => stick.OnPointerUp(e);
    }
}
