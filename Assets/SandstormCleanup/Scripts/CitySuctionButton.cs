using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
namespace SandstormCleanup
{
    public sealed class CitySuctionButton : MonoBehaviour,IPointerDownHandler,IPointerUpHandler,IPointerExitHandler
    {
        public VacuumGun gun;
        internal Transform CountdownBackdrop { get; set; }
        Image icon;
        Outline collectOutline;
        [SerializeField] TMPro.TMP_Text actionLabel;
        [SerializeField] Material activeLabelMaterial;
        Material idleLabelMaterial;
        [SerializeField] Sprite suctionInactive, suctionActive, dumpInactive, dumpActive;
        bool showingDump;
        Vector2 labelPosition;
        int? pointer;
        void Awake()
        {
            icon=transform.GetChild(0).GetComponent<Image>();
            collectOutline=icon.GetComponent<Outline>();
            if(actionLabel)
            {
                labelPosition=actionLabel.rectTransform.anchoredPosition;
                idleLabelMaterial=actionLabel.fontSharedMaterial;
            }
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
            if(actionLabel && dump!=showingDump)
                actionLabel.rectTransform.anchoredPosition=labelPosition+(dump?Vector2.down*9f:Vector2.zero);
            showingDump=dump;
            Sprite sprite;
            if(dump)
                sprite=gun.State==VacuumGun.Mode.Dumping?dumpActive:dumpInactive;
            else if(gun.UsingShovel)
                sprite=SandHudArt.Art(Glyph.Dig);
            else
                sprite=gun.State==VacuumGun.Mode.Suction?suctionActive:suctionInactive;
            if(icon.sprite!=sprite)icon.sprite=sprite;
            if(collectOutline)collectOutline.enabled=sprite==suctionInactive;
            if(actionLabel)
            {
                if(dump)
                    actionLabel.text=gun.State==VacuumGun.Mode.Dumping?"DUMPING":"DUMP";
                else if(gun.UsingShovel)
                    actionLabel.text="DIG";
                else
                    actionLabel.text=gun.State==VacuumGun.Mode.Suction?"COLLECTING":"COLLECT";
                bool idle=dump ? gun.State!=VacuumGun.Mode.Dumping :
                    !gun.UsingShovel && gun.State!=VacuumGun.Mode.Suction;
                var material=idle?idleLabelMaterial:activeLabelMaterial;
                if(material && actionLabel.fontSharedMaterial!=material)
                    actionLabel.fontSharedMaterial=material;
                actionLabel.color=idle?new Color32(255,239,203,255):new Color32(56,25,3,255);
            }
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
            // The overlay takes the raycast at 5 without the finger actually lifting.
            // A real pointer-up still releases the hold immediately.
            if(CountdownBackdrop && e.pointerCurrentRaycast.gameObject==CountdownBackdrop.gameObject)return;
            // A dump follows the original press until pointer-up, even outside the button.
            if(!showingDump)OnPointerUp(e);
        }
        void Release(){pointer=null;if(gun)gun.touchHeld=gun.DumpHeld=false;}
        void OnDisable()=>Release();
        void OnApplicationFocus(bool focused){if(!focused)Release();}
    }
}
