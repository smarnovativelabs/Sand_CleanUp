using TMPro;
using UnityEngine;
using UnityEngine.UI;
using static SandstormCleanup.SandHudArt;

namespace SandstormCleanup
{
    public sealed partial class OutpostCampaign
    {
        [Header("Outpost table")]
        public Transform city,indicator;
        Vector3 citySize;
        Quaternion north;
        float liftedAt;
        public const float SiteHeight=-.25f;
        public float liftSeconds=.45f;
        internal void Hover()
        {
            if(!Active && (patch!=shownPatch || (CityComplete && focus.gameObject.activeSelf)))ShowTracked();
            if(!focus.gameObject.activeInHierarchy)return;
            float u=reducedMotion || liftSeconds<=0?1:Mathf.SmoothStep(0,1,(Time.time-liftedAt)/liftSeconds);
            float bob=reducedMotion?0:.01f*Mathf.Sin(Time.time*Mathf.PI*.5f);
            focus.transform.localPosition=Vector3.up*(Mathf.Lerp(SiteHeight-.02f,SiteHeight,u)+bob);
        }
        public MeshFilter focus;
        [SerializeField] ResidentialPreviews residences;
        [SerializeField] SandSurface houses;
        static readonly string[] ChapterLandmarks={"chapter_01.A8","chapter_02.B3","chapter_03.C1","chapter_04.D6"};
        int shownPatch=-1;
        internal string PreviewTitle {get;private set;}
        // The model is a chapter preview. The active job still owns the goal and reward.
        internal Mesh ChapterModel(ContractSite job)
        {
            PreviewTitle=null;
            if(job && (uint)job.Chapter<ChapterLandmarks.Length)
            {
                var site=Find(ChapterLandmarks[job.Chapter]);
                if(site && !site.complete && site.miniature)
                    foreach(var wall in site.landmarks)
                        if(wall && wall.RemainingMass>0)
                        {
                            PreviewTitle=site.title;
                            return site.miniature;
                        }
            }
            if(!job && !FinalPin)return null;
            Vector3 origin=!job?Target:job.zones.Length>0?job.zones[0].centre.position:save.vacuum.truck.machine.transform.position;
            Mesh nearest=null;
            float best=job?90f*90f:float.PositiveInfinity;
            if(residences && houses && houses.RemainingMass>0 && houses.resolution==residences.resolution &&
                houses.GetComponent<MeshFilter>().sharedMesh==residences.source)
            {
                foreach(var home in residences.buildings)
                {
                    if(!home.model || (!job && Sector(Tile(home.centre))!=sector))continue;
                    Vector3 delta=home.centre-origin;
                    delta.y=0;
                    float distance=delta.sqrMagnitude;
                    if(distance>=best)continue;
                    foreach(int i in home.samples)
                    {
                        if(houses.SampleMass(i)<=0)continue;
                        nearest=home.model;
                        best=distance;
                        break;
                    }
                }
            }
            if(nearest)PreviewTitle="Residential building";
            return nearest;
        }
        public Mesh overview;
        [Header("Mission browser")]
        public GameObject board,receipt;
        public MissionPreview preview;
        public Button close,pin,reset,zoomIn,zoomOut,mode,motion;
        public Button[] tabs,cards;
        public TMP_Text chapter,title,brief,status,message;
        ContractSite selected;
        float receiptSeconds;
        internal bool ShowingReward=>receiptSeconds>0;
        internal string ChapterResult {get;private set;}
        internal string ChapterHeading {get;private set;}
        internal ContractSite FinishedChapter {get;private set;}
        void Awake()
        {
            receiptSeconds=0;
            board.SetActive(false);receipt.SetActive(false);focus.gameObject.SetActive(false);
            // The separate city map owns navigation. Keep the authored preview dormant.
            mode.transform.parent.gameObject.SetActive(false);
            preview.gameObject.SetActive(false);
        }
        void BindBoard()
        {
            citySize=city.localScale;north=city.localRotation;
            foreach(var button in board.GetComponentsInChildren<Button>(true))
            {
                var image=button.image;
                if(!image)continue;
                image.color=Color.white;
                var label=Label(button);
                if(!label)continue;
                label.color=button==pin?Amber:Cream;
                label.enableAutoSizing=true;
                label.fontSizeMin=12;label.fontSizeMax=22;
                label.margin=new Vector4(6,1,6,1);
            }
            Label(close).text="Close";
            close.onClick.AddListener(tutorial.LeaveBoard);
            pin.onClick.AddListener(()=>{if(Active)Select(Active);});
            for(int i=0;i<tabs.Length;i++)
            {
                int id=i;
                tabs[i].onClick.AddListener(()=>{
                    foreach(var job in jobs)if(job.Chapter==id){Select(job);break;}
                });
            }
            for(int i=0;i<cards.Length;i++)
            {
                int id=i;
                cards[i].onClick.AddListener(()=>{
                    int n=0;
                    foreach(var job in jobs)if(job.Chapter==selected.Chapter && n++==id){Select(job);break;}
                });
            }
            motion.onClick.AddListener(()=>{
                reducedMotion=!reducedMotion;
                Label(motion).text=reducedMotion?"Motion off":"Motion on";
                save.SaveInBackground();
            });
        }
        Vector2 boardSize;
        void LayoutBoard()
        {
            var area=((RectTransform)board.transform).rect.size;
            if(area==boardSize || area.x<=0 || area.y<=0)return;
            boardSize=area;
            var group=(RectTransform)pin.transform.parent;
            group.anchorMin=group.anchorMax=Center;
            group.anchoredPosition=Vector2.zero;
            group.localScale=Vector3.one*Mathf.Min(1f,area.x/640f,area.y/604f);
        }
        void Update()
        {
            SurveyFrame();
            if(Ready && board.activeSelf)LayoutBoard();
        }
        void ResetBoard()
        {
            receiptSeconds=0;
            board.SetActive(false);receipt.SetActive(false);
            ShowTracked();
        }
        internal void ShowTracked()
        {
            city.localScale=citySize;city.localRotation=north;
            shownPatch=patch;
            var model=tutorial.ShowAssignment?ChapterModel(Active):null;
            bool show=model;
            city.gameObject.SetActive(!show);
            focus.gameObject.SetActive(show);
            if(!show){focus.sharedMesh=overview;return;}
            liftedAt=Time.time;
            focus.sharedMesh=model;
            indicator.gameObject.SetActive(false);
            // Face the inspection camera at the west side of the table.
            focus.transform.localRotation=Quaternion.Euler(0,OutpostTutorial.SiteAzimuth,0);
            focus.transform.localScale=Vector3.one;
        }
        internal void OpenBoard()
        {
            if(!Ready || !tutorial.FirstFinished || !(tutorial.AtTable || tutorial.InspectingSite))return;
            board.SetActive(true);board.transform.SetAsLastSibling();
            LayoutBoard();
            Select(Active?Active:jobs[jobs.Length-1]);
        }
        internal void CloseBoard()
        {
            if(!board.activeSelf)return;
            board.SetActive(false);
            ShowTracked();
        }
        static TMP_Text Label(Button b)=>b.GetComponentInChildren<TMP_Text>(true);
        void Select(ContractSite job)
        {
            selected=job;
            int n=0,done=0;
            foreach(var item in jobs)if(item.Chapter==job.Chapter)
            {
                var button=cards[n++];
                button.gameObject.SetActive(true);
                var label=Label(button);
                label.text=item.Code+(item.complete?"  DONE":item==Active?"  NOW":item.Available?"  OPEN":"  LOCK");
                if(item.complete)done++;
                label.color=item==job?Amber:item.Available || item.complete?Cream:Color.gray;
            }
            chapter.text=chapters[job.Chapter]+"     /     "+done+" of "+n+" complete";
            while(n<cards.Length)cards[n++].gameObject.SetActive(false);
            title.text=job.Code+"   /   "+job.title;
            if(job.rule==ContractSite.Rule.Cleanup)job.Sample(save.burial);
            string state=job.complete?"Complete":job==Active?"Assigned":job.Available?"Pending":"Requires";
            if(!job.complete && !job.Available)
                foreach(var gate in job.requires)if(!gate.complete)state+=" "+gate.Code;
            Vector3 goal=job==Active?Target:job.zones.Length>0?job.zones[0].centre.position:save.vacuum.truck.machine.transform.position;
            float metres=Vector3.Distance(save.player.player.transform.position,goal);
            status.text=$"{state}    /    {metres:N0} m    /    {(job.credited?0:RemainingAward(job)):N0} coins";
            brief.text=job.complete?Story(job):job.objective;
            if(job.NeedsWalkthrough)
                brief.text=job.Code=="C3"?"Clear the bicycle parking area, then check the bikes on foot.":
                    job.Code=="D6"?"Clean the station and grounds, then check the entrance and platform.":"Clean the walkway, then check both ends on foot.";
            if(!job.complete && job.rule==ContractSite.Rule.Cleanup)
                brief.text+=job.NeedsWalkthrough && job.remaining==0
                    ? $"\n{job.Inspection}   •   {job.inspections+1}/{job.InspectionCount}"
                    : $"\n{job.Breakdown}   •   Need 100% of both";
            pin.interactable=Active && job!=Active;
            if(job.complete)status.text=$"Complete   •   {job.reward:N0} coins claimed";
            if(FreeCleaning && job==jobs[jobs.Length-1])
            {
                status.text=CityStatus;
                brief.text=CityComplete?"All four sectors are clean.":"Visit each marked area in E1–E4. Aim at ground or walls within 12 m to vacuum nearby sand.";
            }
            Label(pin).text=Active?"Current "+Active.Code:CityComplete?"All done":"City cleanup";
            Label(motion).text=reducedMotion?"Motion off":"Motion on";
        }
        string Story(ContractSite job)
        {
            return job.story;
        }
        void Celebrate(ContractSite job,int award)
        {
            ShowTracked();
            tutorial.MissionTone(true);
            message.text=$"{job.Code}   /   COMPLETE     +{award:N0} coins\n{Story(job)}";
            bool finished=true;
            foreach(var other in jobs)
                if(other.Chapter==job.Chapter && !other.complete){finished=false;break;}
            FinishedChapter=finished?job:null;
            ChapterHeading=finished?$"{job.Code}   /   Chapter {(char)('A'+job.Chapter)} complete":null;
            ChapterResult=finished ? (award>0?$"+{award:N0} coins":job.title) : null;
            receiptSeconds=3.5f;
        }

        // Share the briefing area with radio subtitles. Only count visible time.
        internal void UpdateReceipt(bool busy)
        {
            bool show=receiptSeconds>0 && !busy;
            if(receipt.activeSelf!=show)receipt.SetActive(show);
            if(!show)return;
            var card=(RectTransform)receipt.transform;
            float width=((RectTransform)card.parent).rect.width;
            float scale=Mathf.Clamp((width-430f)/card.rect.width,.70f,1f);
            float y=width<1100?-292:-257;
            if(!Mathf.Approximately(card.anchoredPosition.y,y))card.anchoredPosition=new Vector2(card.anchoredPosition.x,y);
            if(!Mathf.Approximately(card.localScale.x,scale))card.localScale=Vector3.one*scale;
            receiptSeconds-=Time.deltaTime;
        }
    }
}
