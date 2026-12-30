using UnityEngine;
namespace SandstormCleanup
{
    [CreateAssetMenu(menuName="Sandstorm/Tool")]
    public sealed class ToolData : ScriptableObject
    {
        public float range = 30, radius = 7, kilogramsPerSecond = 300;
        [Header("Base tank capacity (kg)")]
        [Tooltip("Shovel capacity before tank upgrades")]
        public float capacity = 3000;
        public float gun1Capacity = 4000, gun2Capacity = 14000, gun3Capacity = 20000;
        public float BaseCapacity(int tier)=>tier switch
        {
            1=>gun1Capacity, 2=>gun2Capacity, 3=>gun3Capacity, _=>capacity
        };
        [Header("Gameplay")]
        public float walkSpeed = 6, dumpPerSecond = 1800, coinsPerKg = 1f;
        public int baseUpgradeCost = 40, maximumLevel = 8;
        public float costGrowth = 1.7f, statGrowth = 1.22f;
    }
}
