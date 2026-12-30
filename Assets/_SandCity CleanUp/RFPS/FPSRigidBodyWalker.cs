// Movement core extracted from FPSRigidBodyWalker.cs by Azuline Studios.
// Source: Fps_Shooting_Commando/Assets/RFPSP/Scripts/Player/FPSRigidBodyWalker.cs.
// Factory adaptation: removes weapon, swimming, prone and shooter-manager dependencies;
// retains rigidbody velocity-change movement, RFPS speed ramps, diagonal limiting and jump formula.
using UnityEngine;

namespace CanEmAll.RFPS
{
    [RequireComponent(typeof(Rigidbody), typeof(CapsuleCollider), typeof(FactoryInput))]
    public sealed class FPSRigidBodyWalker : MonoBehaviour
    {
        public Transform CameraObj;
        public float walkSpeed = 4f, sprintSpeed = 7f, jumpSpeed = 1.2f;
        public float backwardSpeedPercentage = .6f, strafeSpeedPercentage = .8f;
        public float diagonalStrafeAmt = .7071f, maxVelocityChange = 10f;
        public float moveSpeedMult = 1f, slopeLimit = 45f;
        public bool grounded;
        public Rigidbody RigidbodyComponent { get; private set; }
        FactoryInput input;
        CapsuleCollider capsule;
        float inputXSmoothed, inputYSmoothed, speed, lastJump = -10;
        readonly RaycastHit[] groundHits = new RaycastHit[12];

        void Awake()
        {
            input = GetComponent<FactoryInput>();
            RigidbodyComponent = GetComponent<Rigidbody>();
            capsule = GetComponent<CapsuleCollider>();
            RigidbodyComponent.constraints = RigidbodyConstraints.FreezeRotation;
            RigidbodyComponent.interpolation = RigidbodyInterpolation.Interpolate;
            RigidbodyComponent.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
        }

        void FixedUpdate()
        {
            var dt = Time.fixedDeltaTime;
            var origin = transform.TransformPoint(capsule.center);
            var distance = capsule.height * .5f - capsule.radius * .9f + .12f;
            int count = Physics.SphereCastNonAlloc(origin, capsule.radius * .9f, Vector3.down,
                groundHits, distance, ~0, QueryTriggerInteraction.Ignore);
            grounded = false;
            for (int i = 0; i < count; i++)
                if (groundHits[i].collider != capsule && groundHits[i].rigidbody != RigidbodyComponent &&
                    Vector3.Angle(groundHits[i].normal, Vector3.up) <= slopeLimit) grounded = true;

            float x = input.Blocked ? 0 : input.moveX;
            float y = input.Blocked ? 0 : input.moveY;
            float response = 1 - Mathf.Exp(-(x == 0 && y == 0 ? 22 : 15) * dt);
            inputXSmoothed = Mathf.Lerp(inputXSmoothed, x, response);
            inputYSmoothed = Mathf.Lerp(inputYSmoothed, y, response);
            bool run = input.Sprint && y > .1f && !input.Blocked;
            speed = Mathf.MoveTowards(speed, (run ? sprintSpeed : walkSpeed) * moveSpeedMult, dt * (run ? 12 : 16));
            // Input is already radially clamped; a second diagonal multiplier causes a speed notch.
            var axes = Vector2.ClampMagnitude(new Vector2(inputXSmoothed, inputYSmoothed), 1);
            var direction = new Vector3(axes.x * strafeSpeedPercentage, 0,
                axes.y * (y < 0 ? backwardSpeedPercentage : 1));
            var yaw = Quaternion.Euler(0, CameraObj.eulerAngles.y, 0);
            var target = yaw * direction * speed;
            var change = target - RigidbodyComponent.linearVelocity;
            change.x = Mathf.Clamp(change.x, -maxVelocityChange, maxVelocityChange);
            change.z = Mathf.Clamp(change.z, -maxVelocityChange, maxVelocityChange);
            change.y = 0;
            RigidbodyComponent.AddForce(change * (grounded ? 1 : .12f), ForceMode.VelocityChange);
            if (input.ConsumeJump() && grounded && Time.time - lastJump > .3f && !input.Blocked)
            {
                lastJump = Time.time;
                RigidbodyComponent.AddForce(Vector3.up * Mathf.Sqrt(2f * jumpSpeed * -Physics.gravity.y), ForceMode.VelocityChange);
            }
        }
    }
}
