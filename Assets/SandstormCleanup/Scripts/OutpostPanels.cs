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
        void PointTo(Vector3 target,bool visible)
        {
            destinationPoint=target;
            guiding=visible;
            arrow.gameObject.SetActive(visible);
            pointer.gameObject.SetActive(false);
            if(!visible)halo.gameObject.SetActive(false);
        }
        void Offer(string text)
        {
            actionLabel.text=text;
            action.gameObject.SetActive(true);
        }
        void Open(string title)
        {
            bool tableRequest=title=="City map" || title=="Mission board";
            if(tableRequest && !AtTable)return;
            page=tableRequest?(FirstFinished && save.campaign?"Mission board":"City map"):title;
            save.player.player.input.ResetTouch();
            save.player.player.input.Blocked=true;
            controls.gameObject.SetActive(false);
            panel.gameObject.SetActive(true);
            panel.SetAsLastSibling();
            captions.SetAsLastSibling();
            EnterShot();
            if(save.campaign && FirstFinished && tableRequest)
            {
                var size=panel.rect.size;
                panel.localScale=Vector3.one*Mathf.Min(1,size.y/560f,size.x/1240f);
                foreach(var key in closeKeys)key.transform.parent.gameObject.SetActive(false);
                save.campaign.OpenBoard();
            }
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
        void Close()
        {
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
        int selected;
        bool showingCredit;
        void BindUI()
        {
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
                Close();Advance();StartEquip();Notify("Gun 1 equipped   /   4,000 kg base tank");
            });
            back.onClick.AddListener(()=>Draw());
            credit.onClick.AddListener(()=>Draw(selected,!showingCredit));
            rotate.onClick.AddListener(()=>{TurnMap(false);if(stage==Stage.Rotate){Advance();Draw();}});
            home.onClick.AddListener(()=>{TurnMap(true);if(stage==Stage.Base){Advance();Draw();}});
            locate.onClick.AddListener(()=>{if(stage==Stage.Ramp){Advance();Close();}});
            track.onClick.AddListener(Close);
        }
        static void Highlight(Button key,bool on)
        {
            key.image.sprite=Art(on?Glyph.Gold:Glyph.Teal);
            key.GetComponentInChildren<TMP_Text>(true).color=on?Ink:Cream;
        }
        void Draw(int index=-1,bool credits=false)
        {
            selected=index;
            showingCredit=credits;
            var active=page=="Equipment"?equipment:page=="City map"?map:
                index>=0?detail:page=="Artifacts"?artifacts:collectables;
            foreach(var key in closeKeys)key.transform.parent.gameObject.SetActive(key.transform.parent==active);
            back.gameObject.SetActive(!fieldReview);
            Review(active==detail?index:-1);
            var size=panel.rect.size;
            panel.localScale=Vector3.one*Mathf.Min(1,size.y/505f,size.x/1240f);
            if(active==equipment)
            {
                for(int i=0;i<gunKeys.Length;i++)Highlight(gunKeys[i],i==Mathf.Max(0,index));
                if(save.upgrades.locker)
                {
                    save.upgrades.locker.InspectShelf(Mathf.Max(0,index),stage==Stage.Issue,issued);
                    return;
                }
                gunInfo.text=gunDescriptions[index+1];
                confirm.gameObject.SetActive(index==0 && stage==Stage.Issue);
                equipped.text=issued?"Equipped   /   "+gunKeys[save.upgrades.VacuumTier-1].GetComponentInChildren<TMP_Text>().text:"";
            }
            else if(active==map)
            {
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
                var item=items[index];
                detailTitle.text=item.code+"   /   "+(Found(index)||index==0||index==14?item.label:"Unknown find");
                detailBody.text=credits?item.credit:item.hint+"\n\n"+(Found(index)?item.memory:
                    "Look for a glint as the sand thins. Clear the last layer and tap Recover.");
                credit.GetComponentInChildren<TMP_Text>().text=credits?"Details":"Model credit";
            }
            else for(int i=0;i<slots.Length;i++)
            {
                slots[i].GetComponentInChildren<TMP_Text>(true).text=items[i].code+(Found(i)?"  +":"");
                Highlight(slots[i],Found(i)||i==0 && stage==Stage.Archives||i==14 && stage==Stage.Keepsakes);
            }
        }
    }
}
