using UnityEngine;
using UnityEngine.Timeline;
using System.Collections.Generic;
namespace SandstormCleanup {
 public sealed class EdgeSequence:ScriptableObject {
    public TimelineAsset timeline;
    public GameObject[] actors;
    public Texture2D[] textures;
    public Material lit,unlit,dust,bicycle;
    public Sprite skipFrame,pauseFrame,pauseIcon;
    public Texture2D Texture(string key){
        foreach(var tex in textures)if(tex.name.Trim()==key)return tex;
        throw new System.InvalidOperationException("Opening texture missing "+key);
    }
 }
 internal sealed class EdgeSchedule {
    readonly List<TimelineClip> clips=new List<TimelineClip>();
    public readonly EdgeCue[] cast=new EdgeCue[10];
    public readonly float[] motionTime=new float[10];
    public EdgeCue shot;
    public string title,caption;
    public float titleAlpha,cameraTime,truckTime,weatherTime,trainTime,bikeTime;
    public Vector3 truckOffset;
    public EdgeSchedule(TimelineAsset asset){
        foreach(var track in asset.GetOutputTracks())
            if(track is EdgeCueTrack && !track.mutedInHierarchy) clips.AddRange(track.GetClips());
    }
    public void Read(double now){
        System.Array.Clear(cast,0,cast.Length);
        shot=null; title=caption=""; truckTime=0;truckOffset=Vector3.zero;
        cameraTime=weatherTime=trainTime=bikeTime=0;
        foreach(var entry in clips){
            if(now<entry.start || now>=entry.end)continue;
            var cue=(EdgeCue)entry.asset;
            float elapsed=(float)((now-entry.start)/entry.duration)*cue.sourceDuration;
            float t=cue.sourceStart+Mathf.Min(elapsed,cue.sourceDuration-.0001f);
            switch(cue.role){
                case EdgeCue.Role.Camera: cameraTime=t;shot=cue;break;
                case EdgeCue.Role.Weather: weatherTime=t;break;
                case EdgeCue.Role.Truck: truckTime=t;truckOffset=cue.offset;break;
                case EdgeCue.Role.Bicycle: bikeTime=t;break;
                case EdgeCue.Role.Train: trainTime=t;break;
                case EdgeCue.Role.Title:
                    title=cue.text;
                    titleAlpha=Mathf.SmoothStep(0,1,(float)(System.Math.Min(now-entry.start,entry.end-now)/.30));
                    break;
                case EdgeCue.Role.Caption:caption=cue.text;break;
                case EdgeCue.Role.Crowd:cast[cue.actor]=cue;motionTime[cue.actor]=elapsed;break;
            }
        }
    }
 }
}
