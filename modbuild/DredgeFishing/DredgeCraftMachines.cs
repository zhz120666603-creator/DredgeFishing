using System;
using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using UnityEngine;
using RecipeReq = DredgeFishing.DredgeMaterials.RecipeReq;
using Recipe = DredgeFishing.DredgeMaterials.Recipe;

namespace DredgeFishing
{
    /// <summary>
    /// v3.47.0 三台畸变素材加工机器（旧日军械台 / 腥潮工艺机 / 旧日沉箱机）。
    /// 统一复用萃取机的原版机器窗口：左 6×4 投入格、右 6×4 产出格、中间状态面板；
    /// 每晚最多 1 件，原料齐且产出格可容纳时才扣料。
    /// </summary>
    public static class DredgeCraftMachines
    {
        public const string InputTag = "DREDGE_MACHINE_INPUT_TAG";
        public const string OutputTag = "DREDGE_MACHINE_OUTPUT_TAG";
        public const string InputRole = "dredgeMachineInput";
        public const string OutputRole = "dredgeMachineOutput";
        public const string StatusRole = "dredgeMachineStatus";
        public const string SelectionTag = "DREDGE_MACHINE_REWORK_SELECTION";
        public const string StockTag = "DREDGE_MACHINE_STOCK_SLOT";
        private const string StockRole = "dredgeBoxStock";
        public const int GridW = 6;
        public const int GridH = 4;

        private static readonly Dictionary<string, Recipe[]> _recipes = BuildRecipes();
        private static readonly HashSet<GameItem> _processing = new HashSet<GameItem>();

        private static RecipeReq Spec(string id, int count)
        {
            return new RecipeReq { Id = id, Count = count };
        }

        private static RecipeReq Any(string family, int minTier, int maxTier, int count)
        {
            return new RecipeReq { Family = family, MinTier = minTier, MaxTier = maxTier, Count = count };
        }

        private static RecipeReq Purpose(string group)
        {
            return new RecipeReq { UseGroup = group, Count = 1 };
        }

        private static Dictionary<string, Recipe[]> BuildRecipes()
        {
            Dictionary<string, Recipe[]> map = new Dictionary<string, Recipe[]>(StringComparer.Ordinal);

            map[DredgeMaterials.ArmoryMachineId] = new[]
            {
                new Recipe { ProductId = "dredge_craft_jaw_pistol", Reqs = new[] {
                    Spec("dredge_mat_ex_primal_jawbone", 1), Spec("dredge_mat_ex_gaze_hammerbone", 1),
                    Spec("dredge_mat_jaw_4", 2), Spec("dredge_mat_shell_4", 1) } },
                new Recipe { ProductId = "dredge_craft_gaze_lamp", Reqs = new[] {
                    Spec("dredge_mat_ex_myriad_eyecluster", 1), Spec("dredge_mat_eye_4", 2),
                    Spec("dredge_mat_eye_3", 3), Spec("dredge_mat_scale_3", 2) } },
                new Recipe { ProductId = "dredge_craft_acid_sprayer", Reqs = new[] {
                    Spec("dredge_mat_ex_amorphous_embryo", 1), Spec("dredge_mat_ex_flayed_plate", 1),
                    Spec("dredge_mat_gland_4", 2), Spec("dredge_mat_gland_3", 3), Spec("dredge_mat_shell_3", 2) } },
                new Recipe { ProductId = "dredge_craft_fin_chakram", Reqs = new[] {
                    Spec("dredge_mat_ex_crown_finray", 1), Spec("dredge_mat_ex_shaper_notochord", 1),
                    Spec("dredge_mat_fin_4", 2), Spec("dredge_mat_fin_3", 3), Spec("dredge_mat_tendril_2", 3) } },
                new Recipe { ProductId = "dredge_craft_bone_saw", Reqs = new[] {
                    Spec("dredge_mat_ex_marrow_crown", 1), Spec("dredge_mat_ex_splitjaw_ring", 1),
                    Spec("dredge_mat_jaw_4", 2), Spec("dredge_mat_jaw_3", 2), Spec("dredge_mat_jaw_1", 4) } },
                new Recipe { ProductId = "dredge_craft_tendril_lockpick", Reqs = new[] {
                    Spec("dredge_mat_ex_frost_tendril", 1), Spec("dredge_mat_tendril_4", 2),
                    Spec("dredge_mat_tendril_3", 3), Spec("dredge_mat_eye_2", 2) } }
            };

            map[DredgeMaterials.CurioMachineId] = new[]
            {
                new Recipe { ProductId = "dredge_craft_rainbow_inlay", Reqs = new[] { Any("scale", 2, 4, 3), Any("shell", 1, 4, 2) } },
                new Recipe { ProductId = "dredge_craft_gland_bottle", Reqs = new[] { Any("gland", 2, 4, 2), Any("fin", 2, 4, 2) } },
                new Recipe { ProductId = "dredge_craft_tentacle_specimen", Reqs = new[] { Any("tendril", 2, 4, 2), Any("fossil", 2, 4, 2) } },
                new Recipe { ProductId = "dredge_craft_bone_windchime", Reqs = new[] { Any("jaw", 2, 4, 3), Any("fin", 2, 4, 2) } },
                new Recipe { ProductId = "dredge_craft_multieye_orb", Reqs = new[] { Any("eye", 2, 4, 2), Any("spine", 2, 4, 2) } },
                new Recipe { ProductId = DredgeMaterials.SleeperShieldId, Reqs = new[] {
                    Spec("dredge_mat_ex_sleeper_shieldscale", 1), Spec("dredge_mat_scale_4", 2), Spec("dredge_mat_fossil_4", 1) } },
                new Recipe { ProductId = DredgeMaterials.AbyssCrownId, Reqs = new[] {
                    Spec("dredge_mat_ex_abyss_crownspine", 1), Spec("dredge_mat_eye_4", 1),
                    Spec("dredge_mat_gland_4", 1), Spec("dredge_mat_fossil_4", 1) } }
            };

            map[DredgeMaterials.BoxPressMachineId] = new[]
            {
                new Recipe { ProductId = DredgeMaterials.OldSealedBoxId, SharedMixFamilies = true, MixCount = 8 }
            };
            map[DredgeMaterials.CurioMachineId] = map[DredgeMaterials.CurioMachineId].Concat(new Recipe[] {
                new Recipe { ProductId = "dredge_craft_v2_kaleidoscope", Reworked = true, Reqs = new[] { Purpose("observe"), Purpose("membrane") } },
                new Recipe { ProductId = "dredge_craft_v2_paper_cutter", Reworked = true, Reqs = new[] { Purpose("cut"), Purpose("support") } },
                new Recipe { ProductId = "dredge_craft_v2_line_reel", Reworked = true, Reqs = new[] { Purpose("traction"), Purpose("drive") } },
                new Recipe { ProductId = "dredge_craft_v2_palm_lamp", Reworked = true, Reqs = new[] { Purpose("adhesive"), Purpose("energy") } },
                new Recipe { ProductId = "dredge_craft_v2_doorbell", Reworked = true, Reqs = new[] { Purpose("observe"), Purpose("drive") } },
                new Recipe { ProductId = "dredge_craft_v2_shadow_screen", Reworked = true, Reqs = new[] { Purpose("membrane"), Purpose("support") } },
                new Recipe { ProductId = "dredge_craft_v2_net_clasp", Reworked = true, Reqs = new[] { Purpose("cut"), Purpose("traction") } },
                new Recipe { ProductId = "dredge_craft_v2_rain_bag", Reworked = true, Reqs = new[] { Purpose("adhesive"), Purpose("membrane") } },
                new Recipe { ProductId = "dredge_craft_v2_sleeper_shield", Reworked = true, Reqs = new[] { Spec("dredge_mat_spec_sleeper_shark_ab_1", 1), Spec("dredge_mat_spec_sunfish_ab_1", 1), Spec("dredge_mat_spec_coelacanth_ab_1", 1) } },
                new Recipe { ProductId = "dredge_craft_v2_abyss_crown", Reworked = true, Reqs = new[] { Spec("dredge_mat_spec_crown_of_thorns_ab_1", 1), Spec("dredge_mat_spec_eel_mut_3", 1), Spec("dredge_mat_spec_stargazer_ab_1", 1) } },
            }).ToArray();
            map[DredgeMaterials.ArmoryMachineId] = map[DredgeMaterials.ArmoryMachineId].Concat(new Recipe[] {
                new Recipe { ProductId = "dredge_craft_v2_octomouth_bow", Reworked = true, Reqs = new[] { Spec("dredge_mat_spec_glowing_octopus_ab_1", 1), Spec("dredge_mat_spec_blue_crab_ab_1", 1), Spec("dredge_mat_spec_sawfish_ab_1", 1) } },
                new Recipe { ProductId = "dredge_craft_v2_frost_sprayer", Reworked = true, Reqs = new[] { Spec("dredge_mat_spec_colossal_squid_ab_1", 1), Spec("dredge_mat_spec_barracuda_ab_2", 1), Spec("dredge_mat_spec_rattail_ab_1", 1) } },
                new Recipe { ProductId = "dredge_craft_v2_resonant_saw", Reworked = true, Reqs = new[] { Spec("dredge_mat_spec_conger_eel_ab_1", 1), Spec("dredge_mat_spec_eel_mut_2", 1), Spec("dredge_mat_spec_king_crab_ab_1", 1) } },
                new Recipe { ProductId = "dredge_craft_v2_twin_spear", Reworked = true, Reqs = new[] { Spec("dredge_mat_spec_tilapia_mut_2", 1), Spec("dredge_mat_spec_black_grouper_ab_2", 1), Spec("dredge_mat_spec_blackfin_tuna_ab_1", 1) } },
                new Recipe { ProductId = "dredge_craft_v2_living_lockpick", Reworked = true, Reqs = new[] { Spec("dredge_mat_spec_blue_crab_ab_1", 1), Spec("dredge_mat_spec_scarlet_prawn_ab_1", 1), Spec("dredge_mat_spec_volcano_snail_ab_1", 1) } },
                new Recipe { ProductId = "dredge_craft_v2_eye_probe", Reworked = true, Reqs = new[] { Spec("dredge_mat_spec_tilapia_mut_3", 1), Spec("dredge_mat_spec_black_sea_bass_ab_1", 1), Spec("dredge_mat_spec_icefish_ab_3", 1) } },
            }).ToArray();
            map[DredgeMaterials.BoxPressMachineId] = map[DredgeMaterials.BoxPressMachineId].Concat(new[] { new Recipe { ProductId = DredgeMaterials.OldSealedBoxId, Reworked = true, ReworkedMix = true, SharedMixFamilies = true, MixCount = 8 } }).ToArray();
            return map;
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

        public static bool FindGrids(GameItem machine, out GameGridInventory input, out GameGridInventory output)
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
                            if (g.IsTag(InputTag)) input = g;
                            else if (g.IsTag(OutputTag)) output = g;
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
                            if (p.role == InputRole && input == null) input = g;
                            else if (p.role == OutputRole && output == null) output = g;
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
                            if (w == GridW && h == GridH)
                            {
                                if (input == null) input = g;
                                else if (output == null) output = g;
                            }
                        }
                    }
                }
                if (input != null) { try { input.EnableTag(InputTag); } catch { } }
                if (output != null) { try { output.EnableTag(OutputTag); } catch { } }
            }
            catch { }
            return input != null && output != null;
        }

        private static void EnsureWindow(GameItem machine)
        {
            if (machine == null) return;
            GameGridInventory input, output;
            if (machine.contentWindow != null && FindGrids(machine, out input, out output)) return;
            try
            {
                GameGridInventory inGrid = new GameGridInventory(machine.identifier == DredgeMaterials.BoxPressMachineId ? GridW : 9, GridH).SetMachineryStyle();
                inGrid.EnableTag(InputTag);
                GameGridInventory outGrid = new GameGridInventory(GridW, GridH).SetMachineryStyle();
                outGrid.EnableTag(OutputTag);

                MachineryPanel inputPanel = MachineHelper.Panel(Loc.T("machine.panel.input"), inGrid, InputRole);
                MachineryPanel outputPanel = MachineHelper.Panel(Loc.T("machine.panel.output"), outGrid, OutputRole);

                MachineryText statusMain = new MachineryText(Loc.T("machine.status.idle"), 6, uppercase: false);
                MachineryProgressBar statusBar = new MachineryProgressBar(0f, 96);
                MachineryText statusSub = new MachineryText(Loc.T("machine.status.tipIdle"), 6, uppercase: false);
                MachineryStack statusStack = MachineryStack.Vertical(statusMain, statusBar, statusSub);
                MachineryPanel statusPanel = MachineHelper.Panel(Loc.T("machine.panel.status"), statusStack, StatusRole);

                PixelWindow window = MachineHelper.CreateMachineryWindow(true, inputPanel, outputPanel, statusPanel);
                DredgeMaterials.MachineDef def = DredgeMaterials.MachineOf(machine.identifier);
                string slug = def != null ? def.Slug : "armory";
                try { window.SetTitle(Loc.T("machine.title." + slug)); } catch { }
                try
                {
                    window.openCallback = (Action)Delegate.Combine(window.openCallback, (Action)(() =>
                    {
                        try { RefreshStatus(machine); } catch { }
                    }));
                }
                catch { }
                machine.SetContentWindow(window);
            }
            catch (Exception e)
            {
                Debug.LogWarning("[DredgeFishing] build machine window failed: " + e.Message);
            }
        }

        public static bool ApplyMachineState(GameItem machine)
        {
            if (machine == null) return false;
            try
            {
                string id = machine.identifier ?? "";
                var definition = DredgeMaterials.MachineOf(id);
                if (definition == null) return false;
                machine.unitValue = definition.Value;
                EnsureWindow(machine);
                GameGridInventory input, output;
                if (!FindGrids(machine, out input, out output)) return false;
                // Only expand old 6×4 input grids; coordinate positions and output storage are preserved.
                if (id != DredgeMaterials.BoxPressMachineId && input.inventoryShape != null && input.inventoryShape.width < 9)
                    input.SetShape(9, Math.Max(4, input.inventoryShape.height));
                EnsureReworkControls(machine);
                EnsureStockSlots(machine);

                try { machine.EnableTag("IS_OWNED_TAG"); } catch { }
                try { machine.EnableTag("IMPORTANT_TAG"); } catch { }
                try { machine.EnableTag("CONTAINER_TAG"); } catch { }
                try { ContainerHelper.AddContainerTooltipTag(machine); } catch { }

                input.mayInventoryAddItemFunc = (GameItem it, GameInventory inv) =>
                    it != null && GeneralHelper.IsItemOwned(it) && DredgeMaterials.IsMaterial(it);
                output.mayInventoryAddItemFunc = (GameItem it, GameInventory inv) => false;

                Action<GameItem, GameInventory, SlotMarker> onChanged = (GameItem it, GameInventory inv, SlotMarker slot) =>
                {
                    if (!_processing.Contains(machine)) RefreshStatus(machine);
                };
                input.onSlotAddItemEndFunc = onChanged;
                input.onSlotRemoveItemEndFunc = onChanged;
                output.onSlotAddItemEndFunc = onChanged;
                output.onSlotRemoveItemEndFunc = onChanged;
                foreach (var stock in StockSlots(machine))
                {
                    stock.mayInventoryAddItemFunc = (GameItem it, GameInventory inv) =>
                        it != null && GeneralHelper.IsItemOwned(it) && DredgeMaterials.IsMaterial(it);
                    stock.onSlotAddItemEndFunc = onChanged;
                    stock.onSlotRemoveItemEndFunc = onChanged;
                }

                machine.onCycleEndSlotItemFunc = (GameItem self, GameInventory inv, SlotMarker slot) =>
                {
                    try { ProcessNight(self != null ? self : machine); }
                    catch (Exception ex) { Debug.LogWarning("[DredgeFishing] machine night cycle failed: " + ex.Message); }
                };

                RefreshStatus(machine);
                return true;
            }
            catch (Exception e)
            {
                Debug.LogWarning("[DredgeFishing] apply machine state failed: " + e.Message);
                return false;
            }
        }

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
                    if (DredgeMaterials.MachineOf(it.identifier) != null) ApplyMachineState(it);
                }
            }
            catch { }
        }

        private static List<GameSlotInventory> StockSlots(GameItem machine)
        {
            var all = GraphUtils.FindChildrenType<GameSlotInventory>(machine);
            return all == null ? new List<GameSlotInventory>() :
                all.Where(slot => slot != null && slot.IsTag(StockTag)).ToList();
        }

        // Append stock storage after existing input and output, preserving saved storage indices.
        private static void EnsureStockSlots(GameItem machine)
        {
            if (machine.identifier != DredgeMaterials.BoxPressMachineId) return;
            var row = machine.contentWindow?.childElement as MachineryPanelRow;
            if (row == null || row.GetPanel(StockRole) != null || StockSlots(machine).Count > 0) return;
            MachineryTabs tabs = new MachineryTabs();
            for (int i = 0; i < 8; i++)
            {
                var slot = new GameSlotInventory(4, 4).SetMachineryStyle();
                slot.EnableTag(StockTag);
                tabs.AddTab((i + 1).ToString(), MachineHelper.WrapInIntake(slot));
            }
            row.Add(MachineHelper.Panel(Loc.T("machine.rework.stock"), tabs, StockRole, false));
        }

        private static string Selection(GameItem machine)
        {
            try { return machine.IsTag(SelectionTag) ? machine.GetTagReadonly(SelectionTag).GetString() : ""; }
            catch { return ""; }
        }

        private static void CycleSelection(GameItem machine, MachineryButton button)
        {
            var list = _recipes[machine.identifier].Where(r => r.Reworked).ToList();
            string selected = Selection(machine);
            int at = list.FindIndex(r => r.ProductId == selected) + 1;
            string next = at < list.Count ? list[at].ProductId : "";
            machine.ModifyTag(SelectionTag, t => { t.Enable().SetString(next); });
            button.SetText(string.IsNullOrEmpty(next) ? Loc.T("machine.rework.legacy") : ProductName(next));
            button.SetDescription(Loc.T("machine.rework.selectHint") + "\n" + SelectedRequirements(machine));
            RefreshStatus(machine);
        }

        private static void EnsureReworkControls(GameItem machine)
        {
            var row = machine.contentWindow?.childElement as MachineryPanelRow;
            var stack = row?.GetPanel(StatusRole)?.content as MachineryStack;
            if (stack == null) return;
            var button = stack.elements.OfType<MachineryButton>().FirstOrDefault();
            if (button == null) { button = new MachineryButton("", null, 110, 20); stack.Add(button); }
            string selected = Selection(machine);
            button.SetText(string.IsNullOrEmpty(selected) ? Loc.T("machine.rework.legacy") : ProductName(selected));
            button.SetDescription(Loc.T("machine.rework.selectHint") + "\n" + SelectedRequirements(machine));
            var captured = button;
            button.SetCallback(() => CycleSelection(machine, captured));
            if (machine.identifier == DredgeMaterials.BoxPressMachineId)
            {
                var withdraw = stack.elements.OfType<MachineryButton>().Skip(1).FirstOrDefault();
                if (withdraw == null) { withdraw = new MachineryButton("", null, 110, 20); stack.Add(withdraw); }
                withdraw.SetText(Loc.T("machine.rework.withdraw"));
                withdraw.SetDescription(Loc.T("machine.rework.withdrawHint"));
                withdraw.SetCallback(() => WithdrawMaterials(machine));
            }
        }

        private static void WithdrawMaterials(GameItem machine)
        {
            if (machine == null || !_processing.Add(machine)) return;
            int moved = 0;
            try
            {
                if (!FindGrids(machine, out GameGridInventory input, out GameGridInventory output)) return;
                // Return only actual owned, removable materials. A full bag leaves remaining items in place.
                foreach (GameItem it in InputItems(machine, input))
                    if (DredgeMaterials.TryAddToPlayerBag(it)) moved++;
                StoreUIManager.Instance.Notify(Loc.T("machine.rework.withdrawResult", moved));
            }
            catch (Exception e) { Debug.LogWarning("[DredgeFishing] withdraw materials failed: " + e.Message); }
            finally { _processing.Remove(machine); RefreshStatus(machine); }
        }

        internal static bool IsProtectedMachine(GameItem machine)
        {
            if (machine == null) return false;
            string id = machine.identifier;
            return id == DredgeMaterials.ArmoryMachineId || id == DredgeMaterials.CurioMachineId ||
                id == DredgeMaterials.BoxPressMachineId;
        }

        internal static bool CanDismantle(GameItem tool, GameItem machine)
        {
            try
            {
                if (!IsProtectedMachine(machine) || tool == null || !tool.IsID("welder") ||
                    machine.parentInventory == null || tool.parentInventory == null ||
                    !GeneralHelper.IsItemOwned(tool, machine) || !machine.MayRemove() ||
                    !tool.MayRemove() || GeneralHelper.IsItemLocked(machine) || ItemPinHelper.IsPinned(machine) ||
                    GeneralHelper.IsItemLocked(tool) || !EmporiumEntry.Instance.GetAllOwnedItems().Contains(machine) ||
                    !EmporiumEntry.Instance.GetAllOwnedItems().Contains(tool) || _processing.Contains(machine)) return false;
                for (GameItem parent = GraphUtils.FindParentType<GameItem>(tool); parent != null;
                    parent = GraphUtils.FindParentType<GameItem>(parent))
                    if (ReferenceEquals(parent, machine)) return false;
                return true;
            }
            catch { return false; }
        }

        private sealed class EvacuationMove
        {
            internal GameItem Item;
            internal GameInventory Source;
            internal GridShape Original;
            internal GameGridInventory Bag;
            internal GridShape Destination;
            internal int Count;
        }

        private static List<GameInventory> MachineStores(GameItem machine)
        {
            // Fail closed if the original machine window is not ready.
            if (!FindGrids(machine, out GameGridInventory input, out GameGridInventory output)) return null;
            var list = new List<GameInventory> { input, output };
            list.AddRange(StockSlots(machine));
            // Protect extra direct storage added by a compatible mod as well.
            var all = GraphUtils.FindChildrenType<GameInventory>(machine);
            if (all != null)
                list.AddRange(all.Where(inv => inv != null &&
                    ReferenceEquals(GraphUtils.FindParentType<GameItem>(inv), machine)));
            return list.Where(inv => inv != null).Distinct().ToList();
        }

        private static bool FindEvacuationSlot(GameItem item, GameGridInventory bag,
            List<EvacuationMove> reserved, out GridShape destination)
        {
            destination = null;
            if (bag?.inventoryShape == null || item?.modifiedShape == null) return false;
            // No stacking or splitting: retain reference identity and exact original slot for rollback.
            GridShape bounds = bag.inventoryShape;
            var baseShape = new GridShapeBuilder(item.modifiedShape);
            for (int flip = 0; flip < 2; flip++)
            for (int rotation = 0; rotation < 4; rotation++)
            for (int y = bounds.minY; y <= bounds.maxY; y++)
            for (int x = bounds.minX; x <= bounds.maxX; x++)
            {
                GridShape shape = new GridShapeBuilder(baseShape).SetTransform(x, y, flip != 0, rotation);
                if (!shape.FullyIntersects(bounds, (cell, slot) => cell != 1 || slot == 0)) continue;
                if (reserved.Any(move => ReferenceEquals(move.Bag, bag) && shape.Intersects(move.Destination))) continue;
                var marker = bag.TryInventorySlot(item, item.unitCount, shape);
                if (marker == null || !ReferenceEquals(marker.inventory, bag) || marker.targetItem != null ||
                    marker.numTransfer < item.unitCount || !marker.IsValid()) continue;
                destination = shape;
                return true;
            }
            return false;
        }

        private static bool PlanEvacuation(GameItem machine, out List<EvacuationMove> plan)
        {
            plan = new List<EvacuationMove>();
            var stores = MachineStores(machine);
            if (stores == null) return false;
            var emp = EmporiumEntry.Instance;
            if (emp == null) return false;
            var bags = new[] { emp.invElement, emp.backInvinvElement }.Where(g => g != null).Distinct().ToList();
            var items = stores.SelectMany(inv => inv.childItems ?? new List<GameItem>()).Where(it => it != null)
                .Distinct().OrderByDescending(it => it.modifiedShape != null ? it.modifiedShape.width * it.modifiedShape.height : 0).ToList();
            foreach (var item in items)
            {
                if (!GeneralHelper.IsItemOwned(item) || GeneralHelper.IsItemLocked(item) || ItemPinHelper.IsPinned(item) ||
                    !item.MayRemove() || item.MaxNumRemove() < item.unitCount || item.modifiedShape == null ||
                    item.parentInventory == null || item.unitCount < 1) return false;
                bool found = false;
                foreach (var bag in bags)
                {
                    if (!FindEvacuationSlot(item, bag, plan, out GridShape shape)) continue;
                    plan.Add(new EvacuationMove { Item = item, Source = item.parentInventory,
                        Original = new GridShapeBuilder(item.modifiedShape).Clone(), Bag = bag,
                        Destination = shape, Count = item.unitCount });
                    found = true;
                    break;
                }
                if (!found) return false;
            }
            return true;
        }

        private static void RollbackEvacuation(List<EvacuationMove> moves)
        {
            for (int i = moves.Count - 1; i >= 0; i--)
            {
                var move = moves[i];
                try
                {
                    if (ReferenceEquals(move.Item.parentInventory, move.Source)) continue;
                    if (move.Item.parentInventory != null && !move.Item.parentInventory.Expel(move.Item)) continue;
                    if (move.Item.parentInventory != null) continue;
                    move.Item.modifiedShape = new GridShapeBuilder(move.Original).Clone();
                    if (!move.Source.UncheckedAccept(move.Item))
                    {
                        // If another mod unexpectedly invalidated the original slot, prefer a bag over loss.
                        if (move.Item.parentInventory == null) DredgeMaterials.TryAddToPlayerBag(move.Item);
                        Debug.LogWarning("[DredgeFishing] dismantle rollback: original slot refused " + move.Item.identifier);
                    }
                }
                catch (Exception e)
                {
                    Debug.LogWarning("[DredgeFishing] dismantle rollback failed: " + e.Message);
                    try { if (move.Item.parentInventory == null) DredgeMaterials.TryAddToPlayerBag(move.Item); } catch { }
                }
            }
        }

        internal static bool EvacuateForDismantle(GameItem machine)
        {
            if (!IsProtectedMachine(machine) || !_processing.Add(machine)) return false;
            var attempted = new List<EvacuationMove>();
            bool complete = false;
            try
            {
                if (!PlanEvacuation(machine, out List<EvacuationMove> plan)) return false;
                foreach (var move in plan)
                {
                    // Revalidate after each actual move; do not reuse a stale SlotMarker.
                    var slot = move.Bag.TryInventorySlot(move.Item, move.Count, move.Destination);
                    if (slot == null || !ReferenceEquals(slot.inventory, move.Bag) || slot.targetItem != null ||
                        slot.numTransfer < move.Count || !ReferenceEquals(move.Item.parentInventory, move.Source))
                        return false;
                    attempted.Add(move);
                    if (slot.TryAcceptOnce(move.Count) != move.Count ||
                        !ReferenceEquals(move.Item.parentInventory, move.Bag) ||
                        move.Item.unitCount != move.Count) return false;
                }
                var stores = MachineStores(machine);
                // Absolutely never let the native destroy run with any child left inside.
                if (stores == null || stores.Any(inv => inv.childItems != null && inv.childItems.Any(it => it != null)))
                    return false;
                complete = true;
                return true;
            }
            catch (Exception e)
            {
                Debug.LogWarning("[DredgeFishing] dismantle evacuation failed: " + e.Message);
                return false;
            }
            finally
            {
                if (!complete) RollbackEvacuation(attempted);
                _processing.Remove(machine);
                RefreshStatus(machine);
            }
        }

        private static string SelectedRequirements(GameItem machine)
        {
            string id = Selection(machine);
            if (string.IsNullOrEmpty(id) || !_recipes.TryGetValue(machine.identifier, out var list))
                return Loc.T("machine.rework.selectHint");
            var recipe = list.FirstOrDefault(r => r.Reworked && r.ProductId == id);
            if (recipe == null) return "";
            if (recipe.ReworkedMix) return Loc.T("machine.rework.mixHint");
            return string.Join(" + ", recipe.Reqs.Select(req =>
                !string.IsNullOrEmpty(req.Id) ? Loc.T("item." + req.Id + ".name") :
                Loc.T("machine.use." + req.UseGroup)));
        }

        private static bool EligibleMaterial(GameItem it)
        {
            // Locked/pinned/otherwise unremovable items must never be consumed for a recipe.
            return it != null && DredgeMaterials.IsMaterial(it) && GeneralHelper.IsItemOwned(it) &&
                !GeneralHelper.IsItemLocked(it) && !ItemPinHelper.IsPinned(it) && it.MayRemove();
        }

        private static List<GameItem> InputItems(GameItem machine, GameGridInventory grid)
        {
            List<GameItem> list = new List<GameItem>();
            if (grid != null && grid.childItems != null)
                list.AddRange(grid.childItems.Where(EligibleMaterial));
            foreach (var slot in StockSlots(machine))
                if (EligibleMaterial(slot.childItem)) list.Add(slot.childItem);
            return list;
        }

        // 同价按实际格位排序。childItems 是插入顺序，且会被原版的空位搜索重新排序。
        private static int GridOrder(GameItem item)
        {
            GridShape shape = item.modifiedShape;
            return shape == null ? int.MaxValue : shape.minY * GridW + shape.minX;
        }

        private static bool ReqMatches(RecipeReq req, DredgeMaterials.MaterialDef def)
        {
            if (req == null || def == null) return false;
            if (!string.IsNullOrEmpty(req.Id)) return def.Id == req.Id;
            if (!string.IsNullOrEmpty(req.UseGroup)) return DredgeMaterials.UseGroupOf(def) == req.UseGroup;
            if (def.Exclusive) return false;
            if (!string.Equals(def.Family, req.Family, StringComparison.Ordinal)) return false;
            return def.Tier >= req.MinTier && def.Tier <= req.MaxTier;
        }

        private static bool TryMatchRecipe(List<GameItem> items, Recipe recipe, out List<GameItem> consume)
        {
            consume = new List<GameItem>();
            if (recipe == null || items == null || items.Count == 0) return false;
            if (recipe.SharedMixFamilies)
            {
                List<GameItem> candidates = items.Where(it =>
                {
                    DredgeMaterials.MaterialDef d = DredgeMaterials.MaterialOf(it);
                    if (d == null) return false;
                    return recipe.ReworkedMix
                        ? d.Value <= 50 && !string.IsNullOrEmpty(DredgeMaterials.UseGroupOf(d))
                        : !d.Exclusive && d.Tier >= 1 && d.Tier <= 2;
                }).OrderBy(it => DredgeMaterials.MaterialOf(it).Value)
                  .ThenBy(GridOrder).ToList();
                if (candidates.Count < recipe.MixCount) return false;
                // 先取前 8 件；若恰好全属同一族（例如前 8 件都是最便宜的鳞片，第 9 件才是另一族），
                // 把最后一件换成最便宜的另一族素材，保证至少 2 个形态族参与。
                List<GameItem> picked = candidates.Take(recipe.MixCount).ToList();
                HashSet<string> pickedFams = new HashSet<string>(StringComparer.Ordinal);
                for (int i = 0; i < picked.Count; i++)
                {
                    DredgeMaterials.MaterialDef d = DredgeMaterials.MaterialOf(picked[i]);
                    if (d != null) pickedFams.Add(recipe.ReworkedMix ? DredgeMaterials.UseGroupOf(d) : d.Family);
                }
                if (pickedFams.Count < 2)
                {
                    string firstFam = "";
                    DredgeMaterials.MaterialDef pd = DredgeMaterials.MaterialOf(picked[0]);
                    if (pd != null) firstFam = recipe.ReworkedMix ? DredgeMaterials.UseGroupOf(pd) : pd.Family ?? "";
                    GameItem other = null;
                    for (int i = recipe.MixCount; i < candidates.Count; i++)
                    {
                        DredgeMaterials.MaterialDef od = DredgeMaterials.MaterialOf(candidates[i]);
                        if (od != null && !string.Equals(recipe.ReworkedMix ? DredgeMaterials.UseGroupOf(od) : od.Family, firstFam, StringComparison.Ordinal)) { other = candidates[i]; break; }
                    }
                    if (other == null) return false;
                    picked[picked.Count - 1] = other;
                }
                consume = picked;
                return true;
            }

            List<GameItem> remaining = new List<GameItem>(items);
            List<GameItem> chosen = new List<GameItem>();
            for (int r = 0; r < recipe.Reqs.Length; r++)
            {
                RecipeReq req = recipe.Reqs[r];
                List<GameItem> candidates = remaining.Where(it => ReqMatches(req, DredgeMaterials.MaterialOf(it)))
                    .OrderBy(it => DredgeMaterials.MaterialOf(it).Value)
                    .ThenBy(GridOrder).ToList();
                if (candidates.Count < req.Count) return false;
                for (int k = 0; k < req.Count; k++)
                {
                    GameItem picked = candidates[k];
                    chosen.Add(picked);
                    remaining.Remove(picked);
                }
            }
            consume = chosen;
            return true;
        }

        private static Recipe FindMatch(GameItem machine, List<GameItem> items, out List<GameItem> consume)
        {
            consume = null;
            string mid = machine != null ? machine.identifier : null;
            if (string.IsNullOrEmpty(mid) || !_recipes.TryGetValue(mid, out Recipe[] list) || list == null) return null;
            string selected = Selection(machine);
            for (int i = 0; i < list.Length; i++)
            {
                if (list[i].Reworked != !string.IsNullOrEmpty(selected)) continue;
                if (list[i].Reworked && list[i].ProductId != selected) continue;
                List<GameItem> c;
                if (TryMatchRecipe(items, list[i], out c))
                {
                    consume = c;
                    return list[i];
                }
            }
            return null;
        }

        internal static int ReworkBoxCurioValue(string productId)
        {
            Recipe recipe = _recipes[DredgeMaterials.CurioMachineId].FirstOrDefault(r => r.Reworked && r.ProductId == productId);
            if (recipe?.Reqs == null || recipe.Reqs.Length != 2) return 0;
            int price = 48;
            foreach (var req in recipe.Reqs)
            {
                var candidates = DredgeMaterials.DedicatedMaterials.Where(m => m.UseGroup == req.UseGroup && m.Value >= 12 && m.Value <= 39).ToArray();
                if (candidates.Length == 0) return 0;
                price += candidates[UnityEngine.Random.Range(0, candidates.Length)].Value;
            }
            return price;
        }

        private static string ProductName(string productId)
        {
            if (productId == DredgeMaterials.OldSealedBoxId) return Loc.T("item." + DredgeMaterials.OldSealedBoxId + ".name");
            return Loc.T("item." + productId + ".name");
        }

        // 只检查几何空位，不生成临时物品，也不改变输出格的手动放入限制。
        private static bool FitsOutput(GameGridInventory output, string id)
        {
            if (output?.inventoryShape == null || output.childItems == null ||
                !DredgeMaterials.TryGetFootprint(id, out int w, out int h, out string mask)) return false;
            GridShape grid = output.inventoryShape;
            GridShapeBuilder probe = new GridShapeBuilder(w, h).SetData(mask, w);
            // 当前所有产物为矩形，只需检查横竖两个方向。
            for (int rotation = 0; rotation < (w == h ? 1 : 2); rotation++)
            {
                int width = rotation == 0 ? w : h, height = rotation == 0 ? h : w;
                for (int y = grid.minY; y <= grid.maxY - height + 1; y++)
                for (int x = grid.minX; x <= grid.maxX - width + 1; x++)
                {
                    GridShape candidate = probe.SetTransform(x, y, false, rotation);
                    if (!candidate.FullyIntersects(grid, (cell, slot) => cell != 1 || slot == 0)) continue;
                    bool blocked = false;
                    foreach (GameItem other in output.childItems)
                        if (other?.modifiedShape != null && candidate.Intersects(other.modifiedShape))
                        { blocked = true; break; }
                    if (!blocked) return true;
                }
            }
            return false;
        }

        public static bool ProcessNight(GameItem machine)
        {
            if (machine == null || !_processing.Add(machine)) return false;
            try { return ProcessBatch(machine); }
            finally
            {
                // 入库和逐件扣料都会触发格子回调，整批结束后再统一刷新一次。
                _processing.Remove(machine);
                RefreshStatus(machine);
            }
        }

        private static bool ProcessBatch(GameItem machine)
        {
            GameGridInventory input, output;
            if (!FindGrids(machine, out input, out output)) return false;
            List<GameItem> items = InputItems(machine, input);
            if (items.Count == 0) return false;
            List<GameItem> consume;
            Recipe recipe = FindMatch(machine, items, out consume);
            if (recipe == null || consume == null || consume.Count == 0) return false;
            if (!FitsOutput(output, recipe.ProductId)) return false;

            // Recheck ownership, lock and remove permissions before creating the reward.
            if (consume.Any(it => !EligibleMaterial(it))) return false;
            GameItem product;
            if (recipe.ProductId == DredgeMaterials.OldSealedBoxId)
            {
                product = DredgeMaterials.CreateOldSealedBox();
                if (product != null && recipe.Reworked)
                {
                    product.EnableTag(DredgeMaterials.ReworkBoxTag);
                    DredgeMaterials.SetReworkBoxValue(product, consume.Sum(it => DredgeMaterials.MaterialOf(it).Value));
                }
            }
            else if (recipe.Reworked)
            {
                var def = DredgeMaterials.CraftedOf(recipe.ProductId);
                int value = def.DynamicPrice ? consume.Sum(it => DredgeMaterials.MaterialOf(it).Value) + 48 : def.Value;
                product = DredgeMaterials.CreateReworkedCrafted(recipe.ProductId, value);
            }
            else product = DredgeMaterials.CreateCrafted(recipe.ProductId);
            if (product == null) return false;

            bool placed = false;
            var previousRule = output.mayInventoryAddItemFunc;
            try
            {
                output.mayInventoryAddItemFunc = (it, inv) => ReferenceEquals(it, product);
                SlotMarker slot = output.TryFindOneValidInventorySlot(product, false);
                if (slot != null && ReferenceEquals(slot.inventory, output) && slot.IsValid())
                    placed = slot.TryAcceptOnce(1) == 1 && ReferenceEquals(product.parentInventory, output);
            }
            finally
            {
                output.mayInventoryAddItemFunc = previousRule;
                if (!placed) product.Destroy();
            }
            if (!placed) return false;
            for (int i = 0; i < consume.Count; i++)
            {
                try { consume[i].Destroy(); }
                catch (Exception e) { Debug.LogWarning("[DredgeFishing] machine input removal: " + e.Message); }
            }
            try { AudioManager.Instance.Play2("click_vintage"); } catch { }
            return true;
        }

        private static bool FindStatusWidgets(GameItem machine, out MachineryText main, out MachineryText sub, out MachineryProgressBar bar)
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
                    if (p == null || p.role != StatusRole) continue;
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

        public static void RefreshStatus(GameItem machine)
        {
            if (machine == null) return;
            try
            {
                GameGridInventory input, output;
                FindGrids(machine, out input, out output);
                List<GameItem> items = InputItems(machine, input);
                MachineryText main, sub; MachineryProgressBar bar;
                if (!FindStatusWidgets(machine, out main, out sub, out bar)) return;
                if (items.Count == 0)
                {
                    main.SetText(Loc.T("machine.status.idle"));
                    main.SetColor(MachineryStyle.BODY_TEXT);
                    sub.SetText(string.IsNullOrEmpty(Selection(machine)) ? Loc.T("machine.rework.selectHint") : SelectedRequirements(machine));
                    bar.SetValue(0f);
                    bar.SetColor(MachineryStyle.PROGRESS_FILL);
                    return;
                }
                List<GameItem> consume;
                Recipe recipe = FindMatch(machine, items, out consume);
                if (recipe != null)
                {
                    if (!FitsOutput(output, recipe.ProductId))
                    {
                        main.SetText(Loc.T("machine.status.full"));
                        main.SetColor(MachineryStyle.PROGRESS_FILL_WARNING);
                        sub.SetText(Loc.T("machine.status.clear", ProductName(recipe.ProductId)));
                        bar.SetValue(0f);
                        bar.SetColor(MachineryStyle.PROGRESS_FILL_WARNING);
                        return;
                    }
                    main.SetText(Loc.T("machine.status.ready", ProductName(recipe.ProductId)));
                    main.SetColor(MachineryStyle.PROGRESS_FILL);
                    if (recipe.Reworked && recipe.ProductId != DredgeMaterials.OldSealedBoxId)
                    {
                        var def = DredgeMaterials.CraftedOf(recipe.ProductId);
                        int price = def.DynamicPrice ? consume.Sum(it => DredgeMaterials.MaterialOf(it).Value) + 48 : def.Value;
                        sub.SetText(Loc.T("machine.rework.readyValue", consume.Count, price));
                    }
                    else if (recipe.Reworked && recipe.ProductId == DredgeMaterials.OldSealedBoxId)
                        sub.SetText(Loc.T("machine.rework.readyValue", consume.Count, consume.Sum(it => DredgeMaterials.MaterialOf(it).Value)));
                    else sub.SetText(Loc.T("machine.status.readySub", consume != null ? consume.Count : 0));
                    bar.SetValue(1f);
                    bar.SetColor(MachineryStyle.PROGRESS_FILL);
                }
                else
                {
                    main.SetText(Loc.T("machine.status.need"));
                    main.SetColor(MachineryStyle.PROGRESS_FILL_WARNING);
                    sub.SetText(string.IsNullOrEmpty(Selection(machine)) ? Loc.T("machine.status.have", items.Count) : SelectedRequirements(machine));
                    bar.SetValue(0.25f);
                    bar.SetColor(MachineryStyle.PROGRESS_FILL_WARNING);
                }
            }
            catch (Exception e) { Debug.LogWarning("[DredgeFishing] refresh machine status failed: " + e.Message); }
        }
    }

    // A third-party broken/structural tag must not bypass evacuation via the welder's earlier callbacks.
    [HarmonyPatch(typeof(MachineBrokenHelper), nameof(MachineBrokenHelper.OnWelderUsed))]
    internal static class DredgeMachineBrokenWelderGuard
    {
        private static bool Prefix(GameItem machine) => !DredgeCraftMachines.IsProtectedMachine(machine);
    }

    [HarmonyPatch(typeof(RuinedMachineHelper), nameof(RuinedMachineHelper.OnWelderUsed))]
    internal static class DredgeMachineStructuralWelderGuard
    {
        private static bool Prefix(GameItem panel) => !DredgeCraftMachines.IsProtectedMachine(panel);
    }

    // Explicit native welder interaction only; never patch generic Destroy or save cleanup.
    [HarmonyPatch(typeof(RuinedMachineHelper), nameof(RuinedMachineHelper.CanDismantleWith))]
    internal static class DredgeMachineDismantleEligibilityPatch
    {
        private static void Postfix(GameItem tool, GameItem machine, ref bool __result)
        {
            if (DredgeCraftMachines.IsProtectedMachine(machine))
                __result = DredgeCraftMachines.CanDismantle(tool, machine);
        }
    }

    [HarmonyPatch(typeof(RuinedMachineHelper), nameof(RuinedMachineHelper.RequestDismantle))]
    internal static class DredgeMachineDismantleRequestPatch
    {
        private static bool Prefix(GameItem machine, GameItem tool)
        {
            if (!DredgeCraftMachines.IsProtectedMachine(machine)) return true;
            if (!DredgeCraftMachines.CanDismantle(tool, machine)) return false;
            GenericConfirmationUIManager.Instance.OpenPanel(Loc.T("machine.rework.dismantleConfirm"),
                LocHelper.GetLocalizedMainMenu("yes"), LocHelper.GetLocalizedMainMenu("no"),
                () =>
                {
                    GenericConfirmationUIManager.Instance.ClosePanel();
                    RuinedMachineHelper.Dismantle(machine, tool);
                },
                () => GenericConfirmationUIManager.Instance.ClosePanel());
            return false;
        }
    }

    [HarmonyPatch(typeof(RuinedMachineHelper), nameof(RuinedMachineHelper.Dismantle))]
    internal static class DredgeMachineDismantleCommitPatch
    {
        private static bool Prefix(GameItem machine, GameItem tool)
        {
            if (!DredgeCraftMachines.IsProtectedMachine(machine)) return true;
            if (!DredgeCraftMachines.CanDismantle(tool, machine)) return false;
            if (!DredgeCraftMachines.EvacuateForDismantle(machine))
            {
                StoreUIManager.Instance.Notify(Loc.T("machine.rework.dismantleBlocked"));
                return false;
            }
            StoreUIManager.Instance.Notify(Loc.T("machine.rework.dismantleReady"));
            // Original engine dismantles only the now-empty machine and gives native scrap.
            return true;
        }
    }

    [HarmonyPatch(typeof(TooltipUseHelper), nameof(TooltipUseHelper.HandleUseTooltip))]
    internal static class DredgeMachineDismantleTooltipPatch
    {
        private static bool Prefix(GameItem sourceItem, GameItem targetItem, RichTextBuilder customBuilder)
        {
            if (!DredgeCraftMachines.IsProtectedMachine(targetItem) ||
                !DredgeCraftMachines.CanDismantle(sourceItem, targetItem)) return true;
            customBuilder.AddLine(Loc.T("machine.rework.dismantleHint"), ignoreEmpty: true,
                RenderHandler.ColorPalette.LightRed);
            return false;
        }
    }

    // Preserve the native rule excluding ordinary intact machines from automated ruined-machine processing.
    [HarmonyPatch(typeof(DeconstructorHelper), nameof(DeconstructorHelper.MayEnterInput))]
    internal static class DredgeMachineNoUnsafeAutoDismantlePatch
    {
        private static void Postfix(GameItem item, ref bool __result)
        {
            if (DredgeCraftMachines.IsProtectedMachine(item)) __result = false;
        }
    }

}