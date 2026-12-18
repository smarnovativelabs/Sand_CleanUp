using UnityEngine;
using UnityEngine.InputSystem;
using static SandstormCleanup.SandHudArt;

namespace SandstormCleanup
{
    [DefaultExecutionOrder(500)]
    public sealed partial class OutpostTutorial : MonoBehaviour
    {
        // Numeric values are saved. Zero is a pre-tutorial save.
        enum Stage { Move=1, Flag, Door, Enter, Table, Issue, Archives, Keepsakes, Rotate, Base, Ramp, Accept, Dig, Done }
        Stage stage;
        SaveSystem save;
        Transform eye;
        Vector3 start;
        [Header("Interaction anchors")]
        [SerializeField] Transform approach,flag,entrance,gunRack,archiveRack,keepsakeRack;
        [SerializeField] Transform stairBottom,stairTop,upperTurn,upperExit,lowerTurn;
        [SerializeField,Min(.2f)] float walkMetres=3,tableRange=3.15f,cupboardRange=2.65f;
        [SerializeField,Range(5,80)] float lookCone=30;
        [SerializeField,Min(0)] int reward=3000;
        [Header("Objective text")]
        [SerializeField] string moveText="Walk 3 m from the truck   /   Joystick or WASD";
        [SerializeField] string lookText="Drag to look at the Edge flag";
        [SerializeField] string turnText="Turn to face the Outpost entrance";
        [SerializeField] string enterText="Climb the steps and enter the Outpost";
        [SerializeField] string tableText="Approach the city hologram";
        [SerializeField] string issueText="Equipment cupboard   /   Collect Gun 1";
        [SerializeField] string artifactsText="Artifacts upstairs   /   Inspect AR01";
        [SerializeField] string collectablesText="Collectables downstairs   /   Inspect CL07";
        [SerializeField] string digText="A1   /   Vacuum the sand off the brass emblem";
        [SerializeField] string briefingText="Return to the table for your first assignment";
        [SerializeField] string returnInsideText="Return to the Outpost entrance";
        [SerializeField] string walkwayText="Follow the upper walkway to Artifacts";
        [SerializeField] string exitText="A1   /   Exit the Outpost and follow the ramp";
        Vector3 Table=>projectionOrigin;
        Vector3 Door=>entrance.position;
        Vector3 Guns=>gunRack.position;
        Vector3 Archives=>archiveRack.position;
        Vector3 Keepsakes=>keepsakeRack.position;
        Vector3 Flag=>flag.position;
        Vector3 projectionOrigin;
        Quaternion mapNorth;
        void Awake()
        {
            enabled=false;
            captions.gameObject.SetActive(false);
            specimen.gameObject.SetActive(false);
            world.gameObject.SetActive(false);
            lessonHud.gameObject.SetActive(false);
            panel.gameObject.SetActive(false);
        }
        internal int Progress=>legacy && stage<Stage.Archives?-(int)stage:(int)stage;
        internal int Mask {get;private set;}
        internal bool CampaignOpen=>stage>=Stage.Dig;
        internal bool FirstFinished=>stage==Stage.Done;
        internal void FinishFirst(){if(stage==Stage.Dig)Advance();}
        internal void MissionTone(bool win)=>Sound(win?discovery:confirmTone);
        internal bool AtTable=>Inside(eye.position) && eye.position.y<=22 && Planar(eye.position,Table)<tableRange;
        internal void LeaveBoard()=>Close();
        internal bool JobActive=>stage==Stage.Dig;
        internal Vector3 Goal {get;private set;}
        internal bool Modal=>panel && panel.gameObject.activeSelf;
        float nextTick,notifyUntil;
        string notice;
        int pickup=-1;
        bool issued,legacy;
        internal void Initialize(SaveSystem owner)
        {
            save=owner;
            eye=owner.player.player.view.transform;
            start=save.player.spawn;
            Goal=emblem.position;
            projectionOrigin=projection.position;
            mapNorth=projection.localRotation;
            foreach(var item in items)
            {
                item.site=item.field.position;
                item.depth=Mathf.Max(0,save.burial.SurfaceHeight(item.site)-item.site.y);
                item.field.gameObject.SetActive(false);
                item.display=item.slot.sharedMaterial;
            }
            glint.gameObject.SetActive(false);
            world.gameObject.SetActive(true);
            lessonHud.gameObject.SetActive(true);
            BindUI();
            PreparePresentation();
            enabled=true;
            Restore(1,0);
        }
        internal void Restore(int progress,int mask)
        {
            if(Modal)Close();
            ClearMissionRadio();
            legacy=progress==0 || progress<0;
            stage=progress==0?Stage.Table:(Stage)Mathf.Clamp(Mathf.Abs(progress),1,(int)Stage.Done);
            // Preserve old save indices while bypassing the retired acceptance step.
            if(stage==Stage.Accept)stage=Stage.Dig;
            Mask=mask;
            ApplyEquipment();
            RefreshShelves();
            Project();
            if(stage!=Stage.Done)StageCue();
            nextTick=0;
        }
        void ApplyEquipment()
        {
            issued=legacy || stage>=Stage.Archives;
            save.vacuum.AwaitingIssue=!issued;
            save.vacuum.original.Select(issued);
            foreach(string id in new[]{"Workshop","Auto","Tool","Tank","Truck load","Send truck"})
            {
                var control=controls.Find(id);
                if(control)control.gameObject.SetActive(issued);
            }
        }
        void Advance()
        {
            if(stage==Stage.Done)return;
            stage=stage==Stage.Ramp?Stage.Dig:stage+1;
            if(stage==Stage.Archives)ApplyEquipment();
            Project();
            StageCue();
            save.SaveInBackground();
            nextTick=0;
        }
        void Notify(string message)
        {
            notice=message;
            notifyUntil=Time.time+4;
        }
        bool Inside(Vector3 p)=>p.x>18.8f && p.x<33.2f && p.z>251 && p.z<263 && p.y>19;
        bool Facing(Vector3 target)=>Vector3.Dot(eye.forward,(target-eye.position).normalized)>Mathf.Cos(lookCone*Mathf.Deg2Rad);
        static float Planar(Vector3 p,Vector3 q)=>new Vector2(p.x-q.x,p.z-q.z).magnitude;
        Vector2 authoredGuide;
        float lastGuideWidth=-1;
        void FitGuide()
        {
            float width=lessonHud.rect.width;
            if(Mathf.Approximately(lastGuideWidth,width))return;
            if(lastGuideWidth<0)authoredGuide=guide.anchoredPosition;
            lastGuideWidth=width;
            // Reserve the district and action buttons at the top on narrow safe areas.
            var position=authoredGuide;
            float right=385;
            if(width<450+right+guide.rect.width)
            {
                position.y=-160;
                right=225;
            }
            position.x=(450-right)*.5f;
            guide.localScale=Vector3.one*Mathf.Clamp((width-450-right)/guide.rect.width,.55f,1f);
            guide.anchoredPosition=position;
        }

        void Update()
        {
            if(!save || save.Opening || Time.timeScale<=0)return;
            FitGuide();
            if(Modal)
            {
                if(Keyboard.current?.escapeKey.wasPressedThisFrame==true)Close();
                return;
            }
            if(amount>0)return;
            if(!controls.gameObject.activeInHierarchy || save.player.player.input.Blocked)return;
            if(issued!=save.vacuum.original.Selected)save.vacuum.original.Select(issued);
            if(Time.time>=nextTick)
            {
                nextTick=Time.time+.1f;
                Tick();
            }
            if(action.gameObject.activeSelf && Keyboard.current?.eKey.wasPressedThisFrame==true)Interact();
        }
        void Tick()
        {
            Vector3 p=eye.position;
            bool inside=Inside(p);
            bool upper=p.y>22;
            if(stage==Stage.Move)
            {
                Trail();
                if(Planar(p,start)>=walkMetres)Advance();
            }
            else if(stage==Stage.Flag && Facing(Flag))Advance();
            else if(stage==Stage.Door && (Facing(Door)||inside))Advance();
            else if(stage==Stage.Enter && inside && !upper)Advance();
            else if(stage==Stage.Table && inside && !upper && Planar(p,Table)<tableRange)
            {
                if(legacy)stage=Stage.Issue;
                Advance();
                if(legacy)Notify("Equipment registered. Inspect the Artifacts upstairs.");
            }
            UpdateWorld(p);
            if(save.campaign)save.campaign.Tick(p);
            action.gameObject.SetActive(false);
            Vector3 target=Door;
            string task="";
            switch(stage)
            {
                case Stage.Move: target=approach.position;task=moveText;break;
                case Stage.Flag:target=Flag;task=lookText;Offer("Locate flag");break;
                case Stage.Door:task=turnText;break;
                case Stage.Enter:task=enterText;break;
                case Stage.Table:target=Table;task=tableText;break;
                case Stage.Issue:target=Guns;task=issueText;break;
                case Stage.Archives:target=Archives;task=artifactsText;break;
                case Stage.Keepsakes:target=Keepsakes;task=collectablesText;break;
                case Stage.Dig:target=Goal;task=digText;break;
                case Stage.Done:break;
                default:target=Table;task=briefingText;break;
            }
            if(stage>=Stage.Table && stage<Stage.Dig && !inside)
            {
                target=Door;task=returnInsideText;
            }
            else if(inside && stage>=Stage.Table && stage!=Stage.Done)
            {
                bool up=stage==Stage.Archives;
                bool onRamp=Mathf.Abs(p.z-253.48f)<.9f && p.x>22 && p.x<28.5f;
                if(onRamp || up!=upper)
                {
                    bool nearRamp=onRamp || Mathf.Abs(p.z-253.48f)<1.15f && (up?p.x<22.5f:p.x>27.8f);
                    target=up
                        ? nearRamp?stairTop.position:stairBottom.position
                        : nearRamp?stairBottom.position:stairTop.position;
                    task=up?"Take the inside stairs up to Artifacts":"Follow the stairs down to the ground floor";
                    if(!up && !onRamp && p.x<28.45f && (p.z>252.68f || p.x<21.4f))
                    {
                        target=upperTurn.position;
                        if(p.z<252.7f)target=upperExit.position;
                    }
                    if(up && !onRamp && p.x>22.5f)target=lowerTurn.position;
                }
                else if(up && p.x>21.65f)
                {
                    // Clear the railing before turning along the upper walkway.
                    target=p.x>27.8f && p.z>252.25f?upperExit.position:upperTurn.position;
                    task=walkwayText;
                }
                else if(stage==Stage.Keepsakes && p.x<22.5f && p.z<255.35f)
                    target=lowerTurn.position;
                else if(stage==Stage.Dig){target=Door;task=exitText;}
            }
            if(pickup>=0 && issued)Offer("Recover "+items[pickup].code);
            else if(inside && stage>=Stage.Issue)
            {
                if(upper && Planar(p,Archives)<cupboardRange)Offer("Artifacts");
                else if(!upper && Planar(p,Keepsakes)<cupboardRange)Offer("Collectables");
                else if(!upper && Planar(p,Guns)<cupboardRange)Offer("Equipment");
                else if(AtTable)Offer(FirstFinished?"Mission board":"City map");
            }
            var campaign=save.campaign;
            if(campaign && campaign.HasPin && !inside)
            {
                target=campaign.Target;
                task=campaign.Guidance;
                if(campaign.CanCheck && pickup<0)Offer(campaign.Action);
            }
            else if(inside && stage==Stage.Done && campaign && campaign.HasPin)
            {target=Door;task=campaign.PinLabel+"   /   Exit the Outpost";}
            guide.gameObject.SetActive(task!="" || Time.time<notifyUntil);
            // A nearby find has its own Recover button. Keep the mission bearing
            // and arrow on the objective named in the heading.
            if(pickup>=0 && issued && (!campaign || !campaign.HasPin))target=items[pickup].field.position;
            PointTo(target,task!="" || pickup>=0 && issued);
            // Bearings use the horizontal plane, independent of the vertical aim.
            var local=Quaternion.Inverse(Quaternion.Euler(0,eye.eulerAngles.y,0))*(target-eye.position);
            float angle=Mathf.Atan2(local.x,local.z)*Mathf.Rad2Deg;
            heading.text=Time.time<notifyUntil?notice:task;
            bearing.text=task==""?"":$"{(Mathf.Abs(angle)<18?"Ahead":angle>0?"Right":"Left")}   {Mathf.Abs(angle):0}°     /     {Planar(p,target):0} m";
        }
        void Interact()
        {
            if(Modal || save.Opening || save.player.player.input.Blocked)return;
            if(stage==Stage.Flag){Advance();return;}
            if(pickup>=0 && issued)
            {
                int i=pickup;
                pickup=-1;
                Mask|=1<<i;
                items[i].field.gameObject.SetActive(false);
                RefreshShelves();
                Reveal(i);
                save.SaveInBackground();
                nextTick=0;
                return;
            }
            if(save.campaign && actionLabel.text==save.campaign.Action && save.campaign.Active)
            {save.campaign.Inspect();nextTick=0;return;}
            Open(actionLabel.text);
        }
    }
}
