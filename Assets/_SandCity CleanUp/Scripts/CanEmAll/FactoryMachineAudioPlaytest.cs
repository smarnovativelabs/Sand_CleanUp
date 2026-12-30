#if UNITY_EDITOR
using System;
using System.Collections;
using System.IO;
using System.Linq;
using UnityEngine;

namespace CanEmAll.Editor
{
    public sealed class FactoryMachineAudioPlaytest : MonoBehaviour
    {
        const string Report = "Temp/MachineAudioPlaytest.txt";
        FactorySession session;
        FactoryMachineAudio audioRig;
        bool originalSound;
        AudioSource Source(string name) => audioRig.GetComponentsInChildren<AudioSource>().First(s => s.name == name);
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Launch()
        {
            if (!File.Exists("Temp/RunMachineAudioPlaytest.flag")) return;
            File.Delete("Temp/RunMachineAudioPlaytest.flag");
            var s = FindFirstObjectByType<FactorySession>();
            if (!s) return;
            s.PersistProgress = false;
            var t = new GameObject("Machine audio verification").AddComponent<FactoryMachineAudioPlaytest>();
            t.session = s;
            File.WriteAllText(Report, "");
            t.StartCoroutine(t.Guard());
        }
        void Check(bool ok, string message)
        {
            File.AppendAllText(Report, (ok ? "PASS: " : "FAIL: ") + message + "\n");
            if (!ok) throw new Exception(message);
        }
        IEnumerator Guard()
        {
            var run = Run();
            while (true)
            {
                bool more;
                try { more = run.MoveNext(); }
                catch (Exception e) { File.AppendAllText(Report, e.ToString()); break; }
                if (!more) break;
                yield return run.Current;
            }
            Time.timeScale = 1;
            if (SoundController.instance) SoundController.instance.isSoundOn = originalSound;
        }
        IEnumerator Run()
        {
            yield return new WaitForSecondsRealtime(1);
            audioRig = session.machineAudio;
            // Opening the gameplay scene directly skips the main menu's persistent sound controller.
            if (!SoundController.instance) new GameObject("Test sound settings").AddComponent<SoundController>();
            originalSound = SoundController.instance.isSoundOn;
            SoundController.instance.isSoundOn = true;
            var intro = FindFirstObjectByType<FactoryIntroduction>();
            if (intro) intro.enabled = false;
            var clips = new[] { audioRig.motorLoop, audioRig.cutterLoop, audioRig.processingLoop, audioRig.conveyorLoop,
                audioRig.pipeLoop, audioRig.startClip, audioRig.stopClip, audioRig.finalCrush, audioRig.pressClip, audioRig.ejectClip }.Concat(audioRig.bites);
            foreach (var clip in clips)
            {
                Check(clip && clip.loadState == AudioDataLoadState.Loaded, "Loaded " + (clip ? clip.name : "missing clip"));
                var samples = new float[clip.samples * clip.channels];
                clip.GetData(samples, 0);
                Check(samples.Any(x => Mathf.Abs(x) > .01f) && samples.All(x => Mathf.Abs(x) < 1), clip.name + " has non-silent, unclipped samples");
            }
            Check(audioRig.GetComponentsInChildren<AudioSource>().All(s => s.spatialBlend == 1 && !s.playOnAwake), "All machine audio spatial and action controlled");
            session.shiftSeconds = 180;
            if (session.Phase == ShiftPhase.Upgrades) session.NextShiftButton();
            Time.timeScale = 1;
            yield return new WaitForSeconds(6);
            session.player.GetComponent<Rigidbody>().position = session.elevator.position + Vector3.forward * 4;
            yield return new WaitForSeconds(1);
            Check(Source("Grinder motor audio").isPlaying && Source("Cutter rattle audio").isPlaying && !Source("Conveyor audio").isPlaying && !Source("Machine action audio").isPlaying, "Cutters keep running while idle can machine stays quiet");
            Check(!Source("Can processing audio").isPlaying && !Source("Pipe flow audio").isPlaying, "Empty pipe and processor are quiet");
            FactoryBlood.ClearAll();
            FactoryBlood.Splat(new Vector3(-6.14f, -2.5f, 10.38f), Vector3.forward, 1, 0, false);
            var blood = FindFirstObjectByType<FactoryBlood>();
            var pitStain = blood.GetComponentsInChildren<MeshRenderer>().First(r => r.enabled);
            FactoryBlood.Splat(new Vector3(-3, .2f, 18), Vector3.forward, 1, 0, false);
            var floorStain = blood.GetComponentsInChildren<MeshRenderer>().First(r => r.enabled && r != pitStain);
            var item = Instantiate(session.creaturePrefabs[0], new Vector3(-3, .2f, 18), Quaternion.identity);
            var creature = item.GetComponent<FactoryCreature>();
            creature.Spawn(session, 0); creature.Hit(999, Vector3.forward);
            yield return new WaitForFixedUpdate();
            item.transform.position = new Vector3(-6.14f, -.5f, 11.4f); item.Body.position = item.transform.position;
            item.Body.linearVelocity = Vector3.down; Physics.SyncTransforms();
            bool biteHeard = false, grinderHeard = false;
            float deadline = Time.time + 8;
            while (!item.Consumed && Time.time < deadline)
            {
                biteHeard |= Source("Cutter action audio").isPlaying;
                grinderHeard |= Source("Grinder motor audio").isPlaying && Source("Cutter rattle audio").isPlaying;
                yield return null;
            }
            Check(item.Consumed && grinderHeard && biteHeard && Source("Cutter action audio").isPlaying, "Grinder loops and crushing sounds play during actual grinding");
            yield return new WaitForSeconds(.15f);
            Check(Source("Pipe flow audio").isPlaying, "Meat transit drives pipe flow audio");
            Check(Source("Grinder motor audio").isPlaying && Source("Cutter rattle audio").isPlaying, "Cutters keep sounding after grinding finishes");
            yield return new WaitForSeconds(.5f);
            var fadeBlock = new MaterialPropertyBlock();
            pitStain.GetPropertyBlock(fadeBlock);
            float alpha = fadeBlock.GetColor("_Color").a;
            Check(pitStain.enabled && alpha > 0 && alpha < 1, "Pit stain fades gradually after crushing");
            yield return new WaitForSeconds(audioRig.grinder.bloodFadeSeconds);
            Check(!pitStain.enabled && floorStain.enabled, "Crushed pit stain disappears while unrelated floor stain remains");
            bool processingHeard = false, pressHeard = false, ejectHeard = false;
            deadline = Time.time + 18;
            while (!ejectHeard && Time.time < deadline)
            {
                processingHeard |= Source("Can processing audio").isPlaying;
                pressHeard |= Source("Machine action audio").isPlaying;
                ejectHeard |= Source("Can outlet audio").isPlaying;
                yield return null;
            }
            Check(processingHeard && pressHeard && ejectHeard, "Actual can cycle plays processing, press and output sounds");
            Time.timeScale = 0;
            yield return new WaitForSecondsRealtime(.2f);
            Check(audioRig.GetComponentsInChildren<AudioSource>().All(s => !s.isPlaying), "Pause silences every machine channel");
            Time.timeScale = 1;
            yield return new WaitForSeconds(.2f);
            Check(Source("Can processing audio").isPlaying == session.HasProcessingWork && Source("Grinder motor audio").isPlaying, "Resume follows processing work and keeps rotating cutters audible");
            SoundController.instance.isSoundOn = false;
            yield return null; yield return null;
            audioRig.Bite(); audioRig.Crushed(); audioRig.EjectCan();
            Check(audioRig.GetComponentsInChildren<AudioSource>().All(s => !s.isPlaying), "Sound-off stops loops and blocks actions");
            SoundController.instance.isSoundOn = true;
            yield return new WaitForSeconds(.2f);
            Check(Source("Can processing audio").isPlaying == session.HasProcessingWork && Source("Grinder motor audio").isPlaying, "Sound-on follows processing work and keeps cutters audible");
            session.EndShiftFromPit();
            yield return null; yield return null;
            Check(audioRig.GetComponentsInChildren<AudioSource>().Where(s => s.loop).All(s => !s.isPlaying), "Shift end stops all machine loops");
            Check(!Source("Machine action audio").isPlaying, "Shift end leaves idle machine silent");
            yield return new WaitForSecondsRealtime(1.2f);
            Check(audioRig.GetComponentsInChildren<AudioSource>().All(s => !s.isPlaying), "No lingering sounds after rundown");
            Check(true, "Machine audio verification complete");
        }
    }
}
#endif
