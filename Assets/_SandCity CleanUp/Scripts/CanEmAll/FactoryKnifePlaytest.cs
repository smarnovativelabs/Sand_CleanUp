#if UNITY_EDITOR
using System;
using System.Collections;
using System.IO;
using System.Linq;
using System.Text;
using UnityEngine;
using UnityEngine.AI;
namespace CanEmAll.Editor
{
    /// <summary>
    /// Real-time knife check: equips the knife, then attacks a creature three times (right swing, left finisher, right swing)
    /// while capturing view frames to Temp/KnifePlay and writing Temp/KnifePlaytest.txt. Add the component in Play Mode and call Begin().
    /// </summary>
    public sealed class FactoryKnifePlaytest : MonoBehaviour
    {
        readonly StringBuilder log = new StringBuilder();
        FactoryPlayer p; FactoryCreature target; Vector3 hold; int frame, shot; float pitch = 12;
        public void Begin() => StartCoroutine(Guard());
        IEnumerator Guard()
        {
            var run = Run();
            while (true)
            {
                bool next;
                try { next = run.MoveNext(); }
                catch (Exception e) { log.AppendLine("FAIL " + e); Flush(); yield break; }
                if (!next) break;
                yield return run.Current;
            }
            Flush();
        }
        void Flush() { Directory.CreateDirectory("Temp"); File.WriteAllText("Temp/KnifePlaytest.txt", log.ToString()); }
        void Note(string text) { log.AppendLine(Time.time.ToString("F2") + " " + text); }
        void Shot(string tag)
        {
            var cam = p.view; var rt = new RenderTexture(480, 270, 24);
            var old = cam.targetTexture; cam.targetTexture = rt; cam.Render(); cam.targetTexture = old;
            var prev = RenderTexture.active; RenderTexture.active = rt;
            var tex = new Texture2D(480, 270, TextureFormat.RGB24, false); tex.ReadPixels(new Rect(0, 0, 480, 270), 0, 0); tex.Apply();
            RenderTexture.active = prev;
            File.WriteAllBytes("Temp/KnifePlay/f" + (shot++).ToString("D3") + "_" + tag + ".png", tex.EncodeToPNG());
            Destroy(tex); Destroy(rt);
        }
        void LateUpdate()
        {
            if (!p) return;
            p.view.transform.rotation = Quaternion.Euler(pitch, 0, 0); // hold the aim steady over the creature
            if (target && target.Health > 0)
            {
                var agent = target.GetComponent<NavMeshAgent>(); if (agent) agent.enabled = false;
                var rb = target.GetComponent<Rigidbody>(); rb.isKinematic = true; rb.position = hold; target.transform.position = hold;
            }
        }
        IEnumerator Capture(float seconds, string tag, float every = .06f)
        {
            float end = Time.time + seconds, next = 0;
            while (Time.time < end)
            {
                if (Time.time >= next) { Shot(tag); next = Time.time + every; }
                yield return null;
            }
        }
        IEnumerator Run()
        {
            Directory.CreateDirectory("Temp/KnifePlay");
            var session = FindFirstObjectByType<FactorySession>(); session.PersistProgress = false; session.unlockAllWeapons = true; p = session.player;
            float guard = Time.unscaledTime + 40, started = 0;
            while (p.input.Blocked && Time.unscaledTime < guard)
            {
                if (session.Phase == ShiftPhase.Upgrades && Time.unscaledTime > started + 2) { session.StartShift(false); started = Time.unscaledTime; }
                yield return null;
            }
            Note("unblocked phase=" + session.Phase);
            p.transform.position = new Vector3(-10, 1.3f, 18); p.GetComponent<Rigidbody>().position = p.transform.position;
            yield return new WaitForSeconds(.4f);
            session.SpawnWave();
            float wait = Time.unscaledTime + 40; target = null;
            while (!target && Time.unscaledTime < wait)
            {
                yield return new WaitForSeconds(.5f);
                target = FindObjectsByType<FactoryCreature>(FindObjectsSortMode.None).FirstOrDefault(c => c.Health > 0 && !c.Delivering);
            }
            if (!target) throw new Exception("no creature finished delivery");
            Note("creature ready (not delivering)");
            target.enabled = false; // stop the creature AI so it stays where the test puts it
            var agent = target.GetComponent<NavMeshAgent>();
            p.view.transform.rotation = Quaternion.Euler(pitch, 0, 0);
            hold = p.view.transform.position + Vector3.forward * 1.0f + Vector3.down * .65f; // chest height, so a level or slightly lowered aim both connect
            Note("creature at " + hold + " player at " + p.transform.position);
            p.knife.Select(true);
            Note("equip selected=" + p.knife.Selected);
            yield return Capture(.8f, "equip");
            Note("ready=" + p.knife.Ready + " rigActive=" + p.knife.rig.gameObject.activeSelf);
            for (int swing = 0; swing < 3; swing++)
            {
                float t0 = Time.time; int guardFrames = 0;
                while (!p.Punch() && guardFrames++ < 120) yield return null;
                Note("swing " + swing + " punch accepted after " + (Time.time - t0).ToString("F2") + "s slash=" + p.knife.SlashActive + " stamina=" + p.Stamina.ToString("F0"));
                yield return Capture(.2f, "swingA" + swing, .05f);
                { var cam = p.view.transform; var hits = Physics.SphereCastAll(cam.position, .3f, cam.forward, 1.55f, FactoryBarrierLayer.QueryMask, QueryTriggerInteraction.Ignore);
                  Note("cast cam=" + cam.position + " fwd=" + cam.forward + " pending=" + p.PunchPending + " hits=" + string.Join(", ", hits.Select(h => h.collider.name + "@" + h.distance.ToString("F2") + (h.collider.GetComponentInParent<FactoryCreature>() ? "[creature]" : ""))) + " creaturePos=" + target.transform.position + " cols=" + string.Join(",", target.GetComponentsInChildren<Collider>().Select(c => c.name + ":" + c.enabled + ":trig=" + c.isTrigger))); }
                yield return Capture(.25f, "swing" + swing, .05f);
                Note("after swing " + swing + " creatureHp=" + (target ? target.Health.ToString() : "gone") + " impacts=" + p.knife.ImpactCount);
                if (swing == 1) yield return new WaitForSeconds(.35f);
            }
            yield return Capture(.6f, "recover");
            Note("done hp=" + (target ? target.Health.ToString() : "gone") + " impacts=" + p.knife.ImpactCount + " swings=" + p.knife.SwingCount + " stamina=" + p.Stamina.ToString("F0"));
            if (p.knife.rig.gameObject.activeSelf) Note("rig stays active after the sequence");
        }
        [UnityEngine.RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Launch()
        {
            if (!File.Exists("Temp/RunKnifePlaytest")) return;
            File.Delete("Temp/RunKnifePlaytest");
            new GameObject("Knife playtest").AddComponent<FactoryKnifePlaytest>().Begin();
        }
    }
}
#endif
