using UnityEngine;
using UnityEngine.UI;

namespace SandstormCleanup
{
    // The pointer rotates around the upright truck badge. No texture or animation polling.
    public sealed class DumperArrow : MaskableGraphic
    {
        protected override void OnPopulateMesh(VertexHelper mesh)
        {
            mesh.Clear();
            Chevron(mesh, 30, 55, 17, 36, new Color32(6,38,40,255));
            Chevron(mesh, 33, 51, 12, 39, new Color32(255,197,66,255));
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
