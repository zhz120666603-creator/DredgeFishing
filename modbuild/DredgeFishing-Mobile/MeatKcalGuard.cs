using System;
using System.Collections.Generic;
using HarmonyLib;
using UnityEngine;
using UnityEngine.UI;

namespace DredgeFishing
{
    // Pass a per-call view to vanilla projections. Never mutate the shared species.
    [HarmonyPatch(typeof(AquacultureHelper), "AddConversionLine")]
    internal static class IndividualConversionView
    {
        internal static void Prefix(GameItem item, ref FishSpecies species)
        {
            if (item == null || species == null || DredgeFishingMod.FindFishRecord(item.identifier) == null) return;
            var s = species;
            species = new FishSpecies {
                speciesID=s.speciesID, groupCount=s.groupCount, stageStartDays=s.stageStartDays,
                stageWeightGrams=s.stageWeightGrams, maintenanceKcalPer100gPerNight=s.maintenanceKcalPer100gPerNight,
                growthKcalPerGram=s.growthKcalPerGram, eggKcalPerGram=s.eggKcalPerGram,
                meatItems=s.meatItems, diet=s.diet, pelletProof=s.pelletProof,
                conversionEfficiency=FishPricing.YieldFactor(s.conversionEfficiency,DredgeFishingMod.GradeForItem(item))
            };
        }
    }
    [HarmonyPatch(typeof(AquacultureHelper), "AddRaiseOutlookLine")]
    internal static class IndividualElderView
    {
        private static void Prefix(GameItem item, ref FishSpecies species) => IndividualConversionView.Prefix(item, ref species);
    }

    // 鱼 tooltip 在构造“肉类”一行时调用 AquacultureHelper.GetMeatKcal。
    // 实测在个别环境下，原版静态方法会因空引用中断，
    // 整张描述面板因此不再弹出。这里做一层空安全兜底：
    // 解析物种并按原版同一公式读取身体热量；任一对象为空则返回 0，
    // 同时把异常与物品标识写入日志，便于后续定位具体缺失字段。
    [HarmonyPatch(typeof(AquacultureHelper), nameof(AquacultureHelper.GetMeatKcal))]
    internal static class MeatKcalGuardPatch
    {
        private static bool _logged;

        private static bool Prefix(GameItem item, ref int __result)
        {
            try
            {
                if (item == null)
                {
                    __result = 0;
                    return false;
                }

                FishSpecies species = AquacultureHelper.GetSpecies(item);
                if (species == null)
                {
                    __result = 0;
                    return false;
                }

                float eaten = SafeFloat(item, "FISH_KCAL_EATEN_TAG");
                float eggs = SafeFloat(item, "FISH_EGG_GRAMS_TAG");
                float feed = Mathf.Max(0f, eaten - eggs * species.eggKcalPerGram);
                if (DredgeFishingMod.FindFishRecord(item.identifier) != null && item.IsTag("FISH_ITEM_TAG"))
                {
                    __result = FishPricing.MeatKcal(feed, species.conversionEfficiency, DredgeFishingMod.GradeForItem(item));
                }
                else __result = Mathf.FloorToInt(feed * species.conversionEfficiency);
                return false;
            }
            catch (Exception e)
            {
                if (!_logged)
                {
                    _logged = true;
                    Debug.LogWarning("[DredgeFishing] GetMeatKcal guard: " + e);
                }
                __result = 0;
                return false;
            }
        }

        private static float SafeFloat(GameItem item, string tag)
        {
            try
            {
                if (item.IsTag(tag))
                {
                    return item.GetTagReadonly(tag).GetFloat();
                }
            }
            catch
            {
                // 标签状态缺失时按 0 处理，不让 tooltip 中断。
            }
            return 0f;
        }
    }

    // v3.11.10：未成年的鱼（幼鱼/亚成鱼）体热量低于最小肉块阈值（100 千卡），
    // 原版 BreakDownMeat 贪心拆分后一件都切不出来，玩家拿刀杀鱼后什么肉都不掉。
    // 对深空暗涌的鱼兜底：只要没有任何肉块产出，就至少给小档肉块，保证「杀鱼必掉肉」。
    [HarmonyPatch(typeof(AquacultureItems), nameof(AquacultureItems.BreakDownMeat))]
    internal static class DredgeMeatMinimumPatch
    {
        private static void Postfix(FishSpecies species, int kcal, List<string> __result)
        {
            try
            {
                if (__result == null || __result.Count > 0) return;
                if (species == null || string.IsNullOrEmpty(species.speciesID)) return;
                if (!species.speciesID.StartsWith("DREDGE_SP_", StringComparison.Ordinal)) return;
                var items = species.meatItems;
                if (items == null || items.Length == 0) return;
                string smallest = items[items.Length - 1].id;
                if (!string.IsNullOrEmpty(smallest)) __result.Add(smallest);
            }
            catch (Exception e)
            {
                Debug.LogWarning("[DredgeFishing] minimum meat patch: " + e.Message);
            }
        }
    }

    // 我方新增肉品的千卡/售价：原版静态 switch 只认原版鱼片，识别不到会返回 0，
    // 导致宰杀产出汇总与估价偏低。这里按肉品定义补上识别。
    [HarmonyPatch(typeof(AquacultureItems), nameof(AquacultureItems.GetMeatKcal))]
    internal static class CustomMeatKcalPatch
    {
        private static bool Prefix(string identifier, ref int __result)
        {
            MeatDef def = FishMeats.ById(identifier);
            if (def == null) return true;
            __result = def.Kcal;
            return false;
        }
    }

    [HarmonyPatch(typeof(AquacultureItems), nameof(AquacultureItems.GetMeatValue))]
    internal static class CustomMeatValuePatch
    {
        private static bool Prefix(string identifier, ref int __result)
        {
            MeatDef def = FishMeats.ById(identifier);
            if (def == null) return true;
            __result = def.Value;
            return false;
        }
    }

    // 科技鱼箱用自有标签（DREDGE_TANK_GRID_TAG），不挂原版 RAS 水箱标签。
    // 原版 WillSuffocateTonight 在宿主不是 RAS 机器时默认返回“会窒息”，这里对自家鱼箱
    // 直接判定为不会窒息，避免箱内活鱼 tooltip 误报“将窒息”。
    [HarmonyPatch(typeof(AquacultureHelper), nameof(AquacultureHelper.WillSuffocateTonight))]
    internal static class TankSuffocateGuardPatch
    {
        private static bool Prefix(GameItem stock, ref bool __result)
        {
            try
            {
                GameInventory inv = stock?.parentInventory;
                if (inv != null && inv.IsTag(FishingTools.TankGridTag))
                {
                    __result = false;
                    return false;
                }
            }
            catch (Exception e)
            {
                Debug.LogWarning("[DredgeFishing] suffocate guard: " + e.Message);
            }
            return true;
        }
    }

    // v3.11.49：科技鱼箱已接入原版养殖循环（TechTankAquaculture）：箱内鱼会饿、会老死，
// 必须放开 OnFishDead 让原版 HandleStarvation / 寿命死亡正常把鱼变成尸体。
    // 原先拦截箱内 OnFishDead 的 TankNoDeathGuardPatch 已移除；玩家动刀（OnBladeUsed → OnFishDead）
    // 与饥饿/老死现在走同一条原版路径，不再需要 TankBladeAllowPatch 特判。
    // 夜间过夜回调的“离开水就死/销毁”仍由下面 InitFryItem / InitFishItem 包装层在自家鱼箱格内跳过。

    // 自家鱼卵/幼体（DREDGE_ROE_TAG）是孵化的种子，不是饲料：放进原版养殖缸时，原版 TryFeed
    // 会把缸里 !IsFish && !IsGroup && !CANNED_FOOD && CanEat 的东西当食物喂鱼（原版鱼卵靠
    // FISH_GROUP_TAG 豁免）。我们的鱼卵只有 FOOD + 60 千卡，会被草食/杂食鱼当普通食物吃掉，
    // 这里让 CanEat 对自家鱼卵一律返回 false。
    [HarmonyPatch(typeof(AquacultureHelper), nameof(AquacultureHelper.CanEat))]
    internal static class DredgeRoeNotFoodPatch
    {
        private static bool Prefix(GameItem food, ref bool __result)
        {
            if (food != null && food.IsTag("DREDGE_ROE_TAG"))
            {
                __result = false;
                return false;
            }
            return true;
        }
    }

    // 悬停本 Mod 的鱼时，先按当前标签重算一次自定义描述块（体长/稀有度/宰杀掉落），
    // 保证喂食、生长、变成尸体之后 tooltip 上的“宰杀掉落”与真实掉落一致。
    [HarmonyPatch(typeof(AquacultureHelper), nameof(AquacultureHelper.CreateTooltip))]
    internal static class FishInfoRefreshPatch
    {
        private static void Prefix(GameItem item)
        {
            try { DredgeFishingMod.RefreshFishInfo(item); }
            catch (Exception e) { Debug.LogWarning("[DredgeFishing] refresh fish info: " + e.Message); }
        }
    }

    // v3.11.43：原版 GetTooltip / GetTooltipAdvanced（普通悬停 / 高级悬停两条独立入口）都是先算「售价」行、
    // 再调用 AquacultureHelper.CreateTooltip，若只在 CreateTooltip 前刷新，鱼缸里养大后的第一次悬停会显示旧售价。
    // 这里在 tooltip 最开头就把本 Mod 活鱼的售价 / 体长按当前体重与年龄刷新好，售价行与属性行永远同步。
    // v3.37.0 修复：Harmony 的类级 [HarmonyPatch] 写多条会被 Merge 成「后者覆盖前者」，只有最后一条生效；
    // 因此类上只留一条（GetTooltipAdvanced），普通 GetTooltip 改成带 [HarmonyPrefix] 的方法级特性单独挂。
    [HarmonyPatch(typeof(GameItemElement), nameof(GameItemElement.GetTooltipAdvanced))]
    internal static class FishPriceTooltipPrefixPatch
    {
        private static void Prefix(GameItemElement __instance)
        {
            Refresh(__instance);
        }

        [HarmonyPatch(typeof(GameItemElement), nameof(GameItemElement.GetTooltip))]
        [HarmonyPrefix]
        private static void PrefixBasic(GameItemElement __instance)
        {
            Refresh(__instance);
        }

        private static void Refresh(GameItemElement __instance)
        {
            try
            {
                GameItem item = __instance;
                if (item == null || !item.IsTag("FISH_ITEM_TAG")) return;
                string id = item.identifier;
                if (string.IsNullOrEmpty(id) || !id.StartsWith("dredge_", StringComparison.Ordinal)) return;
                DredgeFishingMod.RefreshFishInfo(item);
            }
            catch (Exception e) { Debug.LogWarning("[DredgeFishing] tooltip fish price refresh: " + e.Message); }
        }
    }

    // v3.11.43：原版养殖箱每晚过夜成长（AgeOne）后立刻重算一次售价——
    // 哪怕玩家第二天不悬停直接出售 / 拖给收购商，拿到的也是养大后的最新价值。
    [HarmonyPatch(typeof(AquacultureHelper), "AgeOne")]
    internal static class FishPriceNightlyRefreshPatch
    {
        private static void Postfix(GameItem stock)
        {
            try
            {
                if (stock == null || !stock.IsTag("FISH_ITEM_TAG")) return;
                string id = stock.identifier;
                if (string.IsNullOrEmpty(id) || !id.StartsWith("dredge_", StringComparison.Ordinal)) return;
                DredgeFishingMod.RefreshFishPrice(stock);
                FishAchievements.SeasonNight(stock);
            }
            catch (Exception e) { Debug.LogWarning("[DredgeFishing] nightly fish price refresh: " + e.Message); }
        }
    }

    // 科技鱼箱格使用自有标签 FishingTools.TankGridTag，绝不携带原版 RAS_TANK_GRID_TAG。
    // 原版（及任何只认原版标签的功能）判断“是不是原版水箱”都只看这个标签，所以只要鱼箱格
    // 上永远没有它，本 Mod 的鱼箱就不会被原版 RAS 机器逻辑当作带水槽的机器接管：
    //   · 原版循环水机器的水槽/过滤/供电逻辑不会介入；
    //   · 任何会给原版水箱附加“缸内鱼类/观赏/管理”界面的第三方内容也不会把它当成水箱；
    //   · 箱内养殖由 TechTankAquaculture 主动调 AquacultureHelper.TickTank 完成（v3.11.49）。
    // 下面两道回调包装仍覆盖“离开水就死/销毁”的原版路径：
    //   1) 幼体 InitFryItem 回调：在自家鱼箱格里跳过“非水箱即销毁”；
    //   2) 成鱼 InitFishItem 回调：在自家鱼箱格里跳过“非水箱即 OnFishDead”
    //      （箱内饥饿/老死由 TechTankAquaculture 的夜晚 TickTank 正常触发）。

    // 幼体：原版 InitFryItem 的 onCycleEndSlotItemFunc 在 !IsInTank 时直接 Destroy，
    // 摘掉 RAS 标签后幼体放箱内过夜会被销毁。这里把回调包一层：在我方鱼箱格里直接跳过。
    [HarmonyPatch(typeof(AquacultureHelper), nameof(AquacultureHelper.InitFryItem))]
    internal static class TankFryNoDestroyPatch
    {
        private static void Postfix(GameItem item)
        {
            GuardCycleEnd(item, "fry");
        }

        internal static void GuardCycleEnd(GameItem item, string tag)
        {
            try
            {
                if (item == null) return;
                Action<GameItem, GameInventory, SlotMarker> orig = item.onCycleEndSlotItemFunc;
                if (orig == null) return;
                item.onCycleEndSlotItemFunc = (curItem, curInv, marker) =>
                {
                    // Check the current container each night, including pre-3.47.40 loot.
                    if (tag == "fish" && curInv != null && curInv.IsTag("DF_CHEST_GRID")) return;
                    if (curItem != null && curItem.IsTag("DF_CHEST_AIR")) curItem.DisableTag("DF_CHEST_AIR");
                    if (curInv != null && curInv.IsTag(FishingTools.TankGridTag)) return;
                    orig(curItem, curInv, marker);
                };
            }
            catch (Exception e)
            {
                Debug.LogWarning("[DredgeFishing] tank " + tag + " guard: " + e.Message);
            }
        }
    }

    // 成鱼：原版 InitFishItem 的 onCycleEndSlotItemFunc 在 !IsInTank 时调 OnFishDead。
    // 同上包一层，在我方鱼箱格里跳过（箱内自然死亡由夜晚 TickTank 自己触发，不靠这个离开水回调）。
    [HarmonyPatch(typeof(AquacultureHelper), nameof(AquacultureHelper.InitFishItem))]
    internal static class TankFishNoDieCallbackPatch
    {
        private static void Postfix(GameItem item)
        {
            TankFryNoDestroyPatch.GuardCycleEnd(item, "fish");
        }
    }

    // 材料拖放升级：原版废金属/金属锭的 may/can 目标判定是静态白名单，
    // 只认原版水箱/笼子/反应堆等，我方钓竿/鱼箱不在名单内，源侧判定返回 false，
    // 把我方目标侧的回调一并 AND 掉，导致材料拖上去不亮绿、不触发升级。
    // 这里 Postfix 放行我方未满级工具作为材料升级目标。
    [HarmonyPatch(typeof(MaterialDirectory), nameof(MaterialDirectory.CanScrapMetalTargetItem))]
    internal static class ScrapMetalTargetPatch
    {
        private static void Postfix(GameItem source, GameItem target, ref bool __result)
        {
            try { if (FishingTools.IsUpgradeTarget(target, FishingTools.RodId)) __result = true; }
            catch { }
        }
    }

    [HarmonyPatch(typeof(MaterialDirectory), nameof(MaterialDirectory.CanIngotTarget))]
    internal static class IngotTargetPatch
    {
        private static void Postfix(GameItem source, GameItem target, ref bool __result)
        {
            try { if (FishingTools.IsUpgradeTarget(target, FishingTools.BasketId)) __result = true; }
            catch { }
        }
    }

    // ===== v3.38.0：外出「选择要携带的背包」列表所有占格都要能弹物品详情 =====
    // 原版 GameItemElement 构造时把 background.image.alphaHitTestMinimumThreshold 设为极小正数，
    // 悬停射线只命中不透明像素；背包预览克隆（尤其 4×4 的钓鱼佬套装）贴图带透明边，
    // 所以只有部分占格能触发 ItemTooltip。响应选择窗里的克隆物品整个占格矩形都应可悬停。
    [HarmonyPatch(typeof(EmporiumEntry), nameof(EmporiumEntry.SetResponseWindow))]
    internal static class ResponseChoiceHitAreaPatch
    {
        private static void Postfix(EmporiumEntry __instance)
        {
            try
            {
                if (__instance == null) return;
                MakeWholeShape(SafeChildren(__instance.responseInventory));
                MakeWholeShape(SafeChildren(__instance.responseInventoryClosable));
            }
            catch (Exception e)
            {
                Debug.LogWarning("[DredgeFishing] response hit area patch: " + e.Message);
            }
        }

        private static List<GameItem> SafeChildren(GameInventory inv)
        {
            if (inv == null) return null;
            try { return inv.childItems; } catch { return null; }
        }

        private static void MakeWholeShape(List<GameItem> items)
        {
            if (items == null) return;
            for (int i = 0; i < items.Count; i++)
            {
                GameItemElement el = items[i] as GameItemElement;
                if (el == null || el.background == null || el.background.image == null) continue;
                Image img = el.background.image;
                img.alphaHitTestMinimumThreshold = 0f;
                img.raycastTarget = true;
            }
        }
    }

    // ===== 外出携带（夜间远征「选择背包」列表）问号的根因修复 =====
    // 原版 ResponseList.CreateAfterhoursResponse 给每个 BACKPACK_TAG 背包克隆一个预览物品：
    //   GameItem clone = DirectoryMaster.Item("");
    //   clone.SetSpriteAndShape(backpack.spriteAtlasPath, backpack.spritePath);
    // GameItem.SetSpriteAndShape → BuildShapeFromSprite → RenderHandler.LoadFromAtlas(atlasPath, name)
    // 原版只会在 Resources 图集里找，mod 物品的 spriteAtlasPath 是 mod ID（dredge_fishing），
    // 必然查不到 → 返回 unknownSprite（“?”）+ 1×1 占格。之前无论怎么给原物品重贴精灵都没用，
    // 因为列表里显示的是这个克隆体。下面两处补丁分别修「取图」与「占格」：
    //   1) RenderHandler.LoadFromAtlasRaw 查不到时按 (modId, spriteKey) 到已加载 mod 的 Sprites 里取真图；
    //   2) GameItem.SetSpriteAndShape 对本 mod 精灵按权威占格重设形状（避免按 128×192 纹理被算成 8×12）。
    [HarmonyPatch(typeof(RenderHandler), "LoadFromAtlasRaw")]
    internal static class ModAtlasSpriteFallbackPatch
    {
        private static void Postfix(string atlasPath, string name, ref Sprite __result)
        {
            if (__result != null) return;
            try
            {
                if (string.IsNullOrEmpty(atlasPath) || string.IsNullOrEmpty(name)) return;
                var mods = ModLoader.Mods;
                if (mods == null) return;
                LoadedMod mod = mods.Find(m => m.Manifest != null && m.Manifest.ID == atlasPath);
                if (mod?.Sprites != null && mod.Sprites.TryGetValue(name, out Sprite sp) && sp != null)
                {
                    __result = sp;
                }
            }
            catch (Exception e)
            {
                Debug.LogWarning("[DredgeFishing] mod atlas fallback: " + e.Message);
            }
        }
    }

    // 原版先读图集 mip 再算占格。对已知的本 Mod 贴图直接返回定义，避免先采样无效 mip。
    [HarmonyPatch(typeof(GameItem), nameof(GameItem.BuildShapeFromSprite))]
    internal static class ModSpriteShapeFixPatch
    {
        private static bool Prefix(string spriteAtlasPath, string spritePath, ref GridShapeBuilder __result)
        {
            if (spriteAtlasPath != DredgeFishingMod.ModId) return true;
            if (!DredgeFishingMod.TryGetCanonicalShape(spritePath, out int w, out int h, out string mask)
                || w <= 0 || h <= 0 || mask == null || mask.Length != w * h) return true;
            __result = new GridShapeBuilder(w, h).SetData(mask, w);
            return false;
        }
    }

    // 旧存档读档迁移：原版 SaveManager.DecodeNodes 会先用存档里旧的 itemShape 覆盖物品占格，
    // 再只调用 SetSprite（不走 SetSpriteAndShape），因此旧档里仍保留旧 L 形占格的鱼不会自动更新。
    // 这里在尚未放入任何背包（读档解码阶段 parentInventory == null）时，把 sprite 属于本 Mod 的
    // 物品占格校正为当前权威占格；已放入背包的物品不改，避免破坏格位布局。
    [HarmonyPatch(typeof(GameItem), nameof(GameItem.SetSprite))]
    internal static class ModSpriteDecodeShapePatch
    {
        private static void Postfix(GameItem __instance, string spriteAtlasPath, string spritePath)
        {
            try
            {
                if (__instance == null || spriteAtlasPath != DredgeFishingMod.ModId) return;
                if (__instance.parentInventory != null) return;
                if (!DredgeFishingMod.TryGetCanonicalShape(spritePath, out int w, out int h, out string mask))
                    return;
                GridShapeBuilder shape = new GridShapeBuilder(w, h);
                shape.SetData(mask, w);
                __instance.SetShape(shape);
            }
            catch (Exception e)
            {
                Debug.LogWarning("[DredgeFishing] mod sprite decode shape fix: " + e.Message);
            }
        }
    }

    // ===== 科技鱼箱格「永不携带原版水箱标签」的总闸 =====
    // Prefix 永远先于任何 Postfix 执行：每次 GameGridInventory.Validate 之前，只要这个格子
    // 是本 Mod 的科技鱼箱（带自有标签，或宿主物品就是 dredge_basket），就立刻把原版
    // RAS_TANK_GRID_TAG 摘掉。这样无论旧存档、物品克隆还是别的代码把原版标签写回来，
    // 原版养殖循环与任何“认原版标签”的外部界面都没有机会看到它。
    // 它只清理原版标签，不读取、不引用、不依赖任何其它模组。
    [HarmonyPatch(typeof(GameGridInventory), nameof(GameGridInventory.Validate))]
    internal static class TankGridTagGuardPatch
    {
        private static void Prefix(GameGridInventory __instance)
        {
            try
            {
                if (__instance == null) return;
                if (!__instance.IsTag("RAS_TANK_GRID_TAG")) return;
                bool ours = __instance.IsTag(FishingTools.TankGridTag);
                if (!ours)
                {
                    GameItem owner = __instance.GetParentItem();
                    if (owner != null && (owner.identifier == FishingTools.BasketId || DecorativeAquariums.IsAquariumId(owner.identifier))) ours = true;
                }
                if (ours) __instance.DisableTag("RAS_TANK_GRID_TAG");
            }
            catch
            {
                // 标签状态缺失等异常不影响原版流程。
            }
        }
    }

    // 原版 GameItemElement 把 flavorText 统一渲染成「灰色斜体」（GameItemElement.GetTooltipBasic）。
    // 本 Mod 的鱼 / 宝箱 / 金钥 / 特殊藏品把那段介绍文字放在 flavorText 里，结果在悬浮窗里变成
    // 灰斜体，和原版机器说明的白色正体不一致。这里在生成 tooltip 前把自家物品的 flavorText
    // 并入 shortDescription（原版以 White 正体渲染）并清空 flavorText：
    //   · 新建物品在创建时已直接写入 shortDescription，这里是兜底；
    //   · 旧存档里的物品第一次悬停时自动迁移，无需重新获得。
    // 仅处理 identifier 以 dredge_ 开头的本 Mod 物品，不影响原版与其它模组。
    // v3.37.0 修复：类级多条 [HarmonyPatch] 会被 Harmony Merge 成「后者覆盖前者」，这里类上留
    // GetTooltipAdvanced，普通悬停 GetTooltip 用方法级特性 + [HarmonyPrefix] 单独挂。
    [HarmonyPatch(typeof(GameItemElement), nameof(GameItemElement.GetTooltipAdvanced))]
    internal static class ModItemWhiteDescPatch
    {
        private static void Prefix(GameItemElement __instance)
        {
            Migrate(__instance);
        }

        [HarmonyPatch(typeof(GameItemElement), nameof(GameItemElement.GetTooltip))]
        [HarmonyPrefix]
        private static void PrefixBasic(GameItemElement __instance)
        {
            Migrate(__instance);
        }

        private static void Migrate(GameItemElement __instance)
        {
            try
            {
                GameItem item = __instance;
                if (item == null) return;
                string id = item.identifier;
                if (string.IsNullOrEmpty(id) || !id.StartsWith("dredge_", StringComparison.Ordinal)) return;
                string flavor = item.flavorText;
                if (string.IsNullOrEmpty(flavor)) return;
                string desc = item.shortDescription ?? "";
                item.flavorText = "";
                if (desc.Length == 0)
                    item.shortDescription = flavor;
                else if (!desc.EndsWith(flavor, StringComparison.Ordinal))
                    item.shortDescription = desc + "\n\n" + flavor;
            }
            catch (Exception e)
            {
                Debug.LogWarning("[DredgeFishing] white desc tooltip: " + e.Message);
            }
        }
    }
}
