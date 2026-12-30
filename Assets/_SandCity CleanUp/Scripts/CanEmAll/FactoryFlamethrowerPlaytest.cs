#if UNITY_EDITOR
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using UnityEngine;
using UnityEngine.AI;
namespace CanEmAll.Editor
{
    /// <summary>
    /// Real-time flamethrower check: equips it, holds up to three creatures side by side in front of the player, keeps the
    /// trigger down until they are burned out, then watches the bodies burn and char, flames them again, and stows the gun.
    /// Create Temp/RunFlamethrowerPlaytest and enter Play Mode: frames in Temp/FlamethrowerPlay, log in Temp/FlamethrowerPlaytest.txt.
    /// </summary>
    public sealed class FactoryFlamethrowerPlaytest : MonoBehaviour
    {
        const string Dir = "Temp/FlamethrowerPlay";
        readonly StringBuilder log = new StringBuilder();
        readonly List<FactoryCreature> group = new List<FactoryCreature>();
        FactoryPlayer p; FactoryPistol gun; FactoryFlamethrower flame; RFPSFull.SmoothMouseLook look;
        Vector3 hold; int shot; float pitch = 10;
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
            log.AppendLine("END");
            Flush();
        }
        void Flush() { Directory.CreateDirectory("Temp"); File.WriteAllText("Temp/FlamethrowerPlaytest.txt", log.ToString()); }
        void Note(string text) { log.AppendLine(Time.time.ToString("F2") + " " + text); Flush(); }
        void Aim()
        {
            if (look) { look.rotationX = 0; look.rotationY = -pitch; }
            else p.view.transform.rotation = Quaternion.Euler(pitch, 0, 0);
        }
        void Shot(string tag)
        {
            var cam = p.view; var rt = new RenderTexture(960, 540, 24);
            var old = cam.targetTexture; cam.targetTexture = rt; cam.Render(); cam.targetTexture = old;
            var prev = RenderTexture.active; RenderTexture.active = rt;
            var tex = new Texture2D(960, 540, TextureFormat.RGB24, false); tex.ReadPixels(new Rect(0, 0, 960, 540), 0, 0); tex.Apply();
            RenderTexture.active = prev;
            File.WriteAllBytes(Dir + "/f" + (shot++).ToString("D3") + "_" + tag + ".png", tex.EncodeToPNG());
            Destroy(tex); Destroy(rt);
        }
        void LateUpdate()
        {
            if (!p) return;
            Aim();
            for (int i = 0; i < group.Count; i++)
            {
                var c = group[i];
                if (!c || c.Health <= 0) continue;
                var agent = c.GetComponent<NavMeshAgent>(); if (agent) agent.enabled = false;
                var at = hold + Vector3.right * (i == 0 ? 0 : i == 1 ? -.7f : .7f);
                var rb = c.GetComponent<Rigidbody>(); rb.isKinematic = true; rb.position = at; c.transform.position = at;
            }
        }
        string Group() => string.Join(" | ", group.Select(c => c ? "hp" + c.Health + (c.Burning ? " burning" : "") + " char" + c.Char.ToString("F2") : "gone"));
        IEnumerator Flame(float seconds, string tag, float every)
        {
            float end = Time.time + seconds, next = 0, nextLog = 0;
            while (Time.time < end)
            {
                p.Punch();
                if (Time.time >= next) { Shot(tag); next = Time.time + every; }
                if (Time.time >= nextLog) { Note(tag + " ammo=" + gun.Ammo + " targets=" + flame.LastTickTargets + " firing=" + flame.Firing + " burning=" + flame.BurningCount + " :: " + Group()); nextLog = Time.time + .25f; }
                yield return null;
            }
        }
        IEnumerator Watch(float seconds, string tag, float every)
        {
            float end = Time.time + seconds, next = 0;
            while (Time.time < end)
            {
                if (Time.time >= next) { Shot(tag); next = Time.time + every; Note(tag + " firing=" + flame.Firing + " burning=" + flame.BurningCount + " :: " + Group()); }
                yield return null;
            }
        }
        IEnumerator Run()
        {
            Directory.CreateDirectory(Dir);
            foreach (var f in Directory.GetFiles(Dir)) File.Delete(f);
            var session = FindFirstObjectByType<FactorySession>(); session.PersistProgress = false; session.unlockAllWeapons = true; p = session.player;
            gun = p.flamethrower; flame = gun ? gun.flamethrower : null;
            float guard = Time.unscaledTime + 40, started = 0;
            while (p.input.Blocked && Time.unscaledTime < guard)
            {
                if (session.Phase == ShiftPhase.Upgrades && Time.unscaledTime > started + 2) { session.StartShift(false); started = Time.unscaledTime; }
                yield return null;
            }
            Note("unblocked phase=" + session.Phase + " gun=" + (gun ? gun.displayName : "NO") + " flame=" + (flame ? "yes" : "NO"));
            p.transform.position = new Vector3(-10, 1.3f, 18); p.GetComponent<Rigidbody>().position = p.transform.position;
            look = p.view.GetComponentInParent<RFPSFull.SmoothMouseLook>();
            yield return new WaitForSeconds(.4f);
            gun.Select(true);
            Note("equip selected=" + gun.Selected + " ammo=" + gun.Ammo + " active=" + (p.ActiveGun == gun) + " unlock=" + p.GunUnlock(gun));
            for (int i = 0; i < 4; i++) { Shot("equip"); yield return new WaitForSeconds(.1f); }
            Note("ready=" + gun.Ready + " rigActive=" + gun.rig.gameObject.activeSelf);
            // Empty fire first: the stream with nothing in it.
            yield return Flame(.8f, "air", .1f);
            yield return Watch(.6f, "airstop", .2f);
            session.SpawnWave();
            float wait = Time.unscaledTime + 45, nextWave = Time.unscaledTime + 5;
            while (group.Count < 3 && Time.unscaledTime < wait)
            {
                if (Time.unscaledTime >= nextWave) { session.SpawnWave(); nextWave = Time.unscaledTime + 6; }
                foreach (var c in FindObjectsByType<FactoryCreature>(FindObjectsSortMode.None))
                    if (group.Count < 3 && !group.Contains(c) && c.Health > 0 && !c.Delivering) group.Add(c);
                if (group.Count < 3) yield return new WaitForSeconds(.5f);
            }
            if (group.Count == 0) throw new Exception("no creature finished delivery");
            Aim(); yield return null;
            hold = p.view.transform.position + Vector3.forward * 3.5f + Vector3.down * 1.1f;
            yield return null;
            Note("group size=" + group.Count + " hp=" + Group());
            Shot("before");
            int ammoBefore = gun.Ammo;
            yield return Flame(3.5f, "burn", .12f);
            Note("after burn: ammo " + ammoBefore + " -> " + gun.Ammo + " hits=" + gun.HitCount + " :: " + Group());
            yield return Watch(2.4f, "bodies", .3f);
            yield return Flame(1.2f, "reburn", .2f);
            yield return Watch(3f, "charred", .5f);
            Note("panel=" + (gun.ammoPanel && gun.ammoPanel.activeInHierarchy) + " label=" + (gun.ammoLabel ? gun.ammoLabel.text : "-"));
            gun.Select(false);
            yield return new WaitForSeconds(.5f);
            Note("unequipped rigActive=" + gun.rig.gameObject.activeSelf + " firing=" + flame.Firing + " glow=" + (flame.glow && flame.glow.enabled));
        }
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Launch()
        {
            if (!File.Exists("Temp/RunFlamethrowerPlaytest")) return;
            File.Delete("Temp/RunFlamethrowerPlaytest");
            new GameObject("Flamethrower playtest").AddComponent<FactoryFlamethrowerPlaytest>().Begin();
        }
    }
}
#endif
