#if UNITY_EDITOR
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace CanEmAll.Editor
{
    /// <summary>Create Temp/RunTrialPickupsPlaytest.flag and enter Play Mode (Can_Em_All scene) to verify
    /// all 4 locked-weapon pickup points, shift randomization, icon bounce, BillBoard, and hover RV panel.</summary>
    public sealed class FactoryTrialPickupsPlaytest : MonoBehaviour
    {
        FactorySession session;
        string report = "";

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Launch()
        {
            const string flag = "Temp/RunTrialPickupsPlaytest.flag";
            if (!File.Exists(flag)) return;
            File.Delete(flag);
            var s = FindFirstObjectByType<FactorySession>();
            if (!s) return;
            s.PersistProgress = false;
            var test = new GameObject("Trial pickups check").AddComponent<FactoryTrialPickupsPlaytest>();
            test.session = s;
            test.StartCoroutine(test.Guarded());
        }

        void Check(bool value, string message)
        {
            if (!value) throw new Exception(message);
            report += "PASS: " + message + "\n";
        }

        IEnumerator Guarded()
        {
            var run = Run();
            while (true)
            {
                bool next;
                try { next = run.MoveNext(); }
                catch (Exception e) { report += "FAIL: " + e + "\n"; break; }
                if (!next) break;
                yield return run.Current;
            }
            File.WriteAllText("Temp/TrialPickupsPlaytest.txt", report);
            Debug.Log(report);
            UnityEditor.EditorApplication.isPlaying = false;
        }

        static object Field(object o, string name) =>
            o.GetType().GetField(name, System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Instance).GetValue(o);

        IEnumerator Run()
        {
            yield return null;
            var levels = (IDictionary)Field(session, "levels");
            var trials = (IDictionary)Field(session, "trialWeapons");
            levels.Clear();
            trials.Clear();
            session.unlockAllWeapons = false;

            if (session.Tutorial && session.Tutorial.Active)
                session.Tutorial.Skip();

            if (session.Phase == ShiftPhase.Upgrades)
                session.StartShift();

            float deadline = Time.realtimeSinceStartup + 15f;
            while (session.Phase == ShiftPhase.LiftTravel && Time.realtimeSinceStartup < deadline)
                yield return null;

            var player = session.player;
            var outside = session.elevator.position + Vector3.forward * 4f;
            player.transform.position = outside;
            if (player.TryGetComponent<Rigidbody>(out var rb)) rb.position = outside;

            while ((session.Phase != ShiftPhase.Working || player.input.Blocked) && Time.realtimeSinceStartup < deadline)
                yield return null;
            yield return null;

            Check(session.Phase == ShiftPhase.Working, "Entered Working phase");

            var mgr = FindFirstObjectByType<FactoryTrialPickupManager>();
            Check(mgr != null, "FactoryTrialPickupManager present");

            // Force clean 4-locked state for Day 1 test
            levels.Clear();
            trials.Clear();
            mgr.RefreshPickupsForShift();
            yield return null;

            var pickups4 = FindObjectsByType<FactoryTrialPickup>(FindObjectsSortMode.None);
            Check(pickups4.Length == 4, $"4 locked weapons -> 4 active points (got {pickups4.Length})");
            var distinct4 = new HashSet<UpgradeEffect>();
            foreach (var p in pickups4) distinct4.Add(p.weapon);
            Check(distinct4.Count == 4, "All 4 spawned weapons are distinct");

            // Verify BillBoard & Icon Bounce over ~0.6s (track min/max Y)
            var first = pickups4[0];
            var bb = first.GetComponentInChildren<BillBoard>(true);
            Check(bb != null && bb.targetCam != null, "BillBoard resolved camera cleanly");
            Check(first.iconTransform != null, "Icon Canvas transform wired");
            float minY = float.MaxValue, maxY = float.MinValue;
            float endSample = Time.time + 0.6f;
            while (Time.time < endSample)
            {
                float y = first.iconTransform.localPosition.y;
                if (y < minY) minY = y;
                if (y > maxY) maxY = y;
                yield return null;
            }
            Check(maxY - minY > 0.08f, $"Icon bounced vertically (range {minY:F3}..{maxY:F3})");

            // Place player 2.4m along -cameraForward from the pickup so SmoothMouseLook naturally faces it
            Vector3 flatFwd = player.view ? Vector3.ProjectOnPlane(player.view.transform.forward, Vector3.up).normalized : Vector3.forward;
            if (flatFwd.sqrMagnitude < 0.01f) flatFwd = Vector3.forward;
            Vector3 viewPos = first.transform.position - flatFwd * 2.4f;
            viewPos.y = first.transform.position.y + 0.05f;
            float moveDeadline = Time.realtimeSinceStartup + 3f;
            while (Time.realtimeSinceStartup < moveDeadline)
            {
                player.transform.position = viewPos;
                if (rb) { rb.position = viewPos; rb.linearVelocity = Vector3.zero; }
                Physics.SyncTransforms();
                if (player.view && Vector3.Distance(new Vector3(player.view.transform.position.x, 0, player.view.transform.position.z), new Vector3(viewPos.x, 0, viewPos.z)) < 0.4f)
                    break;
                yield return null;
            }
            yield return null;
            yield return null;

            var hud = FindFirstObjectByType<FactoryHUD>();
            var panelT = mgr.hoverPanel ? mgr.hoverPanel.transform : hud ? hud.transform.Find("TrialWeaponHoverPanel") : null;
            if (panelT == null || !panelT.gameObject.activeSelf)
            {
                var ray = new Ray(player.view.transform.position, player.view.transform.forward);
                var allHits = Physics.RaycastAll(ray, mgr.hoverDistance, FactoryBarrierLayer.QueryMask, QueryTriggerInteraction.Collide);
                string hitDesc = "";
                foreach (var h in allHits) hitDesc += $"[{h.collider.name} d={h.distance:F2} trig={h.collider.isTrigger}], ";
                Debug.LogWarning($"Hover debug: camPos={player.view.transform.position}, camFwd={player.view.transform.forward}, pickupPos={first.transform.position}, colBounds={first.GetComponent<BoxCollider>()?.bounds}, blocked={player.input.Blocked}, tutLock={player.TutorialEquipmentLocked}, hoverDist={mgr.hoverDistance}, hits={hitDesc}");
            }
            Check(panelT != null && panelT.gameObject.activeSelf, "Hover panel shown when aiming at pickup");
            var title = panelT.Find("Title")?.GetComponent<TextMeshProUGUI>()?.text;
            var desc = panelT.Find("Description")?.GetComponent<TextMeshProUGUI>()?.text;
            var iconImg = panelT.Find("WeaponIcon")?.GetComponent<Image>();
            Check(title == "Watch AD", $"Hover title is '{title}'");
            Check(desc == "Try this for Free for 2 Shifts", $"Hover description is '{desc}'");
            Check(iconImg != null && iconImg.enabled && iconImg.sprite != null, $"Hover weapon icon shown ({iconImg?.sprite?.name})");
            Check(mgr.hoverWatchButton != null && mgr.hoverWatchButton.onClick != null, "Panel button wired");
            Check(mgr.hoverTryItButton != null && mgr.hoverTryItButton.targetGraphic != null && mgr.hoverTryItButton.targetGraphic.raycastTarget, "Try It button wired with raycastTarget enabled");

            ScreenCapture.CaptureScreenshot("Temp/TrialPickupsTest.png");
            yield return new WaitForSeconds(0.2f);

            // Unlock 2 of the 7 weapons -> 5 locked (knife, uzi, AK47, shotgun, flamethrower) -> 4 active points (at most 4)
            session.GrantWeaponTrial(UpgradeEffect.UnlockBat);
            session.GrantWeaponTrial(UpgradeEffect.UnlockPistol);
            mgr.RefreshPickupsForShift();
            yield return null;
            var pickups2 = FindObjectsByType<FactoryTrialPickup>(FindObjectsSortMode.None);
            Check(pickups2.Length == 4, $"4 locked weapons -> 4 active points (got {pickups2.Length})");

            // Unlock all but the flamethrower -> 1 active point (the flamethrower) chosen randomly across refreshes
            session.GrantWeaponTrial(UpgradeEffect.UnlockKnife);
            session.GrantWeaponTrial(UpgradeEffect.UnlockUzi);
            session.GrantWeaponTrial(UpgradeEffect.UnlockAK47);
            session.GrantWeaponTrial(UpgradeEffect.UnlockShotgun);
            var seenPoints = new HashSet<Transform>();
            for (int i = 0; i < 12; i++)
            {
                mgr.RefreshPickupsForShift();
                yield return null;
                var pickups1 = FindObjectsByType<FactoryTrialPickup>(FindObjectsSortMode.None);
                Check(pickups1.Length == 1 && pickups1[0].weapon == UpgradeEffect.UnlockFlamethrower, $"1 locked weapon -> 1 point with flamethrower (got {pickups1.Length})");
                seenPoints.Add(pickups1[0].transform.parent);
            }
            Check(seenPoints.Count >= 2, $"1 locked weapon randomly picks among the 4 points (hit {seenPoints.Count} distinct points in 12 runs)");

            // Unlock last weapon -> 0 active points
            session.GrantWeaponTrial(UpgradeEffect.UnlockFlamethrower);
            mgr.RefreshPickupsForShift();
            yield return null;
            var pickups0 = FindObjectsByType<FactoryTrialPickup>(FindObjectsSortMode.None);
            Check(pickups0.Length == 0, $"0 locked weapons -> 0 points shown (got {pickups0.Length})");

            // Restore locked weapons, spawn pickups, then end shift and verify all RV pickups hide
            trials.Clear();
            mgr.RefreshPickupsForShift();
            yield return null;
            Check(FindObjectsByType<FactoryTrialPickup>(FindObjectsSortMode.None).Length == 4, "Respawned 4 pickups before shift end check");
            session.EndShiftFromPit();
            yield return null;
            yield return null;
            Check(session.Phase != ShiftPhase.Working, $"Shift ended (Phase={session.Phase})");
            Check(FindObjectsByType<FactoryTrialPickup>(FindObjectsSortMode.None).Length == 0, "All RV pickups hidden on shift end");
        }
    }
}
#endif
