using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using TMPro;

namespace CanEmAll
{
    public sealed class FactoryUpgradeScreen : MonoBehaviour
    {
        [System.Serializable]
        public class Card
        {
            public TextMeshProUGUI title, description, level, price, action;
            public Button button;
            public Image currency;
            [Tooltip("Icon drawn on top of the blank card (child of the card).")]
            public Image icon;
            public Image[] pips;
        }
        public RectTransform layout;
        public TextMeshProUGUI balance;
        public Card[] cards;
        public enum Category { All, Combat, Player, Production, Delivery, Vacuum }
        public Button[] categoryButtons;
        public Button previousPageButton, nextPageButton;
        public TextMeshProUGUI pageLabel;
        public Sprite categoryNormal, categorySelected;
        [Tooltip("Blank card (no icon) used behind every upgrade.")]
        public Sprite cardBackground;
        [Tooltip("Icon per UpgradeEffect, in enum order (Factory Upgrade Pieces sheet).")]
        public Sprite[] upgradeIcons;
        public int Page { get; private set; }
        public Category SelectedCategory { get; private set; }
        public int PageCount => Mathf.Max(1, Mathf.CeilToInt(filtered.Count / 6f));
        readonly List<FactoryUpgrade> filtered = new List<FactoryUpgrade>();
        FactorySession currentSession;
        bool navigationBound;
        FactoryUpgradeLockHint lockHint;
        public void ShowUnlockCondition(FactoryUpgrade upgrade)
        {
            if (!currentSession || !upgrade || !upgrade.prerequisite || currentSession.Level(upgrade.prerequisite) > 0) return;
            if (!lockHint) lockHint = GetComponent<FactoryUpgradeLockHint>();
            if (!lockHint) lockHint = gameObject.AddComponent<FactoryUpgradeLockHint>();
            lockHint.Show(this, upgrade);
        }
        public Vector2 layoutPosition = new Vector2(0, -20);
        public float defaultLayoutScale = .9f;
        public float layoutScale2208x1242 = .95f;
        public Button RevealUpgrade(FactoryUpgrade upgrade)
        {
            int index = filtered.IndexOf(upgrade);
            if (index < 0 || !currentSession) return null;
            int targetPage = index / 6;
            if (Page != targetPage) { Page = targetPage; Refresh(currentSession); }
            return cards[index % 6].button;
        }
        void BindNavigation()
        {
            if (navigationBound) return;
            navigationBound = true;
            for (int i = 0; i < categoryButtons.Length; i++)
            {
                var category = (Category)i;
                categoryButtons[i].onClick.AddListener(() => SelectCategory(category));
            }
            previousPageButton.onClick.AddListener(PreviousPage);
            nextPageButton.onClick.AddListener(NextPage);
        }
        public static Category CategoryFor(UpgradeEffect effect)
        {
            switch (effect)
            {
                case UpgradeEffect.Damage: case UpgradeEffect.PunchSpeed: // fists, bat and knife
                case UpgradeEffect.UnlockBat: case UpgradeEffect.UnlockKnife: return Category.Combat;
                case UpgradeEffect.ThrowForce: case UpgradeEffect.Movement: case UpgradeEffect.Stamina: return Category.Player;
                case UpgradeEffect.CanYield: case UpgradeEffect.ProcessingSpeed:
                case UpgradeEffect.ShinyCanChance: case UpgradeEffect.CopyCanChance:
                case UpgradeEffect.DoubleDipChance: case UpgradeEffect.CanValueBonus: return Category.Production;
                case UpgradeEffect.DeliveryCount: case UpgradeEffect.CreatureCount:
                case UpgradeEffect.ShiftTime: case UpgradeEffect.ShinyChance: case UpgradeEffect.CreatureTypes: return Category.Delivery;
                default: return Category.Vacuum; // the "GUNS" tab: vacuum and the all-guns upgrades
            }
        }
        public void SelectCategory(Category category)
        {
            if (lockHint) lockHint.Hide();
            SelectedCategory = category; Page = 0;
            if (currentSession) Refresh(currentSession);
        }
        public void NextPage() { if (lockHint) lockHint.Hide(); Page = Mathf.Min(Page + 1, PageCount - 1); if (currentSession) Refresh(currentSession); }
        public void PreviousPage() { if (lockHint) lockHint.Hide(); Page = Mathf.Max(0, Page - 1); if (currentSession) Refresh(currentSession); }
        public void Fit()
        {
            if (!layout) return;
            var area = ((RectTransform)layout.parent).rect;
            bool tutorial = currentSession && currentSession.Tutorial && currentSession.Tutorial.AwaitingUpgradePurchase;
            var canvas = layout.GetComponentInParent<Canvas>().rootCanvas;
            float reserved = tutorial
                ? Mathf.Clamp((Screen.safeArea.yMax - currentSession.Tutorial.UpgradeHintBottomScreenY + 20) / canvas.scaleFactor, 0, area.height * .45f)
                : 0f;
            float preferredScale = Screen.width == 2208 && Screen.height == 1242
                ? layoutScale2208x1242 : defaultLayoutScale;
            float scale = Mathf.Max(.01f, Mathf.Min(preferredScale, Mathf.Min((area.width - 24) / layout.rect.width, (area.height - reserved - 24) / layout.rect.height)));
            layout.localScale = Vector3.one * scale;
            var position = layoutPosition + Vector2.down * (reserved * .5f);
            position.x = Mathf.Clamp(position.x, area.xMin + 12 - layout.rect.xMin * scale, area.xMax - 12 - layout.rect.xMax * scale);
            position.y = Mathf.Clamp(position.y, area.yMin + 12 - layout.rect.yMin * scale, area.yMax - reserved - 12 - layout.rect.yMax * scale);
            layout.anchoredPosition = position;
        }
        void LateUpdate() { Fit(); }
        public void Refresh(FactorySession session)
        {
            currentSession = session;
            if (cards.Length == 0) return;
            BindNavigation();
            filtered.Clear();
            foreach (var upgrade in session.upgrades)
                if (upgrade && (SelectedCategory == Category.All || CategoryFor(upgrade.effect) == SelectedCategory)) filtered.Add(upgrade);
            Page = Mathf.Clamp(Page, 0, PageCount - 1);
            previousPageButton.interactable = Page > 0;
            nextPageButton.interactable = Page < PageCount - 1;
            pageLabel.text = (Page + 1) + " / " + PageCount;
            for (int i = 0; i < categoryButtons.Length; i++)
            {
                bool selected = i == (int)SelectedCategory;
                categoryButtons[i].image.sprite = selected ? categorySelected : categoryNormal;
                categoryButtons[i].GetComponentInChildren<TextMeshProUGUI>().color = selected ? new Color(.12f,.09f,.03f) : Color.white;
            }
            balance.text = session.Money.ToString("N0");
            for (int i = 0; i < cards.Length; i++)
            {
                int index = Page * 6 + i;
                var c = cards[i];
                var root = (RectTransform)c.title.transform.parent;
                root.gameObject.SetActive(i < 6 && index < filtered.Count);
                if (i >= 6 || index >= filtered.Count) continue;
                var u = filtered[index];
                var binding = c.button.GetComponent<FactoryUpgradeButton>();
                if (binding) { binding.session = session; binding.upgrade = u; binding.screen = this; }
                var cardClick = root.GetComponent<FactoryUpgradeCardClick>();
                if (!cardClick) cardClick = root.gameObject.AddComponent<FactoryUpgradeCardClick>();
                cardClick.screen = this; cardClick.session = session; cardClick.upgrade = u;
                if (cardBackground) root.GetComponent<Image>().sprite = cardBackground;
                int iconIndex = (int)u.effect;
                var icon = u.icon ? u.icon : iconIndex < upgradeIcons.Length ? upgradeIcons[iconIndex] : null;
                if (c.icon) { c.icon.sprite = icon; c.icon.enabled = icon; }
                int level = session.Level(u);
                bool max = level >= u.maxLevel;
                bool locked = u.prerequisite && session.Level(u.prerequisite) == 0;
                c.title.text = u.title.ToUpperInvariant();
                c.description.text = u.description;
                c.level.text = u.IsUnlock ? (max ? "OWNED" : "NEW WEAPON") : string.Empty;
                c.level.gameObject.SetActive(u.IsUnlock);
                c.button.interactable = locked || session.CanBuy(u);
                c.action.text = max ? (u.IsUnlock ? "UNLOCKED" : "MAXED") : locked ? "LOCKED" : u.IsUnlock ? "UNLOCK" : "UPGRADE";
                c.price.text = max || locked ? "" : u.Cost(level).ToString("N0");
                c.currency.enabled = !max && !locked;
                c.action.rectTransform.anchoredPosition = new Vector2(max || locked ? 0 : -43, 0);
                if (c.pips.Length > 0 && c.pips.Length < u.maxLevel)
                {
                    int oldCount = c.pips.Length;
                    var template = c.pips[oldCount - 1];
                    Vector2 spacing = oldCount > 1 ? template.rectTransform.anchoredPosition - c.pips[oldCount - 2].rectTransform.anchoredPosition : new Vector2(22, 0);
                    System.Array.Resize(ref c.pips, u.maxLevel);
                    for (int j = oldCount; j < c.pips.Length; j++)
                    {
                        c.pips[j] = Instantiate(template, template.transform.parent);
                        c.pips[j].rectTransform.anchoredPosition = template.rectTransform.anchoredPosition + spacing * (j - oldCount + 1);
                    }
                }
                foreach (var pip in c.pips) pip.color = new Color(.22f,.28f,.4f,1);
                for (int j=0;j<c.pips.Length;j++)
                {
                    c.pips[j].gameObject.SetActive(j < u.maxLevel);
                    if(j < level) c.pips[j].color = new Color(0,1,1,1);
                }
            }
        }
    }
}
