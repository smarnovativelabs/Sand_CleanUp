using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
namespace SandstormCleanup
{
    public sealed class CitySuctionButton : MonoBehaviour,IPointerDownHandler,IPointerUpHandler,IPointerExitHandler
    {
        public VacuumGun gun;
        Image icon;
        [SerializeField] Sprite suctionInactive, suctionActive, dumpInactive, dumpActive;
        bool showingDump;
        int? pointer;
        void Awake()
        {
            icon=transform.GetChild(0).GetComponent<Image>();
            // Older procedurally built HUDs have no assigned state sprites.
            if(!suctionInactive)suctionInactive=SandHudArt.Art(Glyph.Suck);
            if(!suctionActive)suctionActive=suctionInactive;
            if(!dumpInactive)dumpInactive=Resources.Load<Sprite>("SandUnload");
            if(!dumpActive)dumpActive=dumpInactive;
            icon.preserveAspect=true;
        }
        void Update()
        {
            bool dump=gun.DumpTarget;
            showingDump=dump;
            Sprite sprite;
            if(dump)
                sprite=gun.State==VacuumGun.Mode.Dumping?dumpActive:dumpInactive;
            else if(gun.UsingShovel)
                sprite=SandHudArt.Art(Glyph.Dig);
            else
                sprite=gun.State==VacuumGun.Mode.Suction?suctionActive:suctionInactive;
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
