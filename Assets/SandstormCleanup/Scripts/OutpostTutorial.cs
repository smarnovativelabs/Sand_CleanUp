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
            PrepareTreasures();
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
        internal void RefreshGunRack(int previewTier=0)
        {
            if(!gunRack)return;
            int equipped=issued && save && save.upgrades ? save.upgrades.VacuumTier : 0;
            for(int tier=1;tier<=3;tier++)
            {
                var model=gunRack.Find("Vacuum "+tier);
                if(model)model.gameObject.SetActive(previewTier>0 ? tier!=previewTier : tier!=equipped);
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
        // Once inside, stepping back onto the landing still leaves the table ahead.
        bool OnLanding(Vector3 p)=>p.y>19 && Mathf.Abs(p.z-Door.z)<1.65f &&
            p.x>=Door.x-2.2f && p.x<=Door.x+.35f;
        bool Facing(Vector3 target)=>Vector3.Dot(eye.forward,(target-eye.position).normalized)>Mathf.Cos(lookCone*Mathf.Deg2Rad);
        static float Planar(Vector3 p,Vector3 q)=>new Vector2(p.x-q.x,p.z-q.z).magnitude;
        Vector2 tutorialArea;
        float lastGuideWidth;
        bool wasModal;

        void FitTutorial()
        {
            var area=((RectTransform)panel.parent).rect.size;
            float guideWidth=((RectTransform)guide.parent).rect.width;
            if(area.x<=0 || area.y<=0 || guideWidth<=0 ||
                (area==tutorialArea && Modal==wasModal && Mathf.Approximately(guideWidth,lastGuideWidth)))return;
            lastGuideWidth=guideWidth;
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
            bool compact=guideWidth-left-topRight<guide.rect.width*.8f;
            float right=compact?secondRight:topRight;
            bool stacked=guideWidth-left-right<guide.rect.width*.65f;
            float available=stacked?guideWidth-320:guideWidth-left-right;
            guide.localScale=Vector3.one*Mathf.Clamp01(available/guide.rect.width);
            guide.anchoredPosition=stacked?new Vector2(-25,-168):new Vector2((left-right)*.5f,compact?-164:-67);

            // Captions are a sibling of Controls, so convert HUD units to safe-area units.
            float hudScale=area.x/guideWidth;
            float radioWidth=guideWidth-left-secondRight;
            bool below=compact || radioWidth<captions.rect.width*.8f;
            captions.anchoredPosition=hudScale*(below?new Vector2(-25,-273):new Vector2((left-secondRight)*.5f,-155));
            captions.localScale=Vector3.one*hudScale*Mathf.Clamp01((below?guideWidth-380:radioWidth)/captions.rect.width);
        }

        void Update()
        {
            if(!save || save.Opening || Time.timeScale<=0){ClearCupboardHover();return;}
            FitTutorial();
            if(Modal)
            {
                ClearCupboardHover();
                if(touring)
                {
                    if(Keyboard.current?.eKey.wasPressedThisFrame==true)StepTour();
                    else TickTour();
                }
                else if(Keyboard.current?.escapeKey.wasPressedThisFrame==true)Close();
                return;
            }
            if(amount>0){ClearCupboardHover();return;}
            if(!controls.gameObject.activeInHierarchy || save.player.player.input.Blocked){ClearCupboardHover();return;}
            if(issued!=save.vacuum.original.Selected)save.vacuum.original.Select(issued);
            if(Time.time>=nextTick)
            {
                nextTick=Time.time+.1f;
                Tick();
            }
            UpdateCupboardHover();
            if(action.gameObject.activeSelf && Keyboard.current?.eKey.wasPressedThisFrame==true)Interact();
        }
        // The landing rail and the parked dumper interrupt the straight line to A1.
        // Only the local guidance changes. The job still samples the actual ramp.
        bool RampExit(Vector3 p,ref Vector3 target,ref string task)
        {
            var foot=approach.position;
            if(p.y>19 && p.x>foot.x-.5f && p.x<=Door.x+.35f && Mathf.Abs(p.z-foot.z)<3)
            {
                target=foot-Vector3.right*2.2f;
                task="A1   /   Go down the Outpost stairs";
                return true;
            }
            var truck=save.vacuum.truck;
            if(!truck)return false;
            var centre=truck.transform.position;
            var delta=p-centre;
            if(Planar(centre,foot)>10 || delta.z < -3 || delta.z>12 || Mathf.Abs(delta.x)>9)return false;
            // Continue straight past the stair rail to the rear. Players already
            // at the cab can stay on that side without crossing the truck.
            float side=delta.x>0 && (delta.z<4 || delta.x>=6.4f)?1:-1;
            bool beside=Mathf.Abs(delta.x)>=6.4f || delta.z<=2;
            target=new Vector3(centre.x+side*8,foot.y,centre.z+(beside?-5:side<0?5:3.6f));
            task="A1   /   Walk around the parked truck";
            return true;
        }
        void Tick()
        {
            Vector3 p=eye.position;
            if(keyHint.gameObject.activeSelf==save.player.player.input.UseTouchControls)
                keyHint.gameObject.SetActive(!save.player.player.input.UseTouchControls);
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
            if(coinFlight || TryRecoverFind(p) || TryTreasure(p))return;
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
                case Stage.Issue:target=Guns;task=issueText.Replace("Collect Gun 1","Claim Standard");break;
                case Stage.Archives:target=Archives;task=artifactsText;break;
                case Stage.Keepsakes:target=Keepsakes;task=collectablesText;break;
                case Stage.Dig:target=Goal;task=digText;break;
                case Stage.Done:break;
                default:target=Table;task=briefingText;break;
            }
            if(stage>=Stage.Table && stage<Stage.Dig && !inside && !(stage==Stage.Table && OnLanding(p)))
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
            if(hoveredShelf>=0)Offer(shelves[hoveredShelf].page);
            if(!inside && stage<Stage.Dig && target==Door && p.y<19.3f &&
               (p.x<approach.position.x-1 || Mathf.Abs(p.z-approach.position.z)>1.1f))
            {
                target=approach.position;
                task="Reach the stairs below the entrance";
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
            bool exiting=stage==Stage.Dig && !inside && RampExit(p,ref target,ref task);
            // At the first bend the last strip can be behind the house. Follow
            // the open pavement around its north corner instead of aiming through it.
            if(!inside && campaign && campaign.Active && campaign.Active.key=="chapter_01.A3" &&
               p.y<5 && p.x>-30 && p.x<-8 && p.z>161 && p.z<175 && target.z<168 &&
               ((target.x<-18 && p.x>-22) || (target.x>=-18 && p.x<-14)) &&
               Physics.Linecast(eye.position,target,out var wall,save.vacuum.QueryMask,QueryTriggerInteraction.Ignore) &&
               (wall.point-target).sqrMagnitude>4)
            {
                float corner=target.x<-18?-23.5f:-12.5f;
                target=new Vector3(p.z<169?p.x:corner,1,171);
                task="A3   /   Follow the pavement around the house";
                exiting=true;
            }
            // The service lane is reached through the alley between the houses.
            // Keep the entrance centred until the player is past both walls.
            if(!inside && campaign && campaign.Active && p.y<5 && p.z>158 && p.z<188 &&
               p.x>-35 && p.x<1 && (campaign.Active.Code=="A5" || campaign.Active.Code=="A6"))
            {
                bool aligned=Mathf.Abs(p.x+23f)<1.5f;
                target=aligned ? new Vector3(-23,1,153) :
                    new Vector3(p.z<168?p.x:-23,1,171);
                task=campaign.Active.Code+(aligned?"   /   Walk through the alley":"   /   Reach the alley entrance");
                if(!aligned && save.vacuum.Stored>save.vacuum.Capacity*.65f)
                    task=campaign.Active.Code+"   /   Unload before entering the alley";
                exiting=true;
            }
            var job=campaign?campaign.Active:null;
            // The western cliff closes the direct approach from the northern slope.
            if(!inside && job && job.Code=="D1" && p.x< -101 && p.z>82 && p.z<145)
            {
                target=new Vector3(-100,1,Mathf.Max(77,p.z-12));
                task="D1   /   Follow the lane beside the cliff";
                exiting=true;
            }
            // The station railing blocks a direct walk from the tracks to the plaza.
            if(!inside && job && (job.Code=="C3" || job.Code=="C4" || (job.Code=="D6" && job.remaining==0) || job.Code=="D7") &&
               !campaign.CanCheck && target.z<30 && p.y<3 && p.z>35 && p.z<49 && p.x>25 && p.x<54)
            {
                if(p.z>41 && p.x<47)target=new Vector3(49,1,45);
                else if(p.z>40)target=new Vector3(49,1,38);
                else if(p.x>42)target=new Vector3(40,1,38);
                else target=new Vector3(36,1,30);
                task=job.Code+"   /   Follow the station side path";
                exiting=true;
            }
            // Keep the marker on the platform side of the train until the east exit.
            if(!inside && job && job.Code=="D6" && !campaign.CanCheck)
            {
                if(job.remaining>0 && target.x>46 && p.x>13 && p.x<41 && p.z>41 && p.z<54 && p.y<5)
                {
                    target=new Vector3(44,2,51);
                    task="D6   /   Follow the platform east";
                    exiting=true;
                }
                else if(job.remaining==0 && job.inspections==1 && p.z<41 && p.x>23 && p.x<52)
                {
                    target=p.z<36?new Vector3(39,1,38):p.x<47?new Vector3(49,1,38):new Vector3(49,1,45);
                    task="D6   /   Follow the station side path";
                    exiting=true;
                }
            }
            // The crossing overlaps a row of houses. Approach the open west pavement
            // via the lane north of the houses before aiming at the remaining strip.
            if(!inside && job && job.Code=="B1" && p.x>-36 && p.z>27 && p.z<125 && p.y<18)
            {
                bool east=p.x>-22 && p.z<47;
                target=east?new Vector3(-18,1,50):new Vector3(-39,1,50);
                task=east?"B1   /   Go around the houses":"B1   /   Reach the crossing from the west";
                exiting=true;
            }
            if(!inside && job && (job.Code=="A7" || job.Code=="A8") &&
               ParliamentCorner(job.Code,p,ref target,ref task))exiting=true;
            if(!inside && !exiting && job && job.Chapter>0 && job.remaining>0 &&
               job.rule==ContractSite.Rule.Cleanup && Planar(p,target)>save.vacuum.Radius &&
               job.TryCorner(p,ref target,ref task))exiting=true;
            var gun=save.vacuum;
            if(!inside && !exiting && gun.TooClose && job && job.rule!=ContractSite.Rule.Cleanup &&
               job.remaining>0 && !gun.TankFull)
                task=job.Code+"   /   Step back and aim at the marker";
            if(!exiting && !inside && job && job.rule==ContractSite.Rule.Cleanup && job.remaining>0)
            {
                string hint=SiteHint(job,gun,p,target);
                if(hint!=null)
                    task=job.LastPatch && !gun.TankFull && gun.State!=VacuumGun.Mode.Dumping
                        ? $"{job.Code}  /  Last {(job.groundLeft>0?"ground":"surface")} patch  /  {hint}"
                        : $"{job.Code}   /   {hint}";
            }
            bool surveying=campaign && campaign.FinalPending && !campaign.HasPin;
            guide.gameObject.SetActive(surveying || task!="" || Time.time<notifyUntil);
            // Bearings use the horizontal plane, independent of the vertical aim.
            var local=Quaternion.Inverse(Quaternion.Euler(0,eye.eulerAngles.y,0))*(target-eye.position);
            float angle=Mathf.Atan2(local.x,local.z)*Mathf.Rad2Deg;
            bool walking=stage!=Stage.Flag && (stage<Stage.Dig || inside || exiting);
            float distance=Planar(p,target);
            bool sending=!inside && campaign && campaign.Active && campaign.Active.rule==ContractSite.Rule.Sale &&
                gun.truck && gun.truck.Cargo>0 && gun.Stored<=0;
            // Keep the next chapter's objective off the HUD during the ending radio and receipt.
            if(!inside && campaign && campaign.ShowingReward && campaign.ChapterResult!=null &&
               !gun.TankFull && gun.State!=VacuumGun.Mode.Dumping)
            {
                PointTo(target,false,false);
                heading.text=campaign.ChapterHeading;
                bearing.text=campaign.receipt.activeSelf?campaign.FinishedChapter.title:campaign.ChapterResult;
                return;
            }
            if(!inside && campaign && campaign.CanCheck && job && action.gameObject.activeSelf)
            {
                PointTo(target,false,true);
                heading.text=task;
                bearing.text="Use the button below";
                return;
            }
            PointTo(target,task!="" && !sending,walking);
            heading.text=Time.time<notifyUntil?notice:surveying?"Scanning remaining city sand…":
                exiting && gun.truck && (gun.TankFull || gun.State==VacuumGun.Mode.Dumping)?(MinerCamp.Contains(p)?"Camp intake":"Truck transfer"):task;
            bearing.text=task==""?"":gun.truck && (gun.TankFull || gun.State==VacuumGun.Mode.Dumping)
                ? TransferPrompt(gun,p)
                :sending?(gun.truck.CanSend?"Tap Empty Truck":"Delivery in progress"):stage==Stage.Move
                ? $"Walk   /   {Mathf.Max(1,Mathf.CeilToInt(walkMetres-Planar(p,start)))} m remaining"
                :walking && !exiting
                ? $"{(target==Door?(inside && stage>=Stage.Dig?"Exit":"Entrance"):target==Guns?"Gun cupboard":target==Table?"Map table":"Distance")}   /   {Mathf.Max(1,Mathf.RoundToInt(distance))} m"
                : $"{(Mathf.Abs(angle)<18?"Ahead":angle>0?"Right":"Left")}   {Mathf.Abs(angle):0}°     /     {distance:0} m";
        }
        // Run on the tutorial tick, after the hand-authored route and inspection hints.
        string SiteHint(ContractSite job,VacuumGun gun,Vector3 player,Vector3 target)
        {
            if(gun.State==VacuumGun.Mode.Dumping)return "Unloading";
            if(gun.TankFull)return "Unload tank";
            if(gun.TooClose)return "Step back and aim at marker";
            if(gun.State==VacuumGun.Mode.Suction && gun.RemovedLastStroke>0)return "Keep vacuuming";

            // Use the equipped nozzle's reach and projected brush footprint.
            Vector3 delta=target-player;
            float range=gun.Range;
            if(delta.sqrMagnitude>range*range)return job.LastPatch?"Move closer":null;
            if(Physics.Linecast(player,target,out var hit,gun.QueryMask,QueryTriggerInteraction.Ignore)
                && (hit.point-target).sqrMagnitude>9)
            {
                if(hit.collider.TryGetComponent<DeepSandBurial>(out var sand))
                    return sand.HasSandAt(hit.point)?"Clear sand toward marker":"Move closer";
                Vector3 gap=target-hit.point;
                float depth=Vector3.Dot(gap,gun.BrushAxis(delta));
                if(!gun.UsingShovel && gap.x*gap.x+gap.z*gap.z+depth*depth<=gun.Radius*gun.Radius &&
                   job.Contains(hit.point,.25f) && hit.collider.TryGetComponent<SandSurface>(out _))
                    return "Vacuum the near side";
                if((job.Code=="D1" || job.Code=="D5") && job.landmarks.Length>0 &&
                   hit.transform==job.landmarks[0].transform)return "Go around the train";
                return "Go around the obstacle";
            }
            if(!job.LastPatch)return null;
            float elevation=Mathf.Atan2(delta.y,Mathf.Max(.1f,Planar(player,target)))*Mathf.Rad2Deg;
            return elevation>12?"Aim up":elevation<-12?"Aim down":"Aim at marker";
        }

        string TransferPrompt(VacuumGun gun,Vector3 p)
        {
            if(gun.State==VacuumGun.Mode.Dumping)return "Unloading…";
            if(gun.DumpTarget)return gun.DumpTarget==gun.truck.machine?"Hold to sell at intake":"Hold to load truck";
            if(MinerCamp.Contains(p))return "Aim at the intake tray";
            if(gun.truck.Waiting)return "Route blocked  /  Use Camp intake";
            if(gun.truck.CanLoad && Vector3.Distance(gun.truck.transform.position,p)>gun.Range)
                return "Truck approaching  /  Or use Camp";
            return gun.truck.CanLoad?"Move closer and aim at truck":"Use Camp  /  Sell at intake";
        }

        // Route round the outside of Parliament before directing the player
        // at a distant patch behind its walls. Close shots retain the true pin.
        bool ParliamentCorner(string code,Vector3 p,ref Vector3 target,ref string task)
        {
            if(Planar(p,target)<=save.vacuum.Range)return false;
            Vector3 corner;
            if(p.z>113 && p.z<226)
            {
                if(p.x<-12 && p.z>135)
                    corner=new Vector3(-7,1,139);
                else if(p.x<-12)
                    corner=new Vector3(-7,1,113);
                else corner=new Vector3(-7,1,code=="A7"?71:109);
            }
            else if(code=="A7" && p.z>76 && p.z<=113)
                corner=new Vector3(p.x< -42?-76:-7,1,71);
            else if(code=="A8" && ((p.z<86 && target.z>102) || (p.z>99 && target.z<78)))
            {
                // Cross between facades via a side road, even for a target straight ahead.
                bool rear=target.z>102;
                float side=p.x<-42?-76:-6;
                bool outside=p.x<-73 || p.x>-9;
                float lane=outside?(rear?109:70):(rear?72:108);
                corner=new Vector3(side,1,lane);
                target=corner;
                task=outside?(rear?"A8  /  Follow the side road to the rear":"A8  /  Follow the side road to the steps"):
                    (side< -42?"A8  /  Go around the west corner":"A8  /  Go around the east corner");
                return true;
            }
            else if(code=="A8" && p.z>=72 && p.z<=105 && Mathf.Abs(p.x-target.x)>20)
            {
                // Once on a side road, stay on course past the midpoint.
                // Turning back to the nearest lane here would reverse the previous pin.
                float lane=(p.x<-73 || p.x>-9 ? target.z>89 : p.z>89)?108:70;
                corner=new Vector3(p.x,1,lane);
            }
            else if(code=="A8" && (p.z>105 || p.z<72) && Mathf.Abs(p.x-target.x)>18)
                corner=new Vector3(target.x,1,p.z>105?108:70);
            else return false;
            if(Planar(p,corner)<2)return false;
            target=corner;
            task=code+(corner.z>110?"  /  Follow the road east":corner.z>90?"  /  Follow the rear lane":"  /  Follow the road to the steps");
            return true;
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
