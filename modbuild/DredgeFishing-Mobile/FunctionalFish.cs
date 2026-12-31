using System;
using System.Collections.Generic;
using HarmonyLib;
using UnityEngine;

namespace DredgeFishing
{
    /// <summary>
    /// v3.33.0 功能性鱼与出肉参数复核：
    ///  1) 海月水母（含幻日水母）放入原版养鱼机器/RAS 水箱 → 净水（remediationMlPer100gPerNight，最多净化到纯水，箱内必须有水，原版每晚结算）。
    ///  2) 鲎（含冥灯鲎）用原版外科手术工具拖动 → 产出一支占格 1×2 的蓝血试管（奢侈品），每条鱼每天最多抽一次。
    ///  3) 出肉参数：出肉只由「食量 × 转化比」决定，重量只影响排污与每日消耗；甲壳类转化比下调、肉价上调。
    ///  4) 金枪鱼 → 金枪鱼肉（奢侈品）、三文鱼/红点鲑 → 三文鱼肉片（见 FishMeats）。
    ///  5) 畸变鱼宰杀产出的肉统一打上原版违禁品标签（ContrabandHelper，中级）。
    /// </summary>
    public static class FunctionalFish
    {
        public const string TubeId = "dredge_blue_blood_tube";
        public const string TubeSprite = "dredge_blue_blood_tube";
        public const string TubeDayTag = "DREDGE_BBB_DAY_INT";
        public const int TubeW = 1;
        public const int TubeH = 2;
        public const long TubeValue = 480L;
        public const string SurgeryToolId = "surgery_tool";

        private static readonly HashSet<string> HorseshoeIds = new HashSet<string>(StringComparer.Ordinal)
        {
            "dredge_horseshoe_crab", "dredge_horseshoe_crab_ab_1"
        };
        private static readonly HashSet<string> JellyIds = new HashSet<string>(StringComparer.Ordinal)
        {
            "dredge_aurora_jellyfish", "dredge_aurora_jellyfish_ab_1"
        };

        public static bool IsHorseshoe(string id) { return id != null && HorseshoeIds.Contains(id); }
        public static bool IsJelly(string id) { return id != null && JellyIds.Contains(id); }

        /// <summary>畸变鱼判定：野生畸变（_ab_N）与药剂催生的人工畸变体（_mut_N）都算。</summary>
        public static bool IsAberrantId(string id)
        {
            if (string.IsNullOrEmpty(id)) return false;
            return id.IndexOf("_ab_", StringComparison.Ordinal) >= 0 || id.IndexOf("_mut_", StringComparison.Ordinal) >= 0;
        }

        // ------------------------------------------------------------------ 出肉 / 排污 / 净水 参数

        /// <summary>
        /// 在鱼种工厂里对每条鱼调用一次，覆盖统一的默认常量：
        ///  - 出肉：只由 食量 × conversionEfficiency 决定（原版 GetMeatKcal = floor((KcalEaten − 卵重) × conversionEfficiency)），
        ///    weight 不进出肉公式。壳多肉少的蟹/龙虾/虾/海胆海星/螺 转化比下调（肉价同步上调，见 FishMeats.Categories）。
        ///  - 排污 / 每日消耗：重量越大排污越多、吃得越多。
        ///  - 海月水母：净水（只回补「water」、净化重金属/化学/物理污染物，原版上限 GetMaxPurityFromMachine(1.0) 即最多纯水）。
        /// </summary>
        public static FishSpecies TuneSpecies(FishSpecies sp, FishRecord f)
        {
            if (sp == null || f == null) return sp;
            string id = f.Id ?? "";
            float w = Mathf.Clamp(f.Weight, 1, 100);

            float conv = FishPricing.MeatBase(FishMeats.Classify(f));
            sp.conversionEfficiency = conv;

            // 重量 → 排污 & 每日消耗（这两项才是重量应该影响的）
            sp.wasteMlPer100gPerNight = 0.5f + Mathf.Min(1.5f, w * 0.02f);
            sp.maintenanceKcalPer100gPerNight = 2.0f + Mathf.Min(2.0f, w * 0.025f);

            if (IsJelly(id))
            {
                // 净水：比原版古河罗非鱼（0.5）更强一些；不吃饲料、不产生废物，只负责把水里的污染物吸掉。
                sp.remediationMlPer100gPerNight = 1.2f;
                sp.ignoresWaste = true;
                sp.pelletProof = true;
            }
            return sp;
        }

        // ------------------------------------------------------------------ 蓝血试管物品

        public static void Register(ModItemDirectory dir)
        {
            if (dir == null) return;
            if (!dir.Has(TubeId)) dir.Add(TubeId, CreateTube);
        }

        public static GameItem CreateTube()
        {
            try
            {
                DredgeFishingMod.EnsureSpritePPU();
                GameItemElement item = new GameItemElement(TubeId, "Items/itematlas", "unknown");
                item.SetName(Loc.T("item.blueblood.name"));
                item.SetSpriteAndShapeFromMod(DredgeFishingMod.ModId, TubeSprite);
                GridShapeBuilder shape = new GridShapeBuilder(TubeW, TubeH);
                shape.SetData("11", TubeW);
                item.SetShape(shape);
                try { item.ValidatePartialSprite(); } catch { }
                try { item.background.image.alphaHitTestMinimumThreshold = 0f; } catch { }
                item.shortDescription = Loc.T("item.blueblood.desc");
                item.flavorText = Loc.T("item.blueblood.flavor");
                item.unitValue = TubeValue;
                item.unitCount = 1;
                item.SetGameItemType("MEDICAL");
                item.SetGameItemType("LUXURY_ITEM");
                try { item.EnableManufacturer("ashvins"); } catch { }
                try { item.EnableProficiency("MEDICAL_PROFICIENCY"); } catch { }
                try { item.EnableTag("ITEM_MEDICAL_TAG"); } catch { }
                try { AudioHelper.InitEdibleAudio(item); } catch { }
                try { ModHelper.SetSource(item, DredgeFishingMod.ModId, Loc.T("mod.name")); } catch { }
                return item;
            }
            catch (Exception e)
            {
                Debug.LogError("[DredgeFishing] blue blood tube create failed: " + e);
                return null;
            }
        }

        // ------------------------------------------------------------------ 鲎：手术工具抽蓝血

        private static int Today()
        {
            try { if (StoreStation.Instance != null) return StoreStation.Instance.dayCounter; } catch { }
            return 0;
        }

        public static int DrawnDay(GameItem fish)
        {
            if (fish == null) return -9999;
            try { if (fish.IsTag(TubeDayTag)) return fish.GetTagReadonly(TubeDayTag).GetInt(); } catch { }
            return -9999;
        }

        public static bool DrawnToday(GameItem fish)
        {
            return DrawnDay(fish) == Today();
        }

        private static bool IsHorseshoeItem(GameItem item)
        {
            if (item == null) return false;
            try { return IsHorseshoe(item.identifier); } catch { return false; }
        }

        /// <summary>手术工具拖到鲎身上是否允许（可抽：是鲎、今天还没抽过、双方都是玩家物品）。</summary>
        public static bool CanDraw(GameItem tool, GameItem fish)
        {
            if (tool == null || fish == null) return false;
            if (!IsHorseshoeItem(fish)) return false;
            if (DrawnToday(fish)) return false;
            try { if (!GeneralHelper.IsItemOwned(tool, fish)) return false; } catch { }
            return true;
        }

        /// <summary>抽蓝血：标记今天已抽过，生成 1×2 蓝血试管放进背包；放不下则回滚并提示。</summary>
        public static bool DoDraw(GameItem tool, GameItem fish)
        {
            if (!CanDraw(tool, fish)) return false;
            GameItem tube = CreateTube();
            if (tube == null) return false;
            if (!TryGiveToPlayer(tube, tool))
            {
                try { tube.Destroy(); } catch { }
                Notify(Loc.T("blueblood.bagfull"));
                return false;
            }
            try { fish.ModifyTag(TubeDayTag, s => { s.Enable().SetInt(Today()); }); } catch { }
            try { AudioManager.Instance.Play3("click_vintage"); } catch { }
            Notify(Loc.T("blueblood.drawn"));
            return true;
        }

        private static void Notify(string msg)
        {
            if (string.IsNullOrEmpty(msg)) return;
            try { StoreUIManager.Instance.Notify(msg); } catch { }
        }

        /// <summary>把物品放进玩家背包（主背包 → 后备背包 → 回退到物品自身所在背包/地面逻辑）。</summary>
        public static bool TryGiveToPlayer(GameItem item, GameItem context)
        {
            if (item == null) return false;
            bool placed = false;
            try
            {
                EmporiumEntry emp = EmporiumEntry.Instance;
                if (emp != null)
                {
                    if (emp.invElement != null) GraphUtils.EmporiumTryAdd(emp.invElement, item);
                    placed = item.parentInventory != null;
                    if (!placed && emp.backInvinvElement != null)
                    {
                        GraphUtils.EmporiumTryAdd(emp.backInvinvElement, item);
                        placed = item.parentInventory != null;
                    }
                }
            }
            catch { placed = item.parentInventory != null; }
            if (!placed)
            {
                try { GraphUtils.EmporiumTryAdd(item); placed = item.parentInventory != null; } catch { }
            }
            return placed;
        }

        /// <summary>
        /// 给原版外科手术工具（surgery_tool）挂上「拖到鲎身上抽蓝血」的回调。
        /// 原版用 Delegate.Combine 挂多个委托，但 bool 型 Func 的组合结果是最后一个委托的返回值，
        /// 所以这里不能简单 Combine，而是把旧的整条委托包一层「我们命中就直接 true，否则走原逻辑」。
        /// </summary>
        public static void WrapSurgeryTool(GameItem tool)
        {
            if (tool == null) return;
            try
            {
                if (tool.identifier != SurgeryToolId) return;
                if (tool.IsTag("DREDGE_SURGERY_WRAPPED_TAG")) return;
                tool.EnableTag("DREDGE_SURGERY_WRAPPED_TAG", true);

                Func<GameItem, GameItem, bool> oldMay = tool.mayThisTargetItemFunc;
                Func<GameItem, GameItem, bool> oldCan = tool.canThisTargetItemFunc;
                Action<GameItem, GameItem> oldOn = tool.onThisTargetItemFunc;

                tool.mayThisTargetItemFunc = (s, t) => (IsHorseshoeItem(t) && !DrawnToday(t)) || (oldMay != null && oldMay(s, t));
                tool.canThisTargetItemFunc = (s, t) => CanDraw(s, t) || (oldCan != null && oldCan(s, t));
                tool.onThisTargetItemFunc = (s, t) =>
                {
                    if (IsHorseshoeItem(t))
                    {
                        // 鲎不是原版的「可挤卵鱼类」，抽完蓝血直接 return，不把事件继续交给原版挤卵逻辑。
                        if (CanDraw(s, t)) DoDraw(s, t);
                        return;
                    }
                    if (oldOn != null) oldOn(s, t);
                };
            }
            catch (Exception e)
            {
                Debug.LogWarning("[DredgeFishing] wrap surgery tool failed: " + e.Message);
            }
        }
    }

    // ---------------------------------------------------------------------- Harmony 钩子

    /// <summary>原版外科手术工具初始化完成时挂上鲎的抽血回调。</summary>
    [HarmonyPatch(typeof(AquacultureHelper), "InitEggSurgeryTool")]
    internal static class SurgeryToolHorseshoePatch
    {
        private static void Postfix(GameItem tool)
        {
            FunctionalFish.WrapSurgeryTool(tool);
        }
    }

    // Vanilla appends the scrap entry before its total-kcal summary. Keep that total unchanged.
    [HarmonyPatch(typeof(AquacultureHelper), "DescribeYield")]
    internal static class NonFishYieldPatch
    {
        private static void Postfix(FishSpecies species, ref string __result)
        {
            const string prefix = "DREDGE_SP_";
            string id = species?.speciesID;
            if (id == null || !id.StartsWith(prefix, StringComparison.Ordinal) || string.IsNullOrEmpty(__result)) return;
            int start = __result.IndexOf(" + fish scrap (", StringComparison.Ordinal);
            if (start < 0 || !FishMeats.MergeRemainder(DredgeFishingMod.FindFishRecord(id.Substring(prefix.Length)))) return;
            int end = __result.IndexOf(')', start);
            if (end > start) __result = __result.Remove(start, end - start + 1);
        }
    }

    // PlaceAll rolls back the entire fillet batch if even one byproduct is rejected.
    // Leave ownership, grid capacity, harvest filters and dispenser routing to vanilla.
    [HarmonyPatch(typeof(MachineAutoButcher), "IsTrayItem")]
    internal static class AutoButcherMaterialPatch
    {
        private static void Postfix(GameItem __0, ref bool __result)
        {
            if (!__result && DredgeMaterials.IsMaterial(__0)) __result = true;
        }
    }

    /// <summary>
    /// 畸变鱼宰杀：原版 CreateFilletPieces 产出鱼片/肉块后，统一打上原版违禁品标签（中级）。
    /// 只处理来源是畸变鱼（_ab_N 野生畸变 / _mut_N 人工畸变体）的产出，普通鱼不受影响。
    /// </summary>
    [HarmonyPatch(typeof(AquacultureHelper), "CreateFilletPieces")]
    internal static class AberrationMeatContrabandPatch
    {
        private static void Postfix(GameItem fish, List<GameItem> __result)
        {
            try
            {
                if (fish == null || __result == null) return;
                string fid = null;
                try { fid = fish.identifier; } catch { }
                FishMeats.MergeScrap(DredgeFishingMod.FindFishRecord(fid), __result);
                if (!FunctionalFish.IsAberrantId(fid)) return;
                // v3.47.0：先追加素材掉落（不依赖肉块是否为空），再处理肉块标签。
                try { DredgeMaterials.AppendButcherDrops(fish, __result); }
                catch (Exception e) { Debug.LogWarning("[DredgeFishing] append material drops failed: " + e.Message); }
                for (int i = 0; i < __result.Count; i++)
                {
                    GameItem meat = __result[i];
                    if (meat == null) continue;
                    // 素材掉落也带 [畸变]，但只有肉块需要额外打违禁品/畸变肉角标。
                    if (DredgeMaterials.IsMaterial(meat))
                    {
                        try { DredgeMaterials.ApplyState(meat); } catch { }
                        continue;
                    }
                    try
                    {
                        if (!ContrabandHelper.IsContraband(meat))
                            ContrabandHelper.InitContrabandItem(meat, 2);
                    }
                    catch (Exception e) { Debug.LogWarning("[DredgeFishing] contraband meat tag failed: " + e.Message); }
                    // v3.35.0：再打上畸变鱼肉专属标签，物品格右上角显示呼吸角标，一眼识别
                    AberrantMeatFx.Mark(meat);
                    try { DredgeMaterials.EnsureAberrantType(meat); } catch { }
                }
            }
            catch (Exception e)
            {
                Debug.LogWarning("[DredgeFishing] aberration meat patch failed: " + e.Message);
            }
        }
    }
}