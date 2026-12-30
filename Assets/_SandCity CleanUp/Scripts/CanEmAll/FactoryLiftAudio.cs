using UnityEngine;

namespace CanEmAll
{
    public sealed class FactoryLiftAudio : MonoBehaviour
    {
        public FactorySession session;
        public AudioClip travelLoop, doorLoop, latchClip, startClip, stopClip, arrivalClip;
        [Range(0, 1)] public float volume = .5f;
        AudioSource motor, door, motionEvents, doorEvents, chime;
        AudioSource[] sources;
        float previousDoor;
        bool wasMoving, doorWasMoving, paused;
        ShiftPhase previousPhase;
        bool SoundEnabled => SoundController.instance ? SoundController.instance.isSoundOn : PlayerPrefs.GetInt("Sound", 1) == 1;
        void Awake()
        {
            Vector3 cabin = session && session.elevator ? session.elevator.position + Vector3.up : transform.position;
            Vector3 entrance = session && session.liftDoor ? session.liftDoor.position : cabin;
            motor = Source("Lift travel audio", cabin, travelLoop);
            door = Source("Lift door audio", entrance, doorLoop);
            motionEvents = Source("Lift motion cues", cabin);
            doorEvents = Source("Lift door latch audio", entrance);
            chime = Source("Lift arrival audio", entrance);
            sources = new[] { motor, door, motionEvents, doorEvents, chime };
            if (session) { previousDoor = session.LiftDoorOpen; previousPhase = session.Phase; }
        }
        AudioSource Source(string name, Vector3 position, AudioClip loop = null)
        {
            var go = new GameObject(name); go.transform.SetParent(transform, false); go.transform.position = position;
            var source = go.AddComponent<AudioSource>(); source.playOnAwake = false;
            source.spatialBlend = 1; source.dopplerLevel = 0;
            source.minDistance = 3; source.maxDistance = 22; source.rolloffMode = AudioRolloffMode.Linear;
            source.clip = loop; source.loop = loop; source.volume = loop ? 0 : 1;
            source.priority = loop ? 150 : 100;
            return source;
        }
        void LateUpdate()
        {
            if (!session) { StopAll(); return; }
            // Upgrades intentionally stop time; don't leave a paused motor waiting to resume next shift.
            if (!SoundEnabled || session.Phase == ShiftPhase.Upgrades)
            {
                StopAll(); previousDoor = session.LiftDoorOpen; previousPhase = session.Phase; return;
            }
            if (Time.timeScale <= 0 || AudioListener.pause)
            {
                if (!paused) foreach (var source in sources) source.Pause();
                paused = true; return;
            }
            if (paused) { foreach (var source in sources) source.UnPause(); paused = false; }
            bool moving = session.LiftMoving;
            if (moving && !wasMoving) Play(motionEvents, startClip, .4f);
            if (!moving && wasMoving) Play(motionEvents, stopClip, .35f);
            Loop(motor, moving ? .3f : 0, session.Phase == ShiftPhase.Returning ? .92f : 1);
            float currentDoor = session.LiftDoorOpen;
            bool doorMoving = Mathf.Abs(currentDoor - previousDoor) > .00001f;
            Loop(door, doorMoving ? .38f : 0, currentDoor >= previousDoor ? 1 : .9f);
            if (doorWasMoving && !doorMoving && (currentDoor <= .001f || currentDoor >= .999f)) Play(doorEvents, latchClip, .4f);
            bool arriving = session.Phase == ShiftPhase.AwaitingExit && previousPhase != ShiftPhase.AwaitingExit;
            bool recalled = session.Phase == ShiftPhase.Closing && moving == false && wasMoving;
            if (arriving || recalled) Play(chime, arrivalClip, .5f);
            previousDoor = currentDoor; previousPhase = session.Phase; wasMoving = moving; doorWasMoving = doorMoving;
        }
        void Loop(AudioSource source, float target, float pitch)
        {
            if (target <= 0) { source.Stop(); source.volume = 0; return; }
            source.volume = Mathf.MoveTowards(source.volume, target * volume, Time.deltaTime);
            source.pitch = pitch;
            if (source.clip && !source.isPlaying) source.Play();
        }
        void Play(AudioSource source, AudioClip clip, float gain) { if (clip) source.PlayOneShot(clip, gain * volume); }
        void StopAll()
        {
            if (sources != null) foreach (var source in sources) { source.Stop(); if (source.loop) source.volume = 0; }
            paused = wasMoving = doorWasMoving = false;
        }
        void OnDisable() => StopAll();
    }
}
