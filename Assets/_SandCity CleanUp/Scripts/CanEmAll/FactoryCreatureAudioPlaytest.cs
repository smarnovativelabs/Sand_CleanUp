#if UNITY_EDITOR
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;
using UnityEngine.AI;

namespace CanEmAll.Editor
{
    public sealed class FactoryCreatureAudioPlaytest : MonoBehaviour
    {
        const string Report = "Temp/CreatureAudioPlaytest.txt";
        FactorySession session;
        bool originalSound;
        readonly List<FactoryCreature> creatures = new List<FactoryCreature>();
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Launch()
        {
            if (!File.Exists("Temp/RunCreatureAudioPlaytest.flag")) return;
            var s = FindFirstObjectByType<FactorySession>(); if (!s) return;
            File.Delete("Temp/RunCreatureAudioPlaytest.flag"); s.PersistProgress = false;
            var t = new GameObject("Creature audio verification").AddComponent<FactoryCreatureAudioPlaytest>();
            t.session = s; File.WriteAllText(Report, ""); t.StartCoroutine(t.Guard());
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
            if (SoundController.instance) SoundController.instance.isSoundOn = originalSound;
            Time.timeScale = 1; AudioListener.pause = false;
        }
        IEnumerator Run()
        {
            yield return new WaitForSecondsRealtime(1);
            if (!SoundController.instance) new GameObject("Test sound settings").AddComponent<SoundController>();
            originalSound = SoundController.instance.isSoundOn; SoundController.instance.isSoundOn = true;
            var intro = FindFirstObjectByType<FactoryIntroduction>(); if (intro) intro.enabled = false;
            session.shiftSeconds = 180; session.NextShiftButton(); yield return new WaitForSeconds(6);
            session.player.GetComponent<Rigidbody>().position = session.elevator.position + Vector3.forward * 4;
            yield return new WaitForSeconds(1);
            var profiles = new HashSet<FactoryCreatureVoice>(); var allClips = new HashSet<AudioClip>();
            for (int i = 0; i < session.creaturePrefabs.Length; i++)
            {
                var position = new Vector3(-3 + i * 1.5f, .2f, 18);
                Check(NavMesh.SamplePosition(position, out var nav, 4, NavMesh.AllAreas), "NavMesh for type " + i);
                var item = Instantiate(session.creaturePrefabs[i], nav.position, Quaternion.identity);
                var c = item.GetComponent<FactoryCreature>(); c.maxHealth = 30; c.calmDownSeconds = 60; c.Spawn(session, i); creatures.Add(c);
                var a = c.GetComponent<FactoryCreatureAudio>(); var p = a.profile;
                Check(p && profiles.Add(p), item.name + " has its own voice profile");
                Check(p.hit.Length == 3 && p.hit.Distinct().Count() == 3, "Three distinct hit variants");
                var clips = p.idle.Concat(p.run).Concat(p.hit).Concat(p.steps).Concat(new[] { p.jump, p.land, p.knockout }).ToArray();
                Check(clips.Length == 12 && clips.All(x => x && allClips.Add(x)), "Twelve unique clips per type");
                foreach (var clip in clips)
                {
                    var samples = new float[clip.samples * clip.channels]; clip.GetData(samples, 0);
                    Check(clip.loadState == AudioDataLoadState.Loaded && samples.Any(x => Mathf.Abs(x) > .01f) && samples.All(x => Mathf.Abs(x) < 1), "Loaded, non-silent, unclipped " + p.name + "/" + clip.name);
                }
                c.StageInTruck(session.truck, c.transform.position);
                Check(!c.Hit(1, Vector3.forward) && a.HitSounds == 0, "Staged creature cannot emit hit voice");
                c.transform.SetParent(null, true); c.DeliverFromTruck(c.transform.position, nav.position, .2f);
            }
            session.player.GetComponent<Rigidbody>().position = new Vector3(0, 1, 14);
            yield return new WaitForSeconds(1);
            foreach (var c in creatures)
            {
                var a = c.GetComponent<FactoryCreatureAudio>();
                Check(a.JumpSounds == 1 && a.LandingSounds == 1, c.name + " delivery jump and landing once");
            }
            yield return new WaitForSeconds(8);
            foreach (var c in creatures)
            {
                var a = c.GetComponent<FactoryCreatureAudio>();
                Check(a.StepSounds > 0, c.name + " footsteps follow animated gait");
                Check(a.IdleSounds > 0, c.name + " ambient voice while wandering");
            }
            for (int hit = 0; hit < 3; hit++)
            {
                foreach (var c in creatures)
                {
                    var a = c.GetComponent<FactoryCreatureAudio>(); int previous = a.LastHitVariant;
                    Check(c.Hit(1, Vector3.forward) && a.HitSounds == hit + 1 && a.LastHitVariant != previous, c.name + " successful hit chooses non-repeating voice " + hit);
                }
                yield return new WaitForSeconds(.5f);
            }
            foreach (var c in creatures)
            {
                var a = c.GetComponent<FactoryCreatureAudio>();
                float deadline = Time.time + 10;
                // Flee routes are random; follow the listener so distance culling cannot invalidate this assertion.
                while (a.RunSounds == 0 && Time.time < deadline)
                {
                    session.player.GetComponent<Rigidbody>().position = c.transform.position + Vector3.right * 2 + Vector3.up;
                    yield return null;
                }
                Check(a.RunSounds > 0, c.name + " fleeing/panic voice within earshot");
            }
            SoundController.instance.isSoundOn = false;
            yield return null;
            foreach (var c in creatures)
            {
                var a = c.GetComponent<FactoryCreatureAudio>(); int count = a.HitSounds;
                c.Hit(1, Vector3.forward);
                Check(a.HitSounds == count && a.GetComponentsInChildren<AudioSource>().All(x => !x.isPlaying), c.name + " mute silences all creature audio");
            }
            SoundController.instance.isSoundOn = true; Time.timeScale = 0; AudioListener.pause = true;
            yield return new WaitForSecondsRealtime(.2f);
            foreach (var c in creatures)
            {
                var a = c.GetComponent<FactoryCreatureAudio>(); int count = a.HitSounds; a.ReactToHit(false);
                Check(a.HitSounds == count && a.GetComponentsInChildren<AudioSource>().All(x => !x.isPlaying), c.name + " pause silences and suppresses cues");
            }
            Time.timeScale = 1; AudioListener.pause = false;
            foreach (var c in creatures)
            {
                var a = c.GetComponent<FactoryCreatureAudio>();
                Check(c.Hit(999, Vector3.forward) && a.KnockoutSounds == 1, c.name + " knockout reaction");
                Check(!c.Hit(1, Vector3.forward) && a.KnockoutSounds == 1, "No repeated reaction from knocked-out body");
            }
            yield return new WaitForSeconds(2);
            foreach (var c in creatures)
            {
                var a = c.GetComponent<FactoryCreatureAudio>();
                Check(a.GetComponentsInChildren<AudioSource>().All(x => !x.isPlaying), c.name + " knocked-out creature stops talking");
                c.gameObject.SetActive(false);
                Check(a.GetComponentsInChildren<AudioSource>(true).All(x => !x.isPlaying), "Pooled creature stops audio");
                c.gameObject.SetActive(true); c.GetComponent<FactoryItem>().ResetForSpawn(); c.Spawn(session, c.TypeIndex);
                Check(a.LastHitVariant == -1, "Respawn resets voice selection");
            }
            File.AppendAllText(Report, "COMPLETE: all creature types verified\n");
        }
    }
}
#endif
