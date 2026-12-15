using UnityEngine;
namespace SandstormCleanup
{
    public sealed class DumpsterZone : MonoBehaviour
    {
        public Transform outlet;
        public float radius=5;
        [Header("Deposited sand")]
        public string saveId;
        [Tooltip("Visual fill scale only: further deposits are still accepted and recorded after the mound reaches bin size.")]
        [Min(1)] public float pileFullAtKg=90000;
        public float DepositedKg { get; private set; }
        public string SaveId=>string.IsNullOrEmpty(saveId)
            ? "bin_"+Mathf.RoundToInt(transform.position.x*100)+"_"+Mathf.RoundToInt(transform.position.z*100)
            : saveId;
        SandBinPile pile;
        internal void SetTipProgress(float progress)
        {
            if(pile)pile.SetTipProgress(progress);
        }
        public bool PileBlocksAim(Ray aim,float distance)=>
            DepositedKg>0 && pile && isActiveAndEnabled && pile.BlocksAim(aim,distance);
        public Vector3 SandLandingPoint=>pile?pile.LandingPoint:(outlet?outlet.position:transform.position+Vector3.up);
        public void Deposit(float kilograms)
        {
            if(!float.IsFinite(kilograms)||kilograms<=0)return;
            RestoreDeposit(Mathf.Min(1e12f,DepositedKg+kilograms));
        }
        public void RestoreDeposit(float kilograms)
        {
            DepositedKg=float.IsFinite(kilograms)?Mathf.Clamp(kilograms,0,1e12f):0;
            if(DepositedKg>0&&!pile)pile=gameObject.AddComponent<SandBinPile>();
            if(pile)pile.SetAmount(DepositedKg,Mathf.Max(1,pileFullAtKg));
        }
        public bool Contains(Vector3 player)=>Vector2.Distance(new Vector2(player.x,player.z),new Vector2(transform.position.x,transform.position.z))<radius && Mathf.Abs(player.y-transform.position.y)<5;
    }
}
