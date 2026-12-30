using System;
using System.Collections.Generic;
using System.Globalization;
using HarmonyLib;
using UnityEngine;

namespace DredgeFishing
{
    /// <summary>「深空暗涌」特殊藏品定义：无特殊功能，可出售或收藏；放在展示柜里可提升店铺吸引力。</summary>
    public sealed class TreasureDef
    {
        public string Kind;     // pearl / scale / compass / lantern / conch / crown
        public string Id;       // dredge_treasure_pearl ...
        public string Sprite;   // 贴图 key（Textures/Items/treasure_<kind>.png）
        public int W;
        public int H;
        public string Mask;     // 按物品形状设计的占格（至少 2 格高）
        public long Value;      // 基础价值
        public int Attract;     // 放入展示柜时提供的店铺吸引力
        public int Weight;      // 钓出权重
        public int Tier;        // 展示界面沿用的品级（0 普通 / 4 稀有 / 5 棱彩 / 6 传说）

        public string Name { get { return Loc.T("treasure." + Kind + ".name"); } }
        public string Desc { get { return Loc.T("treasure." + Kind + ".desc"); } }
        public string Flavor { get { return Loc.T("treasure." + Kind + ".flavor"); } }
    }

    public static class SpecialTreasures
    {
        public const string TreasureTag = "DREDGE_TREASURE_TAG";
        public const string KindTag = "DREDGE_TREASURE_KIND";
        public const string IdPrefix = "dredge_treasure_";

        // 占格形状按物品外形设计（最小 2 格宽、2 格高）：
        //   深渊明珠 2×2 圆形；人鱼贝 3×3 扇形（底行两角留空）；沉船罗盘 2×2 圆形；
        //   幽灵船钟 3×3 钟形（顶行仅中格，挂钟耳）；幽灵提灯 2×3 竖长（含底部垂须）；
        //   深海潜水盔 3×2 宽肩铜盔；海妖螺号 3×2（右上角留空，螺尾斜收）；
        //   王尔德车标 4×2 横向展翼；深渊王冠 3×3 宽冠（三尖铺满整宽）；
        //   深空暗涌黑匣 2×2 方盒；守夜人的烟斗 4×3 粗 L 形（右上 2×2 缺角）；
        //   双联供气瓶 3×3 的 H 形（上下中格留空）；沉没礼拜堂十字架 3×4 拉丁十字形（上短下长，横臂在第 2 行）。
        // 注：人鱼贝内部 Kind 用 shell、Id/贴图 key 沿用历史的 scale（避免旧存档物品失效）。
        public static readonly TreasureDef[] All =
        {
            new TreasureDef
            {
                Kind = "pearl", Id = "dredge_treasure_pearl", Sprite = "treasure_pearl",
                W = 2, H = 2, Mask = "1111",
                Value = 340L, Attract = 20, Weight = 100, Tier = 4
            },
            new TreasureDef
            {
                Kind = "shell", Id = "dredge_treasure_scale", Sprite = "treasure_scale",
                W = 3, H = 3, Mask = "111111010",
                Value = 450L, Attract = 25, Weight = 85, Tier = 4
            },
            new TreasureDef
            {
                Kind = "compass", Id = "dredge_treasure_compass", Sprite = "treasure_compass",
                W = 2, H = 2, Mask = "1111",
                Value = 580L, Attract = 35, Weight = 70, Tier = 5
            },
            new TreasureDef
            {
                Kind = "bell", Id = "dredge_treasure_bell", Sprite = "treasure_bell",
                W = 3, H = 3, Mask = "010111111",
                Value = 640L, Attract = 40, Weight = 56, Tier = 5
            },
            new TreasureDef
            {
                Kind = "lantern", Id = "dredge_treasure_lantern", Sprite = "treasure_lantern",
                W = 2, H = 3, Mask = "111111",
                Value = 700L, Attract = 45, Weight = 58, Tier = 5
            },
            new TreasureDef
            {
                Kind = "pipe", Id = "dredge_treasure_pipe", Sprite = "treasure_pipe",
                W = 4, H = 3, Mask = "110011001111",
                Value = 740L, Attract = 48, Weight = 54, Tier = 5
            },
            new TreasureDef
            {
                Kind = "helmet", Id = "dredge_treasure_helmet", Sprite = "treasure_helmet",
                W = 3, H = 2, Mask = "111111",
                Value = 800L, Attract = 55, Weight = 50, Tier = 5
            },
            new TreasureDef
            {
                Kind = "conch", Id = "dredge_treasure_conch", Sprite = "treasure_conch",
                W = 3, H = 2, Mask = "110111",
                Value = 850L, Attract = 60, Weight = 46, Tier = 5
            },
            new TreasureDef
            {
                Kind = "emblem", Id = "dredge_treasure_emblem", Sprite = "treasure_emblem",
                W = 4, H = 2, Mask = "11111111",
                Value = 960L, Attract = 70, Weight = 42, Tier = 5
            },
            new TreasureDef
            {
                Kind = "cylinders", Id = "dredge_treasure_cylinders", Sprite = "treasure_cylinders",
                W = 3, H = 3, Mask = "101111101",
                Value = 1040L, Attract = 76, Weight = 38, Tier = 0
            },
            new TreasureDef
            {
                Kind = "crown", Id = "dredge_treasure_crown", Sprite = "treasure_crown",
                W = 3, H = 3, Mask = "111111111",
                Value = 1120L, Attract = 90, Weight = 35, Tier = 6
            },
            new TreasureDef
            {
                Kind = "recorder", Id = "dredge_treasure_recorder", Sprite = "treasure_recorder",
                W = 2, H = 2, Mask = "1111",
                Value = 1220L, Attract = 100, Weight = 30, Tier = 6
            },
            new TreasureDef
            {
                Kind = "cross", Id = "dredge_treasure_cross", Sprite = "treasure_cross",
                W = 3, H = 4, Mask = "010111010010",
                Value = 1350L, Attract = 120, Weight = 22, Tier = 6
            }
        };

        public static TreasureDef Find(string kind)
        {
            if (string.IsNullOrEmpty(kind)) return null;
            for (int i = 0; i < All.Length; i++)
                if (All[i].Kind == kind) return All[i];
            return null;
        }

        public static TreasureDef ById(string id)
        {
            if (string.IsNullOrEmpty(id)) return null;
            for (int i = 0; i < All.Length; i++)
                if (All[i].Id == id) return All[i];
            return null;
        }

        public static bool IsTreasure(GameItem item)
        {
            if (item == null) return false;
            try { if (item.IsTag(TreasureTag)) return true; } catch { }
            try
            {
                string id = item.identifier;
                return !string.IsNullOrEmpty(id) && id.StartsWith(IdPrefix, StringComparison.Ordinal);
            }
            catch { }
            return false;
        }

        public static TreasureDef KindOf(GameItem item)
        {
            if (item == null) return null;
            try
            {
                if (item.IsTag(KindTag))
                {
                    TreasureDef byTag = Find(item.GetTagReadonly(KindTag).GetString());
                    if (byTag != null) return byTag;
                }
            }
            catch { }
            try { return ById(item.identifier); } catch { }
            return null;
        }

        public static int TotalWeight
        {
            get
            {
                int total = 0;
                for (int i = 0; i < All.Length; i++)
                    if (All[i].Weight > 0) total += All[i].Weight;
                return total;
            }
        }

        /// <summary>按权重随机一件特殊藏品。</summary>
        public static TreasureDef PickKind()
        {
            int total = TotalWeight;
            if (total <= 0) return All[0];
            int roll = UnityEngine.Random.Range(0, total);
            for (int i = 0; i < All.Length; i++)
            {
                roll -= All[i].Weight;
                if (roll < 0) return All[i];
            }
            return All[All.Length - 1];
        }

        /// <summary>
        /// 按权重随机一件价值不超过 maxValue 的特殊藏品（宝箱专用：保证遗珍也遵守宝箱单件价值上限）。
        /// 没有任何藏品满足上限时返回 null（例如木宝箱上限 100）。
        /// </summary>
        public static TreasureDef PickKindAtMost(long maxValue)
        {
            int total = 0;
            for (int i = 0; i < All.Length; i++)
                if (All[i].Weight > 0 && All[i].Value <= maxValue) total += All[i].Weight;
            if (total <= 0) return null;
            int roll = UnityEngine.Random.Range(0, total);
            for (int i = 0; i < All.Length; i++)
            {
                if (All[i].Weight <= 0 || All[i].Value > maxValue) continue;
                roll -= All[i].Weight;
                if (roll < 0) return All[i];
            }
            return null;
        }

        // ---------- 注册 ----------

        public static void Register(ModItemDirectory dir)
        {
            if (dir == null) return;
            for (int i = 0; i < All.Length; i++)
            {
                if (dir.Has(All[i].Id)) continue;
                TreasureDef def = All[i];
                dir.Add(def.Id, () => Create(def));
            }
        }

        // ---------- 物品创建 ----------

        public static GameItem Create(TreasureDef def)
        {
            if (def == null) return null;
            try
            {
                DredgeFishingMod.EnsureSpritePPU();

                GameItemElement item = new GameItemElement(def.Id, "Items/itematlas", "unknown");
                item.SetName(def.Name);
                item.SetSpriteAndShapeFromMod(DredgeFishingMod.ModId, def.Sprite);

                GridShapeBuilder shape = new GridShapeBuilder(def.W, def.H);
                shape.SetData(def.Mask, def.W);
                item.SetShape(shape);
                try { item.ValidatePartialSprite(); } catch { }
                try { item.background.image.alphaHitTestMinimumThreshold = 0f; } catch { }

                // 介绍并进 shortDescription（原版以白色正体渲染）；写入 flavorText 会被画成灰色斜体。
                item.shortDescription = def.Desc + "\n" + Loc.T("treasure.bonus", def.Attract) + "\n\n" + def.Flavor;
                item.flavorText = "";
                item.unitValue = def.Value;
                // 玩家钓获的物品必须带 IS_OWNED_TAG，才能进背包 / 上展示柜 / 正常交易。
                item.EnableTag("IS_OWNED_TAG");
                item.EnableTag(TreasureTag);
                item.ModifyTag(KindTag, state => { state.Enable().SetString(def.Kind); });
                // 可作为奢侈品 / 艺术品卖给对应的顾客（含通用商人、识货的奢侈品买家）。
                try
                {
                    item.SetGameItemType("LUXURY_ITEM");
                    item.SetGameItemType("ART");
                }
                catch { }
                try { ModHelper.SetSource(item, DredgeFishingMod.ModId, Loc.T("mod.name")); } catch { }
                return item;
            }
            catch (Exception e)
            {
                Debug.LogWarning("[DredgeFishing] create treasure failed (" + def.Kind + "): " + e);
                return null;
            }
        }

        /// <summary>读档后把旧存档里特殊藏品的标价刷新为当前版本的新价格。</summary>
        public static void RefreshPrices()
        {
            try
            {
                EmporiumEntry ee = EmporiumEntry.Instance;
                if (ee == null) return;
                List<GameItem> all = ee.GetAllOwnedItems();
                if (all == null) return;
                for (int i = 0; i < all.Count; i++)
                {
                    GameItem it = all[i];
                    if (it == null || !IsTreasure(it)) continue;
                    TreasureDef def = KindOf(it);
                    if (def != null && def.Value > 0L) it.unitValue = def.Value;
                }
            }
            catch (Exception e)
            {
                Debug.LogWarning("[DredgeFishing] treasure price refresh failed: " + e.Message);
            }
        }

        public static Sprite Icon(TreasureDef def)
        {
            if (def == null) return null;
            try { return DredgeFishingMod.GetModSprite(def.Sprite); } catch { return null; }
        }

        // ---------- 展示柜吸引力 ----------

        /// <summary>当前展示柜中所有特殊藏品提供的店铺吸引力合计。</summary>
        public static int ShowcaseAttractivenessBonus()
        {
            int bonus = 0;
            try
            {
                EmporiumEntry emp = EmporiumEntry.Instance;
                if (emp == null || emp.showcaseElement == null) return 0;
                List<GameItem> items = emp.showcaseElement.childItems;
                if (items == null) return 0;
                for (int i = 0; i < items.Count; i++)
                {
                    GameItem it = items[i];
                    if (it == null || !IsTreasure(it)) continue;
                    TreasureDef def = KindOf(it);
                    if (def != null) bonus += def.Attract;
                }
            }
            catch { }
            return bonus;
        }

        // ---------- 展示界面用的单件掉落概率 ----------

        /// <summary>抛竿最终拿到该藏品的百分比（先过宝箱 / 金钥判定，再按权重抽取）。</summary>
        public static double ChancePercent(TreasureDef def)
        {
            if (def == null) return 0.0;
            FishingConfig cfg = DredgeFishingMod.Config;
            float c = cfg != null ? cfg.treasureChance : 0.005f;
            float chest = cfg != null ? Mathf.Clamp01(cfg.chestChance) : 0f;
            float key = cfg != null ? Mathf.Clamp01(cfg.chestKeyChance) : 0f;
            int total = TotalWeight;
            if (total <= 0) return 0.0;
            double p = (double)c * (1.0 - chest) * (1.0 - key) * def.Weight / total * 100.0;
            return p;
        }

        public static string ChanceText(TreasureDef def)
        {
            double p = ChancePercent(def);
            if (p >= 1.0) return p.ToString("0.0", CultureInfo.InvariantCulture) + "%";
            return p.ToString("0.00", CultureInfo.InvariantCulture) + "%";
        }
    }

    // 展示柜里的特殊藏品 → 提高店铺吸引力（所有用到 GetCurrentStoreAttractiveness 的地方都会吃到这个加成：
    // 顾客数量档位、高等级顾客出现概率、店招 / 日历界面上的吸引力数值等）。
    [HarmonyPatch(typeof(PlayerStore), nameof(PlayerStore.GetCurrentStoreAttractiveness))]
    internal static class TreasureShowcaseAttractionPatch
    {
        private static void Postfix(ref int __result)
        {
            try
            {
                int bonus = SpecialTreasures.ShowcaseAttractivenessBonus();
                if (bonus > 0) __result += bonus;
                // 潮汐收藏室 · 人鱼贝：店铺展示吸引力合计 +10%。
                if (TideRoomState.IsActive("shell"))
                    __result = Mathf.RoundToInt(__result * 1.10f);
            }
            catch { }
        }
    }
}