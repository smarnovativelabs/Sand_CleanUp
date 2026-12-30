using UnityEngine;
namespace CanEmAll
{
    // Contact foley is separate from the hand's drop/throw cue.
    public sealed class FactoryItemImpactAudio : MonoBehaviour
    {
        FactoryItem item;
        AudioSource source;
        AudioClip clip;
        float nextContact;
        static float nextGlobalContact;
        public int ImpactCount { get; private set; }
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatic() => nextGlobalContact = 0;
        void Awake()
        {
            item = GetComponent<FactoryItem>();
            clip = Resources.Load<AudioClip>("FactoryAudio/" + (item.kind == FactoryItemKind.Can ? "Can Impact" : "Crate Impact"));
            source = gameObject.AddComponent<AudioSource>(); source.playOnAwake = false;
            source.spatialBlend = 1; source.dopplerLevel = 0; source.minDistance = 1.5f; source.maxDistance = 14;
            source.rolloffMode = AudioRolloffMode.Linear; source.priority = 180;
        }
        void OnEnable() => nextContact = Time.time + .1f;
        void OnCollisionEnter(Collision collision)
        {
            if (!FactoryAudioState.GameplayOn || !clip || item.Consumed || item.isPlayerPicked || !item.Body || item.Body.isKinematic) return;
            float speed = collision.relativeVelocity.magnitude;
            if (speed < .65f || Time.time < nextContact || Time.time < nextGlobalContact) return;
            nextContact = Time.time + .18f; nextGlobalContact = Time.time + .035f;
            source.pitch = Random.Range(.93f, 1.07f);
            source.PlayOneShot(clip, Mathf.Lerp(.08f, .25f, Mathf.InverseLerp(.65f, 5, speed))); ImpactCount++;
        }
        void Update() { if (!FactoryAudioState.GameplayOn) source.Stop(); }
        void OnDisable() { if (source) source.Stop(); }
    }
}
