#if UNITY_EDITOR
using System;
using System.Collections;
using System.IO;
using System.Linq;
using UnityEngine;

namespace CanEmAll.Editor
{
    public sealed class FactoryTutorialPlaytest : MonoBehaviour
    {
        const string Report = "Temp/TutorialPlaytest.txt";
        FactorySession session;
        FactoryTutorial tutorial;
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Launch()
        {
            if (!File.Exists("Temp/RunTutorialPlaytest.flag")) return;
            File.Delete("Temp/RunTutorialPlaytest.flag");
            var s = FindFirstObjectByType<FactorySession>(); s.PersistProgress = false;
            var t = new GameObject("Tutorial verification").AddComponent<FactoryTutorialPlaytest>(); t.session = s;
            File.WriteAllText(Report, ""); t.StartCoroutine(t.Guard());
        }
        void Check(bool ok, string message)
        {
            File.AppendAllText(Report, (ok ? "PASS: " : "FAIL: ") + message + "\n");
            if (!ok) throw new Exception(message);
        }
        IEnumerator Guard()
        {
            var run = Run();
            while (true)
            {
                bool more; try { more = run.MoveNext(); }
                catch (Exception e) { File.AppendAllText(Report, e.ToString()); break; }
                if (!more) break; yield return run.Current;
            }
        }
        void Move(Vector3 position)
        {
            var p = session.player; p.transform.position = position; p.GetComponent<Rigidbody>().position = position;
            p.GetComponent<Rigidbody>().linearVelocity = Vector3.zero; Physics.SyncTransforms();
        }
        IEnumerator Run()
        {
            yield return new WaitForSecondsRealtime(1);
            tutorial = session.Tutorial; tutorial.Begin(); session.processSeconds = 1; session.shiftSeconds = 60; session.waveInterval = .5f;
            session.NextShiftButton(); yield return new WaitForSeconds(6);
            Move(session.elevator.position + Vector3.forward * 4); yield return new WaitForSeconds(.5f);
            Check(session.Phase == ShiftPhase.Working && tutorial.Current == FactoryTutorial.Step.Explore, "Tutorial begins after lift exit");
            var equipment = FindFirstObjectByType<FactoryWeaponSelection>();
            Check(!equipment.batButton.interactable && !equipment.vacuumButton.interactable, "Bat and vacuum buttons disabled during tutorial");
            session.player.bat.Select(true); session.player.vacuum.Select(true); equipment.NextWeapon();
            Check(!session.player.bat.Selected && !session.player.vacuum.Selected, "Direct selection and weapon cycling cannot bypass tutorial lock");
            float remaining = session.Remaining;
            yield return new WaitForSeconds(1);
            Check(Mathf.Approximately(remaining, session.Remaining) && Time.timeScale == 1, "Timer held while gameplay keeps running");
            Check(session.DeliveredThisShift == 0, "Truck waits until move/look lesson is complete");
            ScreenCapture.CaptureScreenshot("Temp/Tutorial-Explore.png");
            yield return new WaitForSecondsRealtime(.3f);
            var p = session.player;
            var cameraControl = p.view.GetComponent<RFPSFull.CameraControl>(); cameraControl.enabled = false;
            var look = p.view.GetComponentInParent<RFPSFull.SmoothMouseLook>(); look.enabled = false;
            Move(p.transform.position + Vector3.right * 2);
            yield return null; yield return null;
            Check(tutorial.Current == FactoryTutorial.Step.Look, "Joystick movement opens separate camera swipe lesson");
            yield return new WaitForSeconds(.4f);
            Check(tutorial.Current == FactoryTutorial.Step.Look && session.DeliveredThisShift == 0, "Swipe lesson waits for camera rotation and holds delivery");
            var hand = tutorial.transform.Find("Playable Tutorial/Safe Area/Animated Hand Pointer") as RectTransform;
            Vector2 handPosition = hand.anchoredPosition;
            yield return new WaitForSeconds(.3f);
            Check(hand.gameObject.activeInHierarchy && Vector2.Distance(handPosition, hand.anchoredPosition) > 1, "Hand animates a swipe during camera lesson");
            ScreenCapture.CaptureScreenshot("Temp/Tutorial-Swipe.png");
            yield return new WaitForSecondsRealtime(.3f);
            p.view.transform.rotation = Quaternion.Euler(0, 80, 0) * p.view.transform.rotation;
            yield return null; yield return null;
            Check(tutorial.Current == FactoryTutorial.Step.Delivery, "Camera rotation completes swipe lesson");
            float deadline = Time.unscaledTime + 15;
            while (tutorial.Current != FactoryTutorial.Step.Approach && Time.unscaledTime < deadline) yield return null;
            Check(tutorial.Current == FactoryTutorial.Step.Approach && session.DeliveredThisShift == 1, "Exactly one creature arrives and opens approach lesson");
            yield return new WaitForSeconds(2);
            Check(session.DeliveredThisShift == 1 && session.ActiveCreatures == 1, "Further deliveries held");
            var c = tutorial.TargetCreature; var item = c.GetComponent<FactoryItem>();
            Check(tutorial.Current == FactoryTutorial.Step.Approach, "Distant creature keeps approach lesson active");
            Move(c.transform.position + Vector3.back * 1.1f);
            yield return null; yield return null;
            Check(tutorial.Current == FactoryTutorial.Step.Knockout, "Getting close opens separate punch lesson");
            yield return new WaitForSecondsRealtime(.2f);
            ScreenCapture.CaptureScreenshot("Temp/Tutorial-Punch.png");
            yield return new WaitForSecondsRealtime(.2f);
            c.Hit(1, Vector3.forward); yield return null;
            Check(c.Health == 0 && tutorial.Current == FactoryTutorial.Step.Pickup, "One ordinary hit knocks out tutorial creature and unlocks pickup");
            Move(p.transform.position + Vector3.back * 6);
            yield return new WaitForSecondsRealtime(.3f);
            var hud = FindFirstObjectByType<FactoryHUD>();
            Check(Vector3.Distance(p.transform.position, item.transform.position) > 4 && hud.grab.interactable, "Tutorial pick button enabled outside normal range");
            hud.grab.onClick.Invoke(); yield return null; yield return null;
            Check(p.Held == item, "Pick button retrieves distant tutorial creature");
            Check(tutorial.Current == FactoryTutorial.Step.ApproachGrinder, "Pickup opens approach-grinder lesson before throw");
            yield return new WaitForSecondsRealtime(.3f);
            Check(tutorial.Current == FactoryTutorial.Step.ApproachGrinder, "Throw lesson waits while far from grinder");
            var grinder = FindObjectsByType<FactoryReceiver>(FindObjectsSortMode.None).First(r => !r.sellsCans);
            var nearGrinder = grinder.transform.position + Vector3.right * 2.5f;
            nearGrinder.y = p.transform.position.y;
            Move(nearGrinder); yield return null; yield return null;
            Check(tutorial.Current == FactoryTutorial.Step.Grinder, "Approaching grinder unlocks throw hint");
            yield return new WaitForSecondsRealtime(.25f);
            ScreenCapture.CaptureScreenshot("Temp/Tutorial-Grinder.png");
            yield return new WaitForSecondsRealtime(.3f);
            p.Throw();
            Vector3 delta = new Vector3(-6.14f, -.4f, 11.12f) - item.transform.position;
            foreach (var body in item.GetComponentsInChildren<Rigidbody>()) { body.position += delta; body.linearVelocity = Vector3.down; }
            Physics.SyncTransforms(); grinder.Accept(item);
            deadline = Time.unscaledTime + 22;
            while (tutorial.Current != FactoryTutorial.Step.Collect && Time.unscaledTime < deadline) yield return null;
            Check(tutorial.Current == FactoryTutorial.Step.Collect && session.Processed > 0, "Real crushing and processing unlock can collection");
            var can = FindObjectsByType<FactoryItem>(FindObjectsSortMode.None).First(i => i.kind == FactoryItemKind.Can && !i.Consumed);
            Check(p.Pick(can), "Collect finished can"); yield return null;
            Check(tutorial.Current == FactoryTutorial.Step.ApproachSales, "Can pickup opens approach-sales lesson");
            yield return new WaitForSeconds(.3f);
            Check(tutorial.Current == FactoryTutorial.Step.ApproachSales, "Sell hint waits until near funnel");
            var sales = FindObjectsByType<FactoryReceiver>(FindObjectsSortMode.None).First(r => r.sellsCans);
            var salesBounds = sales.GetComponent<Collider>().bounds;
            Move(new Vector3(salesBounds.min.x - 1, p.transform.position.y, salesBounds.center.z));
            yield return null; yield return null;
            Check(tutorial.Current == FactoryTutorial.Step.Sell, "Near sales funnel unlocks drop/throw hint");
            p.Drop();
            Check(sales.Accept(can), "Sell tutorial can"); yield return null;
            Check(tutorial.Current == FactoryTutorial.Step.Celebrate, "Successful sale shows celebration");
            yield return new WaitForSeconds(2.3f);
            Check(tutorial.Current == FactoryTutorial.Step.Return && session.Phase == ShiftPhase.Closing, "Sale ends training shift and recalls lift");
            deadline = Time.unscaledTime + 12;
            while (session.LiftDoorOpen < .99f && Time.unscaledTime < deadline) yield return null;
            Move(session.elevator.position);
            deadline = Time.unscaledTime + 12;
            while (tutorial.Current != FactoryTutorial.Step.Upgrade && Time.unscaledTime < deadline) yield return null;
            yield return null; yield return null;
            Check(session.Phase == ShiftPhase.Upgrades && tutorial.Current == FactoryTutorial.Step.Upgrade, "Lift return opens upgrade lesson");
            Check(tutorial.SuggestedUpgrade && session.CanBuy(tutorial.SuggestedUpgrade), "Suggested first upgrade is affordable");
            yield return new WaitForSecondsRealtime(.25f);
            var continueButton = hud.upgradePanel.GetComponentsInChildren<UnityEngine.UI.Button>(true).First(b => b.name == "Next Shift");
            Check(!continueButton.interactable, "Continue disabled until upgrade purchase");
            session.NextShiftButton();
            Check(session.Phase == ShiftPhase.Upgrades, "Continue action cannot bypass upgrade lesson");
            Check(!tutorial.transform.Find("Playable Tutorial/Safe Area/Instruction/SKIP").gameObject.activeSelf, "Skip hidden during last step");
            ScreenCapture.CaptureScreenshot("Temp/Tutorial-UpgradeCategory.png");
            yield return new WaitForSecondsRealtime(.3f);
            var screen = hud.upgradeScreenView;
            var category = FactoryUpgradeScreen.CategoryFor(tutorial.SuggestedUpgrade.effect);
            screen.categoryButtons[(int)category].onClick.Invoke();
            yield return new WaitForSecondsRealtime(.3f);
            Check(screen.SelectedCategory == category, "Category click opens suggested upgrade group");
            var purchaseButton = screen.RevealUpgrade(tutorial.SuggestedUpgrade);
            Check(purchaseButton && purchaseButton.gameObject.activeInHierarchy && purchaseButton.interactable, "Suggested upgrade is visible and purchasable in new layout");
            ScreenCapture.CaptureScreenshot("Temp/Tutorial-Upgrade.png");
            yield return new WaitForSecondsRealtime(.3f);
            if (File.Exists("Temp/RunTutorialResolutionTest.flag"))
            {
                File.Delete("Temp/RunTutorialResolutionTest.flag");
                var assembly = typeof(UnityEditor.Editor).Assembly;
                var viewType = assembly.GetType("UnityEditor.GameView");
                var view = UnityEditor.EditorWindow.GetWindow(viewType);
                var flags = System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance;
                var selected = viewType.GetProperty("selectedSizeIndex", flags);
                int oldIndex = (int)selected.GetValue(view);
                var sizesType = assembly.GetType("UnityEditor.GameViewSizes");
                var singleton = typeof(UnityEditor.ScriptableSingleton<>).MakeGenericType(sizesType);
                var sizes = singleton.GetProperty("instance").GetValue(null);
                var groupType = sizesType.GetProperty("currentGroupType", flags).GetValue(sizes);
                var group = sizesType.GetMethod("GetGroup").Invoke(sizes, new[] { groupType });
                var sizeType = assembly.GetType("UnityEditor.GameViewSize");
                var kind = assembly.GetType("UnityEditor.GameViewSizeType");
                var constructor = sizeType.GetConstructor(flags, null, new[] { kind, typeof(int), typeof(int), typeof(string) }, null);
                try
                {
                    foreach (var resolution in new[] { new Vector2Int(2732,2048), new Vector2Int(2688,1242), new Vector2Int(2208,1242), new Vector2Int(2400,1080), new Vector2Int(926,428), new Vector2Int(1852,856), new Vector2Int(1080,2400), new Vector2Int(2048,2732), new Vector2Int(1242,2688), new Vector2Int(1242,2208), new Vector2Int(428,926), new Vector2Int(856,1852) })
                    {
                        var size = constructor.Invoke(new object[] { Enum.ToObject(kind, 1), resolution.x, resolution.y, "Tutorial QA" });
                        group.GetType().GetMethod("AddCustomSize").Invoke(group, new[] { size });
                        int index = (int)group.GetType().GetMethod("GetTotalCount").Invoke(group, null) - 1;
                        selected.SetValue(view, index);
                        yield return new WaitForSecondsRealtime(.6f);
                        Check(Screen.width == resolution.x && Screen.height == resolution.y, "Render resolution " + resolution);
                        var corners = new Vector3[4]; screen.layout.GetWorldCorners(corners);
                        var rootCanvas = screen.GetComponentInParent<Canvas>();
                        var camera = rootCanvas.renderMode == RenderMode.ScreenSpaceOverlay ? null : rootCanvas.worldCamera;
                        var lo = RectTransformUtility.WorldToScreenPoint(camera,corners[0]);
                        var hi = RectTransformUtility.WorldToScreenPoint(camera,corners[2]);
                        Check(lo.x >= Screen.safeArea.xMin - 2 && hi.x <= Screen.safeArea.xMax + 2 && lo.y >= Screen.safeArea.yMin - 2, "Upgrade layout fits safe area " + resolution);
                        Check(hi.y <= tutorial.UpgradeHintBottomScreenY + 2, "Upgrade layout stays below tutorial hint " + resolution);
                        ScreenCapture.CaptureScreenshot("Temp/Tutorial-" + resolution.x + "x" + resolution.y + ".png");
                        yield return new WaitForSecondsRealtime(.3f);
                    }
                }
                finally { selected.SetValue(view, oldIndex); }
                yield return new WaitForSecondsRealtime(.3f);
            }
            int levelBefore = session.Level(tutorial.SuggestedUpgrade);
            purchaseButton.onClick.Invoke();
            Check(session.Level(tutorial.SuggestedUpgrade) == levelBefore + 1, "New upgrade card button purchases suggested upgrade");
            Check(!tutorial.Active && tutorial.Current == FactoryTutorial.Step.Complete, "Only successful purchase completes tutorial");
            Check(continueButton.interactable, "Successful purchase re-enables Continue");
            tutorial.Begin(); tutorial.Skip();
            Check(!tutorial.Active && !tutorial.HoldTimer, "Skip releases tutorial restrictions");
            session.NextShiftButton(); yield return new WaitForSeconds(6);
            Move(session.elevator.position + Vector3.forward * 4); yield return new WaitForSeconds(.5f);
            remaining = session.Remaining; yield return new WaitForSeconds(.5f);
            Check(session.Remaining < remaining, "Normal shift countdown resumes after skip");
            Check(equipment.batButton.interactable && equipment.vacuumButton.interactable, "Equipment buttons enabled after tutorial skip");
            session.player.bat.Select(true);
            Check(session.player.bat.Selected, "Bat usable after tutorial");
            session.player.vacuum.Select(true);
            Check(session.player.vacuum.Selected, "Vacuum usable after tutorial");
            tutorial.Begin(); yield return null; yield return null;
            Check(!session.player.bat.Selected && !session.player.vacuum.Selected, "Tutorial replay returns equipped weapon to fists");
            tutorial.Skip();
            var keys = new[] { FactoryTutorial.DoneKey, FactoryTutorial.ReplayKey };
            var previous = keys.Select(k => PlayerPrefs.HasKey(k) ? PlayerPrefs.GetInt(k) : -1).ToArray();
            try
            {
                tutorial.Begin(); session.PersistProgress = true; tutorial.Skip(); session.PersistProgress = false;
                Check(PlayerPrefs.GetInt(FactoryTutorial.DoneKey) == 2, "Skip state saved independently of game progress");
                var root = new GameObject("Test settings", typeof(RectTransform));
                FactoryTutorial.AddReplayButton(root.transform); FactoryTutorial.AddReplayButton(root.transform);
                var buttons = root.GetComponentsInChildren<UnityEngine.UI.Button>();
                Check(buttons.Length == 1, "Settings replay button is not duplicated");
                buttons[0].onClick.Invoke(); Check(PlayerPrefs.GetInt(FactoryTutorial.ReplayKey) == 1, "Replay queued from settings");
                session.PersistProgress = true; tutorial.TryStartRequested(); session.PersistProgress = false;
                Check(tutorial.Active && !PlayerPrefs.HasKey(FactoryTutorial.ReplayKey), "Queued replay starts and clears its request");
                tutorial.Skip(); Destroy(root);
            }
            finally
            {
                session.PersistProgress = false;
                for (int i = 0; i < keys.Length; i++) if (previous[i] < 0) PlayerPrefs.DeleteKey(keys[i]); else PlayerPrefs.SetInt(keys[i], previous[i]);
                PlayerPrefs.Save();
            }
            File.AppendAllText(Report, "COMPLETE\n");
        }
    }
}
#endif
