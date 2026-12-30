using System;
using System.Collections.Generic;
using HarmonyLib;
using UnityEngine;

namespace DredgeFishing
{
    // v3.11.45：本模组的鱼卵不再是「双击即孵化」的消耗品，而是像原版鱼卵一样放进养殖水箱慢慢养。
    // 原版 AgeOne 的鱼卵分支要求 FISH_FERTILIZED_TAG（未打该标签的卵只在缸里有同种喂饱雄鱼时才会受精），
    // 这里接管本模组鱼卵的过夜生长：每晚年龄 +1 → 2 晚后孵出鱼苗 <fishId>_fry 放入同一个水箱。
    [HarmonyPatch(typeof(AquacultureHelper), "AgeOne")]
    internal static class DredgeRoeAgePatch
    {
        private static bool Prefix(GameItem stock, GameGridInventory tankGrid)
        {
            try
            {
                if (stock == null || tankGrid == null) return true;
                // v3.22.0：鳗鱼受精卵（特殊商人渠道，原版鳗鱼不产卵）→ 由本模组接管孵化；
                // 药剂等级 > 0 时 100% 孵出人工畸变鳗。
                if (stock.IsTag(DredgeMutagen.EelRoeTag))
                {
                    DredgeMutagen.AgeEelRoe(stock, tankGrid);
                    return false;
                }
                // v3.22.0：原版罗非鱼卵打过畸变药剂 → 直接孵出对应等级的畸变罗非。
                if (stock.IsTag(DredgeMutagen.MutagenLevelTag) && !stock.IsTag("DREDGE_ROE_TAG"))
                {
                    DredgeMutagen.AgeVanillaMutagenRoe(stock, tankGrid);
                    return false;
                }
                if (!stock.IsTag("DREDGE_ROE_TAG")) return true;
                if (!stock.IsTag("FISH_ROE_TAG")) return true; // 胎生幼体是 FISH_FRY_TAG，走原版鱼苗成长分支
                FishSpecies species = AquacultureHelper.GetSpecies(stock);
                if (species == null) return true;
                DredgeFishingMod.AgeDredgeRoe(stock, species, tankGrid);
                return false;
            }
            catch (Exception e)
            {
                UnityEngine.Debug.LogWarning("[DredgeFishing] roe age patch: " + e.Message);
                return true;
            }
        }
    }

    // 鱼苗（<fishId>_fry）在原版养殖水箱里长成成鱼后（原版 GrowFry 生成成鱼），
    // 补写本模组 v3.11.43 的品级/体型/体重/体长/售价体系；若原鱼卵是受精卵，再按原规则掷一次畸变。
    [HarmonyPatch(typeof(AquacultureHelper), "GrowFry")]
    internal static class DredgeFryGrowPatch
    {
        private static void Prefix(GameItem fry, out int __state)
        {
            // v3.22.0：__state = 鱼卵的畸变药剂等级（0 = 未打药，1..3 = 已打药）；
            // 原逻辑的受精标记在 Postfix 里直接从鱼苗 tag 读取（DredgeFishingMod.AgeDredgeRoe 会在孵化时把药剂等级写到鱼苗上）。
            __state = 0;
            try
            {
                if (fry == null) return;
                if (fry.IsTag(DredgeMutagen.MutagenFryTag))
                    __state = fry.GetTagReadonly(DredgeMutagen.MutagenFryTag).GetInt();
            }
            catch { __state = 0; }
        }

        private static void Postfix(GameItem fry, GameGridInventory tankGrid, Dictionary<GameItem, float> gainedGrams, int __state)
        {
            try
            {
                if (gainedGrams == null || gainedGrams.Count == 0) return;
                bool fertilized = false;
                try { fertilized = fry != null && fry.IsTag(DredgeFishingMod.RoeFertilizedTag); } catch { fertilized = false; }
                List<GameItem> grown = new List<GameItem>(gainedGrams.Keys);
                for (int i = 0; i < grown.Count; i++)
                {
                    GameItem it = grown[i];
                    if (it == null) continue;
                    string id = it.identifier;
                    if (string.IsNullOrEmpty(id) || !id.StartsWith("dredge_", StringComparison.Ordinal)) continue;
                    if (!it.IsTag("DREDGE_FISH_TAG")) continue;
                    if (__state > 0 && DredgeMutagen.TryReplaceMutagenModAdult(it, __state, tankGrid)) continue;
                    DredgeFishingMod.FinalizeHatchedAdult(it, fertilized, tankGrid);
                }
            }
            catch (Exception e)
            {
                UnityEngine.Debug.LogWarning("[DredgeFishing] fry grow patch: " + e.Message);
            }
        }
    }

    // v3.11.46 品质成长体系（一）：原版 GetWeightGrams 是面板体重 / 售价 / 鱼缸快照的统一来源，
    // 这里按品级乘「品质体型倍率」——同体重分位下品质越高越重（普通 ×0.94 … 传说 ×1.20、畸变 ×1.26）。
    // 只作用于本模组带品级的成鱼（FISH_ITEM_TAG 且 identifier 以 dredge_ 开头），
    // 卵 / 鱼苗 / 原版鱼 / 尸体一律不动；喂食与过夜生长的热量曲线仍按原版基础克重走，互不干扰。
    [HarmonyPatch(typeof(AquacultureHelper), nameof(AquacultureHelper.GetWeightGrams))]
    internal static class DredgeQualityWeightPatch
    {
        private static void Postfix(GameItem item, ref int __result)
        {
            try
            {
                if (__result <= 0 || item == null) return;
                string id = item.identifier;
                if (string.IsNullOrEmpty(id) || !id.StartsWith("dredge_", StringComparison.Ordinal)) return;
                if (!item.IsTag("FISH_ITEM_TAG")) return;
                float mul = FishPricing.SizeMul(DredgeFishingMod.GradeForItem(item));
                if (Mathf.Abs(mul - 1f) > 0.0001f) __result = Mathf.Max(1, Mathf.RoundToInt(__result * mul));
            }
            catch { }
        }
    }

    // 养殖面板「下一阶段目标体重」同样按品质体型倍率放大，和 GetWeightGrams 的当前体重保持同一把尺子。
    [HarmonyPatch(typeof(AquacultureHelper), nameof(AquacultureHelper.GetTargetWeightGrams))]
    internal static class DredgeQualityTargetWeightPatch
    {
        private static void Postfix(GameItem item, ref int __result)
        {
            try
            {
                if (__result <= 0 || item == null) return;
                string id = item.identifier;
                if (string.IsNullOrEmpty(id) || !id.StartsWith("dredge_", StringComparison.Ordinal)) return;
                if (!item.IsTag("FISH_ITEM_TAG")) return;
                float mul = FishPricing.SizeMul(DredgeFishingMod.GradeForItem(item));
                if (Mathf.Abs(mul - 1f) > 0.0001f) __result = Mathf.Max(1, Mathf.RoundToInt(__result * mul));
            }
            catch { }
        }
    }

    // v3.11.46 品质成长体系（二）：原版 AdvanceGrowthProgress 每晚把 GetGrowthSpeed 累加到成长进度，
    // 这里按品级乘「品质成长速度倍率」——同样天数、同样喂饱的情况下，高品质鱼长得更快、更早长大成年
    // （良好 +3% … 传说 +23%、畸变 +28%，最高档也不会失控）。附带好处：养殖面板显示的成长速度也会体现品级差异。
    [HarmonyPatch(typeof(AquacultureHelper), nameof(AquacultureHelper.GetGrowthSpeed))]
    internal static class DredgeQualityGrowthPatch
    {
        private static void Postfix(GameItem item, ref float __result)
        {
            try
            {
                if (item == null || __result <= 0f) return;
                string id = item.identifier;
                if (string.IsNullOrEmpty(id) || !id.StartsWith("dredge_", StringComparison.Ordinal)) return;
                if (!item.IsTag("FISH_ITEM_TAG")) return;
                float mul = FishPricing.SpeedMul(DredgeFishingMod.GradeForItem(item));
                if (Mathf.Abs(mul - 1f) > 0.0001f) __result *= mul;
            }
            catch { }
        }
    }

    // v3.11.54：兼容旧存档中误拼成 <fishId>_roe_fry 的鱼苗物品 id。
    // 读档时 DirectoryMaster.Item 会把 _roe_fry 重定向到新注册的 <fishId>_fry，
    // 创建出的鱼苗 onLoaded 里 RefreshFryState 再修正贴图与名称，下次保存即写成新 id。
    [HarmonyPatch(typeof(DirectoryMaster), "Item", new Type[] { typeof(string), typeof(bool) })]
    internal static class DredgeLegacyFryIdRedirectPatch
    {
        private const string LegacySuffix = "_roe_fry";

        private static void Prefix(ref string identifier)
        {
            if (string.IsNullOrEmpty(identifier)) return;
            if (!identifier.StartsWith("dredge_", StringComparison.Ordinal)) return;
            if (!identifier.EndsWith(LegacySuffix, StringComparison.Ordinal)) return;
            identifier = identifier.Substring(0, identifier.Length - LegacySuffix.Length) + "_fry";
        }
    }
}