using AdsMediation;
using IAPProject;
using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Purchasing;
using UnityEngine.UI;
public class StoreManager : MonoBehaviour
{
    public const string WideKitId = "com.tidy.up.sand.city.gunpack2";
    public const string DiscKitId = "com.tidy.up.sand.city.gunpack3";
    public const string AllGunsId = "com.tidy.up.sand.city.allgunspack";
    const string GunKey = "SandMiner.GunOwned.";
    const string EquipKey = "SandMiner.PendingGunEquip";
    public static int PendingGunEquip => PlayerPrefs.GetInt(EquipKey);
    public static void CompleteGunEquip()
    {
        PlayerPrefs.DeleteKey(EquipKey);
        PlayerPrefs.Save();
    }
    public static bool PurchasedGun(int number) => PlayerPrefs.GetInt(GunKey + number) == 1;
    public static bool AllGunsOwned => PurchasedGun(2) && PurchasedGun(3);
    public string PendingProduct { get; private set; }
    readonly HashSet<string> deferred = new HashSet<string>();
    public static event Action PurchaseDeferred;
    public bool IsPending(string id) => PendingProduct == id || deferred.Contains(id);

    public void OnPurchaseDeferred(string id)
    {
        // Await store approval for this product without blocking unrelated purchases.
        if (PendingProduct == id) PendingProduct = null;
        if (deferred.Add(id)) PurchaseDeferred?.Invoke();
    }
 
    public static StoreManager Instance { get; private set; }

    /// <summary>Raised after a product reward was granted. Subscribe from your shop UI.</summary>
    public static event Action<InAppProduct> PurchaseSucceeded;
    /// <summary>Raised when a purchase or rewarded purchase fails. Subscribe from your shop UI.</summary>
    public static event Action<string> PurchaseFailed;
    public static event Action CatalogReady;
    bool initializing;
    static void NotifyPurchaseSuccess(InAppProduct _product) { PurchaseSucceeded?.Invoke(_product); }
    static void NotifyPurchaseFailed(string _reason) { PurchaseFailed?.Invoke(_reason); }
    Purchaser purchaserScript;
    public List<InAppProduct> inAppProducts;
    InAppProduct _adsProductInstance;
    public bool isIAPInitialized;

    PluginInitializationStatus initializationStatus;
    public List<InAppProduct> pendingPurchasedProducts;


    // Image LoadingPanel;
    void Awake()
    {
        if (Instance == null)
        {
            Instance = this;  
            DontDestroyOnLoad(gameObject);
            purchaserScript = gameObject.GetComponent<Purchaser>();
            initializationStatus = PluginInitializationStatus.Loading;
            pendingPurchasedProducts = new List<InAppProduct>();

            //initlilize all IAP based purchasable items
        }
        else
        {
            Destroy(gameObject);  
        }
    }

    public void InitializeStore()
    {
        if (Instance != this || isIAPInitialized || initializing) return;
        initializing = true;
        purchaserScript.InitializAllProducts(inAppProducts);
    }
    public void OnInitializationComplete(IStoreController _storeController)
    {
        isIAPInitialized = true;
        for (int i = 0; i < inAppProducts.Count; i++)
        {
            if (inAppProducts[i].purchaseMethod == PurchaseType.InAppPurchase)
            {
                // a product that is not created in the store yet (new SKU) must not stop the others from loading
                Product _storeProduct = _storeController.products.WithID(inAppProducts[i].productID);
                if (_storeProduct == null || _storeProduct.metadata == null)
                {
                    Debug.LogWarning("IAP product not found in the store: " + inAppProducts[i].productID);
                    continue;
                }
                inAppProducts[i].localizedPrice = _storeProduct.metadata.localizedPrice;
                inAppProducts[i].localizedPriceString = _storeProduct.metadata.localizedPriceString;
                Debug.Log("Remove ad related 1: " + inAppProducts[i].productID  + "...isPurchased: " + _storeController.products.WithID(inAppProducts[i].productID).hasReceipt);
                // the person already purchased the remove ads.. handle that issue
                if (inAppProducts[i].rewards.Exists(r => r.rewardType == RewardType.RemoveAds) && purchaserScript.IsProductPurchased(inAppProducts[i].productID))
                {
                    Debug.Log("Remove ad related 2");

                    if (AdsMediationManager.instance != null)
                    {
                        AdsMediationManager.instance.OnRemoveAds();
                    }
                }
            }
        }
        initializationStatus = PluginInitializationStatus.Loaded;
        initializing = false;
        CatalogReady?.Invoke();
    }
    public void OnUpdateRVCashPrice(int _val)
    {
        if (inAppProducts.Count < 2)
        {
            return;
        }
        inAppProducts[1].rewards[0].amount = _val;
    }
    public int GetCashRVAmount()
    {
        if (inAppProducts.Count < 2)
        {
            return 40;
        }
        return inAppProducts[1].rewards[0].amount;
    }
    public void OnInitializationFailed()
    {
        initializing = false;
        initializationStatus = PluginInitializationStatus.Failed;
    }
    public bool GetInitializationResponse()
    {
        return initializationStatus != PluginInitializationStatus.Loading;
    }
    public void OnRequestRestore()
    {
        if (!isIAPInitialized)
        {
            if (MainMenu.instance != null)
            {
                MainMenu.instance.DisplayResponseText("Unable To Restore!");
            }
            else
            {
                NotifyPurchaseFailed("Unable To Purchase Item");
            }
            return;
        }
        purchaserScript.RestorePurchases();
    }
    public void OnRequestPurchase(int _index)
    {
        PurchaseType purchaseMethod= inAppProducts[_index].purchaseMethod;

        if (purchaseMethod == PurchaseType.RewardedVideo)
        {
            //_adsProductInstance = new InAppProduct();
            _adsProductInstance = inAppProducts[_index];
            AdsMediation.AdsMediationManager.instance.ShowRewardedVideo(OnRVSuccess, OnRVFailed);
        }
        else
        {
            if (!isIAPInitialized)
            {
                NotifyPurchaseFailed("Unable To Purchase Item");
                return;
            }
            if (PendingProduct != null || IsPending(inAppProducts[_index].productID)) return;
            PendingProduct = inAppProducts[_index].productID;
            purchaserScript.OnPurchaseItem(PendingProduct);
        }
        GameManager.instance.CallFireBase("IAPBtn_" + _index.ToString());
    }
    public void OnRequestPurchase(InAppProduct _product)
    {
        Debug.Log("88888");
        if (_product.purchaseMethod == PurchaseType.RewardedVideo)
        {
            //_adsProductInstance = new InAppProduct();
            _adsProductInstance = _product;
            AdsMediation.AdsMediationManager.instance.ShowRewardedVideo(OnRVSuccess, OnRVFailed);
        }
        else
        {
            if (!isIAPInitialized)
            {
                NotifyPurchaseFailed("Unable To Purchase Item");
                return;
            }
            if (PendingProduct != null || deferred.Contains(_product.productID) || (_product.productID == AllGunsId && AllGunsOwned)) return;
            PendingProduct = _product.productID;
            purchaserScript.OnPurchaseItem(_product.productID);
        }
        for (int i = 0; i < inAppProducts.Count; i++)
        {
            if (_product.productID == inAppProducts[i].productID)
            {
                if (GameManager.instance) GameManager.instance.CallFireBase("IAPBtn_" + i.ToString());
                break;
            }
        }
    }
    public bool OnSuccessPurchase(string _productId)
    {
        InAppProduct _product = inAppProducts.Find(p => p.productID == _productId);
    
        if (_product != null)
        {
            if (PendingProduct == _productId) PendingProduct = null;
            deferred.Remove(_productId);
            if (GameController.instance == null && !_product.rewards.TrueForAll(r =>
                r.rewardType == RewardType.RemoveAds || r.rewardType == RewardType.Guns ||
                (r.rewardType == RewardType.Currency && _productId.StartsWith("com.tidy.up.sand.city."))))
            {
                pendingPurchasedProducts.Add(_product);
                return false;
            }

            OnProccessPurchase(_product);
            NotifyPurchaseSuccess(_product);
            return true;
        }
        return false;
    }

    // Failure callback when the purchase fails
    public void OnPurchaseFailed(string message, string productId = null)
    {
        if (productId == null || PendingProduct == productId) PendingProduct = null;
        if (productId != null) deferred.Remove(productId);
        NotifyPurchaseFailed(message);
    }

    public void OnRVSuccess(string message)
    {
        if (_adsProductInstance != null)
        {
            OnProccessPurchase(_adsProductInstance);
            NotifyPurchaseSuccess(_adsProductInstance);
        }
    }
    /// <summary>
    /// When user fail to watch ad inform him about failure reason
    /// </summary>
    /// <param name="_reason"></param>
    public void OnRVFailed(string _reason)
    {
        NotifyPurchaseFailed(_reason);
    }

    /// <summary>
    /// Give Successfully Purchased Items To Player 
    /// </summary>
    /// <param name="_product"></param>
    void OnProccessPurchase(InAppProduct _product)
    {
        if (_product != null)
        {
            int equipNumber = 0;
            for (int j = 0; j < _product.rewards.Count; j++)
            {
                // Check reward type and concatenate the reward text
                if (_product.rewards[j].rewardType == RewardType.Guns)
                {
                    // Amount is the one-based gun number. Standard is free.
                    int number = _product.rewards[j].amount;
                    if (number == 2 || number == 3)
                    {
                        PlayerPrefs.SetInt(GunKey + number, 1);
                        equipNumber = Math.Max(equipNumber, number);
                    }
                }
                else if (_product.rewards[j].rewardType == RewardType.Currency)
                {
                    PlayerDataManager.EnsureLoaded().UpdateCash(_product.rewards[j].amount);
                }
                else if (_product.rewards[j].rewardType == RewardType.Blitz)
                {
                    PlayerDataManager.instance.UpdateBlitz(_product.rewards[j].amount);
                }
                else if(_product.rewards[j].rewardType == RewardType.RemoveAds)
                {
                    PlayerPrefs.SetInt("RemoveAds", 1);
                    PlayerPrefs.Save();
                    if (AdsMediationManager.instance != null) AdsMediationManager.instance.OnRemoveAds();
                }
            }
            if (equipNumber != 0)
            {
                // Menu purchases have no active locker until the gameplay save loads.
                PlayerPrefs.SetInt(EquipKey, equipNumber);
                PlayerPrefs.Save();
            }
        }
    }

    #region pendingPurchase
    public IEnumerator CheckForPendingPurchases()
    {
        if (pendingPurchasedProducts.Count > 0)
        {
            for (int i = 0; i < pendingPurchasedProducts.Count; i++)
            {
                int _tmp = i;
                OnApplyPendingPurchase(pendingPurchasedProducts[_tmp]);
                yield return null;
            }
            pendingPurchasedProducts.Clear();
        }
    }

    public void OnApplyPendingPurchase(InAppProduct _product)
    {
        if (_product != null)
        {
            OnProccessPurchase(_product);
            NotifyPurchaseSuccess(_product);
            purchaserScript.SetPendingPurchaseToComplete(_product.productID);
        }
    }
    #endregion
}

// Enums for purchase method and reward type
public enum PurchaseType
{
    InAppPurchase,
    RewardedVideo
}

public enum RewardType
{
    Blitz = 5,
    RemoveAds = 6,
    Currency = 7,
    Guns = 8
}
[System.Serializable]
public class RewardItem
{
    public RewardType rewardType;
    public Sprite rewardImg;
    public string rewardDesc;
    public int amount;

}
[System.Serializable]
public enum IAPCategory
{
    Package = 0,
    SingleItem = 2,
    Blitz = 4
}

[System.Serializable]
public class InAppProduct
{
    public string productID;
    public string productName;
    [HideInInspector] public float price;
    [HideInInspector] public decimal localizedPrice;
    public string localizedPriceString;
    public ProductType type;
    public PurchaseType purchaseMethod;
    public IAPCategory inAppCategory;
    [HideInInspector]public GameObject displayBtnRef;
    public GameObject iapBtnRef;
    public Sprite icon;
    public Sprite bgImg;
    public List<RewardItem> rewards;
}
