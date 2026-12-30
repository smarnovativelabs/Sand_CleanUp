using System;
using UnityEngine;

namespace SandstormCleanup
{
    public sealed partial class OutpostCampaign
    {
        [Header("Final city cleanup")]
        [Min(0)] public int cityBonus=50000;
        [Range(1024,16384)] public int surveyBudget=8192;
        const float LocalReach=12f;
        const string CityReceipt="city.cleanup.v1";
        static readonly string[] SectorLabels={"E1  Northwest","E2  Northeast","E3  Southwest","E4  Southeast"};
        static readonly string[] Codes={"E1","E2","E3","E4"};
        public bool CityComplete {get;private set;}
        internal bool FinalPending=>InCampaign && !Active && !CityComplete && FreeCleaning;
        internal bool FinalPin=>patch>=0 && !Active && !CityComplete;
        internal string FinalLabel=>FinalPin?SectorLabels[sector]:"City survey";
        internal string CityStatus=>CityComplete?"City clean   /   100%":FinalLabel+"   /   "+CityFraction.ToString("P2");
        bool rewarded,checking,scanned;
        int layer,index,sector,patch=-1;
        // Fixed 12 m tiles. One integer per sample links the remaining grains in a tile.
        // Built only after D7, amortised over frames, and released on completion.
        const int Side=64,Half=Side/2,Mask=(1<<24)-1;
        int[] heads;
        int[] brushCursors;
        int nextTile;
        int[][] links;
        int Layers=>save.surfaces.Length+1;
        SandSurface Layer(int l)=>l==0?null:save.surfaces[l-1];
        public double CityFraction
        {
            get
            {
                if(CityComplete)return 1;
                double total=Terrain.InitialMass,left=Terrain.RemainingMass;
                foreach(var s in save.surfaces)if(s){total+=s.InitialMass;left+=s.RemainingMass;}
                return total<=0?0:Math.Max(0,Math.Min(.9999,1-left/total));
            }
        }
        void ResetSurvey(bool paid)
        {
            rewarded=paid;CityComplete=checking=scanned=false;
            heads=brushCursors=null;links=null;patch=-1;sector=layer=index=nextTile=0;
        }
        static int Tile(Vector3 point)
        {
            int x=Mathf.Clamp(Half+Mathf.FloorToInt(point.x/12),0,Side-1);
            int z=Mathf.Clamp(Half+Mathf.FloorToInt(point.z/12),0,Side-1);
            return z*Side+x;
        }
        static int Sector(int tile)=>(tile%Side>=Half?1:0)+(tile/Side<Half?2:0);
        bool Live(int l,int i)=>l==0?Terrain.LocalMass(i,false)>0:Layer(l).SampleMass(i)>0;
        Vector3 Location(int l,int i)=>l==0?Terrain.CellPoint(i):Layer(l).SamplePoint(i);
        void SurveyFrame()
        {
            if(!Ready || Active || CityComplete || scanned || !InCampaign || !FreeCleaning || Time.timeScale<=0 || tutorial.Modal)return;
            heads??=new int[Side*Side];
            brushCursors??=new int[Side*Side];
            links??=new int[Layers][];
            int left=Mathf.Clamp(surveyBudget,1024,16384);
            while(layer<Layers && left>0)
            {
                var s=Layer(layer);
                if(layer>0 && !s){layer++;continue;}
                int count=layer==0?Terrain.CellCount:s.SampleCount;
                int end=Math.Min(count,index+left);
                left-=end-index;
                var matrix=s?s.transform.localToWorldMatrix:Matrix4x4.identity;
                for(;index<end;index++)
                {
                    if(!Live(layer,index))continue;
                    int tile=Tile(s?s.WorldSample(index,matrix):Terrain.CellPoint(index));
                    links[layer]??=new int[count];
                    links[layer][index]=heads[tile];
                    heads[tile]=(layer<<24)|(index+1);
                }
                if(index==count){layer++;index=0;}
            }
            scanned=layer==Layers;
        }
        // Samples only decrease between loads. Discard stale pointers after ordinary gun strokes.
        bool FindLive(int tile,ref int budget)
        {
            while(heads[tile]!=0 && budget>0)
            {
                budget--;
                int node=heads[tile],l=node>>24,i=(node&Mask)-1;
                if(Live(l,i))return true;
                heads[tile]=links[l][i];
            }
            return false;
        }
        Vector3 Point(int node)=>Location(node>>24,(node&Mask)-1);
        bool ChoosePatch(Vector3 player)
        {
            int work=4096;
            if(patch>=0 && FindLive(patch,ref work))return true;
            patch=-1;
            while(sector<4)
            {
                float best=float.MaxValue;
                for(int t=0;t<heads.Length;t++)
                {
                    if(heads[t]==0 || Sector(t)!=sector)continue;
                    if(!FindLive(t,ref work))
                    {
                        if(work==0){patch=-1;return false;}
                        continue;
                    }
                    Vector3 delta=Point(heads[t])-player;delta.y=0;
                    if(delta.sqrMagnitude<best){best=delta.sqrMagnitude;patch=t;}
                }
                if(patch>=0){checking=false;return true;}
                // Only after the full tile scan confirms no live sample in this sector.
                if(!rewarded && PayStage(sector+1,cityBonus/5,SectorLabels[sector]))save.SaveInBackground();
                sector++;
            }
            if(!checking)
            {
                checking=true;layer=index=sector=0;scanned=false;
                Array.Clear(heads,0,heads.Length);
                Array.Clear(brushCursors,0,brushCursors.Length);
            }
            else if(CityFraction>.95)FinishCity();
            return false;
        }
        internal static bool Nearby(Vector3 eye,Vector3 point)
        {
            Vector3 delta=point-eye;
            return delta.x*delta.x+delta.z*delta.z<=LocalReach*LocalReach;
        }
        void FinalTick(Vector3 player)
        {
            CanCheck=false;
            Action=string.Empty;
            if(!FinalPending || !scanned || !ChoosePatch(player))return;
            Target=Point(heads[patch]);
            Guidance=FinalLabel+"   /   "+CleanupHint(player);
        }
        string CleanupHint(Vector3 player)
        {
            var gun=save.vacuum;
            if(gun.TankFull)return "Unload tank";
            if(gun.State==VacuumGun.Mode.Suction && gun.RemovedLastStroke>0)return "Keep vacuuming";
            // This runs on the tutorial tick. Only inspect the first obstacle
            // between the camera and the marker, using the same mask as the gun.
            if(Physics.Linecast(player,Target,out var hit,gun.QueryMask,QueryTriggerInteraction.Ignore)
                && (hit.point-Target).sqrMagnitude>9 && Nearby(player,hit.point))
            {
                Vector3 gap=Target-hit.point;
                if(gap.x*gap.x+gap.z*gap.z>gun.Radius*gun.Radius)
                    return "Go around the obstacle";
                if(gun.TooClose)return "Step back and aim down";
                return "Vacuum the near side";
            }
            if(!Nearby(player,Target))return "Move closer to marker";
            if(gun.TooClose)return "Step back and aim down";
            if(Target.y<player.y-3)return "Aim down near marker";
            if(Target.y>player.y+3)return "Aim up at the surface";
            return (heads[patch]>>24)==0?"Vacuum the ground":"Vacuum the surface";
        }
        // A clean wall can hide paving, terrain or trim under the brush. Only
        // inspect samples under a real stroke, independently of the HUD marker.
        internal float LiftResidue(Vector3 eye,Vector3 contact,float radius,float budget)
        {
            if(!FinalPin || !Nearby(eye,contact) || budget<=0)return 0;
            // Limit contact distance, then use the upgraded brush around that contact.
            int span=Mathf.CeilToInt(radius/LocalReach);
            int width=span*2+1, count=width*width, remaining=288;
            int centre=Tile(contact);
            float taken=0;
            // Visit nearby tiles in turn. Resume long lists on the next
            // stroke so a dense facade cannot monopolise a mobile frame.
            for(int n=0;n<count && remaining>0 && taken<budget;n++)
            {
                int k=nextTile%count;
                nextTile=(k+1)%count;
                int x=centre%Side+k%width-span,z=centre/Side+k/width-span;
                if((uint)x>=Side || (uint)z>=Side)continue;
                int t=z*Side+x;
                if(heads[t]==0)continue;
                float dx=Mathf.Max(0,Mathf.Abs((x-Half+.5f)*LocalReach-contact.x)-LocalReach*.5f);
                float dz=Mathf.Max(0,Mathf.Abs((z-Half+.5f)*LocalReach-contact.z)-LocalReach*.5f);
                if(dx*dx+dz*dz>radius*radius)continue;
                int node=brushCursors[t]!=0?brushCursors[t]:heads[t];
                for(int work=0;work<48 && remaining>0 && node!=0 && taken<budget;work++)
                {
                    remaining--;
                    int l=node>>24,i=(node&Mask)-1;
                    int next=links[l][i];
                    if(Live(l,i))
                    {
                        var point=Point(node);
                        var d=point-contact;
                        if(d.x*d.x+d.z*d.z<=radius*radius)
                            taken+=l==0?Terrain.SweepCell(i,budget-taken):Layer(l).VacuumSample(i,budget-taken);
                    }
                    else if(node==heads[t])heads[t]=next;
                    node=next;
                }
                brushCursors[t]=node;
            }
            return taken;
        }
        void FinishCity()
        {
            // Both passes found no live samples. Reconcile accumulated float drift only now.
            Terrain.ConfirmEmpty();
            foreach(var s in save.surfaces)if(s)s.ConfirmEmpty();
            CityComplete=true;patch=-1;heads=brushCursors=null;links=null;
            var wallet=save.upgrades.wallet;
            if(wallet)
            {
                var data=wallet.playerData;
                var ids=data.restorationReceipts??Array.Empty<string>();
                rewarded|=Array.IndexOf(ids,CityReceipt)>=0;
                if(!rewarded)
                {
                    Array.Resize(ref ids,ids.Length+1);ids[ids.Length-1]=CityReceipt;
                    data.restorationReceipts=ids;
                }
            }
            if(rewarded)return;
            rewarded=true;
            int finalBonus=cityBonus-4*(cityBonus/5);
            save.upgrades.ChangeCoins(finalBonus);
            tutorial.MissionTone(true);
            message.text=$"CITY CLEAN   /   100%\nAll sectors cleared   +{finalBonus:N0} coins";
            receiptSeconds=8;
            save.SaveInBackground();
        }
    }
}
