using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
namespace SandstormCleanup
{
    public sealed class CitySuctionButton : MonoBehaviour,IPointerDownHandler,IPointerUpHandler,IPointerExitHandler
    {
        public VacuumGun gun;
        Image icon;
        Sprite suction;
        bool showingDump;
        int? pointer;
        void Awake()
        {
            icon=transform.GetChild(0).GetComponent<Image>();
            suction=icon.sprite==SandHudArt.Art(Glyph.Dig)?SandHudArt.Art(Glyph.Suck):icon.sprite;
        }
        void Update()
        {
            bool dump=gun.DumpTarget;
            showingDump=dump;
            var sprite=dump?SandHudArt.Art(Glyph.Dump):gun.UsingShovel?SandHudArt.Art(Glyph.Dig):suction;
            if(icon.sprite!=sprite)icon.sprite=sprite;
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
