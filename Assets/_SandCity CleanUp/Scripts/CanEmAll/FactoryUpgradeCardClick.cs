using UnityEngine;
using UnityEngine.EventSystems;

namespace CanEmAll
{
    public sealed class FactoryUpgradeCardClick : MonoBehaviour, IPointerClickHandler
    {
        public FactoryUpgradeScreen screen;
        public FactorySession session;
        public FactoryUpgrade upgrade;
        public bool Locked => session && upgrade && upgrade.prerequisite && session.Level(upgrade.prerequisite) == 0;
        public void OnPointerClick(PointerEventData eventData)
        {
            if (eventData.button == PointerEventData.InputButton.Left && Locked)
                screen.ShowUnlockCondition(upgrade);
        }
    }
}
