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
        public float liftSeconds=.45f;
        internal void Hover()
        {
            if(!focus.gameObject.activeInHierarchy)return;
            float u=reducedMotion || liftSeconds<=0?1:Mathf.SmoothStep(0,1,(Time.time-liftedAt)/liftSeconds);
            float bob=reducedMotion?0:.01f*Mathf.Sin(Time.time*Mathf.PI*.5f);
            focus.transform.localPosition=Vector3.up*(.08f+.17f*u+bob);
        }
        public MeshFilter focus;
        public Mesh overview;
        [Header("Mission browser")]
        public GameObject board,receipt;
        public MissionPreview preview;
        public Button close,pin,reset,zoomIn,zoomOut,mode,motion;
        public Button[] tabs,cards;
        public TMP_Text chapter,title,brief,status,message;
        ContractSite selected;
        float receiptSeconds;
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
                image.sprite=Art(Glyph.Panel);
                image.type=Image.Type.Sliced;
                image.pixelsPerUnitMultiplier=1.6f;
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
            if(Ready && board.activeSelf)LayoutBoard();
        }
        void ResetBoard()
        {
            receiptSeconds=0;
            board.SetActive(false);receipt.SetActive(false);
            ShowTracked();
        }
        void ShowTracked()
        {
            city.localScale=citySize;city.localRotation=north;
            bool show=tutorial.FirstFinished && Active;
            if(tutorial.FirstFinished)city.gameObject.SetActive(!show);
            focus.gameObject.SetActive(show);
            if(!show)return;
            liftedAt=Time.time;
            focus.sharedMesh=Active.miniature?Active.miniature:overview;
            indicator.gameObject.SetActive(true);
            focus.transform.localRotation=Quaternion.Euler(0,-25,0);
            focus.transform.localScale=Vector3.one;
        }
        internal void OpenBoard()
        {
            if(!Ready || !tutorial.FirstFinished || !tutorial.AtTable)return;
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
            chapter.text=chapters[job.Chapter]+"     /     "+done+" of "+n+" restored";
            while(n<cards.Length)cards[n++].gameObject.SetActive(false);
            title.text=job.Code+"   /   "+job.title;
            if(job.rule==ContractSite.Rule.Cleanup)job.Sample(save.burial);
            string state=job.complete?"Restored":job==Active?"Assigned":job.Available?"Pending":"Requires";
            if(!job.complete && !job.Available)
                foreach(var gate in job.requires)if(!gate.complete)state+=" "+gate.Code;
            Vector3 goal=job==Active?Target:job.zones.Length>0?job.zones[0].centre.position:save.vacuum.truck.machine.transform.position;
            float metres=Vector3.Distance(save.player.player.transform.position,goal);
            status.text=$"{state}    /    {metres:N0} m    /    {(job.credited?0:job.reward):N0} coins";
            brief.text=job.complete?Story(job):job.objective;
            if(job.NeedsWalkthrough)
                brief.text=job.Code=="C4"?"Clean the walkway, then check both ends on foot.":"Clean the station and grounds, then check the entrance and platform.";
            if(!job.complete && job.rule==ContractSite.Rule.Cleanup)
                brief.text+=job.NeedsWalkthrough && job.remaining==0
                    ? $"\n{job.Inspection}   •   {job.inspections+1}/2"
                    : $"\n{job.Breakdown}   •   Need 100% of both";
            pin.interactable=Active && job!=Active;
            if(job.complete)status.text=$"Restored   •   {job.reward:N0} coins claimed";
            Label(pin).text=Active?"Current "+Active.Code:"All done";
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
            message.text=$"{job.Code}   /   RESTORED     +{award:N0} coins\n{Story(job)}";
            receiptSeconds=6;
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
