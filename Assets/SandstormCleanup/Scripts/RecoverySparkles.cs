using UnityEngine;
using UnityEngine.UI;

namespace SandstormCleanup
{
    // One UI graphic for all glints, in the same coordinate space as the inspection gesture.
    [RequireComponent(typeof(CanvasRenderer))]
    public sealed class RecoverySparkles : MaskableGraphic
    {
        static readonly Vector2[] Rays =
        {
            Vector2.up, new(.707f,.707f), Vector2.right, new(.707f,-.707f),
            Vector2.down, new(-.707f,-.707f), Vector2.left, new(-.707f,.707f)
        };
        float diameter, fade, clock;

        protected override void Awake()
        {
            base.Awake();
            raycastTarget=false;
        }

        internal void Tick(float size,float reveal)
        {
            float time=Mathf.Floor(Time.time*24)/24;
            float alpha=Mathf.SmoothStep(0,1,Mathf.InverseLerp(.65f,1,reveal));
            if(alpha==fade && (alpha==0 || (clock==time && Mathf.Approximately(size,diameter))))return;
            diameter=size;
            fade=alpha;
            clock=time;
            SetVerticesDirty();
        }

        protected override void OnPopulateMesh(VertexHelper vh)
        {
            vh.Clear();
            if(fade<=0)return;
            for(int i=0;i<10;i++)
            {
                float phase=Mathf.Repeat(clock*(.55f+.06f*(i%4))+i*.382f,1);
                float pulse=Mathf.Sin(phase*Mathf.PI);
                pulse*=pulse;
                float alpha=pulse*fade;
                if(alpha<.025f)continue;
                float angle=i*2.4f+.35f*clock;
                float radius=.36f+.075f*(i%4);
                Vector2 pos=rectTransform.rect.center+diameter*new Vector2(
                    radius*Mathf.Cos(angle),radius*Mathf.Sin(angle)+.13f*(phase-.5f));
                float size=diameter*(i%3==0?.072f:.045f)*(.35f+.65f*pulse);
                Fan(vh,pos,size*1.45f,new Color(1,.7f,.15f,.55f*alpha),new Color(1,.56f,.05f,0),false);
                Fan(vh,pos,size,new Color(1,1,.94f,alpha),new Color(1,.83f,.37f,.85f*alpha),true);
            }
        }

        static void Fan(VertexHelper vh,Vector2 pos,float size,Color32 inner,Color32 outer,bool star)
        {
            int start=vh.currentVertCount;
            vh.AddVert(pos,inner,Vector2.zero);
            for(int i=0;i<8;i++)
            {
                Vector2 ray=Rays[i];
                if(star)
                {
                    if((i&1)!=0)ray*=.22f;
                    ray.y*=1.28f;
                }
                vh.AddVert(pos+ray*size,outer,Vector2.zero);
            }
            for(int i=0;i<8;i++)vh.AddTriangle(start,start+1+i,start+1+(i+1)%8);
        }
    }
}
