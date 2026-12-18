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
            if (image.sprite)
            {
                DrawBar(mesh, image, rect, width);
                return;
            }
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
        // Loading_Full includes a second frame. Sample only its inner track so
        // the bright tip follows the animated amount over Loading_Empty.
        static void DrawBar(VertexHelper mesh, Image image, Rect rect, float width)
        {
            var uv = UnityEngine.Sprites.DataUtility.GetOuterUV(image.sprite);
            float left = image.fillOrigin == (int)Image.OriginHorizontal.Right
                ? rect.xMax - width : rect.xMin;
            float right = left + width;
            // Coordinates in the 2034 x 221 source slice, independent of import scale.
            const float trackWidth = 1860f;
            const float cap = 82f;
            float scale = rect.width / trackWidth;
            float edge = Mathf.Min(cap * scale, width * .5f);
            float sampleEdge = edge / scale;
            void Vertex(float x, float sourceX, float y)
            {
                float u = Mathf.Lerp(uv.x, uv.z, (85f + sourceX) / 2034f);
                float v = Mathf.Lerp(uv.y, uv.w, (64f + 80f * y) / 221f);
                mesh.AddVert(new Vector3(x, rect.yMin + y * rect.height), image.color, new Vector2(u, v));
            }

            // Cut the outer columns to the chevron so they exclude the cyan rim.
            void Column(float x, float sourceX, float inset = 0)
            {
                int i = mesh.currentVertCount;
                Vertex(x + inset * scale, sourceX + inset, 0);
                Vertex(x, sourceX, .5f);
                Vertex(x + inset * scale, sourceX + inset, 1);
                if (i == 0) return;
                for (int j = i; j < i + 2; j++)
                {
                    mesh.AddTriangle(j - 3, j - 2, j);
                    mesh.AddTriangle(j, j - 2, j + 1);
                }
            }

            float bevel = Mathf.Min(30f, sampleEdge);
            Column(left, 0, bevel);
            Column(left + edge, sampleEdge);
            Column(right - edge, trackWidth - sampleEdge);
            Column(right, trackWidth, -bevel);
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
