using UnityEngine;
using UnityEngine.UI;

namespace SandstormCleanup
{
    // The pointer rotates around the upright truck badge. No texture or animation polling.
    [RequireComponent(typeof(CanvasRenderer))]
    public sealed class DumperArrow : MaskableGraphic
    {
        protected override void OnPopulateMesh(VertexHelper mesh)
        {
            mesh.Clear();
            for(int x=52;x<=68;x+=16)
            {
                Chevron(mesh,x,x+20,19,x+6,new Color32(4,28,42,255));
                Chevron(mesh,x+4,x+16,13,x+9,new Color32(24,241,255,255));
            }
        }

        static void Chevron(VertexHelper mesh,float back,float tip,float width,float notch,Color32 tint)
        {
            int start=mesh.currentVertCount;
            mesh.AddVert(new Vector3(back,width),tint,Vector2.zero);
            mesh.AddVert(new Vector3(tip,0),tint,Vector2.zero);
            mesh.AddVert(new Vector3(back,-width),tint,Vector2.zero);
            mesh.AddVert(new Vector3(notch,0),tint,Vector2.zero);
            mesh.AddTriangle(start,start+1,start+3);
            mesh.AddTriangle(start+1,start+2,start+3);
        }
    }
}
