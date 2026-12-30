using TMPro;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.Events;
using static SandstormCleanup.SandHudArt;

namespace SandstormCleanup
{
    public sealed partial class OutpostTutorial
    {
        [Header("Tutorial HUD")]
        [SerializeField] RectTransform controls,lessonHud,guide,panel,action,keyHint;
        [SerializeField] TMP_Text heading,bearing,actionLabel;
        string page;
        [SerializeField] RectTransform pointer;
        int turnSide;
        bool walkingGuide;
        void PointTo(Vector3 target,bool visible,bool walking)
        {
            if(!guiding || (target-destinationPoint).sqrMagnitude>1f)turnSide=0;
            destinationPoint=target;
            guiding=visible;
            walkingGuide=walking;
            if(!visible)turnSide=0;
            if(!visible && arrow.gameObject.activeSelf)arrow.gameObject.SetActive(false);
            pointer.gameObject.SetActive(false);
            if(!visible || walking)halo.gameObject.SetActive(false);
        }
        void Offer(string text)
        {
            actionLabel.text=text;
            action.gameObject.SetActive(true);
        }
        [Header("Assigned site")]
        [SerializeField] RecoveryInspection siteView;
        [SerializeField] Button siteClose,siteBoard;
        [SerializeField] TMP_Text siteHeading;
        bool CanInspect=>siteView && save.campaign && (save.campaign.HasPin || touring && tourIndex==3) && save.campaign.Active && save.campaign.Active.miniature;
        [Header("First visit • table briefing")]
        [SerializeField,TextArea] string equipmentIntro="Collect Standard here after accepting A1. Clean sand to unlock Wide and Disc.";
        [SerializeField,TextArea] string archiveIntro="Recover 12 artifacts buried in the city. Each one will appear here and tell part of the city's story.";
        [SerializeField,TextArea] string collectionIntro="Uncover over 70% to automatically collect each of the 18 collectables here.";
        bool touring;
        int tourIndex;
        float nextSlide,autoAdvanceAt;
        const int BriefingSeconds=3;
        int countdown;
        TMP_Text boardLabel;
        string boardTitle;
        Transform dragHint;
        Vector2 headingWithHint;
        TextAlignmentOptions headingAlignment;

        void SetSiteHint(bool visible)
        {
            if(!dragHint)return;
            dragHint.gameObject.SetActive(visible);
            siteHeading.rectTransform.anchoredPosition=visible?headingWithHint:Vector2.zero;
            siteHeading.alignment=visible?headingAlignment:TextAlignmentOptions.Center;
        }
        void BeginTour()
        {
            ClearMissionRadio();
            touring=true;
            tourIndex=0;
            Open("Briefing");
        }
        void TourSlide()
        {
            foreach(var key in closeKeys)key.transform.parent.gameObject.SetActive(false);
            destination=shots[tourIndex];
            bool task=tourIndex==3;
            page=task?"Inspect site":"Briefing";
            siteView.ResetSite();
            siteView.gameObject.SetActive(true);
            siteClose.gameObject.SetActive(false);
            siteBoard.gameObject.SetActive(true);
            Highlight(siteBoard,true);
            countdown=BriefingSeconds;
            boardLabel.text=task?"Accept":"Next (3)";
            SetSiteHint(task);
            siteHeading.text=tourIndex switch {0=>"Vacuum guns",1=>"Artifacts",2=>"Collectables",_=>"A1   /   "+save.campaign.Active.title};
            dialogue.text=tourIndex switch {0=>equipmentIntro,1=>archiveIntro,2=>collectionIntro,_=>digText};
            if(radioName)radioName.text="MARA";
            repeat.gameObject.SetActive(false);
            captions.gameObject.SetActive(true);
            nextSlide=Time.time+travel;
            autoAdvanceAt=Time.time+BriefingSeconds;
            cardFade.alpha=0;
            if(task){Project();siteHeading.text=save.campaign.PreviewTitle??siteHeading.text;Sound(scanTone);}
        }
        void TickTour()
        {
            // Only the three cupboard previews advance automatically. A1 requires consent.
            if(tourIndex>=3)return;
            float left=autoAdvanceAt-Time.time;
            if(left<=0){StepTour();return;}
            int seconds=Mathf.CeilToInt(left);
            if(countdown==seconds)return;
            countdown=seconds;
            boardLabel.text=seconds==2?"Next (2)":"Next (1)";
        }
        void StepTour()
        {
            if(!touring || Time.time<nextSlide)return;
            if(tourIndex<3){tourIndex++;TourSlide();return;}
            Close();
            Advance();
        }
        internal bool InspectingSite=>Modal && siteView && siteView.gameObject.activeSelf;
        void ShowSite()
        {
            page="Inspect site";
            foreach(var key in closeKeys)key.transform.parent.gameObject.SetActive(false);
            siteView.ResetSite();
            siteView.gameObject.SetActive(true);
            var job=save.campaign.Active;
            siteHeading.text=save.campaign.PreviewTitle??(job.Code+"   /   "+job.title);
            siteBoard.gameObject.SetActive(FirstFinished);
        }
        void Open(string title)
        {
            bool tableRequest=title=="Inspect site" || title=="City map" || title=="Mission board";
            if(tableRequest && !AtTable)return;
            ClearCupboardHover();
            lastShelfItem=-1;
            page=tableRequest?(FirstFinished && save.campaign?"Mission board":"City map"):title;
            save.player.player.input.ResetTouch();
            save.player.player.input.Blocked=true;
            // Open can run after the gun's Update. Hide it before the first UI frame.
            var heldGun=save.vacuum.original.visual;
            if(heldGun)heldGun.gameObject.SetActive(false);
            controls.gameObject.SetActive(false);
            panel.gameObject.SetActive(true);
            panel.SetAsLastSibling();
            captions.SetAsLastSibling();
            FitTutorial();
            EnterShot();
            if(touring)TourSlide();
            else if(tableRequest && CanInspect)ShowSite();
            else if(save.campaign && FirstFinished && tableRequest)
            {
                foreach(var key in closeKeys)key.transform.parent.gameObject.SetActive(false);
                save.campaign.OpenBoard();
            }
            else if(title=="Treasure")DrawTreasure();
            else Draw();
        }
        internal void EquippedGun(string label)
        {
            Close();
            if(stage==Stage.Issue)Advance();
            StartEquip();
            Notify(label+" equipped");
        }
        internal void RedrawShelf(int id)=>Draw(id);
        [SerializeField] Material gunOutline;
        MeshRenderer highlightedGun;
        readonly System.Collections.Generic.List<Material> shelfMaterials=new(2);
        void ClearGunHighlight()
        {
            if(!highlightedGun)return;
            highlightedGun.SetSharedMaterials(shelfMaterials);
            highlightedGun=null;
        }
        void HighlightGun(int index)
        {
            ClearGunHighlight();
            if(!gunRack || !gunOutline)return;
            var gun=gunRack.Find("Vacuum "+(index+1));
            if(!gun || !gun.gameObject.activeSelf)return;
            highlightedGun=gun.GetComponentInChildren<MeshRenderer>(true);
            if(!highlightedGun)return;
            // Each display gun has one submesh. Draw its back-face rim after the original atlas.
            highlightedGun.GetSharedMaterials(shelfMaterials);
            shelfMaterials.Add(gunOutline);
            highlightedGun.SetSharedMaterials(shelfMaterials);
            shelfMaterials.RemoveAt(shelfMaterials.Count-1);
        }
        void Close()
        {
            if(treasureOpen){CollectTreasure(false);return;}
            ClearGunHighlight();
            RefreshGunRack();
            RefreshShelves();
            if(touring)
            {
                touring=false;
                Highlight(siteBoard,false);
                boardLabel.text=boardTitle;
                SetSiteHint(true);
                repeat.gameObject.SetActive(true);
                captions.gameObject.SetActive(false);
                siteClose.gameObject.SetActive(true);
            }
            if(siteView)siteView.gameObject.SetActive(false);
            if(save.campaign)save.campaign.CloseBoard();
            ExitShot();
            panel.gameObject.SetActive(false);
            if(amount<=0)ReleaseControls();
            action.gameObject.SetActive(false);
            nextTick=0;
        }
        [Header("Briefing cards")]
        [SerializeField] RectTransform equipment,artifacts,collectables,detail,map;
        [SerializeField] Button[] closeKeys,gunKeys,slots;
        [SerializeField] Button confirm,back,credit,rotate,home,locate,accept,track;
        [SerializeField] TMP_Text gunInfo,equipped,detailTitle,detailBody,mapPrompt;
        [SerializeField,TextArea] string[] gunDescriptions,mapInstructions;
        int selected,lastShelfItem=-1;
        bool showingCredit;
        struct ShelfLayout { public int item; public Vector2 pos,size; }
        readonly System.Collections.Generic.List<ShelfLayout> artifactLayout=new(),collectableLayout=new();
        TMP_Text artifactsPrompt,collectablesPrompt;
        GameObject artifactsLegend,collectablesLegend;
        string artifactsDefaultPrompt,collectablesDefaultPrompt;
        void CacheShelfLayout(RectTransform panelRoot,bool isArtifact,System.Collections.Generic.List<ShelfLayout> target,
            out TMP_Text prompt,out string defaultPrompt,out GameObject legend)
        {
            target.Clear();
            prompt=panelRoot && panelRoot.childCount>3?panelRoot.GetChild(3).GetComponent<TMP_Text>():null;
            defaultPrompt=prompt?prompt.text:"";
            legend=panelRoot && panelRoot.childCount>4?panelRoot.GetChild(4).gameObject:null;
            for(int i=0;i<slots.Length;i++)
            {
                if(!slots[i] || items[i].code.StartsWith("AR")!=isArtifact)continue;
                var rt=(RectTransform)slots[i].transform;
                target.Add(new ShelfLayout{item=i,pos=rt.anchoredPosition,size=rt.sizeDelta});
            }
            target.Sort((a,b)=>slots[a.item].transform.GetSiblingIndex().CompareTo(slots[b.item].transform.GetSiblingIndex()));
        }
        void BindUI()
        {
            CacheShelfLayout(artifacts,true,artifactLayout,out artifactsPrompt,out artifactsDefaultPrompt,out artifactsLegend);
            CacheShelfLayout(collectables,false,collectableLayout,out collectablesPrompt,out collectablesDefaultPrompt,out collectablesLegend);
            if(siteView)
            {
                boardLabel=siteBoard.GetComponentInChildren<TMP_Text>(true);
                boardTitle=boardLabel.text;
                dragHint=siteHeading.transform.parent.Find("Touch hint");
                headingWithHint=siteHeading.rectTransform.anchoredPosition;
                headingAlignment=siteHeading.alignment;
                siteView.gameObject.SetActive(false);
                siteClose.onClick.AddListener(Close);
                siteBoard.onClick.AddListener(()=>{
                    if(touring){StepTour();return;}
                    save.campaign.OpenBoard();
                    page="Mission board";
                    siteView.gameObject.SetActive(false);
                });
            }
            keyHint.gameObject.SetActive(!save.player.player.input.UseTouchControls);
            action.gameObject.SetActive(false);
            action.GetComponent<Button>().onClick.AddListener(Interact);
            foreach(var button in closeKeys)button.onClick.AddListener(Close);
            for(int i=0;i<gunKeys.Length;i++)
            {
                int id=i;
                gunKeys[i].onClick.AddListener(()=>Draw(id));
            }
            for(int i=0;i<slots.Length;i++)
            {
                int id=i;
                slots[i].onClick.AddListener(()=>{
                    if(id==0 && stage==Stage.Archives || id==14 && stage==Stage.Keepsakes)Advance();
                    Draw(id);
                });
            }
            confirm.onClick.AddListener(()=>{
                if(save.upgrades.locker)
                {
                    save.upgrades.locker.CabinetAction();
                    return;
                }
                if(stage!=Stage.Issue)return;
                Close();Advance();StartEquip();Notify("Standard equipped   /   4,000 kg base tank");
            });
            back.onClick.AddListener(()=>Draw());
            credit.onClick.AddListener(()=>Draw(selected,!showingCredit));
            rotate.onClick.AddListener(()=>{TurnMap(false);if(stage==Stage.Rotate){Advance();Draw();}});
            home.onClick.AddListener(()=>{TurnMap(true);if(stage==Stage.Base){Advance();Draw();}});
            locate.onClick.AddListener(()=>{if(stage==Stage.Ramp){Advance();if(CanInspect)ShowSite();else Close();}});
            track.onClick.AddListener(Close);
        }
        [SerializeField] Sprite idleButton,selectedButton;
        void Highlight(Button key,bool on)
        {
            key.image.sprite=on?selectedButton:idleButton;
            key.GetComponentInChildren<TMP_Text>(true).color=on?new Color32(66,37,10,255):Color.white;
        }
        void Draw(int index=-1,bool credits=false)
        {
            selected=index;
            showingCredit=credits;
            var active=page=="Equipment"?equipment:page=="City map"?map:
                index>=0?detail:page=="Artifacts"?artifacts:collectables;
            foreach(var key in closeKeys)key.transform.parent.gameObject.SetActive(key.transform.parent==active);
            back.gameObject.SetActive(!fieldReview);
            if(active==equipment)
            {
                int gun=index>=0?index:(issued && save.upgrades.locker?save.upgrades.locker.Equipped:0);
                selected=gun;
                RefreshGunRack(gun+1);
                ReviewGun(gun);
                HighlightGun(gun);
                for(int i=0;i<gunKeys.Length;i++)SandHudArt.SetTab(gunKeys[i].image,i==gun,selectedButton,idleButton);
                if(save.upgrades.locker)
                {
                    save.upgrades.locker.InspectShelf(gun,stage==Stage.Issue,issued);
                    return;
                }
                gunInfo.text=gun+1<gunDescriptions.Length?gunDescriptions[gun+1]:gunDescriptions[0];
                confirm.gameObject.SetActive(gun==0 && stage==Stage.Issue);
                equipped.text=issued?"Equipped   /   "+gunKeys[save.upgrades.VacuumTier-1].GetComponentInChildren<TMP_Text>().text:"";
            }
            else if(active==map)
            {
                HideReview();
                int message=stage switch {
                    Stage.Issue=>0, Stage.Archives or Stage.Keepsakes=>1, Stage.Rotate=>2, Stage.Base=>3,
                    Stage.Ramp=>4, Stage.Accept or Stage.Dig=>5,_=>6};
                mapPrompt.text=mapInstructions[message].Replace("{reward}",reward.ToString("N0"));
                Highlight(rotate,stage==Stage.Rotate);
                home.gameObject.SetActive(stage>=Stage.Base);
                Highlight(home,stage==Stage.Base);
                locate.gameObject.SetActive(stage==Stage.Ramp);
                accept.gameObject.SetActive(false);
                track.GetComponentInChildren<TMP_Text>(true).text="Close";
                track.gameObject.SetActive(stage==Stage.Dig);
            }
            else if(active==detail)
            {
                lastShelfItem=index;
                RefreshShelves(fieldReview?-1:index);
                Review(index);
                var item=items[index];
                detailTitle.text=item.label;
                detailBody.text=credits?item.credit:item.hint+"\n\n"+(Found(index)?item.memory:
                    "Clear over 70% of the sand covering the item to recover it automatically.");
                credit.GetComponentInChildren<TMP_Text>().text=credits?"Details":"Model credit";
            }
            else
            {
                bool isArtifact=active==artifacts;
                var layout=isArtifact?artifactLayout:collectableLayout;
                int firstRecovered=-1,previewItem=-1,visible=0;
                for(int k=0;k<layout.Count;k++)
                {
                    int idx=layout[k].item;
                    bool recovered=Found(idx);
                    slots[idx].gameObject.SetActive(recovered);
                    if(!recovered)continue;
                    if(firstRecovered<0)firstRecovered=idx;
                    if(idx==lastShelfItem)previewItem=idx;
                    var rt=(RectTransform)slots[idx].transform;
                    rt.anchoredPosition=layout[visible].pos;
                    rt.sizeDelta=layout[visible].size;
                    slots[idx].GetComponentInChildren<TMP_Text>(true).text=items[idx].label+"  +";
                    visible++;
                }
                if(previewItem<0)previewItem=firstRecovered;
                for(int k=0;k<layout.Count;k++)
                {
                    int idx=layout[k].item;
                    if(Found(idx))Highlight(slots[idx],idx==previewItem);
                }
                var prompt=isArtifact?artifactsPrompt:collectablesPrompt;
                string defPrompt=isArtifact?artifactsDefaultPrompt:collectablesDefaultPrompt;
                var legend=isArtifact?artifactsLegend:collectablesLegend;
                if(prompt)prompt.text=visible>0?defPrompt:
                    (isArtifact?"No artifacts recovered yet.\nClear buried finds in the city to unlock them."
                               :"No collectables recovered yet.\nClear buried finds in the city to unlock them.");
                if(legend)legend.SetActive(visible>0);
                RefreshShelves(previewItem);
                if(previewItem>=0)Review(previewItem);
                else HideReview();
            }
        }
    }
}
