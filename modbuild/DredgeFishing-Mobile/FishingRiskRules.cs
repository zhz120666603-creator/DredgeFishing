using System;
using System.Collections.Generic;

namespace DredgeFishing
{
    /// <summary>钓鱼经济与攻击判定：不依赖 Unity，便于离线验证。概率以百分比表示。</summary>
    internal static class FishingRiskRules
    {
        internal enum Injury { None, Minor, Major }
        internal const int SanityFreeCasts = 15;
        private static readonly HashSet<string> DangerousFish = new HashSet<string>(StringComparer.Ordinal)
        {
            "dredge_sea_scorpion", "dredge_colossal_squid", "dredge_xiphactinus",
            "dredge_sawfish", "dredge_hammerhead_shark", "dredge_eagle_shark",
            "dredge_fangtooth", "dredge_longfin_eel", "dredge_barracuda",
            "dredge_swordfish", "dredge_abyssal_gar", "dredge_conger_eel",
            "dredge_sailfish", "dredge_sleeper_shark", "dredge_goblin_shark",
            "dredge_arapaima", "dredge_dunkleosteus", "dredge_goliath_tigerfish",
            "dredge_gar", "dredge_viperfish", "dredge_anglerfish", "dredge_stargazer",
            "dredge_lancetfish", "dredge_wolffish", "dredge_toothfish",
            "dredge_stonefish", "dredge_ghost_shark", "dredge_crown_of_thorns",
            "dredge_giant_dragonfish", "dredge_stingray", "dredge_blacktip_reef_shark",
            "dredge_bronze_whaler", "dredge_gulper_eel", "dredge_frilled_shark",
            "dredge_giant_mud_crab", "dredge_king_crab", "dredge_spider_crab",
            "dredge_aurora_jellyfish"
        };

        internal static int CastCost(int previousCasts, bool helmet)
        {
            int fee = previousCasts < 5 ? 20 : previousCasts < 10 ? 40 : 60;
            return Math.Max(0, fee - (helmet ? 10 : 0));
        }

        internal static int DangerTier(string id, int cells, bool aberration)
        {
            if (aberration) return 3;
            if (DangerousFish.Contains(id ?? "") || cells >= 8) return 2;
            // 小蟹、有螯类等不视作温顺小鱼。
            if (!string.IsNullOrEmpty(id) && (id.Contains("crab") || id.Contains("lobster"))) return 1;
            return cells > 0 && cells <= 2 ? 0 : 1;
        }

        internal static void Chances(int tier, int castNumber, out float minor, out float major)
        {
            switch (tier)
            {
                case 0: minor = 2f; major = 0f; break;
                case 2: minor = 7f; major = 2f; break;
                case 3: minor = 10f; major = 3f; break;
                default: minor = 4f; major = 1f; break;
            }
            int extra = Math.Max(0, castNumber - 5);
            minor = Math.Min(20f, minor + extra);
            // 温顺小鱼始终不会造成重伤；其余最多 5% 重伤。
            if (major > 0f) major = Math.Min(5f, major + 0.25f * extra);
        }

        internal static Injury Roll(int tier, int castNumber, float unitRoll, bool missed = false)
        {
            Chances(tier, castNumber, out float minor, out float major);
            // A missed pull adds only minor wound risk. Keep the 20%/5% caps.
            if (missed) minor = Math.Min(20f, minor + 4f + 2f * tier);
            float roll = unitRoll * 100f;
            if (roll < major) return Injury.Major;
            if (roll < major + minor) return Injury.Minor;
            return Injury.None;
        }
    }
}
