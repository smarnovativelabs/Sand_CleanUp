using System;
using System.Collections.Generic;
using UnityEngine;

namespace SandstormCleanup
{
    // Keep the ramp and its sandy shoulders cleanable up to the flat camp meadow.
    internal static class MinerCamp
    {
        public const float Left=-113, Right=64, StartZ=225;
        public const float ApproachLeft=-19, ApproachRight=6, ApproachEndZ=248;
        public static bool Contains(Vector3 p)=>p.z>=StartZ && p.x>=Left && p.x<=Right;
        public static bool Approach(Vector3 p)=>p.z>=StartZ && p.z<ApproachEndZ && p.x>=ApproachLeft && p.x<=ApproachRight;
        public static bool Protected(Vector3 p)=>Contains(p) && !Approach(p);
        public static bool Active(Component owner)=>owner.gameObject.scene.name=="Sand_Miner";
        // Grass shoulders beside Roads.003, tapering into the dunes below the crest.
        public static float VergeGrass(Vector3 p)
        {
            if(p.z<204 || p.z>233 || p.x<-19 || p.x>6)return 0;
            float lateral=Mathf.Abs(p.x+6.25f);
            if(lateral<3.95f)return 0;
            float taper=Mathf.SmoothStep(0,1,(p.z-204)/6f);
            float meadow=Mathf.SmoothStep(0,3.5f,(p.z-220)/8f);
            float drift=(Mathf.PerlinNoise(8+p.x*.43f,p.z*.39f)-.5f)*1.7f;
            float edge=4.1f+3.6f*taper+meadow+drift;
            return taper*Mathf.Clamp01((edge-lateral)/2.7f);
        }

        // Inside edges of Sand_City / Rocky Cliff | Long Bluff.005, sampled
        // from above in world metres (z, west, east). Keep a small seam
        // allowance for the bluff overhang and the last row of paving.
        static readonly Vector3[] rim={
            new(-184,-60,-38),new(-178,-65,-36),new(-174,-66,43),
            new(-170,-69,89),new(-162,-77,91),new(-146,-99,97),
            new(-130,-107,103),new(-125,-109,106),new(-123,-169,107),
            new(-110,-168,118),new(-90,-166,115),new(-64,-168,117),
            new(-42,-165,116),new(-14,-169,116),new(-5,-164,119),
            new(6,-160,126),new(18,-159,128),new(42,-139,135),
            new(54,-136,135),new(62,-134,135),new(70,-117,135),
            new(78,-115,134),new(94,-110,120),new(102,-108,118),
            new(110,-105,92),new(118,-106,76),new(126,-105,62),
            new(142,-103,59),new(166,-103,56),new(190,-104,56),
            new(202,-102,31),new(205,-101,27),new(206,-67,26),
            new(214,-62,22),new(225,-68,24)
        };
        static readonly Vector2[] rows=BuildRows();
        static Vector2[] BuildRows()
        {
            var result=new Vector2[410];
            int i=1;
            for(int z=-184;z<=225;z++)
            {
                while(rim[i].x<z)i++;
                var a=rim[i-1];var b=rim[i];
                var p=Vector3.Lerp(a,b,(z-a.x)/(b.x-a.x));
                result[z+184]=new Vector2(p.y-2,p.z+2);
            }
            return result;
        }
        internal static bool Playable(float x,float z)
        {
            int row=Mathf.RoundToInt(z)+184;
            if((uint)row>=rows.Length || z>=StartZ)return false;
            var limits=rows[row];
            if(x<limits.x || x>limits.y)return false;
            // Rock spur separating the two shoulders of the approach.
            return z<195 || z>205 || x<=-76-(z-195)*1.6f || x>=-68;
        }
    }
    /// <summary>A real, walkable heightfield above the city. Only changed height samples are saved.</summary>
    [DefaultExecutionOrder(-500)]
    [RequireComponent(typeof(Terrain),typeof(TerrainCollider))]
    public sealed class DeepSandBurial : MonoBehaviour
    {
        [Serializable] public class Snapshot { public int resolution; public int[] indices; public float[] heights; }
        public float kilogramsPerCubicMetre=1;
        public float excavationFloor=-.25f;
        // Editor-baked support heights in decimetres above excavationFloor.
        // The final city includes elevated roads and a sloping approach to camp.
        [HideInInspector] public byte[] groundOffsets;
        [HideInInspector] public byte[] surveyFeatures;
        float floorNormalized,decimetre;
        bool miner;
        int campStart=int.MaxValue,campLeft,campRight,approachLeft,approachRight,approachEnd;
        readonly Dictionary<int,byte> oldVergeSupport=new Dictionary<int,byte>();
        float FloorAt(int x,int z)
        {
            if(z>=campStart && x>=campLeft && x<=campRight &&
               !(z<approachEnd && x>=approachLeft && x<=approachRight))return initial[z,x];
            float support=groundOffsets!=null && groundOffsets.Length==resolution*resolution?
                floorNormalized+groundOffsets[z*resolution+x]*decimetre:floorNormalized;
            // A baked flat surface can round up by half a Unity heightmap step.
            // Only classify the original surface, never round away the player's last stroke.
            float baked=initial[z,x];
            return baked>support && baked-support<=.5f/32766f?baked:support;
        }
        public float minimumBrushRadius=4;
        Terrain terrain;
        TerrainData source,data;
        float[,] heights,initial;
        readonly Dictionary<int,float> changes=new Dictionary<int,float>();
        int resolution,x0=int.MaxValue,z0=int.MaxValue,x1=-1,z1=-1;
        float stepX,stepZ,nextFlush,terrainHeight;
        Texture2D scanDepth;
        bool scanDirty;
        static readonly int ScanDepth=Shader.PropertyToID("_ExcavationDepth");
        static readonly int ScanTransform=Shader.PropertyToID("_ExcavationUV");

        // One byte per height sample. Update the dirty rectangle with the collider
        // and upload only while the scanner is visible.
        internal void ShowScanDepth()
        {
            Initialize();
            if(!scanDepth)
            {
                var format=SystemInfo.SupportsTextureFormat(TextureFormat.R8)?TextureFormat.R8:TextureFormat.RGBA32;
                scanDepth=new Texture2D(resolution,resolution,format,false,true)
                {name="Remaining excavation depth",wrapMode=TextureWrapMode.Clamp,filterMode=FilterMode.Bilinear};
                UpdateDepth(0,0,resolution-1,resolution-1);
            }
            if(!scanDirty)return;
            scanDepth.Apply(false,false);
            scanDirty=false;
            var origin=transform.position;
            Shader.SetGlobalVector(ScanTransform,new Vector4(1/(stepX*resolution),1/(stepZ*resolution),
                (.5f-origin.x/stepX)/resolution,(.5f-origin.z/stepZ)/resolution));
            Shader.SetGlobalTexture(ScanDepth,scanDepth);
        }
        void UpdateDepth(int left,int bottom,int right,int top)
        {
            var pixels=scanDepth.GetPixelData<byte>(0);
            int stride=scanDepth.format==TextureFormat.R8?1:4;
            float scale=data.size.y*1020f;
            for(int z=bottom;z<=top;z++)for(int x=left;x<=right;x++)
            {
                float depth=heights[z,x]-FloorAt(x,z);
                pixels[(z*resolution+x)*stride]=depth<=0? (byte)0 : (byte)Mathf.Clamp(Mathf.CeilToInt(depth*scale),32,255);
            }
            scanDirty=true;
        }
        public double InitialMass {get;private set;}
        public double RemainingMass {get;private set;}
        public float RemovedMass=>(float)(InitialMass-RemainingMass);
        public int SurveyRevision { get; private set; }
        public Bounds SurveyBounds { get { Initialize(); return new Bounds(transform.position+data.size*.5f,data.size); } }
        // Linear RGB, shared by the survey texture and the outpost legend.
        internal static readonly Color32 SandKey=new(184,99,29,255),PartialKey=new(62,35,17,255),ClearKey=new(9,17,21,255);
        // Allocation-free sampling for the low-resolution survey map; never reads back GPU data.
        public Color32 SurveyColor(float u,float v)
        {
            int x=Mathf.Clamp(Mathf.RoundToInt(u*(resolution-1)),0,resolution-1);
            int z=Mathf.Clamp(Mathf.RoundToInt(v*(resolution-1)),0,resolution-1);
            float floor=FloorAt(x,z);
            if((initial[z,x]-floor)*data.size.y<=.15f)return new Color32(0,0,0,0);
            float depth=(heights[z,x]-floor)*data.size.y;
            if(depth<=.15f)return ClearKey;
            float removed=Mathf.Clamp01((initial[z,x]-heights[z,x])/Mathf.Max(.00001f,initial[z,x]-floor));
            if(removed>.002f)return Color32.Lerp(PartialKey,ClearKey,removed*.75f);
            // Relief shading uses the same height samples as excavation.
            float slope=(heights[z,Mathf.Min(resolution-1,x+1)]-heights[z,Mathf.Max(0,x-1)])*data.size.y;
            float light=Mathf.Clamp01(.25f+depth*.035f+slope*.35f);
            return Color32.Lerp(new Color32(102,48,15,44),new Color32(240,164,65,44),light);
        }
        void Awake()=>Initialize();
#if UNITY_EDITOR
        // Unity hot reload keeps TerrainData but drops rectangular arrays and dictionaries.
        // Keep the sparse edits, including strokes that have not reached Flush yet.
        Snapshot reloadEdits;
        void OnDisable()
        {
            if(Application.isPlaying && data && heights!=null)reloadEdits=Capture();
        }
        void OnEnable()
        {
            if(Application.isPlaying && data)Initialize();
            reloadEdits=null;
        }
#endif
        public void Initialize()
        {
            if(data)
            {
                if(heights==null || initial==null)RecoverHeights();
                return;
            }
            terrain=GetComponent<Terrain>();source=terrain.terrainData;
            floorNormalized=Mathf.Clamp01((excavationFloor-transform.position.y)/source.size.y);
            decimetre=.1f/source.size.y;
            data=Instantiate(source);data.name=source.name+" (runtime excavation)";
            terrain.terrainData=data;GetComponent<TerrainCollider>().terrainData=data;
            resolution=data.heightmapResolution;
            RemoveRaisedPaintSamples();
            initial=data.GetHeights(0,0,resolution,resolution);
            var size=data.size;
            stepX=size.x/(resolution-1);stepZ=size.z/(resolution-1);
            terrainHeight=size.y;
            miner=MinerCamp.Active(this);
            if(miner)
            {
                PrepareRampEdges();
                PrepareCity();
                data.SetHeights(0,0,initial);
            }
            heights=(float[,])initial.Clone();
            double mass=0;
            float heightScale=data.size.y;
            for(int z=0;z<resolution;z++)for(int x=0;x<resolution;x++)
                mass+=Math.Max(0,heights[z,x]-FloorAt(x,z))*heightScale*SampleArea(x,z)*kilogramsPerCubicMetre;
            InitialMass=RemainingMass=mass;
        }
        // The baked support ray can hit raised road paint instead of asphalt.
        // Suppress only narrow ridges up to 30 cm above both sides, never ramps
        // or broad platforms. Do this once, outside the per-stroke brush loop.
        void RemoveRaisedPaintSamples()
        {
            int n=resolution;
            if(groundOffsets==null || groundOffsets.Length!=n*n)return;
            for(int z=1;z<n-1;z++)
            for(int i=z*n+1,end=(z+1)*n-1;i<end;i++)
            {
                int h=groundOffsets[i];
                if(h==0)continue;
                int across=Math.Max(groundOffsets[i-1],groundOffsets[i+1]);
                int along=Math.Max(groundOffsets[i-n],groundOffsets[i+n]);
                int support=Math.Min(across,along);
                if(h>support && h-support<=3)groundOffsets[i]=(byte)support;
            }
        }
        // Roads.003 sits above Start_Point. At the lip, terrain triangles
        // interpolate from asphalt to grass and leave a permanent sand wedge.
        // Use the adjacent grass support on each side, retaining the road centre.
        void PrepareRampEdges()
        {
            if(groundOffsets==null || groundOffsets.Length!=resolution*resolution)return;
            Vector3 origin=transform.position;
            int west=Mathf.RoundToInt((-14-origin.x)/stepX);
            int east=Mathf.RoundToInt((1-origin.x)/stepX);
            if(west<0 || east>=resolution)return;
            int end=Mathf.Min(resolution-1,Mathf.FloorToInt((220-origin.z)/stepZ));
            for(int z=Mathf.Max(0,Mathf.CeilToInt((176-origin.z)/stepZ));z<=end;z++)
            for(int x=west+1;x<east;x++)
            {
                float lateral=origin.x+x*stepX+6.25f;
                if(Mathf.Abs(lateral)<3.2f)continue;
                int i=z*resolution+x;
                byte shoulder=groundOffsets[z*resolution+(lateral<0?west:east)];
                if(groundOffsets[i]<=shoulder || groundOffsets[i]-shoulder>12)continue;
                oldVergeSupport[i]=groundOffsets[i];
                groundOffsets[i]=shoulder;
            }
        }
        void PrepareCity()
        {
            var origin=transform.position;
            campStart=Mathf.CeilToInt((MinerCamp.StartZ-origin.z)/stepZ);
            campLeft=Mathf.CeilToInt((MinerCamp.Left-origin.x)/stepX);
            campRight=Mathf.FloorToInt((MinerCamp.Right-origin.x)/stepX);
            approachLeft=Mathf.CeilToInt((MinerCamp.ApproachLeft-origin.x)/stepX);
            approachRight=Mathf.FloorToInt((MinerCamp.ApproachRight-origin.x)/stepX);
            approachEnd=Mathf.CeilToInt((MinerCamp.ApproachEndZ-origin.z)/stepZ);
            for(int z=0;z<resolution;z++)
            for(int x=0;x<resolution;x++)
            {
                var p=new Vector3(origin.x+x*stepX,0,origin.z+z*stepZ);
                float grass=MinerCamp.VergeGrass(p);
                if(grass>0)
                {
                    // Above the crest the camp floor follows the original terrain.
                    // Let its grass mesh (17.2 m) show through the shallow drifts.
                    float verge=z>=campStart ? (17.12f-origin.y)/data.size.y : FloorAt(x,z);
                    initial[z,x]=Mathf.Lerp(initial[z,x],Mathf.Min(initial[z,x],verge),Mathf.Min(1,grass*5));
                    continue;
                }
                if(MinerCamp.Contains(p) || MinerCamp.Playable(p.x,p.z))continue;
                initial[z,x]=Mathf.Min(initial[z,x],FloorAt(x,z));
            }
        }
        void RecoverHeights()
        {
            initial=source.GetHeights(0,0,resolution,resolution);
            if(miner)PrepareCity();
#if UNITY_EDITOR
            if(reloadEdits!=null && reloadEdits.resolution==resolution)
            {
                ApplySnapshot(reloadEdits);
                reloadEdits=null;
                return;
            }
#endif
            // A session already running when the fix was imported has no reload snapshot.
            heights=data.GetHeights(0,0,resolution,resolution);
            changes.Clear();
            RemainingMass=InitialMass;
            float scale=data.size.y*kilogramsPerCubicMetre;
            for(int z=0;z<resolution;z++)for(int x=0;x<resolution;x++)
            {
                float removed=initial[z,x]-heights[z,x];
                if(removed<=0)continue;
                changes[z*resolution+x]=heights[z,x];
                RemainingMass-=removed*scale*SampleArea(x,z);
            }
            SurveyRevision++;
        }
        float SampleArea(int x,int z)=>stepX*stepZ*(x==0||x==resolution-1?.5f:1)*(z==0||z==resolution-1?.5f:1);
        // Check the live grid, including strokes that have not reached the terrain collider yet.
        internal bool PitNear(Vector3 world,Vector3 normal)
        {
            if(heights==null || initial==null || changes.Count==0)return false;
            var p=world-transform.position;
            const float clearance=2.5f;
            int xMin=Mathf.Max(0,Mathf.CeilToInt((p.x-clearance)/stepX));
            int xMax=Mathf.Min(resolution-1,Mathf.FloorToInt((p.x+clearance)/stepX));
            int zMin=Mathf.Max(0,Mathf.CeilToInt((p.z-clearance)/stepZ));
            int zMax=Mathf.Min(resolution-1,Mathf.FloorToInt((p.z+clearance)/stepZ));
            // A fully cleared road is safe. Check for a drop within the current
            // footprint, not the depth removed since the storm.
            float limit=1.45f/data.size.y, low=float.MaxValue, high=float.MinValue;
            var slope=normal/(normal.y*data.size.y);
            bool dug=false;
            for(int z=zMin;z<=zMax;z++)for(int x=xMin;x<=xMax;x++)
            {
                float h=heights[z,x];
                dug |= initial[z,x]-h>limit;
                // Remove the grade of the road before checking for holes.
                h+=(x*stepX-p.x)*slope.x+(z*stepZ-p.z)*slope.z;
                low=Mathf.Min(low,h);
                high=Mathf.Max(high,h);
                if(dug && high-low>limit)return true;
            }
            return false;
        }
        // Snap to an original, excavatable height sample even when a save has cleared it.
        readonly RaycastHit[] surveyHits=new RaycastHit[16];
        internal Vector3 BurialPoint(float x,float z,float depth)
        {
            Initialize();
            var origin=transform.position;
            int cx=Mathf.RoundToInt((x-origin.x)/stepX), cz=Mathf.RoundToInt((z-origin.z)/stepZ);
            for(int ring=0;ring<=48;ring++)
            for(int j=cz-ring;j<=cz+ring;j++)
            for(int i=cx-ring;i<=cx+ring;i++)
            {
                if(Mathf.Max(Mathf.Abs(i-cx),Mathf.Abs(j-cz))!=ring ||
                    i<1 || j<1 || i>=resolution-1 || j>=resolution-1)continue;
                float top=initial[j,i]*data.size.y;
                if(top-FloorAt(i,j)*data.size.y<depth+.04f)continue;
                var p=origin+new Vector3(i*stepX,top-depth,j*stepZ);
                // Reject roof and awning hits. A deep excavation must still leave the pickup at street level.
                float floor=origin.y+FloorAt(i,j)*data.size.y;
                int hits=Physics.RaycastNonAlloc(p+Vector3.up*35,Vector3.down,surveyHits,
                    p.y+35-floor,Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore);
                bool obstructed=false;
                for(int h=0;h<hits;h++)
                {
                    var hit=surveyHits[h];
                    if(hit.collider is TerrainCollider || hit.rigidbody)continue;
                    if(hit.point.y>Mathf.Min(p.y-.05f,floor+1.35f)){obstructed=true;break;}
                }
                if(obstructed)continue;
                return p;
            }
            Debug.LogError($"No sand pocket near {x}, {z}");
            return new Vector3(x,SurfaceHeight(new Vector3(x,0,z)),z);
        }
        internal int CellCount=>resolution*resolution;
        internal void ConfirmEmpty()=>RemainingMass=0;
        internal float SweepCell(int index,float budget)
        {
            int x=index%resolution,z=index/resolution;
            float floor=FloorAt(x,z),old=heights[z,x];
            if(old<=floor || budget<=0)return 0;
            float scale=SampleArea(x,z)*kilogramsPerCubicMetre*data.size.y;
            float next=budget>=(old-floor)*scale?floor:old-budget/scale;
            float mass=(old-next)*scale;
            if(mass<=0 || mass>budget+.0001f)return 0;
            heights[z,x]=next;changes[index]=next;
            x0=Mathf.Min(x0,x);z0=Mathf.Min(z0,z);x1=Mathf.Max(x1,x);z1=Mathf.Max(z1,z);
            RemainingMass=Math.Max(0,RemainingMass-mass);
            SurveyRevision++;
            return mass;
        }
        internal bool HasSandAt(Vector3 world)
        {
            var local=world-transform.position;
            int x=Mathf.Clamp(Mathf.RoundToInt(local.x/stepX),0,resolution-1);
            int z=Mathf.Clamp(Mathf.RoundToInt(local.z/stepZ),0,resolution-1);
            return heights[z,x]>FloorAt(x,z);
        }
        internal float LocalMass(int index,bool original)
        {
            int x=index%resolution,z=index/resolution;
            return Mathf.Max(0,(original?initial[z,x]:heights[z,x])-FloorAt(x,z))*terrainHeight*
                SampleArea(x,z)*kilogramsPerCubicMetre;
        }
        internal Vector3 CellPoint(int index)
        {
            int x=index%resolution,z=index/resolution;
            return transform.position+new Vector3(x*stepX,heights[z,x]*terrainHeight,z*stepZ);
        }
        internal void RegisterRegion(ContractSite job)
        {
            Vector3 origin=transform.position;
            void Include(Vector3 centre,float rx,float rz,bool circular)
            {
                var local=centre-origin;
                int x0=Mathf.Max(0,Mathf.CeilToInt((local.x-rx)/stepX));
                int x1=Mathf.Min(resolution-1,Mathf.FloorToInt((local.x+rx)/stepX));
                int z0=Mathf.Max(0,Mathf.CeilToInt((local.z-rz)/stepZ));
                int z1=Mathf.Min(resolution-1,Mathf.FloorToInt((local.z+rz)/stepZ));
                for(int z=z0;z<=z1;z++)
                for(int x=x0;x<=x1;x++)
                {
                    float u=x*stepX-local.x,v=z*stepZ-local.z;
                    if(circular && u*u+v*v>rx*rx)continue;
                    int index=z*resolution+x;
                    if(region.Add(index))
                    {
                        float mass=LocalMass(index,true);
                        if(mass<=0)continue;
                        job.ground.Add(index);job.baseline+=mass;
                    }
                }
            }
            region.Clear();
            foreach(var b in job.bounds)Include(b.center,b.extents.x,b.extents.z,false);
            foreach(var z in job.zones)
            {
                if(z.footprint.x>0)Include(z.centre.position,z.footprint.x*.5f,z.footprint.y*.5f,false);
                else Include(z.centre.position,z.radius,z.radius,true);
            }
            job.groundStart=job.baseline;
        }
        readonly HashSet<int> region=new();
        public float SurfaceHeight(Vector3 world)
        {
            var t=terrain?terrain:GetComponent<Terrain>();
            return t.transform.position.y+t.SampleHeight(world);
        }
        public int District(Vector3 world)=>(world.x<0?0:2)+(world.z<0?0:1);
        public float BrushRadius(float radius,bool shovel=false)=>shovel?radius:Mathf.Max(radius,minimumBrushRadius);
        public float Remove(Vector3 world,float radius,float budget,bool shovel=false,Vector3 axis=default,bool contactOnly=false)
        {
            Initialize();if(budget<=0||!float.IsFinite(budget))return 0;
            if(campStart!=int.MaxValue && MinerCamp.Protected(world))return 0;
            radius=BrushRadius(radius,shovel);
            Vector3 local=world-transform.position;
            float heightScale=terrainHeight;
            float reach=contactOnly?Mathf.Min(2.5f,radius):float.PositiveInfinity;
            int minX=Mathf.Clamp(Mathf.FloorToInt((local.x-radius)/stepX),0,resolution-1);
            int maxX=Mathf.Clamp(Mathf.CeilToInt((local.x+radius)/stepX),0,resolution-1);
            int minZ=Mathf.Clamp(Mathf.FloorToInt((local.z-radius)/stepZ),0,resolution-1);
            int maxZ=Mathf.Clamp(Mathf.CeilToInt((local.z+radius)/stepZ),0,resolution-1);
            int count=(maxX-minX+1)*(maxZ-minZ+1);
            if(brushWeights.Length<count)brushWeights=new float[Mathf.NextPowerOfTwo(count)];
            int sample=0;
            float sum=0;
            for(int z=minZ;z<=maxZ;z++)for(int x=minX;x<=maxX;x++)
            {
                float weight=heights[z,x]>FloorAt(x,z) && Mathf.Abs(heights[z,x]*heightScale-local.y)<=reach
                    ? Kernel(x,z,local,radius,axis) : 0;
                brushWeights[sample++]=weight;
                sum+=weight;
            }
            if(sum<=0)return 0;
            sample=0;
            float removed=0;
            for(int z=minZ;z<=maxZ;z++)for(int x=minX;x<=maxX;x++)
            {
                float k=brushWeights[sample++];
                if(k<=0)continue;
                float floor=FloorAt(x,z);
                float massPerNormalizedHeight=SampleArea(x,z)*kilogramsPerCubicMetre*heightScale;
                float requested=Mathf.Min(budget*k/sum,Mathf.Max(0,budget-removed));
                // A small scoop must not drive a single height sample down to bedrock.
                if(shovel)requested=Mathf.Min(requested,.65f*k*SampleArea(x,z)*kilogramsPerCubicMetre);
                float old=heights[z,x];
                float value=Mathf.Max(floor,old-requested/massPerNormalizedHeight);
                float actual=(old-value)*massPerNormalizedHeight;
                if(actual<=0)continue;
                heights[z,x]=value;removed+=actual;changes[z*resolution+x]=value;
                x0=Mathf.Min(x0,x);z0=Mathf.Min(z0,z);x1=Mathf.Max(x1,x);z1=Mathf.Max(z1,z);
            }
            RemainingMass=Math.Max(0,RemainingMass-removed);if(removed>0)SurveyRevision++;return removed;
        }
        float[] brushWeights=Array.Empty<float>();
        float Kernel(int x,int z,Vector3 local,float radius,Vector3 axis)
        {
            float dx=x*stepX-local.x,dz=z*stepZ-local.z;
            float depth=dx*axis.x+dz*axis.z;
            float f=Mathf.Clamp01(1-(dx*dx+dz*dz+depth*depth)/(radius*radius));return f*f;
        }
        // SyncHeightmap rebuilds terrain LOD patches: 32-46 ms per call on a Helio P35 phone.
        // That cost is almost fixed: a 33x33-sample edit costs about as much as 400 brush strokes
        // (editor: ~2.5-3.5 ms either way, 11 ms for the whole terrain), so the only lever is how often it runs.
        // Heights, SampleHeight and the TerrainCollider already update from SetHeightsDelayLOD,
        // and instanced terrain renders from the heightmap texture, so LOD only needs to
        // catch up when digging pauses, or at a slow interval during continuous digging.
        /// <summary>Terrain cost for one of the game's quality settings (Low / Medium / High).</summary>
        [Serializable]
        public struct TerrainBudget
        {
            [Tooltip("Terrain mesh error in pixels: higher = fewer triangles, coarser distant dunes.")]
            [Range(1,50)] public float pixelError;
            [Tooltip("Beyond this distance the terrain draws its cheap pre-blended base map.")]
            public float basemapDistance;
            [Tooltip("Seconds between pushing dug heights to the terrain while digging.")]
            [Range(.05f,.5f)] public float flushInterval;
            [Tooltip("LOD rebuild (~40 ms on a Helio P35) runs this long after digging pauses...")]
            public float lodSyncIdleDelay;
            [Tooltip("...or at most this often during continuous digging.")]
            public float lodSyncMaxInterval;
            public TerrainBudget(float error,float basemap,float flush,float idle,float max){pixelError=error;basemapDistance=basemap;flushInterval=flush;lodSyncIdleDelay=idle;lodSyncMaxInterval=max;}
        }
        [Header("Quality settings (Low / Medium / High from the game's settings)")]
        // One ~40 ms LOD hitch per 20 s (Low) / 10 s (Medium) / 5 s (High) of digging, or after a short pause,
        // instead of every 1.5 s; dug pits may look slightly smoothed from afar until it runs.
        public TerrainBudget low=new TerrainBudget(16,80,.2f,1.5f,20);
        public TerrainBudget medium=new TerrainBudget(8,150,.15f,1f,10);
        public TerrainBudget high=new TerrainBudget(3,250,.1f,.5f,5);
        /// <summary>Applied level: 1 Low, 2 Medium, 3 High (0 before the first apply).</summary>
        public int Level{get;private set;}
        TerrainBudget budget=new TerrainBudget(3,250,.1f,.4f,1.5f);
        float previewDistance;
        // The distant basemap pass does not include the brush shader.
        public void SetPreviewDistance(float distance)
        {
            if(previewDistance==distance)return;
            previewDistance=distance;
            terrain.basemapDistance=Mathf.Max(budget.basemapDistance,previewDistance);
        }
        /// <summary>Applies the terrain budget of quality level 1 Low, 2 Medium or 3 High.</summary>
        public void ApplyLevel(int level)
        {
            Initialize();
            Level=Mathf.Clamp(level,CityQuality.Low,CityQuality.High);
            budget=CityQuality.Pick(Level,low,medium,high);
            // Keep nearby digging responsive without increasing full LOD rebuild frequency.
            budget.flushInterval=Mathf.Min(budget.flushInterval,.1f);
            terrain.heightmapPixelError=budget.pixelError;
            terrain.basemapDistance=Mathf.Max(budget.basemapDistance,previewDistance);
        }
        bool lodDirty;
        float lastHeightEdit,lastLodSync;
        void Start()=>ApplyLevel(CityQuality.Level);
        void LateUpdate()
        {
            // Follows the settings panel live: changing Low/Medium/High in game re-applies the budget.
            if(CityQuality.Level!=Level)ApplyLevel(CityQuality.Level);
            if(Time.time>=nextFlush){Flush();nextFlush=Time.time+budget.flushInterval;}
            if(lodDirty&&(Time.time-lastHeightEdit>=budget.lodSyncIdleDelay||Time.time-lastLodSync>=budget.lodSyncMaxInterval))SyncLod();
        }
        float[,] lastPatch;
        public void Flush()
        {
            if(x1<x0||z1<z0)return;
            int width=x1-x0+1,height=z1-z0+1;
            var patch=lastPatch;
            if(patch==null || patch.GetLength(0)!=height || patch.GetLength(1)!=width)
                patch=new float[height,width];
            if(patch.Length<=16384)lastPatch=patch;
            for(int z=0;z<height;z++)for(int x=0;x<width;x++)patch[z,x]=RenderedHeight(x0+x,z0+z);
            if(scanDepth)UpdateDepth(x0,z0,x1,z1);
            // Terrain rendering and TerrainCollider use the same updated heightfield; LOD sync is deferred.
            data.SetHeightsDelayLOD(x0,z0,patch);
            if(!lodDirty)lastLodSync=Time.time;
            lodDirty=true;lastHeightEdit=Time.time;
            x0=z0=int.MaxValue;x1=z1=-1;
        }
        // A cleared heightfield triangle can bridge two different support heights
        // and stick out through the lower curb. Keep its logical mass unchanged.
        float RenderedHeight(int x,int z)
        {
            float value=heights[z,x];
            if(!miner || value>FloorAt(x,z) || value<=floorNormalized ||
               (z>=campStart && x>=campLeft && x<=campRight))return value;
            float low=value;
            for(int j=Math.Max(0,z-1);j<=Math.Min(resolution-1,z+1);j++)
            for(int i=Math.Max(0,x-1);i<=Math.Min(resolution-1,x+1);i++)
                low=Math.Min(low,FloorAt(i,j));
            return Math.Max(value-8*decimetre,low);
        }
        void SyncLod(){data.SyncHeightmap();lodDirty=false;lastLodSync=Time.time;}
        public Snapshot Capture()
        {
            Initialize();var snapshot=new Snapshot{resolution=resolution,indices=new int[changes.Count],heights=new float[changes.Count]};
            int i=0;foreach(var pair in changes){snapshot.indices[i]=pair.Key;snapshot.heights[i]=pair.Value;i++;}return snapshot;
        }
        public void Restore(Snapshot snapshot)
        {
            Initialize();if(snapshot==null||snapshot.resolution!=resolution||snapshot.indices==null||snapshot.heights==null||snapshot.indices.Length!=snapshot.heights.Length)return;
            ApplySnapshot(snapshot);
        }
        void ApplySnapshot(Snapshot snapshot)
        {
            heights=(float[,])initial.Clone();changes.Clear();RemainingMass=InitialMass;
            for(int i=0;i<snapshot.indices.Length;i++){
                int index=snapshot.indices[i];if(index<0||index>=resolution*resolution||!float.IsFinite(snapshot.heights[i]))continue;
                int x=index%resolution,z=index/resolution;
                float value=Mathf.Clamp(snapshot.heights[i],Mathf.Min(FloorAt(x,z),initial[z,x]),initial[z,x]);
                // Carry fully cleared edge samples forward from earlier saves.
                if(oldVergeSupport.TryGetValue(index,out byte old) &&
                   Mathf.Abs(value-(floorNormalized+old*decimetre))<.000001f)
                    value=Mathf.Min(value,FloorAt(x,z));
                RemainingMass=Math.Max(0,RemainingMass-(heights[z,x]-value)*data.size.y*SampleArea(x,z)*kilogramsPerCubicMetre);
                heights[z,x]=value;changes[index]=value;
            }
            x0=z0=0;x1=z1=resolution-1;Flush();SyncLod();SurveyRevision++;
        }
        void OnDestroy()
        {
            if(scanDepth)Destroy(scanDepth);
            if(!data)return;
            if(terrain)terrain.terrainData=source;
            var collider=GetComponent<TerrainCollider>();if(collider)collider.terrainData=source;
            Destroy(data);
        }
    }
}
