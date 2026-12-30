#if UNITY_EDITOR
using System;
using System.Collections;
using System.IO;
using System.Linq;
using UnityEngine;
namespace CanEmAll.Editor
{
    /// <summary>Create Temp/RunWeaponUpgradePlaytest.flag and enter Play Mode: buys the all-guns and melee upgrades,
    /// checks their effects and the GUNS / COMBAT tabs. Frames in Temp/WeaponUpgrades, log in Temp/WeaponUpgradePlaytest.txt.</summary>
    public sealed class FactoryWeaponUpgradePlaytest : MonoBehaviour
    {
        FactorySession session;
        string report = "";
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Launch()
        {
            const string flag = "Temp/RunWeaponUpgradePlaytest.flag";
            if (!File.Exists(flag)) return;
            File.Delete(flag);
            var s = FindFirstObjectByType<FactorySession>(); s.PersistProgress = false; typeof(FactorySession).GetProperty("Day").SetValue(s, 2);
            var test = new GameObject("Weapon upgrade check").AddComponent<FactoryWeaponUpgradePlaytest>();
            test.session = s; test.StartCoroutine(test.Guarded());
        }
        void Check(bool value, string message) { if (!value) throw new Exception(message); report += "PASS: " + message + "\n"; }
        IEnumerator Guarded()
        {
            if (!Application.isPlaying) yield break;
            var run = Run();
            while (true)
            {
                bool next;
                try { next = run.MoveNext(); } catch (Exception e) { report += "FAIL: " + e; break; }
                if (!next) break;
                yield return run.Current;
            }
            File.WriteAllText("Temp/WeaponUpgradePlaytest.txt", report); Debug.Log(report);
        }
        FactoryUpgrade Get(UpgradeEffect effect) => session.upgrades.First(u => u && u.effect == effect);
        IEnumerator Run()
        {
            yield return null;
            Directory.CreateDirectory("Temp/WeaponUpgrades");
            var levels = (System.Collections.IDictionary)typeof(FactorySession).GetField("levels", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance).GetValue(session);
            levels.Clear();
            typeof(FactorySession).GetProperty("Money").SetValue(session, 1000);
            while (session.Phase != ShiftPhase.Upgrades) yield return null;
            var player = session.player;
            var screen = FindFirstObjectByType<FactoryUpgradeScreen>();
            Check(screen, "Upgrade screen is open");

            // Fresh save: every weapon but the fists and the vacuum is locked.
            Check(!session.unlockAllWeapons && !player.BatUnlocked && !player.KnifeUnlocked && !player.GunUnlocked(player.pistol) && !player.GunUnlocked(player.uzi) && !player.GunUnlocked(player.ak47) && !player.GunUnlocked(player.shotgun) && !player.GunUnlocked(player.flamethrower), "Bat, knife, pistol, uzi, AK47, shotgun and flamethrower start locked");
            Check(!session.CanBuy(Get(UpgradeEffect.GunDamage)) && !session.CanBuy(Get(UpgradeEffect.UnlockUzi)) && !session.CanBuy(Get(UpgradeEffect.UnlockAK47)) && !session.CanBuy(Get(UpgradeEffect.UnlockShotgun)) && !session.CanBuy(Get(UpgradeEffect.UnlockFlamethrower)), "Gun upgrades and the uzi need the pistol first, the AK47 needs the uzi, the shotgun the AK47, the flamethrower the shotgun");
            Check(!session.CanBuy(Get(UpgradeEffect.UnlockKnife)), "The knife needs the bat first");

            screen.SelectCategory(FactoryUpgradeScreen.Category.Vacuum);
            yield return new WaitForSecondsRealtime(.2f);
            ScreenCapture.CaptureScreenshot("Temp/WeaponUpgrades/GunsPage1.png");
            Check(screen.PageCount == 2, "GUNS tab: pistol, uzi, AK47, shotgun, flamethrower, gun damage, ammo and 3 vacuum upgrades (2 pages)");
            yield return new WaitForSecondsRealtime(.2f);
            screen.NextPage();
            yield return new WaitForSecondsRealtime(.2f);
            ScreenCapture.CaptureScreenshot("Temp/WeaponUpgrades/GunsPage2.png");
            yield return new WaitForSecondsRealtime(.2f);
            screen.SelectCategory(FactoryUpgradeScreen.Category.Combat);
            yield return new WaitForSecondsRealtime(.2f);
            ScreenCapture.CaptureScreenshot("Temp/WeaponUpgrades/Combat.png");
            Check(screen.PageCount == 1, "COMBAT tab: Steel Fist, Fast Hands, bat and knife on one page");
            yield return new WaitForSecondsRealtime(.2f);

            Check(session.Buy(Get(UpgradeEffect.UnlockBat)) && player.BatUnlocked && !player.KnifeUnlocked, "Buying the bat unlocks only the bat");
            Check(session.Buy(Get(UpgradeEffect.UnlockKnife)) && player.KnifeUnlocked, "Buying the knife unlocks it");
            Check(!session.CanBuy(Get(UpgradeEffect.UnlockBat)), "An unlock is bought once");
            Check(session.Buy(Get(UpgradeEffect.UnlockPistol)) && player.GunUnlocked(player.pistol) && !player.GunUnlocked(player.uzi), "Buying the pistol unlocks only the pistol");
            Check(session.Buy(Get(UpgradeEffect.UnlockUzi)) && player.GunUnlocked(player.uzi), "Buying the uzi unlocks it");
            Check(session.Buy(Get(UpgradeEffect.UnlockAK47)) && player.GunUnlocked(player.ak47), "Buying the AK47 unlocks it");
            Check(session.Buy(Get(UpgradeEffect.UnlockShotgun)) && player.GunUnlocked(player.shotgun), "Buying the shotgun unlocks it");
            Check(session.Buy(Get(UpgradeEffect.UnlockFlamethrower)) && player.GunUnlocked(player.flamethrower), "Buying the flamethrower unlocks it");
            screen.SelectCategory(FactoryUpgradeScreen.Category.Combat);
            yield return new WaitForSecondsRealtime(.2f);
            ScreenCapture.CaptureScreenshot("Temp/WeaponUpgrades/CombatUnlocked.png");
            yield return new WaitForSecondsRealtime(.2f);

            Check(player.pistol.ammoPerShift == 30 && player.uzi.ammoPerShift == 60, "Starting ammo: pistol 30, uzi 60");
            int pistolAmmo = player.pistol.Ammo, uziAmmo = player.uzi.Ammo;
            Check(session.Buy(Get(UpgradeEffect.GunDamage)) && player.pistol.UpgradeDamage == 1 && player.uzi.UpgradeDamage == 1, "Gun Damage adds 1 damage to every gun");
            Check(session.Buy(Get(UpgradeEffect.GunAmmo)) && player.pistol.Ammo == pistolAmmo + 15 && player.uzi.Ammo == uziAmmo + 30, "Ammo adds 50% to every gun right away (pistol +15, uzi +30)");
            Check(session.Buy(Get(UpgradeEffect.GunAmmo)) && player.pistol.AmmoPerShift == 60 && player.uzi.AmmoPerShift == 120, "Ammo level 2: pistol 60, uzi 120 per shift");
            Check(session.Buy(Get(UpgradeEffect.Damage)) && player.damage == 2, "Steel Fist raises melee damage (fists, bat and knife all add to player.damage)");
            player.pistol.Refill(); player.uzi.Refill();
            Check(player.pistol.Ammo == 60 && player.uzi.Ammo == 120, "Next shift refill keeps the bought ammo");
            screen.SelectCategory(FactoryUpgradeScreen.Category.Vacuum);
            yield return new WaitForSecondsRealtime(.2f);
            ScreenCapture.CaptureScreenshot("Temp/WeaponUpgrades/GunsBought.png");
            yield return new WaitForSecondsRealtime(.2f);

            // Gameplay: a locked weapon cannot be equipped, an unlocked one can.
            levels.Remove(Get(UpgradeEffect.UnlockKnife).id);
            session.NextShiftButton();
            float wait = Time.realtimeSinceStartup + 20;
            while (player.input.Blocked && Time.realtimeSinceStartup < wait) yield return null;
            yield return new WaitForSeconds(.5f);
            Check(!player.input.Blocked, "Player can act after leaving the lift");
            player.knife.Select(true);
            Check(!player.knife.Selected, "Locked knife cannot be equipped in gameplay");
            var selection = FindFirstObjectByType<FactoryWeaponSelection>();
            yield return null;
            Check(selection && selection.knifeLock && selection.knifeLock.activeSelf && selection.knifeButton.interactable, "Knife slot shows the lock and can be tapped for the trial ad");
            player.pistol.Select(true);
            Check(player.pistol.Selected, "Unlocked pistol can be equipped");
            yield return new WaitForSeconds(.8f);
            ScreenCapture.CaptureScreenshot("Temp/WeaponUpgrades/GameplayLocks.png");
            yield return new WaitForSeconds(.2f);

            // Rewarded-video trial (the ad itself is not shown in the editor; this is what its success callback does).
            selection.GrantTrial(UpgradeEffect.UnlockKnife);
            yield return null;
            Check(player.KnifeUnlocked && session.WeaponOnTrial(UpgradeEffect.UnlockKnife) && player.knife.Selected, "Trial unlocks and equips the knife");
            Check(!selection.knifeLock.activeSelf, "Lock icon hides during the trial");
            yield return new WaitForSeconds(.8f);
            ScreenCapture.CaptureScreenshot("Temp/WeaponUpgrades/KnifeTrial.png");
            yield return new WaitForSeconds(.2f);
            Check(session.weaponTrialShifts == 2 && session.TrialShiftsLeft(UpgradeEffect.UnlockKnife) == 2, "Trial covers this shift plus 1 next shift (2 shifts total)");
            var endShift = typeof(FactorySession).GetMethod("EndShiftForTrials", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
            endShift.Invoke(session, null);
            yield return null;
            Check(player.KnifeUnlocked && player.knife.Selected, "Knife still usable after 1 shift ending (next shift running)");
            endShift.Invoke(session, null);
            yield return null; yield return null;
            Check(!player.KnifeUnlocked && !player.knife.Selected, "Trial ends after the 2nd shift: knife locked and put away");
            Time.timeScale = 1;
        }
    }
}
#endif
