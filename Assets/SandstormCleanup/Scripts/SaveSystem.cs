using System;
using System.IO;
using UnityEngine;
namespace SandstormCleanup
{
    public sealed class SaveSystem : MonoBehaviour
    {
        [Serializable] public class SurfaceRecord {public string id,mask;}
        [Serializable] public class Data {public int version=1;public float coins,tank;public int[] levels;public Vector3 position;public SurfaceRecord[] surfaces;public DeepSandBurial.Snapshot burial;}
        public SandSurface[] surfaces;
        public DeepSandBurial burial;
        public UpgradeManager upgrades;
        public VacuumGun vacuum;
        public PlayerController player;
        public bool persistence=true;
        public string saveSlot="SandstormCity-v1";
        public string FilePath=>Path.Combine(Application.persistentDataPath,saveSlot+".json");
        bool loaded;
        System.Collections.IEnumerator Start(){yield return null;if(persistence)Load();loaded=true;InvokeRepeating(nameof(Save),30,30);}
        public void Save()
        {
            if(!persistence||!loaded)return;
            try{
                var data=new Data{coins=upgrades.Coins,tank=vacuum.Stored,levels=upgrades.levels,position=player.player.transform.position,surfaces=new SurfaceRecord[surfaces.Length]};
                for(int i=0;i<surfaces.Length;i++)data.surfaces[i]=new SurfaceRecord{id=surfaces[i].id,mask=surfaces[i].Capture()};
                if(burial)data.burial=burial.Capture();
                string path=FilePath;File.WriteAllText(path+".tmp",JsonUtility.ToJson(data));
                if(File.Exists(path))File.Replace(path+".tmp",path,path+".bak");else File.Move(path+".tmp",path);
            }catch(Exception e){Debug.LogWarning("City save failed: "+e.Message);}
        }
        public void Load()
        {
            if(!File.Exists(FilePath))return;
            try{
                var data=JsonUtility.FromJson<Data>(File.ReadAllText(FilePath));
                if(data==null||data.version!=1||data.levels==null||data.levels.Length!=4)return;
                if(burial&&data.burial!=null)burial.Restore(data.burial);
                if(data.surfaces!=null)foreach(var record in data.surfaces)foreach(var surface in surfaces)if(surface.id==record.id){surface.Restore(record.mask);break;}
                upgrades.Coins=Mathf.Max(0,data.coins);
                for(int i=0;i<4;i++)upgrades.levels[i]=Mathf.Clamp(data.levels[i],0,upgrades.tool.maximumLevel);
                vacuum.Stored=Mathf.Clamp(data.tank,0,vacuum.Capacity);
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
