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
        [SerializeField] TMP_Text balance, notice, reward;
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
        float hideAt;
        int rewardAmount;
        InAppProduct remove;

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
            cashBar.onValueChanged.AddListener(DragHandle);
            scroll.onValueChanged.AddListener(SyncHandle);
            StoreManager.PurchaseSucceeded+=Purchased;
            StoreManager.PurchaseFailed+=Failed;
            StoreManager.PurchaseDeferred+=Deferred;
            StoreManager.CatalogReady+=Refresh;
            notice.gameObject.SetActive(false);
            Fit();
            Refresh();
        }

        void OnDisable()
        {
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

        public void Close()=>gameObject.SetActive(false);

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
            notice.gameObject.SetActive(false);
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
            manager.OnRequestPurchase(item);
            Refresh();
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
            manager.OnRequestPurchase(remove);
            Refresh();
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
                if(this && isActiveAndEnabled){Refresh();Message("+"+amount+" COINS");}
            },_=>{
                watching=false;
                if(this && isActiveAndEnabled){Refresh();Message("AD UNAVAILABLE");}
            });
        }

        void Purchased(InAppProduct product)
        {
            Refresh();
            if(product==remove)Message("ADS REMOVED");
            else if(product.productID==StoreManager.AllGunsId)Message("WIDE + DISC UNLOCKED");
            else Message("PURCHASE COMPLETE");
        }
        void Deferred(){Refresh();Message("AWAITING APPROVAL");}
        void Failed(string reason){Refresh();Message("PURCHASE UNAVAILABLE");}
        public void Unavailable()=>Message("CURRENTLY UNAVAILABLE");
        void Message(string value)
        {
            notice.text=value;
            notice.gameObject.SetActive(true);
            hideAt=Time.unscaledTime+2;
        }
        void Update()
        {
            if(menu && UnityEngine.InputSystem.Keyboard.current?.escapeKey.wasPressedThisFrame==true)Close();
            if(notice.gameObject.activeSelf && Time.unscaledTime>=hideAt)notice.gameObject.SetActive(false);
        }
    }
}
