using UnityEngine;
namespace CanEmAll
{
    [DefaultExecutionOrder(-250)]
    public sealed class FactoryPitHazard : MonoBehaviour
    {
        public FactorySession session;
        public Bounds interior = new Bounds(new Vector3(-6.14f,-2,11.12f),new Vector3(2.85f,3,3.95f));
        [Min(.1f)] public float maxStaySeconds=4;
        [Tooltip("Jump height while inside the pit, in metres.")]
        [Min(0)] public float pitJumpHeight=10;
        RFPSFull.FPSRigidBodyWalker walker;
        float normalJumpHeight, normalVerticalLimit;
        bool boosted;
        void RestoreJump()
        {
            if(boosted && walker){walker.jumpSpeed=normalJumpHeight;walker.verticalSpeedLimit=normalVerticalLimit;}
            boosted=false;
        }
        void OnDisable(){RestoreJump();}
        public float Exposure { get; private set; }
        void Update()
        {
            if(!session || !session.player){RestoreJump();Exposure=0;return;}
            if(!walker) walker=session.player.GetComponent<RFPSFull.FPSRigidBodyWalker>();
            bool inside=interior.Contains(session.player.transform.position);
            if(inside && walker && !boosted)
            {
                normalJumpHeight=walker.jumpSpeed;
                normalVerticalLimit=walker.verticalSpeedLimit;
                walker.verticalSpeedLimit=Mathf.Max(normalVerticalLimit,Mathf.Sqrt(2*pitJumpHeight*-Physics.gravity.y));
                walker.jumpSpeed=Mathf.Max(normalJumpHeight,pitJumpHeight);
                boosted=true;
            }
            else if(!inside) RestoreJump();
            if(!inside || !session.MachinesRunning){Exposure=0;return;}
            Exposure+=Time.deltaTime;
            if(Exposure>=maxStaySeconds){Exposure=0;session.EndShiftFromPit();}
        }
    }
}
