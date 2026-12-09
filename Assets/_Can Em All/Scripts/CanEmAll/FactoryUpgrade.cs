using UnityEngine;
namespace CanEmAll
{
    public enum UpgradeEffect { Damage, PunchSpeed, CanYield, DeliveryCount, ThrowForce, Movement, Stamina, ProcessingSpeed, VacuumThrowForce, VacuumRange, VacuumCapacity,
        GunDamage, GunAmmo,
        UnlockBat, UnlockKnife, UnlockPistol, UnlockUzi,
        CreatureCount, ShiftTime, ShinyChance, CreatureTypes,
        ShinyCanChance, CopyCanChance, DoubleDipChance, CanValueBonus,
        // Appended (not next to UnlockUzi): effects are saved by number in the upgrade assets and index the icon sheet.
        UnlockAK47, UnlockShotgun, UnlockFlamethrower }
    [CreateAssetMenu(menuName = "Can Em All/Upgrade")]
    public sealed class FactoryUpgrade : ScriptableObject
    {
        public string id, title;
        [TextArea] public string description;
        public UpgradeEffect effect;
        public int baseCost = 3, maxLevel = 3;
        public float amount = 1;
        [Tooltip("Optional cumulative bonus at each purchased level; empty uses amount per level.")]
        public float[] levelBonuses;
        public float Bonus(int level)
        {
            level = Mathf.Clamp(level, 0, maxLevel);
            if (level == 0) return 0;
            return levelBonuses != null && levelBonuses.Length > 0
                ? levelBonuses[Mathf.Min(level, levelBonuses.Length) - 1] : level * amount;
        }
        public FactoryUpgrade prerequisite;
        [Tooltip("Card icon for this upgrade; empty uses the upgrade screen's icon for its effect.")]
        public Sprite icon;
        /// <summary>One-time purchase that unlocks a weapon (bat, knife, pistol, uzi, AK47, shotgun, flamethrower).</summary>
        public bool IsUnlock => (effect >= UpgradeEffect.UnlockBat && effect <= UpgradeEffect.UnlockUzi) || effect == UpgradeEffect.UnlockAK47 ||
                                effect == UpgradeEffect.UnlockShotgun || effect == UpgradeEffect.UnlockFlamethrower;
        public int Cost(int level) => baseCost * (level + 1);
    }
}
