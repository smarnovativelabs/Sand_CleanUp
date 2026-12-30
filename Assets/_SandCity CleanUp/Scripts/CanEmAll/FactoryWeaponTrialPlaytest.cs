#if UNITY_EDITOR
using System;
using System.Collections;
using System.IO;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;
namespace CanEmAll.Editor
{
    /// <summary>Create Temp/RunWeaponTrialPlaytest.flag and enter Play Mode (Can_Em_All scene): locked weapons in the carousel
    /// (not skipped, previewed), the Free Trial button, and the rewarded video through the MAX editor stub (reward and early close).
    /// Frames in Temp/WeaponTrial, log in Temp/WeaponTrialPlaytest.txt.</summary>
    public sealed class FactoryWeaponTrialPlaytest : MonoBehaviour
    {
        FactorySession session;
        string report = "";
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Launch()
        {
            const string flag = "Temp/RunWeaponTrialPlaytest.flag";
            if (!File.Exists(flag)) return;
            File.Delete(flag);
            var s = FindFirstObjectByType<FactorySession>(); if (!s) return;
            s.PersistProgress = false; typeof(FactorySession).GetProperty("Day").SetValue(s, 2);
            var test = new GameObject("Weapon trial check").AddComponent<FactoryWeaponTrialPlaytest>();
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
            File.WriteAllText("Temp/WeaponTrialPlaytest.txt", report); Debug.Log(report);
        }
        static object Field(object o, string name) => o.GetType().GetField(name, System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Instance).GetValue(o);
        static Button FindButton(string name) { var go = GameObject.Find(name); return go ? go.GetComponent<Button>() : null; }
        IEnumerator Run()
        {
            yield return null;
            Directory.CreateDirectory("Temp/WeaponTrial");
            ((System.Collections.IDictionary)Field(session, "levels")).Clear();
            // The ads manager lives in the main menu; bring it in and start the MAX editor stub.
            if (!AdsMediation.AdsMediationManager.instance)
                Instantiate(UnityEditor.AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Can Em All/Prefabs/Systems/Ads Mediation.prefab"));
            yield return null;
            var ads = AdsMediation.AdsMediationManager.instance;
            var max = (AdsMediation.MaxAdsManager)Field(ads, "maxAds");
            max.InitializeAds();
            while (session.Phase != ShiftPhase.Upgrades) yield return null;
            session.NextShiftButton();
            float wait = Time.realtimeSinceStartup + 25;
            var player = session.player;
            while (player.input.Blocked && Time.realtimeSinceStartup < wait) yield return null;
            var outside = session.elevator.position + Vector3.forward * 4;
            player.transform.position = outside; player.GetComponent<Rigidbody>().position = outside;
            while ((session.Phase != ShiftPhase.Working || player.input.Blocked) && Time.realtimeSinceStartup < wait) yield return null;
            Check(session.Phase == ShiftPhase.Working && !player.input.Blocked, "Shift running, player can act");
            var sel = FindFirstObjectByType<FactoryWeaponSelection>();
            Check(sel.trialButton && !sel.trialButton.gameObject.activeSelf, "Trial button hidden with fists");

            // Arrows walk every slot, locked ones included: fists -> bat -> vacuum -> knife -> pistol -> uzi -> ak47 -> shotgun -> flamethrower -> fists.
            int[] expected = { 1, 2, 3, 4, 5, 6, 7, 8, 0 };
            foreach (int slot in expected)
            {
                sel.NextWeapon();
                yield return null; yield return null;
                bool locked = slot == 1 || slot >= 3;
                int shown = sel.PreviewSlot >= 0 ? sel.PreviewSlot : player.vacuum.Selected ? 2 : 0;
                Check(shown == slot, "Next arrow lands on slot " + slot + (locked ? " (locked, previewed)" : ""));
                Check(sel.trialButton.gameObject.activeSelf == locked, "Trial button " + (locked ? "shows" : "hidden") + " on slot " + slot);
                if (locked) Check(!player.bat.Selected && !player.knife.Selected && !player.pistol.Selected && !player.uzi.Selected && !player.ak47.Selected && !player.shotgun.Selected && !player.flamethrower.Selected, "Locked weapon is not equipped");
                if (slot == 3) { yield return new WaitForSeconds(.4f); ScreenCapture.CaptureScreenshot("Temp/WeaponTrial/KnifePreview.png"); yield return new WaitForSeconds(.2f); }
            }
            sel.PreviousWeapon(); yield return null;
            Check(sel.PreviewSlot == 8, "Previous arrow also stops on the locked flamethrower");

            // Tapping a locked slot previews it; no ad yet.
            sel.SelectKnife(); yield return null;
            Check(sel.PreviewSlot == 3 && Time.timeScale == 1 && !sel.TrialAdPending, "Tapping the locked knife selects it without playing an ad");
            Check(sel.trialIcon.sprite && sel.trialIcon.sprite.name.Contains("Knife"), "Trial button shows the knife icon");

            // Wait for the stub rewarded ad.
            wait = Time.realtimeSinceStartup + 15;
            while (!max.CanShowRewardedVideo() && Time.realtimeSinceStartup < wait) yield return null;
            Check(max.CanShowRewardedVideo(), "MAX editor stub rewarded ad is loaded");

            // Watch to the end: reward -> knife trial.
            sel.trialButton.onClick.Invoke();
            yield return null;
            Check(sel.TrialAdPending && Time.timeScale == 0, "Trial button plays the rewarded video (game paused)");
            var rewardButton = FindButton("MaxRewardButton"); var closeButton = FindButton("MaxRewardedCloseButton");
            Check(rewardButton && closeButton, "Stub ad is on screen");
            ScreenCapture.CaptureScreenshot("Temp/WeaponTrial/StubAd.png");
            yield return new WaitForSecondsRealtime(.3f);
            rewardButton.onClick.Invoke(); closeButton.onClick.Invoke();
            wait = Time.realtimeSinceStartup + 3;
            while (sel.TrialAdPending && Time.realtimeSinceStartup < wait) yield return null;
            yield return null;
            Check(!sel.TrialAdPending && Time.timeScale == 1, "Ad finished: game resumed (reward check no longer waits on paused time)");
            Check(player.KnifeUnlocked && player.knife.Selected && session.WeaponOnTrial(UpgradeEffect.UnlockKnife), "Reward unlocks the knife trial and equips it");
            Check(!sel.trialButton.gameObject.activeSelf, "Trial button hides once the knife is usable");
            yield return new WaitForSeconds(.6f);
            ScreenCapture.CaptureScreenshot("Temp/WeaponTrial/KnifeTrial.png");
            yield return new WaitForSeconds(.2f);

            // Close early: no reward, game resumes, pistol stays locked.
            sel.SelectPistol(); yield return null;
            Check(sel.PreviewSlot == 4 && sel.trialButton.gameObject.activeSelf, "Locked pistol previewed with its trial button");
            wait = Time.realtimeSinceStartup + 15;
            while (!max.CanShowRewardedVideo() && Time.realtimeSinceStartup < wait) yield return null;
            sel.trialButton.onClick.Invoke();
            yield return null;
            closeButton = FindButton("MaxRewardedCloseButton");
            Check(sel.TrialAdPending && closeButton, "Second ad is showing");
            closeButton.onClick.Invoke();
            wait = Time.realtimeSinceStartup + 3;
            while (sel.TrialAdPending && Time.realtimeSinceStartup < wait) yield return null;
            yield return null;
            Check(!sel.TrialAdPending && Time.timeScale == 1 && !player.input.Blocked, "Closing the ad early resumes the game");
            Check(!player.GunUnlocked(player.pistol) && sel.PreviewSlot == 4, "No reward: pistol stays locked and previewed");
        }
    }
}
#endif
