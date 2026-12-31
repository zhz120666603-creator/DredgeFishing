using System;
using System.Collections.Generic;
using System.Text;

namespace DredgeFishing
{
    public static partial class FishAchievements
    {
        // All existing IDs, thresholds and points remain unchanged. Append new
        // categories and achievements; the new save segment is optional in old saves.
        public const string CatCraft = "craft";
        private static readonly ExtraDef[] ModernCraftDefs =
        {
            new ExtraDef("m_craft_1", "modernCraft", 1, 10, "item:dredge_craft_abyss_crown"),
            new ExtraDef("m_craft_10", "modernCraft", 10, 30, "item:dredge_craft_abyss_crown"),
            new ExtraDef("m_craft_50", "modernCraft", 50, 70, "item:dredge_craft_abyss_crown"),
            new ExtraDef("m_craft_variety_5", "modernCraftVariety", 5, 25, "ach_book"),
            new ExtraDef("m_craft_variety_12", "modernCraftVariety", 12, 60, "ach_book"),
            new ExtraDef("m_seal_1", "modernSealed", 1, 15, "item:dredge_old_sealed_box"),
            new ExtraDef("m_seal_10", "modernSealed", 10, 35, "item:dredge_old_sealed_box"),
            new ExtraDef("m_rod_max", "modernRodLevel", 5, 30, "item:dredge_rod"),
            new ExtraDef("m_tank_max", "modernTankLevel", 5, 30, "item:dredge_basket"),
            new ExtraDef("m_both_tools_max", "modernBothMax", 1, 50, "item:dredge_angler_kit"),
        };
        private static readonly ExtraDef[] ModernMileDefs =
        {
            new ExtraDef("m_open_gold", "modernGold", 1, 25, "item:chest_gold"),
            new ExtraDef("m_open_aberrant", "modernAberrant", 1, 40, "item:chest_aberrant"),
            new ExtraDef("m_chest_types", "modernChestTypes", 5, 60, "ach_openings_2"),
            new ExtraDef("m_recycle_egg_1", "modernEggRecycle", 1, 10, "item:dredge_anchovy_roe_fert"),
            new ExtraDef("m_recycle_egg_10", "modernEggRecycle", 10, 25, "item:dredge_anchovy_roe_fert"),
            new ExtraDef("m_school_ring", "modernSchool", 1, 15, "ach_fish"),
            new ExtraDef("m_sanity_return", "modernSanity", 1, 25, "ach_eye"),
            new ExtraDef("m_ab_134", "uniqueAber", 134, 160, "ach_eye"),
        };

        private static int _modernCraft, _modernSealed, _modernRod, _modernTank,
            _modernChests, _modernEggs, _modernSchool, _modernSanity;
        private static readonly HashSet<string> _modernCraftedIds = new HashSet<string>(StringComparer.Ordinal);

        private static void AppendModernDefs(ref int order)
        {
            foreach (var e in ModernCraftDefs)
                AddDef(new AchDef { Id = "m:" + e.Id, Cat = CatCraft, Stat = e.Stat, Target = e.Target,
                    Points = e.Points, Order = order++, IconKey = e.Icon });
            foreach (var e in ModernMileDefs)
                AddDef(new AchDef { Id = "m:" + e.Id, Cat = CatMile, Stat = e.Stat, Target = e.Target,
                    Points = e.Points, Order = order++, IconKey = e.Icon });
        }

        private static int ModernStat(string stat)
        {
            switch (stat)
            {
                case "modernCraft": return _modernCraft;
                case "modernSealed": return _modernSealed;
                case "modernCraftVariety": return _modernCraftedIds.Count;
                case "modernRodLevel": return _modernRod;
                case "modernTankLevel": return _modernTank;
                case "modernBothMax": return _modernRod >= 5 && _modernTank >= 5 ? 1 : 0;
                case "modernGold": return (_modernChests & 8) != 0 ? 1 : 0;
                case "modernAberrant": return (_modernChests & 16) != 0 ? 1 : 0;
                case "modernChestTypes":
                    int n = 0; for (int i = 0; i < 5; i++) if ((_modernChests & (1 << i)) != 0) n++; return n;
                case "modernEggRecycle": return _modernEggs;
                case "modernSchool": return _modernSchool;
                case "modernSanity": return _modernSanity;
            }
            return 0;
        }
        private static bool ModernHasData => _modernCraft > 0 || _modernSealed > 0 || _modernRod > 0 ||
            _modernTank > 0 || _modernChests > 0 || _modernEggs > 0 || _modernSchool > 0 || _modernSanity > 0 ||
            _modernCraftedIds.Count > 0;

        private static void ResetModern()
        {
            _modernCraft = _modernSealed = _modernRod = _modernTank = _modernChests =
                _modernEggs = _modernSchool = _modernSanity = 0;
            _modernCraftedIds.Clear();
        }
        private static void WriteModern(StringBuilder sb)
        {
            sb.Append('|').Append(_modernCraft).Append(';').Append(_modernSealed).Append(';')
                .Append(_modernRod).Append(';').Append(_modernTank).Append(';').Append(_modernChests)
                .Append(';').Append(_modernEggs).Append(';').Append(_modernSchool).Append(';').Append(_modernSanity)
                .Append(';');
            var ids = new List<string>(_modernCraftedIds);
            ids.Sort(StringComparer.Ordinal);
            sb.Append(string.Join(",", ids));
        }
        private static void ReadModern(string raw)
        {
            if (string.IsNullOrEmpty(raw)) return;
            var p = raw.Split(';');
            _modernCraft = ParseInt(p,0); _modernSealed = ParseInt(p,1);
            _modernRod = Math.Min(5, ParseInt(p,2)); _modernTank = Math.Min(5, ParseInt(p,3));
            _modernChests = ParseInt(p,4) & 31; _modernEggs = ParseInt(p,5);
            _modernSchool = Math.Min(1, ParseInt(p,6)); _modernSanity = Math.Min(1, ParseInt(p,7));
            if (p.Length > 8)
                foreach (string id in p[8].Split(','))
                    if (ValidCraftId(id)) _modernCraftedIds.Add(id);
        }
        private static bool ValidCraftId(string id)
        {
            return !string.IsNullOrEmpty(id) && id.IndexOfAny(new[]{',',';','|'}) < 0 &&
                DredgeMaterials.CraftedOf(id) != null;
        }
        private static bool ModernReady()
        {
            if (SaveManager.IsDecoding || !TideRoomState.IsReadyForSave) return false;
            EnsureLoaded(); return true;
        }
        private static int Increase(int n, int add)
        {
            return (int)Math.Min(int.MaxValue, (long)n + Math.Max(0, add));
        }
        private static void ModernChanged()
        {
            Evaluate(false);
            SaveIfReady();
        }
        // Called only after output placement and material consumption commit.
        internal static void OnModernCraft(string id)
        {
            if (!ModernReady()) return;
            if (id == DredgeMaterials.OldSealedBoxId) _modernSealed = Increase(_modernSealed,1);
            else if (ValidCraftId(id))
            {
                _modernCraft = Increase(_modernCraft,1);
                _modernCraftedIds.Add(id);
            }
            else return;
            ModernChanged();
        }
        // Persist highest real achieved level; no repeat farming across multiple instances.
        private static bool RecordModernTool(string id, int level)
        {
            level = Math.Max(0, Math.Min(5,level));
            if (id == FishingTools.RodId && level > _modernRod) { _modernRod = level; return true; }
            if (id == FishingTools.BasketId && level > _modernTank) { _modernTank = level; return true; }
            return false;
        }
        internal static void OnModernUpgrade(string id, int level)
        {
            if (ModernReady() && RecordModernTool(id,level)) ModernChanged();
        }
        // Silent old-save backfill using only present actually-owned tools. Other
        // unavailable historical event counts intentionally start from zero.
        private static bool BackfillModernTools()
        {
            bool changed = RecordModernTool(FishingTools.RodId, FishingTools.GetOwnedLevel(FishingTools.RodId));
            return RecordModernTool(FishingTools.BasketId, FishingTools.GetOwnedLevel(FishingTools.BasketId)) || changed;
        }
        private static void RecordModernChestKind(string kind)
        {
            switch (kind)
            {
                case "wood": _modernChests |= 1; break;
                case "stone": _modernChests |= 2; break;
                case "silver": _modernChests |= 4; break;
                case "gold": _modernChests |= 8; break;
                case "aberrant": _modernChests |= 16; break;
            }
        }
        internal static void OnModernEggsRecycled(int count)
        {
            if (count <= 0 || !ModernReady()) return;
            _modernEggs = Increase(_modernEggs,count);
            ModernChanged();
        }
        internal static void OnModernSchoolCompleted()
        {
            if (!ModernReady() || _modernSchool != 0) return;
            _modernSchool = 1; ModernChanged();
        }
        internal static void OnModernSanityRestored(int before, int after)
        {
            if (before >= 25 || after < 60 || !ModernReady() || _modernSanity != 0) return;
            _modernSanity = 1; ModernChanged();
        }
    }
}
