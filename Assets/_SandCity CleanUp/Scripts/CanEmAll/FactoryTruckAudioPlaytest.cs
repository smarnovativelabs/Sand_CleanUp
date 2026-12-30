#if UNITY_EDITOR
using System;
using System.Collections;
using System.IO;
using System.Linq;
using UnityEngine;

namespace CanEmAll.Editor
{
    public sealed class FactoryTruckAudioPlaytest : MonoBehaviour
    {
        const string Report = "Temp/TruckAudioPlaytest.txt";
        FactorySession session;
        FactoryTruckAudio rig;
        bool originalSound;
        bool opening, closing, reverse, idle, driving, cargo, latch, controls, mixed;
        IEnumerator Observe()
        {
            while (true)
            {
                yield return new WaitForEndOfFrame();
                opening |= session.DeliveryState == DeliveryPhase.OpeningDoor && Source("Delivery gate motor audio").isPlaying;
                latch |= Source("Delivery gate latch audio").isPlaying;
            }
        }
        AudioSource Source(string name) => rig.GetComponentsInChildren<AudioSource>().First(s => s.name == name);
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Launch()
        {
            if (!File.Exists("Temp/RunTruckAudioPlaytest.flag")) return;
            var session = FindFirstObjectByType<FactorySession>();
            if (!session) return;
            File.Delete("Temp/RunTruckAudioPlaytest.flag");
            session.PersistProgress = false;
            var test = new GameObject("Truck sound verification").AddComponent<FactoryTruckAudioPlaytest>();
            test.session = session;
            File.WriteAllText(Report, "");
            test.StartCoroutine(test.Guard());
        }
        void Check(bool ok, string message)
        {
            File.AppendAllText(Report, (ok ? "PASS: " : "FAIL: ") + message + "\n");
            if (!ok) throw new Exception(message);
        }
        IEnumerator Guard()
        {
            var routine = Run();
            while (true)
            {
                bool more;
                try { more = routine.MoveNext(); }
                catch (Exception e) { File.AppendAllText(Report, e.ToString()); break; }
                if (!more) break;
                yield return routine.Current;
            }
            Time.timeScale = 1;
            if (SoundController.instance) SoundController.instance.isSoundOn = originalSound;
        }
        IEnumerator Run()
        {
            yield return new WaitForSecondsRealtime(1);
            if (!SoundController.instance) new GameObject("Test sound settings").AddComponent<SoundController>();
            originalSound = SoundController.instance.isSoundOn;
            SoundController.instance.isSoundOn = true;
            rig = FindFirstObjectByType<FactoryTruckAudio>();
            foreach (var clip in new[] { rig.engineLoop, rig.gateLoop, rig.latchClip, rig.reverseLoop, rig.brakeClip, rig.ignitionClip, rig.hornClip })
            {
                Check(clip && clip.loadState == AudioDataLoadState.Loaded, "Loaded " + (clip ? clip.name : "missing"));
                var samples = new float[clip.samples * clip.channels]; clip.GetData(samples, 0);
                Check(samples.Any(v => Mathf.Abs(v) > .01f) && samples.All(v => Mathf.Abs(v) < 1), "Audible unclipped " + clip.name);
            }
            Check(rig.GetComponentsInChildren<AudioSource>().All(s => !s.isPlaying && s.spatialBlend == 1), "Parked truck silent with spatial sources");
            var intro = FindFirstObjectByType<FactoryIntroduction>(); if (intro) intro.enabled = false;
            session.shiftSeconds = 180; session.truckTravelSeconds = 4; session.waveInterval = 60;
            StartCoroutine(Observe());
            if (session.Phase == ShiftPhase.Upgrades) session.NextShiftButton();
            Time.timeScale = 1;
            yield return new WaitForSeconds(6);
            session.player.GetComponent<Rigidbody>().position = session.elevator.position + Vector3.forward * 4;
            float deadline = Time.time + 30;
            while (Time.time < deadline)
            {
                yield return new WaitForEndOfFrame();
                var state = session.DeliveryState;
                opening |= state == DeliveryPhase.OpeningDoor && Source("Delivery gate motor audio").isPlaying;
                closing |= state == DeliveryPhase.ClosingDoor && Source("Delivery gate motor audio").isPlaying;
                reverse |= state == DeliveryPhase.ReversingIn && Source("Truck reverse audio").isPlaying;
                idle |= state == DeliveryPhase.Unloading && Source("Truck engine audio").isPlaying && !Source("Truck reverse audio").isPlaying;
                driving |= state == DeliveryPhase.DrivingOut && Source("Truck engine audio").isPlaying;
                cargo |= Source("Truck shutter motor audio").isPlaying;
                latch |= Source("Delivery gate latch audio").isPlaying;
                mixed |= Source("Truck engine audio").isPlaying && session.machineAudio.GetComponentsInChildren<AudioSource>().Any(s => s.name == "Cutter rattle audio" && s.isPlaying);
                if (state == DeliveryPhase.ReversingIn && !controls)
                {
                    Check(rig.ArrivalHornCount == 1 && Source("Truck arrival horn audio").isPlaying, "Arrival plays horn once as truck reverses in");
                    Check(Vector3.Distance(Source("Truck arrival horn audio").transform.position, session.truck.position) < .01f, "Horn follows truck position");
                    Check(Vector3.Distance(Source("Truck engine audio").transform.position, session.truck.position) < .01f, "Engine source follows moving truck");
                    Time.timeScale = 0; yield return new WaitForSecondsRealtime(.2f);
                    Check(rig.GetComponentsInChildren<AudioSource>().All(s => !s.isPlaying), "Pause silences truck and gate");
                    Time.timeScale = 1; yield return new WaitForSeconds(.2f);
                    Check(Source("Truck engine audio").isPlaying, "Resume restores engine");
                    SoundController.instance.isSoundOn = false; yield return new WaitForSeconds(.1f);
                    Check(rig.GetComponentsInChildren<AudioSource>().All(s => !s.isPlaying), "Game sound-off silences every truck channel");
                    SoundController.instance.isSoundOn = true; yield return new WaitForSeconds(.1f);
                    Check(Source("Truck engine audio").isPlaying, "Game sound-on restores truck"); controls = true;
                }
                if (driving && state == DeliveryPhase.Idle) break;
            }
            Check(opening && closing && latch, "Delivery gate opening=" + opening + ", closing=" + closing + ", end latches=" + latch);
            Check(reverse && idle && driving && cargo, "Truck reverses, idles, departs and operates cargo shutter with sound");
            Check(controls && mixed, "Truck audio shares game controls and mixes with existing cutter audio");
            Check(rig.ArrivalHornCount == 1, "Horn does not repeat on resume, unmute, unloading or departure");
            yield return new WaitForSeconds(.6f);
            Check(rig.GetComponentsInChildren<AudioSource>().All(s => !s.isPlaying), "Truck and gate are silent after delivery finishes");
            Check(true, "Truck audio verification complete");
        }
    }
}
#endif
