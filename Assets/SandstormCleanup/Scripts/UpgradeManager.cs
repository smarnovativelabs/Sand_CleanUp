using UnityEngine;
namespace SandstormCleanup
{
    public sealed class UpgradeManager : MonoBehaviour
    {
        public ToolData tool;
        public GunLocker locker;
        public int[] levels=new int[4];
        public const int FirstVacuumLevel=0, WideLevel=2, DiscLevel=5;
        public int VacuumTier=>locker?locker.Equipped+1:levels[1]>=DiscLevel?3:levels[1]>=WideLevel?2:levels[1]>=FirstVacuumLevel?1:0;
        public float TankCapacity(int tier)=>locker && tier>0?locker.Tank(tier-1):tool.BaseCapacity(tier)*Stat(2);
        // Nonpersistent previews and verification slots must never touch the player's wallet.
        internal PlayerDataManager wallet;
        float localCoins;
        public float Coins
        {
            get=>wallet?wallet.playerData.playerCash:localCoins;
            internal set
            {
                if(wallet)throw new System.InvalidOperationException("Shared cash must be changed by transaction.");
                localCoins=value;
            }
        }
        internal void ChangeCoins(float delta)
        {
            if(wallet)wallet.ApplySandCash(delta);
            else localCoins+=delta;
        }
        public float Stat(int index)=>locker?locker.Factor(locker.Equipped,index):Mathf.Pow(tool.statGrowth,levels[index]);
        public int Cost(int index)=>locker?locker.Price(locker.Equipped,index):Mathf.CeilToInt(tool.baseUpgradeCost*Mathf.Pow(tool.costGrowth,levels[index]));
        public bool Purchase(int index)
        {
            if(locker)return locker.Upgrade(locker.Equipped,index,locker.Revision);
            if(index<0||index>=4||levels[index]>=tool.maximumLevel||Coins<Cost(index))return false;
            ChangeCoins(-Cost(index));levels[index]++;return true;
        }
    }
}
