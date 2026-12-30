using System;
using UnityEngine;
using Random = UnityEngine.Random;

namespace DredgeFishing.Tank;

/// <summary>
/// v3.12.0 科技鱼箱「投喂零食」与品阶进阶：
///   · 鱼箱界面的「喂食」按钮类似收藏室的投喂：撒的是零食/加餐，不是原版过夜当饭吃的饲料；
///     过夜仍然需要喂食器 / 箱内饲料或肉，否则照旧会饿、会饿死（完全不改动原版饥饿标签）。
///   · 每条鱼每天最多吃 2 次（跨天自动重置），每次进食：体长 +、体重 +、售价同步重算、少量回血。
///   · 饲养进度：每次手喂 +2 点；每晚在鱼箱里活下来 +1 点（AfterNight）。
///     达到当前品阶门槛后，本次喂食 / 过夜有概率把品阶 +1（最高「传说」= 6 级）。
///     畸变（7 级）品阶固定，永远不进阶；非本模组鱼只长体重、不参与品阶。
/// 所有进度都存在鱼物品的标签上，随存档自然保存，取出/放回鱼箱不丢。
/// </summary>
public static class TankLife
{
    public const int MaxFeedsPerDay = 2;

    public const string FeedDayTag = "DREDGE_TANK_FEED_DAY";
    public const string FeedCountTag = "DREDGE_TANK_FEED_COUNT";
    public const string FedTotalTag = "DREDGE_TANK_FED_TOTAL";
    public const string KeptDaysTag = "DREDGE_TANK_KEPT_DAYS";
    public const string GradePtsTag = "DREDGE_TANK_GRADE_PTS";
    public const string GradeUpDayTag = "DREDGE_TANK_GRADEUP_DAY";

    public const float FeedGradeChance = 0.40f;
    public const float NightGradeChance = 0.28f;

    private const int FeedPoints = 2;
    private const int NightPoints = 1;

    private static int CurrentDay()
    {
        try
        {
            if (StoreStation.Instance != null) return StoreStation.Instance.dayCounter;
        }
        catch { }
        return 0;
    }

    public static int FeedsToday(GameItem fish)
    {
        if (fish == null) return 0;
        try
        {
            if (!fish.IsTag(FeedDayTag)) return 0;
            if (fish.GetTagReadonly(FeedDayTag).GetInt() != CurrentDay()) return 0;
            return Mathf.Clamp(DredgeFishingMod.GetIntTag(fish, FeedCountTag, 0), 0, MaxFeedsPerDay);
        }
        catch { return 0; }
    }

    public static int FeedsLeftToday(GameItem fish)
    {
        return Mathf.Max(0, MaxFeedsPerDay - FeedsToday(fish));
    }

    public static int FedTotal(GameItem fish)
    {
        return DredgeFishingMod.GetIntTag(fish, FedTotalTag, 0);
    }

    public static int KeptDays(GameItem fish)
    {
        return DredgeFishingMod.GetIntTag(fish, KeptDaysTag, 0);
    }

    public static int GradePoints(GameItem fish)
    {
        return DredgeFishingMod.GetIntTag(fish, GradePtsTag, 0);
    }

    /// <summary>当前品阶升到下一阶所需进度点：普通→良好 6，良好→精良 10 … 棱彩→传说 26。</summary>
    public static int GradeThreshold(int grade)
    {
        return 6 + Mathf.Clamp(grade, 0, 5) * 4;
    }

    private static float RawFloat(GameItem item, string tag)
    {
        try
        {
            if (item != null && item.IsTag(tag))
            {
                float v = item.GetTagReadonly(tag).GetFloat();
                if (!float.IsNaN(v) && !float.IsInfinity(v)) return v;
            }
        }
        catch { }
        return 0f;
    }

    private static void AddFloat(GameItem item, string tag, float delta)
    {
        if (item == null || delta == 0f) return;
        float v = Mathf.Max(0f, RawFloat(item, tag) + delta);
        DredgeFishingMod.SetFloatTag(item, tag, v);
    }

    private static bool IsModFish(GameItem fish, out FishRecord rec, out FishSpecies species)
    {
        rec = null;
        species = null;
        if (fish == null) return false;
        try
        {
            if (!fish.IsTag("FISH_ITEM_TAG")) return false;
            string id = fish.identifier;
            if (string.IsNullOrEmpty(id) || !id.StartsWith("dredge_", StringComparison.Ordinal)) return false;
            rec = DredgeFishingMod.FindFishRecord(id);
            if (rec == null) return false;
            FishSpecies.All.TryGetValue(DredgeFishingMod.SpeciesId(rec), out species);
            if (species == null) species = AquacultureHelper.GetSpecies(fish);
            return true;
        }
        catch { return false; }
    }

    /// <summary>
    /// 手喂一次（零食）。返回 false 表示今天已吃满 2 次 / 不是活鱼。
    /// grewCm：本次体长增长（cm，可能为 0）；newGrade：本次进阶到的新品阶（未进阶为 -1）。
    /// </summary>
    public static bool TryFeed(GameItem fish, out float grewCm, out int newGrade)
    {
        grewCm = 0f;
        newGrade = -1;
        if (fish == null) return false;
        try
        {
            if (!fish.IsTag("FISH_ITEM_TAG") || AquacultureHelper.IsDead(fish)) return false;
            int day = CurrentDay();
            int storedDay = DredgeFishingMod.GetIntTag(fish, FeedDayTag, -1);
            int count = storedDay == day ? DredgeFishingMod.GetIntTag(fish, FeedCountTag, 0) : 0;
            if (count >= MaxFeedsPerDay) return false;

            bool modFish = IsModFish(fish, out FishRecord rec, out FishSpecies species);
            if (species == null)
            {
                try { species = AquacultureHelper.GetSpecies(fish); } catch { species = null; }
            }

            int curGrade = modFish ? DredgeFishingMod.GradeForItem(fish) : 0;
            // v3.21.0「丰饶之潮」：手喂成长量翻倍（体长/体重/非模组鱼通用），喂完消耗一次。
            bool growthBless = AltarSystem.HasBlessing(AltarSystem.BlessGrowth);
            float growthMul = growthBless ? 2f : 1f;

            // —— 零食：只补一点血，不写饥饿 / 摄食标签（不替代原版过夜正餐）——
            if (species != null && species.maxHealth > 0f)
            {
                try
                {
                    float hp = AquacultureHelper.GetHealth(fish);
                    if (hp > 0f && hp < species.maxHealth)
                    {
                        float heal = Mathf.Min(species.maxHealth * 0.06f, species.maxHealth - hp);
                        AquacultureHelper.ModifyHealth(fish, heal);
                    }
                }
                catch { }
            }

            // —— 每次进食加属性：体长 + 体重（成长热量）——
            if (modFish && rec != null && rec.MaxSize > rec.MinSize)
            {
                float speedMul = FishPricing.SpeedMul(curGrade);
                int ageDays = DredgeFishingMod.GetIntTag(fish, "FISH_AGE_TAG", 0);
                float curCm = RawFloat(fish, "DREDGE_CM_TAG");
                if (curCm <= 0f) curCm = FishPricing.LengthAt(rec,.5f,ageDays);
                float capCm = FishPricing.LengthAt(rec,1f,ageDays);
                float delta = (rec.MaxSize - rec.MinSize) * Random.Range(0.008f, 0.020f) * speedMul * growthMul;
                if (curCm >= capCm) delta = 0f;
                else delta = Mathf.Min(delta, capCm - curCm);
                if (delta > 0f)
                {
                    curCm += delta;
                    DredgeFishingMod.SetFloatTag(fish, "DREDGE_CM_TAG", curCm);
                    grewCm = delta;
                }

                if (species != null && species.growthKcalPerGram > 0f)
                {
                    float sizeMul = FishPricing.SizeMul(curGrade);
                    float curG = AquacultureHelper.GetWeightGrams(fish);
                    float capG = species.stageWeightGrams[5] * 1.05f * sizeMul;
                    float range = Mathf.Max(1f, species.stageWeightGrams[5] - species.stageWeightGrams[2]);
                    float dg = range * Random.Range(0.008f, 0.020f) * speedMul * growthMul;
                    if (curG >= capG) dg = 0f;
                    else dg = Mathf.Min(dg, capG - curG);
                    if (dg > 0f)
                    {
                        // GetWeightGrams 补丁会把克重乘 sizeMul，所以这里按“补丁前克重”换算成成长热量。
                        float rawGrams = dg / Mathf.Max(0.01f, sizeMul);
                        AddFloat(fish, "FISH_KCAL_GROWN_TAG", rawGrams * species.growthKcalPerGram);
                    }
                }
            }
            else if (species != null && species.growthKcalPerGram > 0f)
            {
                // 非本模组鱼：只按比例长一点体重。
                int curG = 0;
                try { curG = AquacultureHelper.GetWeightGrams(fish); } catch { curG = 0; }
                float dg = Mathf.Max(1f, curG * Random.Range(0.01f, 0.025f) * growthMul);
                AddFloat(fish, "FISH_KCAL_GROWN_TAG", dg * species.growthKcalPerGram);
            }

            // —— 今日次数与累计 ——
            DredgeFishingMod.SetIntTag(fish, FeedDayTag, day);
            DredgeFishingMod.SetIntTag(fish, FeedCountTag, count + 1);
            int total = DredgeFishingMod.GetIntTag(fish, FedTotalTag, 0) + 1;
            DredgeFishingMod.SetIntTag(fish, FedTotalTag, total);

            // —— 品阶进度与进阶（畸变固定，不参与；最高 6=传说）——
            if (modFish && rec != null && !rec.Aberration && curGrade >= 0 && curGrade < 6)
            {
                int pts = DredgeFishingMod.GetIntTag(fish, GradePtsTag, 0) + FeedPoints;
                int need = GradeThreshold(curGrade);
                // v3.18.0 蜕变之潮：达到进阶门槛时必定进阶，并消耗 1 次祝福。
                bool transformGuarantee = pts >= need && AltarSystem.HasBlessing(AltarSystem.BlessTransform);
                if (pts >= need && (transformGuarantee || Random.value < FeedGradeChance))
                {
                    int next = Mathf.Min(6, curGrade + 1);
                    DredgeFishingMod.SetIntTag(fish, DredgeFishingMod.GradeTag, next);
                    DredgeFishingMod.SetIntTag(fish, GradeUpDayTag, day);
                    pts = 0;
                    newGrade = next;
                    if (transformGuarantee) AltarSystem.ConsumeOne(AltarSystem.BlessTransform);
                }
                if (pts > need) pts = need;
                DredgeFishingMod.SetIntTag(fish, GradePtsTag, pts);
            }

            if (modFish)
            {
                try { DredgeFishingMod.RefreshFishPrice(fish); } catch { }
                try { DredgeFishingMod.RefreshFishInfo(fish); } catch { }
            }
            if (growthBless) AltarSystem.ConsumeOne(AltarSystem.BlessGrowth);
            try { FishAchievements.OnFishFed(fish.identifier, newGrade >= 0, true); } catch { }
            return true;
        }
        catch (Exception e)
        {
            Debug.LogWarning("[DredgeFishing] tank feed failed: " + e.Message);
            return false;
        }
    }

    /// <summary>
    /// 每晚鱼箱过夜结算后调用：仍活着的本模组鱼「养了一天」+1 进度点，并可能进阶品阶（最高传说，畸变固定）。
    /// 过夜正餐仍然由原版 TickTank（喂食器 / 箱内饲料或肉）负责，这里不补饥饿。
    /// </summary>
    public static void AfterNight(GameGridInventory tankGrid)
    {
        if (tankGrid == null || tankGrid.childItems == null) return;
        try
        {
            for (int i = 0; i < tankGrid.childItems.Count; i++)
            {
                GameItem fish = tankGrid.childItems[i];
                if (fish == null) continue;
                try
                {
                    if (!fish.IsTag("FISH_ITEM_TAG") || AquacultureHelper.IsDead(fish)) continue;
                    if (!IsModFish(fish, out FishRecord rec, out FishSpecies species)) continue;

                    int kept = DredgeFishingMod.GetIntTag(fish, KeptDaysTag, 0) + 1;
                    DredgeFishingMod.SetIntTag(fish, KeptDaysTag, kept);

                    if (rec == null || rec.Aberration) continue;
                    int grade = DredgeFishingMod.GradeForItem(fish);
                    if (grade < 0 || grade >= 6) continue;

                    int pts = DredgeFishingMod.GetIntTag(fish, GradePtsTag, 0) + NightPoints;
                    int need = GradeThreshold(grade);
                    bool upgraded = false;
                    if (pts >= need && Random.value < NightGradeChance)
                    {
                        grade = Mathf.Min(6, grade + 1);
                        DredgeFishingMod.SetIntTag(fish, DredgeFishingMod.GradeTag, grade);
                        DredgeFishingMod.SetIntTag(fish, GradeUpDayTag, CurrentDay());
                        pts = 0;
                        upgraded = true;
                    }
                    if (pts > need) pts = need;
                    DredgeFishingMod.SetIntTag(fish, GradePtsTag, pts);

                    if (upgraded)
                    {
                        try { DredgeFishingMod.RefreshFishPrice(fish); } catch { }
                        try { DredgeFishingMod.RefreshFishInfo(fish); } catch { }
                        try { FishAchievements.OnGradeUp(); } catch { }
                        Debug.Log("[DredgeFishing] tank fish grade up overnight: " + fish.identifier + " -> grade " + grade);
                    }
                }
                catch { }
            }
        }
        catch (Exception e)
        {
            Debug.LogWarning("[DredgeFishing] tank after-night failed: " + e.Message);
        }
    }
}