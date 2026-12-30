using System;
using System.IO;
using UnityEngine;
namespace SandstormCleanup
{
    public sealed class SaveSystem : MonoBehaviour
    {
        [Serializable] public class SurfaceRecord {public string id,mask;}
        [Serializable] public class BinRecord {public string id;public float kilograms;}
        [Serializable] public class Data {public OutpostTutorial.TreasureRecord treasure;public bool grassApproach;public int armoryVersion;public GunLocker.Record armory;public OutpostCampaign.Record campaign;public int lesson,findMask,toolTutorialMask;public int version=1;public float coins,tank;public int[] levels;public Vector3 position;public SurfaceRecord[] surfaces;public DeepSandBurial.Snapshot burial;public BinRecord[] bins;public float truckCargo;public int truckState,truckLevel;public Vector3 truckPosition;}
        public UnityEngine.Playables.PlayableDirector openingDirector;
        public SandSurface[] surfaces;
        public DeepSandBurial burial;
        public UpgradeManager upgrades;
        public VacuumGun vacuum;
        public PlayerController player;
        public bool persistence=true;
        public string saveSlot="SandstormCity-v1";
        public string FilePath=>Path.Combine(Application.persistentDataPath,saveSlot+".json");
        bool loaded;
        internal bool ArmoryReady=>loaded;
        [SerializeField] OutpostTutorial sceneTutorial;
        public OutpostCampaign campaign;
        internal OutpostTutorial Tutorial {get;private set;}
        public RidgeOpening Opening { get; private set; }
        internal int ToolTutorialMask {get;private set;}
        internal void CompleteToolTutorial(int bit)
        {
            int next=ToolTutorialMask|bit;
            if(next==ToolTutorialMask)return;
            ToolTutorialMask=next;
            SaveInBackground();
        }
        public void PlayOpening()
        {
            if(!Opening && MinerCamp.Active(this)) Opening=RidgeOpening.Begin(this);
        }
        string AutoVacuumKey=>saveSlot+".AutoVacuum";
        void FaceCampStart(bool equipped)
        {
            var look=player.player.view.transform.parent.GetComponent<RFPSFull.SmoothMouseLook>();
            if(!look)return;
            look.originalRotation=Quaternion.identity;
            look.rotationX=equipped?-170f:71.21f;
            look.rotationY=equipped?-4f:7.1f;
            look.transform.rotation=Quaternion.Euler(-look.rotationY,look.rotationX,0);
        }
        System.Collections.IEnumerator Start()
        {
#if UNITY_EDITOR
            if(MinerCamp.Active(this) && UnityEditor.SessionState.GetBool("RidgeOpening.Preview",false))
            {
                UnityEditor.SessionState.EraseBool("RidgeOpening.Preview");
                persistence=false;
                PlayOpening();
            }
#endif
            if(persistence && saveSlot=="SandMiner-v1" && !File.Exists(FilePath)) PlayOpening();
            if(persistence && saveSlot=="SandMiner-v1")
            {
                upgrades.wallet=PlayerDataManager.EnsureLoaded();
                // Direct gameplay launches can bypass the main menu.
                CityQuality.ApplyRendering(CityQuality.Level);
            }
            if(persistence)vacuum.autoVacuum=PlayerPrefs.GetInt(AutoVacuumKey,0)==1;
            bool arrival=Opening;
            // Index the original terrain before the film moves it. Keep UI and gameplay
            // disabled until the film finishes, without surveying the city on the handoff.
            bool sitesPrepared=arrival && campaign && sceneTutorial && burial && MinerCamp.Active(this);
            if(sitesPrepared)
            {
                campaign.PrepareSites(this);
                foreach(var job in campaign.jobs)
                    if(job.rule==ContractSite.Rule.Cleanup)job.Sample(burial);
            }
            yield return null;
            if(arrival)
            {
                player.Teleport(player.spawn);
                // Match the parked shot only for a new arrival. Replays keep the player's view.
                FaceCampStart(false);
            }
            while(Opening)yield return null;
            if(MinerCamp.Active(this) && burial && (persistence || arrival))
            {
                Tutorial=sceneTutorial;
                if(Tutorial)
                {
                    if(campaign)campaign.Initialize(this,Tutorial,sitesPrepared);
                    Tutorial.Initialize(this);
                    if(campaign)campaign.Restore(null);
                }
                else Debug.LogError("Missing Outpost tutorial scene reference",this);
            }
            if(upgrades.locker)upgrades.locker.Restore(null,false);
            if(persistence)Load();
            if(Tutorial)
            {
                bool equipped=!vacuum.AwaitingIssue;
                if(equipped && vacuum.truck)vacuum.truck.ParkOnRoad();
                FaceCampStart(equipped);
            }
            loaded=true;
            if(upgrades.locker)upgrades.locker.EquipPendingPurchase();
            InvokeRepeating(nameof(SaveInBackground),30,30);
        }
        // A save is captured on the main thread (cheap copies), then Base64/JSON encoding and the
        // file write run on a worker thread. The full main-thread save cost ~545 ms on a Helio P35.
        sealed class Job {public Data data;public string[] ids;public byte[][] masks;public string path;public int sequence;}
        readonly object fileLock=new object();
        System.Threading.Tasks.Task pendingSave;
        bool saveQueued;
        int nextSequence,writtenSequence;
        // On the first write after recovery, keep the known-good backup intact.
        string damagedPath;
        void Update(){if(saveQueued&&(pendingSave==null||pendingSave.IsCompleted)){saveQueued=false;SaveInBackground();}}
        /// <summary>Saves without blocking gameplay. Use Save() when the file must exist before continuing.</summary>
        // An idle city checkpoint already writes the wallet synchronously.
        internal bool CheckpointBusy=>!persistence || !loaded || (pendingSave!=null && !pendingSave.IsCompleted);
        public void SaveInBackground()
        {
            if(pendingSave!=null&&!pendingSave.IsCompleted){saveQueued=true;return;}
            var job=Capture();if(job==null)return;
            pendingSave=System.Threading.Tasks.Task.Run(()=>Write(job));
        }
        void WaitForPendingSave(){try{pendingSave?.Wait();}catch(Exception){}}
        // The worker only reads snapshots. Reuse one until excavation changes the grid.
        int terrainRevision=-1;
        DeepSandBurial.Snapshot savedTerrain;
        Job Capture()
        {
            if(!persistence||!loaded)return null;
            try{
                if(upgrades.wallet)upgrades.wallet.SavePlayerData();
                // Dispatch and pause can happen together. Never copy/encode the whole untouched city.
                int count=0;
                foreach(var surface in surfaces)if(surface.HasEdits)count++;
                var data=new Data{grassApproach=true,armoryVersion=upgrades.locker?1:0,armory=upgrades.locker?upgrades.locker.Capture():null,campaign=campaign?campaign.Capture():null,lesson=Tutorial?Tutorial.Progress:0,findMask=Tutorial?Tutorial.Mask:0,toolTutorialMask=ToolTutorialMask,coins=upgrades.wallet?0:upgrades.Coins,tank=vacuum.Stored,levels=(int[])upgrades.levels.Clone(),position=player.player.transform.position,surfaces=new SurfaceRecord[count]};
                if(Tutorial)data.treasure=Tutorial.TreasureState;
                var job=new Job{data=data,ids=new string[count],masks=new byte[count][],path=FilePath,sequence=++nextSequence};
                int index=0;
                foreach(var surface in surfaces)
                {
                    if(!surface.HasEdits)continue;
                    job.ids[index]=surface.id;
                    job.masks[index++]=surface.CaptureBytes();
                }
                if(burial)
                {
                    if(savedTerrain==null || terrainRevision!=burial.SurveyRevision)
                    {
                        savedTerrain=burial.Capture();
                        terrainRevision=burial.SurveyRevision;
                    }
                    data.burial=savedTerrain;
                }
                // Bin piles are session-only. Retain the optional field solely to read legacy files.
                data.bins=null;
                if(vacuum.truck)
                {
                    data.truckLevel=vacuum.truck.Level;
                    data.truckPosition=vacuum.truck.transform.position;
                    data.truckCargo=vacuum.truck.Cargo;
                    data.truckState=(int)vacuum.truck.State;
                }
                return job;
            }catch(Exception e){Debug.LogWarning("City save failed: "+e.Message);return null;}
        }
        // SandSurface.CaptureBytes hands out the same array while a surface is unchanged, so its Base64
        // text is reused instead of re-encoding (and allocating) every mask on every autosave.
        readonly System.Runtime.CompilerServices.ConditionalWeakTable<byte[],string> encoded=new System.Runtime.CompilerServices.ConditionalWeakTable<byte[],string>();
        string Encode(byte[] mask){if(mask==null)return null;lock(encoded){if(encoded.TryGetValue(mask,out var text))return text;text=Convert.ToBase64String(mask);encoded.Add(mask,text);return text;}}
        void Write(Job job)
        {
            try{
                for(int i=0;i<job.masks.Length;i++)job.data.surfaces[i]=new SurfaceRecord{id=job.ids[i],mask=Encode(job.masks[i])};
                string json=JsonUtility.ToJson(job.data);
                lock(fileLock){
                    // Never let an older background save overwrite a newer one.
                    if(job.sequence<writtenSequence)return;
                    string path=job.path;File.WriteAllText(path+".tmp",json);
                    if(File.Exists(path))File.Replace(path+".tmp",path,path+(path==damagedPath?".corrupt":".bak"));
                    else File.Move(path+".tmp",path);
                    if(path==damagedPath)damagedPath=null;
                    writtenSequence=job.sequence;
                }
            }catch(Exception e){Debug.LogWarning("City save failed: "+e.Message);}
        }
        public void SetAutoVacuum(bool enabled)
        {
            vacuum.autoVacuum=enabled;
            if(!persistence)return;
            // Save this tiny preference immediately without serializing terrain/sand masks.
            PlayerPrefs.SetInt(AutoVacuumKey,enabled?1:0);
            PlayerPrefs.Save();
        }
        /// <summary>Saves and returns once the file is written (pause, quit, menu, verification).</summary>
        public void Save()
        {
            var job=Capture();if(job==null)return;
            Write(job);
        }
        static Data ReadCheckpoint(string path)
        {
            try
            {
                var data=JsonUtility.FromJson<Data>(File.ReadAllText(path));
                if(data==null || data.version!=1 || data.levels==null || data.levels.Length!=4)return null;
                // Reject damaged masks before applying any terrain, wallet or mission changes.
                if(data.surfaces!=null)
                {
                    byte[] scratch=Array.Empty<byte>();
                    foreach(var record in data.surfaces)
                    {
                        if(record==null || string.IsNullOrEmpty(record.mask))return null;
                        int size=record.mask.Length/4*3;
                        if(scratch.Length<size)scratch=new byte[size];
                        if(!Convert.TryFromBase64String(record.mask,scratch,out int bytes) || bytes==0)return null;
                    }
                }
                return data;
            }
            catch(ArgumentException){return null;}
            catch(IOException){return null;}
        }

        public void Load()
        {
            WaitForPendingSave();
            if(!File.Exists(FilePath))return;
            try{
                string source=FilePath;
                var data=ReadCheckpoint(source);
                if(data==null)
                {
                    source+=".bak";
                    if(File.Exists(source))data=ReadCheckpoint(source);
                    if(data==null)
                    {
                        Debug.LogWarning("City checkpoint is invalid and no usable backup was found.");
                        return;
                    }
                    lock(fileLock)damagedPath=FilePath;
                    Debug.LogWarning("Invalid city checkpoint. Restored the previous backup.");
                }
                if(upgrades.locker && data.armoryVersion==0 && !File.Exists(FilePath+".pre-armory"))
                    File.Copy(source,FilePath+".pre-armory");
                if(burial&&data.burial!=null)burial.Restore(data.burial);
                if(data.surfaces!=null)
                {
                    var masks=new System.Collections.Generic.Dictionary<string,string>(data.surfaces.Length);
                    foreach(var record in data.surfaces)if(record.id!=null)masks[record.id]=record.mask;
                    foreach(var surface in surfaces)
                    {
                        if(surface.id!=null && masks.TryGetValue(surface.id,out var mask))surface.Restore(mask,!data.grassApproach);
                        else surface.RestoreInitialMask();
                    }
                }
                if(upgrades.wallet)upgrades.wallet.ImportSandCash(data.coins);
                else upgrades.Coins=Mathf.Max(0,data.coins);
                for(int i=0;i<4;i++)upgrades.levels[i]=Mathf.Clamp(data.levels[i],0,upgrades.tool.maximumLevel);
                if(upgrades.locker)upgrades.locker.Restore(data.armoryVersion==0?null:data.armory,true);
                // An existing Gun 1 tank can exceed the reduced capacity until unloaded.
                float loadLimit=upgrades.VacuumTier==1?Mathf.Max(vacuum.Capacity,9000f*upgrades.Stat(2)):vacuum.Capacity;
                vacuum.Stored=float.IsFinite(data.tank)?Mathf.Clamp(data.tank,0,upgrades.locker?float.MaxValue:loadLimit):0;
                // Do not restore legacy pile records. New scene instances always start empty;
                // loading other progress mid-session must not erase this session's deposits.
                // Start at the outpost, but let deliveries already in transit resume their route.
                bool campStart=!loaded && MinerCamp.Active(this) && vacuum.truck;
                if(vacuum.truck)
                {
                    var parking=campStart && data.truckState==(int)OutpostTruck.Trip.Following
                        ? vacuum.truck.transform.position : data.truckPosition;
                    vacuum.truck.Restore(data.truckCargo,data.truckState,parking,data.truckLevel);
                }
                if(Tutorial)
                {
                    Tutorial.RestoreTreasures(data.treasure);
                    Tutorial.Restore(data.lesson,data.findMask);
                }
                ToolTutorialMask=data.toolTutorialMask;
                if(Tutorial && campaign)campaign.Restore(data.campaign);
                if(campStart){player.Teleport(player.spawn);return;}
                if(float.IsFinite(data.position.x)&&float.IsFinite(data.position.y)&&float.IsFinite(data.position.z)&&Mathf.Abs(data.position.x)<500&&Mathf.Abs(data.position.z)<500&&data.position.y>-5&&data.position.y<200)
                {
                    var position=data.position;
                    // A revised dune baseline must not leave a loaded player buried or falling
                    // from the old terrain height. Keep valid rooftop/excavation positions.
                    if(burial){
                        float sand=burial.SurfaceHeight(position);
                        if(position.y<sand+.7f)position.y=sand+1.4f;
                        else if(position.y>sand+4&&Physics.Raycast(position+Vector3.up*2,Vector3.down,out var support,200,vacuum.QueryMask,QueryTriggerInteraction.Ignore))
                            position.y=support.point.y+1.4f;
                    }
                    player.Teleport(position);
                }
            }catch(Exception e){Debug.LogWarning("City save could not be loaded: "+e.Message);}
        }
        void OnApplicationPause(bool paused){if(paused)Save();}
        void OnApplicationQuit()=>Save();
    }
}
