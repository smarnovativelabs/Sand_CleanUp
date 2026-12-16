using UnityEngine;
using UnityEngine.Playables;
using UnityEngine.Timeline;
namespace SandstormCleanup {
 public sealed class EdgeCue : PlayableAsset, ITimelineClipAsset {
    public enum Role { Camera, Weather, Truck, Crowd, Title, Caption, Bicycle, Train }
    public Role role;
    public float sourceStart, sourceDuration;
    public Vector3 offset;
    public Vector3 aimOffset;
    [Range(-30,30)] public float lensOffset;
    public AnimationClip motion;
    public int actor;
    [TextArea] public string text;
    public ClipCaps clipCaps => ClipCaps.None;
    public override Playable CreatePlayable(PlayableGraph graph, GameObject owner) => Playable.Create(graph);
 }
}