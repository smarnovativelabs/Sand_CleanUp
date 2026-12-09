using System;
using UnityEngine;
namespace SandstormCleanup
{
    // UV2 is a unique atlas generated once in the editor. Samples stay in local space.
    public sealed class SandSurface : MonoBehaviour
    {
        public string id;
        public int resolution = 128;
        public float kgPerSquareMetre = 2;
        public int district;
        Texture2D mask;
        byte[] amounts;
        Color32[] colors;
        Vector3[] positions;
        float[] weights;
        bool dirty;
        public double InitialMass { get; private set; }
        public double RemainingMass { get; private set; }
        public float Cleared => InitialMass > 0 ? (float)(1 - RemainingMass / InitialMass) : 1;
        void Awake() => Initialize();
        public void Initialize()
        {
            if (mask) return;
            var mesh = GetComponent<MeshFilter>().sharedMesh;
            var vertices = mesh.vertices; var uv = mesh.uv2; var tris = mesh.triangles;
            int count = resolution * resolution;
            amounts = new byte[count]; colors = new Color32[count];
            positions = new Vector3[count]; weights = new float[count];
            for (int i=0;i<count;i++) { amounts[i]=255; colors[i]=new Color32(255,255,255,255); }
            if(uv.Length != vertices.Length) { Debug.LogError("Missing sand atlas: "+name,this); enabled=false; return; }
            for(int t=0;t<tris.Length;t+=3)
            {
                int ia=tris[t], ib=tris[t+1], ic=tris[t+2];
                Vector2 a=uv[ia], b=uv[ib], c=uv[ic];
                float determinant=Cross(b-a,c-a);
                if(Mathf.Abs(determinant)<.00000001f)continue;
                float worldArea=Vector3.Cross(transform.TransformVector(vertices[ib]-vertices[ia]),transform.TransformVector(vertices[ic]-vertices[ia])).magnitude*.5f;
                float weight=worldArea/(Mathf.Abs(determinant)*.5f*count)*kgPerSquareMetre;
                int x0=Mathf.Clamp(Mathf.FloorToInt(Mathf.Min(a.x,b.x,c.x)*resolution),0,resolution-1);
                int x1=Mathf.Clamp(Mathf.CeilToInt(Mathf.Max(a.x,b.x,c.x)*resolution),0,resolution-1);
                int y0=Mathf.Clamp(Mathf.FloorToInt(Mathf.Min(a.y,b.y,c.y)*resolution),0,resolution-1);
                int y1=Mathf.Clamp(Mathf.CeilToInt(Mathf.Max(a.y,b.y,c.y)*resolution),0,resolution-1);
                for(int y=y0;y<=y1;y++)for(int x=x0;x<=x1;x++)
                {
                    Vector2 p=new Vector2((x+.5f)/resolution,(y+.5f)/resolution)-a;
                    float v=Cross(p,c-a)/determinant, w=Cross(b-a,p)/determinant;
                    if(v<0||w<0||v+w>1)continue;
                    int k=y*resolution+x; positions[k]=vertices[ia]*(1-v-w)+vertices[ib]*v+vertices[ic]*w; weights[k]=weight;
                }
            }
            for(int i=0;i<count;i++) InitialMass+=weights[i];
            RemainingMass=InitialMass;
            mask=new Texture2D(resolution,resolution,TextureFormat.RGBA32,false,true){name="Sand mask "+id,wrapMode=TextureWrapMode.Clamp,filterMode=FilterMode.Bilinear};
            var block=new MaterialPropertyBlock();GetComponent<Renderer>().GetPropertyBlock(block);block.SetTexture("_SandMask",mask);GetComponent<Renderer>().SetPropertyBlock(block);
            dirty=true;Upload();
        }
        static float Cross(Vector2 a,Vector2 b)=>a.x*b.y-a.y*b.x;
        public float Remove(Vector3 worldPoint,float radius,float budget)
        {
            Initialize(); if(!enabled||budget<=0)return 0;
            float removed=0, r2=radius*radius;
            // Bound work to the ray-hit renderer; no city-wide scans and no GPU readback.
            for(int i=0;i<amounts.Length;i++)
            {
                if(weights[i]<=0||amounts[i]==0)continue;
                float d=(transform.TransformPoint(positions[i])-worldPoint).sqrMagnitude;
                if(d>r2)continue;
                float unit=weights[i]/255f;
                int take=Mathf.Min(amounts[i],Mathf.FloorToInt((budget-removed)/unit),Mathf.Max(1,Mathf.CeilToInt(64*(1-d/r2))));
                if(take<=0)continue;
                amounts[i]-=(byte)take;removed+=take*unit;colors[i]=new Color32(amounts[i],amounts[i],amounts[i],255);dirty=true;
            }
            RemainingMass=Math.Max(0,RemainingMass-removed);
            return removed;
        }
        void LateUpdate()=>Upload();
        void Upload(){if(!dirty||!mask)return;mask.SetPixels32(colors);mask.Apply(false,false);dirty=false;}
        public string Capture()=>Convert.ToBase64String(amounts);
        public void Restore(string data)
        {
            Initialize();var saved=Convert.FromBase64String(data);if(saved.Length!=amounts.Length)return;
            RemainingMass=0;
            for(int i=0;i<saved.Length;i++){amounts[i]=saved[i];colors[i]=new Color32(saved[i],saved[i],saved[i],255);RemainingMass+=weights[i]*saved[i]/255.0;}
            dirty=true;Upload();
        }
        void OnDestroy(){if(mask)Destroy(mask);}
    }
}
