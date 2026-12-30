using UnityEngine;
namespace CanEmAll
{
    public sealed class FactoryUpgradeButton : MonoBehaviour
    {
        public FactorySession session;
        public FactoryUpgrade upgrade;
        public FactoryUpgradeScreen screen;
        public void Buy()
        {
            if (!session || !upgrade) return;
            if (upgrade.prerequisite && session.Level(upgrade.prerequisite) == 0)
            {
                if (screen) screen.ShowUnlockCondition(upgrade);
                return;
            }
            session.Buy(upgrade);
        }
    }
}
