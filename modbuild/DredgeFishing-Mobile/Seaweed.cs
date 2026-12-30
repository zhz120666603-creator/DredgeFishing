using System;
using System.Collections.Generic;
using UnityEngine;

namespace DredgeFishing
{
    /// <summary>海草（草料）定义：大丛 2×2、小段 1×2，可被草食性/杂食性鱼吃掉。</summary>
    public class SeaweedDef
    {
        public string Id;
        public string Sprite;
        public string NameKey;
        public string DescKey;
        public int W;
        public int H;
        public string Mask;
        public int Kcal;
        public long Value;
        /// <summary>钓鱼抽到海草后，在大小两种之间按此权重抽取（合计 100）。</summary>
        public float PickWeight;
    }

    /// <summary>
    /// v3.11.51：钓鱼新增草料——海草（2×2，350 千卡，28 信用点）与小海草（1×2，150 千卡，12 信用点）。
    /// 带原版 CALORIE_VALUE_TAG 且不是肉类：原版 AquacultureHelper.TryFeed 会把它当成青饲料，
    /// 草食性 / 杂食性鱼都能吃；原版循环水箱（RAS）与科技鱼箱都接受它，喂食机也能把它混进饲料。
    /// 不设置 FOOD 类型（和原版颗粒饲料一样只带 CALORIE_VALUE_TAG），避免变成玩家可以双击吃的食物。
    /// </summary>
    public static class Seaweed
    {
        public const string BigId = "dredge_seaweed";
        public const string SmallId = "dredge_seaweed_small";
        public const string BigSprite = "dredge_seaweed";
        public const string SmallSprite = "dredge_seaweed_small";

        public static readonly SeaweedDef Big = new SeaweedDef
        {
            Id = BigId, Sprite = BigSprite,
            NameKey = "seaweed.name", DescKey = "seaweed.desc",
            W = 2, H = 2, Mask = "1111",
            Kcal = 350, Value = 28L, PickWeight = 40f,
        };

        public static readonly SeaweedDef Small = new SeaweedDef
        {
            Id = SmallId, Sprite = SmallSprite,
            NameKey = "seaweed.name.small", DescKey = "seaweed.desc.small",
            W = 1, H = 2, Mask = "11",
            Kcal = 150, Value = 12L, PickWeight = 60f,
        };

        public static readonly SeaweedDef[] All = { Big, Small };

        public static void Register(ModItemDirectory dir)
        {
            if (dir == null) return;
            foreach (SeaweedDef d in All)
            {
                if (dir.Has(d.Id)) continue;
                SeaweedDef captured = d;
                dir.Add(d.Id, () => Create(captured));
            }
        }

        public static bool IsSeaweedId(string id)
        {
            return id == BigId || id == SmallId;
        }

        public static bool IsSeaweed(GameItem item)
        {
            return item != null && IsSeaweedId(item.identifier);
        }

        public static SeaweedDef Find(string id)
        {
            foreach (SeaweedDef d in All)
                if (d.Id == id) return d;
            return null;
        }

        public static SeaweedDef PickDef()
        {
            float total = 0f;
            foreach (SeaweedDef d in All) total += Mathf.Max(0f, d.PickWeight);
            if (total <= 0f) return Big;
            float roll = UnityEngine.Random.value * total;
            foreach (SeaweedDef d in All)
            {
                roll -= Mathf.Max(0f, d.PickWeight);
                if (roll < 0f) return d;
            }
            return Small;
        }

        public static GameItem Create(SeaweedDef d)
        {
            if (d == null) return null;
            try
            {
                DredgeFishingMod.EnsureSpritePPU();

                GameItemElement item = new GameItemElement(d.Id, "Items/itematlas", "unknown");
                item.SetName(Loc.T(d.NameKey));
                item.SetSpriteAndShapeFromMod(DredgeFishingMod.ModId, d.Sprite);

                GridShapeBuilder shape = new GridShapeBuilder(d.W, d.H);
                shape.SetData(d.Mask, d.W);
                item.SetShape(shape);
                try { item.ValidatePartialSprite(); } catch { }
                try { item.background.image.alphaHitTestMinimumThreshold = 0f; } catch { }

                item.shortDescription = Loc.T(d.DescKey);
                item.flavorText = "";
                item.unitValue = d.Value;
                item.unitCount = 1;
                // 只挂千卡标签，不设 FOOD 类型：鱼能吃、喂食机能收、RAS 与科技鱼箱都能放，但玩家不能双击吃掉它。
                FoodItemHelper.InitFoodItem(item, d.Kcal, false);
                item.SetGameItemType("MATERIAL");
                item.mayStackItemFunc = (a, b) => false;
                try { AudioHelper.InitProduce(item); } catch { }
                try { ModHelper.SetSource(item, DredgeFishingMod.ModId, Loc.T("mod.name")); } catch { }
                return item;
            }
            catch (Exception e)
            {
                Debug.LogError("[DredgeFishing] seaweed item create failed: " + e);
                return null;
            }
        }
    }
}