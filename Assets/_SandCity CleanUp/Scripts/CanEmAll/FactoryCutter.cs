using UnityEngine;

namespace CanEmAll
{
    // Solid mesh contacts are shared by the player, torso and ragdoll limbs.
    [RequireComponent(typeof(Rigidbody))]
    public sealed class FactoryCutter : MonoBehaviour
    {
        public FactoryReceiver receiver;
        public float direction = 1;
        Rigidbody body;
        void Awake() => body = GetComponent<Rigidbody>();
        void FixedUpdate()
        {
            if (receiver)
                body.MoveRotation(body.rotation * Quaternion.AngleAxis(direction * receiver.RollerSpeed * Time.fixedDeltaTime, Vector3.right));
        }
        void OnCollisionEnter(Collision collision) => Contact(collision);
        void OnCollisionStay(Collision collision) => Contact(collision);
        void Contact(Collision collision)
        {
            if (!receiver || collision.contactCount == 0) return;
            var item = collision.collider.GetComponentInParent<FactoryItem>();
            if (item) receiver.CutterContact(item, collision.GetContact(0).point);
        }
    }
}
