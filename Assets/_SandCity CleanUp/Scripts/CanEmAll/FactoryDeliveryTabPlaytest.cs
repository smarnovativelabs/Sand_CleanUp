#if UNITY_EDITOR
using System;
using System.Collections;
using System.IO;
using System.Linq;
using UnityEngine;
namespace CanEmAll.Editor
{
    /// <summary>Create Temp/RunDeliveryTabPlaytest.flag and enter Play Mode (Can_Em_All scene): checks the Delivery tab upgrades
    /// (More Creatures, Longer Shift, Shiny Creatures) and the shiny creature -> gold can -> $5 path.
    /// Frames in Temp/DeliveryTab, log in Temp/DeliveryTabPlaytest.txt.</summary>
    public sealed class FactoryDeliveryTabPlaytest : MonoBehaviour
    {
        FactorySession session;
        string report = "";
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Launch()
        {
            const string flag = "Temp/RunDeliveryTabPlaytest.flag";
            if (!File.Exists(flag)) return;
            File.Delete(flag);
            var s = FindFirstObjectByType<FactorySession>(); if (!s) return;
            s.PersistProgress = false; typeof(FactorySession).GetProperty("Day").SetValue(s, 2);
            var test = new GameObject("Delivery tab check").AddComponent<FactoryDeliveryTabPlaytest>();
            test.session = s; test.StartCoroutine(test.Guarded());
        }
        void Check(bool value, string message) { if (!value) throw new Exception(message); report += "PASS: " + message + "\n"; }
        IEnumerator Guarded()
        {
            var run = Run();
            while (true)
            {
                bool next;
                try { next = run.MoveNext(); } catch (Exception e) { report += "FAIL: " + e; break; }
                if (!next) break;
                yield return run.Current;
            }
            File.WriteAllText("Temp/DeliveryTabPlaytest.txt", report); Debug.Log(report);
        }
        FactoryUpgrade Get(UpgradeEffect effect) => session.upgrades.First(u => u && u.effect == effect);
        // Renders only the target (moved to layer 31 for the shot) so walls and the truck cannot block the view.
        static void Capture(Transform target, float distance, string file)
        {
            var layers = new System.Collections.Generic.Dictionary<Transform, int>();
            foreach (var t in target.GetComponentsInChildren<Transform>(true)) { layers[t] = t.gameObject.layer; t.gameObject.layer = 31; }
            var go = new GameObject("Delivery check camera");
            var cam = go.AddComponent<Camera>();
            var light = new GameObject("Delivery check light").AddComponent<Light>();
            var rt = new RenderTexture(640, 480, 24);
            var tex = new Texture2D(640, 480, TextureFormat.RGB24, false);
            try
            {
                light.type = LightType.Directional; light.intensity = 1.2f; light.cullingMask = 1 << 31; light.transform.rotation = Quaternion.Euler(40, -30, 0);
                cam.targetTexture = rt; cam.cullingMask = 1 << 31; cam.clearFlags = CameraClearFlags.SolidColor; cam.backgroundColor = new Color(.12f, .16f, .25f);
                cam.fieldOfView = 35; cam.nearClipPlane = .02f;
                var bounds = target.GetComponentsInChildren<Renderer>().Where(r => r.enabled).Select(r => r.bounds).Aggregate((a, b) => { a.Encapsulate(b); return a; });
                go.transform.position = bounds.center + (target.forward + Vector3.up * .3f).normalized * distance;
                go.transform.LookAt(bounds.center);
                cam.Render();
                RenderTexture.active = rt; tex.ReadPixels(new Rect(0, 0, 640, 480), 0, 0); tex.Apply(); RenderTexture.active = null;
                File.WriteAllBytes(file, tex.EncodeToPNG());
            }
            finally
            {
                foreach (var pair in layers) if (pair.Key) pair.Key.gameObject.layer = pair.Value;
                Destroy(go); Destroy(light.gameObject); Destroy(rt); Destroy(tex);
            }
        }
        IEnumerator Run()
        {
            yield return null;
            Directory.CreateDirectory("Temp/DeliveryTab");
            var levels = (System.Collections.IDictionary)typeof(FactorySession).GetField("levels", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance).GetValue(session);
            levels.Clear();
            typeof(FactorySession).GetProperty("Money").SetValue(session, 1000);
            while (session.Phase != ShiftPhase.Upgrades) yield return null;
            var screen = FindFirstObjectByType<FactoryUpgradeScreen>();
            screen.SelectCategory(FactoryUpgradeScreen.Category.Delivery);
            yield return new WaitForSecondsRealtime(.2f);
            ScreenCapture.CaptureScreenshot("Temp/DeliveryTab/DeliveryTab.png");
            yield return new WaitForSecondsRealtime(.2f);
            Check(session.upgrades.Count(u => u && FactoryUpgradeScreen.CategoryFor(u.effect) == FactoryUpgradeScreen.Category.Delivery) == 5, "Delivery tab: Slaughter Capacity, More Creatures, Longer Shift, Shiny Creatures, New Creature");
            Check(session.UnlockedCreatureTypes == 2, "Fresh save: only the 1st and 2nd creatures are delivered");
            Check(session.Buy(Get(UpgradeEffect.CreatureTypes)) && session.UnlockedCreatureTypes == 3, "New Creature level 1 unlocks the 3rd creature");
            Check(session.CanValue(0, false) == 1 && session.CanValue(2, false) > 1, "The new creature's cans are worth more ($" + session.CanValue(2, false) + ")");

            Check(session.CreatureLimit == session.shiftCreatureLimit && Mathf.Approximately(session.ShiftSeconds, session.shiftSeconds) && session.ShinyChance == 0, "Nothing bought: base creatures, base shift, no shiny");
            int baseCreatures = session.shiftCreatureLimit; float baseShift = session.shiftSeconds;
            Check(session.Buy(Get(UpgradeEffect.CreatureCount)) && session.CreatureLimit == baseCreatures + 4, "More Creatures: +4 creatures per shift");
            Check(session.Buy(Get(UpgradeEffect.ShiftTime)) && Mathf.Approximately(session.ShiftSeconds, baseShift + 20), "Longer Shift: +20 seconds");
            Check(session.Buy(Get(UpgradeEffect.ShinyChance)) && Mathf.Approximately(session.ShinyChance, .05f), "Shiny Creatures level 1: 5% chance");
            session.Buy(Get(UpgradeEffect.ShinyChance)); session.Buy(Get(UpgradeEffect.ShinyChance));
            Check(Mathf.Approximately(session.ShinyChance, .15f), "Shiny Creatures level 3: 15% chance");
            screen.SelectCategory(FactoryUpgradeScreen.Category.Delivery);
            yield return new WaitForSecondsRealtime(.2f);
            ScreenCapture.CaptureScreenshot("Temp/DeliveryTab/DeliveryBought.png");
            yield return new WaitForSecondsRealtime(.2f);

            // Shift starts with the longer timer.
            session.NextShiftButton();
            Check(session.Remaining > baseShift, "Lift timer already shows the longer shift");
            float wait = Time.realtimeSinceStartup + 25;
            while (session.player.input.Blocked && Time.realtimeSinceStartup < wait) yield return null;
            var outside = session.elevator.position + Vector3.forward * 4;
            session.player.transform.position = outside; session.player.GetComponent<Rigidbody>().position = outside;
            while (session.Phase != ShiftPhase.Working && Time.realtimeSinceStartup < wait) yield return null;
            Check(session.Phase == ShiftPhase.Working && session.Remaining > baseShift, "Shift timer starts at the upgraded length (" + session.Remaining.ToString("0") + "s)");
            for (int i = 0; i < 3; i++) { session.SpawnWave(); yield return new WaitForSeconds(.2f); }
            var types = FindObjectsByType<FactoryCreature>(FindObjectsSortMode.None).Where(c => c.isActiveAndEnabled).Select(c => c.TypeIndex).Distinct().ToArray();
            Check(types.Length > 0 && types.All(t => t < session.UnlockedCreatureTypes), "Only unlocked creature types arrive (" + string.Join(",", types) + ")");

            // Shiny creature look.
            session.SpawnWave();
            yield return new WaitForSeconds(.5f);
            var creature = FindObjectsByType<FactoryCreature>(FindObjectsSortMode.None).FirstOrDefault(c => c.isActiveAndEnabled && c.Health > 0);
            Check(creature, "A creature is in the factory");
            var body = creature.GetComponentInChildren<SkinnedMeshRenderer>();
            creature.SetShiny(true);
            Check(session.shinyCreatureMaterial && body.sharedMaterials.Contains(session.shinyCreatureMaterial), "Shiny creature gets the glow layer on top of its own material");
            yield return null;
            Capture(creature.transform, 2.2f, "Temp/DeliveryTab/CreatureShiny.png");
            creature.SetShiny(false);
            Check(!body.sharedMaterials.Contains(session.shinyCreatureMaterial), "Glow layer removed when not shiny");
            yield return null;
            Capture(creature.transform, 2.2f, "Temp/DeliveryTab/CreatureNormal.png");

            // Shiny meat -> glowing can -> $5.
            var can = session.SpawnCan(1 | FactorySession.ShinyMeat);
            Check(can.TryGetComponent<FactoryCanSkin>(out var skin) && skin.Shiny && skin.Variant == 1, "Shiny meat makes a glowing can with the creature's own label");
            var canRenderer = can.GetComponentsInChildren<MeshRenderer>().First(r => r.enabled);
            Check(canRenderer.sharedMaterials.Contains(session.shinyCanMaterial), "Shiny can gets the glow layer");
            var plain = session.SpawnCan(1);
            Check(plain.GetComponent<FactoryCanSkin>().Shiny == false && !plain.GetComponentsInChildren<MeshRenderer>().Any(r => r.sharedMaterials.Contains(session.shinyCanMaterial)), "Normal meat makes a normal can (pooled can reset)");
            yield return new WaitForSeconds(.3f);
            Capture(can.transform, .55f, "Temp/DeliveryTab/CanShiny.png");
            Capture(plain.transform, .55f, "Temp/DeliveryTab/CanNormal.png");
            var seller = FindObjectsByType<FactoryReceiver>(FindObjectsSortMode.None).First(r => r.sellsCans);
            int money = session.Money;
            yield return new WaitForSeconds(.2f);
            Check(seller.Accept(can) && session.Money == money + session.CanValue(1, true), "Selling the shiny can pays " + session.shinyCanMultiplier + "x ($" + session.CanValue(1, true) + ")");
            money = session.Money;
            Check(seller.Accept(plain) && session.Money == money + 1, "Selling a normal can pays $1");
            var third = session.SpawnCan(2);
            yield return new WaitForSeconds(.2f);
            money = session.Money;
            Check(seller.Accept(third) && session.Money == money + session.CanValue(2, false), "A 3rd-creature can sells for $" + session.CanValue(2, false));
        }
    }
}
#endif
