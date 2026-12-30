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
    /// Real-time pistol check: equips the pistol, fires at a creature until it is knocked out, empties a magazine to see
    /// the reload, and captures view frames to Temp/PistolPlay plus a log in Temp/PistolPlaytest.txt.
    /// Create Temp/RunPistolPlaytest (or Temp/RunUziPlaytest / Temp/RunAK47Playtest / Temp/RunShotgunPlaytest: Temp/<Gun>Play, Temp/<Gun>Playtest.txt) and enter Play Mode to run it.
    /// Shotgun mode holds three creatures side by side so one shot can hit several of them with its pellets.
    /// </summary>
    public sealed class FactoryPistolPlaytest : MonoBehaviour
    {
        readonly StringBuilder log = new StringBuilder();
        static string mode = "Pistol"; static bool uziMode => mode == "Uzi"; static bool autoMode => mode != "Pistol"; static string Dir => "Temp/" + mode + "Play";
        static bool shotgunMode => mode == "Shotgun";
        // Shotgun mode aims through the RFPS mouse look so the weapon pivot follows the camera (forcing the camera
        // transform leaves the viewmodel pivot behind and skews the captured frames).
        RFPSFull.SmoothMouseLook look;
        void Aim()
        {
            if (look) { look.rotationX = 0; look.rotationY = -pitch; }
            else p.view.transform.rotation = Quaternion.Euler(pitch, 0, 0);
        }
        readonly System.Collections.Generic.List<FactoryCreature> extra = new System.Collections.Generic.List<FactoryCreature>();
        FactoryPlayer p; FactoryPistol gun => shotgunMode ? p.shotgun : mode == "AK47" ? p.ak47 : uziMode ? p.uzi : p.pistol; FactoryCreature target; Vector3 hold; int shot; float pitch = 8;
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
        void Flush() { Directory.CreateDirectory("Temp"); File.WriteAllText("Temp/" + mode + "Playtest.txt", log.ToString()); }
        void Note(string text) { log.AppendLine(Time.time.ToString("F2") + " " + text); Flush(); }
        void Shot(string tag)
        {
            var cam = p.view; var rt = new RenderTexture(640, 360, 24);
            var old = cam.targetTexture; cam.targetTexture = rt; cam.Render(); cam.targetTexture = old;
            var prev = RenderTexture.active; RenderTexture.active = rt;
            var tex = new Texture2D(640, 360, TextureFormat.RGB24, false); tex.ReadPixels(new Rect(0, 0, 640, 360), 0, 0); tex.Apply();
            RenderTexture.active = prev;
            File.WriteAllBytes(Dir + "/f" + (shot++).ToString("D3") + "_" + tag + ".png", tex.EncodeToPNG());
            Destroy(tex); Destroy(rt);
        }
        void LateUpdate()
        {
            if (!p) return;
            Aim();
            if (target && target.Health > 0)
            {
                var agent = target.GetComponent<NavMeshAgent>(); if (agent) agent.enabled = false;
                var rb = target.GetComponent<Rigidbody>(); rb.isKinematic = true; rb.position = hold; target.transform.position = hold;
            }
            // Shotgun: two more creatures beside the target, inside the pellet cone (spread .075 at 4 m ~ .3 m).
            for (int i = 1; i < extra.Count; i++)
            {
                var c = extra[i];
                if (!c || c.Health <= 0) continue;
                var agent = c.GetComponent<NavMeshAgent>(); if (agent) agent.enabled = false;
                var at = hold + Vector3.right * (i == 1 ? -.45f : .45f);
                var rb = c.GetComponent<Rigidbody>(); rb.isKinematic = true; rb.position = at; c.transform.position = at;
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
            Directory.CreateDirectory(Dir);
            foreach (var f in Directory.GetFiles(Dir)) File.Delete(f);
            var session = FindFirstObjectByType<FactorySession>(); session.PersistProgress = false; session.unlockAllWeapons = true; p = session.player;
            float guard = Time.unscaledTime + 40, started = 0;
            while (p.input.Blocked && Time.unscaledTime < guard)
            {
                if (session.Phase == ShiftPhase.Upgrades && Time.unscaledTime > started + 2) { session.StartShift(false); started = Time.unscaledTime; }
                yield return null;
            }
            Note("unblocked phase=" + session.Phase + " gun=" + (gun ? gun.displayName : "NO"));
            p.transform.position = new Vector3(-10, 1.3f, 18); p.GetComponent<Rigidbody>().position = p.transform.position;
            yield return new WaitForSeconds(.4f);
            if (shotgunMode)
            {
                look = p.view.GetComponentInParent<RFPSFull.SmoothMouseLook>();
                Note("look=" + (look ? "RFPS SmoothMouseLook" : "none (camera override)"));
                // AK47 first, same view: reference framing for the shotgun frames.
                if (p.ak47)
                {
                    p.ak47.Select(true);
                    yield return new WaitForSeconds(.6f);
                    Shot("ak47ref");
                    p.ak47.Select(false);
                    yield return new WaitForSeconds(.4f);
                }
            }
            gun.Select(true);
            Note("equip selected=" + gun.Selected + " ammo=" + gun.Ammo + " mag=" + gun.InMagazine);
            for (int i = 0; i < 7; i++)
            {
                var st = gun.animator.GetCurrentAnimatorStateInfo(0);
                Note("equip anim " + (st.IsName("Ready") ? "Ready" : st.IsName("Idle") ? "Idle" : st.IsName("Fire") ? "Fire" : st.IsName("Reload") ? "Reload" : st.fullPathHash.ToString()) + " t=" + st.normalizedTime.ToString("F2") + " readyClip=" + gun.playReadyClip + " rigY=" + gun.rig.localPosition.y.ToString("F3"));
                Shot("equip");
                yield return new WaitForSeconds(.1f);
            }
            Note("ready=" + gun.Ready + " rigActive=" + gun.rig.gameObject.activeSelf + " handsVisible=" + p.hands.HandsVisible);
            session.SpawnWave();
            float wait = Time.unscaledTime + 40; target = null;
            while (!target && Time.unscaledTime < wait)
            {
                yield return new WaitForSeconds(.5f);
                target = FindObjectsByType<FactoryCreature>(FindObjectsSortMode.None).FirstOrDefault(c => c.Health > 0 && !c.Delivering);
            }
            if (!target) throw new Exception("no creature finished delivery");
            target.enabled = false;
            extra.Clear(); extra.Add(target);
            if (shotgunMode)
            {
                float more = Time.unscaledTime + 40, nextWave = Time.unscaledTime + 4;
                while (extra.Count < 3 && Time.unscaledTime < more)
                {
                    if (Time.unscaledTime >= nextWave) { session.SpawnWave(); nextWave = Time.unscaledTime + 6; }
                    foreach (var c in FindObjectsByType<FactoryCreature>(FindObjectsSortMode.None))
                        if (extra.Count < 3 && !extra.Contains(c) && c.Health > 0 && !c.Delivering) { c.enabled = false; extra.Add(c); }
                    if (extra.Count < 3) yield return new WaitForSeconds(.5f);
                }
                Note("shotgun group size=" + extra.Count);
            }
            Aim();
            yield return null;
            hold = p.view.transform.position + Vector3.forward * 4f + Vector3.down * 1.1f;
            yield return null;
            Note("creature hp=" + target.Health + " at " + hold);
            int shots = shotgunMode ? 12 : mode == "AK47" ? 60 : uziMode ? 40 : 12, reloadAt = uziMode ? 34 : mode == "AK47" || shotgunMode ? -1 : 9;
            for (int i = 0; i < shots; i++)
            {
                float t0 = Time.time; int frames = 0;
                while (!p.Punch() && frames++ < 240) yield return null;
                Note("shot " + i + " after " + (Time.time - t0).ToString("F2") + "s ammo=" + gun.Ammo + " mag=" + gun.InMagazine + " hits=" + gun.HitCount + " hp=" + (target ? target.Health.ToString() : "gone") + " reloading=" + gun.Reloading);
                if (shotgunMode) Note("  pellets=" + gun.pellets + " group hp=" + string.Join(",", extra.Select(c => c ? c.Health.ToString() : "gone")));
                if (shotgunMode && i < 2) yield return Capture(gun.fireInterval, "fire" + i, .03f);
                else if (i < 2 || (autoMode && i % 8 == 4)) yield return Capture(.1f, "fire" + i, .03f);
                if (i == reloadAt) yield return Capture(1.8f, "reload", .12f);
            }
            yield return Capture(.4f, "after");
            Note("done shots=" + gun.ShotCount + " hits=" + gun.HitCount + " ammo=" + gun.Ammo + " mag=" + gun.InMagazine + " panel=" + (gun.ammoPanel && gun.ammoPanel.activeInHierarchy) + " label=" + (gun.ammoLabel ? gun.ammoLabel.text.Replace("\n", " ") : "-"));
            gun.Select(false);
            yield return new WaitForSeconds(.4f);
            Note("unequipped rigActive=" + gun.rig.gameObject.activeSelf + " panel=" + (gun.ammoPanel && gun.ammoPanel.activeSelf));
        }
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Launch()
        {
            mode = new[] { "Shotgun", "AK47", "Uzi", "Pistol" }.FirstOrDefault(m => File.Exists("Temp/Run" + m + "Playtest"));
            if (mode == null) { mode = "Pistol"; return; }
            File.Delete("Temp/Run" + mode + "Playtest");
            new GameObject(mode + " playtest").AddComponent<FactoryPistolPlaytest>().Begin();
        }
    }
}
#endif
