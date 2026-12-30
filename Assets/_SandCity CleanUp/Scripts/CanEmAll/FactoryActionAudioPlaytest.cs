#if UNITY_EDITOR
using System;
using System.Collections;
using System.IO;
using System.Linq;
using System.Reflection;
using UnityEngine;

namespace CanEmAll.Editor
{
    public sealed class FactoryActionAudioPlaytest : MonoBehaviour
    {
        const string Report = "Temp/ActionAudioPlaytest.txt";
        FactorySession session;
        bool originalSound;
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Launch()
        {
            if (!File.Exists("Temp/RunActionAudioPlaytest.flag")) return;
            var s = FindFirstObjectByType<FactorySession>(); if (!s) return;
            File.Delete("Temp/RunActionAudioPlaytest.flag"); s.PersistProgress = false;
            var t = new GameObject("Action audio verification").AddComponent<FactoryActionAudioPlaytest>();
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
            session.shiftSeconds = 180; session.NextShiftButton();
            yield return new WaitForSeconds(6);
            var p = session.player;
            p.GetComponent<Rigidbody>().position = session.elevator.position + Vector3.forward * 4;
            yield return new WaitForSeconds(1);
            var a = p.ActionAudio;
            foreach (var name in new[] { "Item Pick", "Item Drop", "Item Throw", "Can Sell", "Punch Hit" })
            {
                var clip = Resources.Load<AudioClip>("FactoryAudio/" + name);
                Check(clip && clip.loadState == AudioDataLoadState.Loaded, "Loaded " + name);
                var data = new float[clip.samples * clip.channels]; clip.GetData(data, 0);
                Check(data.Any(x => Mathf.Abs(x) > .01f) && data.All(x => Mathf.Abs(x) < 1), "Non-silent, unclipped " + name);
            }
            p.Drop(); p.Throw(); Check(!p.Pick(null) && a.PickCount == 0 && a.DropCount == 0 && a.ThrowCount == 0, "Empty actions stay silent");
            var can = session.SpawnCan();
            Check(p.Pick(can) && a.PickCount == 1, "Successful pickup plays once");
            Check(!p.Pick(can) && a.PickCount == 1, "Failed pickup stays silent");
            p.Drop(); Check(a.DropCount == 1 && !p.Held, "Drop plays once");
            Check(p.Pick(can), "Re-pick released can"); p.Throw(); Check(a.ThrowCount == 1 && !p.Held, "Throw plays distinct cue once");
            var receiver = FindObjectsByType<FactoryReceiver>(FindObjectsSortMode.None).First(r => r.sellsCans);
            int sold = session.Sold;
            Check(receiver.Accept(can) && session.Sold == sold + 1 && a.SaleCount == 1, "Actual can sale plays reward");
            Check(!receiver.Accept(can) && a.SaleCount == 1, "Consumed can cannot replay sale");
            session.SellCan(); Check(a.SaleCount == 1, "Bulk sales limit overlapping chimes");
            yield return null;
            p.bat.Select(true); int equipment = a.EquipmentCount;
            Check(equipment > 0, "Equipping bat plays feedback");
            p.bat.Select(true); Check(a.EquipmentCount == equipment, "Selecting the same weapon stays silent");
            p.bat.Swing(.3f); Check(a.SwingCount == 1, "Bat swing plays whoosh");
            yield return new WaitForSeconds(.4f);
            p.bat.Select(false); yield return null;
            p.vacuum.Select(true); Check(a.EquipmentCount > equipment, "Vacuum equipment feedback");
            p.vacuum.Select(false);
            var droppedCan = Instantiate(session.canPrefab, new Vector3(-3, 2, 18), Quaternion.identity);
            droppedCan.ResetForSpawn(); droppedCan.Body.isKinematic = false;
            yield return new WaitForSeconds(1.5f);
            Check(droppedCan.GetComponent<FactoryItemImpactAudio>().ImpactCount > 0, "Can floor collision plays contact sound");
            var crate = FindObjectsByType<FactoryCrate>(FindObjectsSortMode.None).First();
            crate.transform.position = new Vector3(-1, 2, 18); crate.Item.Body.isKinematic = false;
            yield return new WaitForSeconds(1.5f);
            Check(crate.GetComponent<FactoryItemImpactAudio>().ImpactCount > 0, "Crate floor collision plays contact sound");
            SoundController.instance.isSoundOn = false; yield return null;
            int batImpacts = p.bat.ImpactCount;
            p.bat.PlayImpact(p.transform.position);
            Check(p.bat.ImpactCount == batImpacts, "Bat impact respects sound-off");
            var pooled = RFPSFull.PlayAudioAtPos.PlayClipAt(Resources.Load<AudioClip>("FactoryAudio/Can Impact"), p.transform.position, 1);
            Check(pooled.mute, "RFPS jump/landing audio pool respects sound-off immediately");
            var steps = FindFirstObjectByType<RFPSFull.Footsteps>();
            Check(steps != null, "Active RFPS footsteps component found on detached camera rig");
            steps.FootstepSfx();
            yield return null;
            Check(!pooled.isPlaying, "Muted pooled audio stops instead of resurfacing on unmute");
            SoundController.instance.isSoundOn = true;
            // Exercise the real impact resolver with a controlled target, then a miss.
            p.enabled = false;
            var flags = BindingFlags.Instance | BindingFlags.NonPublic;
            typeof(FactoryPlayer).GetField("attackDamage", flags).SetValue(p, 1);
            typeof(FactoryPlayer).GetField("attackReach", flags).SetValue(p, 2f);
            typeof(FactoryPlayer).GetField("attackWithBat", flags).SetValue(p, false);
            var targetItem = Instantiate(session.creaturePrefabs[0], new Vector3(-3, .2f, 18), Quaternion.identity);
            var creature = targetItem.GetComponent<FactoryCreature>(); creature.Spawn(session, 0); creature.enabled = false;
            var point = creature.transform.position + Vector3.up * .55f;
            p.view.transform.position = point - Vector3.forward * 1.1f; p.view.transform.rotation = Quaternion.identity;
            Physics.SyncTransforms();
            var resolve = typeof(FactoryPlayer).GetMethod("ResolvePunchImpact", flags);
            resolve.Invoke(p, null); Check(a.PunchCount == 1, "Successful fist impact plays punch cue");
            p.view.transform.rotation = Quaternion.LookRotation(Vector3.up);
            resolve.Invoke(p, null); Check(a.PunchCount == 1, "Punch miss stays silent");
            SoundController.instance.isSoundOn = false; yield return null;
            int picks = a.PickCount; a.Picked();
            Check(a.PickCount == picks && a.GetComponentsInChildren<AudioSource>().Where(s => s.transform.parent == a.transform || s.name.EndsWith("audio")).All(s => !s.isPlaying), "Mute suppresses action cues");
            SoundController.instance.isSoundOn = true; Time.timeScale = 0;
            a.Picked(); Check(a.PickCount == picks, "Paused action cannot play");
            Time.timeScale = 1; a.Picked(); Check(a.PickCount == picks + 1, "Resume restores action sounds");
            File.AppendAllText(Report, "COMPLETE\n");
        }
    }
}
#endif
