using UnityEngine;

namespace SandstormCleanup
{
    // One controller per opening. The two entrance panels share the same proximity check.
    public sealed class OutpostDoor : MonoBehaviour
    {
        public Transform player;
        public Rigidbody[] panels;
        public SkinnedMeshRenderer[] visuals;
        public int[] channels;
        public float[] slides;
        public bool slideAlongX;
        Vector3[] closed;
        bool opening;
        float progress, nextCheck;
        public bool IsOpen => opening && progress >= .9f;

        void Awake()
        {
            closed = new Vector3[panels.Length];
            for(int i=0;i<panels.Length;i++) closed[i]=panels[i].position;
        }

        void FixedUpdate()
        {
            if(!player)return;
            if(Time.fixedTime >= nextCheck)
            {
                var delta = player.position - transform.position;
                if(slideAlongX) (delta.x,delta.z)=(delta.z,delta.x);
                // Wider exit threshold keeps the panels open while crossing or turning around.
                float depth = opening ? 3.5f : 2.6f;
                opening = Mathf.Abs(delta.y)<1.65f && Mathf.Abs(delta.x)<depth &&
                          Mathf.Abs(delta.z)<(opening ? 2.25f : 1.6f);
                nextCheck = Time.fixedTime + (delta.sqrMagnitude>144f ? .4f : .08f);
            }
            float goal = opening ? 1f : 0f;
            if(progress==goal)return;
            progress=Mathf.MoveTowards(progress,goal,Time.fixedDeltaTime*(opening ? 2.6f : 1.8f));
            float fraction=Mathf.SmoothStep(0,1,progress);
            for(int i=0;i<panels.Length;i++)
            {
                // Base Container leaves move with their rigidbodies. Older doors use blend shapes.
                if(visuals!=null && i<visuals.Length && visuals[i])
                    visuals[i].SetBlendShapeWeight(channels[i],fraction*100);
                panels[i].MovePosition(closed[i]+(slideAlongX?Vector3.right:Vector3.forward)*(slides[i]*fraction));
            }
        }
    }
}
