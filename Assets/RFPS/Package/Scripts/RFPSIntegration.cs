using System;
namespace RFPSFull {
// Optional host-game hooks replace dependencies on the source game's menus, shop and kill-streak UI.
public static class RFPSIntegration {
 public static bool AutoShootEnabled, IsBossLevel;
 public static Func<int,bool> WeaponOwned;
 public static event Action<string> SoundRequested;
 public static event Action<int> RewardRequested;
 public static event Action<bool> SprintPromptChanged;
 public static event Action EnemyDefeatedEvent;
 public static bool IsWeaponOwned(int index)=>WeaponOwned?.Invoke(index)??false;
 public static void Sound(string name)=>SoundRequested?.Invoke(name);
 public static void Reward(int amount)=>RewardRequested?.Invoke(amount);
 public static void SprintPrompt(bool show)=>SprintPromptChanged?.Invoke(show);
 public static void EnemyDefeated()=>EnemyDefeatedEvent?.Invoke();
}}
