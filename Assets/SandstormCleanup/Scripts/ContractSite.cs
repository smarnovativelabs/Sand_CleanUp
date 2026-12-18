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
        public SiteRestoration presentation;
        public enum Rule { Emblem, Sale, Cleanup, Timetable }
        public Rule rule;

        [NonSerialized] internal bool complete;
        [NonSerialized] internal int checks;
        [NonSerialized] internal int inspections;
        // Use the existing entry and exit markers, even if a wide brush
        // already cleared the entire footprint during an earlier contract.
        internal bool NeedsWalkthrough => rule==Rule.Cleanup && !credited &&
            (key=="chapter_03.C4" || key=="chapter_04.D6");
        internal string Inspection => key=="chapter_03.C4"
            ? (inspections==0?"Check walkway":"Open path")
            : (inspections==0?"Check entrance":"Open platform");
        [NonSerialized] internal float baseline;
        [NonSerialized] internal float remaining;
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
            for(int i=0;i<dust.Count && taken<budget;i++)
            {
                var e=dust[i];
                var d=e.point-hit;
                float depth=d.x*axis.x+d.z*axis.z;
                if(d.x*d.x+d.z*d.z+depth*depth>r2)continue;
                taken+=e.layer.VacuumSample(e.sample,budget-taken);
            }
            return taken;
        }
        internal void Sample(DeepSandBurial sand)
        {
            if(lastGround==sand.SurveyRevision && lastFilm==SandSurface.Revision)return;
            lastGround=sand.SurveyRevision;lastFilm=SandSurface.Revision;
            float total=0,max=0;
            int heaviest=-1;
            foreach(int index in ground)
            {
                float mass=sand.LocalMass(index,false);
                total+=mass;
                if(mass>max){max=mass;heaviest=index;}
            }
            if(heaviest>=0)dirtyPoint=sand.CellPoint(heaviest);
            groundLeft=total;total=0;
            foreach(var entry in dust)
            {
                float mass=entry.layer.SampleMass(entry.sample);
                total+=mass;
                if(heaviest<0 && mass>max){max=mass;dirtyPoint=entry.point;}
            }
            // Guide the player to a reachable brush footprint below tall roofs.
            if(heaviest<0 && total>0)dirtyPoint.y=sand.SurfaceHeight(dirtyPoint);
            filmLeft=total;remaining=groundLeft+filmLeft;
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
