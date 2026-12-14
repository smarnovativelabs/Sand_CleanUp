// Development-build-only A/B switch for on-device GPU measurements. Compiled out of release builds.
// Write tokens into Application.persistentDataPath/dev_gfx.txt (Android: /sdcard/Android/data/<package>/files/),
// e.g. "q=2 dust=on hdr=1". The file is polled once per second and changes apply live:
//   q=1|2|3             sets the player's quality setting (Low/Medium/High); DustyWind follows it
//   dust=on|off         shows or hides every dust/wind sprite
//   dig=on|off          repeatable max-upgrade terrain digging around the camera (for terrain cost tests)
//   hdr=0|1             main camera HDR
//   tex=0|1             main camera depth + opaque texture copies
//   scale=<0.5..1>      URP render scale
//   shadows=0|1         main camera renders shadows
//   terrain=0|1         draws the burial terrain (collision and digging stay)
//   city=0|1            draws the sand-surface buildings and ground (collision and digging stay)
// Each second it also logs "[DevGfxTiming] gpu=.. cpu=.." (average ms) when the device reports frame timings.
#if DEVELOPMENT_BUILD
using System.IO;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;

namespace SandstormCleanup
{
    public sealed class DevGfxToggle : MonoBehaviour
    {
        string applied;
        float nextPoll;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Install()
        {
            var go = new GameObject("DevGfxToggle");
            DontDestroyOnLoad(go);
            var toggle = go.AddComponent<DevGfxToggle>();
            SceneManager.sceneLoaded += (_, __) => toggle.applied = null;
        }

        // dig=on: repeatable stand-in for max-upgrade AUTO digging (15.5 m brush, 1470 kg/s in 0.05 s strokes),
        // sweeping a spiral of fresh burial sand around where it was switched on, so every run edits the terrain alike.
        bool digging;
        Vector3 digCenter;
        float digAngle, digRadius, nextStroke, dugKg;
        DeepSandBurial burial;
        void Dig()
        {
            if (!digging || !burial || Time.time < nextStroke) return;
            nextStroke = Time.time + .05f;
            float removed = burial.Remove(digCenter + new Vector3(Mathf.Cos(digAngle), 0, Mathf.Sin(digAngle)) * digRadius, 15.5f, 1470f * .05f);
            dugKg += removed;
            digAngle += 2f / digRadius;                                   // ~2 m along the arc per stroke
            if (digAngle > Mathf.PI * 2) { digAngle -= Mathf.PI * 2; digRadius = digRadius >= 110 ? 35 : digRadius + 12; }
        }

        readonly FrameTiming[] timing = new FrameTiming[1];
        double gpuSum, cpuSum;
        int timingCount;
        void SampleTiming()
        {
            FrameTimingManager.CaptureFrameTimings();
            if (FrameTimingManager.GetLatestTimings(1, timing) == 0 || timing[0].gpuFrameTime <= 0) return;
            gpuSum += timing[0].gpuFrameTime; cpuSum += timing[0].cpuFrameTime; timingCount++;
        }

        void Update()
        {
            Dig();
            SampleTiming();
            if (Time.unscaledTime < nextPoll) return;
            nextPoll = Time.unscaledTime + 1f;
            if (timingCount > 0)
            {
                Debug.Log("[DevGfxTiming] gpu=" + (gpuSum / timingCount).ToString("F1") + " cpu=" + (cpuSum / timingCount).ToString("F1") + " n=" + timingCount + " cfg='" + applied + "'");
                gpuSum = cpuSum = 0; timingCount = 0;
            }
            string path = Path.Combine(Application.persistentDataPath, "dev_gfx.txt");
            string text;
            try { text = File.Exists(path) ? File.ReadAllText(path).Trim() : ""; } catch { return; }
            if (text == applied) return;
            var wind = FindFirstObjectByType<DustyWind>();
            var cam = Camera.main;
            if (text.Length > 0 && (!wind || !cam)) return; // city not ready yet; retry next poll
            applied = text;
            foreach (var token in text.Split(new[] { ' ', '\n', '\r', '\t' }, System.StringSplitOptions.RemoveEmptyEntries))
            {
                var kv = token.Split('=');
                if (kv.Length != 2) continue;
                switch (kv[0])
                {
                    case "dust": wind.SetVisible(kv[1] != "off"); break;
                    case "q": // the player's own quality setting (1 Low, 2 Medium, 3 High), as the settings panel sets it
                        if (PlayerDataManager.instance && int.TryParse(kv[1], out var q))
                            PlayerDataManager.instance.playerData.selectedQualitySettings = Mathf.Clamp(q, 1, 3);
                        break;
                    case "dig":
                        bool on = kv[1] == "on";
                        if (on && !digging) { burial = FindFirstObjectByType<DeepSandBurial>(); digCenter = cam.transform.position; digRadius = 35; digAngle = 0; }
                        digging = on;
                        break;
                    case "hdr": cam.allowHDR = kv[1] == "1"; break;
                    case "tex":
                        var data = cam.GetUniversalAdditionalCameraData();
                        data.requiresDepthTexture = kv[1] == "1";
                        data.requiresColorTexture = kv[1] == "1";
                        break;
                    case "shadows": cam.GetUniversalAdditionalCameraData().renderShadows = kv[1] == "1"; break;
                    case "terrain":
                        foreach (var t in Terrain.activeTerrains) t.drawHeightmap = kv[1] == "1";
                        break;
                    case "city":
                        foreach (var surface in FindObjectsByType<SandSurface>(FindObjectsSortMode.None))
                            if (surface.TryGetComponent<Renderer>(out var r)) r.forceRenderingOff = kv[1] != "1";
                        break;
                    case "scale":
                        if (GraphicsSettings.currentRenderPipeline is UniversalRenderPipelineAsset urp && float.TryParse(kv[1], out var s))
                            urp.renderScale = Mathf.Clamp(s, .5f, 1f);
                        break;
                }
            }
            Debug.Log("[DevGfxToggle] applied '" + text + "' playerQuality=" + (PlayerDataManager.instance ? PlayerDataManager.instance.playerData.selectedQualitySettings.ToString() : "-") +
                      " dustLevel=" + (wind ? wind.Level.ToString() : "-") +
                      " terrainLevel=" + (FindFirstObjectByType<DeepSandBurial>()?.Level.ToString() ?? "-") +
                      " digging=" + digging + " dugKg=" + dugKg.ToString("F0") +
                      " hdr=" + (cam ? cam.allowHDR.ToString() : "-") +
                      " scale=" + ((GraphicsSettings.currentRenderPipeline as UniversalRenderPipelineAsset)?.renderScale.ToString() ?? "-"));
        }
    }
}
#endif
