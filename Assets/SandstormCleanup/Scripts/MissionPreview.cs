using UnityEngine;
using UnityEngine.UI;
using System.Collections.Generic;

namespace SandstormCleanup
{
    // One Canvas draw, rebuilt only on selection or manual rotation.
    [RequireComponent(typeof(CanvasRenderer))]
    public sealed class MissionPreview : MaskableGraphic
    {
        public OutpostCampaign owner;
        public Mesh model;
        public float yaw=-28,zoom=1;
        readonly List<Vector3> vertices=new();
        readonly List<Color32> colors=new();
        readonly List<int> indices=new();
        readonly List<int> order=new();
        protected override void OnPopulateMesh(VertexHelper v)
        {
            v.Clear();
            if(!model)return;
            model.GetVertices(vertices);model.GetColors(colors);model.GetTriangles(indices,0);
            var rot=Quaternion.Euler(21,yaw,0);
            var size=rectTransform.rect.size;
            float scale=Mathf.Min(zoom*.72f,.95f)*Mathf.Min(size.x,size.y)/Mathf.Max(.001f,model.bounds.size.magnitude);
            for(int i=0;i<vertices.Count;i++)
                vertices[i]=rot*(vertices[i]-model.bounds.center)*scale;
            order.Clear();
            for(int i=0;i<indices.Count;i+=3)order.Add(i);
            order.Sort((a,b)=>Depth(b).CompareTo(Depth(a)));
            foreach(int k in order)
            {
                int a=indices[k],b=indices[k+1],c=indices[k+2];
                var n=Vector3.Cross(vertices[b]-vertices[a],vertices[c]-vertices[a]).normalized;
                if(n.z>=0)continue;
                Color tint=colors.Count>0?colors[a]:color;
                tint*=.78f+.22f*n.y-.12f*n.x;tint.a=1;
                int i=v.currentVertCount;
                Add(v,a,tint);Add(v,b,tint);Add(v,c,tint);
                v.AddTriangle(i,i+1,i+2);
            }
        }
        float Depth(int i)=>vertices[indices[i]].z+vertices[indices[i+1]].z+vertices[indices[i+2]].z;
        void Add(VertexHelper v,int i,Color tint){var p=vertices[i];p.z=0;v.AddVert(p,tint,Vector2.zero);}
    }
}
