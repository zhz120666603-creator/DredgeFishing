using System;
using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using UnityEngine;

namespace DredgeFishing
{
    // v3.11.50 科技鱼箱接入原版水产养殖玩法（在 v3.11.49 基础上补完喂食优先级与喂食器槽位）：
    //   · 箱内可放鱼卵、鱼苗、鱼食/鱼饵（TankAllowedTags 包含 FISH_GROUP_TAG、CALORIE_VALUE_TAG）；
    //   · 每晚过夜由鱼箱 onCycleEndSlotItemFunc 调原版 AquacultureHelper.TickTank：
    //     鱼卵孵化、鱼苗长大、鱼吃食/饥饿/饿死、成鱼产卵/产苗，全部沿用原版；
    //   · 科技鱼箱没有水体/过滤/供电槽：以 isPowered=true、waterTank=null 传入，
    //     由 ApplyWaterChecks Prefix 在“无水体且活物全在本 Mod 鱼箱格”时跳过水质/缺氧判定；
    //   · 喂食器专属槽：箱内界面有独立喂食器槽（只收原版喂食机器），传给 TickTank 的 dispenserSlot；
    //   · 肉食/杂食掠食鱼的喂食优先级（科技鱼箱内）：
    //       ① 喂食器里的肉料 / 尸体 / 箱内肉类 → ② 未受精鱼卵 → ③ 草食性鱼（体重 ≤ 自身 20% 才会攻击）；
    //   · 未受精鱼卵在喂食阶段结束后，若同缸有同种喂饱成体雄鱼才会被受精（受精卵不再被当食物/猎物）；
    //     因此同缸同时有肉食鱼时，若肉/尸体不够吃，鱼卵可能先被吃掉，也可能存活下来被受精。
    public static class TechTankAquaculture
    {
        private static readonly List<GameSlotInventory> EmptyFilters = new List<GameSlotInventory>();

        /// <summary>把科技鱼箱挂到原版夜间循环：鱼箱在背包/套装/夜出背包里都会随所有物品一起触发。</summary>
        public static void BindNightCycle(GameItem item)
        {
            if (item == null) return;
            try
            {
                item.onCycleEndSlotItemFunc = HandleNightCycle;
            }
            catch (Exception e)
            {
                Debug.LogWarning("[DredgeFishing] bind tank night cycle: " + e.Message);
            }
        }

        private static void HandleNightCycle(GameItem item, GameInventory inv, SlotMarker marker)
        {
            try
            {
                if (item == null) return;
                TickBasket(item);
            }
            catch (Exception e)
            {
                Debug.LogWarning("[DredgeFishing] tech tank night cycle: " + e);
            }
        }

        public static GameGridInventory FindTankGrid(GameItem basket)
        {
            if (basket == null) return null;
            try
            {
                List<GameGridInventory> grids = GraphUtils.FindChildrenType<GameGridInventory>(basket);
                if (grids == null) return null;
                for (int i = 0; i < grids.Count; i++)
                {
                    if (grids[i] != null && grids[i].IsTag(FishingTools.TankGridTag)) return grids[i];
                }
            }
            catch { }
            return null;
        }

        /// <summary>找到科技鱼箱窗口里的喂食器专属槽（GameSlotInventory，TankFeedSlotTag）。</summary>
        public static GameSlotInventory FindFeedSlot(GameItem basket)
        {
            if (basket == null) return null;
            try
            {
                List<GameSlotInventory> slots = GraphUtils.FindChildrenType<GameSlotInventory>(basket);
                if (slots != null)
                {
                    for (int i = 0; i < slots.Count; i++)
                    {
                        if (slots[i] != null && slots[i].IsTag(FishingTools.TankFeedSlotTag)) return slots[i];
                    }
                }
            }
            catch { }
            // 兜底：按面板角色找槽位（防止旧存档未保留 slot tag）。
            try
            {
                PixelWindow window = basket.contentWindow;
                MachineryPanelRow row = window != null ? window.childElement as MachineryPanelRow : null;
                if (row != null && row.Panels != null)
                {
                    for (int i = 0; i < row.Panels.Count; i++)
                    {
                        MachineryPanel panel = row.Panels[i];
                        if (panel == null || panel.role != FishingTools.TankFeedPanelRole) continue;
                        if (panel.content is GridPixelElement gpe)
                        {
                            List<GameSlotInventory> inner = GraphUtils.FindChildrenType<GameSlotInventory>(gpe);
                            if (inner != null && inner.Count > 0) return inner[0];
                        }
                        else if (panel.content is MachineryIntake intake && intake.content is GameSlotInventory direct)
                        {
                            return direct;
                        }
                    }
                }
            }
            catch { }
            return null;
        }

        public static void TickBasket(GameItem basket)
        {
            GameGridInventory grid = FindTankGrid(basket);
            if (grid == null) return;
            if (grid.childItems != null && grid.childItems.Count > 0)
            {
                GameSlotInventory feedSlot = FindFeedSlot(basket);
                AquacultureHelper.TickTank(basket, grid, null, EmptyFilters, feedSlot, true);
            }
            // v3.12.0：过夜仍由原版 TickTank 负责吃正餐（喂食器 / 箱内饲料或肉）；这里只结算「养了一天」的品阶进度，
            // 并通知鱼箱观赏层第二天水草可能重新冒芽。
            // 空缸也必须走这一段：否则清空鱼后残根/水草过夜不会清理，夜间水草计时也不会重置。
            try { Tank.TankLife.AfterNight(grid); } catch { }
            try { Tank.TankView.NotifyNight(grid); } catch { }
        }

        // ---------- 鱼卵 / 食性判定 ----------

        /// <summary>是否为鱼卵（不含鱼苗）。</summary>
        public static bool IsRoe(GameItem item)
        {
            if (item == null) return false;
            try { return item.IsTag("FISH_ROE_TAG") && item.IsTag("FISH_GROUP_TAG"); }
            catch { return false; }
        }

        public static bool IsFertilizedRoe(GameItem item)
        {
            if (!IsRoe(item)) return false;
            try
            {
                return item.IsTag("FISH_FERTILIZED_TAG") || item.IsTag(DredgeFishingMod.RoeFertilizedTag);
            }
            catch { return false; }
        }

        /// <summary>未受精鱼卵：可作为肉食/杂食掠食鱼的低优先级食物，也可与同种雄鱼同缸过夜被受精。</summary>
        public static bool IsUnfertilizedRoe(GameItem item)
        {
            return IsRoe(item) && !IsFertilizedRoe(item);
        }

        // ---------- 科技鱼箱掠食优先级（TryPredation 替代） ----------

        // 到 TryPredation 被调用时，原版 TryFeed 已经依次试过：
        //   ① 喂食器（肉食鱼只取肉料 / 杂食鱼取颗粒+肉料） → ② 尸体 → ③ 箱内肉类食物
        // 仍未吃饱（hunger < 75% maxHunger）才会走到这里。因此这里只需要实现：
        //   ④ 未受精鱼卵 → ⑤ 草食性鱼（体重 ≤ 捕食者 20%）
        // 只对科技鱼箱（TankGridTag）生效，原版循环水养殖机保持原版行为。
        public static bool PredationPriorityPrefix(GameItem predator, FishSpecies species, GameGridInventory tankGrid)
        {
            if (tankGrid == null || !tankGrid.IsTag(FishingTools.TankGridTag)) return true; // 原版机器走原版
            if (predator == null || species == null || species.diet == FishDiet.Herbivore) return true;
            if (tankGrid.childItems == null) return false;
            if (AquacultureHelper.GetHunger(predator) >= species.maxHunger * 0.75f) return false;

            // ④ 未受精鱼卵：优先于草食鱼；受精卵受保护，不在此列。
            GameItem roe = null;
            for (int i = 0; i < tankGrid.childItems.Count; i++)
            {
                GameItem c = tankGrid.childItems[i];
                if (IsUnfertilizedRoe(c) && AquacultureHelper.CanPreyOn(predator, c))
                {
                    roe = c;
                    break;
                }
            }
            if (roe != null)
            {
                EatPrey(predator, species, roe, meatShare: 0f);
                return false;
            }

            // ⑤ 没有可吃的鱼卵、肉、尸体 → 才可能攻击草食性鱼。
            GameItem herbivore = null;
            int bestWeight = int.MaxValue;
            for (int i = 0; i < tankGrid.childItems.Count; i++)
            {
                GameItem c = tankGrid.childItems[i];
                if (c == null || !AquacultureHelper.IsFish(c) || AquacultureHelper.IsDead(c)) continue;
                FishSpecies preySpecies = AquacultureHelper.GetSpecies(c);
                if (preySpecies == null || preySpecies.diet != FishDiet.Herbivore) continue;
                if (!AquacultureHelper.CanPreyOn(predator, c)) continue;
                int w = AquacultureHelper.GetWeightGrams(c);
                if (w < bestWeight)
                {
                    bestWeight = w;
                    herbivore = c;
                }
            }
            if (herbivore != null)
            {
                EatPrey(predator, species, herbivore, meatShare: 1f);
            }
            return false;
        }

        private static void EatPrey(GameItem predator, FishSpecies species, GameItem prey, float meatShare)
        {
            try
            {
                int preyKcal = AquacultureHelper.GetPreyKcal(prey);
                try { prey.Destroy(); } catch { }
                AddHungerManual(predator, species, preyKcal, species.maxHunger, meatShare);
            }
            catch (Exception e)
            {
                Debug.LogWarning("[DredgeFishing] tech tank eat prey: " + e.Message);
            }
        }

        // 与 AquacultureHelper.AddHunger 同逻辑（原方法 private，这里直接写标签，避免反射）。
        private static void AddHungerManual(GameItem stock, FishSpecies species, float kcal, float cap, float meatShare)
        {
            if (stock == null || species == null) return;
            float hunger = AquacultureHelper.GetHunger(stock);
            float next = Mathf.Min(cap, hunger + kcal);
            float absorbed = Mathf.Max(0f, next - hunger);
            stock.ModifyTag("FISH_HUNGER_TAG", state => { state.Enable().SetFloat(next); });
            if (absorbed <= 0f) return;
            stock.ModifyTag("FISH_KCAL_EATEN_TAG", state => { state.Enable().SetFloat(state.GetFloat() + absorbed); });
            stock.ModifyTag("FISH_RECENT_KCAL_TAG", state => { state.Enable().SetFloat(state.GetFloat() + absorbed); });
            if (meatShare > 0f)
            {
                float meat = absorbed * Mathf.Clamp01(meatShare);
                stock.ModifyTag("FISH_RECENT_MEAT_TAG", state => { state.Enable().SetFloat(state.GetFloat() + meat); });
            }
        }

        // ---------- 未受精鱼卵：喂食阶段之后再由同种雄鱼受精 ----------

        /// <summary>
        /// 过夜 TickTank 的 AgeOne/喂食结束后调用：仍留在缸里的本模组未受精鱼卵，
        /// 若同缸有同种喂饱成体雄鱼 → 受精（抬升孵化畸变概率 ×1.5）。
        /// 这样“可能被受精”与“可能被肉食鱼吃掉”可以同时成立：
        /// 肉/尸体不够吃时，肉食鱼在喂食阶段的 TryPredation 里先吃掉一部分未受精卵，剩下的过夜后被受精。
        /// 对科技鱼箱与原版循环水养殖机都生效，保证旧行为（原版机器里同种雄鱼使鱼卵受精）不回退。
        /// </summary>
        public static void FertilizeSurvivingRoeAfterFeeding(GameGridInventory tankGrid)
        {
            if (tankGrid == null || tankGrid.childItems == null) return;
            List<GameItem> snapshot = new List<GameItem>(tankGrid.childItems);
            for (int i = 0; i < snapshot.Count; i++)
            {
                GameItem roe = snapshot[i];
                if (roe == null || !roe.IsTag("DREDGE_ROE_TAG") || !IsUnfertilizedRoe(roe)) continue;
                if (!tankGrid.childItems.Contains(roe)) continue;
                RoeInfo info = DredgeFishingMod.FindRoeInfo(roe.identifier);
                if (info == null || info.IsFry) continue;
                FishSpecies species = AquacultureHelper.GetSpecies(roe);
                if (species == null) continue;
                if (!HasFedAdultMale(tankGrid, species)) continue;
                try { DredgeFishingMod.ApplyRoeVariant(roe, info, true); } catch { }
            }
        }

        // ---------- 繁殖（只在科技鱼箱内启用“必须雌雄同种都在场”） ----------

        private static bool IsFedAdult(GameItem stock, FishSpecies species)
        {
            if (stock == null || !AquacultureHelper.IsFish(stock) || AquacultureHelper.IsDead(stock)) return false;
            if (AquacultureHelper.GetSpecies(stock) != species) return false;
            if (AquacultureHelper.GetStage(stock) < FishStage.Adult) return false;
            return AquacultureHelper.GetHunger(stock) >= species.maxHunger * species.breedHungerRatio;
        }

        private static string SexOf(GameItem stock)
        {
            try { return stock.GetTagReadonly("FISH_SEX_TAG").GetString(); }
            catch { return ""; }
        }

        /// <summary>箱内是否存在喂饱的同种成年雄鱼（也用于未受精鱼卵进入鱼箱后的受精判定）。</summary>
        public static bool HasFedAdultMale(GameGridInventory tankGrid, FishSpecies species)
        {
            if (tankGrid == null || species == null || tankGrid.childItems == null) return false;
            foreach (GameItem s in tankGrid.childItems)
            {
                if (IsFedAdult(s, species) && SexOf(s) == "MALE") return true;
            }
            return false;
        }

        /// <summary>
        /// 科技鱼箱专属繁殖：仅当同种同时存在喂饱的成年雄鱼与雌鱼时，雌鱼才按原版
        /// breedChancePercent 产卵/产苗。原版 TryBreed 不检查雄鱼是否存在（依赖未受精卵在无雄鱼时
        /// 不孵化）；本 Mod 的未受精卵 2 晚也会孵化，所以这里必须显式要求雌雄同缸，避免单条雌鱼凭空生鱼。
        /// </summary>
        public static void TryBreedForTank(GameGridInventory tankGrid)
        {
            if (tankGrid == null || tankGrid.childItems == null) return;
            List<FishSpecies> speciesList = new List<FishSpecies>(FishSpecies.All.Values);
            foreach (FishSpecies species in speciesList)
            {
                if (species == null || !species.CanBreed || string.IsNullOrEmpty(species.roeIdentifier)) continue;
                List<GameItem> females = new List<GameItem>();
                bool hasMale = false;
                foreach (GameItem s in tankGrid.childItems.ToList())
                {
                    if (!IsFedAdult(s, species)) continue;
                    string sex = SexOf(s);
                    if (sex == "MALE") hasMale = true;
                    else if (sex == "FEMALE") females.Add(s);
                }
                if (!hasMale || females.Count == 0) continue;
                foreach (GameItem female in females)
                {
                    if (female == null || !tankGrid.childItems.Contains(female)) continue;
                    if (!RNG.Roll(species.breedChancePercent)) continue;
                    GameItem spawn = ItemSpawner.Spawn(species.roeIdentifier);
                    if (spawn != null)
                    {
                        try { GraphUtils.TryAcceptAllOrDestroy(tankGrid, spawn, "tech tank breeding"); } catch { }
                    }
                }
            }
        }
    }

    // 科技鱼箱没有水体槽：isPowered=true 且 waterTank=null 时跳过原版水质/缺氧判定。
    // 只对“活物全部位于本 Mod 鱼箱格”的情况生效，不影响原版循环水养殖机（没装水的原版机器仍按原版判定）。
    [HarmonyPatch(typeof(AquacultureHelper), "ApplyWaterChecks")]
    internal static class TechTankNoWaterChecksPatch
    {
        private static bool Prefix(List<GameItem> live, GameItem waterTank)
        {
            try
            {
                if (waterTank != null) return true;
                if (live == null || live.Count == 0) return true;
                for (int i = 0; i < live.Count; i++)
                {
                    GameItem it = live[i];
                    if (it == null) continue;
                    GameInventory inv = it.parentInventory;
                    if (inv == null || !inv.IsTag(FishingTools.TankGridTag)) return true;
                }
                return false;
            }
            catch
            {
                return true;
            }
        }
    }

    // 科技鱼箱内使用更严格的繁殖判定（同种雌雄成鱼都在场且喂饱才繁殖），替代原版 TryBreed。
    [HarmonyPatch(typeof(AquacultureHelper), "TryBreed")]
    internal static class TechTankBreedPatch
    {
        private static bool Prefix(GameGridInventory tankGrid)
        {
            try
            {
                if (tankGrid == null || !tankGrid.IsTag(FishingTools.TankGridTag)) return true;
                TechTankAquaculture.TryBreedForTank(tankGrid);
                return false;
            }
            catch (Exception e)
            {
                Debug.LogWarning("[DredgeFishing] tech tank breed patch: " + e.Message);
                return false;
            }
        }
    }

    // v3.11.50：科技鱼箱肉食/杂食掠食鱼优先级（鱼卵 → 草食鱼）；肉与尸体已由原版 TryFeed 在 TryPredation 之前处理。
    [HarmonyPatch(typeof(AquacultureHelper), "TryPredation")]
    internal static class TechTankPredationPriorityPatch
    {
        private static bool Prefix(GameItem predator, FishSpecies species, GameGridInventory tankGrid)
        {
            try
            {
                return TechTankAquaculture.PredationPriorityPrefix(predator, species, tankGrid);
            }
            catch (Exception e)
            {
                Debug.LogWarning("[DredgeFishing] tech tank predation patch: " + e.Message);
                return true;
            }
        }
    }

    // v3.11.50：所有水箱过夜 TickTank 结束后，让存活的本模组未受精鱼卵按同种喂饱雄鱼受精。
    // 放到喂食之后，才能实现“先可能被肉食鱼吃，幸存下来的再被受精”。
    [HarmonyPatch(typeof(AquacultureHelper), "TickTank")]
    internal static class TechTankPostTickFertilizePatch
    {
        private static void Postfix(GameGridInventory tankGrid)
        {
            try
            {
                TechTankAquaculture.FertilizeSurvivingRoeAfterFeeding(tankGrid);
            }
            catch (Exception e)
            {
                Debug.LogWarning("[DredgeFishing] post tick roe fertilize: " + e.Message);
            }
        }
    }

    // v3.11.50：未受精鱼卵在喂食机里按“肉料”分类，肉食鱼才能从喂食器里吃到它；
    // 受精鱼卵不算肉，不会进肉料桶。
    [HarmonyPatch(typeof(FoodItemHelper), nameof(FoodItemHelper.IsMeatFood))]
    internal static class UnfertilizedRoeMeatPatch
    {
        private static void Postfix(GameItem item, ref bool __result)
        {
            if (__result) return;
            try
            {
                if (TechTankAquaculture.IsUnfertilizedRoe(item)) __result = true;
            }
            catch { }
        }
    }
}