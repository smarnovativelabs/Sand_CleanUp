using UnityEngine;
using UnityEngine.UI;
using TMPro;

namespace CanEmAll
{
    public sealed class FactoryRemoveAds : MonoBehaviour
    {
        public FactorySession session;
        public GameObject panel, entryButton;
        public RectTransform window;
        public Button purchaseButton;
        public TextMeshProUGUI priceText, statusText;
        public bool IsOpen => panel && panel.activeSelf;
        bool open, pending, savedBlocked, savedVisible;
        float savedTimeScale;
        CursorLockMode savedLock;
        InAppProduct product;

        bool Owned => PlayerPrefs.GetInt("RemoveAds", 0) == 1;
        void Awake() { panel.SetActive(false); }
        void OnEnable()
        {
            StoreManager.PurchaseSucceeded += Purchased;
            StoreManager.PurchaseFailed += Failed;
        }
        void OnDisable()
        {
            StoreManager.PurchaseSucceeded -= Purchased;
            StoreManager.PurchaseFailed -= Failed;
            Close();
        }
        void Update()
        {
            if (entryButton) entryButton.SetActive(!Owned);
            if (!open) return;
            if (Owned) { Close(); return; }
            var area = ((RectTransform)window.parent).rect;
            float scale = Mathf.Min(1f, area.width / 1000f, area.height / 800f);
            window.localScale = Vector3.one * scale;
            var store = StoreManager.Instance;
            product = store ? store.inAppProducts.Find(p => p.purchaseMethod == PurchaseType.InAppPurchase && p.rewards.Exists(r => r.rewardType == RewardType.RemoveAds)) : null;
            bool ready = store && store.isIAPInitialized && product != null;
            purchaseButton.interactable = ready && !pending;
            priceText.text = pending ? "PLEASE WAIT..." : ready ? product.localizedPriceString : "Store unavailable";
        }
        public void Open()
        {
            if (open || Owned || !session || Time.timeScale == 0) return;
            open = true;
            savedTimeScale = Time.timeScale;
            savedBlocked = session.player.input.Blocked;
            savedLock = Cursor.lockState; savedVisible = Cursor.visible;
            session.player.input.Blocked = true;
            session.player.input.ResetTouch();
            Time.timeScale = 0;
            Cursor.lockState = CursorLockMode.None; Cursor.visible = true;
            statusText.text = "";
            panel.transform.SetAsLastSibling(); panel.SetActive(true);
        }
        public void Close()
        {
            if (!open) return;
            open = false;
            panel.SetActive(false);
            Time.timeScale = savedTimeScale;
            if (session && session.player) session.player.input.Blocked = savedBlocked || session.InputLocked;
            Cursor.lockState = savedLock; Cursor.visible = savedVisible;
        }
        public void Purchase()
        {
            var store = StoreManager.Instance;
            if (pending || !store || !store.isIAPInitialized || product == null) return;
            pending = true; purchaseButton.interactable = false;
            try { store.OnRequestPurchase(product); }
            catch (System.Exception e) { Failed("Purchase unavailable. Please try again."); Debug.LogException(e); }
        }
        void Purchased(InAppProduct item)
        {
            if (!item.rewards.Exists(r => r.rewardType == RewardType.RemoveAds)) return;
            pending = false; Close(); entryButton.SetActive(false);
        }
        void Failed(string message)
        {
            if (!pending) return;
            pending = false;
            statusText.text = "Purchase not completed. You can try again.";
        }
    }
}
