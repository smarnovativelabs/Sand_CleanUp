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
        [SerializeField] string artifactsText="Artifacts   /   Inspect the Edge survey seal";
        [SerializeField] string collectablesText="Collectables   /   Inspect the Bicycle bell";
        [SerializeField] string digText="A1   /   Vacuum the sand off the brass emblem";
        [SerializeField] string briefingText="Return to the table for your first assignment";
        [SerializeField] string returnInsideText="Return to the Outpost entrance";
        [SerializeField] string walkwayText="Head to Artifacts beside Collectables";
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
        const int AcceptedAwaitingGun=15;
        internal int Progress=>stage==Stage.Issue?AcceptedAwaitingGun:legacy && stage<Stage.Archives?-(int)stage:(int)stage;
        internal bool ShowAssignment=>CampaignOpen || stage==Stage.Issue || touring && tourIndex==3;
        internal int Mask {get;private set;}
        internal bool CampaignOpen=>stage>=Stage.Dig;
        internal bool FirstFinished=>stage==Stage.Done;
        internal void FinishFirst(){if(stage==Stage.Dig)Advance();}
        internal void MissionTone(bool win)
        {
            if(win && mainHud)mainHud.Refresh();
            Sound(win?discovery:confirmTone);
        }
        internal bool AtTable=>Inside(eye.position) && eye.position.y<=22 && Planar(eye.position,Table)<tableRange;
        internal void LeaveBoard()=>Close();
        internal bool JobActive=>stage==Stage.Dig;
        internal Vector3 Goal {get;private set;}
        internal bool Modal=>panel && panel.gameObject.activeSelf;
        float nextTick,notifyUntil;
        string notice;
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
            // Old lesson 6 hadn't accepted A1. Lessons 7–12 already had a gun.
            if(progress==AcceptedAwaitingGun)stage=Stage.Issue;
            else if(stage==Stage.Issue)stage=Stage.Table;
            else if(stage>=Stage.Archives && stage<=Stage.Accept)stage=Stage.Dig;
            Mask=mask;
            ApplyEquipment();
            RefreshShelves();
            Project();
            if(stage!=Stage.Done)StageCue();
            nextTick=0;
        }
        internal void RefreshGunRack()
        {
            if(!gunRack)return;
            int equipped=issued ? save.upgrades.VacuumTier : 0;
            for(int tier=1;tier<=3;tier++)
            {
                var model=gunRack.Find("Vacuum "+tier);
                if(model)model.gameObject.SetActive(tier!=equipped);
            }
        }
        void ApplyEquipment()
        {
            issued=legacy || stage>=Stage.Archives;
            save.vacuum.AwaitingIssue=!issued;
            save.vacuum.original.Select(issued);
            RefreshGunRack();
            foreach(string id in new[]{"Workshop","Auto","Tool","Tank","Truck load","Send truck"})
            {
                var control=controls.Find(id);
                if(control)control.gameObject.SetActive(issued);
            }
        }
        void Advance()
        {
            if(stage==Stage.Done)return;
            stage=stage==Stage.Issue || stage==Stage.Table && legacy?Stage.Dig:stage+1;
            if(stage==Stage.Dig)ApplyEquipment();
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
        internal static bool Inside(Vector3 p)=>p.x>18.8f && p.x<33.2f && p.z>251 && p.z<263 && p.y>19;
        bool Facing(Vector3 target)=>Vector3.Dot(eye.forward,(target-eye.position).normalized)>Mathf.Cos(lookCone*Mathf.Deg2Rad);
        static float Planar(Vector3 p,Vector3 q)=>new Vector2(p.x-q.x,p.z-q.z).magnitude;
        Vector2 tutorialArea;
        bool wasModal;

        void FitTutorial()
        {
            var area=((RectTransform)panel.parent).rect.size;
            if(area.x<=0 || area.y<=0 || (area==tutorialArea && Modal==wasModal))return;
            tutorialArea=area;
            wasModal=Modal;
            captions.anchorMin=captions.anchorMax=Modal?Bottom:Top;
            if(Modal)
            {
                // Reserve a radio strip below the tallest (536 unit) briefing card.
                float scale=Mathf.Min(1f,Mathf.Min(area.x/1240f,area.y/730f));
                panel.localScale=Vector3.one*scale;
                // Keep the dimmer full bleed and the cards aligned with the world-space preview.
                panel.sizeDelta=area*(1f/scale-1f);
                captions.localScale=Vector3.one*scale;
                captions.anchoredPosition=new Vector2(0,48*scale);
                return;
            }

            // Fit between District and the top buttons, or use the second row on tablets.
            const float left=450,topRight=385,secondRight=220;
            bool compact=area.x-left-topRight<guide.rect.width*.8f;
            float right=compact?secondRight:topRight;
            bool stacked=area.x-left-right<guide.rect.width*.65f;
            float available=stacked?area.x-320:area.x-left-right;
            guide.localScale=Vector3.one*Mathf.Clamp01(available/guide.rect.width);
            guide.anchoredPosition=stacked?new Vector2(-25,-168):new Vector2((left-right)*.5f,compact?-164:-67);

            float radioWidth=area.x-left-secondRight;
            bool below=compact || radioWidth<captions.rect.width*.8f;
            captions.anchoredPosition=below?new Vector2(-25,-273):new Vector2((left-secondRight)*.5f,-164);
            captions.localScale=Vector3.one*Mathf.Clamp01((below?area.x-380:radioWidth)/captions.rect.width);
        }

        void Update()
        {
            if(!save || save.Opening || Time.timeScale<=0)return;
            FitTutorial();
            if(Modal)
            {
                if(touring)
                {
                    if(Keyboard.current?.eKey.wasPressedThisFrame==true)StepTour();
                    else TickTour();
                }
                else if(Keyboard.current?.escapeKey.wasPressedThisFrame==true)Close();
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
                if(save.campaign && save.campaign.Ready && siteView)
                {
                    UpdateWorld(p);
                    BeginTour();
                    return;
                }
                if(!save.campaign || !siteView)Advance();
            }
            UpdateWorld(p);
            if(TryRecoverFind(p))return;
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
                bool onRamp=Mathf.Abs(p.z-253.48f)<.9f && p.x>22 && p.x<28.5f;
                if(onRamp || upper)
                {
                    target=onRamp || Mathf.Abs(p.z-253.48f)<1.15f && p.x>27.8f?stairBottom.position:stairTop.position;
                    task="Follow the stairs down to the ground floor";
                    if(!onRamp && p.x<28.45f && (p.z>252.68f || p.x<21.4f))
                        target=p.z<252.7f?upperExit.position:upperTurn.position;
                }
                else if(stage==Stage.Archives && p.x<28.75f)
                {
                    target=Archives+Vector3.forward*3.24f;
                    task=walkwayText;
                }
                else if(stage==Stage.Keepsakes && p.x<22.5f && p.z<255.35f)
                    target=lowerTurn.position;
                else if(stage==Stage.Dig){target=Door;task=exitText;}
            }
            if(inside && stage==Stage.Issue)
            {
                if(!upper && Planar(p,Guns)<cupboardRange)Offer("Equipment");
            }
            else if(inside && stage>=Stage.Dig)
            {
                // At the L-shaped corner the other cabinet's centre can be closer.
                // Prefer the shelf the player is facing, including its outer bays.
                float archiveDistance=Planar(p,Archives),collectionDistance=Planar(p,Keepsakes);
                bool towardArchive=-eye.forward.z>Mathf.Abs(eye.forward.x);
                bool towardCollection=eye.forward.x>Mathf.Abs(eye.forward.z);
                bool archive=!upper && p.x>28.45f && archiveDistance<cupboardRange+(towardArchive?1.2f:0);
                bool collection=!upper && collectionDistance<cupboardRange+(towardCollection?1.2f:0);
                if(archive && (!collection || towardArchive || !towardCollection && archiveDistance<collectionDistance))Offer("Artifacts");
                else if(collection)Offer("Collectables");
                else if(!upper && Planar(p,Guns)<cupboardRange)Offer("Equipment");
                else if(AtTable)Offer(CanInspect?"Inspect site":FirstFinished?"Mission board":"City map");
            }
            var campaign=save.campaign;
            if(campaign && campaign.HasPin && !inside)
            {
                target=campaign.Target;
                task=campaign.Guidance;
                if(campaign.CanCheck)Offer(campaign.Action);
            }
            else if(inside && stage==Stage.Done && campaign && campaign.HasPin)
            {target=Door;task=campaign.PinLabel+"   /   Exit the Outpost";}
            bool surveying=campaign && campaign.FinalPending && !campaign.HasPin;
            guide.gameObject.SetActive(surveying || task!="" || Time.time<notifyUntil);
            PointTo(target,task!="");
            // Bearings use the horizontal plane, independent of the vertical aim.
            var local=Quaternion.Inverse(Quaternion.Euler(0,eye.eulerAngles.y,0))*(target-eye.position);
            float angle=Mathf.Atan2(local.x,local.z)*Mathf.Rad2Deg;
            heading.text=Time.time<notifyUntil?notice:surveying?"Scanning remaining city sand…":task;
            bearing.text=task==""?"":$"{(Mathf.Abs(angle)<18?"Ahead":angle>0?"Right":"Left")}   {Mathf.Abs(angle):0}°     /     {Planar(p,target):0} m";
        }
        void Interact()
        {
            if(Modal || save.Opening || save.player.player.input.Blocked)return;
            if(stage==Stage.Flag){Advance();return;}
            if(save.campaign && actionLabel.text==save.campaign.Action && save.campaign.Active)
            {save.campaign.Inspect();nextTick=0;return;}
            Open(actionLabel.text);
        }
    }
}
