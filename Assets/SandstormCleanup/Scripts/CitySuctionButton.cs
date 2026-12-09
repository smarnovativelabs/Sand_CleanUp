using UnityEngine;
using UnityEngine.EventSystems;
namespace SandstormCleanup
{
    public sealed class CitySuctionButton : MonoBehaviour,IPointerDownHandler,IPointerUpHandler,IPointerExitHandler
    {
        public VacuumGun gun;
        public void OnPointerDown(PointerEventData e)=>gun.touchHeld=true;
        public void OnPointerUp(PointerEventData e)=>gun.touchHeld=false;
        public void OnPointerExit(PointerEventData e)=>gun.touchHeld=false;
        void OnDisable(){if(gun)gun.touchHeld=false;}
    }
}
