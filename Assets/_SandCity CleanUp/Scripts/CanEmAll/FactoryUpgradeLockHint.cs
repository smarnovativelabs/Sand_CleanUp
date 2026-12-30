using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace CanEmAll
{
    public sealed class FactoryUpgradeLockHint : MonoBehaviour
    {
        [SerializeField] RectTransform panel;
        [SerializeField] TextMeshProUGUI message;
        [SerializeField] Button closeButton;
        float hideAt;
        readonly List<RaycastResult> hits = new List<RaycastResult>();
        public bool Visible => panel && panel.gameObject.activeSelf;
        void Awake() { BindClose(); Hide(); }
        public void EnsurePanel(FactoryUpgradeScreen screen)
        {
            if (!panel) Build(screen);
            BindClose();
        }
        void BindClose()
        {
            if (!closeButton) return;
            closeButton.onClick.RemoveListener(Hide);
            closeButton.onClick.AddListener(Hide);
        }

        public void Show(FactoryUpgradeScreen screen, FactoryUpgrade upgrade)
        {
            EnsurePanel(screen);
            string requirement = upgrade.prerequisite.IsUnlock
                ? "Unlock <color=#FFD66B>" + upgrade.prerequisite.title + "</color>"
                : "Upgrade <color=#FFD66B>" + upgrade.prerequisite.title + "</color> to level 1";
            message.text = requirement + " first to unlock <color=#FFD66B>" + upgrade.title + "</color>.";
            panel.gameObject.SetActive(true);
            panel.SetAsLastSibling();
            hideAt = Time.unscaledTime + 2f;
        }
        public void Hide() { if (panel) panel.gameObject.SetActive(false); }
        void OnDisable() => Hide();
        void OnDestroy() { if (Application.isPlaying && panel) Destroy(panel.gameObject); }
        void Update()
        {
            if (!Visible) return;
            if (Time.unscaledTime >= hideAt) { Hide(); return; }
            Vector2 position;
            if (Touchscreen.current != null && Touchscreen.current.primaryTouch.press.wasPressedThisFrame)
                position = Touchscreen.current.primaryTouch.position.ReadValue();
            else if (Mouse.current != null && Mouse.current.leftButton.wasPressedThisFrame)
                position = Mouse.current.position.ReadValue();
            else return;
            if (!EventSystem.current) return;
            hits.Clear();
            EventSystem.current.RaycastAll(new PointerEventData(EventSystem.current) { position = position }, hits);
            if (hits.Count > 0)
            {
                var target = hits[0].gameObject.transform;
                if (target.IsChildOf(panel)) return;
                var card = target.GetComponentInParent<FactoryUpgradeCardClick>();
                // Let the new card's click replace the condition and restart the timer.
                if (card && card.Locked) return;
            }
            Hide();
        }
        void Build(FactoryUpgradeScreen screen)
        {
            panel = new GameObject("Unlock Condition", typeof(RectTransform), typeof(Image), typeof(UnityEngine.UI.Outline)).GetComponent<RectTransform>();
            panel.SetParent(screen.layout, false);
            panel.anchorMin = panel.anchorMax = new Vector2(.5f, .5f);
            panel.sizeDelta = new Vector2(600, 150);
            panel.anchoredPosition = Vector2.zero;
            panel.GetComponent<Image>().color = new Color(.025f, .06f, .16f, .98f);
            var outline = panel.GetComponent<UnityEngine.UI.Outline>();
            outline.effectColor = new Color(1f, .72f, .15f); outline.effectDistance = new Vector2(3, -3);
            var title = Label("Heading", screen, new Vector2(18, -12), new Vector2(-65, -48));
            title.text = "UPGRADE LOCKED"; title.fontSize = 24; title.fontStyle = FontStyles.Bold;
            title.color = new Color(1, .83f, .4f);
            message = Label("Condition", screen, new Vector2(18, -52), new Vector2(-18, -132));
            message.fontSize = 23; message.enableAutoSizing = true; message.fontSizeMin = 17; message.fontSizeMax = 23;
            var close = new GameObject("Close", typeof(RectTransform), typeof(Image), typeof(Button));
            var rt = close.GetComponent<RectTransform>(); rt.SetParent(panel, false);
            rt.anchorMin = rt.anchorMax = new Vector2(1, 1); rt.pivot = new Vector2(1, 1);
            rt.anchoredPosition = new Vector2(-7, -7); rt.sizeDelta = new Vector2(48, 40);
            close.GetComponent<Image>().color = new Color(.18f, .25f, .4f);
            closeButton = close.GetComponent<Button>();
            var x = new GameObject("X", typeof(RectTransform), typeof(TextMeshProUGUI)).GetComponent<TextMeshProUGUI>();
            x.transform.SetParent(rt, false); x.rectTransform.anchorMin = Vector2.zero; x.rectTransform.anchorMax = Vector2.one;
            x.rectTransform.offsetMin = x.rectTransform.offsetMax = Vector2.zero;
            x.font = screen.pageLabel.font; x.text = "X"; x.fontSize = 26; x.alignment = TextAlignmentOptions.Center; x.raycastTarget = false;
        }
        TextMeshProUGUI Label(string name, FactoryUpgradeScreen screen, Vector2 topLeft, Vector2 bottomRight)
        {
            var label = new GameObject(name, typeof(RectTransform), typeof(TextMeshProUGUI)).GetComponent<TextMeshProUGUI>();
            label.transform.SetParent(panel, false);
            label.rectTransform.anchorMin = new Vector2(0, 1); label.rectTransform.anchorMax = Vector2.one;
            label.rectTransform.offsetMin = new Vector2(topLeft.x, bottomRight.y);
            label.rectTransform.offsetMax = new Vector2(bottomRight.x, topLeft.y);
            label.font = screen.pageLabel.font; label.color = Color.white; label.raycastTarget = false;
            return label;
        }
    }
}
