using UnityEngine;

namespace CanEmAll
{
    // Apply after the carry clip and view-model sway: contact follows the actual carried crate.
    [DefaultExecutionOrder(200)]
    public sealed class FactoryCrateGrip : MonoBehaviour
    {
        public FactoryHands hands;
        public Vector3 rightGrip = new Vector3(.72f, .6f, -.05f);
        public float blendSpeed = 8;
        sealed class Arm
        {
            public Transform upper, lower, wrist, middle, index, pinky;
            public Vector3 rest;
        }
        Arm left, right;
        float weight;
        Vector3 rigScale;
        Transform Find(string name)
        {
            foreach (var t in hands.motionRoot.GetComponentsInChildren<Transform>()) if (t.name == name) return t;
            return null;
        }
        Arm Create(string prefix)
        {
            var arm = new Arm { upper=Find(prefix+"Upper1"), lower=Find(prefix+"Forearm1"), wrist=Find(prefix+"Hand"), middle=Find(prefix+"Mid1"), index=Find(prefix+"Index1"), pinky=Find(prefix+"Pinky1") };
            arm.rest = arm.upper.parent.localPosition;
            return arm;
        }
        void Awake() { if (!hands) hands=GetComponent<FactoryHands>(); rigScale=hands.motionRoot.localScale; left=Create("LArm"); right=Create("RArm"); }
        void Update() { left.upper.parent.localPosition=left.rest; right.upper.parent.localPosition=right.rest; }
        void LateUpdate()
        {
            var player=hands.player;
            var item=player.Held;
            bool gripping=item && item.kind==FactoryItemKind.Crate;
            float target=gripping ? Mathf.Clamp01(1-Vector3.Distance(item.transform.localPosition,item.pickedPosition)*3) : 0;
            weight=Mathf.MoveTowards(weight,target,Time.deltaTime*blendSpeed);
            hands.motionRoot.localScale=rigScale*Mathf.Lerp(1,1.6f,weight);
            if (!gripping || weight<=0) return;
            Apply(left,-1,item.transform); Apply(right,1,item.transform);
        }
        void Apply(Arm arm,int side,Transform crate)
        {
            var camera=hands.player.view.transform;
            var target=crate.TransformPoint(new Vector3(side*rightGrip.x,rightGrip.y,rightGrip.z));
            float a=Vector3.Distance(arm.upper.position,arm.lower.position), b=Vector3.Distance(arm.lower.position,arm.wrist.position);
            var shoulder=camera.TransformPoint(new Vector3(side*.4f,-.64f,.3f));
            // View-model shoulders stay below frame; move them forward rather than stretch the skin.
            var direction=(target-shoulder).normalized;
            shoulder=target-direction*Mathf.Min(Vector3.Distance(target,shoulder),a+b-.025f);
            arm.upper.parent.position+= (shoulder-arm.upper.position)*weight;
            shoulder=arm.upper.position;
            direction=(target-shoulder).normalized;
            float distance=Mathf.Clamp(Vector3.Distance(target,shoulder),.01f,a+b-.001f);
            float along=(a*a-b*b+distance*distance)/(2*distance);
            var pole=camera.TransformPoint(new Vector3(side*.85f,-.8f,.3f));
            var bend=Vector3.ProjectOnPlane(pole-shoulder,direction).normalized;
            var elbow=shoulder+direction*along+bend*Mathf.Sqrt(Mathf.Max(0,a*a-along*along));
            var upper=Quaternion.FromToRotation(arm.lower.position-shoulder,elbow-shoulder)*arm.upper.rotation;
            arm.upper.rotation=Quaternion.Slerp(arm.upper.rotation,upper,weight);
            var lower=Quaternion.FromToRotation(arm.wrist.position-arm.lower.position,target-arm.lower.position)*arm.lower.rotation;
            arm.lower.rotation=Quaternion.Slerp(arm.lower.rotation,lower,weight);
            var current=Quaternion.LookRotation(arm.middle.position-arm.wrist.position,arm.index.position-arm.pinky.position);
            var desired=Quaternion.LookRotation(crate.TransformDirection(new Vector3(-side,0,.15f)),-crate.forward);
            arm.wrist.rotation=Quaternion.Slerp(arm.wrist.rotation,desired*Quaternion.Inverse(current)*arm.wrist.rotation,weight);
        }
        void OnDisable() { if(left!=null) {left.upper.parent.localPosition=left.rest;right.upper.parent.localPosition=right.rest;hands.motionRoot.localScale=rigScale;} weight=0; }
    }
}


