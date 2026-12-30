#if UNITY_EDITOR
using System;
using System.Collections;
using System.IO;
using System.Linq;
using UnityEngine;

namespace CanEmAll.Editor
{
    public sealed class FactoryLiftAudioPlaytest : MonoBehaviour
    {
        const string Report = "Temp/LiftAudioPlaytest.txt";
        FactorySession session;
        FactoryLiftAudio rig;
        bool originalSound;
        AudioSource Source(string name) => rig.GetComponentsInChildren<AudioSource>().First(s => s.name == name);
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Launch()
        {
            if (!File.Exists("Temp/RunLiftAudioPlaytest.flag")) return;
            var s = FindFirstObjectByType<FactorySession>(); if (!s) return;
            File.Delete("Temp/RunLiftAudioPlaytest.flag"); s.PersistProgress = false;
            var t = new GameObject("Lift sound verification").AddComponent<FactoryLiftAudioPlaytest>(); t.session = s;
            File.WriteAllText(Report, ""); t.StartCoroutine(t.Guard());
        }
        void Check(bool ok, string text)
        {
            File.AppendAllText(Report, (ok ? "PASS: " : "FAIL: ") + text + "\n");
            if (!ok) throw new Exception(text);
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
            if (SoundController.instance) SoundController.instance.isSoundOn = originalSound;
        }
        IEnumerator Run()
        {
            yield return new WaitForSecondsRealtime(1);
            if (!SoundController.instance) new GameObject("Test sound settings").AddComponent<SoundController>();
            originalSound = SoundController.instance.isSoundOn; SoundController.instance.isSoundOn = true;
            rig = FindFirstObjectByType<FactoryLiftAudio>();
            var uiAudio = FindFirstObjectByType<FactoryUIAudio>();
            int shiftSounds = uiAudio.ShiftEndSounds;
            var intro = FindFirstObjectByType<FactoryIntroduction>(); if (intro) intro.enabled = false;
            foreach (var clip in new[] { rig.travelLoop, rig.doorLoop, rig.latchClip, rig.startClip, rig.stopClip, rig.arrivalClip })
            {
                Check(clip && clip.loadState == AudioDataLoadState.Loaded, "Loaded " + (clip ? clip.name : "missing"));
                var samples = new float[clip.samples*clip.channels]; clip.GetData(samples,0);
                Check(samples.Any(x => Mathf.Abs(x) > .01f) && samples.All(x => Mathf.Abs(x) < 1), "Non-silent unclipped " + clip.name);
            }
            Check(rig.GetComponentsInChildren<AudioSource>().All(s => !s.isPlaying && s.spatialBlend == 1), "Lift quiet in upgrades, all sources spatial");
            session.liftTravelSeconds = 3; session.liftArrivalSeconds = 2; session.shiftSeconds = 3;
            session.NextShiftButton(); yield return new WaitForSeconds(.2f);
            Check(Source("Lift travel audio").isPlaying && Source("Lift motion cues").isPlaying, "Departure starts motor and start cue");
            Time.timeScale = 0; yield return new WaitForSecondsRealtime(.15f);
            Check(rig.GetComponentsInChildren<AudioSource>().All(s => !s.isPlaying), "Pause silences lift");
            Time.timeScale = 1; yield return new WaitForSeconds(.15f);
            Check(Source("Lift travel audio").isPlaying, "Resume restores travel");
            SoundController.instance.isSoundOn = false; yield return new WaitForSeconds(.1f);
            Check(rig.GetComponentsInChildren<AudioSource>().All(s => !s.isPlaying), "Game sound-off silences lift");
            SoundController.instance.isSoundOn = true; yield return new WaitForSeconds(.1f);
            Check(Source("Lift travel audio").isPlaying, "Game sound-on restores lift");
            float deadline = Time.time + 7; bool chime = false, opening = false;
            while (Time.time < deadline && session.LiftDoorOpen < .999f)
            {
                yield return new WaitForEndOfFrame();
                chime |= Source("Lift arrival audio").isPlaying;
                opening |= Source("Lift door audio").isPlaying;
            }
            Check(session.Phase == ShiftPhase.AwaitingExit && chime && opening && !Source("Lift travel audio").isPlaying, "Arrival stops travel, chimes and opens door");
            yield return new WaitForSeconds(.08f);
            Check(Source("Lift door latch audio").isPlaying, "Open door latch plays once");
            var rb = session.player.GetComponent<Rigidbody>(); rb.position = session.elevator.position + Vector3.forward*4;
            yield return new WaitForSeconds(.2f);
            Check(session.Phase == ShiftPhase.Working && Source("Lift door audio").isPlaying, "Leaving cabin closes door with sound");
            yield return new WaitForSeconds(1.4f);
            Check(!Source("Lift travel audio").isPlaying && !Source("Lift door audio").isPlaying, "Idle lift has no looping sound");
            deadline = Time.time + 8; bool recall = false, recallChime = false, shiftCue = false;
            while (Time.time < deadline && !(session.Phase == ShiftPhase.Closing && session.LiftDoorOpen >= .999f))
            {
                yield return new WaitForEndOfFrame();
                recall |= session.Phase == ShiftPhase.Closing && Source("Lift travel audio").isPlaying;
                recallChime |= session.Phase == ShiftPhase.Closing && Source("Lift arrival audio").isPlaying;
                shiftCue |= session.Phase == ShiftPhase.Closing && uiAudio.GetComponentsInChildren<AudioSource>().First(s => s.name == "Shift completion audio").isPlaying;
            }
            Check(recall && recallChime, "Shift end recalls lift with motor and arrival chime");
            Check(shiftCue && uiAudio.ShiftEndSounds == shiftSounds + 1, "Timer expiry plays shift completion sound exactly once");
            session.EndShiftFromPit();
            Check(uiAudio.ShiftEndSounds == shiftSounds + 1, "Already-ended shift cannot replay completion sound");
            SoundController.instance.isSoundOn = false;
            FactoryUIAudio.ShiftEnded();
            Check(uiAudio.ShiftEndSounds == shiftSounds + 1, "Shift completion sound respects mute");
            SoundController.instance.isSoundOn = true;
            rb.position = session.elevator.position; rb.transform.position = rb.position;
            yield return new WaitForSeconds(.2f);
            Check(session.Phase == ShiftPhase.Returning && Source("Lift door audio").isPlaying && !Source("Lift travel audio").isPlaying, "Return closes doors before starting motor");
            yield return new WaitForSeconds(1.3f);
            Check(Source("Lift travel audio").isPlaying, "Return trip motor starts after door closure");
            yield return new WaitForSecondsRealtime(4);
            Check(session.Phase == ShiftPhase.Upgrades && rig.GetComponentsInChildren<AudioSource>().All(s => !s.isPlaying), "Return completes without stuck audio in upgrades");
            Check(true, "Lift audio verification complete");
        }
    }
}
#endif
