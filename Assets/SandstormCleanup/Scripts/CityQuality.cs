using UnityEngine;

namespace SandstormCleanup
{
    /// <summary>
    /// The player's graphics choice from the game's settings panel (PlayerData.selectedQualitySettings):
    /// 1 Low, 2 Medium, 3 High. On Android every choice maps to the single "Mobile" Unity quality level,
    /// so city systems (dust, terrain) read this value to scale their own cost.
    /// </summary>
    public static class CityQuality
    {
        public const int Low = 1, Medium = 2, High = 3;

        /// <summary>Current level; falls back to Medium on mobile and High on desktop when the player has not chosen yet.</summary>
        public static int Level
        {
            get
            {
                var data = PlayerDataManager.instance ? PlayerDataManager.instance.playerData : null;
                int level = data != null ? data.selectedQualitySettings : 0;
                return level >= Low && level <= High ? level : (Application.isMobilePlatform ? Medium : High);
            }
        }

        /// <summary>Picks the value for the given level.</summary>
        public static T Pick<T>(int level, T low, T medium, T high) => level <= Low ? low : level == Medium ? medium : high;
    }
}
