#if UNITY_EDITOR
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEngine;
namespace CanEmAll.Editor
{
    /// <summary>
    /// First-person captures of the shotgun texture designs (Art/Weapons/Shotgun/Designs): equips the shotgun, puts
    /// each design's materials on the rig (shotgdiffuse -> "Shotgun X", shotgbarrel -> "Shotgun X Rib"; "X Lit" = the
    /// light-baked Unlit versions) and renders
    /// the player view at rest and mid-pump. Play Mode only; the scene's materials are untouched afterwards.
    /// Create Temp/RunShotgunDesignsPlaytest and enter Play Mode: frames in Temp/ShotgunDesigns, log in Temp/ShotgunDesignsPlaytest.txt.
    /// </summary>
    public sealed class FactoryShotgunDesignsPlaytest : MonoBehaviour
    {
        const string Dir = "Temp/ShotgunDesigns", DesignDir = "Assets/_Can Em All/Art/Weapons/Shotgun/Designs/";
        static readonly string[] Designs = { "Original", "Hazard", "Candy", "Flames", "Tiger", "Pixel", "Splatter", "Neon", "Comic",
            "Hazard Lit", "Candy Lit", "Flames Lit", "Tiger Lit", "Pixel Lit", "Splatter Lit", "Neon Lit", "Comic Lit" };
        readonly StringBuilder log = new StringBuilder();
        FactoryPlayer p; RFPSFull.SmoothMouseLook look;
        void Note(string text) { log.AppendLine(Time.time.ToString("F2") + " " + text); File.WriteAllText("Temp/ShotgunDesignsPlaytest.txt", log.ToString()); }
        void LateUpdate() { if (look) { look.rotationX = 0; look.rotationY = -6; } }
        void Shot(string tag)
        {
            var cam = p.view; var rt = new RenderTexture(1280, 720, 24) { antiAliasing = 4 };
            var old = cam.targetTexture; cam.targetTexture = rt; cam.Render(); cam.targetTexture = old;
            var prev = RenderTexture.active; RenderTexture.active = rt;
            var tex = new Texture2D(1280, 720, TextureFormat.RGB24, false); tex.ReadPixels(new Rect(0, 0, 1280, 720), 0, 0); tex.Apply();
            RenderTexture.active = prev;
            File.WriteAllBytes(Dir + "/" + tag + ".png", tex.EncodeToPNG());
            Destroy(tex); Destroy(rt);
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
            p.transform.position = new Vector3(-10, 1.3f, 18); p.GetComponent<Rigidbody>().position = p.transform.position;
            look = p.view.GetComponentInParent<RFPSFull.SmoothMouseLook>();
            yield return new WaitForSeconds(.4f);
            var gun = p.shotgun;
            // The shift can start with the player still in the lift: keep moving them to the floor spot and
            // equipping until the shotgun is really in hand.
            float until = Time.unscaledTime + 30;
            while (!(gun.Selected && gun.Visible) && Time.unscaledTime < until)
            {
                p.transform.position = new Vector3(-10, 1.3f, 18); p.GetComponent<Rigidbody>().position = p.transform.position;
                gun.Select(true);
                yield return new WaitForSeconds(.5f);
            }
            yield return new WaitForSeconds(.8f);
            Note("equipped=" + gun.Selected + " look=" + (look != null));
            var renderers = gun.rig.GetComponentsInChildren<Renderer>(true);
            var original = renderers.ToDictionary(r => r, r => r.sharedMaterials);
            foreach (var design in Designs)
            {
                Material main = null, rib = null;
                if (design != "Original")
                {
                    main = AssetDatabase.LoadAssetAtPath<Material>(DesignDir + "Shotgun " + design + ".mat");
                    rib = AssetDatabase.LoadAssetAtPath<Material>(DesignDir + "Shotgun " + design + " Rib.mat");
                    if (!main || !rib) { Note("missing materials for " + design); continue; }
                }
                foreach (var r in renderers)
                {
                    var mats = original[r].ToArray();
                    for (int i = 0; i < mats.Length; i++)
                    {
                        if (!mats[i] || design == "Original") continue;
                        if (mats[i].name == "shotgdiffuse") mats[i] = main;
                        else if (mats[i].name == "shotgbarrel") mats[i] = rib;
                    }
                    r.sharedMaterials = mats;
                }
                yield return new WaitForSeconds(.9f);
                Shot(design + "_idle");
                // Mid-pump: fire into the empty room and capture while the pump is pulled back.
                float t0 = Time.time;
                while (!gun.Fire() && Time.time < t0 + 2) yield return null;
                yield return new WaitForSeconds(gun.fireAnimSeconds * .45f);
                Shot(design + "_pump");
                yield return new WaitForSeconds(gun.fireInterval);
                Note("captured " + design);
            }
            foreach (var kv in original) kv.Key.sharedMaterials = kv.Value;
            gun.Select(false);
            Note("END");
        }
        IEnumerator Guard()
        {
            var run = Run();
            while (true)
            {
                bool next;
                try { next = run.MoveNext(); }
                catch (Exception e) { Note("FAIL " + e); yield break; }
                if (!next) break;
                yield return run.Current;
            }
        }
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Launch()
        {
            const string flag = "Temp/RunShotgunDesignsPlaytest";
            if (!File.Exists(flag)) return;
            File.Delete(flag);
            var test = new GameObject("Shotgun designs playtest").AddComponent<FactoryShotgunDesignsPlaytest>();
            test.StartCoroutine(test.Guard());
        }
    }
}
#endif
