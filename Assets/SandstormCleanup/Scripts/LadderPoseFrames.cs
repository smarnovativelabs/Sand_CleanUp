using UnityEngine;

namespace SandstormCleanup
{
    // Editor-baked original-rig poses. Flat arrays avoid AnimationClip.SampleAnimation at runtime.
    public sealed class LadderPoseFrames : ScriptableObject
    {
        public string[] paths;
        public int frameCount;
        public Vector3[] positions;
        public Quaternion[] rotations;
    }
}
