using System;
using UnityEngine;
namespace SandstormCleanup
{
    // UV2 is a unique atlas generated once in the editor. Samples stay in local space.
    public sealed class SandSurface : MonoBehaviour
    {
        public string id;
        public const string PavingId="miner-city-paving";
        public bool VacuumOnly=>id=="miner-Roads.003" || id==PavingId;
        public const float PavingWidth=384f;
        bool protectCamp;
        public int resolution = 128;
        [Tooltip("Optional readable R8 coverage in UV2. Unassigned surfaces start fully covered.")]
        public Texture2D initialCoverage;
        public float kgPerSquareMetre = 2;
        public int district;
        Texture2D mask;
        byte[] amounts;
        Color32[] colors;
        Vector3[] positions;
        float[] weights;
        // One local-space box per contiguous run of mask samples. Skip distant
        // runs when a brush overlaps several large city meshes at once.
        const int Run=32;
        Bounds[] runs;
        MeshCollider atlasCollider;
        bool dirty;
        public double InitialMass { get; private set; }
        public double RemainingMass { get; private set; }
        public float Cleared => InitialMass > 0 ? (float)(1 - RemainingMass / InitialMass) : 1;
        void Awake() => Initialize();
        public void Initialize()
        {
            if (mask) return;
            protectCamp=MinerCamp.Active(this);
            int count = resolution * resolution;
            amounts = new byte[count];
            // R8 masks upload the amounts bytes directly: a quarter of the RGBA32 upload and no Color32 copy.
            // The shader reads .r, which is the same value in both formats.
            colors = SystemInfo.SupportsTextureFormat(TextureFormat.R8) ? null : new Color32[count];
            positions = new Vector3[count]; weights = new float[count];
            FillInitialMask();
            if(id==PavingId)InitializePaving();
            else InitializeMesh();
            ApplyCoverage();
            runs=new Bounds[(count+Run-1)/Run];
            for(int start=0;start<count;start+=Run)
            {
                bool valid=false;
                Bounds bounds=default;
                for(int i=start;i<Math.Min(count,start+Run);i++)
                {
                    if(weights[i]<=0)continue;
                    if(valid)bounds.Encapsulate(positions[i]);
                    else {bounds=new Bounds(positions[i],Vector3.zero);valid=true;}
                }
                runs[start/Run]=bounds;
            }
            if(id!=PavingId && TryGetComponent<MeshCollider>(out var col) && col.sharedMesh &&
               col.sharedMesh.isReadable && col.sharedMesh==GetComponent<MeshFilter>().sharedMesh)
                atlasCollider=col;
            mask=new Texture2D(resolution,resolution,colors==null?TextureFormat.R8:TextureFormat.RGBA32,false,true){name="Sand mask "+id,wrapMode=TextureWrapMode.Clamp,filterMode=FilterMode.Bilinear};
            var block=new MaterialPropertyBlock();GetComponent<Renderer>().GetPropertyBlock(block);
            block.SetTexture(id==PavingId?"_PavingCoverage":"_SandMask",mask);
            GetComponent<Renderer>().SetPropertyBlock(block);
            dirty=true;Upload();
        }
        void FillInitialMask()
        {
            int count=amounts.Length;
            if(initialCoverage)
            {
                if(initialCoverage.format!=TextureFormat.R8 || initialCoverage.width!=resolution ||
                   initialCoverage.height!=resolution || !initialCoverage.isReadable)
                    throw new InvalidOperationException("Invalid sand coverage for "+name);
                var coverage=initialCoverage.GetPixelData<byte>(0);
                for(int i=0;i<count;i++)SetSample(i,coverage[i]);
            }
            else for(int i=0;i<count;i++)SetSample(i,255);
        }
        void ApplyCoverage()
        {
            int count=amounts.Length;
            InitialMass=0;
            var toWorld=transform.localToWorldMatrix;
            bool entranceGrass=id=="miner-tunnel-grass";
            for(int i=0;i<count;i++)
            {
                // Unrasterized UV islands, including narrow trim with no sample
                // centres, have no collectible mass. Do not tint them as full.
                if(weights[i]<=0){SetSample(i,0);continue;}
                if(protectCamp)
                {
                    var p=toWorld.MultiplyPoint3x4(positions[i]);
                    bool approach=entranceGrass && MinerCamp.Approach(p);
                    if(!approach && !MinerCamp.Playable(p.x,p.z))
                    {
                        weights[i]=-1;
                        SetSample(i,0);
                    }
                    else if(entranceGrass)
                    {
                        // Keep a light, vacuumable coating where the verge meets the camp.
                        SetSample(i,GrassDust(p,amounts[i]));
                    }
                }
                if(weights[i]>0)InitialMass+=weights[i]*amounts[i]/255.0;
                if(amounts[i]==0 && weights[i]>0)ClearPadding(i);
            }
            RemainingMass=InitialMass;
        }
        static byte GrassDust(Vector3 p,byte coverage)
        {
            float density=1f-.7f*MinerCamp.VergeGrass(p);
            // Thin the drifts towards the protected meadow without covering the road.
            density=Mathf.Lerp(density,.32f,Mathf.SmoothStep(0,1,(p.z-220f)/7f));
            return (byte)Mathf.RoundToInt(coverage*density);
        }
        internal bool HasEdits=>version!=0;
        internal void RestoreInitialMask()
        {
            if(!HasEdits)return;
            FillInitialMask();
            ApplyCoverage();
            version=0;captured=null;capturedVersion=-1;Revision++;
            dirty=true;Upload();
        }
        void InitializePaving()
        {
            // One world-space mask across the whole flat paving mesh, independent of atlas seams.
            float step=PavingWidth/resolution;
            float y=GetComponent<Renderer>().bounds.center.y;
            var toLocal=transform.worldToLocalMatrix;
            for(int i=0;i<amounts.Length;i++)
            {
                if(amounts[i]==0)continue;
                var world=new Vector3((i%resolution+.5f)*step-PavingWidth*.5f,y,
                                      (i/resolution+.5f)*step-PavingWidth*.5f);
                positions[i]=toLocal.MultiplyPoint3x4(world);
                weights[i]=step*step*kgPerSquareMetre;
            }
        }
        void InitializeMesh()
        {
            var mesh=GetComponent<MeshFilter>().sharedMesh;
            var vertices=mesh.vertices;var uv=mesh.uv2;var tris=mesh.triangles;
            int count=amounts.Length;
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
        }
        static float Cross(Vector2 a,Vector2 b)=>a.x*b.y-a.y*b.x;
        void SetSample(int i,byte value){amounts[i]=value;if(colors!=null)colors[i]=new Color32(value,value,value,255);}
        // Bilinear filtering reads one pixel beyond a UV island. Those padding
        // pixels have no world position or mass, so the brush never hits them.
        void ClearPadding(int i)
        {
            int n=resolution,x=i%n;
            int left=x==0?0:1,right=x==n-1?0:1;
            int last=i+n<amounts.Length?i+n:i;
            for(int row=i>=n?i-n:i;row<=last;row+=n)
                for(int k=row-left;k<=row+right;k++)
                    if(weights[k]==0 && amounts[k]!=0)SetSample(k,0);
        }
        internal int SampleCount=>amounts.Length;
        internal void ConfirmEmpty()=>RemainingMass=0;
        internal Vector3 WorldSample(int i,Matrix4x4 matrix)=>matrix.MultiplyPoint3x4(positions[i]);
        internal float SampleMass(int index)=>weights[index]*amounts[index]/255f;
        internal Vector3 SamplePoint(int index)=>transform.TransformPoint(positions[index]);
        internal static int Revision {get;private set;}
        internal float VacuumSample(int i,float budget)
        {
            if(amounts[i]==0 || weights[i]<=0 || budget<=0)return 0;
            float unit=weights[i]/255f;
            int take=Mathf.Min((int)amounts[i],Mathf.FloorToInt(budget/unit));
            if(take<=0)return 0;
            SetSample(i,(byte)(amounts[i]-take));
            if(amounts[i]==0)ClearPadding(i);
            float mass=take*unit;
            RemainingMass=Math.Max(0,RemainingMass-mass);
            version++;Revision++;dirty=true;
            return mass;
        }
        // Index once per scene. Shared paving may belong to more than one site,
        // but each sample still has one authoritative amount and sale value.
        internal void RegisterSites(ContractSite[] jobs)
        {
            Initialize();
            var matrix=transform.localToWorldMatrix;
            foreach(var job in jobs)
            {
                bool whole=Array.IndexOf(job.landmarks,this)>=0;
                if(!whole && Array.IndexOf(job.coating,this)<0)continue;
                if(job.rule!=ContractSite.Rule.Cleanup && job.rule!=ContractSite.Rule.Emblem)continue;
                for(int i=0;i<weights.Length;i++)
                {
                    if(weights[i]<=0 || amounts[i]==0)continue;
                    var p=matrix.MultiplyPoint3x4(positions[i]);
                    if(!whole && !job.Contains(p))continue;
                    job.dust.Add((this,i,p));job.baseline+=SampleMass(i);
                }
            }
        }
        // Only UV padding may be discarded. Never forgive an uncollected grain.
        internal void FinishCleanMesh()
        {
            for(int i=0;i<amounts.Length;i++)if(amounts[i]!=0 && weights[i]!=0)return;
            Array.Clear(amounts,0,amounts.Length);
            if(colors!=null)Array.Clear(colors,0,colors.Length);
            dirty=true;version++;Revision++;
        }
        // A thin face can show the edge of a filtered texel whose centre lies
        // outside the brush. Collect exactly the taps used at the hit UV.
        internal float RemoveContact(RaycastHit hit,float budget)
        {
            if(!atlasCollider || hit.collider!=atlasCollider || hit.triangleIndex<0 || budget<=0)return 0;
            Vector2 uv=hit.textureCoord2*resolution-Vector2.one*.5f;
            int x=Mathf.FloorToInt(uv.x),y=Mathf.FloorToInt(uv.y);
            float removed=0;
            for(int j=0;j<=1;j++)for(int i=0;i<=1;i++)
            {
                float contribution=(1-Mathf.Abs(uv.x-x-i))*(1-Mathf.Abs(uv.y-y-j));
                if(contribution<.001f)continue;
                int k=Mathf.Clamp(y+j,0,resolution-1)*resolution+Mathf.Clamp(x+i,0,resolution-1);
                removed+=VacuumSample(k,budget-removed);
            }
            return removed;
        }
        public float Remove(Vector3 worldPoint,float radius,float budget,Vector3 axis=default)
        {
            Initialize(); if(!enabled||budget<=0||(protectCamp && MinerCamp.Protected(worldPoint)))return 0;
            float removed=0, r2=radius*radius;
            // Bound work to the ray-hit renderer; no city-wide scans and no GPU readback.
            // A 256x256 mask is 65k samples: one Transform.TransformPoint engine call each took ~25 ms
            // per stroke on a Helio P35. Samples are rejected in local space first; a local axis moves
            // at most |row of worldToLocal| per world metre, so the box below holds the whole brush sphere.
            var toWorld=transform.localToWorldMatrix; var toLocal=transform.worldToLocalMatrix;
            Vector3 c=toLocal.MultiplyPoint3x4(worldPoint);
            float ex=radius*1.001f*new Vector3(toLocal.m00,toLocal.m01,toLocal.m02).magnitude;
            float ey=radius*1.001f*new Vector3(toLocal.m10,toLocal.m11,toLocal.m12).magnitude;
            float ez=radius*1.001f*new Vector3(toLocal.m20,toLocal.m21,toLocal.m22).magnitude;
            var brush=new Bounds(c,new Vector3(ex,ey,ez)*2);
            for(int run=0;run<runs.Length && removed<budget;run++)
            {
                if(!runs[run].Intersects(brush))continue;
                int end=Math.Min((run+1)*Run,amounts.Length);
                for(int i=run*Run;i<end;i++)
                {
                    if(weights[i]<=0||amounts[i]==0)continue;
                    Vector3 p=positions[i];
                    if(Mathf.Abs(p.x-c.x)>ex||Mathf.Abs(p.y-c.y)>ey||Mathf.Abs(p.z-c.z)>ez)continue;
                    var delta=toWorld.MultiplyPoint3x4(p)-worldPoint;
                    float depth=Vector3.Dot(delta,axis);
                    float d=delta.sqrMagnitude+depth*depth;
                    if(d>r2)continue;
                    float unit=weights[i]/255f;
                    int take=Mathf.Min(amounts[i],Mathf.FloorToInt((budget-removed)/unit),Mathf.Max(1,Mathf.CeilToInt(64*(1-d/r2))));
                    if(take<=0)continue;
                    SetSample(i,(byte)(amounts[i]-take));removed+=take*unit;dirty=true;
                    if(amounts[i]==0)ClearPadding(i);
                }
            }
            if(removed>0){version++;Revision++;}
            RemainingMass=Math.Max(0,RemainingMass-removed);
            return removed;
        }
        void LateUpdate()=>Upload();
        void Upload(){if(!dirty||!mask)return;if(colors==null)mask.SetPixelData(amounts,0);else mask.SetPixels32(colors);mask.Apply(false,false);dirty=false;}
        public string Capture()=>Convert.ToBase64String(amounts);
        int version;
        byte[] captured;
        int capturedVersion=-1;
        /// <summary>Copy of the mask bytes so a background save can encode them; the same data Capture() encodes.
        /// The copy is never written to afterwards, so an unchanged surface hands out the same array again
        /// instead of copying (and allocating) its whole mask on every autosave.</summary>
        public byte[] CaptureBytes()
        {
            if(amounts==null)return null;
            if(captured==null||capturedVersion!=version){captured=(byte[])amounts.Clone();capturedVersion=version;}
            return captured;
        }
        public void Restore(string data)=>Restore(data,false);
        internal void Restore(string data,bool legacyGrass)
        {
            Initialize();var saved=Convert.FromBase64String(data);if(saved.Length!=amounts.Length)return;
            // Older saves forced the entire approach to zero. Only seed those
            // newly playable samples, leaving all prior vacuum strokes intact.
            if(legacyGrass && protectCamp && id=="miner-tunnel-grass" && initialCoverage)
            {
                var source=initialCoverage.GetPixelData<byte>(0);
                var matrix=transform.localToWorldMatrix;
                for(int i=0;i<saved.Length;i++)
                {
                    if(weights[i]<=0)continue;
                    var p=matrix.MultiplyPoint3x4(positions[i]);
                    if(MinerCamp.Approach(p))saved[i]=GrassDust(p,source[i]);
                    else if(p.z>=220)saved[i]=Math.Min(saved[i],GrassDust(p,source[i]));
                }
            }
            // Old saves included every untouched atlas. Drop those on the next save.
            if(!HasEdits && saved.AsSpan().SequenceEqual(amounts))return;
            RemainingMass=0;
            for(int i=0;i<saved.Length;i++){
                if(weights[i]<0){SetSample(i,0);continue;}
                SetSample(i,weights[i]==0?(byte)0:saved[i]);RemainingMass+=weights[i]*saved[i]/255.0;
            }
            // Repair the edges of strokes saved before padding was cleared.
            for(int i=0;i<saved.Length;i++)
                if(weights[i]>0 && amounts[i]==0)ClearPadding(i);
            version++;Revision++;dirty=true;Upload();
        }
        void OnDestroy(){if(mask)Destroy(mask);}
    }
}
