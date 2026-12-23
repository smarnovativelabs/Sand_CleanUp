using System.Collections.Generic;
using UnityEngine;

namespace SandstormCleanup
{
    // Search the live dune surface in small batches. Static NavMesh data goes stale after digging.
    internal sealed class OutpostRoute
    {
        readonly RaycastHit[] hits = new RaycastHit[24];
        readonly Collider[] overlaps = new Collider[24];
        readonly Dictionary<Collider,bool> surfaces = new Dictionary<Collider,bool>();
        readonly HashSet<Collider> buildings = new HashSet<Collider>();
        // Reuse a binary heap instead of allocating a tree node per candidate.
        readonly List<(float score,int key)> open = new List<(float,int)>(256);
        void Push(float score,int key)
        {
            int i=open.Count;
            open.Add(default);
            while(i>0)
            {
                int parentIndex=(i-1)/2;
                if(open[parentIndex].score<=score)break;
                open[i]=open[parentIndex];
                i=parentIndex;
            }
            open[i]=(score,key);
        }
        int Pop()
        {
            int key=open[0].key, last=open.Count-1;
            var tail=open[last];
            open.RemoveAt(last);
            if(last==0)return key;
            int i=0;
            while(i*2+1<last)
            {
                int child=i*2+1;
                if(child+1<last && open[child+1].score<open[child].score)child++;
                if(open[child].score>=tail.score)break;
                open[i]=open[child];
                i=child;
            }
            open[i]=tail;
            return key;
        }
        readonly Dictionary<int, Vector3> points = new Dictionary<int, Vector3>();
        readonly Dictionary<int, float> cost = new Dictionary<int, float>();
        readonly Dictionary<int, int> parent = new Dictionary<int, int>();
        readonly HashSet<int> closed = new HashSet<int>();
        readonly Stack<Vector3> path = new Stack<Vector3>();
        int start, end, closest;
        float best;
        Vector3 goal;
        static readonly int[] Offsets={1,-1,512,-512,513,511,-511,-513};
        public bool Searching => open.Count > 0;
        public bool HasPath => path.Count > 0;
        public Vector3 Next => path.Peek();
        public void Advance() => path.Pop();
        public void Clear() { open.Clear(); path.Clear(); }
        // A grid endpoint can be safe even when the short segment to it crosses a lip.
        readonly HashSet<int> blocked = new HashSet<int>();
        public void RejectSegment()
        {
            if (HasPath) blocked.Add(Key(Next));
            Clear();
        }
        public void ResetObstacles() => blocked.Clear();
        static int Key(Vector3 v) => (Mathf.RoundToInt(v.z/2)+256)*512 + Mathf.RoundToInt(v.x/2)+256;
        static Vector3 Point(int key) => new Vector3((key%512-256)*2,0,(key/512-256)*2);

        bool RoadOrGround(Collider c)
        {
            if(c is TerrainCollider)return true;
            if(surfaces.TryGetValue(c,out bool known))return known;
            c.TryGetComponent<SandSurface>(out var s);
            bool allowed=c.name=="Terrain" || (s &&
                (s.VacuumOnly || s.id=="miner-tunnel-grass" || s.id=="miner-Railway_Tracks"));
            if(s && (s.id=="miner-Houses" || s.id=="miner-Parliament" || s.id=="miner-Church" ||
                s.id=="miner-School" || s.id=="miner-Railway station"))buildings.Add(c);
            surfaces[c]=allowed;
            return allowed;
        }
        internal bool Support(Vector3 p,OutpostTruck truck,out float top,bool settling=false)
        {
            // The four narrow rails at the station produce abrupt wheel-height
            // spikes between grid nodes. Follow the crossing grade over them.
            bool crossing=p.x>=-14f && p.x<=-1f && p.z>=53f && p.z<=62.5f;
            top = -100;
            int count = Physics.RaycastNonAlloc(new Vector3(p.x,100,p.z),Vector3.down,hits,115,
                truck.save.vacuum.QueryMask,QueryTriggerInteraction.Ignore);
            if(count==hits.Length)return false;
            bool supported=false;
            for (int i=0;i<count;i++)
            {
                var hit = hits[i];
                if (hit.transform.IsChildOf(truck.transform)) continue;
                // RFPS LeanCollider uses a different layer from the player root.
                if (hit.transform.IsChildOf(truck.save.player.player.transform.root)) continue;
                bool ground=RoadOrGround(hit.collider);
                // RaycastNonAlloc is unordered. Check roofs even beneath the highest dune.
                if(!settling && !ground && buildings.Contains(hit.collider))return false;
                if(hit.point.y<=top || (settling && !ground && hit.point.y>p.y+.1f))continue;
                if(crossing && hit.collider.TryGetComponent<SandSurface>(out var surface) &&
                    surface.id=="miner-Railway_Tracks")continue;
                top = hit.point.y;
                // The 11 cm bevel across the first junction has a near-vertical
                // triangle normal. Judge road seams by the axle grade below.
                supported = ground && (hit.normal.y>=.84f ||
                    (hit.collider.TryGetComponent<SandSurface>(out var road) && road.id=="miner-Roads.003"));
            }
            if(crossing && supported)
                top=Mathf.Max(top,Mathf.Lerp(.51f,.94f,Mathf.Clamp01(Mathf.Min(p.z-53f,62.5f-p.z)/1.5f)));
            // A slope or exposed roof can hold a stationary vehicle without being a road.
            return (settling || supported) && top > -10;
        }
        public bool Ground(Vector3 p, OutpostTruck truck, out Vector3 point, bool straightDock = false)
            => DrivePoint(p,truck,out point,out _,straightDock);
        public bool DrivePoint(Vector3 p,OutpostTruck truck,out Vector3 point,out Vector3 normal,bool straightDock=false)
        {
            normal=Vector3.up;
            point=p;
            if(!Support(p,truck,out float y))return false;
            point.y=y;
            // Compare opposite axle samples with the centre. A steady incline
            // is driveable even when the total change in elevation exceeds 1 m.
            float previous=0;
            for(int axis=0;axis<4;axis++)
            {
                Vector3 offset=straightDock
                    ? truck.dock.right*(axis<2 ? 1.4f : -1.4f) + truck.dock.forward*(axis%2==0 ? 3.7f : -3.7f)
                    : (axis<2 ? Vector3.right : Vector3.forward)*(axis%2==0 ? 2.5f : -2.5f);
                if(!Support(p+offset,truck,out float edge) || Mathf.Abs(edge-y)>1.45f)return false;
                if(straightDock)continue;
                if((axis&1)==0)previous=edge;
                else
                {
                    if(Mathf.Abs((edge+previous)*.5f-y)>.75f)return false;
                    if(axis==1)normal.x=(edge-previous)/5f;
                    else normal.z=(edge-previous)/5f;
                }
            }
            normal.Normalize();
            if(normal.y<.86f)return false;
            if(truck.save.burial && truck.save.burial.PitNear(p,normal))return false;
            // Only the straight final approach has a fixed heading and no corner swing.
            var halfSize=straightDock ? new Vector3(1.85f,1.75f,4.4f) : new Vector3(4.4f,1.75f,4.4f);
            int n=Physics.OverlapBoxNonAlloc(point+Vector3.up*2.15f,halfSize,
                overlaps,straightDock ? truck.dock.rotation : Quaternion.identity,truck.save.vacuum.QueryMask,QueryTriggerInteraction.Ignore);
            if(n==overlaps.Length)return false;
            for(int i=0;i<n;i++)
            {
                var c=overlaps[i];
                // A player standing beside the parked cab must not trigger terrain recovery.
                // Keep the normal obstacle check for proposed driving positions.
                if (p == truck.transform.position && c.transform.IsChildOf(truck.save.player.player.transform.root)) continue;
                if(!RoadOrGround(c) && !c.transform.IsChildOf(truck.transform))return false;
            }
            return true;
        }
        static float Distance(Vector3 a,Vector3 b)
        {
            a.y=b.y;
            return Vector3.Distance(a,b);
        }
        public void Begin(Vector3 from,Vector3 to)
        {
            Clear(); points.Clear(); closed.Clear(); parent.Clear(); cost.Clear();
            start = closest = Key(from); end = Key(to); goal = to;
            foreach (int key in blocked) if (key != start) closed.Add(key);
            points[start] = from;
            cost[start] = 0;
            best = float.PositiveInfinity;
            Push(0,start);
        }
        public void Step(OutpostTruck truck)
        {
            // The camp extends beyond the diggable map. Include the dock and room to turn.
            // Recovery and saved parking positions can be north of the intake.
            // Keep room to leave those positions as well as to reach the dock.
            float northLimit = Mathf.Max(268f, Mathf.Max(truck.dock.position.z,
                Mathf.Max(points[start].z, goal.z)) + 12f);
            double deadline=Time.realtimeSinceStartupAsDouble+.0015;
            for (int work=0,pops=0;work<8 && pops<32 && Searching;pops++)
            {
                // Finish the current cell, then resume next frame on slow physics queries.
                if(work>0 && Time.realtimeSinceStartupAsDouble>=deadline)return;
                int key = Pop();
                if (!closed.Add(key)) continue;
                work++;
                var p = points[key];
                float h = Distance(p,goal);
                float remaining=truck.State==OutpostTruck.Trip.Returning ? Vector3.Distance(p,goal) : h;
                // Don't drive back up the hill for a partial route that ends
                // only a few metres closer across a sand wall. Still search
                // the full graph and accept any detour that reaches the goal.
                if (remaining < best && (key==start || truck.State==OutpostTruck.Trip.ToCamp ||
                    cost[key]<=20f+2f*(Distance(points[start],goal)-h)))
                { best = remaining; closest = key; }
                bool arrived=truck.State==OutpostTruck.Trip.Returning ? h<=truck.LoadingStop && truck.WithinReturnRange(p,goal) :
                    truck.State==OutpostTruck.Trip.Following && h<=truck.LoadingStop;
                if(arrived || key==end)closest=key;
                // A disconnected target can exhaust the entire search budget. Drive
                // the useful part first, then replan from the edge of the excavation.
                bool partial=closed.Count>=300 && Distance(points[start],goal)-best>=12f;
                if (key == end || arrived || partial || closed.Count >= 4800)
                {
                    open.Clear();
                    break;
                }
                foreach(int offset in Offsets)
                {
                    int next = key+offset;
                    if (closed.Contains(next)) continue;
                    if (!points.TryGetValue(next,out var q))
                    {
                        var cell = Point(next);
                        if (Mathf.Abs(cell.x)>254 || cell.z < -268f || cell.z > northLimit || !Ground(cell,truck,out q))
                        { closed.Add(next); continue; }
                        points[next] = q;
                    }
                    bool diagonal=Mathf.Abs(offset)!=1 && Mathf.Abs(offset)!=512;
                    if (Mathf.Abs(q.y-p.y)>(diagonal ? 1.55f : 1.15f)) continue;
                    float g = cost[key]+Vector3.Distance(p,q);
                    if (cost.TryGetValue(next,out float old) && old<=g) continue;
                    if(diagonal)
                    {
                        int row=offset>0 ? 512 : -512;
                        // The full truck footprint can fit on a diagonal ramp even if
                        // the adjacent grid centres are not both valid parking places.
                        if(!points.ContainsKey(key+row) || !points.ContainsKey(key+offset-row))
                        {
                            if(!Ground((p+q)*.5f,truck,out var mid) ||
                                Mathf.Abs(mid.y-p.y)>.85f || Mathf.Abs(mid.y-q.y)>.85f)continue;
                        }
                    }
                    parent[next]=key; cost[next]=g;
                    Push(g+1.25f*Distance(q,goal),next);
                }
            }
            if (Searching) return;
            if (closest == end && start == end) path.Push(goal);
            int remainingLinks=parent.Count;
            for(int k=closest;k!=start;)
            {
                if(remainingLinks--<=0 || !parent.TryGetValue(k,out int previous) || !points.TryGetValue(k,out var point))
                {
                    path.Clear();
                    return;
                }
                path.Push(point);
                k=previous;
            }
        }
    }
}
