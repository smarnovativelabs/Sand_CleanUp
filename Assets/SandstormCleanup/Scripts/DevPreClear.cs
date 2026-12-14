// Development-build-only test shortcut. Compiled out of release builds (DEVELOPMENT_BUILD is not defined there).
// Usage on device: put a file named dev_preclear.txt containing a target percent (e.g. "23") into
// Application.persistentDataPath (Android: /sdcard/Android/data/<package>/files/), then open the city.
// It clears Residential West's largest buried buildings (burial sand around them down to the ground, plus
// their surface sand) until the district reaches the target, saves, and deletes the marker so it runs once.
#if DEVELOPMENT_BUILD
using System.Collections;
using System.IO;
using System.Linq;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace SandstormCleanup
{
    public sealed class DevPreClear : MonoBehaviour
    {
        const string MarkerName = "dev_preclear.txt";
        const int District = 0;            // Residential West
        const float Margin = 10f;          // ground made visible around each building
        const float Step = 6f, Brush = 8f;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Install()
        {
            SceneManager.sceneLoaded += (_, __) => TryStart();
            TryStart();
        }

        static void TryStart()
        {
            if (!File.Exists(Path.Combine(Application.persistentDataPath, MarkerName))) return;
            var save = FindFirstObjectByType<SaveSystem>();
            if (!save || save.GetComponent<DevPreClear>()) return;
            save.gameObject.AddComponent<DevPreClear>();
        }

        IEnumerator Start()
        {
            // Let SaveSystem.Start load the existing save first, so the pre-clear is applied on top of it.
            yield return new WaitForSecondsRealtime(2f);
            var save = GetComponent<SaveSystem>();
            string marker = Path.Combine(Application.persistentDataPath, MarkerName);
            float target = 23f;
            try { if (float.TryParse(File.ReadAllText(marker).Trim(), out var t)) target = Mathf.Clamp(t, 1f, 100f); } catch { }

            var all = save.surfaces.Where(s => s && s.district == District).ToList();
            double total = all.Sum(s => s.InitialMass);
            System.Func<double> cleared = () => total > 0 ? 100.0 * (1 - all.Sum(s => s.RemainingMass) / total) : 0;
            double before = cleared();
            string names = "";
            foreach (var surface in all.OrderByDescending(s => s.RemainingMass))
            {
                if (cleared() >= target) break;
                var r = surface.GetComponent<Renderer>();
                if (!r) continue;
                var b = r.bounds;
                if (save.burial)
                    for (float x = b.min.x - Margin; x <= b.max.x + Margin; x += Step)
                        for (float z = b.min.z - Margin; z <= b.max.z + Margin; z += Step)
                            save.burial.Remove(new Vector3(x, 0, z), Brush, 1e12f);
                float radius = b.extents.magnitude * 4f + 1f;
                for (int i = 0; i < 8 && surface.RemainingMass > 0; i++) surface.Remove(b.center, radius, 1e12f);
                names += surface.name + " ";
            }
            if (save.burial) save.burial.Flush();
            save.Save();
            try { File.Delete(marker); } catch { }
            Debug.Log($"[DevPreClear] Residential West {before:F1}% -> {cleared():F1}% (target {target}%) cleared: {names}");
            Destroy(this);
        }
    }
}
#endif
