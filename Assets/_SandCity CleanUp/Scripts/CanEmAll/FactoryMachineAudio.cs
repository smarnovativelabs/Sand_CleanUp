using UnityEngine;

namespace CanEmAll
{
    // Continuous motors and action channels are separate, so bites never interrupt the machinery.
    public sealed class FactoryMachineAudio : MonoBehaviour
    {
        public FactorySession session;
        public FactoryReceiver grinder;
        public Transform processingMachine, conveyor, outlet;
        public AudioClip motorLoop, cutterLoop, processingLoop, conveyorLoop, pipeLoop;
        public AudioClip startClip, stopClip, finalCrush, pressClip, ejectClip;
        public AudioClip[] bites;
        [Range(0, 1)] public float volume = .8f;
        [Tooltip("Continuous machinery only; crushing and other action sounds keep their existing volume.")]
        [Range(0, 1)] public float loopVolume = .45f;
        AudioSource motor, cutters, processing, belt, pipe, grindEvents, machineEvents, outletEvents;
        AudioSource[] sources;
        bool running, paused, processingActive;
        float previousProgress, nextBite;
        int biteIndex;
        bool SoundEnabled => SoundController.instance ? SoundController.instance.isSoundOn : PlayerPrefs.GetInt("Sound", 1) == 1;
        bool CanPlay => isActiveAndEnabled && session && session.MachinesRunning && SoundEnabled && Time.timeScale > 0 && !AudioListener.pause;

        void Awake()
        {
            if (session) session.machineAudio = this;
            if (grinder) grinder.machineAudio = this;
            Vector3 pit = grinder ? grinder.transform.position + Vector3.down : transform.position;
            Vector3 machine = processingMachine ? processingMachine.position : transform.position;
            motor = Source("Grinder motor audio", pit, motorLoop);
            cutters = Source("Cutter rattle audio", pit, cutterLoop);
            processing = Source("Can processing audio", machine, processingLoop);
            belt = Source("Conveyor audio", conveyor ? conveyor.position : machine, conveyorLoop);
            Vector3 pipePosition = grinder && grinder.meatPath != null && grinder.meatPath.Length > 0
                ? grinder.meatPath[grinder.meatPath.Length / 2] : machine;
            pipe = Source("Pipe flow audio", pipePosition, pipeLoop);
            grindEvents = Source("Cutter action audio", pit);
            machineEvents = Source("Machine action audio", machine);
            outletEvents = Source("Can outlet audio", outlet ? outlet.position : machine);
            sources = new[] { motor, cutters, processing, belt, pipe, grindEvents, machineEvents, outletEvents };
        }
        AudioSource Source(string name, Vector3 position, AudioClip loop = null)
        {
            var go = new GameObject(name);
            go.transform.SetParent(transform, false);
            go.transform.position = position;
            var source = go.AddComponent<AudioSource>();
            source.playOnAwake = false; source.spatialBlend = 1; source.dopplerLevel = 0;
            source.rolloffMode = AudioRolloffMode.Linear; source.minDistance = 3; source.maxDistance = 23;
            source.priority = loop ? 150 : 100;
            source.clip = loop; source.loop = loop; source.volume = loop ? 0 : 1;
            return source;
        }
        void Update()
        {
            bool nowRunning = session && session.MachinesRunning;
            bool nowPaused = Time.timeScale <= 0 || AudioListener.pause;
            if (!SoundEnabled)
            {
                StopAll(); running = nowRunning; processingActive = false;
                previousProgress = session ? session.ProcessingProgress : 0;
                return;
            }
            if (nowPaused)
            {
                if (!paused) foreach (var source in sources) source.Pause();
                paused = true;
                return;
            }
            if (paused) { foreach (var source in sources) source.UnPause(); paused = false; }
            if (nowRunning != running)
            {
                if (!nowRunning) { StopAll(); processingActive = false; }
                running = nowRunning;
            }
            if (!nowRunning) return;
            bool canning = session.HasProcessingWork;
            if (canning && !processingActive) Play(machineEvents, startClip, .65f);
            if (!canning && processingActive) machineEvents.Stop();
            processingActive = canning;
            float speed = grinder ? Mathf.InverseLerp(0, grinder.rollerGrindSpeed, grinder.RollerSpeed) : 0;
            // Cutters rotate throughout the working shift, even when the can machine is idle.
            Loop(motor, .24f + speed * .12f, .8f + speed * .25f);
            Loop(cutters, .12f + speed * .28f, .85f + speed * .25f);
            Loop(processing, canning ? .32f : 0, Mathf.Clamp(8 / session.ProcessingSeconds, .85f, 1.4f));
            Loop(belt, canning ? .12f : 0, 1);
            Loop(pipe, grinder && grinder.ChunksInTransit > 0 ? .3f : 0, 1);
            float progress = session.ProcessingProgress;
            if (progress >= .55f && previousProgress < .55f && session.HasProcessingWork) Play(machineEvents, pressClip, .7f);
            previousProgress = progress;
        }
        void Loop(AudioSource source, float target, float pitch)
        {
            if (target <= 0) { source.Stop(); source.volume = 0; return; }
            source.volume = Mathf.MoveTowards(source.volume, target * volume * loopVolume, Time.deltaTime * 1.5f);
            source.pitch = Mathf.MoveTowards(source.pitch, pitch, Time.deltaTime * 2);
            if (source.volume > .001f && source.clip && !source.isPlaying) source.Play();
            if (source.volume <= .001f && source.isPlaying) source.Stop();
        }
        void Play(AudioSource source, AudioClip clip, float gain)
        {
            if (source && clip) source.PlayOneShot(clip, gain * volume);
        }
        public void Bite()
        {
            if (!CanPlay || Time.time < nextBite || bites == null || bites.Length == 0) return;
            nextBite = Time.time + .09f; // Several ragdolls can hit together without a burst of stacked voices.
            grindEvents.pitch = Random.Range(.94f, 1.06f);
            Play(grindEvents, bites[biteIndex++ % bites.Length], .8f);
        }
        public void Crushed()
        {
            if (!CanPlay) return;
            grindEvents.pitch = 1;
            Play(grindEvents, finalCrush, .9f);
        }
        public void EjectCan()
        {
            if (!CanPlay) return;
            Play(outletEvents, ejectClip, .7f);
            previousProgress = 0;
        }
        void StopAll()
        {
            if (sources == null) return;
            foreach (var source in sources) { source.Stop(); if (source.loop) source.volume = 0; }
            paused = false;
        }
        void OnDisable() { StopAll(); running = processingActive = false; previousProgress = nextBite = 0; }
    }
}
