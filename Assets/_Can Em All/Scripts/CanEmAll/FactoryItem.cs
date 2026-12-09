using System;
using UnityEngine;

namespace CanEmAll
{
    public enum FactoryItemKind { Creature, Can, Crate }

    public sealed class FactoryItem : ItemPickandPlace
    {
        public FactoryItemKind kind;
        public bool available = true;
        public bool Consumed { get; private set; }
        public FactoryCrate Container { get; set; }
        /// <summary>Owned by a machine (e.g. falling into the grinder): cannot be grabbed or stored any more.</summary>
        public bool Claimed { get; set; }
        public Action<FactoryItem> ReturnToPool;
        public Rigidbody Body => body;
        public override bool CanPickItem() => available && !Consumed && !isPlayerPicked && !Claimed;
        public void ResetForSpawn()
        {
            Consumed = false; Claimed = false; available = kind != FactoryItemKind.Creature;
            isPlayerPicked = false; itemCondition = ItemState.ready;
            Container = null; defaultParent = transform.parent;
            SetColliders(true);
            transform.localScale = Vector3.one * normalScale;
            foreach (var c in GetComponentsInChildren<Collider>()) c.enabled = true;
        }
        public bool Consume()
        {
            if (Consumed || isPlayerPicked || !available) return false;
            Consumed = true;
            if (Container) Container.Remove(this);
            ReturnToPool?.Invoke(this);
            if (ReturnToPool == null) gameObject.SetActive(false);
            return true;
        }
    }
}
