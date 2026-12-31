using System;
using System.Collections.Generic;

namespace DredgeFishing
{
    /// <summary>
    /// v3.11.18：生态鱼缸游动姿态配置。
    /// - SnakeIds：长条鳗形 / 龙鱼 / 帆蜥鱼等，在鱼缸里像蛇一样全身 S 形波动游动（物品版本贴图 / 占格不变）。
    /// - TankOverrideIds：TankFish/ 下已有专用水平拉直贴图的鱼（头统一朝左）。
    /// - RightFacingIds：源图 / 物品图标本身头朝右的鱼（运行时按此决定是否水平翻转，避免倒着游）。
    /// </summary>
    internal static class TankFishProfiles
    {
        public static string Normalize(string idOrKey)
        {
            string s = (idOrKey ?? "").Trim().ToLowerInvariant();
            if (s.StartsWith("dredge_", StringComparison.Ordinal)) s = s.Substring(7);
            return s;
        }

        // 鱼缸内像蛇一样全身波动游动的长条鱼（不含鼠尾鳕等短尾圆身鱼；它们走普通尾摆）。
        private static readonly HashSet<string> SnakeIds = new HashSet<string>(StringComparer.Ordinal)
        {
            "conger_eel", "conger_eel_ab_1",
            "eel", "eel_ab_1", "eel_ab_2",
            "gulper_eel", "gulper_eel_ab_1",
            "longfin_eel", "longfin_eel_ab_1",
            "giant_dragonfish", "giant_dragonfish_ab_1",
            "lancetfish", "lancetfish_ab_1",
            "oarfish", "oarfish_ab_1",
            "cusk_eel", "cusk_eel_ab_1",
        };

        // 拥有 TankFish/ 专用水平拉直贴图的鱼（全部做成头朝左）。
        private static readonly HashSet<string> TankOverrideIds = new HashSet<string>(StringComparer.Ordinal)
        {
            "char", "char_ab_1",
            "cod", "cod_ab_1", "cod_ab_2", "cod_ab_3",
            "blackmouth_salmon", "blackmouth_salmon_ab_1",
            "lizardfish", "lizardfish_ab_1",
            "longfin_eel", "longfin_eel_ab_1",
            "lancetfish", "lancetfish_ab_1",
        };

        // 图标 / 源图本身头朝右的鱼（其余默认头朝左）。长条鳗鱼等专用 TankFish 拉直图恒头朝左，不走此表。
        private static readonly HashSet<string> RightFacingIds = new HashSet<string>(StringComparer.Ordinal)
        {
            "searobin", "searobin_ab_1", "arapaima_ab_1", "deep_form_ab_1",
            "sailfish", "sailfish_ab_1", "sailfish_ab_2",
            "mackerel_ab_1", "mackerel_ab_2", "mackerel_ab_3",
            "hammerhead_shark", "hammerhead_shark_ab_1", "hammerhead_shark_ab_2",
            "sturgeon", "sturgeon_ab_1",
            "cusk_eel", "cusk_eel_ab_1",
            "fangtooth", "fangtooth_ab_1", "giant_dragonfish_ab_1",
            "oceanic_perch", "oceanic_perch_ab_1",
            "ghost_shark", "ghost_shark_ab_1",
            "eel", "eel_ab_1", "eel_ab_2",
            "red_snapper", "red_snapper_ab_1", "red_snapper_ab_2",
            "grey_mullet", "grey_mullet_ab_1", "grey_mullet_ab_2",
            "dunkleosteus_ab_1",
            "oarfish", "oarfish_ab_1",
            "vetulicolia", "vetulicolia_ab_1",
            "eagle_shark_ab_1", "goblin_shark_ab_1",
            "frilled_shark", "frilled_shark_ab_1",
            "bronze_whaler", "bronze_whaler_ab_1",
            "tullimonstrum_ab_1",
            "abyssal_gar", "abyssal_gar_ab_1", "gar", "gar_ab_1", "gar_ab_2",
            "barracuda", "barracuda_ab_1", "barracuda_ab_2",
            "snake_mackerel", "snake_mackerel_ab_1", "snake_mackerel_ab_2",
            "viperfish", "viperfish_ab_1",
            "tiger_mackerel", "tiger_mackerel_ab_1", "tiger_mackerel_ab_2",
            "moonfish_ab_2", "sleeper_shark_ab_1", "swordfish_ab_1",
            "flounder", "flounder_ab_1", "flounder_ab_2", "sunfish",
            "devil_ray", "devil_ray_ab_1", "stingray", "stingray_ab_1",
            "lancetfish", "lancetfish_ab_1",
        };

        public static bool IsCrab(string idOrKey)
        {
            string key = Normalize(idOrKey);
            int ab = key.IndexOf("_ab_", StringComparison.Ordinal);
            if (ab > 0) key = key.Substring(0, ab);
            return key == "crab" || key.EndsWith("_crab", StringComparison.Ordinal);
        }

        public static bool IsSnake(string idOrKey)
        {
            return SnakeIds.Contains(Normalize(idOrKey));
        }

        public static bool HasTankOverride(string idOrKey)
        {
            return TankOverrideIds.Contains(Normalize(idOrKey));
        }

        public static bool SourceFacesRight(string idOrKey)
        {
            return RightFacingIds.Contains(Normalize(idOrKey));
        }
    }
}