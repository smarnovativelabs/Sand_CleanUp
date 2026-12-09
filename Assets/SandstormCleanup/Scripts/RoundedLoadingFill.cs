using UnityEngine;
using UnityEngine.UI;

namespace SandstormCleanup
{
    // Keeps the existing Image.fillAmount loading callbacks and rounds both ends.
    [RequireComponent(typeof(Image))]
    public sealed class RoundedLoadingFill : BaseMeshEffect
    {
        public override void ModifyMesh(VertexHelper mesh)
        {
            if (!IsActive()) return;
            var image = (Image)graphic;
            Rect rect = image.rectTransform.rect;
            float width = rect.width * Mathf.Clamp01(image.fillAmount);
            mesh.Clear();
            if (width < .01f) return;
            float radius = Mathf.Min(rect.height * .5f, width * .5f);
            float right = rect.xMin + width;
            Vector2[] centers = {
                new Vector2(right-radius,rect.yMax-radius),
                new Vector2(rect.xMin+radius,rect.yMax-radius),
                new Vector2(rect.xMin+radius,rect.yMin+radius),
                new Vector2(right-radius,rect.yMin+radius)
            };
            Add(mesh, new Vector2(rect.xMin+width*.5f,rect.center.y), rect);
            for(int corner=0;corner<4;corner++)
                for(int step=0;step<=12;step++)
                {
                    float angle=(corner*90+step*7.5f)*Mathf.Deg2Rad;
                    Add(mesh,centers[corner]+new Vector2(Mathf.Cos(angle),Mathf.Sin(angle))*radius,rect);
                }
            int count=mesh.currentVertCount-1;
            for(int i=1;i<=count;i++)mesh.AddTriangle(0,i,i==count?1:i+1);
        }
        static void Add(VertexHelper mesh,Vector2 point,Rect rect)
        {
            var vertex=UIVertex.simpleVert;
            vertex.position=point;
            vertex.color=Color.Lerp(new Color32(213,143,48,255),new Color32(255,224,145,255),Mathf.InverseLerp(rect.yMin,rect.yMax,point.y));
            vertex.uv0=Vector2.zero;
            mesh.AddVert(vertex);
        }
    }
}
