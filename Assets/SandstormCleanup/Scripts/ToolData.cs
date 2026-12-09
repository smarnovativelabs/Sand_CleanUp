using UnityEngine;
namespace SandstormCleanup
{
    [CreateAssetMenu(menuName="Sandstorm/Tool")]
    public sealed class ToolData : ScriptableObject
    {
        public float range = 30, radius = 7, kilogramsPerSecond = 300, capacity = 9000;
        public float walkSpeed = 6, dumpPerSecond = 1800, coinsPerKg = 2;
        public int baseUpgradeCost = 40, maximumLevel = 8;
        public float costGrowth = 1.7f, statGrowth = 1.22f;
    }
}
