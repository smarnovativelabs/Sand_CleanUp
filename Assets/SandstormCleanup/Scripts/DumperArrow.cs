using UnityEngine;
using UnityEngine.UI;

namespace SandstormCleanup
{
    // The pointer rotates around the upright truck badge. No texture or animation polling.
    public sealed class DumperArrow : MaskableGraphic
    {
        internal bool mission;
        protected override void OnPopulateMesh(VertexHelper mesh)
        {
            mesh.Clear();
            if(mission)
            {
                // One continuous silhouette, with a thin antialiased rim.
                Disc(mesh,29,new Color32(6,38,40,242));
                Disc(mesh,26,new Color32(255,197,66,255));
                Disc(mesh,23,new Color32(10,59,60,255));
                Chevron(mesh,-10,14,16,-1,new Color32(255,218,130,255));
                return;
            }
            Chevron(mesh, 30, 55, 17, 36, new Color32(6,38,40,255));
            Chevron(mesh, 33, 51, 12, 39, new Color32(255,197,66,255));
        }

        static void Disc(VertexHelper mesh,float radius,Color32 tint)
        {
            int start=mesh.currentVertCount;
            mesh.AddVert(Vector3.zero,tint,Vector2.zero);
            var fade=tint;fade.a=0;
            for(int i=0;i<=32;i++)
            {
                float a=i*Mathf.PI/16;
                var d=new Vector3(Mathf.Cos(a),Mathf.Sin(a));
                int k=mesh.currentVertCount;
                mesh.AddVert(d*radius,tint,Vector2.zero);
                mesh.AddVert(d*(radius+1.5f),fade,Vector2.zero);
                if(i==0)continue;
                mesh.AddTriangle(start,k,k-2);
                mesh.AddTriangle(k-2,k,k+1);
                mesh.AddTriangle(k-2,k+1,k-1);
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
