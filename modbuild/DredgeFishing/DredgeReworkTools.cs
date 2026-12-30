using System;
using HarmonyLib;
using UnityEngine;

namespace DredgeFishing
{
    internal static class DredgeReworkTools
    {
        internal const string Frost = "dredge_craft_v2_frost_sprayer";
        internal const string Saw = "dredge_craft_v2_resonant_saw";
        private const string FrostExpiry = "DREDGE_FROST_EXPIRY_DAY";

        private static bool Owned(GameItem item)
        {
            try { return item != null && item.parentInventory != null &&
                EmporiumEntry.Instance.GetAllOwnedItems().Contains(item); }
            catch { return false; }
        }

        private static bool Ready(GameItem tool)
        {
            return !GalaxyFishingUI.IsAtGalaxyLocation() && Owned(tool) && DredgeMaterials.ReworkedUses(tool) > 0 &&
                !GeneralHelper.IsItemLocked(tool) && !ItemPinHelper.IsPinned(tool);
        }

        private static bool Protected(GameItem fish)
        {
            try { return fish.IsTag(FrostExpiry) &&
                StoreStation.GetDayCounter() <= fish.GetTagReadonly(FrostExpiry).GetInt(); }
            catch { return false; }
        }

        internal static bool SkipOutdoorNightDeath(GameItem fish, GameInventory inv)
        {
            return fish != null && Protected(fish) && !AquacultureHelper.IsDead(fish) &&
                !AquacultureHelper.IsInTank(inv);
        }

        private static void Text(GameItem tool)
        {
            try
            {
                tool.shortDescription = Loc.T("item." + tool.identifier + ".desc") + "\n" +
                    Loc.T("rework.tool.uses", DredgeMaterials.ReworkedUses(tool));
            }
            catch { }
        }

        private static void Spend(GameItem tool)
        {
            var def = DredgeMaterials.CraftedOf(tool);
            if (def == null) return;
            int left = Math.Max(0, DredgeMaterials.ReworkedUses(tool) - 1);
            tool.ModifyTag(DredgeMaterials.ReworkUsesTag, t => t.Enable().SetInt(left));
            DredgeMaterials.RefreshReworkedValue(tool);
            Text(tool);
        }

        private static bool TargetAllowed(GameItem tool, GameItem fish)
        {
            if (!Ready(tool) || !Owned(fish) || !AquacultureHelper.IsFish(fish) ||
                GeneralHelper.IsItemLocked(fish) || ItemPinHelper.IsPinned(fish)) return false;
            if (tool.identifier == Frost)
                return !AquacultureHelper.IsDead(fish) && !Protected(fish);
            if (tool.identifier == Saw)
            {
                var mat = DredgeMaterials.DedicatedOfFish(fish.identifier);
                return AquacultureHelper.IsDead(fish) && fish.MayRemove() &&
                    mat != null && mat.Value <= 45;
            }
            return false;
        }

        private static void UseTarget(GameItem tool, GameItem fish)
        {
            if (!TargetAllowed(tool, fish)) return;
            if (tool.identifier == Frost)
            {
                // Nightly callbacks run before BeginDay increments the counter.
                // Applying on day D protects nights D and D+1. Never prevents blade/tank deaths.
                fish.ModifyTag(FrostExpiry, t => t.Enable().SetInt(StoreStation.GetDayCounter() + 1));
                Spend(tool);
                StoreUIManager.Instance.Notify(Loc.T("rework.tool.frosted"));
                return;
            }
            // Explicit saw use on a dead fish is manual filleting, not machine preflight.
            var mat = DredgeMaterials.DedicatedOfFish(fish.identifier);
            GameItem bonus = DredgeMaterials.CreateMaterial(mat.Id);
            if (bonus == null) return;
            if (!DredgeMaterials.TryAddToPlayerBag(bonus))
            {
                bonus.Destroy();
                StoreUIManager.Instance.Notify(Loc.T("rework.tool.bagfull"));
                return;
            }
            // The reserved bonus is rolled back if the original fillet failed to consume the fish.
            try { AquacultureHelper.OnFillet(fish); }
            finally
            {
                if (fish is GameItemElement element && element.IsDestroyed())
                {
                    Spend(tool);
                    StoreUIManager.Instance.Notify(Loc.T("rework.tool.sawed"));
                }
                else bonus.Destroy();
            }
        }

        internal static void Attach(GameItem tool)
        {
            if (tool == null) return;
            if (tool.identifier == Frost || tool.identifier == Saw)
            {
                Text(tool);
                tool.maySelectSlotItemFunc = (s, inv, slot) => Ready(s);
                tool.canSelectSlotItemFunc = (s, inv, slot) => Ready(s);
                tool.mayThisTargetItemFunc = (s, t) => TargetAllowed(s, t);
                tool.canThisTargetItemFunc = (s, t) => TargetAllowed(s, t);
                tool.onThisTargetItemFunc = (s, t) =>
                {
                    try { UseTarget(s, t); }
                    catch (Exception e) { Debug.LogWarning("[DredgeFishing] rework tool failed: " + e.Message); }
                };
            }

        }
    }

    [HarmonyPatch(typeof(AquacultureHelper), nameof(AquacultureHelper.InitFishItem))]
    internal static class DredgeFrostNightPatch
    {
        private static void Postfix(GameItem item)
        {
            if (item == null) return;
            var previous = item.onCycleEndSlotItemFunc;
            item.onCycleEndSlotItemFunc = (fish, inv, slot) =>
            {
                if (!DredgeReworkTools.SkipOutdoorNightDeath(fish, inv))
                    previous?.Invoke(fish, inv, slot);
            };
        }
    }
}
