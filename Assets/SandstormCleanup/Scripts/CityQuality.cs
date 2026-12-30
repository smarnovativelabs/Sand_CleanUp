using UnityEngine;

namespace SandstormCleanup
{
    /// <summary>
    /// The player's graphics choice from the game's settings panel (PlayerData.selectedQualitySettings):
    /// 1 Low, 2 Medium, 3 High. Rendering, dust and terrain share the same selection.
    /// </summary>
    public static class CityQuality
    {
        public const int Low = 1, Medium = 2, High = 3;

        static int recommended;
        public static int Recommended
        {
            get
            {
                if (recommended == 0)
                    recommended = Recommend(SystemInfo.systemMemorySize, SystemInfo.processorCount,
                        SystemInfo.graphicsDeviceName, Application.isMobilePlatform);
                return recommended;
            }
        }

        // Mobile GPUs share RAM. Reserve native resolution + MSAA for known faster tiers.
        internal static int Recommend(int ramMB, int cores, string gpuName, bool mobile)
        {
            if ((ramMB > 0 && ramMB < 3200) || (cores > 0 && cores < 4)) return Low;
            if (!mobile) return ramMB >= 4000 ? High : Medium;

            string gpu = (gpuName ?? "").ToUpperInvariant();
            int adreno = ModelNumber(gpu, "ADRENO");
            int mali = ModelNumber(gpu, "MALI-G");
            if ((adreno > 0 && adreno <= 610) || (mali > 0 && mali <= 52) ||
                gpu.Contains("MALI-T") || gpu.Contains("POWERVR GE") || gpu.Contains("POWERVR ROGUE GE"))
                return Low;

            bool fastGpu = (adreno >= 640 && adreno < 700) || adreno >= 730 ||
                mali >= 710 || gpu.Contains("IMMORTALIS-G") || ModelNumber(gpu, "APPLE A") >= 15 ||
                ModelNumber(gpu, "APPLE M") >= 1;
            return fastGpu && ramMB >= 5000 && cores >= 6 ? High : Medium;
        }

        // Accept both "Adreno (TM) 610" and "Adreno610v2".
        static int ModelNumber(string gpu, string family)
        {
            int start = gpu.IndexOf(family, System.StringComparison.Ordinal);
            if (start < 0) return 0;
            int i = start + family.Length;
            while (i < gpu.Length && !char.IsDigit(gpu[i])) i++;
            int model = 0;
            while (i < gpu.Length && char.IsDigit(gpu[i]) && model < 1000)
                model = model * 10 + gpu[i++] - '0';
            return model;
        }

        public static void ApplyRendering(int level)
        {
#if UNITY_ANDROID && !UNITY_EDITOR
            // Let the Android frame pacer use available refreshes during play.
            Application.targetFrameRate = UnityEngine.SceneManagement.SceneManager.GetActiveScene().name=="Sand_Miner" ? 60 : 30;
#endif
            // Unity strips excluded levels per build target, so their indices vary.
#if UNITY_STANDALONE
            const string highProfile = "PC";
#else
            const string highProfile = "Mobile High";
#endif
            string profile = Pick(level, "Mobile Low", "Mobile", highProfile);
            int index = System.Array.IndexOf(QualitySettings.names, profile);
            if (index < 0)
            {
                Debug.LogError("Missing graphics profile: " + profile);
                return;
            }
            if (QualitySettings.GetQualityLevel() != index)
                QualitySettings.SetQualityLevel(index, true);
        }

        /// <summary>Use the hardware recommendation until the player has a saved choice.</summary>
        public static int Level
        {
            get
            {
                var data = PlayerDataManager.instance ? PlayerDataManager.instance.playerData : null;
                int level = data != null ? data.selectedQualitySettings : 0;
                return level >= Low && level <= High ? level : Recommended;
            }
        }

        /// <summary>Picks the value for the given level.</summary>
        public static T Pick<T>(int level, T low, T medium, T high) => level <= Low ? low : level == Medium ? medium : high;
    }
}
