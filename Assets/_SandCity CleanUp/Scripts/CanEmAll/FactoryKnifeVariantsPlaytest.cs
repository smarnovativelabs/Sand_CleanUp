#if UNITY_EDITOR
using System;
using System.Collections;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
namespace CanEmAll.Editor
{
    /// <summary>
    /// Cycles every knife texture design on the equipped knife and captures an idle frame and a mid-swing frame of each
    /// to Temp/KnifeVariants. Create Temp/RunKnifeVariants, then enter Play Mode.
    /// </summary>
    public sealed class FactoryKnifeVariantsPlaytest : MonoBehaviour
    {
        static readonly string[] Names = { "KnifeOriginal", "DesignA_Hazard", "DesignB_Candy", "DesignC_Flame", "DesignD_Crystal", "DesignE_Galaxy", "DesignF_Ocean", "DesignG_Tribal", "DesignH_Circuit" };
        FactoryPlayer p; int shot;
        void Shot(string tag)
        {
            var cam = p.view; var rt = new RenderTexture(640, 360, 24);
            var old = cam.targetTexture; cam.targetTexture = rt; cam.Render(); cam.targetTexture = old;
            var prev = RenderTexture.active; RenderTexture.active = rt;
            var tex = new Texture2D(640, 360, TextureFormat.RGB24, false); tex.ReadPixels(new Rect(0, 0, 640, 360), 0, 0); tex.Apply();
            RenderTexture.active = prev;
            File.WriteAllBytes("Temp/KnifeVariants/" + tag + ".png", tex.EncodeToPNG());
            Destroy(tex); Destroy(rt);
        }
        void LateUpdate() { if (p) p.view.transform.rotation = Quaternion.Euler(14, 0, 0); }
        public void Begin() => StartCoroutine(Run());
        IEnumerator Run()
        {
            Directory.CreateDirectory("Temp/KnifeVariants");
            var session = FindFirstObjectByType<FactorySession>(); session.PersistProgress = false; session.unlockAllWeapons = true; p = session.player;
            float guard = Time.unscaledTime + 40, started = 0;
            while (p.input.Blocked && Time.unscaledTime < guard)
            {
                if (session.Phase == ShiftPhase.Upgrades && Time.unscaledTime > started + 2) { session.StartShift(false); started = Time.unscaledTime; }
                yield return null;
            }
            p.transform.position = new Vector3(-10, 1.3f, 18); p.GetComponent<Rigidbody>().position = p.transform.position;
            yield return new WaitForSeconds(.4f);
            p.knife.Select(true);
            yield return new WaitForSeconds(1.0f);
            var renderer = p.knife.rig.GetComponentsInChildren<Renderer>(true).First(r => r.name == "knife");
            var original = renderer.sharedMaterials;
            foreach (var n in Names)
            {
                if (n == "KnifeOriginal") { var om = AssetDatabase.LoadAssetAtPath<Material>("Assets/RFPS/Package/Materials/knife.mat"); renderer.sharedMaterials = new[] { om, om }; }
                else { var m = AssetDatabase.LoadAssetAtPath<Material>("Assets/_Can Em All/Art/Knife/" + n + ".mat"); renderer.sharedMaterials = new[] { m, m }; }
                yield return new WaitForSeconds(.25f);
                Shot(n + "_idle");
                float t0 = Time.time; int guardFrames = 0;
                while (!p.Punch() && guardFrames++ < 200) yield return null;
                yield return new WaitForSeconds(.10f);
                Shot(n + "_swing");
                yield return new WaitForSeconds(.9f);
            }
            renderer.sharedMaterials = original;
            File.WriteAllText("Temp/KnifeVariantsDone.txt", "done");
        }
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Launch()
        {
            if (!File.Exists("Temp/RunKnifeVariants")) return;
            File.Delete("Temp/RunKnifeVariants");
            new GameObject("Knife variants playtest").AddComponent<FactoryKnifeVariantsPlaytest>().Begin();
        }
    }
}
#endif
