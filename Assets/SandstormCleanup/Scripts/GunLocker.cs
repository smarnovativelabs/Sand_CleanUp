using System;
using UnityEngine;

namespace SandstormCleanup
{
    public sealed partial class GunLocker : MonoBehaviour
    {
        [Serializable] public class Model
        {
            public string label;
            [Min(0)] public int unlockKg;
            [Min(0)] public int price;
            [Min(1)] public float tank,reach,radius;
            [Range(.1f,1)] public float depthRatio=1;
            public Model(string name,int cost,float kg,float range,float width,float depth,int unlock)
            {
                label=name;price=cost;tank=kg;reach=range;radius=width;depthRatio=depth;unlockKg=unlock;
            }
        }
        [Serializable] public class Progress
        {
            public bool owned;
            public int[] levels=new int[3];
        }
        [Serializable] public class Record
        {
            public int version=1,revision,equipped,movement;
            public Progress[] guns={new(),new(),new()};
        }
        public SaveSystem save;
        [Header("Fixed slot order • Standard, Wide, Disc")]
        public Model[] models={
            new("Standard",0,4000,15,7,1,0),
            new("Wide",80000,14000,30,11,.38f,100000),
            new("Disc",320000,20000,30,12,1,300000)};
        [Header("Range and width, power, tank")]
        public int[] prices={8000,16000,24000,40000,85000,135000,220000,260000};
        [Tooltip("Total sand cleaned in kg for each gun upgrade level, starting at level 1.")]
        [Min(0)] public int[] upgradeKg={4000,12000,25000,50000,85000,130000,200000,300000};
        [Min(1)] public float growth=1.22f;
        [Min(1)] public float basePower=300;
        [Header("Shared movement")]
        public int[] movementPrices={24000,50000,100000};
        public float[] movementBonus={0,.08f,.16f,.25f};
        Record state=new();
        UpgradeManager Manager=>save.upgrades;
        public int Equipped=>state.equipped;
        public Model Current=>models[Equipped];
        public int Revision=>state.revision;
        public bool Owned(int id)=>state.guns[id].owned;
        void OnEnable()=>StoreManager.PurchaseSucceeded+=OnPurchased;
        void OnDisable()=>StoreManager.PurchaseSucceeded-=OnPurchased;
        void OnPurchased(InAppProduct product)
        {
            if(product.rewards.Exists(r=>r.rewardType==RewardType.Guns) && save && save.ArmoryReady)
                EquipPendingPurchase();
        }
        internal void EquipPendingPurchase()
        {
            int number=StoreManager.PendingGunEquip;
            if(number<2 || number>3 || !StoreManager.PurchasedGun(number) || !Manager.wallet)return;
            ApplyPurchasedGuns();
            state.equipped=number-1;
            Commit(0);
            StoreManager.CompleteGunEquip();
        }
        void ApplyPurchasedGuns()
        {
            for(int id=1;id<state.guns.Length;id++)
            {
                if(Owned(id) || !StoreManager.PurchasedGun(id+1))continue;
                state.guns[id].owned=true;
            }
        }
        public int Level(int id,int stat)=>stat==3?state.movement:state.guns[id].levels[stat];
        public float Factor(int id,int stat)=>stat==3?1+movementBonus[Mathf.Clamp(state.movement,0,movementBonus.Length-1)]:Mathf.Pow(growth,Level(id,stat));
        public float Tank(int id)=>models[id].tank*Factor(id,2);
        public float Reach(int id)=>models[id].reach*Factor(id,0);
        public float Radius(int id)=>models[id].radius*Mathf.Sqrt(Factor(id,0));
        public float Power(int id)=>basePower*Factor(id,1);
        // Restored terrain and surface masks already include both sold and carried sand.
        public int CleanedKg
        {
            get
            {
                double removed=save.burial?save.burial.InitialMass-save.burial.RemainingMass:0;
                foreach(var surface in save.surfaces)
                    if(surface)removed+=surface.InitialMass-surface.RemainingMass;
                return Math.Max(0,(int)removed);
            }
        }
        public bool Unlocked(int id)=>Owned(id) || id==0 || CleanedKg>=models[id].unlockKg;
        public int Price(int id,int stat)
        {
            int level=Level(id,stat);
            var table=stat==3?movementPrices:prices;
            if(level>=table.Length)return 0;
            // The first copy of each gun stat level costs full price.
            if(stat<3)
                for(int other=0;other<state.guns.Length;other++)
                    if(other!=id && Owned(other) && Level(other,stat)>level)
                        return Mathf.Max(1,table[level]/10);
            return table[level];
        }
        public int RequiredKg(int id,int stat)
        {
            if(stat>=3)return 0;
            int level=Level(id,stat);
            return level<prices.Length && level<upgradeKg.Length?upgradeKg[level]:0;
        }
        internal bool CanUpgrade(int id,int stat)
        {
            int cost=Price(id,stat);
            return (stat==3 || Owned(id)) && cost>0 && Manager.Coins>=cost && CleanedKg>=RequiredKg(id,stat);
        }
        internal bool Upgrade(int id,int stat,int revision)
        {
            if(revision!=Revision || stat<0 || stat>3 || !CanUpgrade(id,stat))return false;
            int cost=Price(id,stat);
            if(stat==3)state.movement++;
            else state.guns[id].levels[stat]++;
            Commit(cost);
            return true;
        }
        internal bool Acquire(int id,bool equip,int revision)
        {
            if(revision!=Revision || id<0 || id>=models.Length || !Unlocked(id))return false;
            int price=Owned(id)?0:models[id].price;
            if(price<0 || Manager.Coins<price || (Owned(id) && (!equip || Equipped==id)))return false;
            state.guns[id].owned=true;
            if(equip)state.equipped=id;
            Commit(price);
            return true;
        }
        void Commit(int price)
        {
            state.revision++;
            Sync();
            if(price>0)Manager.ChangeCoins(-price);
            // The wallet copy is also the receipt if the level snapshot is interrupted.
            if(Manager.wallet)
            {
                Manager.wallet.playerData.sandArmory=JsonUtility.ToJson(state);
                if(save.CheckpointBusy)Manager.wallet.SavePlayerData();
            }
            save.SaveInBackground();
        }
        void Sync()
        {
            for(int i=0;i<4;i++)Manager.levels[i]=Level(Equipped,i);
            if(save.Tutorial)save.Tutorial.RefreshGunRack();
        }
        internal Record Capture()
        {
            var copy=new Record{revision=Revision,equipped=Equipped,movement=state.movement};
            for(int i=0;i<3;i++)
            {
                copy.guns[i].owned=Owned(i);
                Array.Copy(state.guns[i].levels,copy.guns[i].levels,3);
            }
            return copy;
        }
        static bool Valid(Record r)
        {
            if(r==null || r.version!=1 || r.guns==null || r.guns.Length!=3 || r.equipped<0 || r.equipped>2)return false;
            foreach(var g in r.guns)if(g?.levels==null || g.levels.Length!=3)return false;
            return true;
        }
        internal void Restore(Record record,bool legacy)
        {
            var receipt=Manager.wallet?Manager.wallet.playerData.sandArmory:null;
            if(!string.IsNullOrEmpty(receipt))
            {
                try
                {
                    var latest=JsonUtility.FromJson<Record>(receipt);
                    if(Valid(latest) && (!Valid(record) || latest.revision>record.revision))record=latest;
                }
                catch(ArgumentException){Debug.LogWarning("Invalid equipment receipt. Restoring city checkpoint.");}
            }
            if(Valid(record))state=record;
            else
            {
                state=new Record();
                if(legacy)
                {
                    var previous=Manager.levels;
                    state.equipped=previous[1]>=5?2:previous[1]>=2?1:0;
                    state.movement=previous[3];
                    for(int id=0;id<=Equipped;id++)
                    {
                        state.guns[id].owned=true;
                        Array.Copy(previous,state.guns[id].levels,3);
                    }
                }
            }
            foreach(var gun in state.guns)
                for(int i=0;i<3;i++)gun.levels[i]=Mathf.Clamp(gun.levels[i],0,prices.Length);
            if(Manager.wallet)ApplyPurchasedGuns();
            if(!Owned(Equipped))state.equipped=0;
            state.movement=Mathf.Clamp(state.movement,0,8);
            Sync();
        }
    }
}
