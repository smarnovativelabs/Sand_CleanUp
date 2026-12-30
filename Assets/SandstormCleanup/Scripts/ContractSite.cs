using System;
using System.Collections.Generic;
using UnityEngine;

namespace SandstormCleanup
{
    public sealed class ContractSite : MonoBehaviour
    {
        [Serializable] public class Zone
        {
            public Transform centre;
            public string action;
            [Range(1,9)] public float radius=2.4f;
            [Tooltip("Full width and length in world metres, centred on the marker.")]
            public Vector2 footprint;
            internal bool Contains(Vector3 p)
            {
                Vector3 d=p-centre.position;
                return footprint.x>0?Mathf.Abs(d.x)<=footprint.x*.5f && Mathf.Abs(d.z)<=footprint.y*.5f:
                    d.x*d.x+d.z*d.z<=radius*radius;
            }
        }
        [Tooltip("Permanent save key. Keep stable across edits.")]
        public string key;
        public string title;
        [TextArea] public string objective,story;
        [Min(0)] public int reward;
        public ContractSite[] requires;
        public Zone[] zones;
        public SandSurface[] coating;
        public Mesh miniature;
        public Vector3 highlight;
        [Tooltip("The full original meshes, including roofs and walls. Shared layers use the marked footprint only.")]
        public SandSurface[] landmarks;
        [Min(0)] public float perimeter=5;
        [NonSerialized] internal bool credited;
        [NonSerialized] internal bool discovered;
        [NonSerialized] internal float groundLeft,filmLeft,groundStart;
        [NonSerialized] internal Bounds[] bounds;
        int lastGround=-1,lastFilm=-1;
        // Samples only decrease between loads. Restore calls Sample again
        // after loading the masks. Keep the original order and mass budget.
        const int BlockSize=16;
        bool[] coatedBlocks;
        Rect[] plots;
        internal void Prepare()
        {
            plots=new Rect[zones.Length];
            for(int i=0;i<zones.Length;i++)
            {
                var pos=zones[i].centre.position;
                var size=zones[i].footprint;
                plots[i]=new Rect(new Vector2(pos.x,pos.z)-size*.5f,size);
            }
            ground.Clear();dust.Clear();baseline=0;
            coatedBlocks=null;
            localGuide=false;
            lastGround=lastFilm=-1;
            bounds=new Bounds[landmarks.Length];
            for(int i=0;i<landmarks.Length;i++)
            {
                bounds[i]=landmarks[i].GetComponent<Renderer>().bounds;
                bounds[i].Expand(new Vector3(perimeter*2,0,perimeter*2));
            }
        }
        internal bool Contains(Vector3 p,float margin=0)
        {
            foreach(var b in bounds)
                if(Mathf.Abs(p.x-b.center.x)<=b.extents.x+margin && Mathf.Abs(p.z-b.center.z)<=b.extents.z+margin)return true;
            for(int i=0;i<plots.Length;i++)
            {
                var r=plots[i];
                if(r.width>0?p.x>=r.xMin-margin && p.x<=r.xMax+margin && p.z>=r.yMin-margin && p.z<=r.yMax+margin:zones[i].Contains(p))return true;
            }
            return false;
        }
        // Walk around a fenced court or building when the next sample is on
        // its opposite edge. Use cached site bounds, not a per-frame path search.
        internal bool TryCorner(Vector3 player,ref Vector3 target,ref string task)
        {
            foreach(var box in bounds)
            {
                float x=box.extents.x-perimeter,z=box.extents.z-perimeter;
                if(x<4 || z<4 || player.y>box.max.y+1)continue;
                var p=player-box.center;
                var t=target-box.center;
                if(Mathf.Abs(t.x)>box.extents.x || Mathf.Abs(t.z)>box.extents.z)continue;
                bool outsideX=Mathf.Abs(p.x)>x+.5f;
                bool outsideZ=Mathf.Abs(p.z)>z+.5f;
                // The playground has open paths between the swings. From inside,
                // point at the patch instead of sending players around the perimeter.
                if(key=="chapter_03.C2" && !outsideX && !outsideZ)continue;
                if((outsideX && t.x*Mathf.Sign(p.x)>=x-.5f) ||
                   (outsideZ && t.z*Mathf.Sign(p.z)>=z-.5f))continue;
                bool acrossX=Mathf.Abs(t.x)>=x-.5f && p.x*Mathf.Sign(t.x)<(outsideZ?x-1:-x*.25f);
                bool acrossZ=Mathf.Abs(t.z)>=z-.5f && p.z*Mathf.Sign(t.z)<(outsideX?z-1:-z*.25f);
                if(!acrossX && !acrossZ)continue;
                // Stay on the open edge until the far corner is reached. Switching
                // directly to the patch at the first turn cuts back into the wall.
                if(acrossX && acrossZ && outsideX && !outsideZ)acrossX=false;
                float sx=acrossX?(outsideZ?Mathf.Sign(t.x):Mathf.Sign(p.x)):
                    (outsideX?Mathf.Sign(p.x):Mathf.Sign(p.x+t.x));
                float sz=acrossX?(outsideZ?Mathf.Sign(p.z):Mathf.Sign(p.z+t.z)):
                    (outsideX?Mathf.Sign(t.z):Mathf.Sign(p.z));
                target=new Vector3(box.center.x+sx*(x+3),player.y,box.center.z+sz*(z+3));
                string side=(acrossX?!outsideZ:outsideX)?(sz>0?"north":"south"):(sx>0?"east":"west");
                task=$"{Code}   /   Go around the {side} corner";
                return true;
            }
            return false;
        }
        public SiteRestoration presentation;
        public enum Rule { Emblem, Sale, Cleanup, Timetable }
        public Rule rule;

        [NonSerialized] internal bool complete;
        [NonSerialized] internal int checks;
        [NonSerialized] internal int inspections;
        // Use the existing entry and exit markers, even if a wide brush
        // already cleared the entire footprint during an earlier contract.
        internal int InspectionCount=>key=="chapter_03.C3"?1:
            (key=="chapter_02.B5" || key=="chapter_03.C4" || key=="chapter_04.D6")?2:0;
        internal bool NeedsWalkthrough => rule==Rule.Cleanup && !credited && InspectionCount>0;
        internal string Inspection => key=="chapter_03.C3"?"Check bikes":key=="chapter_02.B5"
            ? (inspections==0?"Check school path":"Check court path")
            : key=="chapter_03.C4"
            ? (inspections==0?"Check walkway":"Open path")
            : (inspections==0?"Check entrance":"Open platform");
        [NonSerialized] internal float baseline;
        [NonSerialized] internal float remaining;
        internal bool LastPatch => rule==Rule.Cleanup && remaining>0 && Cleared>=.98f;

        // Pay for the last specks from the same stroke and tank as normal cleaning.
        // A revision is sampled before this runs. Never round a nonempty site to complete.
        internal float FinishTrace(DeepSandBurial terrain,float budget)
        {
            if(!LastPatch || remaining>2 || remaining>budget)return 0;
            float mass=0;
            foreach(int cell in ground)mass+=terrain.SweepCell(cell,budget-mass);
            foreach(var e in dust)mass+=e.layer.VacuumSample(e.sample,budget-mass);
            return mass;
        }
        [NonSerialized] internal Vector3 dirtyPoint;
        internal readonly List<int> ground=new();
        internal readonly List<(SandSurface layer,int sample,Vector3 point)> dust=new();
        string cachedKey,cachedCode;
        public string Code
        {
            get
            {
                if(cachedKey!=key){cachedKey=key;cachedCode=key.Substring(key.IndexOf('.')+1);}
                return cachedCode;
            }
        }
        internal int Percent=>remaining>0?Mathf.Min(99,Mathf.FloorToInt(Cleared*100)):100;
        static int Progress(float start,float left)=>left<=0?100:Mathf.Clamp(Mathf.FloorToInt(100*(1-left/Mathf.Max(.000001f,start))),0,99);
        internal string Breakdown=>$"Ground {Progress(groundStart,groundLeft)}%   /   Surfaces {Progress(baseline-groundStart,filmLeft)}%";
        public int Chapter=>key[key.Length-2]-'A';
        public bool Available
        {
            get
            {
                if(complete)return false;
                foreach(var gate in requires)if(gate && !gate.complete)return false;
                return true;
            }
        }
        public float Cleared=>complete?1:baseline<=.0001f?1:Mathf.Clamp01(1-remaining/baseline);
        // A held stroke at the site also extracts coating in that same horizontal
        // footprint. This reaches roof, trim and buried samples on stacked meshes.
        internal float Sweep(Vector3 hit,float radius,Vector3 axis,float budget)
        {
            float taken=0,r2=radius*radius;
            for(int start=0;start<dust.Count && taken<budget;start+=BlockSize)
            {
                if(coatedBlocks!=null && !coatedBlocks[start/BlockSize])continue;
                int end=Math.Min(start+BlockSize,dust.Count);
                for(int i=start;i<end && taken<budget;i++)
                {
                    var e=dust[i];
                    var d=e.point-hit;
                    float depth=d.x*axis.x+d.z*axis.z;
                    if(d.x*d.x+d.z*d.z+depth*depth>r2)continue;
                    taken+=e.layer.VacuumSample(e.sample,budget-taken);
                }
            }
            return taken;
        }
        // A solid facade can block the last cells under a building. Only draw
        // through its own footprint along the nozzle bearing, within gun range.
        internal float ExtractInside(SandSurface wall, DeepSandBurial sand, Vector3 origin,
            Vector3 hit, float range, float radius, float budget, bool housing)
        {
            int n=Array.IndexOf(landmarks,wall);
            if(remaining<=0 || (n<0 && !housing))return 0;
            var box=n>=0?bounds[n]:default;
            var direction=hit-origin;
            direction.y=0;
            if(direction.sqrMagnitude<.001f)return 0;
            direction.Normalize();
            float width=Mathf.Min(radius,3f);
            bool InLine(Vector3 point,bool stacked=false)
            {
                var d=point-hit;
                // The shared housing mesh spans the city. Use only the active plot's
                // registered samples within one house depth of the struck facade.
                if(n<0)
                {
                    if(d.x*d.x+d.z*d.z>14*14 || !Contains(point))return false;
                }
                else if(Mathf.Abs(point.x-box.center.x)>box.extents.x-perimeter ||
                        Mathf.Abs(point.z-box.center.z)>box.extents.z-perimeter)return false;
                // Match Sweep's horizontal projection for roof masks. Their HUD
                // marker is projected down to the ground at the same X/Z.
                if(stacked)point.y=origin.y;
                return d.x*direction.x+d.z*direction.z>=0 &&
                    Mathf.Abs(d.x*direction.z-d.z*direction.x)<=width &&
                    (point-origin).sqrMagnitude<=range*range;
            }
            float taken=0;
            if(groundLeft>0)
                foreach(int index in ground)
                {
                    if(sand.LocalMass(index,false)>0 && InLine(sand.CellPoint(index)))
                        taken+=sand.SweepCell(index,budget-taken);
                    if(taken>=budget)return taken;
                }
            foreach(var e in dust)
            {
                // Shared paving and trim can also lie inside the solid shell.
                if(InLine(e.point,true))taken+=e.layer.VacuumSample(e.sample,budget-taken);
                if(taken>=budget)break;
            }
            return taken;
        }
        Vector3 guideOrigin;
        bool localGuide;
        internal void Sample(DeepSandBurial sand, Vector3? player=null)
        {
            // Keep the current side of Parliament while there is still work
            // nearby. Reuse the existing survey pass and avoid retargeting on bob.
            bool moved=player.HasValue && (!localGuide || (player.Value-guideOrigin).sqrMagnitude>64);
            if(!moved && lastGround==sand.SurveyRevision && lastFilm==SandSurface.Revision)return;
            if(moved){guideOrigin=player.Value;localGuide=true;}
            lastGround=sand.SurveyRevision;lastFilm=SandSurface.Revision;
            float total=0,max=0;
            float nearby=0;
            Vector3 localPoint=default;
            int heaviest=-1;
            foreach(int index in ground)
            {
                float mass=sand.LocalMass(index,false);
                total+=mass;
                if(mass>max){max=mass;heaviest=index;}
                if(localGuide && mass>nearby)
                {
                    var point=sand.CellPoint(index);
                    if(NearGuide(point)){nearby=mass;localPoint=point;}
                }
            }
            if(heaviest>=0)dirtyPoint=sand.CellPoint(heaviest);
            bool localFilm=false;
            groundLeft=total;total=0;
            // Reuse the mission survey instead of scanning clean sections
            // of dense sites again on every suction stroke.
            if(dust.Count>=512)
            {
                coatedBlocks??=new bool[(dust.Count+BlockSize-1)/BlockSize];
                Array.Clear(coatedBlocks,0,coatedBlocks.Length);
            }
            for(int i=0;i<dust.Count;i++)
            {
                var entry=dust[i];
                float mass=entry.layer.SampleMass(entry.sample);
                if(mass<=0)continue;
                if(coatedBlocks!=null)coatedBlocks[i/BlockSize]=true;
                total+=mass;
                if(heaviest<0 && mass>max){max=mass;dirtyPoint=entry.point;}
                if(localGuide && mass>nearby && NearGuide(entry.point))
                {nearby=mass;localPoint=entry.point;localFilm=true;}
            }
            if(nearby>0)dirtyPoint=localPoint;
            // Guide the player to a reachable brush footprint below tall roofs.
            if((heaviest<0 || localFilm) && total>0)dirtyPoint.y=sand.SurfaceHeight(dirtyPoint);
            filmLeft=total;remaining=groundLeft+filmLeft;
        }
        bool NearGuide(Vector3 point)
        {
            float x=point.x-guideOrigin.x,z=point.z-guideOrigin.z;
            return x*x+z*z<=15f*15f;
        }
#if UNITY_EDITOR
        void OnDrawGizmosSelected()
        {
            if(zones==null)return;
            if(landmarks!=null)foreach(var layer in landmarks)if(layer)
            {
                var b=layer.GetComponent<Renderer>().bounds;
                Gizmos.color=Color.yellow;
                Gizmos.DrawWireCube(b.center,b.size+new Vector3(perimeter*2,0,perimeter*2));
            }
            foreach(var area in zones)if(area.centre)
            {
                Gizmos.color=new Color(.12f,.92f,1,.9f);
                if(area.footprint.x>0)Gizmos.DrawWireCube(area.centre.position,new Vector3(area.footprint.x,1,area.footprint.y));
                else Gizmos.DrawWireSphere(area.centre.position,area.radius);
                UnityEditor.Handles.Label(area.centre.position+Vector3.up,area.action);
            }
        }
#endif
    }
}
