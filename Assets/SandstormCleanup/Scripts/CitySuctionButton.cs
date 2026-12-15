using UnityEngine;
using UnityEngine.EventSystems;
using TMPro;
namespace SandstormCleanup
{
    public sealed class CitySuctionButton : MonoBehaviour,IPointerDownHandler,IPointerUpHandler,IPointerExitHandler
    {
        public VacuumGun gun;
        TMP_Text label;
        bool showingDump;
        int? pointer;
        void Awake()=>label=GetComponentInChildren<TMP_Text>();
        void Update()
        {
            bool dump=gun.DumpTarget;
            showingDump=dump;
            string action=dump?"DUMP":gun.UsingShovel?"DIG":"SUCK";
            if(label.text!=action)label.text=action;
        }
        public void OnPointerDown(PointerEventData e)
        {
            if(pointer.HasValue || e.button!=PointerEventData.InputButton.Left || showingDump!=(bool)gun.DumpTarget)return;
            pointer=e.pointerId;
            if(showingDump)gun.DumpHeld=gun.Stored>0;
            else gun.touchHeld=true;
        }
        public void OnPointerUp(PointerEventData e){if(pointer==e.pointerId)Release();}
        public void OnPointerExit(PointerEventData e)
        {
            // A dump follows the original press until pointer-up, even outside the button.
            if(!showingDump)OnPointerUp(e);
        }
        void Release(){pointer=null;if(gun)gun.touchHeld=gun.DumpHeld=false;}
        void OnDisable()=>Release();
        void OnApplicationFocus(bool focused){if(!focused)Release();}
    }
}
