using System;
using System.Collections.Generic;
using HarmonyLib;
using UnityEngine;
using UnityEngine.UI;
using TMPro;
using DredgeFishing.Tank;

namespace DredgeFishing
{
    // 两件可升级工具：钓鱼竿（废金属）、科技鱼箱（金属锭）。
    // 升级方式与原版金属扫描仪/水箱一致：把材料拖到工具上（target 回调）。
    // 垃圾场掉落已移除（不再有 toolDropChance）。
    // v3.11.48：新增「钓鱼佬套装」——背包式容器（8×8 储藏 + 钓鱼竿/科技鱼箱专属槽），同样在周一 NPC 处出售。
    // 每周一上门的「退休水产养殖户」：只卖不买——上架鱼竿 / 鱼箱 / 钓鱼佬套装 / 深海金钥，以及原版的鱼卵与水产养殖机器。
    // 每周二上门的「鱼货与材料收购商」：只收购鱼与材料，不出售任何东西。
    public static class FishingTools
    {
        public const string LevelTag = "DREDGE_TOOL_LEVEL";
        public const string RodId = "dredge_rod";
        public const string BasketId = "dredge_basket";
        private const string RepricedTag = "DREDGE_ROD_BASE_120";
        // Old rods included the cost of each consumed upgrade. Replace only the old base.
        internal static void MigrateRodPrice(GameItem item)
        {
            if (item == null || item.identifier != RodId || item.IsTag(RepricedTag)) return;
            if (item.unitValue >= 500L) item.unitValue = ToolData.Rod.Price + (item.unitValue - 500L);
            item.EnableTag(RepricedTag);
        }
        public const string KitId = "dredge_angler_kit";
        public const string FishBuyTag = "DREDGE_FISH_TAG";
        public const string BuyerId = "dredge_fish_buyer";

        // 鱼箱内部网格尺寸（格）：10×10 起手；每用金属锭升 1 级，内部空间四边各 +1（即 +2×2），满级 20×20。
        public const int TankCols = 10;
        public const int TankRows = 10;
        public const int TankGrowPerLevel = 2;

        // v3.11.62：按科技鱼箱等级算内部容量边长（Lv.0=10 → Lv.1=12 → … → Lv.5=20）。
        public static int TankSizeForLevel(int level)
        {
            if (level < 0) level = 0;
            int max = ToolData.Basket.MaxLevel;
            if (level > max) level = max;
            return TankCols + level * TankGrowPerLevel;
        }

        // 钓鱼佬套装：8×8 通用储藏 + 左侧两个专属槽（与钓鱼竿 4×1、科技鱼箱 2×3 的占格完全一致）。
        public const int KitStorageCols = 8;
        public const int KitStorageRows = 8;
        public const int KitRodSlotW = 4, KitRodSlotH = 1;
        public const int KitBasketSlotW = 2, KitBasketSlotH = 3;
        internal const string KitTag = "DREDGE_ANGLER_KIT_TAG";
        internal const string KitRodSlotTag = "DREDGE_KIT_ROD_SLOT_TAG";
        internal const string KitBasketSlotTag = "DREDGE_KIT_BASKET_SLOT_TAG";
        internal const string KitStorageTag = "DREDGE_KIT_STORAGE_GRID_TAG";
        // v3.44.0：标记这套钓鱼佬套装已经附带过科技鱼箱（即使玩家把鱼箱取走，也不会再重复补发）。
        internal const string KitTankGivenTag = "DREDGE_KIT_TANK_GIVEN";
        // 我方鱼箱自有标签：不使用原版 RAS_TANK_GRID_TAG（避免被原版当成带水槽/过滤槽的循环水机器），
        // 但箱内养殖规则由我方接入原版 AquacultureHelper.TickTank（见 TechTankAquaculture）。
        internal const string TankGridTag = "DREDGE_TANK_GRID_TAG";
        // v3.11.50：鱼箱窗口里的喂食器专属槽（GameSlotInventory，只收原版喂食机器 FEED_DISPENSER_TAG）。
        internal const string TankFeedSlotTag = "DREDGE_TANK_FEED_SLOT_TAG";
        internal const string TankFeedPanelRole = "dredge_feed_slot";
        // v3.11.49 允许放入鱼箱的物品标签：成鱼 + 鱼卵/鱼苗（FISH_GROUP_TAG）+ 鱼饵/鱼食（CALORIE_VALUE_TAG）。
        // 箱内像一个简化版原版养殖缸：可放鱼卵孵化、放鱼苗养大、放鱼食喂鱼；过夜会饿会死但不缺氧。
        private static readonly List<string> TankAllowedTags = new List<string>
        {
            "FISH_ITEM_TAG", "DREDGE_FISH_TAG", "FISH_GROUP_TAG", "CALORIE_VALUE_TAG"
        };

        // ---------- registration ----------

        public static void Register(ModItemDirectory dir)
        {
            if (dir == null) return;
            if (!dir.Has(RodId)) dir.Add(RodId, () => CreateTool(ToolData.Rod));
            if (!dir.Has(BasketId)) dir.Add(BasketId, () => CreateTool(ToolData.Basket));
            if (!dir.Has(KitId)) dir.Add(KitId, () => CreateAnglerKit(ToolData.Kit));
            DecorativeAquariums.Register(dir);
        }

        public static GameItem CreateTool(ToolData.ToolDef def)
        {
            GameItemElement item = new GameItemElement(def.Id, "Items/itematlas", "unknown");
            item.SetName(Loc.ToolName(def));
            item.SetSpriteAndShapeFromMod(DredgeFishingMod.ModId, def.Sprite);

            GridShapeBuilder shape = new GridShapeBuilder(def.W, def.H);
            shape.SetData(def.Mask, def.W);
            item.SetShape(shape);
            // 立即同步正/假两套图标（背景与拖拽预览），避免晚加载界面只显示未知占位 ?。
            try { item.ValidatePartialSprite(); } catch { }
            ForceToolSprite(item, def);

            try { item.background.image.alphaHitTestMinimumThreshold = 0f; }
            catch { }

            item.unitValue = def.Price;
            if (def.Id == RodId && !SaveManager.IsDecoding) item.EnableTag(RepricedTag);
            item.EnableTag("IS_OWNED_TAG");
            item.EnableTag("TOOL_TAG");
            // 水箱等可拖拽升级的工具使用 HOUSEHOLD_GOOD 类型（原版已验证）。
            item.SetGameItemType("HOUSEHOLD_GOOD");

            // 初始等级 0（显式写入，便于读档与 UI 读取）。
            item.ModifyTag(LevelTag, state => state.Enable().SetInt(0));

            SetupCallbacks(item, def);
            RefreshTooltip(item, def);

            if (def.Id == BasketId)
            {
                BuildTankBox(item, def);
            }

            // 委托不随存档序列化，读档后重新挂接。
            item.onLoaded = (Action<GameItem>)Delegate.Combine(
                item.onLoaded,
                (Action<GameItem>)(loaded =>
                {
                    try
                    {
                        MigrateRodPrice(loaded);
                        SetupCallbacks(loaded, def);
                        RefreshTooltip(loaded, def);
                        // 读档后 mod 贴图可能晚加载，重新同步正/假两套图标，避免背包界面显示 ?。
                        if (loaded is GameItemElement el) { try { el.ValidatePartialSprite(); } catch { } }
                        ForceToolSprite(loaded, def);
                        if (def.Id == BasketId) ReloadTankState(loaded);
                    }
                    catch (Exception e)
                    {
                        Debug.LogWarning("[DredgeFishing] tool onLoaded failed: " + e.Message);
                    }
                }));

            return item;
        }

        // 兜底：把本 mod 精灵绑定到元素（公开绑定字段置位 + 正/假两套图标直接贴图），并记录诊断日志。
        // 个别选择界面在元素进真实背包前就快照图标，若走 ResolveItemSprite 失败会回退未知占位 ?；
        // 这里绕过解析路径直接绑定，确保可见图标正确，且后续重解析仍走本 mod 精灵。
        private static void ForceToolSprite(GameItem item, ToolData.ToolDef def)
        {
            try
            {
                Sprite sp = DredgeFishingMod.GetModSprite(def.Sprite);
                if (item is GameItemElement el)
                {
                    if (sp != null)
                    {
                        el.spriteAtlasPath = DredgeFishingMod.ModId;
                        el.spritePath = def.Sprite;
                        el.useSpriteFromMod = true;
                        if (el.background?.image != null)
                        {
                            el.background.image.sprite = sp;
                            el.background.image.SetNativeSize();
                        }
                        if (el.fakeBackground?.image != null)
                        {
                            el.fakeBackground.image.sprite = sp;
                            el.fakeBackground.image.SetNativeSize();
                        }
                    }
                    Debug.Log("[DredgeFishing] tool icon '" + def.Id + "' key=" + def.Sprite +
                              " modSprite=" + (sp != null) + " useMod=" + el.useSpriteFromMod +
                              " atlas=" + el.spriteAtlasPath + " name=" + el.spritePath);
                }
            }
            catch (Exception e)
            {
                Debug.LogWarning("[DredgeFishing] force tool sprite failed: " + e.Message);
            }
        }

        private static void SetupCallbacks(GameItem item, ToolData.ToolDef def)
        {
            // 把材料拖到工具上时：may/can 决定是否允许，on 执行升级。
            Func<GameItem, GameItem, bool> canTarget = (dragged, target) =>
            {
                try
                {
                    if (dragged == null || target == null) return false;
                    if (target.identifier != def.Id) return false;
                    if (!GeneralHelper.IsItemOwned(dragged)) return false;
                    if (!dragged.IsID(def.MaterialId)) return false;
                    return GetLevel(target) < def.MaxLevel;
                }
                catch { return false; }
            };

            Action<GameItem, GameItem> onTarget = (dragged, target) =>
            {
                try { Upgrade(target, dragged, def); }
                catch (Exception e)
                {
                    Debug.LogWarning("[DredgeFishing] upgrade failed: " + e.Message);
                }
            };

            item.mayItemTargetThisFunc = canTarget;
            item.canItemTargetThisFunc = canTarget;
            item.onItemTargetThisFunc = onTarget;
        }

        public static int GetLevel(GameItem tool)
        {
            if (tool == null) return 0;
            try { return tool.GetTagReadonly(LevelTag).GetInt(); }
            catch { return 0; }
        }

        public static int MaxLevel(string id)
        {
            return id == BasketId ? ToolData.Basket.MaxLevel : ToolData.Rod.MaxLevel;
        }

        // 我方工具是否仍是可被材料升级的目标（未满级）。供 Harmony 补丁放行材料拖放。
        public static bool IsUpgradeTarget(GameItem target, string id)
        {
            if (target == null || target.identifier != id) return false;
            return GetLevel(target) < MaxLevel(id);
        }

        // ---------- 科技鱼箱（10×10 水箱容器） ----------

        private static void BuildTankBox(GameItem item, ToolData.ToolDef def) => BuildTankWindow(item, TankCols, Loc.ToolName(def));

        internal static void BuildTankWindow(GameItem item, int capacity, string title)
        {
            GameGridInventory grid = new GameGridInventory(capacity, capacity).SetMachineryStyle();
            MachineryPanel panel = MachineHelper.Panel(Loc.T("tool.tankPanel"), grid, "tank");
            PixelWindow window = MachineHelper.CreateMachineryWindow(true, panel);

            ApplyTankState(item, grid);
            TankView.Attach(grid);

            item.SetContentWindow(window);
            window.SetTitle(title);

            // 背景 Sprite 是运行时对象，不随存档序列化；每次开窗重新贴回。
            // v3.11.62：同时再对一遍容量（万一某条读档路径漏了 onLoaded，也能在开窗时自动补扩到当前等级的尺寸）。
            window.openCallback = (Action)Delegate.Combine(window.openCallback, (Action)(() =>
            {
                try { EnsureTankCapacity(item, grid); ApplyTankBackground(grid); } catch { }
            }));
        }

        // 免窒息标签 + 容器持久化/属主校验/限放规则 + 水箱背景。
        // 工厂创建与读档后各跑一遍：C# 委托与运行时 Sprite 不随存档序列化。
        private static void ApplyTankState(GameItem item, GameInventory inv)
        {
            // v3.34.0：科技鱼箱改为「钓鱼佬套装」自带（见 EnsureKitTankEmbedded），
            // 不再单独作为背包出现在外出携带清单里 —— 去掉 BACKPACK_TAG，旧存档的残留标签在这里清掉。
            try { if (item.IsTag("BACKPACK_TAG")) item.DisableTag("BACKPACK_TAG"); } catch { }
            // v3.44.0：科技鱼箱允许从钓鱼佬套装里取出，并可放进其它背包、套装储藏格与储藏箱。
            // 原版 ContainerHelper 只放行带 NESTABLE_DEVICE_TAG 的容器类物品；标成不可出售，避免误卖后找不回来。
            try { if (item.identifier == BasketId) item.EnableTag("NESTABLE_DEVICE_TAG"); else item.DisableTag("NESTABLE_DEVICE_TAG"); } catch { }
            try { item.EnableTag("NOT_FOR_RESALE"); } catch { }
            try { item.mayInventoryRemoveItemFunc = null; } catch { }
            GameGridInventory grid = inv as GameGridInventory;
            if (grid != null)
            {
                // 旧版本（v1.9.4 及更早）给鱼箱格打过原版 RAS 水箱标签并写进了存档；
                // 读档后必须显式摘掉，否则旧存档会被原版养殖逻辑当成原版水箱（窒息/生长/接管）。
                // 另外在 GameGridInventory.Validate 的 Prefix 里还有一道总闸（TankGridTagGuardPatch），
                // 保证任何时刻鱼箱格都不会携带原版 RAS 标签。
                try { if (grid.IsTag("RAS_TANK_GRID_TAG")) grid.DisableTag("RAS_TANK_GRID_TAG"); } catch { }
                try { if (item.IsTag("RAS_TANK_GRID_TAG")) item.DisableTag("RAS_TANK_GRID_TAG", true); } catch { }
                grid.EnableTag(TankGridTag);
                // v3.11.62：内部容量跟随等级（旧存档升级过、但当时还没扩容的鱼箱，读档/开窗时自动补扩）。
                EnsureTankCapacity(item, grid);
                ApplyTankBackground(grid);
            }
            ContainerHelper.InitContainerItem(inv, item, TankAllowedTags, null);
            ContainerHelper.AddContainerTooltipTag(item);
            // 每晚过夜时让箱内鱼卵孵化、鱼苗长大、鱼吃食/挨饿/自然死亡，并让同种雌雄成鱼繁殖。
            TechTankAquaculture.BindNightCycle(item);
        }

        internal static void ReloadTankState(GameItem item)
        {
            try
            {
                // v3.11.50：鱼箱窗口里新增了喂食器专属槽（GameSlotInventory），也可能包含喂食机自带的储藏格；
                // 不能再用 grids[0]，必须按 TankGridTag 精确找 10×10 鱼箱主网格。
                GameGridInventory tankGrid = TechTankAquaculture.FindTankGrid(item);
                if (tankGrid != null)
                {
                    ApplyTankState(item, tankGrid);
                    TankView.Attach(tankGrid);
                }
            }
            catch (Exception e)
            {
                Debug.LogWarning("[DredgeFishing] reload tank state failed: " + e.Message);
            }
        }

        // ---------- 钓鱼佬套装（8×8 储藏 + 钓鱼竿 / 科技鱼箱专属槽） ----------

        // 外表是背包 + 鱼竿 + 鱼箱；打开后是背包式窗口：左侧两个专属槽与两件工具的占格完全一致，
        // 只允许放入对应工具（其它工具/物品放不进去）；其余为 8×8 通用储藏空间。
        // 带 BACKPACK_TAG，夜间外出时像原版背包一样列入可携带清单，可被选择带出店铺。
        public static GameItem CreateAnglerKit(ToolData.ToolDef def)
        {
            GameItemElement item = new GameItemElement(def.Id, "Items/itematlas", "unknown");
            item.SetName(Loc.ToolName(def));
            item.SetSpriteAndShapeFromMod(DredgeFishingMod.ModId, def.Sprite);

            GridShapeBuilder shape = new GridShapeBuilder(def.W, def.H);
            shape.SetData(def.Mask, def.W);
            item.SetShape(shape);
            try { item.ValidatePartialSprite(); } catch { }
            ForceToolSprite(item, def);

            try { item.background.image.alphaHitTestMinimumThreshold = 0f; } catch { }

            item.unitValue = def.Price;
            item.EnableTag("IS_OWNED_TAG");
            item.EnableTag(KitTag);
            item.SetGameItemType("HOUSEHOLD_GOOD");
            RefreshKitTooltip(item, def);

            BuildAnglerKitWindow(item, def);

            // The registered factory must return an empty graph: DirectoryMaster.Item destroys
            // child GameItems before returning. The post-creation hooks add the bundled tank only
            // after the native cleanup, never here (and never during save decoding).

            // 委托不随存档序列化；读档后重新绑定贴图、重挂专属槽筛选与储藏规则。
            item.onLoaded = (Action<GameItem>)Delegate.Combine(
                item.onLoaded,
                (Action<GameItem>)(loaded =>
                {
                    try
                    {
                        loaded.unitValue = def.Price;
                        RefreshKitTooltip(loaded, def);
                        if (loaded is GameItemElement el) { try { el.ValidatePartialSprite(); } catch { } }
                        ForceToolSprite(loaded, def);
                        ReloadAnglerKitState(loaded);
                    }
                    catch (Exception e)
                    {
                        Debug.LogWarning("[DredgeFishing] angler kit onLoaded failed: " + e.Message);
                    }
                }));

            return item;
        }

        private static void RefreshKitTooltip(GameItem item, ToolData.ToolDef def)
        {
            item.shortDescription = Loc.T("kit.desc") + "\n" + Loc.T("kit.nightCarry");
        }

        private static void BuildAnglerKitWindow(GameItem item, ToolData.ToolDef def)
        {
            GameGridInventory rodSlot = NewKitGrid(KitRodSlotW, KitRodSlotH, KitRodSlotTag);
            GameGridInventory basketSlot = NewKitGrid(KitBasketSlotW, KitBasketSlotH, KitBasketSlotTag);
            GameGridInventory storage = NewKitGrid(KitStorageCols, KitStorageRows, KitStorageTag);

            MachineryStack slots = MachineryStack.Vertical(
                new MachineryText(Loc.T("kit.slotRod"), 6, HorizontalAlignmentOptions.Center, false),
                new MachineryIntake(rodSlot, true, true),
                new MachineryText(Loc.T("kit.slotBasket"), 6, HorizontalAlignmentOptions.Center, false),
                new MachineryIntake(basketSlot, true, true));
            MachineryPanel slotPanel = new MachineryPanel(Loc.T("kit.slotPanel"), slots, "kitSlots");
            MachineryPanel storagePanel = MachineHelper.Panel(Loc.T("kit.storage"), storage, "kitStorage");
            PixelWindow window = MachineHelper.CreateMachineryWindow(true, slotPanel, storagePanel);

            ApplyAnglerKitState(item, rodSlot, basketSlot, storage);

            item.SetContentWindow(window);
            window.SetTitle(Loc.ToolName(def));
        }

        private static GameGridInventory NewKitGrid(int width, int height, string tag)
        {
            GameGridInventory grid = new GameGridInventory(width, height).SetMachineryStyle();
            try { grid.EnableTag(tag); } catch { }
            return grid;
        }

        // 工厂创建与读档后各跑一遍：C# 委托不随存档序列化，必须重新挂接。
        private static void ApplyAnglerKitState(GameItem item, GameGridInventory rodSlot, GameGridInventory basketSlot, GameGridInventory storage)
        {
            // 夜间外出（after-hours）只列出 BACKPACK_TAG 的已拥有物品，按原版背包方式打标并置类型。
            item.EnableTag("BACKPACK_TAG");
            item.SetType("BACKPACK_TAG");
            item.EnableTag(KitTag);

            ApplyKitRodSlot(rodSlot);
            ApplyKitBasketSlot(item, basketSlot);
            if (storage != null)
            {
                try { storage.EnableTag(KitStorageTag); } catch { }
                try { if (storage.IsTag("RAS_TANK_GRID_TAG")) storage.DisableTag("RAS_TANK_GRID_TAG"); } catch { }
                // 通用储藏格：沿用原版容器规则（只收已拥有、非容器、非机器的物品）。
                ContainerHelper.InitContainerItem(storage, item, null, null);
            }
            ContainerHelper.AddContainerTooltipTag(item);
        }

        // 钓鱼竿专属槽：4×1，仅允许已拥有的钓鱼竿（形状天然完全契合）。
        private static void ApplyKitRodSlot(GameGridInventory slot)
        {
            if (slot == null) return;
            try { slot.EnableTag(KitRodSlotTag); } catch { }
            slot.mayInventoryAddItemFunc = (GameItem it, GameInventory inv) =>
                it != null && it.identifier == RodId && GeneralHelper.IsItemOwned(it);
        }

        // 科技鱼箱专属槽：2×3，仅允许已拥有的科技鱼箱；不走 InitContainerItem，避免嵌套规则把鱼箱本身挡掉。
        // v3.44.0：不再把鱼箱锁死在槽里，玩家可以把它拖到其它背包或储藏箱中收纳。
        private static void ApplyKitBasketSlot(GameItem kit, GameGridInventory slot)
        {
            if (slot == null) return;
            try { slot.EnableTag(KitBasketSlotTag); } catch { }
            slot.mayInventoryAddItemFunc = (GameItem it, GameInventory inv) =>
                it != null && it.identifier == BasketId && GeneralHelper.IsItemOwned(it);
            // Setter tracks present ownership, not creation-time ownership: withdraw only once
            // the entire bundle is actually yours, including if a vendor kit is displayed open.
            // After purchase or reloading an owned kit the removable tank works normally.
            slot.mayInventoryRemoveItemFunc = (GameItem it, GameInventory inv) =>
                kit != null && GeneralHelper.IsItemEffectivelyOwned(kit);
        }

        // ---------- v3.34.0 鱼箱与钓鱼佬套装捆绑 ----------

        public static GameGridInventory FindKitBasketSlot(GameItem kit)
        {
            if (kit == null) return null;
            try
            {
                List<GameGridInventory> grids = GraphUtils.FindChildrenType<GameGridInventory>(kit);
                if (grids == null) return null;
                for (int i = 0; i < grids.Count; i++)
                {
                    GameGridInventory g = grids[i];
                    if (g == null) continue;
                    if (g.IsTag(KitBasketSlotTag)) return g;
                }
                for (int i = 0; i < grids.Count; i++)
                {
                    GameGridInventory g = grids[i];
                    if (g == null) continue;
                    int w = g.inventoryShape != null ? g.inventoryShape.width : -1;
                    int h = g.inventoryShape != null ? g.inventoryShape.height : -1;
                    if (w == KitBasketSlotW && h == KitBasketSlotH) return g;
                }
            }
            catch { }
            return null;
        }

        /// <summary>v3.44.0：保留给旧调用方——现在鱼箱不再锁死在套装槽里（只确保归属标记）。</summary>
        public static void LockTankInKit(GameItem tank)
        {
            if (tank == null) return;
            try
            {
                if (!GeneralHelper.IsItemOwned(tank)) tank.EnableTag("IS_OWNED_TAG");
                tank.mayInventoryRemoveItemFunc = null;
                if (tank.IsTag("BACKPACK_TAG")) tank.DisableTag("BACKPACK_TAG");
            }
            catch (Exception e)
            {
                Debug.LogWarning("[DredgeFishing] unlock kit tank failed: " + e.Message);
            }
        }

        private static bool HasKitTankGiven(GameItem kit)
        {
            if (kit == null) return false;
            try { return kit.IsTag(KitTankGivenTag); } catch { return false; }
        }

        private static void MarkKitTankGiven(GameItem kit)
        {
            if (kit == null) return;
            try { kit.EnableTag(KitTankGivenTag); } catch { }
        }

        /// <summary>
        /// v3.34.0：套装自带一只科技鱼箱 —— 专属槽里没有鱼箱就补一只。
        /// v3.44.0：鱼箱可以取出收进其它容器；用 KitTankGivenTag 记录「这只套装已经发过鱼箱」，
        /// 玩家把鱼箱拿走后不会再重复补发。读档解码期间不补，等子物品回填完在 onLoaded 里处理。
        /// </summary>
        public static void EnsureKitTankEmbedded(GameItem kit)
        {
            if (kit == null || kit.identifier != KitId) return;
            bool decoding = false;
            try { decoding = SaveManager.IsDecoding; } catch { decoding = false; }
            if (decoding) return;

            GameGridInventory slot = FindKitBasketSlot(kit);
            if (slot == null) return;

            bool hasTank = false;
            try
            {
                if (slot.childItems != null)
                {
                    foreach (GameItem it in slot.childItems)
                    {
                        if (it != null && it.identifier == BasketId)
                        {
                            hasTank = true;
                            LockTankInKit(it);
                        }
                    }
                }
            }
            catch { }
            if (hasTank)
            {
                MarkKitTankGiven(kit);
                return;
            }
            // 已经发过鱼箱（玩家把它取走放进别的背包/储藏箱了），绝不重复补发。
            if (HasKitTankGiven(kit)) return;

            try
            {
                GameItem tank = ItemSpawner.Spawn(BasketId);
                if (tank == null) return;
                try { GeneralHelper.SetItemOwned(tank, true); } catch { }
                GraphUtils.TryAcceptAll(slot, tank);
                if (tank.parentInventory != slot || !slot.childItems.Contains(tank))
                {
                    // This is the brand new grant, not a player-owned existing tank.
                    // Never stamp the grant tag unless that exact item reached the dedicated slot.
                    try
                    {
                        if (tank.parentInventory == null) GraphUtils.DestroyIfUnplaced(tank, "kit_tank_embed_failed");
                        else tank.Destroy();
                    }
                    catch { }
                    return;
                }
                MarkKitTankGiven(kit);
                LockTankInKit(tank);
                Debug.Log("[DredgeFishing] angler kit embedded a tank in its basket slot");
            }
            catch (Exception e)
            {
                Debug.LogWarning("[DredgeFishing] embed kit tank failed: " + e.Message);
            }
        }

        public static void ReloadAnglerKitState(GameItem item)
        {
            try
            {
                List<GameGridInventory> grids = GraphUtils.FindChildrenType<GameGridInventory>(item);
                if (grids == null || grids.Count == 0) return;
                GameGridInventory rodSlot = null, basketSlot = null, storage = null;
                for (int i = 0; i < grids.Count; i++)
                {
                    GameGridInventory g = grids[i];
                    if (g == null) continue;
                    if (g.IsTag(KitRodSlotTag)) rodSlot = g;
                    else if (g.IsTag(KitBasketSlotTag)) basketSlot = g;
                    else if (g.IsTag(KitStorageTag)) storage = g;
                }
                // 兜底：若存档未保留格子的 tag，按尺寸（4×1 / 2×3 / 8×8）识别。
                for (int i = 0; i < grids.Count; i++)
                {
                    GameGridInventory g = grids[i];
                    if (g == null || g == rodSlot || g == basketSlot || g == storage) continue;
                    int w = g.inventoryShape != null ? g.inventoryShape.width : -1;
                    int h = g.inventoryShape != null ? g.inventoryShape.height : -1;
                    if (rodSlot == null && w == KitRodSlotW && h == KitRodSlotH) rodSlot = g;
                    else if (basketSlot == null && w == KitBasketSlotW && h == KitBasketSlotH) basketSlot = g;
                    else if (storage == null && w == KitStorageCols && h == KitStorageRows) storage = g;
                }
                ApplyAnglerKitState(item, rodSlot, basketSlot, storage);
                // v3.34.0：读档后解除旧锁，已领取的鱼箱取出后不再补发（解码期间不会补，所以 onLoaded 在回填之后跑最合适）。
                try { EnsureKitTankEmbedded(item); } catch (Exception e) { Debug.LogWarning("[DredgeFishing] kit tank reload failed: " + e.Message); }
            }
            catch (Exception e)
            {
                Debug.LogWarning("[DredgeFishing] reload angler kit state failed: " + e.Message);
            }
        }

        // 水箱布景图作为独立底层 Image 放在格子背景之下，
        // 不再覆盖原版格子背景（否则 10×10 槽位会被整张布景图盖住而不可见）。
        private static void ApplyTankBackground(GameGridInventory grid)
        {
            try
            {
                Sprite bg = DredgeFishingMod.LoadUiSprite("tank_bg.png");
                if (bg == null) return;

                RectTransform parent = grid.handler.rectTransform;
                Transform existing = parent.Find("Tank backdrop");
                GameObject node;
                Image image;
                if (existing != null)
                {
                    node = existing.gameObject;
                    image = node.GetComponent<Image>();
                }
                else
                {
                    node = new GameObject("Tank backdrop", typeof(RectTransform), typeof(Image));
                    image = node.GetComponent<Image>();
                    node.transform.SetParent(parent, false);
                    node.transform.SetAsFirstSibling();
                }

                image.sprite = bg;
                image.raycastTarget = false;
                image.type = Image.Type.Simple;

                RectTransform rt = node.GetComponent<RectTransform>();
                rt.anchorMin = rt.anchorMax = new Vector2(0f, 1f);
                rt.pivot = new Vector2(0f, 1f);
                rt.anchoredPosition = Vector2.zero;
                rt.sizeDelta = new Vector2(grid.widthPixels, grid.heightPixels);
            }
            catch (Exception e)
            {
                Debug.LogWarning("[DredgeFishing] tank background failed: " + e.Message);
            }
        }

        // v3.11.62：按科技鱼箱当前等级同步内部网格容量（10×10 起手，每级金属锭升级 +2×2 → 最高 20×20）。
        // 只扩容不缩容；扩容后重贴布景并让窗口/面板/底图/图例/鱼群按新尺寸重算（原版 AnimalCage.UpgradeSize 同款做法）。
        private static void EnsureTankCapacity(GameItem item, GameGridInventory grid)
        {
            if (item == null || grid == null) return;
            GridShape shape = grid.inventoryShape;
            if (shape == null) return;
            int level = GetLevel(item);
            var aquarium = DecorativeAquariums.Find(item.identifier);
            int size = aquarium != null ? aquarium.Capacity : TankSizeForLevel(level);
            // 已达标（或存档里本就比公式更大）就什么都不做。
            if (shape.width >= size && shape.height >= size) return;
            int oldW = shape.width, oldH = shape.height;
            int newW = Math.Max(size, oldW);
            int newH = Math.Max(size, oldH);
            try
            {
                // SetShape 内部会 Validate()：重算 widthPixels/heightPixels 与格子底图；
                // 箱内物品仍按原格位（左上角锚定）留在原处，新增空间向右下扩展。
                grid.SetShape(newW, newH);
                ApplyTankBackground(grid);
                try { item.contentWindow?.Validate(); } catch { }
                try { TankView.NotifyGridResized(grid); } catch { }
                Debug.Log("[DredgeFishing] tank capacity " + oldW + "x" + oldH + " -> " + newW + "x" + newH +
                          " (Lv." + level + ")");
            }
            catch (Exception e)
            {
                Debug.LogWarning("[DredgeFishing] tank capacity expand failed: " + e.Message);
            }
        }

        private static void Upgrade(GameItem tool, GameItem material, ToolData.ToolDef def)
        {
            int level = GetLevel(tool);
            if (level >= def.MaxLevel)
            {
                StoreUIManager.Instance.Notify(Loc.T("tool.maxLevel", Loc.ToolName(def)));
                return;
            }

            int next = level + 1;
            tool.ModifyTag(LevelTag, state => state.Enable().SetInt(next));
            tool.unitValue += material.unitValue;

            // v3.11.62：科技鱼箱每次用金属锭升级，除属性加成外内部容量同步扩大 2×2（底图/网格/图例随尺寸重排）。
            if (def.Id == BasketId)
            {
                try
                {
                    GameGridInventory tankGrid = TechTankAquaculture.FindTankGrid(tool);
                    if (tankGrid != null) EnsureTankCapacity(tool, tankGrid);
                }
                catch (Exception e)
                {
                    Debug.LogWarning("[DredgeFishing] tank capacity upgrade failed: " + e.Message);
                }
            }

            // 与原版升级一致：消耗材料（ tinkerer 天赋有概率不消耗），播放棘轮音。
            StartingPerkContent.ConsumeUpgradeMaterial(material);
            try { FishAchievements.OnModernUpgrade(def.Id, next); } catch { }
            try { EmporiumAudioPlayer.Instance.ratchet.Play(); } catch { }

            RefreshTooltip(tool, def);
            try { tool.Validate(); } catch { }

            string upgradeDetail = EffectText(def, next) + " · " + Loc.T("gf.chestBonus", SeaChests.EquipmentChestBonusPercent(next, 0));
            if (def.Id == BasketId)
                upgradeDetail += " · " + Loc.T("tool.effect.capacity", TankSizeForLevel(next));
            StoreUIManager.Instance.Notify(Loc.T("tool.upgraded", Loc.ToolName(def), next, upgradeDetail));
            AudioManager.Instance.Play2("click_vintage");
        }

        internal static int NormalizeToolBonus(int bonus)
        {
            return bonus < 0 || bonus > 10 || bonus == 1 ? FishingConfig.DefaultToolBonusPerLevel : bonus;
        }

        internal static int FishBonusPercent(int level)
        {
            int bonus = DredgeFishingMod.Config != null ? DredgeFishingMod.Config.toolBonusPerLevel : FishingConfig.DefaultToolBonusPerLevel;
            return Math.Max(0, Math.Min(level, Math.Max(ToolData.Rod.MaxLevel, ToolData.Basket.MaxLevel))) * bonus;
        }

        private static string EffectText(ToolData.ToolDef def, int level)
        {
            int pct = FishBonusPercent(level);
            if (def.Id == RodId)
                return Loc.T("tool.effect.big", pct);
            return Loc.T("tool.effect.rare", pct);
        }

        private static void RefreshTooltip(GameItem item, ToolData.ToolDef def)
        {
            int level = GetLevel(item);
            string matName = def.MaterialId == "scrap_metal" ? Loc.T("mat.scrap_metal")
                : def.MaterialId == "metal_ingot" ? Loc.T("mat.metal_ingot")
                : Loc.T("mat.cotton");
            // 描述不再写水箱格数（10×10），也不预告下一级属性。
            // v3.11.47：钓鱼竿介绍加一行说明——加成全局生效，无需把鱼竿带出店铺。
            string desc =
                "<color=#6FD6D6>" + Loc.ToolName(def) + " Lv." + level + "/" + def.MaxLevel + "</color>\n" +
                EffectText(def, level) + "\n";
            desc += Loc.T("tool.effect.chest", SeaChests.EquipmentChestBonusPercent(level, 0)) + "\n";
            if (def.Id == BasketId)
                desc += Loc.T("tool.effect.chestTier", SeaChests.EquipmentHighTierBonusPercent(level)) + "\n";
            if (def.Id == RodId)
                desc += Loc.T("tool.global") + "\n";
            if (def.Id == BasketId)
                desc += Loc.T("tool.tank.nestable") + "\n";
            desc += Loc.T("tool.upgradeHint", matName);
            item.shortDescription = desc;
        }

        // ---------- player-owned level scan (for catch bonuses) ----------

        // 只要工具还在玩家名下（背包、过夜口袋、仓库、前台、展示柜等店里任何位置），
        // 加成即生效——不再要求必须塞进背包带出门。
        // 玩家反馈：外出时把鱼竿/鱼箱留在店里会失效；原因是原先只扫了随身背包与过夜口袋。
        public static int GetOwnedLevel(string id)
        {
            int best = 0;
            EmporiumEntry emp = EmporiumEntry.Instance;
            if (emp == null) return 0;
            try
            {
                List<GameItem> all = emp.GetAllOwnedItems();
                if (all != null)
                {
                    for (int i = 0; i < all.Count; i++)
                    {
                        GameItem it = all[i];
                        if (it != null && it.identifier == id)
                        {
                            int lv = GetLevel(it);
                            if (lv > best) best = lv;
                        }
                    }
                }
            }
            catch (Exception e)
            {
                Debug.LogWarning("[DredgeFishing] owned tool scan failed: " + e.Message);
            }
            // 兜底：仍保留原有两条扫描路径，避免 GetAllOwnedItems 在某些时机漏项。
            ScanInventory(emp.afterhourInventory, id, ref best);
            ScanInventory(emp.invElement, id, ref best);
            // v3.34.0：科技鱼箱现在嵌在「钓鱼佬套装」专属槽里（带出门时在背包槽里），
            // 必须递归扫嵌套子物品，否则带出门后鱼箱等级加成会读成 0。
            ScanInventoryDeep(emp.afterhourInventory, id, ref best);
            ScanInventoryDeep(emp.afterhourPocketSlotInvBackpack, id, ref best);
            ScanInventoryDeep(emp.afterhourPocketSlotInvLeft, id, ref best);
            ScanInventoryDeep(emp.afterhourPocketSlotInvRight, id, ref best);
            return best;
        }

        private static void ScanInventoryDeep(GameInventory inv, string id, ref int best)
        {
            if (inv == null) return;
            try
            {
                List<GameItem> all = GraphUtils.FindAllChildrenType<GameItem>(inv);
                if (all == null) return;
                for (int i = 0; i < all.Count; i++)
                {
                    GameItem it = all[i];
                    if (it != null && it.identifier == id)
                    {
                        int lv = GetLevel(it);
                        if (lv > best) best = lv;
                    }
                }
            }
            catch { }
        }

        private static void ScanInventory(GameInventory inv, string id, ref int best)
        {
            if (inv == null || inv.childItems == null) return;
            foreach (GameItem it in inv.childItems)
            {
                if (it != null && it.identifier == id)
                {
                    int lv = GetLevel(it);
                    if (lv > best) best = lv;
                }
            }
        }

        public static int RodLevel { get { return GetOwnedLevel(RodId); } }
        public static int BasketLevel { get { return GetOwnedLevel(BasketId); } }

        // ---------- weekly NPCs: Monday farmer (SELL only: rod / tank / key + vanilla roe & farm machines) ----------
        // ---------- Tuesday fish & material buyer (buys only, sells nothing) ----------

        public static void HookFarmer()
        {
            // v3.11.11：把「鱼货」标签加进原版类型列表，否则议价界面「兴趣」一行只会显示 MATERIAL（材料），
            // 玩家会误以为收购商只收材料、不收鱼。TypeHelper.ALL_TYPES_LIST 只在议价 UI 的兴趣/排斥标签里用到。
            try
            {
                if (!TypeHelper.ALL_TYPES_LIST.Contains(FishBuyTag))
                    TypeHelper.ALL_TYPES_LIST.Add(FishBuyTag);
                if (!TypeHelper.ALL_TYPES_LIST.Contains(SeaChests.ChestTag))
                    TypeHelper.ALL_TYPES_LIST.Add(SeaChests.ChestTag);
            }
            catch (Exception e)
            {
                Debug.LogWarning("[DredgeFishing] add fish type tag failed: " + e.Message);
            }
            ModHook.OnGenerateCustomerNormal -= OnCustomerGenerated;
            ModHook.OnGenerateCustomerNormal += OnCustomerGenerated;
        }

        // 模组热禁用 / 重载时撤销静态挂载，避免残留订阅与类型标签。
        public static void Unhook()
        {
            try { ModHook.OnGenerateCustomerNormal -= OnCustomerGenerated; } catch { }
            try { TypeHelper.ALL_TYPES_LIST.Remove(FishBuyTag); } catch { }
            try { TypeHelper.ALL_TYPES_LIST.Remove(SeaChests.ChestTag); } catch { }
            _mondayQueuedDay = -1;
            _tuesdayQueuedDay = -1;
        }

        public static void ResetDailyGuards()
        {
            _mondayQueuedDay = -1;
            _tuesdayQueuedDay = -1;
        }

        // 原版 AfterhourWeekday：0=周日、1=周一、2=周二……（dayCounter % 7）。
        private const int MondayWeekday = 1;
        private const int TuesdayWeekday = 2;
        public const string MaterialBuyerId = "dredge_material_buyer";
        // v3.46：周二收购商巴洛·格雷累计收购畸变鱼达到阈值后，也会进入 轻度 / 中度 / 重度 畸变。
        public const int BuyerLightAt = 5;
        public const int BuyerMediumAt = 10;
        public const int BuyerHeavyAt = 15;
        public const int BuyerReportReward = 300;

        public static int BuyerStageOf(int count)
        {
            if (count >= BuyerHeavyAt) return 3;
            if (count >= BuyerMediumAt) return 2;
            if (count >= BuyerLightAt) return 1;
            return 0;
        }

        public static int BuyerStage()
        {
            return DredgeNpcs.VisitStage(2, TideRoomState.BuyerMutatedFish);
        }

        private static string BuyerNameKey(int stage)
        {
            if (stage >= 3) return "npc.buyerHeavy";
            if (stage == 2) return "npc.buyerMedium";
            if (stage == 1) return "npc.buyerLight";
            return "npc.buyer";
        }


        private static int _mondayQueuedDay = -1;
        private static int _tuesdayQueuedDay = -1;

        private static bool IsNpc(StoreClient c, string id)
        {
            return c != null && c.identifier == id;
        }

        // 原版网络升级「AQUACULTURE」（水产养殖）是否已解锁。
        private static bool IsAquacultureUnlocked()
        {
            try { return NetworkUpgrade.IsUnlocked("AQUACULTURE"); }
            catch { return false; }
        }

        // 每周一固定上门：退休水产养殖户（只卖不买：我方的鱼竿 / 科技鱼箱 / 钓鱼佬套装 / 深海金钥；
        // 若已解锁原版「水产养殖」，再附带他原本的鱼卵与养殖设备）。
        // 每周二固定上门：鱼货与材料收购商（只收购鱼与材料，不出售任何东西）。
        // v3.11.51：周一鱼商不再要求先解锁原版「水产养殖」——他是我方工具的唯一来源，未解锁时只卖我方工具，
        // 不解锁就不会上架原版鱼卵/养殖设备，不会跳过原版的「水产养殖」解锁流程；
        // 周二收购商仍保留原版解锁门槛。按 dayCounter % 7 判定（0=周日、1=周一、2=周二）。
        private static void OnCustomerGenerated(StoreClientManager mgr)
        {
            try
            {
                if (!DredgeFishingMod.Config.enableFarmerShop) return;
                if (mgr == null || mgr.clientStack == null) return;

                int day = StoreStation.Instance != null ? StoreStation.Instance.dayCounter : 0;
                if (day < 1) return;
                int weekday = day % 7;

                if (weekday == MondayWeekday)
                {
                    if (_mondayQueuedDay == day) return;
                    _mondayQueuedDay = day;
                    foreach (StoreClient c in mgr.clientStack)
                        if (IsNpc(c, BuyerId)) return;   // 当天已经在队列里就不重复加

                    StoreClient npc = CreateMondayFarmer();
                    if (npc == null) return;
                    mgr.AddClient(npc);   // 追加到顾客队列末尾
                    Debug.Log("[DredgeFishing] Monday fish farmer queued for day " + day +
                              " aquacultureUnlocked=" + IsAquacultureUnlocked());
                }
                else if (weekday == TuesdayWeekday)
                {
                    // 周二收购商仍按原版「水产养殖」解锁后才上门；v3.46 被报警/击杀后永久退场。
                    if (!IsAquacultureUnlocked()) return;
                    if (TideRoomState.BuyerGone) return;
                    if (_tuesdayQueuedDay == day) return;
                    _tuesdayQueuedDay = day;
                    foreach (StoreClient c in mgr.clientStack)
                        if (IsNpc(c, MaterialBuyerId)) return;

                    StoreClient npc = CreateMaterialBuyer();
                    if (npc == null) return;
                    mgr.AddClient(npc);
                    // 只提示玩家，绝不自动搬动玩家背包/货架上的任何物品——卖什么由玩家自己摆上柜台后货架决定。
                    try { StoreUIManager.Instance.Notify(Loc.T("npc.buyerArrived")); } catch { }
                    Debug.Log("[DredgeFishing] Tuesday material buyer queued for day " + day);
                }
            }
            catch (Exception e)
            {
                Debug.LogWarning("[DredgeFishing] queue weekly npc failed: " + e.Message);
            }
        }

        private static StoreClient CreateMondayFarmer()
        {
            try
            {
                // 用官方工厂得到完整初始化的顾客（退休水产养殖户的外观、派系、预算、对话等）。
                StoreClient c = StoreClientListSpec.CreateRetiredAquafarmer();
                if (c == null) return null;

                c.identifier = BuyerId;
                // 保留工厂给的本地化名字（退休水产养殖户 / Retired Fish Farmer）。
                // 只卖不买（SELL）：不收购任何东西，收购交给周二的「鱼货与材料收购商」。
                c.clientIntent = StoreClient.ClientIntent.SELL;
                c.isRegularSellDisable = false;
                if (c.clientBuyingTagList != null) c.clientBuyingTagList.Clear();

                // v3.11.51：先上架我方工具，再执行原版上架逻辑（且只在已解锁「水产养殖」时执行）——
                // 原版一次会上架十几件鱼卵/饲料/养殖设备，会把我方 4 件工具挤到柜台后面的库存页，
                // 玩家翻不到就以为没卖科技鱼箱。放在前面可保证它们出现在第一页。
                bool aquacultureUnlocked = IsAquacultureUnlocked();
                try
                {
                    if (c.mainDialogue != null)
                    {
                        Action vanillaStock = c.mainDialogue.endAction;
                        c.mainDialogue.SetEndAction(() =>
                        {
                            OfferToolsOnDialogueEnd();
                            if (!aquacultureUnlocked || vanillaStock == null) return;
                            try
                            {
                                vanillaStock();
                            }
                            catch (Exception e)
                            {
                                Debug.LogWarning("[DredgeFishing] vanilla farmer stock failed: " + e.Message);
                            }
                        });
                    }
                }
                catch { }

                Debug.Log("[DredgeFishing] Monday fish farmer created: " + c.displayName);
                return c;
            }
            catch (Exception e)
            {
                Debug.LogWarning("[DredgeFishing] create Monday fish farmer failed: " + e.Message);
                return null;
            }
        }

        // v3.11.11：不再自动搬运玩家的鱼货/材料。收购商上门时只提示，玩家自己在柜台后货架上
        // 摆放想出售的物品（原版收购界面读取 backInv 中玩家拥有的物品），卖什么完全由玩家决定。

        // 每周二固定上门：只收购鱼与材料（本 mod 的鱼走 DREDGE_FISH_TAG，原版鱼走 FISH_ITEM_TAG，
        // 不出售任何东西（BUY 意图 + isRegularSellDisable + 清空主对话 endAction）。
        private static StoreClient CreateMaterialBuyer()
        {
            try
            {
                // 复用官方工厂拿到完整初始化的顾客（派系 / 外观 / 各类对话字段），再改成只买不卖。
                StoreClient c = StoreClientListSpec.CreateRetiredAquafarmer();
                if (c == null) return null;

                c.identifier = MaterialBuyerId;
                // v3.46：收购商巴洛有了专属基础立绘，并按累计收购的畸变鱼数切换 轻度/中度/重度 畸变立绘。
                int stage = BuyerStage();
                c.displayName = Loc.T(BuyerNameKey(stage));
                c.spriteName = NpcSprites.Buyer;
                if (stage > 0) c.AddTag("df_visit_" + stage);
                c.clientIntent = StoreClient.ClientIntent.BUY;
                c.isRegularSellDisable = true;
                // v3.47.0：素材与旧日封箱都是中级违禁品，巴洛必须显式继续接收。
                c.AcceptingContrabandOverride = true;
                c.noAcceptingContraband = false;

                // 预算：原版普通收购顾客基础 300~1000 + 每天 2 + 畸变阶段加成，再走原版 ApplyBudgetModifier
                // （声望/吸引力加成方式与原版一致）。原型「退休水产养殖户」本身没有预算上限，
                // 必须显式 SetBudget，否则收购商等于无限钱。
                try
                {
                    int day = StoreStation.Instance != null ? StoreStation.Instance.dayCounter : 0;
                    int stageBonus = stage >= 3 ? 300 : (stage == 2 ? 200 : (stage == 1 ? 100 : 0));
                    c.SetBudget(RNG.GetRandomInt(300, 1000) + day * 2 + stageBonus);
                }
                catch (Exception e)
                {
                    Debug.LogWarning("[DredgeFishing] buyer budget setup failed: " + e.Message);
                    try { c.SetBudget(500); } catch { }
                }

                if (c.clientBuyingTagList == null) c.clientBuyingTagList = new List<string>();
                if (!c.clientBuyingTagList.Contains(FishBuyTag))
                    c.clientBuyingTagList.Add(FishBuyTag);
                // v3.44.0：周二收购商还喜欢海底宝箱，收购打开清空后的空箱容器本身（见 IsClientRefusingItem 保护：
                // 箱内还有东西时拒收，避免把玩家的战利品连箱子一起卖掉）。
                if (!c.clientBuyingTagList.Contains(SeaChests.ChestTag))
                    c.clientBuyingTagList.Add(SeaChests.ChestTag);
                // 原本版鱼（FISH_ITEM_TAG）不在 TypeHelper.ALL_TYPES_LIST 里，直接放进标签列表只会让
                // 议价界面无法显示它；改用兴趣回调接收原版鱼，界面「兴趣」就能同时显示「鱼货」和「材料」。
                c.clientBuyingTagList.Remove("FISH_ITEM_TAG");
                if (!c.clientBuyingTagList.Contains(DredgeMaterials.MaterialTag))
                    c.clientBuyingTagList.Add(DredgeMaterials.MaterialTag);
                // v3.47.0：继续收鱼、48 种畸变素材、打开清空的空海底宝箱、旧日封箱（按基础价）；不收成品与典藏。
                c.willAcceptItem = item => item != null && (
                    item.IsTag("FISH_ITEM_TAG") ||
                    SeaChests.IsEmptyChest(item) ||
                    DredgeMaterials.IsMaterial(item) ||
                    item.identifier == DredgeMaterials.OldSealedBoxId);
                if (!c.clientBuyingTagList.Contains("MATERIAL"))
                    c.clientBuyingTagList.Add("MATERIAL");

                // v3.46：每收购一条畸变鱼计数 +1；畸变后依然来当铺消费，但可被原版报警/霰弹枪处理，
                // 被抓或被击毙后永久退场（BuyerGone），原形态的巴洛也不会再出现。
                if (stage >= 1)
                {
                    c.nonShootable = false;
                    c.arrestable = true;
                    c.dismissable = true;
                    c.SetWanted(BuyerReportReward + (stage - 1) * 100);
                    c.shotCountsAsCapture = true;
                    c.reportDegradesFaction = false;
                    c.reportImprovesFaction = true;
                    c.onCaptureAction = () =>
                    {
                        try { TideRoomState.SetBuyerGone(); _tuesdayQueuedDay = -1; } catch { }
                    };
                    try { if (c.mainDialogue != null) c.mainDialogue.endActionDelay = 0f; } catch { }
                }

                // 专属对话：说明身份（只收货不卖货）、规则（自己摆上柜台后货架）、预算有限，
                // 与周一「退休水产养殖户」的出售对话区分开。endAction 清空：此 NPC 不上架任何商品。
                try
                {
                    if (c.mainDialogue != null)
                    {
                        string dn = c.displayName;
                        // v3.46：正常/轻度/中度/重度各用一套独立台词，不再四阶段复用同一段。
                        string linePrefix = stage >= 3 ? "npc.buyerHeavyLine"
                            : (stage == 2 ? "npc.buyerMediumLine"
                            : (stage == 1 ? "npc.buyerLightLine" : "npc.buyerLine"));
                        c.mainDialogue.SetEndAction(() => { });
                        c.mainDialogue.SetText(dn, Loc.T(linePrefix + "1"));
                        Dialogue line2 = c.mainDialogue.NextDialogue();
                        line2.SetText(dn, Loc.T(linePrefix + "2"));
                        Dialogue line3 = line2.NextDialogue();
                        line3.SetText(dn, Loc.T(linePrefix + "3"));
                        line3.SetEndAction(() => { });
                    }
                }
                catch (Exception e)
                {
                    Debug.LogWarning("[DredgeFishing] buyer dialogue setup failed: " + e.Message);
                }

                Debug.Log("[DredgeFishing] Tuesday material buyer created: " + c.displayName +
                          " budget=" + (c.useClientBudget ? c.GetBudget().ToString() : "unlimited"));
                return c;
            }
            catch (Exception e)
            {
                Debug.LogWarning("[DredgeFishing] create Tuesday material buyer failed: " + e.Message);
                return null;
            }
        }

        /// <summary>v3.46：周二收购商收购一条畸变鱼后累计计数；跨过阈值提示玩家他正在畸变。</summary>


        // 周一上门时，科技鱼箱与深海金钥每次各补到一件。鱼竿和套装仍只卖给未拥有的玩家。
        // 工具只此一条获取途径：垃圾场掉落已移除，原版周二来的退休水产养殖户也不再上架我们的工具。
        private static void OfferToolsOnDialogueEnd()
        {
            try
            {
                if (!DredgeFishingMod.Config.enableFarmerShop) return;

                PlayerStore ps = PlayerStore.Instance;
                if (ps == null) return;

                GameGridInventory front = EmporiumEntry.Instance != null
                    ? EmporiumEntry.Instance.frontInvinvElement : null;
                if (front == null) return;

                // 单卖优先且不查玩家持有量。套装里的赠品不计入前台单卖库存。
                if (!FrontHas(front, BasketId, sellerOnly: true)) OfferToCounter(BasketId, Loc.ToolName(ToolData.Basket));
                bool hasRod = ps.IsPlayerOwnThisItem(RodId);

                bool hasKit = ps.IsPlayerOwnThisItem(KitId);
                Debug.Log("[DredgeFishing] Monday farmer dialogue end: hasRod=" + hasRod +
                          " hasKit=" + hasKit + " frontBefore=" + front.childItems.Count);

                if (!hasRod && !FrontHas(front, RodId)) OfferToCounter(RodId, Loc.ToolName(ToolData.Rod));
                if (!hasKit && !FrontHas(front, KitId)) OfferToCounter(KitId, Loc.ToolName(ToolData.Kit));
                // 深海金钥可重复购买（消耗品，开箱会用掉），不判断是否已拥有。
                if (!FrontHas(front, SeaChests.KeyId)) OfferToCounter(SeaChests.KeyId, Loc.T("chest.key.name"));
                foreach (var aquarium in DecorativeAquariums.All)
                    if (!FrontHas(front, aquarium.Id, sellerOnly: true)) OfferToCounter(aquarium.Id, aquarium.Name);

                Debug.Log("[DredgeFishing] Monday farmer dialogue end done: frontAfter=" + front.childItems.Count);
            }
            catch (Exception e)
            {
                Debug.LogWarning("[DredgeFishing] Monday farmer offer failed: " + e.Message);
            }
        }

        private static bool FrontHas(GameGridInventory front, string id, bool sellerOnly = false)
        {
            if (front == null || front.childItems == null) return false;
            foreach (GameItem it in front.childItems)
                if (it != null && it.identifier == id && (!sellerOnly || !GeneralHelper.IsItemOwned(it))) return true;
            return false;
        }

        private static void OfferToCounter(string id, string displayName)
        {
            GameItem item = ItemSpawner.Spawn(id);
            if (item == null)
            {
                Debug.LogWarning("[DredgeFishing] offer failed: ItemSpawner.Spawn returned null for " + id);
                return;
            }

            // Never offer a freshly spawned incomplete kit if the tank could not be placed.
            if (id == KitId)
            {
                EnsureKitTankEmbedded(item);
                GameGridInventory basket = FindKitBasketSlot(item);
                bool complete = false;
                if (basket != null && basket.childItems != null)
                    foreach (GameItem child in basket.childItems)
                        if (child != null && child.identifier == BasketId && child.parentInventory == basket)
                        { complete = true; break; }
                if (!complete)
                {
                    GraphUtils.DestroyIfUnplaced(item, "kit_bundle_missing_tank");
                    Debug.LogWarning("[DredgeFishing] farmer skipped incomplete angler kit");
                    return;
                }
            }

            // 走原版“顾客向玩家出售货物”的正规入口：自动置为非玩家拥有、放入前台、处理满柜/分页。
            bool ok = false;
            try { ok = PlayerStore.Instance.TryAddDirectSellingItemToTable(item, false); }
            catch (Exception e)
            {
                Debug.LogWarning("[DredgeFishing] offer item failed: " + e.Message);
            }

            if (!ok)
            {
                Debug.LogWarning("[DredgeFishing] farmer counter full or offer rejected: " + id);
                return;
            }

            StoreUIManager.Instance.Notify(Loc.T("npc.farmerOffer", displayName));
            Debug.Log("[DredgeFishing] offered to front counter: " + id);
        }
    }

    // DirectoryMaster.Item(string,bool) destroys factory children by design. Postfix runs
    // after cleanup and stable ID/ownership assignment, so our bundled tank survives.
    // EnsureKitTankEmbedded is idempotent and exits while SaveManager.IsDecoding.
    [HarmonyPatch(typeof(DirectoryMaster), "Item", new Type[] { typeof(string), typeof(bool) })]
    internal static class FishingKitAfterDirectoryCreate
    {
        private static void Postfix(string __0, GameItem __result)
        {
            if (__0 == FishingTools.KitId && __result != null && !SaveManager.IsDecoding)
                FishingTools.EnsureKitTankEmbedded(__result);
        }
    }

    // ItemSpawner can return a prebuilt item without calling DirectoryMaster.Item.
    // Normal spawns also hit this, but the grant marker and actual slot make it idempotent.
    [HarmonyPatch(typeof(ItemSpawner), nameof(ItemSpawner.Spawn))]
    internal static class FishingKitAfterSpawnerCreate
    {
        private static void Postfix(string __0, GameItem __result)
        {
            if (__0 == FishingTools.KitId && __result != null && !SaveManager.IsDecoding)
                FishingTools.EnsureKitTankEmbedded(__result);
        }
    }

    // Scope the filter to creation of the night departure menu. Other inventory lookups are unchanged.
    [HarmonyPatch(typeof(ResponseList), nameof(ResponseList.CreateAfterhoursResponse))]
    internal static class NightLoadoutScope
    {
        [ThreadStatic] internal static int Depth;
        private static void Prefix() { Depth++; }
        private static void Finalizer() { if (Depth > 0) Depth--; }
    }

    [HarmonyPatch(typeof(EmporiumEntry), nameof(EmporiumEntry.GetAllOwnedItemsByTag))]
    internal static class NightLoadoutFilter
    {
        private static bool CanTake(GameItem bag)
        {
            if (bag == null) return false;
            if (bag.identifier == FishingTools.BasketId || DecorativeAquariums.IsAquariumId(bag.identifier)) return false;
            if (bag.identifier == FishingTools.KitId) return true;
            // Also cover storage pouches inside another backpack without moving their contents.
            return GraphUtils.FindAllChildrenType<GameItem>(bag,
                child => child != null && (child.identifier == FishingTools.BasketId || DecorativeAquariums.IsAquariumId(child.identifier))).Count == 0;
        }

        private static void Postfix(string __0, ref List<GameItem> __result)
        {
            if (NightLoadoutScope.Depth == 0 || __0 != "BACKPACK_TAG" || __result == null) return;
            __result = __result.FindAll(CanTake);
        }
    }

    // The farmer sells a kit for one price, including its bundled tank.
    // Leave player-owned kits and all other containers on the game's normal valuation path.
    [HarmonyPatch(typeof(GameItem), nameof(GameItem.GetItemMiscValue))]
    internal static class FishingKitSalePrice
    {
        private static void Prefix(GameItem __instance, ref bool withChild)
        {
            if (withChild && __instance != null && __instance.identifier == FishingTools.KitId
                && !GeneralHelper.IsItemOwned(__instance) && __instance.IsTag(FishingTools.KitTankGivenTag))
                withChild = false;
        }
    }

    // v3.11.11：议价界面「兴趣」标签显示——我方鱼货标签没有原版本地化词条，这里映射成「鱼货 / Fish」。
    // v3.44.0：海底宝箱标签同样映射成「宝箱 / Sea Chests」。
    [HarmonyPatch(typeof(TypeHelper), nameof(TypeHelper.GetTypeDisplayName))]
    internal static class BuyerFishTypeDisplayPatch
    {
        private static bool Prefix(string typeConst, ref string __result)
        {
            if (typeConst == FishingTools.FishBuyTag)
            {
                __result = Loc.T("npc.typeFish");
                return false;
            }
            if (typeConst == SeaChests.ChestTag)
            {
                __result = Loc.T("npc.typeChest");
                return false;
            }
            return true;
        }
    }

    // v3.44.0：周二收购商只收「打开清空的空宝箱容器」本身；箱内还有物品时拒收，
    // 避免玩家把没开的宝箱连同里面战利品一起卖掉。
    [HarmonyPatch(typeof(StoreClient), nameof(StoreClient.IsClientRefusingItem))]
    internal static class BuyerChestRefusePatch
    {
        private static bool Prefix(StoreClient __instance, GameItem __0, ref bool __result)
        {
            try
            {
                if (__instance != null && __instance.identifier == FishingTools.MaterialBuyerId
                    && __0 != null && SeaChests.IsSeaChest(__0) && !SeaChests.IsEmptyChest(__0))
                {
                    __result = true;
                    return false;
                }
            }
            catch { }
            return true;
        }
    }
}
