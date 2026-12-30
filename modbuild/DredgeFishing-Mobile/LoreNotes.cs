using System;
using System.Collections.Generic;
using UnityEngine;
using HarmonyLib;

namespace DredgeFishing
{
    /// <summary>
    /// v3.11.0 线索纸条：7 张残页；v3.11.7 起不再从钓鱼直接产出，只在玩家拿刀杀鱼 / 处理鱼（OnFillet）后极小概率掉落；
    /// 拖到「暗涌图鉴」上消耗并解锁对应残页。已解锁的纸条不再掉落。
    /// 解锁位掩码存在图鉴物品的 DREDGE_TRAIL_TAG 上，随存档保存。
    /// </summary>
    public static class LoreNotes
    {
        public const int Count = 7;
        public const string TrailTag = "DREDGE_TRAIL_TAG";
        public const string NoteSprite = "lore_note";
        public const string IdPrefix = "dredge_note_";
        public const float FilletDropChance = 0.01f;  // 拿刀杀鱼 / 处理鱼后极小概率（1%）

        public static readonly string[] NoteIds =
        {
            "dredge_note_0", "dredge_note_1", "dredge_note_2", "dredge_note_3",
            "dredge_note_4", "dredge_note_5", "dredge_note_6"
        };

        public const int AllMask = (1 << Count) - 1;
        private static int _unlocked;
        private static bool _loaded;

        public static int UnlockedMask { get { if (!_loaded) LoadFromBook(); return _unlocked; } }
        public static int UnlockedCount { get { return CountBits(UnlockedMask & AllMask); } }

        private static int CountBits(int v)
        {
            int c = 0;
            while (v != 0) { c += v & 1; v >>= 1; }
            return c;
        }

        public static bool IsUnlocked(int idx)
        {
            if (idx < 0 || idx >= Count) return false;
            return (UnlockedMask & (1 << idx)) != 0;
        }

        public static void ResetForNewGame()
        {
            _unlocked = 0;
            _loaded = true;
            try
            {
                GameItem book = FindBook();
                if (book != null)
                {
                    book.ModifyTag(TrailTag, state => state.Disable().SetInt(0));
                }
            }
            catch { }
        }

        public static void LoadFromBook()
        {
            _loaded = true;
            _unlocked = 0;
            try
            {
                GameItem book = FindBook();
                if (book != null && book.IsTag(TrailTag))
                    _unlocked = book.GetTagReadonly(TrailTag).GetInt() & AllMask;
            }
            catch { _unlocked = 0; }
        }

        public static void SaveToBook()
        {
            try
            {
                GameItem book = FindBook();
                if (book == null) return;
                int mask = _unlocked & AllMask;
                book.ModifyTag(TrailTag, state =>
                {
                    if (mask == 0) state.Disable().SetInt(0);
                    else state.Enable().SetInt(mask);
                });
            }
            catch (Exception e)
            {
                Debug.LogWarning("[DredgeFishing] lore notes save failed: " + e.Message);
            }
        }

        private static GameItem FindBook()
        {
            try
            {
                EmporiumEntry emp = EmporiumEntry.Instance;
                if (emp == null) return null;
                List<GameItem> all = emp.GetAllOwnedItems();
                if (all == null) return null;
                for (int i = 0; i < all.Count; i++)
                    if (all[i] != null && all[i].identifier == CodexBook.ItemId) return all[i];
            }
            catch { }
            return null;
        }

        // ------------------------------------------------------------------ items

        public static void Register(ModItemDirectory dir)
        {
            if (dir == null) return;
            for (int i = 0; i < Count; i++)
            {
                if (dir.Has(NoteIds[i])) continue;
                int idx = i;
                dir.Add(NoteIds[i], () => CreateNote(idx));
            }
        }

        public static bool IsNote(GameItem item, out int idx)
        {
            idx = -1;
            if (item == null) return false;
            try
            {
                string id = item.identifier;
                if (string.IsNullOrEmpty(id) || !id.StartsWith(IdPrefix, StringComparison.Ordinal)) return false;
                int.TryParse(id.Substring(IdPrefix.Length), out idx);
                return idx >= 0 && idx < Count;
            }
            catch { return false; }
        }

        public static GameItem CreateNote(int idx)
        {
            if (idx < 0 || idx >= Count) return null;
            try
            {
                DredgeFishingMod.EnsureSpritePPU();
                GameItemElement item = new GameItemElement(NoteIds[idx], "Items/itematlas", "unknown");
                item.SetName(Loc.T("note.name", idx + 1));
                item.SetSpriteAndShapeFromMod(DredgeFishingMod.ModId, NoteSprite);
                GridShapeBuilder shape = new GridShapeBuilder(2, 1);
                shape.SetData("11", 2);
                item.SetShape(shape);
                try { item.ValidatePartialSprite(); } catch { }
                try { item.background.image.alphaHitTestMinimumThreshold = 0f; } catch { }
                item.shortDescription = Loc.T("note.desc");
                item.flavorText = "";
                item.unitValue = 0L;
                item.EnableTag("IS_OWNED_TAG");
                item.EnableTag("DOCUMENT");
                item.EnableTag("IMPORTANT_TAG");
                item.SetGameItemType("DOCUMENT");
                try { ModHelper.SetSource(item, DredgeFishingMod.ModId, Loc.T("mod.name")); } catch { }
                // 不再让它能被“阅读”单独打开原文：必须拖到图鉴上拼合。
                item.canActivateSlotItemFunc = (s, inv, slot) => false;
                item.mayActivateSlotItemFunc = (s, inv, slot) => false;
                return item;
            }
            catch (Exception e)
            {
                Debug.LogError("[DredgeFishing] lore note create failed: " + e);
                return null;
            }
        }

        public static bool AbsorbNote(GameItem note)
        {
            int idx;
            if (!IsNote(note, out idx)) return false;
            if (IsUnlocked(idx)) return false;
            _unlocked |= (1 << idx);
            SaveToBook();
            try { note.Destroy(); } catch { }
            return true;
        }

        // ------------------------------------------------------------------ drops

        /// <summary>尝试生成一张尚未解锁的随机纸条（不负责放入背包）；没有可掉落的返回 null。</summary>
        public static GameItem CreateRandomUncollected()
        {
            LoadIfNeeded();
            int mask = _unlocked & AllMask;
            // 背包/仓库里已经拿着但还没拼进图鉴的同编号纸条也算“已获得”，不再重复掉落。
            try
            {
                EmporiumEntry emp = EmporiumEntry.Instance;
                if (emp != null)
                {
                    List<GameItem> owned = emp.GetAllOwnedItems();
                    if (owned != null)
                    {
                        for (int i = 0; i < owned.Count; i++)
                        {
                            int held;
                            if (IsNote(owned[i], out held)) mask |= (1 << held);
                        }
                    }
                }
            }
            catch { }
            if ((mask & AllMask) == AllMask) return null;
            List<int> pool = new List<int>();
            for (int i = 0; i < Count; i++)
                if ((mask & (1 << i)) == 0) pool.Add(i);
            if (pool.Count == 0) return null;
            int idx = pool[UnityEngine.Random.Range(0, pool.Count)];
            return CreateNote(idx);
        }

        private static void LoadIfNeeded()
        {
            if (!_loaded) LoadFromBook();
        }

        /// <summary>按概率尝试掉落一张未解锁纸条，并直接发放给玩家。</summary>
        public static bool TryDropToPlayer(float chance, bool preferAfterhour = false)
        {
            try
            {
                if (UnityEngine.Random.value >= chance) return false;
                GameItem note = CreateRandomUncollected();
                if (note == null) return false;
                bool placed = false;
                try
                {
                    EmporiumEntry emp = EmporiumEntry.Instance;
                    if (emp != null && preferAfterhour)
                    {
                        int leftover = GraphUtils.TryAcceptAll(emp.afterhourInventory, note);
                        placed = leftover <= 0;
                    }
                }
                catch { placed = false; }
                if (!placed) placed = AltarSystem.GiveToPlayer(note);
                if (!placed) { try { note.Destroy(); } catch { } return false; }
                try { StoreUIManager.Instance.Notify(Loc.T("note.drop")); } catch { }
                return true;
            }
            catch (Exception e)
            {
                Debug.LogWarning("[DredgeFishing] lore note drop failed: " + e.Message);
                return false;
            }
        }
    }

    // 杀鱼 / 处理鱼（原版 OnFillet）：有概率掉出一张未收集的线索纸条。
    [HarmonyPatch(typeof(AquacultureHelper), nameof(AquacultureHelper.OnFillet))]
    internal static class LoreNoteFilletPatch
    {
        private static bool _valid;

        private static void Prefix(GameItem fish)
        {
            try
            {
                _valid = fish != null && AquacultureHelper.IsFish(fish) && !AquacultureHelper.IsGroup(fish);
            }
            catch { _valid = false; }
        }

        private static void Postfix()
        {
            if (!_valid) return;
            _valid = false;
            try { LoreNotes.TryDropToPlayer(LoreNotes.FilletDropChance, false); } catch { }
        }
    }
}