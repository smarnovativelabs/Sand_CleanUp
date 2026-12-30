using AdsMediation;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace SandstormCleanup
{
    public sealed class GameplayStore : MonoBehaviour
    {
        [SerializeField] CityHUD hud;
        [SerializeField] RectTransform frame;
        [SerializeField] GameObject cashPage, gunPage;
        [SerializeField] Image cashTab, gunTab;
        [SerializeField] Sprite selected, normal;
        [SerializeField] ScrollRect scroll;
        [SerializeField] Scrollbar cashBar;
        [SerializeField] TMP_Text balance, reward;
        [SerializeField] TMP_Text[] removePrices;
        [SerializeField] MainMenu menu;
        [System.Serializable]
        struct Offer
        {
            public string productId;
            public TMP_Text price;
        }
        [SerializeField] Offer[] offers;
        PlayerDataManager Wallet => menu ? PlayerDataManager.instance : hud.vacuum.upgrades.wallet;
        [SerializeField] Button watch;
        bool resumeGameplay, watching, opened;
        CursorLockMode previousLock;
        bool previousCursor;
        int rewardAmount;
        InAppProduct remove;
        GameObject confirmation, purchaseCard, failureCard, loading;
        float resultTimeLeft;
        Image productImage, secondReward;
        TMP_Text heading, productInfo;
        Vector2 infoPosition;

        void BindConfirmation()
        {
            if(confirmation)return;
            var overlay=frame.Find("Confirm Panel");
            var card=overlay.Find("Confirm Purchase");
            confirmation=overlay.gameObject;
            purchaseCard=card.gameObject;
            failureCard=overlay.Find("Purchase Failed").gameObject;
            loading=(frame.Find("Loading")??frame.Find("Loading ")).gameObject;
            heading=card.Find("Status").GetComponent<TMP_Text>();
            heading.gameObject.SetActive(true);
            productImage=card.Find("Image").GetComponent<Image>();
            productImage.preserveAspect=true;
            productImage.raycastTarget=false;
            productInfo=card.Find("Info").GetComponent<TMP_Text>();
            infoPosition=productInfo.rectTransform.anchoredPosition;
            card.Find("Close").GetComponent<Button>().onClick.AddListener(DismissConfirmation);
            DismissConfirmation();
        }

        void DismissConfirmation()
        {
            resultTimeLeft=0;
            loading.SetActive(false);
            confirmation.SetActive(false);
        }

        void ShowLoading()
        {
            BindConfirmation();
            resultTimeLeft=0;
            confirmation.SetActive(false);
            scroll.StopMovement();
            loading.transform.SetAsLastSibling();
            loading.SetActive(true);
        }

        void RequestPurchase(StoreManager manager,InAppProduct item)
        {
            // A store can report failure synchronously during the request.
            ShowLoading();
            manager.OnRequestPurchase(item);
            Refresh();
        }

        public void Open()
        {
            if(opened)return;
            if(menu)PlayerDataManager.EnsureLoaded();
            else if(!hud || (!hud.IsPaused && (Time.timeScale<=0 || hud.save.Opening || (hud.save.Tutorial && hud.save.Tutorial.Modal))))return;
            previousLock=Cursor.lockState;
            previousCursor=Cursor.visible;
            // Leave an existing pause in place when returning to the pause menu.
            resumeGameplay=!menu && !hud.IsPaused;
            if(resumeGameplay)hud.PauseGameplay();
            Cursor.lockState=CursorLockMode.None;
            Cursor.visible=true;
            opened=true;
            gameObject.SetActive(true);
            ShowCash();
        }

        void OnEnable()
        {
            BindConfirmation();
            cashBar.onValueChanged.AddListener(DragHandle);
            scroll.onValueChanged.AddListener(SyncHandle);
            StoreManager.PurchaseSucceeded+=Purchased;
            StoreManager.PurchaseFailed+=Failed;
            StoreManager.PurchaseDeferred+=Deferred;
            StoreManager.CatalogReady+=Refresh;
            Fit();
            Refresh();
        }

        void OnDisable()
        {
            if(confirmation)DismissConfirmation();
            cashBar.onValueChanged.RemoveListener(DragHandle);
            scroll.onValueChanged.RemoveListener(SyncHandle);
            StoreManager.PurchaseSucceeded-=Purchased;
            StoreManager.PurchaseFailed-=Failed;
            StoreManager.PurchaseDeferred-=Deferred;
            StoreManager.CatalogReady-=Refresh;
            if(!opened)return;
            opened=false;
            if(resumeGameplay && hud)hud.Resume();
            resumeGameplay=false;
            Cursor.lockState=previousLock;
            Cursor.visible=previousCursor;
        }

        public void Close()
        {
            if(confirmation && (confirmation.activeSelf || loading.activeSelf))DismissConfirmation();
            else gameObject.SetActive(false);
        }

        void OnRectTransformDimensionsChange(){if(frame && isActiveAndEnabled)Fit();}
        void Fit()
        {
            var size=((RectTransform)transform).rect.size;
            frame.localScale=Vector3.one*Mathf.Min(size.x/frame.rect.width,size.y/frame.rect.height);
        }

        public void ShowCash()=>SelectPage(true);
        public void ShowGuns()=>SelectPage(false);
        void SelectPage(bool cash)
        {
            cashPage.SetActive(cash);
            gunPage.SetActive(!cash);
            SandHudArt.SetTab(cashTab,cash,selected,normal);
            SandHudArt.SetTab(gunTab,!cash,selected,normal);
            scroll.StopMovement();
            if(cash)
            {
                scroll.horizontalNormalizedPosition=0;
                cashBar.SetValueWithoutNotify(0);
            }
        }

        // Bind position only. ScrollRect's built-in binding also resizes the thumb.
        void SyncHandle(Vector2 position)=>cashBar.SetValueWithoutNotify(Mathf.Clamp01(position.x));
        void DragHandle(float position)
        {
            scroll.StopMovement();
            scroll.horizontalNormalizedPosition=position;
        }

        public void Previous()=>Step(-1);
        public void Next()=>Step(1);
        void Step(int direction)
        {
            scroll.StopMovement();
            float distance=scroll.content.rect.width-scroll.viewport.rect.width;
            if(distance>0)scroll.horizontalNormalizedPosition=Mathf.Clamp01(scroll.horizontalNormalizedPosition+
                direction*(scroll.content.GetChild(1).localPosition.x-scroll.content.GetChild(0).localPosition.x)/distance);
        }

        void Refresh()
        {
            balance.text=menu?Wallet.playerData.playerCash.ToString("N0"):hud.vacuum.upgrades.Coins.ToString("N0");
            if(menu)menu.RefreshCashText();
            var manager=StoreManager.Instance;
            rewardAmount=manager?manager.GetCashRVAmount():500;
            reward.text="+"+rewardAmount.ToString("N0");
            watch.interactable=!watching;
            foreach(var offer in offers)
            {
                var item=manager?manager.inAppProducts.Find(p=>p.productID==offer.productId):null;
                if(item==null)continue;
                offer.price.text=Owned(item)?"OWNED":PreferSingle(manager,item)?"SEE SINGLE":manager.IsPending(item.productID)?"PENDING":item.localizedPriceString;
            }
            remove=manager?manager.inAppProducts.Find(p=>p.purchaseMethod==PurchaseType.InAppPurchase &&
                p.rewards.Exists(r=>r.rewardType==RewardType.RemoveAds)):null;
            foreach(var label in removePrices)
                label.text=PlayerPrefs.GetInt("RemoveAds")==1?"OWNED":remove!=null && manager.IsPending(remove.productID)?"PENDING":remove?.localizedPriceString??"$3.99";
        }

        bool Owned(InAppProduct product)
        {
            if(!product.rewards.Exists(r=>r.rewardType==RewardType.Guns))return false;
            var locker=hud?hud.vacuum.upgrades.locker:null;
            GunLocker.Record record=null;
            if(menu && !string.IsNullOrEmpty(Wallet.playerData.sandArmory))
            {
                try{record=JsonUtility.FromJson<GunLocker.Record>(Wallet.playerData.sandArmory);}
                catch(System.ArgumentException){return true;}
            }
            foreach(var rewardItem in product.rewards)
            {
                if(rewardItem.rewardType!=RewardType.Guns)continue;
                int id=rewardItem.amount-1;
                if(id<1 || id>2)return true;
                if(StoreManager.PurchasedGun(id+1) || (locker && locker.Owned(id)))continue;
                if(record?.guns==null || record.guns.Length<=id || record.guns[id]?.owned!=true)return false;
            }
            return true;
        }

        bool PreferSingle(StoreManager manager,InAppProduct item)
        {
            if(item.productID!=StoreManager.AllGunsId)return false;
            var wide=manager.inAppProducts.Find(p=>p.productID==StoreManager.WideKitId);
            var disc=manager.inAppProducts.Find(p=>p.productID==StoreManager.DiscKitId);
            if(wide==null || disc==null)return false;
            bool hasWide=Owned(wide);
            return hasWide!=Owned(disc) && (hasWide?disc:wide).localizedPrice<item.localizedPrice;
        }

        public void BuyPack(string productId)
        {
            var manager=StoreManager.Instance;
            if(!manager || !manager.isIAPInitialized || !Wallet){Unavailable();return;}
            if(manager.PendingProduct!=null || manager.IsPending(productId)){Message("PURCHASE PENDING");return;}
            var item=manager.inAppProducts.Find(p=>p.productID==productId && p.purchaseMethod==PurchaseType.InAppPurchase);
            if(item==null || item.localizedPrice<=0){Unavailable();return;}
            if(Owned(item)){Message("ALREADY OWNED");return;}
            if(PreferSingle(manager,item)){Message("ONE GUN OWNED   /   USE SINGLE PACK");return;}
            RequestPurchase(manager,item);
        }

        public void RemoveAds()
        {
            Refresh();
            if(PlayerPrefs.GetInt("RemoveAds")==1){Message("ALREADY OWNED");return;}
            if(remove==null || !StoreManager.Instance.isIAPInitialized || remove.localizedPrice<=0 || !Wallet)
            {
                Unavailable();
                return;
            }
            var manager=StoreManager.Instance;
            if(manager.PendingProduct!=null || manager.IsPending(remove.productID)){Message("PURCHASE PENDING");return;}
            RequestPurchase(manager,remove);
        }

        public void WatchAd()
        {
            if(watching)return;
            var ads=AdsMediationManager.instance;
            var wallet=Wallet;
            if(!ads || !wallet){Message("AD UNAVAILABLE");return;}
            watching=true;
            watch.interactable=false;
            int amount=rewardAmount;
            ads.ShowRewardedVideo(_=>{
                if(!watching)return;
                watching=false;
                if(!wallet)return;
                wallet.UpdateCash(amount);
                if(this && isActiveAndEnabled)Refresh();
            },_=>{
                watching=false;
                if(this && isActiveAndEnabled){Refresh();Message("AD UNAVAILABLE");}
            });
        }

        void Purchased(InAppProduct product)
        {
            Refresh();
            if(product.purchaseMethod==PurchaseType.InAppPurchase)ShowConfirmation(product);
        }

        void ShowConfirmation(InAppProduct product)
        {
            BindConfirmation();
            int coins=0;
            Sprite coinIcon=null;
            RewardItem first=null,second=null;
            bool noAds=false;
            foreach(var item in product.rewards)
            {
                if(item.rewardType==RewardType.Currency)
                {
                    coins+=item.amount;
                    coinIcon=item.rewardImg;
                }
                if(item.rewardType==RewardType.RemoveAds)noAds=true;
                if(item.rewardType!=RewardType.Guns)continue;
                if(first==null)first=item;
                else second=item;
            }

            string description=noAds?"ADS REMOVED":product.productName;
            if(first!=null)
            {
                string guns=first.rewardDesc+(second==null?"":" + "+second.rewardDesc);
                description=guns.ToUpperInvariant()+" UNLOCKED";
            }
            if(coins>0)description+=$"\n{coins:N0} COINS RECEIVED";
            heading.text="PURCHASE COMPLETE";
            productInfo.rectTransform.anchoredPosition=infoPosition;
            productInfo.text=description;

            Sprite extra=second!=null?second.rewardImg:coinIcon;
            bool pair=first!=null && first.rewardImg && extra;
            productImage.sprite=pair?first.rewardImg:product.icon;
            productImage.enabled=productImage.sprite;
            if(pair && !secondReward)
            {
                secondReward=Instantiate(productImage,productImage.transform.parent,false);
                secondReward.name="Second reward";
            }
            if(secondReward)secondReward.gameObject.SetActive(pair);
            var rt=productImage.rectTransform;
            rt.sizeDelta=new Vector2(380,230);
            rt.anchoredPosition=new Vector2(0,50);
            if(pair)
            {
                bool twoGuns=second!=null;
                rt.sizeDelta=new Vector2(twoGuns?260:320,230);
                rt.anchoredPosition=new Vector2(twoGuns?-140:-100,50);
                secondReward.sprite=extra;
                secondReward.rectTransform.sizeDelta=twoGuns?rt.sizeDelta:new Vector2(160,160);
                secondReward.rectTransform.anchoredPosition=new Vector2(twoGuns?140:180,50);
            }
            ShowPanel(true);
        }
        void ShowPanel(bool timed,bool failed=false)
        {
            loading.SetActive(false);
            purchaseCard.SetActive(!failed);
            failureCard.SetActive(failed);
            resultTimeLeft=timed?2f:0f;
            scroll.StopMovement();
            confirmation.transform.SetAsLastSibling();
            confirmation.SetActive(true);
        }
        void Deferred(){Refresh();Message("AWAITING APPROVAL");}
        void Failed(string reason){Refresh();Unavailable();}
        public void Unavailable()
        {
            BindConfirmation();
            ShowPanel(true,true);
        }
        void Message(string value)
        {
            BindConfirmation();
            heading.text="STORE";
            productImage.enabled=false;
            if(secondReward)secondReward.gameObject.SetActive(false);
            productInfo.rectTransform.anchoredPosition=Vector2.zero;
            productInfo.text=value;
            ShowPanel(false);
        }
        void TickResult(float elapsed)
        {
            resultTimeLeft-=elapsed;
            if(resultTimeLeft<=0)DismissConfirmation();
        }
        void Update()
        {
            if(resultTimeLeft>0)TickResult(Time.unscaledDeltaTime);
            if(menu && UnityEngine.InputSystem.Keyboard.current?.escapeKey.wasPressedThisFrame==true)Close();
        }
    }
}
