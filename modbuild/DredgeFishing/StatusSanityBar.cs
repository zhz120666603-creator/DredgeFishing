using System;

namespace DredgeFishing
{
    // Shared read-only sanity state for the Tide Room mirror. The native calendar has no mod page.
    internal static class StatusSanityBar
    {
        internal static string TodaySummary()
        {
            int casts = StoreStation.Instance != null && TideRoomState.SanityFishDay == StoreStation.Instance.dayCounter
                ? TideRoomState.SanityFishCount : 0;
            return Loc.T("sanity.today", casts, Math.Max(0, SanitySystem.CastFreeLimit - casts),
                SanitySystem.AberrationMul.ToString("0.#"));
        }

        internal static int StateIndex(int val) => val >= SanitySystem.T_Unease ? 0
            : val >= SanitySystem.T_Distort ? 1 : val >= SanitySystem.T_Deep ? 2
            : val >= SanitySystem.T_Mad ? 3 : 4;

        internal static string StateKey(int val)
        {
            switch (StateIndex(val))
            {
                case 0: return "sanity.tab.lucid";
                case 1: return "sanity.tab.unease";
                case 2: return "sanity.tab.distort";
                case 3: return "sanity.tab.deep";
                default: return "sanity.tab.mad";
            }
        }

        internal static void FillActiveBlessings(System.Collections.Generic.List<BlessEntry> active)
        {
            active.Clear();
            foreach (var entry in TideRoomState.Blessings)
                if (entry != null && entry.id > 0 && entry.left > 0) active.Add(entry);
        }

    }
}
