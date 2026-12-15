using UnityEngine;
namespace SandstormCleanup
{
    public sealed class UpgradeManager : MonoBehaviour
    {
        public ToolData tool;
        public int[] levels=new int[4];
        public const int FirstVacuumLevel=1, WideLevel=3, DiscLevel=6;
        public int VacuumTier=>levels[1]>=DiscLevel?3:levels[1]>=WideLevel?2:levels[1]>=FirstVacuumLevel?1:0;
        public float TankCapacity(int tier)=>tool.BaseCapacity(tier)*Stat(2);
        public float Coins {get;set;}
        public float Stat(int index)=>Mathf.Pow(tool.statGrowth,levels[index]);
        public int Cost(int index)=>Mathf.CeilToInt(tool.baseUpgradeCost*Mathf.Pow(tool.costGrowth,levels[index]));
        public bool Purchase(int index)
        {
            if(index<0||index>=4||levels[index]>=tool.maximumLevel||Coins<Cost(index))return false;
            Coins-=Cost(index);levels[index]++;return true;
        }
    }
}
