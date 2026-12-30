using UnityEngine;
using UnityEngine.AI;

namespace CanEmAll
{
    [DefaultExecutionOrder(150)]
    public sealed class FactoryCreatureAudio : MonoBehaviour
    {
        public FactoryCreatureVoice profile;
        FactoryCreature creature;
        NavMeshAgent agent;
        Animator animator;
        AudioSource voice, movement;
        readonly Transform[] feet = new Transform[2];
        readonly float[] footHeight = new float[2], footDelta = new float[2];
        bool trackingFeet;
        float nextVoice, nextStep;
        int lastIdle = -1, lastRun = -1, lastHit = -1, lastStep = -1;
        static float nextAmbient;
        public int HitSounds { get; private set; }
        public int LastHitVariant => lastHit;
        public int StepSounds { get; private set; }
        public int IdleSounds { get; private set; }
        public int RunSounds { get; private set; }
        public int JumpSounds { get; private set; }
        public int LandingSounds { get; private set; }
        public int KnockoutSounds { get; private set; }
        bool SoundEnabled => SoundController.instance ? SoundController.instance.isSoundOn : PlayerPrefs.GetInt("Sound", 1) == 1;
        bool CanPlay => profile && isActiveAndEnabled && SoundEnabled && Time.timeScale > 0 && !AudioListener.pause;
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatic() => nextAmbient = 0;
        void Awake()
        {
            creature = GetComponent<FactoryCreature>(); agent = GetComponent<NavMeshAgent>();
            animator = GetComponentInChildren<Animator>();
            voice = Source("Creature voice", 100); movement = Source("Creature movement", 190);
            foreach (var bone in GetComponentsInChildren<Transform>())
            {
                if (bone.name == "Foot.L") feet[0] = bone;
                if (bone.name == "Foot.R") feet[1] = bone;
            }
        }
        AudioSource Source(string label, int priority)
        {
            var go = new GameObject(label); go.transform.SetParent(transform, false);
            go.transform.localPosition = Vector3.up * .4f;
            var s = go.AddComponent<AudioSource>(); s.playOnAwake = false;
            s.spatialBlend = 1; s.dopplerLevel = 0; s.minDistance = 1.8f; s.maxDistance = 18;
            s.rolloffMode = AudioRolloffMode.Linear; s.priority = priority; return s;
        }
        public void ResetForSpawn()
        {
            Stop(); trackingFeet = false; nextStep = 0;
            nextVoice = Time.time + Random.Range(2f, 6f);
            lastIdle = lastRun = lastHit = lastStep = -1;
        }
        static AudioClip Choose(AudioClip[] clips, ref int last)
        {
            if (clips == null || clips.Length == 0) return null;
            int pick = Random.Range(0, clips.Length - (last >= 0 && clips.Length > 1 ? 1 : 0));
            if (clips.Length > 1 && last >= 0 && pick >= last) pick++;
            last = pick; return clips[pick];
        }
        bool Play(AudioSource s, AudioClip clip, float gain)
        {
            if (!CanPlay || !clip) return false;
            s.clip = clip; s.volume = gain; s.pitch = Random.Range(.985f, 1.015f); s.Play(); return true;
        }
        public void ReactToHit(bool knockedOut)
        {
            if (!CanPlay) return;
            nextVoice = Time.time + Random.Range(1.2f, 2f);
            movement.Stop(); trackingFeet = false;
            if (knockedOut) { if (Play(voice, profile.knockout, profile.voiceVolume)) KnockoutSounds++; }
            else if (Play(voice, Choose(profile.hit, ref lastHit), profile.voiceVolume)) HitSounds++;
        }
        public void Jump()
        {
            if (CanPlay && Play(voice, profile.jump, profile.voiceVolume * .75f)) JumpSounds++;
            nextVoice = Time.time + Random.Range(2f, 5f);
        }
        public void Land()
        {
            if (CanPlay && Play(movement, profile.land, profile.landingVolume)) LandingSounds++;
            nextStep = Time.time + .25f; trackingFeet = false;
        }
        void LateUpdate()
        {
            if (!CanPlay)
            {
                Stop(); trackingFeet = false; nextVoice = Time.time + Random.Range(2f, 5f); return;
            }
            if (!creature || creature.Health <= 0 || creature.Delivering || creature.Staggered)
            {
                trackingFeet = false; return;
            }
            var player = creature.session ? creature.session.player : null;
            if (!player || (player.transform.position - transform.position).sqrMagnitude > 18 * 18)
            { trackingFeet = false; return; }
            bool moving = agent && agent.enabled && agent.isOnNavMesh && agent.velocity.sqrMagnitude > .0025f;
            if (moving && animator && animator.enabled && animator.speed > .05f) TrackFeet();
            else trackingFeet = false;
            if (Time.time < nextVoice || Time.time < nextAmbient || voice.isPlaying) return;
            // A frightened creature can briefly stop at a path corner; keep its anxious voice.
            bool running = creature.Fleeing;
            var clip = running ? Choose(profile.run, ref lastRun) : Choose(profile.idle, ref lastIdle);
            if (Play(voice, clip, profile.voiceVolume * (running ? .55f : .32f)))
            {
                if (running) RunSounds++; else IdleSounds++;
                nextAmbient = Time.time + .5f; // Spread chatter across the herd.
            }
            nextVoice = Time.time + (running ? Random.Range(1.6f, 2.6f) : Random.Range(4.5f, 9f));
        }
        void TrackFeet()
        {
            // Detect the low point of each animated foot, so walk/run playback speed and blends stay in sync.
            for (int i = 0; i < feet.Length; i++)
            {
                if (!feet[i]) continue;
                float height = transform.InverseTransformPoint(feet[i].position).y;
                float delta = height - footHeight[i];
                if (trackingFeet && footDelta[i] < -.0001f && delta >= -.0001f && Time.time >= nextStep)
                {
                    if (Play(movement, Choose(profile.steps, ref lastStep), profile.stepVolume * (creature.Fleeing ? 1 : .65f))) StepSounds++;
                    nextStep = Time.time + .12f;
                }
                footHeight[i] = height; footDelta[i] = delta;
            }
            trackingFeet = true;
        }
        void Stop() { if (voice) voice.Stop(); if (movement) movement.Stop(); }
        void OnDisable() { Stop(); trackingFeet = false; }
    }
}
