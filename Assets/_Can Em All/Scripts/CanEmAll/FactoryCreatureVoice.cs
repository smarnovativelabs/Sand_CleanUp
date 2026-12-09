using UnityEngine;

namespace CanEmAll
{
    [CreateAssetMenu(menuName = "Can Em All/Creature Voice")]
    public sealed class FactoryCreatureVoice : ScriptableObject
    {
        public AudioClip[] idle, run, hit, steps;
        public AudioClip jump, land, knockout;
        [Range(0, 1)] public float voiceVolume = .42f;
        [Range(0, 1)] public float stepVolume = .12f;
        [Range(0, 1)] public float landingVolume = .22f;
    }
}
