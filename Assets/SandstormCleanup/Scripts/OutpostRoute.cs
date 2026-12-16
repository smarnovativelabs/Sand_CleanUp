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
            bool allowed=c.name=="Terrain" || (c.TryGetComponent<SandSurface>(out var s) &&
                (s.VacuumOnly || s.id=="miner-tunnel-grass" || s.id=="miner-Railway_Tracks"));
            surfaces[c]=allowed;
            return allowed;
        }
        bool Support(Vector3 p,OutpostTruck truck,out float top)
        {
            top = -100;
            int count = Physics.RaycastNonAlloc(new Vector3(p.x,100,p.z),Vector3.down,hits,115,
                truck.save.vacuum.QueryMask,QueryTriggerInteraction.Ignore);
            if(count==hits.Length)return false;
            bool supported=false;
            for (int i=0;i<count;i++)
            {
                var hit = hits[i];
                if (hit.point.y <= top || hit.transform.IsChildOf(truck.transform)) continue;
                // RFPS LeanCollider uses a different layer from the player root.
                if (hit.transform.IsChildOf(truck.save.player.player.transform.root)) continue;
                top = hit.point.y;
                supported = hit.normal.y>=.84f && RoadOrGround(hit.collider);
            }
            return supported && top > -10;
        }
        public bool Ground(Vector3 p, OutpostTruck truck, out Vector3 point, bool straightDock = false)
        {
            point=p;
            if(truck.save.burial && truck.save.burial.PitNear(p))return false;
            if(!Support(p,truck,out float y))return false;
            point.y=y;
            // Sample the full-size chassis and leave room for the rear corners to swing.
            for(int axis=0;axis<4;axis++)
            {
                Vector3 offset=straightDock
                    ? truck.dock.right*(axis<2 ? 1.4f : -1.4f) + truck.dock.forward*(axis%2==0 ? 3.7f : -3.7f)
                    : (axis<2 ? Vector3.right : Vector3.forward)*(axis%2==0 ? 3.7f : -3.7f);
                if(!Support(p+offset,truck,out float edge) || Mathf.Abs(edge-y)>1.45f)return false;
            }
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
            best = Distance(from,to);
            Push(best,start);
        }
        public void Step(OutpostTruck truck)
        {
            // The camp extends beyond the diggable map. Include the dock and room to turn.
            float northLimit = Mathf.Max(268f, truck.dock.position.z + 4f);
            for (int work=0;work<8 && Searching;work++)
            {
                int key = Pop();
                if (!closed.Add(key)) continue;
                var p = points[key];
                float h = Distance(p,goal);
                if (h < best) { best = h; closest = key; }
                if (key == end || (truck.State != OutpostTruck.Trip.ToCamp && h <= truck.stopDistance) || closed.Count >= 3000)
                {
                    open.Clear();
                    break;
                }
                foreach(int offset in Offsets)
                {
                    int next = key+offset;
                    if (closed.Contains(next)) continue;
                    if(Mathf.Abs(offset)>1 && Mathf.Abs(offset)!=512)
                    {
                        int row=offset>0 ? 512 : -512;
                        if(!points.ContainsKey(key+row) || !points.ContainsKey(key+offset-row))continue;
                    }
                    if (!points.TryGetValue(next,out var q))
                    {
                        var cell = Point(next);
                        if (Mathf.Abs(cell.x)>254 || cell.z < -268f || cell.z > northLimit || !Ground(cell,truck,out q))
                        { closed.Add(next); continue; }
                        points[next] = q;
                    }
                    if (Mathf.Abs(q.y-p.y)>1.1f) continue;
                    float g = cost[key]+Vector3.Distance(p,q);
                    if (cost.TryGetValue(next,out float old) && old<=g) continue;
                    parent[next]=key; cost[next]=g;
                    Push(g+1.25f*Distance(q,goal),next);
                }
            }
            if (Searching) return;
            if (closest == end && start == end) path.Push(goal);
            for (int k=closest;k!=start;k=parent[k]) path.Push(points[k]);
        }
    }
}
