using UnityEngine;

namespace CanEmAll
{
    // Follows the delivery animation rather than a separate timer, including early shift departure.
    public sealed class FactoryTruckAudio : MonoBehaviour
    {
        public FactorySession session;
        public AudioClip engineLoop, gateLoop, latchClip, reverseLoop, brakeClip, ignitionClip;
        public AudioClip hornClip;
        [Range(0, 1)] public float hornVolume = .5f;
        public int ArrivalHornCount { get; private set; }
        [Range(0, 1)] public float volume = .55f;
        AudioSource engine, reverse, gate, cargo, truckEvents, gateEvents, cargoEvents, horn;
        AudioSource[] sources;
        float previousGate, previousCargo;
        Vector3 previousPosition;
        DeliveryPhase previousState;
        bool paused, engineActive, gateMoving, cargoMoving;
        bool SoundEnabled => SoundController.instance ? SoundController.instance.isSoundOn : PlayerPrefs.GetInt("Sound", 1) == 1;
        void Awake()
        {
            engine = Source("Truck engine audio", engineLoop);
            reverse = Source("Truck reverse audio", reverseLoop);
            gate = Source("Delivery gate motor audio", gateLoop);
            cargo = Source("Truck shutter motor audio", gateLoop);
            truckEvents = Source("Truck action audio");
            gateEvents = Source("Delivery gate latch audio");
            cargoEvents = Source("Truck shutter latch audio");
            horn = Source("Truck arrival horn audio");
            horn.maxDistance = 45;
            sources = new[] { engine, reverse, gate, cargo, truckEvents, gateEvents, cargoEvents, horn };
            if (session)
            {
                previousGate = session.DeliveryDoorOpen; previousCargo = session.CargoDoorOpen;
                previousState = session.DeliveryState;
                previousPosition = session.truck ? session.truck.position : transform.position;
                gate.transform.position = gateEvents.transform.position = session.truckDoor ? session.truckDoor.position : transform.position;
            }
        }
        AudioSource Source(string name, AudioClip loop = null)
        {
            var go = new GameObject(name); go.transform.SetParent(transform, false);
            var source = go.AddComponent<AudioSource>();
            source.playOnAwake = false; source.loop = loop; source.clip = loop;
            source.spatialBlend = 1; source.dopplerLevel = 0;
            source.rolloffMode = AudioRolloffMode.Linear; source.minDistance = 3; source.maxDistance = 30;
            source.volume = loop ? 0 : 1; source.priority = loop ? 155 : 110;
            return source;
        }
        void LateUpdate()
        {
            if (!session || !session.truck) { StopAll(); return; }
            var state = session.DeliveryState;
            var position = session.truck.position;
            engine.transform.position = reverse.transform.position = truckEvents.transform.position = position;
            horn.transform.position = position;
            cargo.transform.position = cargoEvents.transform.position = session.cargoShutter ? session.cargoShutter.position : position;
            if (!SoundEnabled)
            {
                StopAll(); SyncState(position, state); return;
            }
            if (Time.timeScale <= 0 || AudioListener.pause)
            {
                if (!paused) foreach (var source in sources) source.Pause();
                paused = true; return;
            }
            if (paused) { foreach (var source in sources) source.UnPause(); paused = false; }
            bool active = state != DeliveryPhase.Idle && state != DeliveryPhase.ClosingDoor;
            bool moving = state == DeliveryPhase.ReversingIn || state == DeliveryPhase.DrivingOut;
            if (state == DeliveryPhase.ReversingIn && previousState == DeliveryPhase.OpeningDoor && hornClip)
            {
                Play(horn, hornClip, hornVolume);
                ArrivalHornCount++;
            }
            if (active && !engineActive) Play(truckEvents, ignitionClip, .4f);
            if (state == DeliveryPhase.Unloading && previousState == DeliveryPhase.ReversingIn) Play(truckEvents, brakeClip, .4f);
            engineActive = active;
            float speed = Vector3.Distance(position, previousPosition) / Mathf.Max(.001f, Time.deltaTime);
            Loop(engine, active ? (moving ? .32f : .2f) : 0, moving ? Mathf.Lerp(.85f,1.25f,Mathf.Clamp01(speed/10)) : .75f);
            Loop(reverse, state == DeliveryPhase.ReversingIn ? .16f : 0, 1);
            Door(gate, gateEvents, session.DeliveryDoorOpen, previousGate, ref gateMoving, .4f);
            Door(cargo, cargoEvents, session.CargoDoorOpen, previousCargo, ref cargoMoving, .28f);
            SyncState(position, state);
        }
        void Door(AudioSource motor, AudioSource events, float current, float previous, ref bool wasMoving, float gain)
        {
            bool moving = Mathf.Abs(current - previous) > .00001f;
            Loop(motor, moving ? gain : 0, current >= previous ? 1 : .88f);
            if (wasMoving && !moving && (current <= .001f || current >= .999f)) Play(events, latchClip, gain);
            wasMoving = moving;
        }
        void SyncState(Vector3 position, DeliveryPhase state)
        {
            previousPosition = position; previousState = state;
            previousGate = session.DeliveryDoorOpen; previousCargo = session.CargoDoorOpen;
        }
        void Loop(AudioSource source, float target, float pitch)
        {
            if (target <= 0) { source.Stop(); source.volume = 0; return; }
            source.volume = Mathf.MoveTowards(source.volume, target*volume, Time.deltaTime);
            source.pitch = Mathf.MoveTowards(source.pitch, pitch, Time.deltaTime*2);
            if (source.clip && !source.isPlaying) source.Play();
        }
        void Play(AudioSource source, AudioClip clip, float gain) { if (clip) source.PlayOneShot(clip, gain*volume); }
        void StopAll()
        {
            if (sources != null) foreach (var source in sources) { source.Stop(); if (source.loop) source.volume = 0; }
            paused = engineActive = gateMoving = cargoMoving = false;
        }
        void OnDisable() => StopAll();
    }
}
