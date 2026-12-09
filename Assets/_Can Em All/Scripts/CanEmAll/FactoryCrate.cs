using System.Collections.Generic;
using UnityEngine;
namespace CanEmAll
{
    public sealed class FactoryCrate : MonoBehaviour
    {
        public int capacity = 12;
        public Vector3 innerSize = new Vector3(1.2f,.7f,.85f);
        public readonly List<FactoryItem> Contents = new List<FactoryItem>();
        public FactoryItem Item { get; private set; }
        bool carried;
        Vector3 returnPosition;
        Quaternion returnRotation;
        float chuteReturnAt = -1;
        [Tooltip("Return a dropped basket to its starting position below this world height.")]
        public float returnBelowY = -4f;
        readonly Dictionary<FactoryItem,RigidbodyInterpolation> interpolation=new Dictionary<FactoryItem,RigidbodyInterpolation>();
        void Awake()
        {
            Item=GetComponent<FactoryItem>();
            returnPosition = transform.position;
            returnRotation = transform.rotation;
            // Reference basket keeps its opening up even after a throw.
            GetComponent<Rigidbody>().constraints |= RigidbodyConstraints.FreezeRotationX | RigidbodyConstraints.FreezeRotationZ;
        }
        bool Inside(FactoryItem item)
        {
            var p=transform.InverseTransformPoint(item.Body.worldCenterOfMass);
            return Mathf.Abs(p.x)<innerSize.x*.5f && Mathf.Abs(p.z)<innerSize.z*.5f && p.y>-.08f && p.y<innerSize.y+.15f;
        }
        void OnTriggerStay(Collider other)
        {
            if(Item.isPlayerPicked)return;
            var item=other.GetComponentInParent<FactoryItem>();
            if(item && item!=Item && item.kind!=FactoryItemKind.Crate && item.CanPickItem() && !item.Container && Inside(item))TryStore(item);
        }
        public bool TryStore(FactoryItem item)
        {
            if(!item || item.Consumed || item.isPlayerPicked || item.Claimed || !item.available || item.kind==FactoryItemKind.Crate)return false;
            if(item.Container==this)return true;
            if(Contents.Count>=capacity || Item.isPlayerPicked || !Inside(item))return false;
            if(item.Container)item.Container.Remove(item);
            Contents.Add(item);item.Container=this;
            // Keep the actual landing pose: the floor, walls and other cans settle it naturally.
            item.Body.isKinematic=false;
            return true;
        }
        public void PrepareCarry()
        {
            carried=true;
            foreach(var item in Contents)
            {
                var ragdoll=item.GetComponent<FactoryCreatureRagdoll>();if(ragdoll)ragdoll.Suspend();
                item.Body.linearVelocity=Vector3.zero;item.Body.angularVelocity=Vector3.zero;
                interpolation[item]=item.Body.interpolation;item.Body.interpolation=RigidbodyInterpolation.None;
                item.Body.isKinematic=true;item.transform.SetParent(transform,true);
            }
        }
        void FixedUpdate()
        {
            if (Item.isPlayerPicked) chuteReturnAt = -1;
            if(carried && !Item.isPlayerPicked && Item.itemCondition==ItemPickandPlace.ItemState.ready)ReleaseContents();
            if(carried)return;
            for(int i=Contents.Count-1;i>=0;i--)
            {
                var item=Contents[i];
                if(!item || item.Consumed || !item.gameObject.activeInHierarchy){Contents.RemoveAt(i);continue;}
                if(!Inside(item))Remove(item);
            }
            if (!Item.isPlayerPicked && Item.itemCondition == ItemPickandPlace.ItemState.ready
                && (Item.Body.position.y < returnBelowY || (chuteReturnAt >= 0 && Time.time >= chuteReturnAt)))
                ReturnFromChute();
        }
        public void ScheduleChuteReturn()
        {
            // Let the basket visibly fall in before recycling it, even if it
            // comes to rest on the funnel mesh above the out-of-bounds height.
            if (!Item.isPlayerPicked && chuteReturnAt < 0) chuteReturnAt = Time.time + 2f;
        }
        void ReturnFromChute()
        {
            chuteReturnAt = -1;
            // Baskets are not pooled with cans/creatures, so the session's fallen-item
            // rescue never visits them. Preserve any unsold contents when returning.
            Vector3 oldPosition = transform.position;
            Quaternion rotationDelta = returnRotation * Quaternion.Inverse(transform.rotation);
            foreach (var item in Contents)
            {
                Vector3 position = returnPosition + rotationDelta * (item.transform.position - oldPosition);
                Quaternion rotation = rotationDelta * item.transform.rotation;
                item.transform.SetPositionAndRotation(position, rotation);
                item.Body.position = position;
                item.Body.rotation = rotation;
                if (!item.Body.isKinematic)
                {
                    item.Body.linearVelocity = Vector3.zero;
                    item.Body.angularVelocity = Vector3.zero;
                }
            }
            transform.SetPositionAndRotation(returnPosition, returnRotation);
            Item.Body.position = returnPosition;
            Item.Body.rotation = returnRotation;
            if (!Item.Body.isKinematic)
            {
                Item.Body.linearVelocity = Vector3.zero;
                Item.Body.angularVelocity = Vector3.zero;
            }
            Item.Body.WakeUp();
        }
        public void ReleaseContents()
        {
            if(!carried)return;carried=false;
            foreach(var item in Contents)
            {
                item.transform.SetParent(null,true);item.Body.isKinematic=false;
                if(interpolation.TryGetValue(item,out var mode)){item.Body.interpolation=mode;interpolation.Remove(item);}
                item.Body.linearVelocity=Item.Body.linearVelocity;item.Body.angularVelocity=Vector3.zero;
            }
        }
        public void Remove(FactoryItem item)
        {
            if(!Contents.Remove(item))return;
            item.Container=null;item.transform.SetParent(null,true);item.Body.isKinematic=false;
            if(interpolation.TryGetValue(item,out var mode)){item.Body.interpolation=mode;interpolation.Remove(item);}
        }
        public void EmptyInto(FactoryReceiver receiver)
        {
            for(int i=Contents.Count-1;i>=0;i--)receiver.Accept(Contents[i]);
        }
    }
}
