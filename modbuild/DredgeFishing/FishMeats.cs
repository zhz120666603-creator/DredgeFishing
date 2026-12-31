using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace DredgeFishing
{
    // 宰杀掉落的肉品种类。Fish/Eel 复用原版鱼肉/鳗鱼肉；其余为我方新增肉品。
    public enum MeatKind
    {
        Fish,
        Eel,
        Crab,
        Urchin,
        Squid,
        Shrimp,
        Snail,
        Tuna,
        Salmon
    }

    public sealed class MeatDef
    {
        public string Id;
        public string CategoryKey;   // crab / urchin / squid / shrimp / snail -> 本地化 meat.<key>.name / .desc
        public string SizeKey;       // "" / "small" / "tiny" -> 本地化 meat.size.<key>
        public int Kcal;
        public int Value;
        public string MeatType;
        public string Sprite;
        // 占格外形（对齐原版鱼片档位：中档 2×2、小档 2×1、极小 1×1）。
        public int W;
        public int H;
        public string Mask;
    }

    public static class FishMeats
    {
        // 五档特色肉品类目：每个品类与档位都有独立像素造型（蟹钳壳蟹肉、海胆壳卵瓣、鱿鱼圈、虾仁、螺旋螺肉）。
        // 显示名与描述走本地化词条 meat.<key>.name / meat.<key>.desc。
        // v3.33.0：新增 tuna 金枪鱼肉（奢侈品）与 salmon 三文鱼肉片；并上调壳多肉少的蟹/虾/海胆/螺肉价（第 3~5 项为三档售价）。
        private static readonly (string key, string meatType, int v0, int v1, int v2)[] Categories =
        {
            ("crab",   "CRAB",    97, 44, 22),
            ("urchin", "URCHIN",  66, 30, 15),
            ("squid",  "SQUID",   57, 26, 13),
            ("shrimp", "SHRIMP",  92, 42, 21),
            ("snail",  "SNAIL",   68, 31, 15),
            ("tuna",   "TUNA",   110, 54, 27),
            ("salmon", "SALMON",  72, 36, 18)
        };

        // 三档外形（与原版占格一致：中份 2×2、小份 2×1、极小 1×1；贴图 64px/格，128×128 / 128×64 / 64×64）。
        private static readonly (string suffix, int w, int h, string mask, int kcal, string sizeKey)[] Tiers =
        {
            ("",      2, 2, "1111", 400, ""),
            ("_small",  2, 1, "11",  200, "small"),
            ("_tiny",   1, 1, "1",   100, "tiny")
        };

        public static readonly MeatDef[] All;
        private static readonly Dictionary<string, MeatDef> _byId = new Dictionary<string, MeatDef>();

        static FishMeats()
        {
            List<MeatDef> defs = new List<MeatDef>();
            foreach (var cat in Categories)
            {
                for (int ti = 0; ti < Tiers.Length; ti++)
                {
                    var tier = Tiers[ti];
                    int val = ti == 0 ? cat.v0 : (ti == 1 ? cat.v1 : cat.v2);
                    MeatDef d = new MeatDef
                    {
                        Id = "dredge_meat_" + cat.key + tier.suffix,
                        CategoryKey = cat.key,
                        SizeKey = tier.sizeKey,
                        Kcal = tier.kcal,
                        Value = val,
                        MeatType = cat.meatType,
                        Sprite = "dredge_meat_" + cat.key + tier.suffix,
                        W = tier.w,
                        H = tier.h,
                        Mask = tier.mask
                    };
                    defs.Add(d);
                    _byId[d.Id] = d;
                }
            }
            All = defs.ToArray();
        }

        public static MeatDef ById(string id)
        {
            return _byId.TryGetValue(id, out MeatDef def) ? def : null;
        }

        // 以下 10 种鱼改为横置 1×3 占格展示，但原有出肉仍保持普通鱼肉（不因占格变长而改出鳗鱼肉）。
        private static readonly HashSet<string> StraightOneByThreeAsFish = new HashSet<string>(StringComparer.Ordinal)
        {
            "dredge_cod",
            "dredge_char", "dredge_char_ab_1",
            "dredge_cod_ab_1", "dredge_cod_ab_2", "dredge_cod_ab_3",
            "dredge_blackmouth_salmon", "dredge_blackmouth_salmon_ab_1",
            "dredge_lizardfish", "dredge_lizardfish_ab_1"
        };

        // 按物种标识归类：螺/海胆(海星/海参)/蟹/虾(龙虾)/鱿鱼；
        // 章鱼、所有鲨鱼归原版鱼肉；其余细长鳗形走原版鳗鱼肉，其余默认原版鱼肉。
        public static MeatKind Classify(FishRecord f)
        {
            string id = (f.Id ?? "").ToLowerInvariant();
            string name = f.Name ?? "";

            // v3.33.0：金枪鱼 → 金枪鱼肉（奢侈品）；三文鱼/红点鲑（char/salmon）→ 三文鱼肉片。
            if (id.Contains("tuna"))
                return MeatKind.Tuna;
            if (id.Contains("salmon") || id.Contains("_char"))
                return MeatKind.Salmon;

            // 注意 snailfish（狮子鱼）是鱼类，不能按螺肉处理。
            if ((id.Contains("snail") && !id.Contains("snailfish")) ||
                id.Contains("slug") || id.Contains("nautilus") || id.Contains("nipponites"))
                return MeatKind.Snail;

            if (id.Contains("sea_stars") || id.Contains("crown_of_thorns") ||
                id.Contains("sea_cucumber") || id.Contains("sollasina"))
                return MeatKind.Urchin;

            // 仅鱿鱼归鱿鱼肉；章鱼归原版鱼肉。
            if (id.Contains("squid"))
                return MeatKind.Squid;

            if (id.Contains("crab"))
                return MeatKind.Crab;

            if (id.Contains("prawn") || id.Contains("lobster"))
                return MeatKind.Shrimp;

            // 所有鲨鱼（含 id 无 shark 字样的真鲨类）一律归原版鱼肉，不走鳗鱼肉。
            if (id.Contains("shark") || name.Contains("鲨"))
                return MeatKind.Fish;

            if (f.W >= 3 && f.H <= 1 && !StraightOneByThreeAsFish.Contains(f.Id ?? ""))
                return MeatKind.Eel;

            return MeatKind.Fish;
        }

        // 物种宰杀时产出的肉品档位（千卡阈值，按体型逐级拆分）。
        public static (string id, int kcal)[] MeatItems(MeatKind kind)
        {
            switch (kind)
            {
                case MeatKind.Crab: return Specialty(CrabBase());
                case MeatKind.Urchin: return Specialty(UrchinBase());
                case MeatKind.Squid: return Specialty(SquidBase());
                case MeatKind.Shrimp: return Specialty(ShrimpBase());
                case MeatKind.Snail: return Specialty(SnailBase());
                case MeatKind.Tuna: return Specialty(TunaBase());
                case MeatKind.Salmon: return Specialty(SalmonBase());
                case MeatKind.Eel: return AquacultureItems.EEL_MEAT;
                default: return AquacultureItems.TILAPIA_MEAT;
            }
        }

        private static MeatDef CrabBase() => Find("dredge_meat_crab");
        private static MeatDef UrchinBase() => Find("dredge_meat_urchin");
        private static MeatDef SquidBase() => Find("dredge_meat_squid");
        private static MeatDef ShrimpBase() => Find("dredge_meat_shrimp");
        private static MeatDef SnailBase() => Find("dredge_meat_snail");
        private static MeatDef TunaBase() => Find("dredge_meat_tuna");
        private static MeatDef SalmonBase() => Find("dredge_meat_salmon");

        private static MeatDef Find(string baseId)
        {
            return _byId[baseId];
        }

        // 同一品类的中/小/极小三档：按基础 def 找到同品类三档 id。
        private static (string id, int kcal)[] Specialty(MeatDef baseDef)
        {
            string stem = baseDef.Id;
            return new[]
            {
                (stem, 400),
                (stem + "_small", 200),
                (stem + "_tiny", 100)
            };
        }

        // 各档肉块的显示名：我方新增肉品按定义名；原版鱼片/鳗鱼片走游戏本地化，缺失时用静态兜底。
        public static string TierLabel(string id)
        {
            MeatDef def = ById(id);
            if (def != null) return Loc.MeatName(def);

            switch (id)
            {
                case "large_fish_fillet":
                    return LocHelper.GetLocalizedOrDefault("Item", "item_large_fish_fillet_name", Loc.T("meat.fillet.large"));
                case "fish_fillet":
                    return LocHelper.GetLocalizedOrDefault("Item", "item_fish_fillet_name", Loc.T("meat.fillet.normal"));
                case "small_fish_fillet":
                    return LocHelper.GetLocalizedOrDefault("Item", "item_small_fish_fillet_name", Loc.T("meat.fillet.small"));
                case "tiny_fish_fillet":
                    return LocHelper.GetLocalizedOrDefault("Item", "item_tiny_fish_fillet_name", Loc.T("meat.fillet.tiny"));
                case "eel_fillet":
                    return LocHelper.GetLocalizedOrDefault("Item", "item_eel_fillet_name", Loc.T("meat.fillet.eel"));
                case "small_eel_fillet":
                    return LocHelper.GetLocalizedOrDefault("Item", "item_small_eel_fillet_name", Loc.T("meat.fillet.eelSmall"));
                case "fish_scrap":
                    return Loc.T("meat.scrap");
                default:
                    return Loc.T("meat.fish");
            }
        }

        // 复刻原版 BreakDownMeat + CreateFilletPieces 的实际结算：
        // meatKcal 为已乘过转化率（conversionEfficiency）的“肉量千卡”（= 原版 GetMeatKcal 结果），
        // 按各档千卡阈值贪心拆分肉块；余量 ≥25 千卡时原版还会额外产出 1 块鱼边角料（fish_scrap）。
        // Some invertebrates reuse vanilla fillet sprites, so meat category alone is insufficient.
        internal static bool MergeRemainder(FishRecord f)
        {
            if (f == null || string.IsNullOrEmpty(f.Id)) return false;
            switch (Classify(f))
            {
                case MeatKind.Crab:
                case MeatKind.Shrimp:
                case MeatKind.Urchin:
                case MeatKind.Snail:
                case MeatKind.Squid: return true;
            }
            string id = f.Id;
            return id.Contains("octopus") || id.Contains("jellyfish") || id.Contains("amphipod")
                || id.Contains("sea_scorpion") || id.Contains("kerygmachela") || id.Contains("opabinia")
                || id.Contains("trilobite") || id.Contains("tullimonstrum") || id.Contains("vetulicolia");
        }

        // Called before the aberration patch appends materials. Use the actual spawned items
        // so carcass calories, minimum portions and the vanilla 25 kcal threshold stay intact.
        internal static void MergeScrap(FishRecord f, List<GameItem> pieces)
        {
            if (!MergeRemainder(f) || pieces.Count < 2) return;
            int index = pieces.FindLastIndex(p => p != null && p.identifier == "fish_scrap");
            if (index < 0) return;
            var scrap = pieces[index];
            var cuts = MeatItems(Classify(f));
            var meat = pieces.FindLast(p => p != null && Array.Exists(cuts, c => c.id == p.identifier));
            if (meat == null || !meat.IsTag("CALORIE_VALUE_TAG") || !scrap.IsTag("CALORIE_VALUE_TAG")) return;
            int kcal = meat.GetTagReadonly("CALORIE_VALUE_TAG").GetInt() + scrap.GetTagReadonly("CALORIE_VALUE_TAG").GetInt();
            meat.ModifyTag("CALORIE_VALUE_TAG", t => t.Enable().SetInt(kcal));
            meat.unitValue += scrap.unitValue;
            pieces.RemoveAt(index);
            GraphUtils.DestroyIfUnplaced(scrap);
        }

        public static List<(string id, int count)> ExpectedYield(FishRecord f, float meatKcal)
        {
            List<(string id, int count)> result = new List<(string id, int count)>();
            if (f == null) return result;

            (string id, int kcal)[] meat = MeatItems(Classify(f));
            int kcal = Mathf.FloorToInt(Mathf.Max(0f, meatKcal));
            Dictionary<string, int> counts = new Dictionary<string, int>();
            List<string> order = new List<string>();

            foreach (var (id, threshold) in meat)
            {
                while (kcal >= threshold)
                {
                    if (!counts.ContainsKey(id)) order.Add(id);
                    counts[id] = counts.TryGetValue(id, out int c) ? c + 1 : 1;
                    kcal -= threshold;
                }
            }

            // v3.11.10：与 DredgeMeatMinimumPatch 保持一致——未成年鱼热量不足最小肉块时也保底一块小肉，
            // 否则悬停预览会写「宰杀掉落：无」而实际动刀会掉肉。
            if (counts.Count == 0 && meat.Length > 0)
            {
                string smallest = meat[meat.Length - 1].id;
                if (!string.IsNullOrEmpty(smallest))
                {
                    order.Add(smallest);
                    counts[smallest] = 1;
                    // 保底小块（100 千卡）是在原热量不足最小档时补上的，实际结算里剩余千卡已被这块吃光，
                    // 不会再同时产出 fish_scrap（否则悬停预览会比实际多写一份边角料）。
                    kcal = 0;
                }
            }

            foreach (string id in order)
            {
                if (id == "fish_scrap") continue;
                result.Add((id, counts[id]));
            }
            if (kcal >= 25 && !MergeRemainder(f)) result.Add(("fish_scrap", 1));
            return result;
        }

        public static GameItem Create(MeatDef d)
        {
            // 占位图集先兜底，再换成 mod 自带的品类肉贴图；占格按档位外形（2×2 / 2×1 / 1×1）。
            GameItemElement item = new GameItemElement(d.Id, "Items/itematlas", "unknown");
            item.SetName(Loc.MeatName(d));
            item.SetSpriteAndShapeFromMod(DredgeFishingMod.ModId, d.Sprite);
            GridShapeBuilder meatShape = new GridShapeBuilder(d.W, d.H);
            meatShape.SetData(d.Mask, d.W);
            item.SetShape(meatShape);
            // 肉块贴图 alpha 较稀疏，放开悬停命中阈值，避免部分肉悬停不出描述。
            try { item.background.image.alphaHitTestMinimumThreshold = 0f; } catch { }
            try { item.ValidatePartialSprite(); } catch { }

            AudioHelper.InitFoodAudio(item);
            item.unitValue = d.Value;
            item.SetGameItemType("FOOD");
            // v3.33.0：金枪鱼肉定位为奢侈品（对齐原版鱼子酱等奢侈品料理的类型标签）。
            if (d.CategoryKey == "tuna") item.SetGameItemType("LUXURY_ITEM");
            FoodItemHelper.InitFoodItem(item, d.Kcal, false, isMeat: true);
            item.ModifyTag("MEAT_TYPE_TAG", state => state.Enable().SetString(d.MeatType));
            item.EnableTag("IS_OWNED_TAG");
            item.shortDescription = Loc.MeatDesc(d);
            // 对齐原版 AquacultureItems.Meat()：被污染（gutterflow 饲料占比过高）的特色肉读档时剥掉 FOOD 类型。
            item.onLoaded = (Action<GameItem>)Delegate.Combine(item.onLoaded, (Action<GameItem>)(loaded =>
            {
                if (GutterflowPelletHelper.IsTainted(loaded)) GutterflowPelletHelper.StripFoodType(loaded);
            }));
            return item;
        }
    }
}
