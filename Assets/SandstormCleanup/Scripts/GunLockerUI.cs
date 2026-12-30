using TMPro;
using UnityEngine;
using UnityEngine.UI;
using static SandstormCleanup.SandHudArt;

namespace SandstormCleanup
{
    public sealed partial class GunLocker
    {
        [Header("Outpost cupboard")]
        public Button action,buyOnly,focus;
        [SerializeField] Sprite focusOffSprite,focusOnSprite;
        [SerializeField] Image focusIcon;
        [SerializeField] Sprite focusOffIcon,focusOnIcon;
        [Range(.3f,1)] public float focusScale=.58f;
        bool precise;
        public float BrushRadius
        {
            get
            {
                float radius=Radius(Equipped);
                return precise?Mathf.Max(4f,radius*focusScale):radius;
            }
        }
        internal void RefreshFocus()
        {
            bool available=Owned(Equipped) && !save.vacuum.AwaitingIssue && save.Tutorial;
            if(focus.gameObject.activeSelf!=available)focus.gameObject.SetActive(available);
        }
        void ToggleFocus()
        {
            precise=!precise;
            DrawFocus();
        }
        void DrawFocus()
        {
            focus.image.sprite=precise?focusOnSprite:focusOffSprite;
            if(focusIcon)focusIcon.sprite=precise?focusOnIcon:focusOffIcon;
        }
        public TMP_Text actionText,description,equippedLabel,shelfTitle;
        public Button[] shelf;
        [Header("Upgrades")]
        public GameObject upgradePanel,question;
        public RectTransform card;
        public Button[] tabs,plus;
        [SerializeField] Sprite tabSelected,tabNormal;
        public TMP_Text[] captions,values,costs;
        public TMP_Text heading,proposal;
        public Button approve,cancel;
        int slot,tab,pending=-1,quote,shownRevision;
        bool training,dirty=true;
        float lastCash=-1;
        int lastTruck=-1,lastCleanedKg=-1;
        static readonly string[] tracks={"Range & width","Suction power","Tank capacity","Move speed","Truck capacity"};
        void Awake()
        {
            focus.gameObject.SetActive(false);
            DrawFocus();
            focus.onClick.AddListener(ToggleFocus);
            upgradePanel.SetActive(false);
            question.SetActive(false);
            buyOnly.onClick.AddListener(()=>Trade(false));
            for(int i=0;i<tabs.Length;i++)
            {
                int index=i;
                tabs[i].onClick.AddListener(()=>Choose(index));
            }
            cancel.onClick.AddListener(Dismiss);
            approve.onClick.AddListener(ConfirmUpgrade);
        }
        internal void InspectShelf(int id,bool issue,bool issued)
        {
            for(int i=0;i<shelf.Length;i++)
            {
                var tag=Owned(i)?i==Equipped && issued?"Equipped":"Owned":Unlocked(i)?i==0?"Free":"Available":"Locked";
                shelf[i].GetComponentInChildren<TMP_Text>(true).text=models[i].label+"\n<size=72%>"+tag+"</size>";
            }
            slot=id;training=issue;shownRevision=Revision;
            Model m=models[id];
            bool owned=Owned(id),locked=!Unlocked(id);
            bool equipped=owned && Equipped==id && issued;
            string stats=$"{Power(id):N0} kg/s   •   {Reach(id):0.#} m reach   •   {Tank(id):N0} kg";
            string levels=$"Power {Level(id,1)}   /   Range & width {Level(id,0)}   /   Tank {Level(id,2)}\nBrush radius   {Radius(id):0.#} m";
            string detail=owned?levels:locked?$"Cleaned   {CleanedKg:N0} / {m.unlockKg:N0} kg":id==0?"Free company issue":$"Buy {m.label} for {m.price:N0} coins?";
            if(locked)detail+=$"\nPrice   {m.price:N0} coins";
            else if(!owned && id>0)
            {
                float balance=Manager.Coins-m.price;
                detail+=balance<0?$"\n{-balance:N0} more needed":$"\nWallet   {Manager.Coins:N0}   →   {balance:N0}";
            }
            if(!owned && id>0 && issued)
                stats=$"Power {Power(Equipped):N0} → {Power(id):N0} kg/s   •   {Reach(id):0.#} m   •   {Tank(id):N0} kg";
            shelfTitle.text=stats;
            if(owned && save.vacuum.Stored>Tank(id))
                detail+=$"\n<color=#FFCB63>{save.vacuum.Stored-Tank(id):N0} kg over capacity   •   Unload at intake</color>";
            description.text=detail;
            equippedLabel.text=issued?$"Equipped   /   {Current.label}       •       {Manager.Coins:N0} coins":"Claim your free Standard vacuum";
            action.gameObject.SetActive(true);
            actionText.text=issue && id!=0?"Claim Standard first":locked?"Locked":
                equipped?"Equipped":owned?"Equip":id==0?"Claim Standard":"Buy and equip";
            action.interactable=(!issue || id==0) && !equipped && !locked && (owned || Manager.Coins>=m.price);
            bool buy=!owned && !locked && id>0 && !issue;
            buyOnly.gameObject.SetActive(buy);
            buyOnly.interactable=buy && Manager.Coins>=m.price;
            var rt=(RectTransform)action.transform;
            rt.anchoredPosition=new Vector2(buy?-119:0,-132);
            rt.sizeDelta=new Vector2(buy?256:358,62);
        }
        internal void CabinetAction()
        {
            if(!action.interactable || !save.Tutorial.Modal)return;
            if(!Unlocked(slot))return;
            Trade(true);
        }
        void Trade(bool equip)
        {
            if(!save.Tutorial.Modal || (training && slot!=0) || (!equip && Owned(slot)))return;
            // Claim the tutorial's free Standard without replacing a paid selection.
            bool keepPurchase=training && slot==0 && Equipped>0 && StoreManager.PurchasedGun(Equipped+1);
            bool claimed=Acquire(slot,equip && !keepPurchase,shownRevision);
            if(claimed && !equip)CanEmAll.FactoryUIAudio.UpgradeSucceeded();
            if(equip && (claimed || training && slot==0 && Owned(0)))save.Tutorial.EquippedGun(Current.label);
            else save.Tutorial.RedrawShelf(slot);
        }
        internal void SetPanel(bool open)
        {
            Dismiss();
            if(!open)return;
            tab=Equipped;
            FitWorkshop();
            dirty=true;
        }
        void FitWorkshop()
        {
            var area=((RectTransform)card.parent).rect;
            var size=card.rect.size;
            // Include the raised Workshop title and the lower edge of the panel.
            float fit=Mathf.Min(area.height/(size.y+64),area.width/(size.x+24));
            if(fit<=0)return;
            if(!Mathf.Approximately(card.localScale.x,fit))card.localScale=Vector3.one*fit;
            // The confirmation shade stretches from the card to the safe area.
            var shade=(RectTransform)question.transform;
            var padding=area.size/fit-size;
            if(shade.sizeDelta!=padding)shade.sizeDelta=padding;
            if(shade.anchoredPosition!=-card.anchoredPosition/fit)
                shade.anchoredPosition=-card.anchoredPosition/fit;
        }
        void SetPrice(int index,string price,bool available)
        {
            var cost=costs[index];
            cost.text=price;
            cost.color=available?Color.white:price=="MAX" || price=="—"?new Color32(255,242,222,255):new Color32(255,100,95,255);
            plus[index].interactable=available;
            var coin=(RectTransform)cost.transform.parent.Find("Coin");
            if(coin)
            {
                float width=Mathf.Min(cost.preferredWidth,cost.rectTransform.rect.width);
                coin.anchoredPosition=new Vector2(cost.rectTransform.anchoredPosition.x+cost.rectTransform.rect.width*.5f-width-coin.rect.width*.7f,0);
            }
        }
        void Choose(int id)
        {
            if(question.activeSelf)return;
            tab=id;dirty=true;RefreshRows();
        }
        string Value(int id,int stat,int next=0)
        {
            if(stat==3)return $"+{movementBonus[Mathf.Min(movementBonus.Length-1,state.movement+next)]:P0}";
            float f=Mathf.Pow(growth,Level(id,stat)+next);
            var m=models[id];
            return stat switch {
                0=>$"{m.reach*f:0.#} m  /  {m.radius*Mathf.Sqrt(f):0.#} m radius",
                1=>$"{basePower*f:N0} kg/s",
                _=>$"{m.tank*f:N0} kg"
            };
        }
        internal void RefreshRows()
        {
            FitWorkshop();
            var truck=save.vacuum.truck;
            int cleaned=CleanedKg;
            if(!dirty && lastCash==Manager.Coins && lastTruck==truck.Level && lastCleanedKg==cleaned && shownRevision==Revision)return;
            dirty=false;lastCash=Manager.Coins;lastTruck=truck.Level;lastCleanedKg=cleaned;shownRevision=Revision;
            heading.text="WORKSHOP";
            for(int i=0;i<3;i++)
            {
                var label=SandHudArt.SetTab(tabs[i].image,i==tab,tabSelected,tabNormal);
                label.text=models[i].label+(Owned(i)?i==Equipped?"   •   Equipped":"   •   Owned":Unlocked(i)?"   •   Buy":"   •   Locked");
            }
            for(int i=0;i<5;i++)
            {
                bool haul=i==4;
                int price=haul?truck.NextCost:Price(tab,i);
                int requiredKg=RequiredKg(tab,i);
                string title=tracks[i].ToUpperInvariant();
                if(i<3 && !Owned(tab))
                {
                    captions[i].text=title;
                    values[i].text=i==0?(Unlocked(tab)?"Available at Outpost":$"Cleaned   {cleaned:N0} / {models[tab].unlockKg:N0} kg"):
                        i==1?$"Outpost cupboard   •   {models[tab].price:N0} coins":Value(tab,i)+" base tank";
                    SetPrice(i,"—",false);continue;
                }
                int level=haul?truck.Level:Level(tab,i);
                string value=haul?$"{truck.Capacity:N0} kg":Value(tab,i);
                captions[i].text=$"{title}  <color=#FFCB63>Level {level}</color>";
                if(i<3 && price>0 && price<prices[level])value+="   /   90% off";
                if(haul && truck.Cargo>0)value+=$"   /   {truck.Cargo*Manager.tool.coinsPerKg:N0} pending";
                else if(haul && price>0)value+=$" → {truck.Capacity+truck.baseCapacity:N0} kg";
                values[i].text=cleaned<requiredKg?$"{value}   /   Clean {requiredKg-cleaned:N0} kg more":value;
                SetPrice(i,price>0?price.ToString("N0"):"MAX",haul?price>0 && Manager.Coins>=price:CanUpgrade(tab,i));
            }
        }
        internal void AskUpgrade(int stat)
        {
            if(!upgradePanel.activeInHierarchy || pending>=0)return;
            if(stat==4)
            {
                var truck=save.vacuum.truck;
                int price=truck.NextCost;
                if(price<=0 || Manager.Coins<price)return;
                pending=stat;quote=truck.Level;
                proposal.text=$"Shared   /   Truck capacity   •   Lv {quote+1}\n{truck.Capacity:N0} kg   →   {truck.Capacity+truck.baseCapacity:N0} kg\n{price:N0} coins   /   Balance after   {Manager.Coins-price:N0}";
                question.SetActive(true);question.transform.SetAsLastSibling();
                return;
            }
            if(!CanUpgrade(tab,stat))return;
            pending=stat;quote=Revision;
            int cost=Price(tab,stat);
            string label=stat==3?"Shared":models[tab].label;
            proposal.text=$"{label}   /   {tracks[stat]}   •   Lv {Level(tab,stat)+1}\n{Value(tab,stat)}   →   {Value(tab,stat,1)}\n{cost:N0} coins   /   Balance after   {Manager.Coins-cost:N0}";
            question.SetActive(true);question.transform.SetAsLastSibling();
        }
        void Dismiss(){pending=-1;question.SetActive(false);}
        void ConfirmUpgrade()
        {
            if(pending<0)return;
            bool upgraded;
            if(pending==4)
            {
                var truck=save.vacuum.truck;
                upgraded=truck.Level==quote && truck.Upgrade();
            }
            else upgraded=Upgrade(tab,pending,quote);
            if(upgraded)CanEmAll.FactoryUIAudio.UpgradeSucceeded();
            Dismiss();dirty=true;RefreshRows();
        }
    }
}
