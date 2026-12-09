using System;
using System.Collections.Generic;
using UnityEngine;

namespace SandstormCleanup
{
    /// <summary>A real, walkable heightfield above the city. Only changed height samples are saved.</summary>
    [DefaultExecutionOrder(-500)]
    [RequireComponent(typeof(Terrain),typeof(TerrainCollider))]
    public sealed class DeepSandBurial : MonoBehaviour
    {
        [Serializable] public class Snapshot { public int resolution; public int[] indices; public float[] heights; }
        public float kilogramsPerCubicMetre=1;
        public float excavationFloor=-.25f;
        public float minimumBrushRadius=4;
        Terrain terrain;
        TerrainData source,data;
        float[,] heights,initial;
        readonly Dictionary<int,float> changes=new Dictionary<int,float>();
        int resolution,x0=int.MaxValue,z0=int.MaxValue,x1=-1,z1=-1;
        float stepX,stepZ,nextFlush;
        public double InitialMass {get;private set;}
        public double RemainingMass {get;private set;}
        public float RemovedMass=>(float)(InitialMass-RemainingMass);
        void Awake()=>Initialize();
        public void Initialize()
        {
            if(data)return;
            terrain=GetComponent<Terrain>();source=terrain.terrainData;
            data=Instantiate(source);data.name=source.name+" (runtime excavation)";
            terrain.terrainData=data;GetComponent<TerrainCollider>().terrainData=data;
            resolution=data.heightmapResolution;
            heights=data.GetHeights(0,0,resolution,resolution);initial=(float[,])heights.Clone();
            stepX=data.size.x/(resolution-1);stepZ=data.size.z/(resolution-1);
            double mass=0;
            for(int z=0;z<resolution;z++)for(int x=0;x<resolution;x++)
                mass+=Math.Max(0,transform.position.y+heights[z,x]*data.size.y-excavationFloor)*SampleArea(x,z)*kilogramsPerCubicMetre;
            InitialMass=RemainingMass=mass;
        }
        float SampleArea(int x,int z)=>stepX*stepZ*(x==0||x==resolution-1?.5f:1)*(z==0||z==resolution-1?.5f:1);
        public float SurfaceHeight(Vector3 world)
        {
            var t=terrain?terrain:GetComponent<Terrain>();
            return t.transform.position.y+t.SampleHeight(world);
        }
        public int District(Vector3 world)=>(world.x<0?0:2)+(world.z<0?0:1);
        public float Remove(Vector3 world,float radius,float budget)
        {
            Initialize();if(budget<=0||!float.IsFinite(budget))return 0;
            radius=Mathf.Max(radius,minimumBrushRadius);
            Vector3 local=world-transform.position;
            int minX=Mathf.Clamp(Mathf.FloorToInt((local.x-radius)/stepX),0,resolution-1);
            int maxX=Mathf.Clamp(Mathf.CeilToInt((local.x+radius)/stepX),0,resolution-1);
            int minZ=Mathf.Clamp(Mathf.FloorToInt((local.z-radius)/stepZ),0,resolution-1);
            int maxZ=Mathf.Clamp(Mathf.CeilToInt((local.z+radius)/stepZ),0,resolution-1);
            float floor=Mathf.Clamp01((excavationFloor-transform.position.y)/data.size.y);
            float sum=0;
            for(int z=minZ;z<=maxZ;z++)for(int x=minX;x<=maxX;x++)
                if(heights[z,x]>floor)sum+=Kernel(x,z,local,radius);
            if(sum<=0)return 0;
            float removed=0;
            for(int z=minZ;z<=maxZ;z++)for(int x=minX;x<=maxX;x++)
            {
                float k=Kernel(x,z,local,radius);if(k<=0||heights[z,x]<=floor)continue;
                float massPerNormalizedHeight=SampleArea(x,z)*kilogramsPerCubicMetre*data.size.y;
                float requested=Mathf.Min(budget*k/sum,Mathf.Max(0,budget-removed));
                float old=heights[z,x];
                float value=Mathf.Max(floor,old-requested/massPerNormalizedHeight);
                float actual=(old-value)*massPerNormalizedHeight;
                if(actual<=0)continue;
                heights[z,x]=value;removed+=actual;changes[z*resolution+x]=value;
                x0=Mathf.Min(x0,x);z0=Mathf.Min(z0,z);x1=Mathf.Max(x1,x);z1=Mathf.Max(z1,z);
            }
            RemainingMass=Math.Max(0,RemainingMass-removed);return removed;
        }
        float Kernel(int x,int z,Vector3 local,float radius)
        {
            float dx=x*stepX-local.x,dz=z*stepZ-local.z;
            float f=Mathf.Clamp01(1-(dx*dx+dz*dz)/(radius*radius));return f*f;
        }
        void LateUpdate(){if(Time.time>=nextFlush){Flush();nextFlush=Time.time+.1f;}}
        public void Flush()
        {
            if(x1<x0||z1<z0)return;
            int width=x1-x0+1,height=z1-z0+1;
            var patch=new float[height,width];
            for(int z=0;z<height;z++)for(int x=0;x<width;x++)patch[z,x]=heights[z0+z,x0+x];
            // Terrain rendering and TerrainCollider use the same updated heightfield.
            data.SetHeightsDelayLOD(x0,z0,patch);data.SyncHeightmap();terrain.Flush();
            x0=z0=int.MaxValue;x1=z1=-1;
        }
        public Snapshot Capture()
        {
            Initialize();var snapshot=new Snapshot{resolution=resolution,indices=new int[changes.Count],heights=new float[changes.Count]};
            int i=0;foreach(var pair in changes){snapshot.indices[i]=pair.Key;snapshot.heights[i]=pair.Value;i++;}return snapshot;
        }
        public void Restore(Snapshot snapshot)
        {
            Initialize();if(snapshot==null||snapshot.resolution!=resolution||snapshot.indices==null||snapshot.heights==null||snapshot.indices.Length!=snapshot.heights.Length)return;
            heights=(float[,])initial.Clone();changes.Clear();RemainingMass=InitialMass;
            float floor=Mathf.Clamp01((excavationFloor-transform.position.y)/data.size.y);
            for(int i=0;i<snapshot.indices.Length;i++){
                int index=snapshot.indices[i];if(index<0||index>=resolution*resolution||!float.IsFinite(snapshot.heights[i]))continue;
                int x=index%resolution,z=index/resolution;
                float value=Mathf.Clamp(snapshot.heights[i],floor,initial[z,x]);
                RemainingMass-=(heights[z,x]-value)*data.size.y*SampleArea(x,z)*kilogramsPerCubicMetre;
                heights[z,x]=value;changes[index]=value;
            }
            x0=z0=0;x1=z1=resolution-1;Flush();
        }
        void OnDestroy()
        {
            if(!data)return;
            if(terrain)terrain.terrainData=source;
            var collider=GetComponent<TerrainCollider>();if(collider)collider.terrainData=source;
            Destroy(data);
        }
    }
}
