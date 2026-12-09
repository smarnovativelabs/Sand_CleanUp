#if UNITY_EDITOR
using System;
using System.Collections;
using System.IO;
using System.Linq;
using UnityEngine;
namespace CanEmAll.Editor
{
    /// <summary>Create Temp/RunProductionTabPlaytest.flag and enter Play Mode (Can_Em_All scene): checks the Production tab upgrades
    /// (Two for One, Triple Trouble, Processing Speed, Shiny Cans, Copy Can, Double Dip, Premium Cans).
    /// Frames in Temp/ProductionTab, log in Temp/ProductionTabPlaytest.txt.</summary>
    public sealed class FactoryProductionTabPlaytest : MonoBehaviour
    {
        FactorySession session;
        string report = "";
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Launch()
        {
            const string flag = "Temp/RunProductionTabPlaytest.flag";
            if (!File.Exists(flag)) return;
            File.Delete(flag);
            var s = FindFirstObjectByType<FactorySession>(); if (!s) return;
            s.PersistProgress = false; typeof(FactorySession).GetProperty("Day").SetValue(s, 2);
            var test = new GameObject("Production tab check").AddComponent<FactoryProductionTabPlaytest>();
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
            File.WriteAllText("Temp/ProductionTabPlaytest.txt", report); Debug.Log(report);
        }
        FactoryUpgrade Get(string id) => session.upgrades.First(u => u && u.id == id);
        IEnumerator Run()
        {
            yield return null;
            Directory.CreateDirectory("Temp/ProductionTab");
            ((System.Collections.IDictionary)typeof(FactorySession).GetField("levels", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance).GetValue(session)).Clear();
            typeof(FactorySession).GetProperty("Money").SetValue(session, 5000);
            while (session.Phase != ShiftPhase.Upgrades) yield return null;
            var screen = FindFirstObjectByType<FactoryUpgradeScreen>();
            screen.SelectCategory(FactoryUpgradeScreen.Category.Production);
            yield return new WaitForSecondsRealtime(.2f);
            ScreenCapture.CaptureScreenshot("Temp/ProductionTab/Production1.png");
            yield return new WaitForSecondsRealtime(.2f);
            if (screen.PageCount > 1) { screen.NextPage(); yield return new WaitForSecondsRealtime(.2f); ScreenCapture.CaptureScreenshot("Temp/ProductionTab/Production2.png"); yield return new WaitForSecondsRealtime(.2f); }
            int count = session.upgrades.Count(u => u && FactoryUpgradeScreen.CategoryFor(u.effect) == FactoryUpgradeScreen.Category.Production);
            Check(count == 7, "Production tab has 7 upgrades (" + count + ")");

            // Cans per creature.
            Check(!session.CanBuy(Get("TripleTrouble")), "Triple Trouble needs Two for One first");
            session.Buy(Get("Damage")); // Two for One needs Steel Fist (existing chain)
            Check(session.Buy(Get("CanYield")) && session.Buy(Get("TripleTrouble")) && Mathf.RoundToInt(session.Value(UpgradeEffect.CanYield)) == 2, "Two for One + Triple Trouble: 3 cans per creature");

            // Premium Cans.
            Check(session.CanValue(0, false) == 1, "Base can sells for $1");
            Check(session.Buy(Get("CanValueBonus")) && session.CanValue(0, false) == 2 && session.CanValue(0, true) == 10, "Premium Cans level 1: every can worth x2 (shiny x10)");

            // Shiny Cans / Copy Can / Double Dip at max level.
            foreach (var id in new[] { "ShinyCanChance", "CopyCanChance", "DoubleDipChance" })
                for (int i = 0; i < 3; i++) Check(session.Buy(Get(id)), "Buy " + id + " level " + (i + 1));
            Check(Mathf.Approximately(session.Value(UpgradeEffect.ShinyCanChance), .06f) && Mathf.Approximately(session.Value(UpgradeEffect.CopyCanChance), .15f) && Mathf.Approximately(session.Value(UpgradeEffect.DoubleDipChance), .15f),
                "Max chances: shiny can 6%, copy can 15%, double dip 15%");

            // Machine output with those chances (seeded so the run is repeatable).
            UnityEngine.Random.InitState(12345);
            int before = session.ActiveCans; int shiny = 0, made = 0;
            for (int i = 0; i < 120; i++)
            {
                int was = session.ActiveCans;
                session.ProduceCan(0);
                made += session.ActiveCans - was;
            }
            shiny = FindObjectsByType<FactoryCanSkin>(FindObjectsSortMode.None).Count(s => s.isActiveAndEnabled && s.Shiny);
            Check(made > 120, "Copy Can: 120 machine cycles made " + made + " cans");
            Check(shiny > 0, "Shiny Cans: " + shiny + " shiny cans came out of the machine");
            int doubled = 0; int money = session.Money;
            for (int i = 0; i < 100; i++) { session.SellCan(false, 0); if (session.LastSaleDoubled) doubled++; }
            Check(doubled > 0 && session.Money == money + (100 + doubled) * 2, "Double Dip: " + doubled + "/100 sales paid double (with Premium x2)");
            screen.SelectCategory(FactoryUpgradeScreen.Category.Production);
            yield return new WaitForSecondsRealtime(.2f);
            ScreenCapture.CaptureScreenshot("Temp/ProductionTab/ProductionBought.png");
            yield return new WaitForSecondsRealtime(.3f);
        }
    }
}
#endif
