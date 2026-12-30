using UnityEngine;
using UnityEngine.EventSystems;
namespace CanEmAll
{
    public sealed class FactoryPunchTouch : MonoBehaviour, IPointerDownHandler, IPointerUpHandler
    {
        public FactoryPlayer player;
        int pointer = int.MinValue;
        public void OnPointerDown(PointerEventData e)
        {
            if (pointer != int.MinValue || player.input.Blocked) return;
            pointer=e.pointerId; player.input.PunchHeld=true; player.Punch();
        }
        public void OnPointerUp(PointerEventData e) { if(e.pointerId==pointer) ResetInput(); }
        void OnDisable()=>ResetInput();
        void OnApplicationFocus(bool focus) { if(!focus) ResetInput(); }
        void OnApplicationPause(bool paused) { if(paused) ResetInput(); }
        void ResetInput() { pointer=int.MinValue; if(player) player.input.PunchHeld=false; }
    }
}
