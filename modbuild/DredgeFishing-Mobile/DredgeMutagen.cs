using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace DredgeFishing
{
    /// <summary>
    /// v3.22.0 畸变药剂 / 畸变萃取机 / 鳗鱼受精卵（特殊商人渠道）与「药剂卵强制孵化」的全部逻辑。
    /// 药剂（v3.43.0 起）：像原版工具一样先右键「使用 / 装备」再点击受精鱼卵或带畸变分支的成鱼；
    /// 对鱼卵使用则畸变等级 +1（最高 3 级），孵化后 100% 变成对应畸变体；对成鱼使用则直接推进到下一畸变形态。
    /// 每瓶 3 次使用次数（装备状态下可连续点击多个目标，点击自己则饮用 −25 理智）。
    /// 萃取机：放入一条畸变鱼，过一晚提取 1 瓶新的畸变药剂。
    /// </summary>
    public static class DredgeMutagen
    {
        public const string MutagenId = "dredge_mutagen";
        public const string ExtractorId = "dredge_mutagen_extractor";
        public const int ExtractorPrice = 500;
        public const string EelRoeId = "dredge_eel_roe";

        public const string MutagenUsesTag = "DREDGE_MUTAGEN_USES_TAG";
        public const string MutagenLevelTag = "DREDGE_MUTAGEN_LEVEL_TAG";
        public const string MutagenFryTag = "DREDGE_MUTAGEN_FRY_TAG";
        public const string ExtractorStateTag = "DREDGE_EXTRACTOR_TAG"; // 旧版（≤3.27.1）单条萃取状态，仅用于升级迁移
        public const string ExtractorInputTag = "DREDGE_EXTRACTOR_INPUT_TAG";
        public const string ExtractorOutputTag = "DREDGE_EXTRACTOR_OUTPUT_TAG";
        public const string EelRoeTag = "DREDGE_EEL_ROE_TAG";

        public const string ExtractorInputRole = "extractorInput";
        public const string ExtractorOutputRole = "extractorOutput";
        public const string ExtractorStatusRole = "extractorStatus";
        public const int ExtractorGridW = 6;
        public const int ExtractorGridH = 4;
        public const int ExtractorMaxMutagen = (ExtractorGridW * ExtractorGridH) / 2; // 1×2 药剂竖着摆，6×4 最多 12 瓶

        public const int MutagenDefaultUses = 3;
        public const int MaxMutLevel = 3;
        public const int EelRoeHatchDays = 2;
        public const int ExtractDays = 1;

        public static readonly string[] TilapiaMutIds = { "dredge_tilapia_mut_1", "dredge_tilapia_mut_2", "dredge_tilapia_mut_3" };
        public static readonly string[] EelMutIds = { "dredge_eel_mut_1", "dredge_eel_mut_2", "dredge_eel_mut_3" };

        private static int _uiSorting = 28650;

        // ------------------------------------------------------------------ 注册

        public static void Register(ModItemDirectory dir)
        {
            if (dir == null) return;
            if (!dir.Has(MutagenId)) dir.Add(MutagenId, () => CreateMutagen());
            if (!dir.Has(ExtractorId)) dir.Add(ExtractorId, () => CreateExtractor());
            // 特殊商人货架 / 宝箱池子里默认给的是「已受精」的鳗鱼卵（可直接孵出畸变体）。
            if (!dir.Has(EelRoeId)) dir.Add(EelRoeId, () => CreateEelRoe(true));
        }

        // ------------------------------------------------------------------ 物品创建

        public static GameItem CreateMutagen()
        {
            try
            {
                DredgeFishingMod.EnsureSpritePPU();
                GameItemElement item = new GameItemElement(MutagenId, "Items/itematlas", "unknown");
                item.SetName(Loc.T("item.dredge_mutagen.name"));
                item.SetSpriteAndShapeFromMod(DredgeFishingMod.ModId, MutagenId);
                // v3.25.0：竖瓶造型，占 1 格宽 × 2 格高（贴图 64×128 @ 64px/格）
                GridShapeBuilder shape = new GridShapeBuilder(1, 2);
                shape.SetData("11", 1);
                item.SetShape(shape);
                try { item.ValidatePartialSprite(); } catch { }
                try { item.background.image.alphaHitTestMinimumThreshold = 0f; } catch { }

                item.unitValue = 420L;
                item.EnableTag("IS_OWNED_TAG");
                item.EnableTag("IMPORTANT_TAG");
                EnsureMutagenContraband(item);
                item.ModifyTag(MutagenUsesTag, s => { s.Enable().SetInt(MutagenDefaultUses); });
                RefreshMutagenText(item);
                try { ModHelper.SetSource(item, DredgeFishingMod.ModId, Loc.T("mod.name")); } catch { }
                AttachBehavior(item);
                return item;
            }
            catch (Exception e)
            {
                Debug.LogWarning("[DredgeFishing] create mutagen failed: " + e);
                return null;
            }
        }

        public static GameItem CreateExtractor()
        {
            try
            {
                DredgeFishingMod.EnsureSpritePPU();
                GameItemElement item = new GameItemElement(ExtractorId, "Items/itematlas", "unknown");
                item.SetName(Loc.T("item.dredge_mutagen_extractor.name"));
                item.SetSpriteAndShapeFromMod(DredgeFishingMod.ModId, ExtractorId);
                GridShapeBuilder shape = new GridShapeBuilder(3, 3);
                shape.SetData("111111111", 3);
                item.SetShape(shape);
                try { item.ValidatePartialSprite(); } catch { }
                try { item.background.image.alphaHitTestMinimumThreshold = 0f; } catch { }

                item.unitValue = ExtractorPrice;
                item.EnableTag("IS_OWNED_TAG");
                item.EnableTag("IMPORTANT_TAG");
                item.EnableTag("CONTAINER_TAG");
                RefreshExtractorText(item);
                try { ModHelper.SetSource(item, DredgeFishingMod.ModId, Loc.T("mod.name")); } catch { }

                // v3.28.0：改成原版机器窗口（左 6×4 投入格 + 右 6×4 产出格 + 状态面板）。
                try { ApplyExtractorState(item); } catch (Exception ex) { Debug.LogWarning("[DredgeFishing] extractor window init failed: " + ex.Message); }
                try
                {
                    item.onLoaded = (Action<GameItem>)Delegate.Combine(item.onLoaded, (Action<GameItem>)(loaded =>
                    {
                        try { ApplyExtractorState(loaded); } catch (Exception ex) { Debug.LogWarning("[DredgeFishing] extractor onLoaded failed: " + ex.Message); }
                    }));
                }
                catch { }
                AttachBehavior(item);
                return item;
            }
            catch (Exception e)
            {
                Debug.LogWarning("[DredgeFishing] create extractor failed: " + e);
                return null;
            }
        }

        public static GameItem CreateEelRoe(bool fertilized)
        {
            try
            {
                DredgeFishingMod.EnsureSpritePPU();
                GameItemElement item = new GameItemElement(EelRoeId, "Items/itematlas", "unknown");
                item.SetName(Loc.T(fertilized ? "item.dredge_eel_roe.fert.name" : "item.dredge_eel_roe.name"));
                item.SetSpriteAndShapeFromMod(DredgeFishingMod.ModId, EelRoeId);
                GridShapeBuilder shape = new GridShapeBuilder(1, 1);
                shape.SetData("1", 1);
                item.SetShape(shape);
                try { item.ValidatePartialSprite(); } catch { }
                try { item.background.image.alphaHitTestMinimumThreshold = 0f; } catch { }

                item.unitValue = 180L;
                item.EnableTag(EelRoeTag);
                item.EnableTag("IS_OWNED_TAG");
                item.EnableTag("IMPORTANT_TAG");

                item.SetGameItemType("FOOD");
                try { FoodItemHelper.InitFoodItem(item, 60, false); } catch { }

                FishSpecies sp = null;
                try { FishSpecies.All.TryGetValue("FISH_EEL", out sp); } catch { sp = null; }
                if (sp != null)
                {
                    try { AquacultureHelper.InitRoeItem(item, sp); } catch { }
                    try { item.ModifyTag("FISH_GROUP_COUNT_TAG", s => { s.Enable().SetInt(1); }); } catch { }
                    if (fertilized) { try { AquacultureHelper.SetFertilized(item); } catch { } }
                }
                try { AudioHelper.InitProduce(item); } catch { }

                ApplyEelRoeText(item, fertilized);
                item.canActivateSlotItemFunc = null;
                item.mayActivateSlotItemFunc = null;
                item.onActivateSlotItemFunc = null;
                item.onLoaded = (Action<GameItem>)Delegate.Combine(item.onLoaded, (Action<GameItem>)(loaded =>
                {
                    try { AudioHelper.InitProduce(loaded); } catch { }
                    try { ApplyEelRoeText(loaded, loaded.IsTag("FISH_FERTILIZED_TAG")); } catch { }
                }));
                return item;
            }
            catch (Exception e)
            {
                Debug.LogWarning("[DredgeFishing] create eel roe failed: " + e);
                return null;
            }
        }

        private static void ApplyEelRoeText(GameItem item, bool fertilized)
        {
            if (item == null) return;
            try { item.SetName(Loc.T(fertilized ? "item.dredge_eel_roe.fert.name" : "item.dredge_eel_roe.name")); }
            catch { try { item.name = Loc.T(fertilized ? "item.dredge_eel_roe.fert.name" : "item.dredge_eel_roe.name"); } catch { } }
            try { item.shortDescription = Loc.T(fertilized ? "item.dredge_eel_roe.fert.desc" : "item.dredge_eel_roe.desc"); } catch { }
            try { item.flavorText = ""; } catch { }
        }

        /// <summary>注册与读档后重新挂上双击回调。</summary>
        public static void AttachBehavior(GameItem item)
        {
            if (item == null) return;
            string id = item.identifier;
            if (id == MutagenId)
            {
                try { item.activateDefault = false; } catch { }
                try { item.EnableTag("IS_OWNED_TAG"); } catch { }
                EnsureMutagenContraband(item);
                // v3.43.0：不再双击弹选卵窗口；改为原版工具式「先使用 / 装备，再点击目标」。
                item.maySelectSlotItemFunc = (GameItem s, GameInventory inv, SlotMarker slot) => UsesOf(s) > 0;
                item.canSelectSlotItemFunc = (GameItem s, GameInventory inv, SlotMarker slot) => UsesOf(s) > 0;
                item.mayThisTargetItemFunc = (GameItem s, GameItem t) => CanMutagenizeTarget(s, t);
                item.canThisTargetItemFunc = (GameItem s, GameItem t) => CanMutagenizeTarget(s, t);
                item.onThisTargetItemFunc = (GameItem s, GameItem t) =>
                {
                    try { ApplyMutagenToTarget(s, t); }
                    catch (Exception e) { Debug.LogWarning("[DredgeFishing] apply mutagen to target failed: " + e.Message); }
                };
                // 只有右键「装备」后才允许点击自己饮用；平时的双击仅进入工具选择状态（不再弹窗）。
                item.mayActivateSlotItemFunc = (GameItem s, GameInventory inv, SlotMarker slot) => IsMutagenEquipped(s);
                item.canActivateSlotItemFunc = (GameItem s, GameInventory inv, SlotMarker slot) => IsMutagenEquipped(s);
                item.onActivateSlotItemFunc = (GameItem s, GameInventory inv, SlotMarker slot) =>
                {
                    try
                    {
                        if (IsMutagenEquipped(s)) SanitySystem.DrinkMutagen(s);
                    }
                    catch (Exception e) { Debug.LogWarning("[DredgeFishing] drink mutagen failed: " + e.Message); }
                };
                item.onLoaded = (Action<GameItem>)Delegate.Combine(item.onLoaded, (Action<GameItem>)(loaded =>
                {
                    try { EnsureMutagenContraband(loaded); } catch { }
                    try { RefreshMutagenText(loaded); } catch { }
                }));
            }
            else if (id == ExtractorId)
            {
                // v3.28.0：原版机器窗口由 contentWindow 提供，双击由 ItemMouseDoubleClickHandler 直接打开。
                // 不再设置 onActivateSlotItemFunc，避免和原版双击逻辑抢占。
                try { item.activateDefault = false; } catch { }
                try { item.EnableTag("IS_OWNED_TAG"); } catch { }
                try { item.EnableTag("CONTAINER_TAG"); } catch { }
                try { item.mayActivateSlotItemFunc = null; } catch { }
                try { item.canActivateSlotItemFunc = null; } catch { }
                try { item.onActivateSlotItemFunc = null; } catch { }
                try { ApplyExtractorState(item); } catch (Exception ex) { Debug.LogWarning("[DredgeFishing] extractor rebind failed: " + ex.Message); }
            }
        }

        /// <summary>读档/克隆后重新挂接背包里的畸变药剂与畸变萃取机（原 DisplayTanks.RebindAll 的职责）。</summary>
        public static void RebindOwned()
        {
            try
            {
                EmporiumEntry emp = EmporiumEntry.Instance;
                if (emp == null) return;
                List<GameItem> all = emp.GetAllOwnedItems();
                if (all == null) return;
                for (int i = 0; i < all.Count; i++)
                {
                    GameItem it = all[i];
                    if (it == null) continue;
                    if (it.identifier == MutagenId || it.identifier == ExtractorId)
                        AttachBehavior(it);
                }
            }
            catch { }
        }

        // ------------------------------------------------------------------ 药剂使用次数 / 卵的畸变等级

        public static int UsesOf(GameItem mutagen)
        {
            if (mutagen == null) return 0;
            try
            {
                if (mutagen.IsTag(MutagenUsesTag))
                    return Mathf.Clamp(mutagen.GetTagReadonly(MutagenUsesTag).GetInt(), 0, MutagenDefaultUses);
            }
            catch { }
            return MutagenDefaultUses;
        }

        public static int MutagenLevelOf(GameItem item)
        {
            if (item == null) return 0;
            try
            {
                if (item.IsTag(MutagenLevelTag))
                    return Mathf.Clamp(item.GetTagReadonly(MutagenLevelTag).GetInt(), 0, MaxMutLevel);
            }
            catch { }
            return 0;
        }

        /// <summary>v3.38.2：畸变药剂改为原版「违禁品」（与畸变鱼肉同为中级），包内会被治安部稽查搜出没收。</summary>
        public static void EnsureMutagenContraband(GameItem item)
        {
            if (item == null) return;
            try
            {
                if (item.identifier != MutagenId) return;
                if (!ContrabandHelper.IsContraband(item))
                    ContrabandHelper.InitContrabandItem(item, 2);
            }
            catch (Exception e) { Debug.LogWarning("[DredgeFishing] mutagen contraband tag failed: " + e.Message); }
        }

        public static void RefreshMutagenText(GameItem item)
        {
            if (item == null) return;
            int uses = UsesOf(item);
            try { item.shortDescription = Loc.T("item.dredge_mutagen.desc", uses); } catch { }
            try { item.flavorText = Loc.T("item.dredge_mutagen.flavor"); } catch { }
        }

        // ------------------------------------------------------------------ 目标判定 & 下药

        private static bool IsFertilizedRoe(GameItem it)
        {
            if (it == null) return false;
            try
            {
                if (!it.IsTag("FISH_ROE_TAG")) return false;
                return it.IsTag("FISH_FERTILIZED_TAG") || it.IsTag(DredgeFishingMod.RoeFertilizedTag);
            }
            catch { return false; }
        }

        /// <summary>该受精卵能否被药剂畸变：罗非鱼卵 / 鳗鱼卵 / 本模组卵生鱼卵（排除胎生幼体与已满 3 级的卵）。</summary>
        public static bool CanMutagenize(GameItem roe)
        {
            if (!IsFertilizedRoe(roe)) return false;
            if (MutagenLevelOf(roe) >= MaxMutLevel) return false;
            string id = roe.identifier ?? "";
            if (id == "tilapia_roe") return true;
            if (id == EelRoeId) return true;
            try
            {
                if (roe.IsTag("DREDGE_ROE_TAG"))
                {
                    RoeInfo info = DredgeFishingMod.FindRoeInfo(id);
                    if (info != null && !info.IsFry) return true;
                }
            }
            catch { }
            return false;
        }

        /// <summary>鱼是否位于科技鱼箱或原版循环水养殖机的内格里（这些鱼不能被药剂下药）。</summary>
        private static bool InTankGrid(GameItem it)
        {
            if (it == null) return false;
            try
            {
                GameInventory inv = it.parentInventory;
                int guard = 0;
                while (inv != null && guard++ < 8)
                {
                    try
                    {
                        if (inv.IsTag(FishingTools.TankGridTag)) return true;
                        if (inv.IsTag("RAS_TANK_GRID_TAG")) return true;
                    }
                    catch { }
                    GameItem parentItem = null;
                    try { parentItem = inv.GetParentItem(); } catch { parentItem = null; }
                    if (parentItem == null) break;
                    inv = parentItem.parentInventory;
                }
            }
            catch { }
            return false;
        }

        /// <summary>背包里可被下药的受精卵（可选列表已移除，保留此方法给调试 / 后续批量逻辑用）。</summary>
        public static List<GameItem> CollectMutagenizableRoes()
        {
            List<GameItem> result = new List<GameItem>();
            try
            {
                EmporiumEntry emp = EmporiumEntry.Instance;
                if (emp == null) return result;
                List<GameItem> all = emp.GetAllOwnedItems();
                if (all == null) return result;
                for (int i = 0; i < all.Count; i++)
                {
                    GameItem it = all[i];
                    if (it == null) continue;
                    if (!CanMutagenize(it)) continue;
                    if (InTankGrid(it)) continue;
                    result.Add(it);
                }
            }
            catch { }
            return result;
        }

        /// <summary>药剂是否正处于右键「装备」状态（只有装备状态点击自己才会饮用，不影响双击进入工具选择）。</summary>
        private static bool IsMutagenEquipped(GameItem mutagen)
        {
            if (mutagen == null) return false;
            try
            {
                ItemSelectHandler sel = ItemSelectHandler.current;
                return sel != null && sel.IsEquipped && ReferenceEquals(sel.GetEquippedItem(), mutagen);
            }
            catch { return false; }
        }

        /// <summary>
        /// v3.43.0：成鱼是否能被畸变药剂推进到下一个畸变形态。
        /// 覆盖本模组鱼的自然分支（_ab_1 → _ab_2 → _ab_3）与原版罗非鱼 / 鳗鱼的人工分支（_mut_1 → _mut_2 → _mut_3）。
        /// 排除鱼苗、死鱼、鱼缸 / 养殖水箱内的鱼、已到最终形态的鱼。
        /// </summary>
        public static bool CanMutagenizeFish(GameItem fish, out string targetId)
        {
            targetId = null;
            if (fish == null) return false;
            if (InTankGrid(fish)) return false;
            string id = fish.identifier ?? "";
            if (string.IsNullOrEmpty(id)) return false;
            if (id.EndsWith("_fry", StringComparison.Ordinal)) return false;
            try
            {
                if (fish.IsTag("DREDGE_FRY_TAG") || fish.IsTag("FISH_FRY_TAG")) return false;
            }
            catch { return false; }
            try
            {
                if (!TideRoomState.IsAquariumFish(fish)) return false;
            }
            catch { return false; }

            // 原版罗非鱼 / 鳗鱼的人工畸变链：普通鱼 → _mut_1 → _mut_2 → _mut_3
            string[] artChain = null;
            if (id == "tilapia" || id.StartsWith("dredge_tilapia_mut_", StringComparison.Ordinal)) artChain = TilapiaMutIds;
            else if (id == "eel" || id.StartsWith("dredge_eel_mut_", StringComparison.Ordinal)) artChain = EelMutIds;
            if (artChain != null)
            {
                int cur = Array.IndexOf(artChain, id);
                if (cur >= 0)
                {
                    if (cur + 1 >= artChain.Length) return false;
                    targetId = artChain[cur + 1];
                    return true;
                }
                if (id == "tilapia" || id == "eel")
                {
                    targetId = artChain[0];
                    return true;
                }
                return false;
            }

            // 本模组鱼的自然畸变分支：基础鱼 → _ab_1 → _ab_2 → _ab_3
            if (id.IndexOf("_ab_", StringComparison.Ordinal) >= 0)
            {
                int mark = id.LastIndexOf("_ab_", StringComparison.Ordinal);
                if (mark <= 0 || mark + 4 >= id.Length) return false;
                string baseId = id.Substring(0, mark);
                int n;
                if (!int.TryParse(id.Substring(mark + 4), out n)) return false;
                List<string> branch = DredgeFishingMod.AberrationIdsOf(baseId);
                if (branch == null || branch.Count == 0) return false;
                int idx = branch.IndexOf(id);
                if (idx < 0) idx = n - 1;
                if (idx + 1 >= branch.Count) return false;
                targetId = branch[idx + 1];
                return true;
            }

            List<string> natural = DredgeFishingMod.AberrationIdsOf(id);
            if (natural != null && natural.Count > 0)
            {
                targetId = natural[0];
                return true;
            }
            return false;
        }

        /// <summary>鼠标已选中药剂时，某个目标是否可下药（受精鱼卵 / 可畸变成鱼）。</summary>
        public static bool CanMutagenizeTarget(GameItem mutagen, GameItem target)
        {
            if (mutagen == null || target == null || ReferenceEquals(mutagen, target)) return false;
            if (UsesOf(mutagen) <= 0) return false;
            if (InTankGrid(target)) return false;
            if (IsFertilizedRoe(target)) return CanMutagenize(target);
            string _;
            return CanMutagenizeFish(target, out _);
        }

        /// <summary>原版工具式点击目标：受精鱼卵加 1 级畸变；成鱼直接推进到下一畸变形态。</summary>
        public static bool ApplyMutagenToTarget(GameItem mutagen, GameItem target)
        {
            if (mutagen == null || target == null || ReferenceEquals(mutagen, target)) return false;
            if (UsesOf(mutagen) <= 0)
            {
                Notify(Loc.T("mutagen.empty"));
                return false;
            }
            if (InTankGrid(target))
            {
                Notify(Loc.T("mutagen.fail.invalid"));
                return false;
            }
            if (IsFertilizedRoe(target)) return ApplyMutagen(mutagen, target);
            string targetId;
            if (CanMutagenizeFish(target, out targetId)) return ApplyMutagenToFish(mutagen, target, targetId);
            Notify(Loc.T("mutagen.fail.invalid"));
            return false;
        }

        /// <summary>对成鱼下药：消耗 1 次药剂，把原鱼原位替换成下一畸变形态。</summary>
        private static bool ApplyMutagenToFish(GameItem mutagen, GameItem fish, string targetId)
        {
            if (mutagen == null || fish == null) return false;
            int uses = UsesOf(mutagen);
            if (uses <= 0)
            {
                Notify(Loc.T("mutagen.empty"));
                return false;
            }
            GameItem mutant = SpawnFishItem(targetId);
            if (mutant == null)
            {
                Debug.LogWarning("[DredgeFishing] spawn mutant fish failed: " + targetId);
                Notify(Loc.T("mutagen.fail.invalid"));
                return false;
            }
            if (!TryReplaceOwnedItem(fish, mutant))
            {
                try { mutant.Destroy(); } catch { }
                Notify(Loc.T("mutagen.fail.nospace"));
                return false;
            }
            FishRecord rec = DredgeFishingMod.FindFishRecord(targetId);
            if (rec != null) DredgeFishingMod.FinalizeSpecialFish(mutant, rec);
            try { mutant.Validate(); } catch { }

            uses--;
            int lv = StageOfFishId(targetId);
            string fishName = SafeName(mutant);
            if (uses <= 0)
            {
                try { mutagen.Destroy(); } catch { }
                Notify(Loc.T("mutagen.applied.usedUp", fishName, lv));
            }
            else
            {
                try { mutagen.ModifyTag(MutagenUsesTag, s => { s.Enable().SetInt(uses); }); } catch { }
                RefreshMutagenText(mutagen);
                Notify(Loc.T("mutagen.applied", fishName, lv, uses));
            }
            try { AudioManager.Instance.Play2("click_vintage"); } catch { }
            return true;
        }

        private static GameItem SpawnFishItem(string id)
        {
            GameItem fish = null;
            try { fish = ItemSpawner.Spawn(id); } catch { fish = null; }
            if (fish == null)
            {
                try { fish = DirectoryMaster.Item(id, true); } catch { fish = null; }
            }
            return fish;
        }

        /// <summary>
        /// 把原物品从所在背包取出，放入替换物；空间不足时把原物品放回原位并返回 false。
        /// 自然畸变分支与原鱼占格相同；罗非 / 鳗鱼人工畸变会逐级变大，因此需要背包里留出额外空间。
        /// </summary>
        private static bool TryReplaceOwnedItem(GameItem oldItem, GameItem newItem)
        {
            if (oldItem == null || newItem == null) return false;
            GameInventory inv = oldItem.parentInventory;
            if (inv == null) return false;
            if (oldItem.unitCount != 1) return false;
            GridShape oldShape = null;
            try { oldShape = oldItem.modifiedShape; } catch { oldShape = null; }
            try
            {
                if (!inv.Expel(oldItem)) return false;
            }
            catch (Exception e)
            {
                Debug.LogWarning("[DredgeFishing] mutagen expel old fish failed: " + e.Message);
                return false;
            }
            bool placed = false;
            try
            {
                SlotMarker slot = inv is GameGridInventory grid
                    ? grid.TryFindOneValidInventorySlot(newItem, true)
                    : inv.TryFindOneValidInventorySlot(newItem);
                if (slot != null && slot.IsValid()) placed = slot.TryAcceptOnce(1) >= 1;
            }
            catch (Exception e)
            {
                Debug.LogWarning("[DredgeFishing] mutagen place mutant fish failed: " + e.Message);
                placed = false;
            }
            if (placed)
            {
                try { oldItem.Destroy(); } catch { }
                try { inv.Validate(); } catch { }
                return true;
            }
            try
            {
                if (oldShape != null) oldItem.modifiedShape = oldShape;
                if (!ReferenceEquals(oldItem.parentInventory, inv)) inv.UncheckedAccept(oldItem);
            }
            catch (Exception e)
            {
                Debug.LogWarning("[DredgeFishing] mutagen restore old fish failed: " + e.Message);
            }
            return false;
        }

        private static int StageOfFishId(string id)
        {
            if (string.IsNullOrEmpty(id)) return 0;
            int us = id.LastIndexOf('_');
            if (us < 0 || us + 1 >= id.Length) return 0;
            int n;
            if (int.TryParse(id.Substring(us + 1), out n)) return Mathf.Clamp(n, 0, MaxMutLevel);
            return 0;
        }

        /// <summary>对一枚卵下药：等级 +1，药剂次数 -1（用完销毁）。</summary>
        public static bool ApplyMutagen(GameItem mutagen, GameItem roe)
        {
            if (mutagen == null || roe == null) return false;
            if (InTankGrid(roe) || !CanMutagenize(roe))
            {
                Notify(Loc.T("mutagen.fail.invalid"));
                return false;
            }
            int uses = UsesOf(mutagen);
            if (uses <= 0)
            {
                Notify(Loc.T("mutagen.empty"));
                return false;
            }
            int lv = Mathf.Min(MaxMutLevel, MutagenLevelOf(roe) + 1);
            try { roe.ModifyTag(MutagenLevelTag, s => { s.Enable().SetInt(lv); }); }
            catch (Exception e)
            {
                Debug.LogWarning("[DredgeFishing] apply mutagen level failed: " + e.Message);
                return false;
            }
            uses--;
            string roeName = SafeName(roe);
            if (uses <= 0)
            {
                try { mutagen.Destroy(); } catch { }
                Notify(Loc.T("mutagen.applied.usedUp", roeName, lv));
            }
            else
            {
                try { mutagen.ModifyTag(MutagenUsesTag, s => { s.Enable().SetInt(uses); }); } catch { }
                RefreshMutagenText(mutagen);
                Notify(Loc.T("mutagen.applied", roeName, lv, uses));
            }
            try { AudioManager.Instance.Play2("click_vintage"); } catch { }
            return true;
        }

        private static string SafeName(GameItem it)
        {
            if (it == null) return "";
            try { return it.GetDisplayName(true) ?? it.identifier ?? ""; }
            catch { return it != null ? (it.identifier ?? "") : ""; }
        }

        private static void Notify(string msg)
        {
            if (string.IsNullOrEmpty(msg)) return;
            try { StoreUIManager.Instance.Notify(msg); } catch { }
        }

        // ------------------------------------------------------------------ 孵化：打过药的卵

        /// <summary>鳗鱼鱼卵每晚推进（由 DredgeRoeAgePatch 接管）：2 晚后孵化；有药剂等级 → 人工畸变鳗，否则普通鳗鱼。</summary>
        public static void AgeEelRoe(GameItem roe, GameGridInventory tankGrid)
        {
            if (roe == null || tankGrid == null) return;
            FishSpecies sp = null;
            try { sp = AquacultureHelper.GetSpecies(roe); } catch { sp = null; }

            if (!roe.IsTag("FISH_FERTILIZED_TAG"))
            {
                bool male = false;
                try { if (sp != null) male = TechTankAquaculture.HasFedAdultMale(tankGrid, sp); } catch { male = false; }
                bool hasMut = MutagenLevelOf(roe) > 0;
                if (!male && !hasMut) return; // 未受精且没有雄鱼/药剂：继续等
                try { AquacultureHelper.SetFertilized(roe); } catch { }
                ApplyEelRoeText(roe, true);
            }

            int age = 1;
            try { age = roe.GetTagReadonly("FISH_AGE_TAG").GetInt() + 1; } catch { age = 1; }
            try { roe.ModifyTag("FISH_AGE_TAG", s => { s.Enable().SetInt(age); }); } catch { }
            if (age < EelRoeHatchDays) return;

            int lv = MutagenLevelOf(roe);
            string targetId = lv > 0 ? EelMutIds[Mathf.Clamp(lv - 1, 0, EelMutIds.Length - 1)] : "eel";
            int count = 1;
            try { count = Mathf.Max(1, roe.GetTagReadonly("FISH_GROUP_COUNT_TAG").GetInt()); } catch { count = 1; }
            try { roe.Destroy(); } catch { }

            for (int i = 0; i < Mathf.Clamp(count, 1, 3); i++)
            {
                GameItem fish = null;
                try { fish = ItemSpawner.Spawn(targetId); } catch { fish = null; }
                if (fish == null)
                {
                    try { fish = DirectoryMaster.Item(targetId, true); } catch { fish = null; }
                }
                if (fish == null) continue;
                if (lv > 0)
                {
                    FishRecord rec = DredgeFishingMod.FindFishRecord(targetId);
                    if (rec != null) DredgeFishingMod.FinalizeSpecialFish(fish, rec);
                }
                try { GraphUtils.TryAcceptAllOrDestroy(tankGrid, fish, "dredge eel roe hatch"); }
                catch { try { fish.Destroy(); } catch { } }
            }
        }

        /// <summary>原版罗非鱼受精卵打过药剂：每晚 +1，满 1 晚后直接孵出对应的畸变罗非（1~3 级）。</summary>
        public static void AgeVanillaMutagenRoe(GameItem roe, GameGridInventory tankGrid)
        {
            if (roe == null || tankGrid == null) return;
            if (!IsFertilizedRoe(roe)) return;
            int age = 1;
            try { age = roe.GetTagReadonly("FISH_AGE_TAG").GetInt() + 1; } catch { age = 1; }
            try { roe.ModifyTag("FISH_AGE_TAG", s => { s.Enable().SetInt(age); }); } catch { }
            if (age < 1) return;

            int lv = Mathf.Clamp(MutagenLevelOf(roe), 1, MaxMutLevel);
            string targetId = TilapiaMutIds[lv - 1];
            int count = 1;
            try { count = Mathf.Max(1, roe.GetTagReadonly("FISH_GROUP_COUNT_TAG").GetInt()); } catch { count = 1; }
            try { roe.Destroy(); } catch { }

            for (int i = 0; i < Mathf.Clamp(count, 1, 3); i++)
            {
                GameItem fish = null;
                try { fish = ItemSpawner.Spawn(targetId); } catch { fish = null; }
                if (fish == null)
                {
                    try { fish = DirectoryMaster.Item(targetId, true); } catch { fish = null; }
                }
                if (fish == null) continue;
                FishRecord rec = DredgeFishingMod.FindFishRecord(targetId);
                if (rec != null) DredgeFishingMod.FinalizeSpecialFish(fish, rec);
                try { GraphUtils.TryAcceptAllOrDestroy(tankGrid, fish, "dredge mutagen tilapia hatch"); }
                catch { try { fish.Destroy(); } catch { } }
            }
        }

        /// <summary>
        /// 本模组卵生鱼：打过药剂的鱼卵孵出的鱼苗长大后 → 100% 替换为该鱼种的自然畸变体（按药剂等级选第 1/2/3 个畸变形态）。
        /// 返回 true 表示已替换（调用方不再走普通成鱼结算）。
        /// </summary>
        public static bool TryReplaceMutagenModAdult(GameItem adult, int level, GameGridInventory tankGrid)
        {
            if (adult == null) return false;
            string id = adult.identifier;
            FishRecord rec = DredgeFishingMod.FindFishRecord(id);
            if (rec == null || rec.Aberration) return false;
            RoeInfo info = DredgeFishingMod.FindRoeInfo(id + "_roe");
            if (info == null || info.AberrationIds == null || info.AberrationIds.Count == 0) return false;
            int idx = Mathf.Clamp(level - 1, 0, info.AberrationIds.Count - 1);
            string abId = info.AberrationIds[idx];
            FishRecord abRec = DredgeFishingMod.FindFishRecord(abId);
            if (abRec == null) return false;
            GameItem ab = null;
            try { ab = ItemSpawner.Spawn(abId); } catch { ab = null; }
            if (ab == null)
            {
                try { ab = DirectoryMaster.Item(abId, true); } catch { ab = null; }
            }
            if (ab == null) return false;
            try { adult.Destroy(); } catch { }
            DredgeFishingMod.FinalizeSpecialFish(ab, abRec);
            try { GraphUtils.TryAcceptAllOrDestroy(tankGrid, ab, "dredge mutagen fry ab"); }
            catch { try { ab.Destroy(); } catch { } }
            return true;
        }

        // ------------------------------------------------------------------ 畸变鱼判定 / 萃取机（原版机器窗口，v3.28.0）

        public static bool IsAberratedFish(GameItem it)
        {
            if (it == null) return false;
            try { if (!TideRoomState.IsAquariumFish(it)) return false; }
            catch { return false; }
            string id = it.identifier ?? "";
            FishRecord rec = DredgeFishingMod.FindFishRecord(id);
            if (rec != null && rec.Aberration) return true;
            if (id.IndexOf("_ab_", StringComparison.Ordinal) >= 0) return true;
            if (id.IndexOf("_mut_", StringComparison.Ordinal) >= 0) return true;
            try { if (DredgeFishingMod.GradeForItem(it) == 7) return true; } catch { }
            return false;
        }

        private static int CurrentDay()
        {
            try { if (StoreStation.Instance != null) return StoreStation.Instance.dayCounter; } catch { }
            return 0;
        }

        private static List<GameItem> ExtractorItems(GameGridInventory grid, bool onlyFish)
        {
            List<GameItem> result = new List<GameItem>();
            if (grid == null) return result;
            try
            {
                List<GameItem> all = onlyFish
                    ? GraphUtils.FindAllChildrenType<GameItem>(grid, (GameItem it) => it != null && IsAberratedFish(it))
                    : GraphUtils.FindAllChildrenType<GameItem>(grid);
                if (all != null) result.AddRange(all);
            }
            catch { }
            return result;
        }

        private static GameGridInventory FirstGridOfPanel(MachineryPanel panel)
        {
            if (panel == null) return null;
            try
            {
                PixelElement content = panel.content;
                while (content != null)
                {
                    GameGridInventory g = content as GameGridInventory;
                    if (g != null) return g;
                    MachineryIntake intake = content as MachineryIntake;
                    if (intake != null) content = intake.content;
                    else break;
                }
            }
            catch { }
            return null;
        }

        /// <summary>找到萃取机的投入格与产出格（按标签，兜底按面板 role / 6×4 尺寸顺序）。</summary>
        public static bool FindExtractorGrids(GameItem machine, out GameGridInventory input, out GameGridInventory output)
        {
            input = null; output = null;
            if (machine == null) return false;
            try
            {
                List<GameGridInventory> grids = GraphUtils.FindChildrenType<GameGridInventory>(machine);
                if (grids != null)
                {
                    for (int i = 0; i < grids.Count; i++)
                    {
                        GameGridInventory g = grids[i];
                        if (g == null) continue;
                        try
                        {
                            if (g.IsTag(ExtractorInputTag)) input = g;
                            else if (g.IsTag(ExtractorOutputTag)) output = g;
                        }
                        catch { }
                    }
                }
                if (input == null || output == null)
                {
                    PixelWindow win = machine.contentWindow;
                    MachineryPanelRow row = win != null ? win.childElement as MachineryPanelRow : null;
                    if (row != null)
                    {
                        for (int i = 0; i < row.Panels.Count; i++)
                        {
                            MachineryPanel p = row.Panels[i];
                            if (p == null) continue;
                            GameGridInventory g = FirstGridOfPanel(p);
                            if (g == null) continue;
                            if (p.role == ExtractorInputRole && input == null) input = g;
                            else if (p.role == ExtractorOutputRole && output == null) output = g;
                        }
                    }
                    if (grids != null && (input == null || output == null))
                    {
                        for (int i = 0; i < grids.Count; i++)
                        {
                            GameGridInventory g = grids[i];
                            if (g == null || g == input || g == output) continue;
                            int w = -1, h = -1;
                            try { if (g.inventoryShape != null) { w = g.inventoryShape.width; h = g.inventoryShape.height; } } catch { }
                            if (w == ExtractorGridW && h == ExtractorGridH)
                            {
                                if (input == null) input = g;
                                else if (output == null) output = g;
                            }
                        }
                    }
                }
                if (input != null) { try { input.EnableTag(ExtractorInputTag); } catch { } }
                if (output != null) { try { output.EnableTag(ExtractorOutputTag); } catch { } }
            }
            catch { }
            return input != null && output != null;
        }

        private static void EnsureExtractorWindow(GameItem machine)
        {
            if (machine == null) return;
            GameGridInventory input, output;
            if (machine.contentWindow != null && FindExtractorGrids(machine, out input, out output)) return;
            try
            {
                GameGridInventory inGrid = new GameGridInventory(ExtractorGridW, ExtractorGridH).SetMachineryStyle();
                inGrid.EnableTag(ExtractorInputTag);
                GameGridInventory outGrid = new GameGridInventory(ExtractorGridW, ExtractorGridH).SetMachineryStyle();
                outGrid.EnableTag(ExtractorOutputTag);

                MachineryPanel inputPanel = MachineHelper.Panel(Loc.T("extractor.panel.input"), inGrid, ExtractorInputRole);
                MachineryPanel outputPanel = MachineHelper.Panel(Loc.T("extractor.panel.output"), outGrid, ExtractorOutputRole);

                MachineryText statusMain = new MachineryText(Loc.T("extractor.panel.idle"), 6, uppercase: false);
                MachineryProgressBar statusBar = new MachineryProgressBar(0f, 96);
                MachineryText statusSub = new MachineryText(Loc.T("extractor.panel.tipIdle"), 6, uppercase: false);
                MachineryStack statusStack = MachineryStack.Vertical(statusMain, statusBar, statusSub);
                MachineryPanel statusPanel = MachineHelper.Panel(Loc.T("extractor.panel.status"), statusStack, ExtractorStatusRole);

                PixelWindow window = MachineHelper.CreateMachineryWindow(true, inputPanel, outputPanel, statusPanel);
                try { window.SetTitle(Loc.T("extractor.title")); } catch { }
                try
                {
                    window.openCallback = (Action)Delegate.Combine(window.openCallback, (Action)(() =>
                    {
                        try { RefreshExtractorStatus(machine); RefreshExtractorText(machine); } catch { }
                    }));
                }
                catch { }
                machine.SetContentWindow(window);
            }
            catch (Exception e)
            {
                Debug.LogWarning("[DredgeFishing] build extractor window failed: " + e.Message);
            }
        }

        /// <summary>工厂创建与每次读档后重新挂接：窗口、格子过滤、变更回调、过夜加工回调、旧档迁移。</summary>
        public static bool ApplyExtractorState(GameItem machine)
        {
            if (machine == null) return false;
            try
            {
                if (machine.identifier != ExtractorId) return false;
                machine.unitValue = ExtractorPrice;
                EnsureExtractorWindow(machine);
                GameGridInventory input, output;
                if (!FindExtractorGrids(machine, out input, out output)) return false;

                try { machine.EnableTag("IS_OWNED_TAG"); } catch { }
                try { machine.EnableTag("IMPORTANT_TAG"); } catch { }
                try { machine.EnableTag("CONTAINER_TAG"); } catch { }
                try { ContainerHelper.AddContainerTooltipTag(machine); } catch { }

                // 左格只允许放已拥有的畸变鱼；右格禁止玩家手动放入（只有机器过夜产出能写入）。
                input.mayInventoryAddItemFunc = (GameItem it, GameInventory inv) => it != null && GeneralHelper.IsItemOwned(it) && IsAberratedFish(it);
                output.mayInventoryAddItemFunc = (GameItem it, GameInventory inv) => false;

                Action<GameItem, GameInventory, SlotMarker> onChanged = (GameItem it, GameInventory inv, SlotMarker slot) =>
                {
                    try { RefreshExtractorStatus(machine); } catch { }
                    try { RefreshExtractorText(machine); } catch { }
                };
                input.onSlotAddItemEndFunc = onChanged;
                input.onSlotRemoveItemEndFunc = onChanged;
                output.onSlotAddItemEndFunc = onChanged;
                output.onSlotRemoveItemEndFunc = onChanged;

                // 原版机器就是在 onCycleEndSlotItemFunc 里做夜间加工（熔炉等同一入口）。
                machine.onCycleEndSlotItemFunc = (GameItem self, GameInventory inv, SlotMarker slot) =>
                {
                    try { ProcessExtractorNight(self != null ? self : machine); }
                    catch (Exception ex) { Debug.LogWarning("[DredgeFishing] extractor night cycle failed: " + ex.Message); }
                };

                MigrateLegacyExtractorState(machine, input, output);
                RefreshExtractorStatus(machine);
                RefreshExtractorText(machine);
                return true;
            }
            catch (Exception e)
            {
                Debug.LogWarning("[DredgeFishing] apply extractor state failed: " + e.Message);
                return false;
            }
        }

        /// <summary>过夜：投入格里消耗 1 条畸变鱼，在产出格生成 1 瓶畸变药剂（产出格满则鱼留着等下一晚）。</summary>
        public static bool ProcessExtractorNight(GameItem machine)
        {
            if (machine == null) return false;
            GameGridInventory input, output;
            if (!FindExtractorGrids(machine, out input, out output)) return false;
            List<GameItem> fishList = ExtractorItems(input, true);
            if (fishList.Count == 0)
            {
                RefreshExtractorStatus(machine);
                return false;
            }
            GameItem fish = fishList[0];
            GameItem mut = CreateMutagen();
            if (mut == null) return false;
            bool placed = false;
            try
            {
                output.mayInventoryAddItemFunc = (GameItem it, GameInventory inv) => it != null && GeneralHelper.IsItemOwned(it) && it.identifier == MutagenId;
                if (GraphUtils.CanAccept(output, mut))
                {
                    GraphUtils.TryAcceptAll(output, mut);
                    placed = mut.parentInventory != null;
                }
            }
            finally
            {
                try { output.mayInventoryAddItemFunc = (GameItem it, GameInventory inv) => false; } catch { }
            }
            if (!placed)
            {
                try { mut.Destroy(); } catch { }
                RefreshExtractorStatus(machine);
                return false;
            }
            try { fish.Destroy(); } catch { }
            RefreshExtractorStatus(machine);
            RefreshExtractorText(machine);
            try { AudioManager.Instance.Play2("click_vintage"); } catch { }
            return true;
        }

        // ---------- 旧版（≤3.27.1）ExtractorStateTag 迁移 ----------

        public static bool ReadExtractorState(GameItem machine, out string fishId, out string fishName, out int startDay)
        {
            fishId = null; fishName = null; startDay = 0;
            if (machine == null) return false;
            try
            {
                if (!machine.IsTag(ExtractorStateTag)) return false;
                string raw = machine.GetTagReadonly(ExtractorStateTag).GetString();
                if (string.IsNullOrEmpty(raw)) return false;
                string txt = System.Text.Encoding.UTF8.GetString(Convert.FromBase64String(raw));
                int a = txt.IndexOf('|');
                int b = a >= 0 ? txt.IndexOf('|', a + 1) : -1;
                if (a < 0 || b < 0) return false;
                fishId = txt.Substring(0, a);
                fishName = txt.Substring(a + 1, b - a - 1);
                int.TryParse(txt.Substring(b + 1), out startDay);
                return !string.IsNullOrEmpty(fishId);
            }
            catch { return false; }
        }

        private static void MigrateLegacyExtractorState(GameItem machine, GameGridInventory input, GameGridInventory output)
        {
            if (machine == null || input == null || output == null) return;
            string fishId, fishName; int startDay;
            if (!ReadExtractorState(machine, out fishId, out fishName, out startDay)) return;

            int elapsed = CurrentDay() - startDay;
            bool done = elapsed >= 1;
            try { machine.ModifyTag(ExtractorStateTag, s => { s.Enable().SetString(""); }); } catch { }

            if (done)
            {
                GameItem mut = CreateMutagen();
                if (mut == null) return;
                bool placed = false;
                try
                {
                    output.mayInventoryAddItemFunc = (GameItem it, GameInventory inv) => it != null && it.identifier == MutagenId;
                    if (GraphUtils.CanAccept(output, mut))
                    {
                        GraphUtils.TryAcceptAll(output, mut);
                        placed = mut.parentInventory != null;
                    }
                }
                finally
                {
                    try { output.mayInventoryAddItemFunc = (GameItem it, GameInventory inv) => false; } catch { }
                }
                if (!placed)
                {
                    try { GraphUtils.EmporiumTryAdd(mut); } catch { try { mut.Destroy(); } catch { } }
                }
                return;
            }

            GameItem fish = null;
            try { fish = ItemSpawner.Spawn(fishId); } catch { fish = null; }
            if (fish == null) { try { fish = DirectoryMaster.Item(fishId, true); } catch { fish = null; } }
            if (fish == null) return;
            try { fish.EnableTag("IS_OWNED_TAG"); } catch { }
            try
            {
                FishRecord rec = DredgeFishingMod.FindFishRecord(fishId);
                if (rec != null) DredgeFishingMod.FinalizeSpecialFish(fish, rec);
            }
            catch { }
            bool fishPlaced = false;
            try
            {
                input.mayInventoryAddItemFunc = (GameItem it, GameInventory inv) => it == fish;
                if (GraphUtils.CanAccept(input, fish))
                {
                    GraphUtils.TryAcceptAll(input, fish);
                    fishPlaced = fish.parentInventory != null;
                }
            }
            finally
            {
                try { input.mayInventoryAddItemFunc = (GameItem it, GameInventory inv) => it != null && GeneralHelper.IsItemOwned(it) && IsAberratedFish(it); } catch { }
            }
            if (!fishPlaced)
            {
                try { GraphUtils.EmporiumTryAdd(fish); } catch { try { fish.Destroy(); } catch { } }
            }
        }

        // ---------- 状态面板 / 说明刷新 ----------

        private static bool FindExtractorStatusWidgets(GameItem machine, out MachineryText main, out MachineryText sub, out MachineryProgressBar bar)
        {
            main = null; sub = null; bar = null;
            PixelWindow win = machine != null ? machine.contentWindow : null;
            MachineryPanelRow row = win != null ? win.childElement as MachineryPanelRow : null;
            if (row == null) return false;
            try
            {
                for (int i = 0; i < row.Panels.Count; i++)
                {
                    MachineryPanel p = row.Panels[i];
                    if (p == null || p.role != ExtractorStatusRole) continue;
                    MachineryStack stack = p.content as MachineryStack;
                    if (stack == null) continue;
                    for (int j = 0; j < stack.elements.Count; j++)
                    {
                        PixelElement el = stack.elements[j];
                        if (el is MachineryText)
                        {
                            if (main == null) main = (MachineryText)el;
                            else if (sub == null) sub = (MachineryText)el;
                        }
                        else if (el is MachineryProgressBar) bar = (MachineryProgressBar)el;
                    }
                    break;
                }
            }
            catch { }
            return main != null && sub != null && bar != null;
        }

        public static void RefreshExtractorStatus(GameItem machine)
        {
            if (machine == null) return;
            try
            {
                GameGridInventory input, output;
                FindExtractorGrids(machine, out input, out output);
                int fishCount = ExtractorItems(input, true).Count;
                List<GameItem> outItems = ExtractorItems(output, false);
                int mutCount = 0;
                for (int i = 0; i < outItems.Count; i++)
                    if (outItems[i] != null && outItems[i].identifier == MutagenId) mutCount++;

                MachineryText main, sub; MachineryProgressBar bar;
                if (!FindExtractorStatusWidgets(machine, out main, out sub, out bar)) return;

                bool full = outItems.Count >= ExtractorMaxMutagen;
                if (fishCount <= 0 && mutCount <= 0)
                {
                    main.SetText(Loc.T("extractor.panel.idle"));
                    main.SetColor(MachineryStyle.BODY_TEXT);
                    sub.SetText(Loc.T("extractor.panel.tipIdle"));
                    bar.SetValue(0f);
                    bar.SetColor(MachineryStyle.PROGRESS_FILL);
                }
                else if (fishCount > 0 && full)
                {
                    main.SetText(Loc.T("extractor.panel.full"));
                    main.SetColor(MachineryStyle.PROGRESS_FILL_DANGER);
                    sub.SetText(Loc.T("extractor.panel.counts", fishCount, mutCount));
                    bar.SetValue(1f);
                    bar.SetColor(MachineryStyle.PROGRESS_FILL_DANGER);
                }
                else if (fishCount > 0)
                {
                    main.SetText(Loc.T("extractor.panel.wait"));
                    main.SetColor(MachineryStyle.PROGRESS_FILL_WARNING);
                    sub.SetText(Loc.T("extractor.panel.counts", fishCount, mutCount));
                    bar.SetValue(0.5f);
                    bar.SetColor(MachineryStyle.PROGRESS_FILL_WARNING);
                }
                else
                {
                    main.SetText(Loc.T("extractor.panel.ready"));
                    main.SetColor(MachineryStyle.PROGRESS_FILL);
                    sub.SetText(Loc.T("extractor.panel.tipReady"));
                    bar.SetValue(1f);
                    bar.SetColor(MachineryStyle.PROGRESS_FILL);
                }
            }
            catch (Exception e) { Debug.LogWarning("[DredgeFishing] refresh extractor status failed: " + e.Message); }
        }

        public static void RefreshExtractorText(GameItem machine)
        {
            if (machine == null) return;
            string baseDesc = Loc.T("item.dredge_mutagen_extractor.desc");
            string extra = "";
            GameGridInventory input, output;
            if (FindExtractorGrids(machine, out input, out output))
            {
                int fishCount = ExtractorItems(input, true).Count;
                List<GameItem> outItems = ExtractorItems(output, false);
                int mutCount = 0;
                for (int i = 0; i < outItems.Count; i++)
                    if (outItems[i] != null && outItems[i].identifier == MutagenId) mutCount++;
                if (fishCount > 0) extra = Loc.T("extractor.status.waitingCount", fishCount);
                else if (mutCount > 0) extra = Loc.T("extractor.status.readyCount", mutCount);
            }
            try { machine.shortDescription = string.IsNullOrEmpty(extra) ? baseDesc : (baseDesc + "\n\n" + extra); } catch { }
            try { machine.flavorText = Loc.T("item.dredge_mutagen_extractor.flavor"); } catch { }
        }
    }

    /// <summary>v3.28.0：旧版文字面板已废弃，萃取机改用原版机器窗口（DredgeMutagen.ApplyExtractorState）。
    /// 保留类型与入口以兼容 DredgeFishingMod.CloseV322Uis 的调用。</summary>
    public static class MutagenExtractorUI
    {
        public static bool IsOpen { get { return false; } }
        public static void CloseIfAny() { }
    }
}
