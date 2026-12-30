using System;
using System.Collections.Generic;
using UnityEngine;

namespace SandstormCleanup
{
    public sealed partial class OutpostCampaign : MonoBehaviour
    {
        [Serializable] public class Entry
        {
            public string key;
            public bool complete;
            public int checks,inspections;
            public bool credited;
            public bool discovered;
            public float baseline;
        }
        [Serializable] public class Record
        {
            public Entry[] jobs;
            public int siteVersion;
            public string tracked;
            public double directKg,truckKg;
            public bool reduced;
            public bool cityRewarded;
            public int stagePayments;
            public bool ladderLearned;
        }
        public ContractSite[] jobs;
        public string[] chapters={"First Return","Reconnection","Rediscovery","Homecoming"};
        [Range(2,9)] public float useDistance=4.8f;
        public bool reducedMotion;
        SaveSystem save;
        OutpostTutorial tutorial;
        double directKg,truckKg;
        public ContractSite Active {get;private set;}
        internal bool LadderLearned;
        public bool Ready=>save && tutorial;
        public bool Completed(string key)=>Find(key)?.credited==true;
        public bool WideAuthorized=>save && save.upgrades.locker && save.upgrades.locker.Unlocked(1);
        public bool DiscAuthorized=>save && save.upgrades.locker && save.upgrades.locker.Unlocked(2);
        public bool FreeCleaning
        {
            get
            {
                // Old receipts preserve purchases even when expanded sites need another pass.
                if(!Ready || jobs.Length==0)return false;
                foreach(var site in jobs)if(!site.complete)return false;
                return true;
            }
        }
        internal bool InCampaign=>Ready && tutorial.CampaignOpen;
        internal bool CanCheck {get;private set;}
        internal string Action {get;private set;}
        internal string Guidance {get;private set;}
        internal Vector3 Target {get;private set;}
        internal string PinLabel=>Active?Active.Code:FinalPin?Codes[sector]:"";
        internal DeepSandBurial Terrain=>save.burial;
        internal bool IsHousing(SandSurface surface)=>surface && surface==houses;
        internal bool HasPin=>InCampaign && (Active || FinalPin);
        ContractSite Find(string key)
        {
            foreach(var job in jobs)if(job.key==key)return job;
            return null;
        }
        internal void PrepareSites(SaveSystem owner)
        {
            owner.burial.Initialize();
            foreach(var job in jobs)
            {
                job.Prepare();
                if(job.rule==ContractSite.Rule.Cleanup || job.rule==ContractSite.Rule.Emblem)
                    owner.burial.RegisterRegion(job);
            }
            foreach(var surface in owner.surfaces)if(surface)surface.RegisterSites(jobs);
        }
        internal void Initialize(SaveSystem owner,OutpostTutorial source,bool sitesPrepared=false)
        {
            save=owner;tutorial=source;
            save.vacuum.campaign=this;
            if(!sitesPrepared)PrepareSites(owner);
            BindBoard();
        }
        internal Record Capture()
        {
            if(!Ready)return null;
            var result=new Record{siteVersion=1,tracked=Active?Active.key:null,jobs=new Entry[jobs.Length],
                directKg=directKg,truckKg=truckKg,reduced=reducedMotion,cityRewarded=rewarded,stagePayments=this.stagePayments,ladderLearned=LadderLearned};
            for(int i=0;i<jobs.Length;i++)
            {
                var j=jobs[i];
                result.jobs[i]=new Entry{key=j.key,complete=j.complete,credited=j.credited,discovered=j.discovered,checks=j.checks,inspections=j.inspections,baseline=j.baseline};
            }
            return result;
        }
        internal void Restore(Record record)
        {
            if(!Ready)return;
            ResetSurvey(record?.cityRewarded??false);
            stagePayments=record?.stagePayments??0;
            var receipts=save.upgrades.wallet?save.upgrades.wallet.playerData.restorationReceipts:null;
            if(receipts!=null)
            {
                rewarded|=Array.IndexOf(receipts,CityReceipt)>=0;
                for(int i=0;i<StageIds.Length;i++)
                    if(Array.IndexOf(receipts,StageIds[i])>=0)stagePayments|=1<<i;
            }
            LadderLearned=record?.ladderLearned??false;
            directKg=record?.directKg??0;
            truckKg=record?.truckKg??0;
            reducedMotion=record?.reduced??reducedMotion;
            var wallet=save.upgrades.wallet;
            var data=wallet?wallet.playerData:null;
            // A wallet checkpoint can reach disk before the city snapshot.
            if(data!=null)
            {
                var gun=save.vacuum;
                if(data.sandDirectKg>directKg)
                {
                    gun.Stored=Mathf.Max(0,gun.Stored-(float)(data.sandDirectKg-directKg));
                    directKg=data.sandDirectKg;
                }
                if(data.sandTruckKg>truckKg)
                {
                    var truck=gun.truck;
                    if(truck)truck.Restore(Mathf.Max(0,truck.Cargo-(float)(data.sandTruckKg-truckKg)),
                        (int)OutpostTruck.Trip.Returning,truck.transform.position,truck.Level);
                    truckKg=data.sandTruckKg;
                }
            }
            foreach(var j in jobs)
            {
                j.discovered=j.credited=false;j.checks=j.inspections=0;
                if(record?.jobs!=null)foreach(var entry in record.jobs)
                {
                    if(entry==null || entry.key!=j.key)continue;
                    j.credited=entry.complete || entry.credited;
                    j.discovered=entry.discovered || entry.checks>0 || entry.inspections>0;
                    if(record.siteVersion==1)
                    {
                        j.checks=entry.checks;
                        j.inspections=Mathf.Clamp(entry.inspections,0,1);
                    }
                    break;
                }
                if(data?.restorationReceipts!=null && Array.IndexOf(data.restorationReceipts,j.key)>=0)j.credited=true;
                j.complete=j.credited;
                if(j.rule==ContractSite.Rule.Cleanup)
                {
                    j.Sample(save.burial);
                    j.complete=j.credited && j.remaining==0;
                }
            }
            if(tutorial.FirstFinished)jobs[0].credited=jobs[0].complete=true;
            if(jobs[0].complete && !tutorial.FirstFinished && tutorial.CampaignOpen) tutorial.FinishFirst();
            Active=NextAvailable();
            CanCheck=false;
            ResetBoard();
            if(tutorial.CampaignOpen && Active && Active.presentation)
                tutorial.MissionLine(Active.presentation.briefing);
            if(Active)RefreshTarget(save.player.player.view.transform.position);
        }
        ContractSite NextAvailable()
        {
            foreach(var job in jobs)if(job.Available)return job;
            return null;
        }
        internal void Sale(float kilograms,bool truck)
        {
            if(kilograms<=0 || !float.IsFinite(kilograms))return;
            if(truck)truckKg+=kilograms;else directKg+=kilograms;
            save.upgrades.ChangeCoins(kilograms*save.upgrades.tool.coinsPerKg);
            if(save.upgrades.wallet)
            {
                var w=save.upgrades.wallet.playerData;
                w.sandDirectKg=directKg;w.sandTruckKg=truckKg;
            }
        }
        static readonly string[] StageIds={"chapter_01.A8.half","city.E1","city.E2","city.E3","city.E4"};
        int stagePayments;
        bool PayStage(int index,int value,string title)
        {
            int bit=1<<index;
            if((stagePayments&bit)!=0 || value<=0)return false;
            stagePayments|=bit;
            var wallet=save.upgrades.wallet;
            if(wallet)
            {
                var data=wallet.playerData;
                var ids=data.restorationReceipts??Array.Empty<string>();
                if(Array.IndexOf(ids,StageIds[index])>=0)return false;
                Array.Resize(ref ids,ids.Length+1);
                ids[ids.Length-1]=StageIds[index];
                data.restorationReceipts=ids;
            }
            save.upgrades.ChangeCoins(value);
            message.text=$"{title}   /   +{value:N0} coins";
            receiptSeconds=3.5f;
            return true;
        }
        internal void Tick(Vector3 player)
        {
            if(!InCampaign)return;
            if(!tutorial.FirstFinished && jobs[0].complete){tutorial.FinishFirst();ShowTracked();}
            if(!Active){FinalTick(player);return;}
            RefreshTarget(player);
            if(Active.rule==ContractSite.Rule.Cleanup)
            {
                // Use the real samples and available tank capacity, including when
                // the last normal stroke finished just before this survey tick.
                var gun=save.vacuum;
                if(Active.LastPatch && Active.remaining<=2 && gun.State==VacuumGun.Mode.Suction &&
                    Active.Contains(player,gun.Range))
                {
                    gun.Stored+=Active.FinishTrace(save.burial,gun.Capacity-gun.Stored);
                    Active.Sample(save.burial,player);
                }
                if(!Active.credited && Active.Code=="A8" && Active.remaining>0 && Active.Cleared>=.5f &&
                    PayStage(0,Active.reward/2,"A8   /   50% cleared"))save.SaveInBackground();
                if(Active.remaining==0)
                {
                    if(!Active.NeedsWalkthrough)Complete();
                    return;
                }
                var audio=Active.presentation;
                if(audio && Active.checks<audio.steps.Length &&
                    Active.Cleared>=(Active.checks+1f)/(audio.steps.Length+1))
                    tutorial.MissionLine(audio.steps[Active.checks++]);
            }
            else if(Active.rule==ContractSite.Rule.Emblem && Active.remaining==0 &&
               save.burial.SurfaceHeight(tutorial.Goal)-tutorial.Goal.y<=.045f)Complete();
            else if(Active.rule==ContractSite.Rule.Sale && directKg+truckKg>0)Complete();
        }
        void RefreshTarget(Vector3 player)
        {
            CanCheck=false;
            var job=Active;
            string header=job.Code+"   /   "+job.title;
            if(job.rule==ContractSite.Rule.Sale)
            {
                var truck=save.vacuum.truck;
                Target=truck?truck.machine.transform.position:tutorial.Goal;
                if(truck && truck.Cargo>0)
                {
                    Guidance=truck.CanSend?"A2   /   Send truck to sell the load":$"A2   /   {truck.Status}   •   {truck.Cargo*save.upgrades.tool.coinsPerKg:N0} pending";
                }
                else if(save.vacuum.Stored<=0)
                {Target=tutorial.Goal;Guidance="A2   /   Vacuum sand beside the ramp";}
                else
                {
                    if(truck && truck.CanLoad && (player-truck.transform.position).sqrMagnitude<(player-Target).sqrMagnitude)
                        Target=truck.bed.outlet?truck.bed.outlet.position:truck.bed.transform.position;
                    Guidance="A2   /   Aim at truck or intake. Hold to load";
                }
                return;
            }
            job.Sample(save.burial,job.rule==ContractSite.Rule.Cleanup && (job.Chapter>0 || job.Code=="A8")?player:(Vector3?)null);
            Target=job.zones[0].centre.position;
            if(job.remaining>0)
            {
                Target=job.dirtyPoint;
                if(job.Code=="A8")
                {
                    string side=Target.z<76?"Front steps":Target.z>103?"Rear":Target.x<-42?"West side":"East side";
                    Guidance=$"A8  {side}   /   {job.Breakdown}";
                }
                else if(job.Chapter>0 && job.bounds.Length>0 && job.bounds[0].size.sqrMagnitude>900)
                {
                    var offset=Target-job.bounds[0].center;
                    string side=Mathf.Abs(offset.x)>Mathf.Abs(offset.z)
                        ? (offset.x<0?"West":"East") : (offset.z<0?"South":"North");
                    Guidance=$"{job.Code}  {side} side   /   {job.Breakdown}";
                }
                else Guidance=$"{job.Code}  {job.title}   /   {job.Breakdown}";
                return;
            }
            if(job.rule==ContractSite.Rule.Emblem)
            {Target=tutorial.Goal;Guidance="A1   /   Uncover the brass emblem";return;}
            if(job.NeedsWalkthrough)
            {
                Target=job.zones[job.inspections==0?0:job.zones.Length-1].centre.position;
                Action=job.Inspection;
                CanCheck=(player-Target-Vector3.up*1.5f).sqrMagnitude<=3.5f*3.5f;
                Guidance=CanCheck?$"{job.Code}   /   Tap “{Action}”":
                    $"{job.Code}   /   {Action}   •   {job.inspections+1}/{job.InspectionCount}";
                return;
            }
            if(job.rule!=ContractSite.Rule.Timetable)return;
            var approach=Target+Vector3.up*.75f;
            Action=job.zones[0].action;
            CanCheck=Vector3.Distance(player,approach)<=useDistance &&
                !Physics.Linecast(player,approach,save.vacuum.QueryMask,QueryTriggerInteraction.Ignore);
            Guidance=job.Code+"   /   "+Action;
        }
        internal void Inspect()
        {
            if(!InCampaign || !Active || !Active.Available || (Active.rule!=ContractSite.Rule.Timetable && !Active.NeedsWalkthrough))return;
            RefreshTarget(save.player.player.view.transform.position);
            if(!CanCheck)return;
            if(Active.NeedsWalkthrough && Active.inspections+1<Active.InspectionCount)
            {
                Active.inspections=1;
                RefreshTarget(save.player.player.view.transform.position);
                save.SaveInBackground();
                return;
            }
            Complete();
        }
        int RemainingAward(ContractSite job) =>
            job.Code=="A8" && (stagePayments&1)!=0 ? job.reward-job.reward/2 : job.reward;
        void Complete()
        {
            var job=Active;
            if(!job || !job.Available || !InCampaign)return;
            bool alreadyPaid=job.credited;
            job.credited=job.complete=true;CanCheck=false;
            if(job.rule==ContractSite.Rule.Cleanup)
                foreach(var layer in job.landmarks)layer.FinishCleanMesh();
            var wallet=save.upgrades.wallet;
            bool paid=alreadyPaid;
            if(wallet)
            {
                var w=wallet.playerData;
                var ids=w.restorationReceipts??Array.Empty<string>();
                paid|=Array.IndexOf(ids,job.key)>=0;
                if(!paid)
                {
                    Array.Resize(ref ids,ids.Length+1);
                    ids[ids.Length-1]=job.key;
                    w.restorationReceipts=ids;
                }
            }
            int balance=RemainingAward(job);
            if(!paid)save.upgrades.ChangeCoins(balance);
            Active=NextAvailable();
            if(job.rule==ContractSite.Rule.Emblem)tutorial.FinishFirst();
            if(Active)RefreshTarget(save.player.player.view.transform.position);
            Celebrate(job,paid?0:balance);
            if(job.presentation)
                tutorial.MissionLine(job.presentation.Ending((tutorial.Mask&(1<<14))!=0),true);
            if(Active && Active.presentation)tutorial.MissionLine(Active.presentation.briefing);
            save.SaveInBackground();
        }
    }
}
