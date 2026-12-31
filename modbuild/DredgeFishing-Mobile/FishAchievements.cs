using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using UnityEngine;

namespace DredgeFishing
{
    /// <summary>一条成就的静态定义（鱼种成就按 FishData 自动展开，额外成就见 ExtraDefs）。</summary>
    public sealed class AchDef
    {
        public string Id;
        public string Cat;       // first = 垂钓初遇, ten = 十钓老友, ab = 畸变图鉴, relic = 遗物收藏, mile = 远航里程
        public string Stat;      // 进度来源：fish_first / fish_count / ab_first / relic / relicCount / totalCasts / totalCaught ...
        public string FishId;    // 鱼种成就才有
        public string RelicKind; // 遗物成就才有（对应 SpecialTreasures.Kind）
        public int Target;       // 目标值（>=1）
        public int Points;       // 成就点数
        public int Order;
        public string IconKey;   // 自定义图标键（"ach_trophy" 等）；鱼种/遗物成就为空，直接取对应物品贴图
        public string Badge;     // 图标角标（十钓老友 = "x10"）
    }

    /// <summary>一条成就的实时进度快照，供成就窗口绘制。</summary>
    public struct AchView
    {
        public AchDef Def;
        public bool Unlocked;
        public int Progress;
        public int Target;
        public string Title;
        public string Desc;
        public Sprite Icon;
        public string Badge;
    }

    /// <summary>
    /// v3.15.0 深空暗涌 · 鱼类成就系统（独立实现，不依赖其他成就模组）：
    ///   · 103 种普通鱼：首次钓到（垂钓初遇）、累计 10 次（十钓老友）；
    ///   · 127 种畸变变种：首次钓到（畸变图鉴）；
    ///   · v3.20.0 遗物收藏：13 件深空遗物各 1 项 + 集齐全部 1 项；
    ///   · 45 项远航里程：抛竿、渔获、品阶、巨型鱼、昼夜、喂食、品阶进阶、水草、领地、送别、成就里程碑等。
    /// 数据与进度复用潮汐收藏室的存档结构（TideRoomSaveData.achBlob），跟随暗涌图鉴随存档保存；
    /// 旧存档首次进入时按图鉴里已有的捕获次数补算，不丢老玩家的收集进度。
    /// 解锁时通过 AchievementToast 播放与参考成就模组一致的右上角卡片和提示音。
    /// </summary>
    public static partial class FishAchievements
    {
        public const string CatFirst = "first";
        public const string CatTen = "ten";
        public const string CatAb = "ab";
        public const string CatRelic = "relic";
        public const string CatAltar = "altar";
        public const string CatMile = "mile";
        public const string RelicAllId = "relic:all";
        public const string RelicIdPrefix = "relic:";

        public static readonly string[] Categories = { "all", CatFirst, CatTen, CatAb, CatRelic, CatAltar, CatMile, CatCraft };

        private sealed class ExtraDef
        {
            public string Id, Stat, Icon;
            public int Target, Points;
            public ExtraDef(string id, string stat, int target, int points, string icon)
            { Id = id; Stat = stat; Target = target; Points = points; Icon = icon; }
        }

        // 45 项远航里程碑：数据驱动的进度成就
        private static readonly ExtraDef[] ExtraDefs =
        {
            new ExtraDef("m_medals_1", "medals", 1, 15, "ach_medals_0"),
            new ExtraDef("m_medals_10", "medals", 10, 40, "ach_medals_1"),
            new ExtraDef("m_medals_50", "medals", 50, 100, "ach_medals_2"),
            new ExtraDef("m_openings_1", "openings", 1, 15, "ach_openings_0"),
            new ExtraDef("m_openings_10", "openings", 10, 40, "ach_openings_1"),
            new ExtraDef("m_openings_50", "openings", 50, 100, "ach_openings_2"),
            new ExtraDef("m_rearing_3", "rearing", 3, 15, "ach_rearing_0"),
            new ExtraDef("m_rearing_10", "rearing", 10, 40, "ach_rearing_1"),
            new ExtraDef("m_rearing_30", "rearing", 30, 100, "ach_rearing_2"),
            new ExtraDef("m_cast_1",            "totalCasts",      1,   10,  "ach_rod"),
            new ExtraDef("m_cast_25",           "totalCasts",      25,  15,  "ach_rod"),
            new ExtraDef("m_cast_100",          "totalCasts",      100, 25,  "ach_rod"),
            new ExtraDef("m_cast_500",          "totalCasts",      500, 50,  "ach_rod"),
            new ExtraDef("m_cast_1500",         "totalCasts",      1500,100, "ach_rod"),
            new ExtraDef("m_catch_1",           "totalCaught",     1,   10,  "ach_fish"),
            new ExtraDef("m_catch_10",          "totalCaught",     10,  15,  "ach_fish"),
            new ExtraDef("m_catch_50",          "totalCaught",     50,  25,  "ach_fish"),
            new ExtraDef("m_catch_200",         "totalCaught",     200, 50,  "ach_fish"),
            new ExtraDef("m_catch_500",         "totalCaught",     500, 100, "ach_fish"),
            new ExtraDef("m_species_10",        "uniqueSpecies",   10,  20,  "ach_book"),
            new ExtraDef("m_species_30",        "uniqueSpecies",   30,  35,  "ach_book"),
            new ExtraDef("m_species_60",        "uniqueSpecies",   60,  60,  "ach_book"),
            new ExtraDef("m_species_103",       "uniqueSpecies",   103, 150, "ach_book"),
            new ExtraDef("m_ab_1",              "uniqueAber",      1,   15,  "ach_eye"),
            new ExtraDef("m_ab_10",             "uniqueAber",      10,  30,  "ach_eye"),
            new ExtraDef("m_ab_50",             "uniqueAber",      50,  60,  "ach_eye"),
            new ExtraDef("m_ab_127",            "uniqueAber",      127, 200, "ach_eye"),
            new ExtraDef("m_grade_excellent",   "grade2",          1,   15,  "ach_prism"),
            new ExtraDef("m_grade_rare",        "grade3",          1,   20,  "ach_prism"),
            new ExtraDef("m_grade_epic",        "grade4",          1,   30,  "ach_prism"),
            new ExtraDef("m_grade_prism",       "grade5",          1,   40,  "ach_prism"),
            new ExtraDef("m_grade_legend",      "grade6",          1,   60,  "ach_crown"),
            new ExtraDef("m_grade_legend_10",   "legendCaught",    10,  100, "ach_crown"),
            new ExtraDef("m_giant_100",         "maxCm",           100, 20,  "ach_ruler"),
            new ExtraDef("m_giant_300",         "maxCm",           300, 40,  "ach_ruler"),
            new ExtraDef("m_giant_700",         "maxCm",           700, 80,  "ach_ruler"),
            new ExtraDef("m_day_10",            "dayCaught",       10,  15,  "ach_sun"),
            new ExtraDef("m_night_10",          "nightCaught",     10,  15,  "ach_moon"),
            new ExtraDef("m_daily_15",          "maxDayCasts",     15,  25,  "ach_rod"),
            new ExtraDef("m_feed_1",            "totalFed",        1,   10,  "ach_feed"),
            new ExtraDef("m_feed_25",           "totalFed",        25,  25,  "ach_feed"),
            new ExtraDef("m_feed_100",          "totalFed",        100, 50,  "ach_feed"),
            new ExtraDef("m_feed_species_5",    "fedSpecies",      5,   25,  "ach_feed"),
            new ExtraDef("m_gradeup_1",         "gradeUps",        1,   25,  "ach_gradeup"),
            new ExtraDef("m_gradeup_10",        "gradeUps",        10,  60,  "ach_gradeup"),
            new ExtraDef("m_seaweed_bite_1",    "seaweedBites",    1,   10,  "ach_kelp"),
            new ExtraDef("m_seaweed_bite_30",   "seaweedBites",    30,  20,  "ach_kelp"),
            new ExtraDef("m_seaweed_grow_1",    "seaweedGrown",    1,   10,  "ach_kelp"),
            new ExtraDef("m_territory_1",       "territoryBites",  1,   15,  "ach_shield"),
            new ExtraDef("m_death_1",           "fishDeaths",      1,   15,  "ach_skull"),
            new ExtraDef("m_ach_25",            "unlocked",        25,  30,  "ach_trophy"),
            new ExtraDef("m_ach_100",           "unlocked",        100, 60,  "ach_trophy"),
            new ExtraDef("m_ach_250",           "unlocked",        250, 120, "ach_trophy"),
            new ExtraDef("m_first_103",         "firstCount",      103, 100, "ach_book"),
        };

        // v3.21.0 祭坛与祝福成就（22 项）：献祭次数 / 祭坛值 / 珍稀祭品 / 祝福次数 / 同时持有 / 收集种类 / 棱彩与赌局。
        private static readonly ExtraDef[] ExtraAltarDefs =
        {
            new ExtraDef("sac_first",       "sacrifices",     1,                10,  "ach_altar"),
            new ExtraDef("sac_10",          "sacrifices",     10,               20,  "ach_altar"),
            new ExtraDef("sac_50",          "sacrifices",     50,               40,  "ach_altar"),
            new ExtraDef("sac_150",         "sacrifices",     150,              80,  "ach_altar"),
            new ExtraDef("sac_rare",        "sacRare",        1,                25,  "ach_sacrifice"),
            new ExtraDef("sac_legend",      "sacLegend",      1,                60,  "ach_sacrifice"),
            new ExtraDef("sac_ab",          "sacAberrant",    1,                50,  "ach_sacrifice"),
            new ExtraDef("points_100",      "altarTotal",     100,              15,  "ach_altar"),
            new ExtraDef("points_1000",     "altarTotal",     1000,             50,  "ach_altar"),
            new ExtraDef("points_5000",     "altarTotal",     5000,             120, "ach_altar"),
            new ExtraDef("bless_first",     "blessings",      1,                10,  "ach_blessing"),
            new ExtraDef("bless_5",         "blessings",      5,                25,  "ach_blessing"),
            new ExtraDef("bless_25",        "blessings",      25,               60,  "ach_blessing"),
            new ExtraDef("bless_100",       "blessings",      100,              120, "ach_blessing"),
            new ExtraDef("bless_epic",      "blessEpic",      1,                40,  "ach_prism"),
            new ExtraDef("bless_gamble",    "blessGamble",    1,                20,  "ach_dice"),
            new ExtraDef("bless_combo_3",   "blessMaxActive", 3,                30,  "ach_blessing"),
            new ExtraDef("bless_combo_5",   "blessMaxActive", 5,                70,  "ach_blessing"),
            new ExtraDef("distinct_5",      "blessDistinct",  5,                35,  "ach_blessing"),
            new ExtraDef("distinct_10",     "blessDistinct",  10,               60,  "ach_blessing"),
            new ExtraDef("distinct_20",     "blessDistinct",  20,               110, "ach_blessing"),
            new ExtraDef("distinct_all",    "blessDistinct",  AltarSystem.BlessCount, 160, "ach_blessing"),
            // v3.23.0 赐福新玩法：质变 / 刷新
            new ExtraDef("transmute_1",     "blessTransmute",  1,   35,  "ach_transmute"),
            new ExtraDef("refresh_10",      "blessRefresh",    10,  25,  "ach_refresh"),
            new ExtraDef("refresh_epic",    "blessRefreshEpic", 1,  45,  "ach_refresh"),
        };

        // 遗物成就点数：稀有品阶 / 低掉率藏品更高分，全收集另加 100 分。
        private static int RelicPoints(TreasureDef t)
        {
            if (t == null) return 20;
            if (t.Tier >= 6) return 50;
            if (t.Tier >= 5 || t.Kind == "cylinders") return 30;
            return 20;
        }

        private static List<AchDef> _defs;
        private static Dictionary<string, AchDef> _byId;
        private static Dictionary<string, FishRecord> _fishById;

        private static readonly HashSet<string> _unlocked = new HashSet<string>(StringComparer.Ordinal);
        private static readonly HashSet<string> _fedSpecies = new HashSet<string>(StringComparer.Ordinal);
        // 曾经获得过的遗物种类（SpecialTreasures.Kind）；卖掉 / 收回 / 摆放之后成就也不会丢。
        private static readonly HashSet<string> _relics = new HashSet<string>(StringComparer.Ordinal);

        // 生命统计（随存档）
        internal struct Trophy
        {
            internal string Id;
            internal int Grade, Hundredths, Grams;
            internal bool IsTrophy;
            internal Trophy(string id, int grade, int cm, int grams=0, bool trophy=false)
            { Id=id; Grade=grade; Hundredths=cm; Grams=grams; IsTrophy=trophy; }
            internal static Trophy Capture(GameItem fish)
            {
                try
                {
                    if (fish == null) return default;
                    int grams = 0;
                    if (AquacultureHelper.IsFish(fish))
                        try { grams = AquacultureHelper.GetWeightGrams(fish); } catch { }
                    if (DredgeFishingMod.FindFishRecord(fish.identifier) == null)
                    {
                        if (!AquacultureHelper.IsFish(fish) || AquacultureHelper.IsGroup(fish)) return default;
                        var species = AquacultureHelper.GetSpecies(fish);
                        if (species == null || string.IsNullOrEmpty(species.speciesID) || species.speciesID.IndexOfAny(new[]{';','|',','}) >= 0) return default;
                        return new Trophy("@"+species.speciesID,8,0,grams);
                    }
                    return new Trophy(fish.identifier, DredgeFishingMod.GradeForItem(fish),
                        Mathf.RoundToInt(DredgeFishingMod.GetFloatTag(fish,"DREDGE_CM_TAG",0f)*100f),grams,DredgeFishingMod.IsTrophy(fish));
                }
                catch { return default; }
            }
            internal string Encode() => (Id ?? "") + ";" + Grade + ";" + Hundredths;
            internal static Trophy Read(string[] n,int i)
            {
                if (n.Length <= i+2 || string.IsNullOrEmpty(n[i])) return default;
                return new Trophy(n[i], ParseInt(n,i+1),ParseInt(n,i+2));
            }
        }
        internal static Trophy RareExample, BestSale;
        internal static long Sales;
        internal static int BestPrice;
        private static int _openedSeaChests;
        public static int OpenedSeaChests { get { EnsureLoaded(); return _openedSeaChests; } }
        public static int SacrificedFish { get { EnsureLoaded(); return _sacrifices; } }
        public static void CountSeaChest(string kind = null)
        {
            if (SaveManager.IsDecoding || !TideRoomState.IsReadyForSave) return;
            EnsureLoaded();
            if (_openedSeaChests < int.MaxValue) _openedSeaChests++;
            RecordModernChestKind(kind);
            SeasonAdd(5,1);
            Evaluate(false);
            SaveIfReady();
        }
        internal static void RecordSale(long paid, int price, Trophy fish)
        {
            if (paid <= 0 || price <= 0 || price > paid || string.IsNullOrEmpty(fish.Id)) return;
            try
            {
                EnsureLoaded();
                // Do not amplify Steam sale records with a custom markup. Cash is untouched.
                int scale = FishPricing.PricePercent;
                if (scale > 100)
                {
                    paid = Math.Max(1L, (long)Math.Round(paid * (100d / scale)));
                    price = Math.Max(1, (int)Math.Round(price * (100d / scale)));
                }
                Sales += Math.Min(paid, long.MaxValue-Sales);
                if (price > BestPrice) { BestPrice = price; BestSale = fish; }
                SaveIfReady();
            }
            catch (Exception e) { Debug.LogWarning("[DredgeFishing] sale stats: "+e.Message); }
        }
        [HarmonyLib.HarmonyPatch(typeof(RunStats), "OnItemSold")]
        internal static class SoldPatch
        {
            private static void Postfix(GameItem item, int cost)
            {
                if (cost > 0) RecordSale(cost, cost, Trophy.Capture(item));
            }
        }

        private static int _casts, _caught, _rare, _legend, _fed, _gradeUps;
        private static int _seaBites, _seaGrown, _territory, _deaths, _maxDayCasts, _dayCaught, _nightCaught;
        private static int _highestGrade = -1;
        private static float _bestCm;
        private static int _unlockedFirstCount;
        // v3.21.0 祭坛与祝福统计
        private static int _sacrifices, _sacMaxGrade = -1, _blessCount, _blessMaxActive, _blessEpic, _blessGamble;
        // v3.23.0：累计刷新次数 / 刷新出棱彩 / 质变次数
        private static int _refreshCount, _transmuteCount, _refreshEpic;
        private static readonly HashSet<int> _blessIds = new HashSet<int>();

        private static bool _loaded;
        private static bool _suppressToast;
        private static int _cachedUniqueSpecies = -1, _cachedUniqueAber = -1;

        public static event Action OnChanged;

        // ------------------------------------------------------------------ 目录

        private static void EnsureCatalog()
        {
            if (_defs != null) return;
            _defs = new List<AchDef>(400);
            _byId = new Dictionary<string, AchDef>(StringComparer.Ordinal);
            _fishById = new Dictionary<string, FishRecord>(StringComparer.Ordinal);
            int order = 0;
            if (FishData.All != null)
            {
                for (int i = 0; i < FishData.All.Length; i++)
                {
                    FishRecord f = FishData.All[i];
                    if (f == null || string.IsNullOrEmpty(f.Id)) continue;
                    _fishById[f.Id] = f;
                    if (!f.Aberration)
                    {
                        AddDef(new AchDef
                        {
                            Id = "first:" + f.Id, Cat = CatFirst, Stat = "fish_first", FishId = f.Id,
                            Target = 1, Points = 10, Order = order++
                        });
                    }
                }
                for (int i = 0; i < FishData.All.Length; i++)
                {
                    FishRecord f = FishData.All[i];
                    if (f == null || string.IsNullOrEmpty(f.Id) || f.Aberration) continue;
                    AddDef(new AchDef
                    {
                        Id = "ten:" + f.Id, Cat = CatTen, Stat = "fish_count", FishId = f.Id,
                        Target = 10, Points = 20, Order = order++, Badge = "x10"
                    });
                }
                for (int i = 0; i < FishData.All.Length; i++)
                {
                    FishRecord f = FishData.All[i];
                    if (f == null || string.IsNullOrEmpty(f.Id) || !f.Aberration) continue;
                    AddDef(new AchDef
                    {
                        Id = "ab_first:" + f.Id, Cat = CatAb, Stat = "ab_first", FishId = f.Id,
                        Target = 1, Points = 15, Order = order++
                    });
                }
            }
            // v3.20.0 遗物收藏：13 件深空遗物各 1 项 + 集齐全部 1 项里程碑。
            if (SpecialTreasures.All != null)
            {
                for (int i = 0; i < SpecialTreasures.All.Length; i++)
                {
                    TreasureDef t = SpecialTreasures.All[i];
                    if (t == null || string.IsNullOrEmpty(t.Kind)) continue;
                    AddDef(new AchDef
                    {
                        Id = RelicIdPrefix + t.Kind, Cat = CatRelic, Stat = "relic", RelicKind = t.Kind,
                        Target = 1, Points = RelicPoints(t), Order = order++
                    });
                }
                AddDef(new AchDef
                {
                    Id = RelicAllId, Cat = CatRelic, Stat = "relicCount",
                    Target = Mathf.Max(1, SpecialTreasures.All.Length), Points = 100, Order = order++, IconKey = "ach_relics"
                });
            }
            // v3.21.0 祭坛与祝福成就
            for (int i = 0; i < ExtraAltarDefs.Length; i++)
            {
                ExtraDef e = ExtraAltarDefs[i];
                AddDef(new AchDef
                {
                    Id = "altar:" + e.Id, Cat = CatAltar, Stat = e.Stat, Target = Mathf.Max(1, e.Target),
                    Points = e.Points, Order = order++, IconKey = e.Icon
                });
            }
            for (int i = 0; i < ExtraDefs.Length; i++)
            {
                ExtraDef e = ExtraDefs[i];
                AddDef(new AchDef
                {
                    Id = "m:" + e.Id, Cat = CatMile, Stat = e.Stat, Target = Mathf.Max(1, e.Target),
                    Points = e.Points, Order = order++, IconKey = e.Icon
                });
            }
            AppendModernDefs(ref order);
        }

        private static void AddDef(AchDef def)
        {
            _defs.Add(def);
            _byId[def.Id] = def;
        }

        public static int TotalCount { get { EnsureCatalog(); return _defs.Count; } }
        public static int UnlockedCount { get { EnsureLoaded(); return _unlocked.Count; } }
        public static int UnlockedFirstCount { get { EnsureLoaded(); return _unlockedFirstCount; } }

        public static int CategoryTotal(string cat)
        {
            EnsureCatalog();
            if (string.IsNullOrEmpty(cat) || cat == "all") return _defs.Count;
            int n = 0;
            for (int i = 0; i < _defs.Count; i++) if (_defs[i].Cat == cat) n++;
            return n;
        }

        public static int CategoryUnlocked(string cat)
        {
            EnsureCatalog(); EnsureLoaded();
            int n = 0;
            for (int i = 0; i < _defs.Count; i++)
                if ((string.IsNullOrEmpty(cat) || cat == "all" || _defs[i].Cat == cat) && _unlocked.Contains(_defs[i].Id)) n++;
            return n;
        }

        public static int TotalPoints
        {
            get
            {
                EnsureCatalog(); EnsureLoaded();
                int p = 0;
                for (int i = 0; i < _defs.Count; i++)
                    if (_unlocked.Contains(_defs[i].Id)) p += _defs[i].Points;
                return p;
            }
        }

        public static int EarnedPoints(string cat)
        {
            EnsureCatalog(); EnsureLoaded();
            int p = 0;
            for (int i = 0; i < _defs.Count; i++)
                if ((string.IsNullOrEmpty(cat) || cat == "all" || _defs[i].Cat == cat) && _unlocked.Contains(_defs[i].Id)) p += _defs[i].Points;
            return p;
        }

        public static IReadOnlyList<AchDef> AllDefs { get { EnsureCatalog(); return _defs; } }

        // ------------------------------------------------------------------ 文案

        public static string TitleOf(AchDef d)
        {
            if (d == null) return "";
            if (!string.IsNullOrEmpty(d.FishId))
            {
                FishRecord f = FishById(d.FishId);
                string name = f != null ? Loc.FishName(f) : d.FishId;
                if (d.Cat == CatTen) return Loc.T("ach.ten.title", name);
                if (d.Cat == CatAb) return Loc.T("ach.ab.title", name);
                return Loc.T("ach.first.title", name);
            }
            if (d.Cat == CatRelic)
            {
                if (!string.IsNullOrEmpty(d.RelicKind)) return Loc.T("ach.relic.title", RelicName(d.RelicKind));
                return Loc.T("ach.relic_all.title");
            }
            if (d.Cat == CatAltar) return Loc.T("ach.altar." + d.Id.Substring(6) + ".title");
            return Loc.T("ach." + d.Id.Substring(2) + ".title");
        }

        public static string DescOf(AchDef d)
        {
            if (d == null) return "";
            if (!string.IsNullOrEmpty(d.FishId))
            {
                FishRecord f = FishById(d.FishId);
                string name = f != null ? Loc.FishName(f) : d.FishId;
                if (d.Cat == CatTen) return Loc.T("ach.ten.desc", name, d.Target);
                if (d.Cat == CatAb) return Loc.T("ach.ab.desc", name);
                return Loc.T("ach.first.desc", name);
            }
            if (d.Cat == CatRelic)
            {
                if (!string.IsNullOrEmpty(d.RelicKind)) return Loc.T("ach.relic.desc", RelicName(d.RelicKind));
                return Loc.T("ach.relic_all.desc", d.Target);
            }
            if (d.Cat == CatAltar) return Loc.T("ach.altar." + d.Id.Substring(6) + ".desc", d.Target);
            return Loc.T("ach." + d.Id.Substring(2) + ".desc");
        }

        private static string RelicName(string kind)
        {
            string key = "treasure." + kind + ".name";
            string name = Loc.T(key);
            if (string.IsNullOrEmpty(name) || name == key) return kind ?? "";
            return name;
        }

        public static FishRecord FishById(string id)
        {
            EnsureCatalog();
            FishRecord f;
            return _fishById.TryGetValue(id ?? "", out f) ? f : null;
        }

        // ------------------------------------------------------------------ 图标

        private static readonly Dictionary<string, Sprite> _iconCache = new Dictionary<string, Sprite>(StringComparer.OrdinalIgnoreCase);

        public static Sprite IconOf(AchDef d)
        {
            if (d == null) return null;
            if (!string.IsNullOrEmpty(d.FishId))
            {
                FishRecord f = FishById(d.FishId);
                Sprite sp = f != null ? DredgeFishingMod.GetModSprite(f.Sprite) : null;
                if (sp != null) return sp;
                return CustomIcon("ach_trophy");
            }
            if (!string.IsNullOrEmpty(d.RelicKind))
            {
                TreasureDef td = SpecialTreasures.Find(d.RelicKind);
                Sprite sp = td != null ? SpecialTreasures.Icon(td) : null;
                if (sp != null) return sp;
                return CustomIcon("ach_relics");
            }
            if (!string.IsNullOrEmpty(d.IconKey) && d.IconKey.StartsWith("item:", StringComparison.Ordinal))
            {
                try
                {
                    Sprite item = DredgeFishingMod.GetModSprite(d.IconKey.Substring(5));
                    if (item != null) return item;
                }
                catch { }
                return CustomIcon("ach_trophy");
            }
            return CustomIcon(d.IconKey);
        }

        private static Texture2D _ocean;
        internal static bool OceanIcon(string key) => !string.IsNullOrEmpty(key) &&
            (key.StartsWith("ach_medals_",StringComparison.Ordinal) ||
             key.StartsWith("ach_openings_",StringComparison.Ordinal) ||
             key.StartsWith("ach_rearing_",StringComparison.Ordinal));

        private static Sprite OceanSprite(string key)
        {
            if (_ocean==null)
            {
                var tex=new Texture2D(2,2,TextureFormat.RGBA32,true);
                var bytes=EmbeddedAssets.LoadBytes("Textures/Achievements/ach_ocean.png");
                if (bytes==null || !tex.LoadImage(bytes,true)) { UnityEngine.Object.Destroy(tex); return null; }
                tex.name="dredge_milestones";
                tex.filterMode=FilterMode.Trilinear;
                tex.wrapMode=TextureWrapMode.Clamp;
                _ocean=tex;
            }
            int col=key[key.Length-1]-'0';
            int row=key.StartsWith("ach_medals_",StringComparison.Ordinal)?0:key.StartsWith("ach_openings_",StringComparison.Ordinal)?1:2;
            int left=col==0?0:col==1?420:837, right=col==0?420:col==1?837:1263;
            int cut=col==2?763:770;
            int top=row==0?0:row==1?417:cut, bottom=row==0?417:row==1?cut:1245;
            var rect=new Rect(left,_ocean.height-bottom,right-left,bottom-top);
            var sprite=Sprite.Create(_ocean,rect,new Vector2(.5f,.5f),100f,0,SpriteMeshType.FullRect);
            sprite.name=key;
            return sprite;
        }

        public static Sprite CustomIcon(string key)
        {
            if (string.IsNullOrEmpty(key)) key = "ach_trophy";
            Sprite sp;
            if (_iconCache.TryGetValue(key, out sp) && sp != null) return sp;
            try
            {
                if (OceanIcon(key))
                {
                    sp=OceanSprite(key);
                    if(sp!=null) return _iconCache[key]=sp;
                    return CustomIcon("ach_trophy");
                }
                byte[] bytes = EmbeddedAssets.LoadBytes("Textures/Achievements/" + key + ".png");
                if (bytes != null && bytes.Length > 0)
                {
                    Texture2D tex = new Texture2D(2, 2, TextureFormat.RGBA32, false);
                    if (ImageConversion.LoadImage(tex, bytes, false))
                    {
                        tex.name = "dredge_" + key;
                        tex.filterMode = FilterMode.Point;
                        tex.wrapMode = TextureWrapMode.Clamp;
                        tex.Apply(false, false);
                        sp = Sprite.Create(tex, new Rect(0f, 0f, tex.width, tex.height), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect);
                        sp.name = key;
                        _iconCache[key] = sp;
                        return sp;
                    }
                }
            }
            catch (Exception e)
            {
                Debug.LogWarning("[DredgeFishing] achievement icon load failed (" + key + "): " + e.Message);
            }
            // 兜底：用金色小方块，绝不空白
            Texture2D fb = new Texture2D(2, 2, TextureFormat.RGBA32, false);
            fb.SetPixels(new[] { new Color(0.78f, 0.61f, 0.27f, 1f), new Color(0.78f, 0.61f, 0.27f, 1f), new Color(0.78f, 0.61f, 0.27f, 1f), new Color(0.78f, 0.61f, 0.27f, 1f) });
            fb.Apply();
            fb.filterMode = FilterMode.Point;
            sp = Sprite.Create(fb, new Rect(0f, 0f, 2f, 2f), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect);
            _iconCache[key] = sp;
            return sp;
        }

        // ------------------------------------------------------------------ 进度

        private static int StatValue(string stat)
        {
            switch (stat)
            {
                case "medals": return CodexBook.TrophyTotal;
                case "openings": return _openedSeaChests;
                case "rearing": return longest;
                case "totalCasts": return _casts;
                case "totalCaught": return _caught;
                case "uniqueSpecies": return CountUniqueSpecies();
                case "uniqueAber": return CountUniqueAber();
                case "grade2": return _highestGrade >= 2 ? 1 : 0;
                case "grade3": return _highestGrade >= 3 ? 1 : 0;
                case "grade4": return _highestGrade >= 4 ? 1 : 0;
                case "grade5": return _highestGrade >= 5 ? 1 : 0;
                case "grade6": return _highestGrade >= 6 ? 1 : 0;
                case "legendCaught": return _legend;
                case "maxCm": return Mathf.FloorToInt(_bestCm);
                case "dayCaught": return _dayCaught;
                case "nightCaught": return _nightCaught;
                case "maxDayCasts": return _maxDayCasts;
                case "totalFed": return _fed;
                case "fedSpecies": return _fedSpecies.Count;
                case "gradeUps": return _gradeUps;
                case "seaweedBites": return _seaBites;
                case "seaweedGrown": return _seaGrown;
                case "territoryBites": return _territory;
                case "fishDeaths": return _deaths;
                case "unlocked": return _unlocked.Count;
                case "firstCount": return _unlockedFirstCount;
                // v3.21.0 祭坛与祝福
                case "sacrifices": return _sacrifices;
                case "altarTotal": return TideRoomState.AltarTotal;
                case "sacRare": return _sacMaxGrade >= 4 ? 1 : 0;
                case "sacLegend": return _sacMaxGrade >= 6 ? 1 : 0;
                case "sacAberrant": return _sacMaxGrade >= 7 ? 1 : 0;
                case "blessings": return _blessCount;
                case "blessEpic": return _blessEpic >= 1 ? 1 : 0;
                case "blessGamble": return _blessGamble >= 1 ? 1 : 0;
                case "blessMaxActive": return _blessMaxActive;
                case "blessDistinct": return _blessIds.Count;
                case "blessRefresh": return _refreshCount;
                case "blessRefreshEpic": return _refreshEpic >= 1 ? 1 : 0;
                case "blessTransmute": return _transmuteCount;
            }
            return ModernStat(stat);
        }

        private static int CountUniqueSpecies()
        {
            if (_cachedUniqueSpecies >= 0) return _cachedUniqueSpecies;
            int n = 0;
            try
            {
                for (int i = 0; i < FishData.All.Length; i++)
                {
                    FishRecord f = FishData.All[i];
                    if (f != null && !f.Aberration && CodexBook.CountOf(f.Id) > 0) n++;
                }
            }
            catch { }
            _cachedUniqueSpecies = n;
            return n;
        }

        private static int CountUniqueAber()
        {
            if (_cachedUniqueAber >= 0) return _cachedUniqueAber;
            int n = 0;
            try
            {
                for (int i = 0; i < FishData.All.Length; i++)
                {
                    FishRecord f = FishData.All[i];
                    if (f != null && f.Aberration && CodexBook.CountOf(f.Id) > 0) n++;
                }
            }
            catch { }
            _cachedUniqueAber = n;
            return n;
        }

        public static int ProgressOf(AchDef d)
        {
            EnsureCatalog(); EnsureLoaded();
            if (d == null) return 0;
            switch (d.Stat)
            {
                case "fish_first":
                case "ab_first":
                    return Mathf.Min(1, CodexBook.CountOf(d.FishId));
                case "fish_count":
                    return Mathf.Min(d.Target, CodexBook.CountOf(d.FishId));
                case "relic":
                    return !string.IsNullOrEmpty(d.RelicKind) && _relics.Contains(d.RelicKind) ? 1 : 0;
                case "relicCount":
                    return Mathf.Min(d.Target, _relics.Count);
            }
            return Mathf.Min(d.Target, Mathf.Max(0, StatValue(d.Stat)));
        }

        public static bool IsUnlocked(string id)
        {
            EnsureLoaded();
            return !string.IsNullOrEmpty(id) && _unlocked.Contains(id);
        }

        public static List<AchView> Query(string cat, int filter, int first, int pageSize, out int totalMatches)
        {
            EnsureCatalog(); EnsureLoaded();
            List<AchView> all = new List<AchView>();
            for (int i = 0; i < _defs.Count; i++)
            {
                AchDef d = _defs[i];
                if (!string.IsNullOrEmpty(cat) && cat != "all" && d.Cat != cat) continue;
                bool on = _unlocked.Contains(d.Id);
                if (filter == 1 && !on) continue;     // 已获得
                if (filter == 2 && on) continue;      // 未获得
                all.Add(new AchView
                {
                    Def = d, Unlocked = on, Progress = ProgressOf(d), Target = d.Target,
                    Title = TitleOf(d), Desc = DescOf(d), Icon = IconOf(d), Badge = d.Badge
                });
            }
            totalMatches = all.Count;
            int start = Mathf.Clamp(first, 0, totalMatches);
            int count = Mathf.Min(pageSize, totalMatches - start);
            if (count < 0) count = 0;
            return all.GetRange(start, count);
        }

        // ------------------------------------------------------------------ 解锁与评估

        private static void Unlock(AchDef d, bool silent, List<AchDef> newly)
        {
            if (d == null || _unlocked.Contains(d.Id)) return;
            _unlocked.Add(d.Id);
            if (!silent) SeasonAdd(2,d.Points);
            if (d.Cat == CatFirst) _unlockedFirstCount++;
            if (newly != null) newly.Add(d);
        }

        private static bool Evaluate(bool silent)
        {
            EnsureCatalog(); EnsureLoaded();
            List<AchDef> newly = silent ? null : new List<AchDef>();
            int before = _unlocked.Count;
            for (int pass = 0; pass < 6; pass++)
            {
                bool added = false;
                for (int i = 0; i < _defs.Count; i++)
                {
                    AchDef d = _defs[i];
                    if (_unlocked.Contains(d.Id)) continue;
                    if (ProgressOf(d) >= d.Target)
                    {
                        Unlock(d, silent, newly);
                        added = true;
                    }
                }
                if (!added) break;
            }
            bool changed = _unlocked.Count != before;
            if (changed && !silent)
            {
                // 仅显示最靠前的一条奖励提示，其余进队列
                if (newly != null) AchievementToast.EnqueueMany(newly);
                try { OnChanged?.Invoke(); } catch { }
            }
            else if (changed && silent)
            {
                try { OnChanged?.Invoke(); } catch { }
            }
            return changed;
        }

        private static void SaveIfReady()
        {
            try { if (TideRoomState.IsReadyForSave) TideRoomState.Save(); } catch { }
        }

        // ------------------------------------------------------------------ 事件入口

        public static void EnsureLoaded()
        {
            if (!_loaded) LoadFromBlob("");
        }

        public static void ResetForNewGame()
        {
            EnsureCatalog();
            _unlocked.Clear();
            _fedSpecies.Clear();
            _relics.Clear();
            _blessIds.Clear();
            ResetModern();
            claimed=longest=0; ClearSeason(); Sales = 0; BestPrice = 0; _openedSeaChests = 0; RareExample = BestSale = default;
            _casts = 0; _caught = 0; _rare = 0; _legend = 0; _fed = 0; _gradeUps = 0;
            _seaBites = 0; _seaGrown = 0; _territory = 0; _deaths = 0; _maxDayCasts = 0;
            _dayCaught = 0; _nightCaught = 0; _highestGrade = -1; _bestCm = 0f; _unlockedFirstCount = 0;
            _sacrifices = 0; _sacMaxGrade = -1; _blessCount = 0; _blessMaxActive = 0; _blessEpic = 0; _blessGamble = 0;
            _cachedUniqueSpecies = -1; _cachedUniqueAber = -1;
            _loaded = true;
        }

        /// <summary>抛竿成功（在 TideRoomState 增加今日次数之后调用）。</summary>
        public static void OnCast(int castsToday, bool save)
        {
            EnsureLoaded();
            _casts++;
            SeasonAdd(0,1);
            if (castsToday > _maxDayCasts) _maxDayCasts = castsToday;
            bool changed = Evaluate(false);
            if (changed || save) SaveIfReady();
        }

        /// <summary>钓到/获得一条鱼（在 CodexBook.RecordCatch 把次数 +1 之后调用）。</summary>
        public static void OnFishCaught(FishRecord f, int grade, float cm)
        {
            if (f == null) return;
            EnsureLoaded();
            _caught++;
            if (cm > _bestCm) _bestCm = cm;
            if (cm > 0f) { _cachedUniqueSpecies = -1; _cachedUniqueAber = -1; }
            if (!f.Aberration && grade >= 0 && grade <= 6 && grade > _highestGrade) _highestGrade = grade;
            if (grade >= 5)
            {
                _rare++;
                int length = Mathf.RoundToInt(cm*100f);
                if (grade > RareExample.Grade || (grade == RareExample.Grade && length > RareExample.Hundredths))
                    RareExample = new Trophy(f.Id,grade,length);
            }
            if (!f.Aberration && grade >= 6) _legend++;
            string active = f.Active ?? "both";
            if (active == "day" || active == "both") _dayCaught++;
            if (active == "night" || active == "both") _nightCaught++;
            bool changed = Evaluate(false);
            if (changed || grade >= 5) SaveIfReady();
        }

        /// <summary>鱼在收藏室鱼缸或科技鱼箱吃了一次零食。</summary>
        public static void OnFishFed(string fishId, bool gradeUp, bool save = true)
        {
            EnsureLoaded();
            _fed++;
            if (!string.IsNullOrEmpty(fishId))
            {
                string sp = fishId;
                FishRecord f = FishById(sp);
                if (f != null) sp = f.Id;
                _fedSpecies.Add(sp);
            }
            if (gradeUp) _gradeUps++;
            bool changed = Evaluate(false);
            if (changed || save) SaveIfReady();
        }

        public static void OnGradeUp()
        {
            EnsureLoaded();
            _gradeUps++;
            if (Evaluate(false)) SaveIfReady();
        }

        public static void OnSeaweedBite()
        {
            if (!_loaded) EnsureLoaded();
            _seaBites++;
            if (Evaluate(false)) SaveIfReady();
        }

        public static void OnSeaweedGrown()
        {
            if (!_loaded) EnsureLoaded();
            _seaGrown++;
            if (Evaluate(false)) SaveIfReady();
        }

        public static void OnTerritoryBite()
        {
            if (!_loaded) EnsureLoaded();
            if (_territory >= 1) return;
            _territory = 1;
            if (Evaluate(false)) SaveIfReady();
        }

        public static void OnFishDied()
        {
            if (!_loaded) EnsureLoaded();
            _deaths++;
            if (Evaluate(false)) SaveIfReady();
        }

        /// <summary>钓到 / 开箱 / 放入收藏室等方式获得一件遗物时调用（只记录种类，卖掉后成就也保留）。</summary>
        public static void OnRelicObtained(string kind)
        {
            if (string.IsNullOrEmpty(kind)) return;
            try { if (SpecialTreasures.Find(kind) == null) return; } catch { return; }
            EnsureLoaded();
            if (!_relics.Add(kind)) return;
            Evaluate(false);
            SaveIfReady();
        }

        private static readonly List<string> _relicScanBuffer = new List<string>(16);

        /// <summary>
        /// 兜底扫描：背包 / 展示柜 / 收藏室已摆放的遗物都算「已获得」，补齐成就与统计。
        /// 静默=true 用于读档补算，不弹右上角成就提示。
        /// </summary>
        public static bool ScanOwnedRelics(bool silent)
        {
            EnsureLoaded();
            bool added = false;
            try
            {
                EmporiumEntry emp = EmporiumEntry.Instance;
                if (emp != null)
                {
                    List<GameItem> all = emp.GetAllOwnedItems();
                    if (all != null)
                    {
                        for (int i = 0; i < all.Count; i++)
                        {
                            GameItem it = all[i];
                            if (it == null || !SpecialTreasures.IsTreasure(it)) continue;
                            TreasureDef def = SpecialTreasures.KindOf(it);
                            if (def != null && !string.IsNullOrEmpty(def.Kind) && _relics.Add(def.Kind)) added = true;
                        }
                    }
                }
            }
            catch { }
            try
            {
                _relicScanBuffer.Clear();
                TideRoomState.AppendPlacedTreasures(_relicScanBuffer);
                for (int i = 0; i < _relicScanBuffer.Count; i++)
                {
                    string k = _relicScanBuffer[i];
                    if (!string.IsNullOrEmpty(k) && SpecialTreasures.Find(k) != null && _relics.Add(k)) added = true;
                }
            }
            catch { }
            bool changed = added;
            if (Evaluate(silent)) changed = true;
            if (changed) SaveIfReady();
            return changed;
        }

        public static bool HasRelicSeen(string kind)
        {
            EnsureLoaded();
            return !string.IsNullOrEmpty(kind) && _relics.Contains(kind);
        }

        public static int RelicSeenCount { get { EnsureLoaded(); return _relics.Count; } }

        // ------------------------------------------------------------------ v3.21.0 祭坛与祝福事件入口

        /// <summary>石祭坛献祭成功时调用：fishCount=本次献祭鱼数，maxGrade=本次献祭鱼中的最高品级（-1 表示无）。</summary>
        public static void OnSacrifice(int fishCount, int maxGrade)
        {
            EnsureLoaded();
            if (fishCount <= 0) return;
            _sacrifices += fishCount;
            SeasonAdd(1,fishCount);
            if (maxGrade > _sacMaxGrade) _sacMaxGrade = maxGrade;
            Evaluate(false);
            SaveIfReady();
        }

        /// <summary>卡牌三选一选定祝福后调用：id=祝福编号，rarity=稀有度（0/1/2），activeDistinct=选定后同时持有的不同祝福数。</summary>
        public static void OnBlessingChosen(int id, int rarity, int activeDistinct)
        {
            EnsureLoaded();
            if (id <= 0) return;
            _blessCount++;
            _blessIds.Add(id);
            if (rarity >= AltarSystem.RarityEpic) _blessEpic = 1;
            if (id == AltarSystem.BlessGamble) _blessGamble = 1;
            if (activeDistinct > _blessMaxActive) _blessMaxActive = activeDistinct;
            Evaluate(false);
            SaveIfReady();
        }

        /// <summary>v3.23.0：在赐福卡牌界面刷新了一张海克斯后调用（gotEpic=刷新出来的新卡是棱彩）。</summary>
        public static void OnBlessingRefreshed(bool gotEpic)
        {
            EnsureLoaded();
            _refreshCount++;
            if (gotEpic) _refreshEpic = 1;
            Evaluate(false);
            SaveIfReady();
        }

        /// <summary>v3.23.0：选中并触发「质变」后调用。</summary>
        public static void OnBlessingTransmuted()
        {
            EnsureLoaded();
            _transmuteCount++;
            Evaluate(false);
            SaveIfReady();
        }

        public static int BlessingSeenCount { get { EnsureLoaded(); return _blessIds.Count; } }

        // ------------------------------------------------------------------ 存档

        public static bool HasAnyData
        {
            get
            {
                EnsureLoaded();
                return _openedSeaChests > 0 || Sales > 0 || _unlocked.Count > 0 || _casts > 0 || _caught > 0 || _fed > 0 || _bestCm > 0f
                    || _sacrifices > 0 || _blessCount > 0 || TideRoomState.AltarTotal > 0 || ModernHasData;
            }
        }

        public static string ExportBlob()
        {
            EnsureLoaded();
            try
            {
                StringBuilder sb = new StringBuilder(8192);
                sb.Append("1|");
                List<string> ids = new List<string>(_unlocked);
                ids.Sort(StringComparer.Ordinal);
                sb.Append(string.Join(";", ids.ToArray()));
                sb.Append('|')
                  .Append(_casts).Append(';').Append(_caught).Append(';').Append(_rare).Append(';')
                  .Append(_legend).Append(';').Append(_fed).Append(';').Append(_gradeUps).Append(';')
                  .Append(_seaBites).Append(';').Append(_seaGrown).Append(';').Append(_territory).Append(';')
                  .Append(_deaths).Append(';').Append(_maxDayCasts).Append(';').Append(_dayCaught).Append(';')
                  .Append(_nightCaught).Append(';').Append(_highestGrade + 1).Append(';')
                  .Append(_bestCm.ToString("0.##", CultureInfo.InvariantCulture))
                  .Append(';').Append(Sales.ToString(CultureInfo.InvariantCulture)).Append(';').Append(BestPrice)
                  .Append(';').Append(RareExample.Encode()).Append(';').Append(BestSale.Encode()).Append(';').Append(BestSale.Grams).Append(';').Append(_openedSeaChests).Append(';').Append(BestSale.IsTrophy ? 1 : 0);
                WriteSeason(sb);
                sb.Append('|');
                List<string> fed = new List<string>(_fedSpecies);
                fed.Sort(StringComparer.Ordinal);
                sb.Append(string.Join(",", fed.ToArray()));
                // v3.20.0：曾经获得过的遗物种类，追加为第 5 段（旧存档没有这一段，读档时自动兼容）。
                sb.Append('|');
                List<string> relics = new List<string>(_relics);
                relics.Sort(StringComparer.Ordinal);
                sb.Append(string.Join(",", relics.ToArray()));
                // v3.21.0：第 6 段 = 祭坛/祝福统计（献祭数;求得祝福数;同时最多持有种数;最高献祭品级+1;是否选过棱彩;是否选过赌局），
                // 第 7 段 = 曾经求得过的祝福编号（逗号分隔）。旧存档没有这两段，读档时自动兼容。
                sb.Append('|')
                  .Append(_sacrifices).Append(';').Append(_blessCount).Append(';')
                  .Append(_blessMaxActive).Append(';').Append(_sacMaxGrade + 1).Append(';')
                  .Append(_blessEpic).Append(';').Append(_blessGamble)
                  // v3.23.0：追加 3 个字段（累计刷新、质变次数、刷新出棱彩）——旧存档第 6 段较短，读档按长度兼容
                  .Append(';').Append(_refreshCount).Append(';').Append(_transmuteCount).Append(';').Append(_refreshEpic);
                sb.Append('|');
                List<int> bIds = new List<int>(_blessIds);
                bIds.Sort();
                for (int i = 0; i < bIds.Count; i++)
                {
                    if (i > 0) sb.Append(',');
                    sb.Append(bIds[i]);
                }
                sb.Append('|').Append(claimed).Append(';').Append(longest);
                WriteModern(sb);
                return sb.ToString();
            }
            catch (Exception e)
            {
                Debug.LogWarning("[DredgeFishing] achievement export failed: " + e.Message);
                return "";
            }
        }

        public static void LoadFromBlob(string raw)
        {
            EnsureCatalog();
            _unlocked.Clear();
            _fedSpecies.Clear();
            _relics.Clear();
            _blessIds.Clear();
            ResetModern();
            claimed=longest=0; ClearSeason(); Sales = 0; BestPrice = 0; _openedSeaChests = 0; RareExample = BestSale = default;
            _casts = 0; _caught = 0; _rare = 0; _legend = 0; _fed = 0; _gradeUps = 0;
            _seaBites = 0; _seaGrown = 0; _territory = 0; _deaths = 0; _maxDayCasts = 0;
            _dayCaught = 0; _nightCaught = 0; _highestGrade = -1; _bestCm = 0f; _unlockedFirstCount = 0;
            _sacrifices = 0; _sacMaxGrade = -1; _blessCount = 0; _blessMaxActive = 0; _blessEpic = 0; _blessGamble = 0;
            _refreshCount = 0; _transmuteCount = 0; _refreshEpic = 0;
            _cachedUniqueSpecies = -1; _cachedUniqueAber = -1;
            _loaded = true;
            if (string.IsNullOrEmpty(raw)) return;
            try
            {
                string[] p = raw.Split('|');
                if (p.Length < 2) return;
                if (p.Length > 8) ReadModern(p[8]);
                if (p.Length>7)
                {
                    var awards=p[7].Split(';');
                    claimed=Mathf.Clamp(ParseInt(awards,0),0,Gates.Length);
                    longest=Math.Max(0,ParseInt(awards,1));
                }

                if (!string.IsNullOrEmpty(p[1]))
                {
                    string[] ids = p[1].Split(';');
                    for (int i = 0; i < ids.Length; i++)
                    {
                        AchDef d;
                        if (!string.IsNullOrEmpty(ids[i]) && _byId.TryGetValue(ids[i], out d) && _unlocked.Add(ids[i]))
                        {
                            if (d.Cat == CatFirst) _unlockedFirstCount++;
                        }
                    }
                }
                if (p.Length >= 3 && !string.IsNullOrEmpty(p[2]))
                {
                    string[] n = p[2].Split(';');
                    _casts = ParseInt(n, 0); _caught = ParseInt(n, 1); _rare = ParseInt(n, 2); _legend = ParseInt(n, 3);
                    _fed = ParseInt(n, 4); _gradeUps = ParseInt(n, 5); _seaBites = ParseInt(n, 6); _seaGrown = ParseInt(n, 7);
                    _territory = ParseInt(n, 8); _deaths = ParseInt(n, 9); _maxDayCasts = ParseInt(n, 10);
                    _dayCaught = ParseInt(n, 11); _nightCaught = ParseInt(n, 12); _highestGrade = ParseInt(n, 13) - 1;
                    if (n.Length > 14) float.TryParse(n[14], NumberStyles.Float, CultureInfo.InvariantCulture, out _bestCm);
                    if (n.Length > 15 && long.TryParse(n[15],NumberStyles.None,CultureInfo.InvariantCulture,out long sales)) Sales=sales;
                    BestPrice = ParseInt(n,16);
                    RareExample = Trophy.Read(n,17);
                    BestSale = Trophy.Read(n,20);
                    BestSale.Grams = ParseInt(n,23);
                    _openedSeaChests = ParseInt(n,24);
                    BestSale.IsTrophy = ParseInt(n,25)==1;
                    ReadSeason(n);
                    longest=Math.Max(longest,scores[4]);
                }
                if (p.Length >= 4 && !string.IsNullOrEmpty(p[3]))
                {
                    string[] fed = p[3].Split(',');
                    for (int i = 0; i < fed.Length; i++) if (!string.IsNullOrEmpty(fed[i])) _fedSpecies.Add(fed[i]);
                }
                if (p.Length >= 5 && !string.IsNullOrEmpty(p[4]))
                {
                    string[] relics = p[4].Split(',');
                    for (int i = 0; i < relics.Length; i++)
                    {
                        string k = relics[i];
                        if (!string.IsNullOrEmpty(k) && SpecialTreasures.Find(k) != null) _relics.Add(k);
                    }
                }
                // v3.21.0：祭坛/祝福统计与已见祝福编号
                if (p.Length >= 6 && !string.IsNullOrEmpty(p[5]))
                {
                    string[] an = p[5].Split(';');
                    _sacrifices = ParseInt(an, 0); _blessCount = ParseInt(an, 1); _blessMaxActive = ParseInt(an, 2);
                    _sacMaxGrade = ParseInt(an, 3) - 1; _blessEpic = ParseInt(an, 4) > 0 ? 1 : 0;
                    _blessGamble = ParseInt(an, 5) > 0 ? 1 : 0;
                    _refreshCount = ParseInt(an, 6); _transmuteCount = ParseInt(an, 7);
                    _refreshEpic = ParseInt(an, 8) > 0 ? 1 : 0;
                }
                if (p.Length >= 7 && !string.IsNullOrEmpty(p[6]))
                {
                    string[] bids = p[6].Split(',');
                    for (int i = 0; i < bids.Length; i++)
                    {
                        int bid;
                        if (int.TryParse(bids[i], NumberStyles.Integer, CultureInfo.InvariantCulture, out bid)
                            && bid >= 1 && bid <= AltarSystem.BlessCount) _blessIds.Add(bid);
                    }
                }
                // 兜底：已解锁的遗物成就也回填到 _relics，避免第 5 段缺失时进度显示不一致。
                for (int i = 0; i < _defs.Count; i++)
                {
                    AchDef rd = _defs[i];
                    if (rd.Cat == CatRelic && !string.IsNullOrEmpty(rd.RelicKind) &&
                        _unlocked.Contains(rd.Id)) _relics.Add(rd.RelicKind);
                }
            }
            catch (Exception e)
            {
                Debug.LogWarning("[DredgeFishing] achievement parse failed: " + e.Message);
            }
        }

        private static int ParseInt(string[] arr, int idx)
        {
            if (arr == null || idx < 0 || idx >= arr.Length) return 0;
            int v;
            return int.TryParse(arr[idx], NumberStyles.Integer, CultureInfo.InvariantCulture, out v) ? Mathf.Max(0, v) : 0;
        }

        /// <summary>
        /// 读档完成、CodexBook 已就绪后调用：
        ///   · 旧存档（没有 achBlob）按图鉴捕获次数/最大体长/鱼种数补算已得成就与累计统计；
        ///   · 即使已有 achBlob，也用图鉴兜底补齐漏记的首钓/十钓/畸变成就（不弹窗）。
        /// </summary>
        public static void OnSaveLoaded()
        {
            EnsureCatalog(); EnsureLoaded();
            bool changed = false;
            _suppressToast = true;
            try
            {
                int sumCount = 0;
                float maxCm = 0f;
                for (int i = 0; i < FishData.All.Length; i++)
                {
                    FishRecord f = FishData.All[i];
                    if (f == null) continue;
                    int count = CodexBook.CountOf(f.Id);
                    if (count <= 0)
                    {
                        DexRecord rec = CodexBook.FindRecord(f.Id);
                        if (rec != null && rec.maxCm > maxCm) maxCm = rec.maxCm;
                        continue;
                    }
                    sumCount += count;
                    DexRecord r = CodexBook.FindRecord(f.Id);
                    if (r != null && r.maxCm > maxCm) maxCm = r.maxCm;
                    string fid = f.Aberration ? "ab_first:" + f.Id : "first:" + f.Id;
                    AchDef fd;
                    if (_byId.TryGetValue(fid, out fd) && !_unlocked.Contains(fid))
                    {
                        Unlock(fd, true, null); changed = true;
                    }
                    if (!f.Aberration && count >= 10)
                    {
                        AchDef td;
                        if (_byId.TryGetValue("ten:" + f.Id, out td) && !_unlocked.Contains(td.Id))
                        {
                            Unlock(td, true, null); changed = true;
                        }
                    }
                    }
                _cachedUniqueSpecies = -1; _cachedUniqueAber = -1;
                if (sumCount > _caught) { _caught = sumCount; changed = true; }
                if (maxCm > _bestCm) { _bestCm = maxCm; changed = true; }
                if (_caught > 0 && _casts < _caught) { _casts = _caught; changed = true; }
                // v3.20.0：旧存档补算已持有 / 收藏室已摆放的遗物成就（不弹窗）。
                if (ScanOwnedRelics(true)) changed = true;
                if (BackfillModernTools()) changed = true;
                // v3.21.0：把当前身上仍持有的祝福并入「已见祝福」兜底（旧档没有第 7 段），同时刷新同时持有记录。
                try
                {
                    IReadOnlyList<BlessEntry> curBless = TideRoomState.Blessings;
                    if (curBless != null)
                    {
                        for (int i = 0; i < curBless.Count; i++)
                        {
                            BlessEntry be = curBless[i];
                            if (be != null && be.id >= 1 && be.left > 0 && _blessIds.Add(be.id)) changed = true;
                        }
                    }
                    int activeDistinct = AltarSystem.ActiveDistinctCount();
                    if (activeDistinct > _blessMaxActive) { _blessMaxActive = activeDistinct; changed = true; }
                }
                catch { }
            }
            catch (Exception e)
            {
                Debug.LogWarning("[DredgeFishing] achievement backfill failed: " + e.Message);
            }
            finally { _suppressToast = false; }
            if (Evaluate(true)) changed = true;
            if (changed)
            {
                SaveIfReady();
                try { OnChanged?.Invoke(); } catch { }
            }
        }

        // ------------------------------------------------------------------ 排行榜用到的本地统计快照

        public static int TotalCasts { get { EnsureLoaded(); return _casts; } }
        public static int TotalCaught { get { EnsureLoaded(); return _caught; } }
        public static int RareCaught { get { EnsureLoaded(); return _rare; } }
        public static float BestSizeCm { get { EnsureLoaded(); return _bestCm; } }
        public static int UniqueSpeciesCount { get { EnsureLoaded(); return CountUniqueSpecies(); } }
        public static int UniqueAberrationCount { get { EnsureLoaded(); return CountUniqueAber(); } }
    }
}