using System;
using HarmonyLib;
using UnityEngine;

namespace DredgeFishing
{
    /// <summary>
    /// v3.11.46 鱼骨头堆合成（重做：小山状骨堆贴图 + 新门槛 + 横版大堆）：
    ///   2 根鱼骨头         → 小堆鱼骨（2×2 格，2 根，价值 16）
    ///   小堆 + 3 根鱼骨头   → 中堆鱼骨（3×3 格，5 根，价值 40）
    ///   中堆 + 4 根鱼骨头   → 大堆鱼骨（横版 4 宽 × 3 高，9 根，价值 72）
    /// 每往堆上拖 1 根鱼骨头，堆的价值 +8 信用点（不足升级门槛时仍是当前档位，只涨价值和计数）。
    /// 交互完全复用原版升级范式：拖动的鱼骨头带有 mayThisTargetItemFunc / canThisTargetItemFunc /
    /// onThisTargetItemFunc，拖到鱼骨头/骨堆上时由引擎判定高亮并回调，松手后原地把目标物品改写为更大一档，
    /// 同时消耗掉拖过来的那 1 根鱼骨头。
    /// </summary>
    public static class BonePiles
    {
        public const string SmallId = "dredge_fish_bone_pile_small";
        public const string MediumId = "dredge_fish_bone_pile_medium";
        public const string BigId = "dredge_fish_bone_pile_big";

        public const string SmallSprite = "fish_bones_small";
        public const string MediumSprite = "fish_bones_medium";
        public const string BigSprite = "fish_bones_big";

        public const string CountTag = "DREDGE_BONE_COUNT_INT";
        public const long BoneValue = 8L;
        public const int MaxBones = 9;   // 9 根 = 大堆上限

        public const int SmallW = 2, SmallH = 2;     // 小堆：2×2
        public const int MediumW = 3, MediumH = 3;   // 中堆：3×3
        public const int BigW = 4, BigH = 3;         // 大堆：横版 4 宽 × 3 高（v3.11.46 由竖版 3×4 改横版）

        public static readonly string[] AllIds = { SmallId, MediumId, BigId };
        public static readonly string[] AllSprites = { SmallSprite, MediumSprite, BigSprite };

        // ------------------------------------------------------------------ 注册

        public static void Register(ModItemDirectory dir)
        {
            if (dir == null) return;
            if (!dir.Has(SmallId)) dir.Add(SmallId, () => Create(2));
            if (!dir.Has(MediumId)) dir.Add(MediumId, () => Create(5));
            if (!dir.Has(BigId)) dir.Add(BigId, () => Create(9));
        }

        // ------------------------------------------------------------------ 档位

        /// <summary>按骨头总数返回档位：0 小堆（2~4 根）、1 中堆（5~8 根）、2 大堆（9 根）。</summary>
        public static int LevelForCount(int count)
        {
            if (count >= 9) return 2;
            if (count >= 5) return 1;
            return 0;
        }

        public static string IdForLevel(int level)
        {
            return level == 2 ? BigId : (level == 1 ? MediumId : SmallId);
        }

        public static string SpriteForLevel(int level)
        {
            return level == 2 ? BigSprite : (level == 1 ? MediumSprite : SmallSprite);
        }

        public static string NameKeyForLevel(int level)
        {
            return level == 2 ? "fishbones.big.name" : (level == 1 ? "fishbones.medium.name" : "fishbones.small.name");
        }

        public static string DescKeyForLevel(int level)
        {
            return level == 2 ? "fishbones.big.desc" : (level == 1 ? "fishbones.medium.desc" : "fishbones.small.desc");
        }

        public static int WidthForLevel(int level)
        {
            return level == 0 ? SmallW : (level == 1 ? MediumW : BigW);
        }

        public static int HeightForLevel(int level)
        {
            return level == 0 ? SmallH : (level == 1 ? MediumH : BigH);
        }

        public static bool IsBonePileId(string id)
        {
            return id == SmallId || id == MediumId || id == BigId;
        }

        public static bool IsAnyBone(GameItem item)
        {
            if (item == null) return false;
            try
            {
                string id = item.identifier;
                return id == AltarSystem.FishBonesId || IsBonePileId(id);
            }
            catch { return false; }
        }

        /// <summary>读取物品代表的鱼骨头根数；不是鱼骨头/骨堆时返回 0。</summary>
        public static int BoneCount(GameItem item)
        {
            if (item == null) return 0;
            try
            {
                string id = item.identifier;
                if (id == AltarSystem.FishBonesId) return 1;
                if (!IsBonePileId(id)) return 0;

                int tagCount = 0;
                try { tagCount = item.ReadTagInt(CountTag); } catch { }
                // v3.11.46 旧存档兼容：v3.11.41 旧档门槛是 4 根中堆 / 7 根大堆，
                // 旧中堆(4 根)按新版 5 根中堆、旧大堆(7 根)按新版 9 根大堆对待（占格不变，不能再往上叠）。
                if (id == MediumId && tagCount == 4) return 5;
                if (id == BigId && tagCount == 7) return 9;
                if (tagCount >= 1 && tagCount <= MaxBones) return tagCount;

                // 兜底：按价值反推（每根 8 信用点）
                long v = 0;
                try { v = item.unitValue; } catch { }
                int byValue = (int)(v / BoneValue);
                if (id == MediumId && byValue == 4) return 5;
                if (id == BigId && byValue == 7) return 9;
                if (byValue >= 1 && byValue <= MaxBones) return byValue;

                if (id == SmallId) return 2;
                if (id == MediumId) return 5;
                return MaxBones;
            }
            catch { return 0; }
        }

        // ------------------------------------------------------------------ 目标判定

        /// <summary>v3.33.0：骨堆也可以拖着叠到别的骨堆上（2 根小堆 + 3 根小堆 = 5 根中堆；超过 9 根的部分自动退回背包）。
        /// source 可以是单根鱼骨头，也可以是任意骨堆。</summary>
        public static bool CanBoneTarget(GameItem source, GameItem target)
        {
            try
            {
                if (source == null || target == null || ReferenceEquals(source, target)) return false;
                int sc = BoneCount(source);
                int tc = BoneCount(target);
                if (sc < 1 || tc < 1) return false;
                bool single = source.identifier == AltarSystem.FishBonesId;

                int newCount = Math.Min(MaxBones, tc + (single ? 1 : sc));
                int level = LevelForCount(newCount);
                int nw = WidthForLevel(level);
                int nh = HeightForLevel(level);

                int curW, curH;
                try
                {
                    curW = target.modifiedShape.globalWidth;
                    curH = target.modifiedShape.globalHeight;
                }
                catch { return false; }

                // 占格不变时（小堆 2→3、3→4 仍是 2×2；中堆 5→6、7、8 仍是 3×3）不需要额外空间；
                // 升级瞬间 4→5（2×2 → 3×3）与 8→9（3×3 → 4×3）需要给扩出来的格子找位置。
                if (nw <= curW && nh <= curH) return true;

                int ax, ay;
                return TryFindAnchor(target, source, nw, nh, out ax, out ay);
            }
            catch { return false; }
        }

        /// <summary>计算升级后新形状的左上角坐标：优先原地向右/下扩，放不下再贴着向左/上挪 1~2 格。</summary>
        private static bool TryFindAnchor(GameItem target, GameItem source, int newW, int newH, out int ax, out int ay)
        {
            ax = 0; ay = 0;
            GameGridInventory grid = null;
            try { grid = target.parentInventory as GameGridInventory; } catch { }
            if (grid == null) return false;
            GridShape inv = null;
            try { inv = grid.inventoryShape; } catch { }
            if (inv == null) return false;

            int ox, oy, ow, oh;
            try
            {
                ox = target.modifiedShape.minX;
                oy = target.modifiedShape.minY;
                ow = target.modifiedShape.globalWidth;
                oh = target.modifiedShape.globalHeight;
            }
            catch { return false; }

            int maxDx = Math.Max(0, Math.Min(newW - 1, newW - ow));
            int maxDy = Math.Max(0, Math.Min(newH - 1, newH - oh));

            int bestDist = int.MaxValue;
            string mask = MaskFor(newW, newH);

            for (int dy = -maxDy; dy <= 0; dy++)
            {
                for (int dx = -maxDx; dx <= 0; dx++)
                {
                    int dist = -dx - dy;   // 负得越少越接近原地
                    if (dist >= bestDist) continue;

                    int x = ox + dx;
                    int y = oy + dy;
                    if (x < inv.minX || y < inv.minY || x + newW - 1 > inv.maxX || y + newH - 1 > inv.maxY) continue;

                    GridShape shape;
                    try
                    {
                        GridShapeBuilder sb = new GridShapeBuilder(newW, newH);
                        sb.SetData(mask, newW);
                        sb.SetPosition(x, y);
                        shape = sb.Build();
                    }
                    catch { continue; }

                    try
                    {
                        if (!shape.FullyIntersects(inv, (b, bo) => b != 1 || bo == 0)) continue;
                    }
                    catch { continue; }

                    bool blocked = false;
                    try
                    {
                        var items = grid.childItems;
                        for (int i = 0; i < items.Count; i++)
                        {
                            GameItem o = items[i];
                            if (o == null || ReferenceEquals(o, target)) continue;
                            // 同背包里正在拖动的这 1 根鱼骨头马上会被消耗，它腾出来的格子可以算进去
                            if (ReferenceEquals(o, source) && source.unitCount <= 1) continue;
                            if (shape.Intersects(o.modifiedShape)) { blocked = true; break; }
                        }
                    }
                    catch { blocked = true; }
                    if (blocked) continue;

                    bestDist = dist;
                    ax = x; ay = y;
                }
            }
            return bestDist < int.MaxValue;
        }

        // ------------------------------------------------------------------ 执行合成

        /// <summary>松手拖到目标上时由引擎回调：原地把 target 升一档（计数+1、价值+8），并消耗掉 source。</summary>
        public static void OnBoneTarget(GameItem source, GameItem target)
        {
            try
            {
                if (!CanBoneTarget(source, target)) return;

                int sc = BoneCount(source);
                int tc = BoneCount(target);
                bool single = source.identifier == AltarSystem.FishBonesId;
                int combined = tc + (single ? 1 : sc);
                int newCount = Math.Min(MaxBones, combined);
                int overflow = Math.Max(0, combined - MaxBones);
                int level = LevelForCount(newCount);
                int nw = WidthForLevel(level);
                int nh = HeightForLevel(level);

                int ax, ay;
                if (!TryFindAnchor(target, source, nw, nh, out ax, out ay)) return;

                // v3.33.0：合起来超过 9 根（大堆上限）时，多出来的部分先自动放进背包；背包放不下本次就不合并，什么都不丢。
                if (overflow > 0 && !SpawnOverflowPile(overflow)) return;

                // 与当前同占格时保持原位置
                try
                {
                    if (nw <= target.modifiedShape.globalWidth && nh <= target.modifiedShape.globalHeight)
                    {
                        ax = target.modifiedShape.minX;
                        ay = target.modifiedShape.minY;
                    }
                }
                catch { }

                ApplyPile(target, newCount, ax, ay);
                // 本次松手是「堆叠」而不是普通放下：清掉 source 的拖拽音，
                // 让 ItemMouseDragHandler.EndDrag 不再额外播单根拿起放下的前半段声。
                try
                {
                    if (source.unitCount <= 1)
                    {
                        source.soundDragStart = null;
                        source.soundDragEnd = null;
                    }
                }
                catch { }
                ConsumeOneBone(source);

                // 堆叠统一播后半段骨头声（开场一叠 + 连续骨节滚落），不再播原版棘轮音
                BonePileAudio.PlayStack();
                try { OverlayHandler.current.UpdateInventoryStateUI(); } catch { }
            }
            catch (Exception e)
            {
                Debug.LogWarning("[DredgeFishing] bone pile merge failed: " + e.Message);
            }
        }

        private static void ApplyPile(GameItem target, int count, int anchorX, int anchorY)
        {
            int level = LevelForCount(count);
            int w = WidthForLevel(level);
            int h = HeightForLevel(level);
            long value = (long)count * BoneValue;

            target.identifier = IdForLevel(level);
            target.SetName(Loc.T(NameKeyForLevel(level)));
            try { target.SetSpriteAndShapeFromMod(DredgeFishingMod.ModId, SpriteForLevel(level)); } catch { }

            // 注意：原版 SetShape 只认新形状的宽高与格子数据，位置始终沿用物品原先的左上角锚点
            // （GridShape.minX/minY 会在 ValidateShapeState 里被旧 modifiedShape 的坐标覆盖）。
            // 所以先 SetShape 换形/换数据，再按原版 AquacultureHelper 的做法直接改 modifiedShape 的位置。
            GridShapeBuilder sb = new GridShapeBuilder(w, h);
            sb.SetData(MaskFor(w, h), w);
            target.SetShape(sb.Build());
            try
            {
                if (target.modifiedShape.minX != anchorX || target.modifiedShape.minY != anchorY)
                {
                    target.modifiedShape = new GridShapeBuilder(target.modifiedShape).SetPosition(anchorX, anchorY);
                }
            }
            catch { }

            GameItemElement elem = target as GameItemElement;
            if (elem != null)
            {
                try { elem.ValidatePartialSprite(); } catch { }
                try { elem.background.image.alphaHitTestMinimumThreshold = 0f; } catch { }
            }

            target.shortDescription = Loc.T(DescKeyForLevel(level), count, value);
            target.flavorText = "";
            target.unitValue = value;
            target.unitCount = 1;
            try { target.EnableTag("IS_OWNED_TAG", true); } catch { }
            try { target.EnableTag(AltarSystem.FishBonesTag, true); } catch { }
            try { target.ModifyTag(CountTag, st => { st.Enable(); st.SetInt(count); }, true); } catch { }
            try { target.SetGameItemType("MATERIAL"); } catch { }
            try { target.mayStackItemFunc = (a, b) => false; } catch { }
            AttachTargetFuncs(target);

            try { target.Validate(); } catch { }
            try { if (target.parentInventory != null) target.parentInventory.Validate(); } catch { }
        }

        private static void ConsumeOneBone(GameItem source)
        {
            if (source == null) return;
            try
            {
                if (source.unitCount > 1)
                {
                    source.unitCount -= 1;
                    try { source.Validate(); } catch { }
                    try { if (source.parentInventory != null) source.parentInventory.Validate(); } catch { }
                    return;
                }
            }
            catch { }
            try { source.Destroy(); } catch { }
        }

        // v3.33.0：骨堆叠骨堆时，超出大堆上限（9 根）的部分生成一摞新骨堆并自动放进玩家背包。
        private static bool SpawnOverflowPile(int count)
        {
            if (count <= 0) return true;
            GameItem pile = null;
            try { pile = Create(count); } catch { pile = null; }
            if (pile == null) return false;
            bool placed = false;
            try
            {
                EmporiumEntry emp = EmporiumEntry.Instance;
                if (emp != null)
                {
                    if (emp.invElement != null) GraphUtils.EmporiumTryAdd(emp.invElement, pile);
                    placed = pile.parentInventory != null;
                    if (!placed && emp.backInvinvElement != null)
                    {
                        GraphUtils.EmporiumTryAdd(emp.backInvinvElement, pile);
                        placed = pile.parentInventory != null;
                    }
                }
            }
            catch { placed = pile.parentInventory != null; }
            if (!placed)
            {
                try { GraphUtils.EmporiumTryAdd(pile); placed = pile.parentInventory != null; } catch { }
            }
            if (!placed) { try { pile.Destroy(); } catch { } }
            return placed;
        }

        // v3.33.0：骨堆也要挂上「拖到别的骨堆上合成」的三个回调（原先只有单根鱼骨头挂了）。
        private static void AttachTargetFuncs(GameItem item)
        {
            if (item == null) return;
            try
            {
                item.mayStackItemFunc = (a, b) => false;
                item.mayThisTargetItemFunc = (s, t) => CanBoneTarget(s, t);
                item.canThisTargetItemFunc = (s, t) => CanBoneTarget(s, t);
                item.onThisTargetItemFunc = (s, t) => OnBoneTarget(s, t);
            }
            catch { }
        }

        // ------------------------------------------------------------------ 新建（供物品目录工厂调用）

        public static GameItem Create(int count)
        {
            try
            {
                DredgeFishingMod.EnsureSpritePPU();
                int level = LevelForCount(count);
                int w = WidthForLevel(level);
                int h = HeightForLevel(level);
                long value = (long)count * BoneValue;

                GameItemElement item = new GameItemElement(IdForLevel(level), "Items/itematlas", "unknown");
                item.SetName(Loc.T(NameKeyForLevel(level)));
                item.SetSpriteAndShapeFromMod(DredgeFishingMod.ModId, SpriteForLevel(level));

                GridShapeBuilder shape = new GridShapeBuilder(w, h);
                shape.SetData(MaskFor(w, h), w);
                item.SetShape(shape);
                try { item.ValidatePartialSprite(); } catch { }
                try { item.background.image.alphaHitTestMinimumThreshold = 0f; } catch { }

                item.shortDescription = Loc.T(DescKeyForLevel(level), count, value);
                item.flavorText = "";
                item.unitValue = value;
                item.unitCount = 1;
                item.EnableTag("IS_OWNED_TAG");
                item.EnableTag(AltarSystem.FishBonesTag);
                try { item.ModifyTag(CountTag, st => { st.Enable(); st.SetInt(count); }, true); } catch { }
                item.SetGameItemType("MATERIAL");
                item.mayStackItemFunc = (a, b) => false;
                AttachTargetFuncs(item);
                try { ModHelper.SetSource(item, DredgeFishingMod.ModId, Loc.T("mod.name")); } catch { }
                return item;
            }
            catch (Exception e)
            {
                Debug.LogError("[DredgeFishing] bone pile item create failed: " + e);
                return null;
            }
        }

        private static string MaskFor(int w, int h)
        {
            int n = Math.Max(1, w * h);
            char[] chars = new char[n];
            for (int i = 0; i < n; i++) chars[i] = '1';
            return new string(chars);
        }

        // v3.11.53：旧档里已存在的骨堆在悬停时刷新说明文案（去掉占格描述，换成新故事版），不改形状/价值。
        public static void RefreshDescription(GameItem item)
        {
            if (item == null) return;
            try
            {
                if (!IsBonePileId(item.identifier)) return;
                int count = BoneCount(item);
                if (count < 1) return;
                int level = LevelForCount(count);
                // 旧档遗留档位（如 4 根的中堆）先不刷说明，等 MigrateLegacy 成功换档后再套用新文案。
                if (IdForLevel(level) != item.identifier) return;
                long value = (long)count * BoneValue;
                string text = Loc.T(DescKeyForLevel(level), count, value);
                if (!string.IsNullOrEmpty(text) && item.shortDescription != text) item.shortDescription = text;
            }
            catch { }
        }

        // ------------------------------------------------------------------ 旧存档迁移（v3.11.46）

        /// <summary>
        /// 把 v3.11.41 旧档的中堆（4 根）升级为新版 5 根中堆（3×3，价值 40），
        /// 旧大堆（7 根 / 竖版 3×4）换成新版的横版 4 宽 × 3 高、9 根、价值 72、新贴图。
        /// 悬停查看时触发；背包里放不下 4×3 时先不动，挪出空位后再悬停一次即可。
        /// </summary>
        public static void MigrateLegacy(GameItem item)
        {
            if (item == null) return;
            try
            {
                string id = item.identifier;
                if (id != MediumId && id != BigId) return;

                int tag = 0;
                try { tag = item.ReadTagInt(CountTag); } catch { tag = 0; }
                int w = 0, h = 0;
                try { w = item.modifiedShape.globalWidth; h = item.modifiedShape.globalHeight; } catch { w = 0; h = 0; }

                int targetCount;
                if (id == MediumId && tag == 4) targetCount = 5;
                else if (id == BigId && (tag == 7 || (w == 3 && h == 4))) targetCount = 9;
                else return;

                int level = LevelForCount(targetCount);
                int nw = WidthForLevel(level), nh = HeightForLevel(level);
                int ax, ay;
                if (nw == w && nh == h)
                {
                    ax = item.modifiedShape.minX;
                    ay = item.modifiedShape.minY;
                }
                else if (!TryFindAnchor(item, null, nw, nh, out ax, out ay))
                {
                    return; // 背包空间不足：保持原样，等玩家腾出位置后再迁移
                }

                ApplyPile(item, targetCount, ax, ay);
                try { if (item.parentInventory != null) item.parentInventory.Validate(); } catch { }
            }
            catch (Exception e)
            {
                Debug.LogWarning("[DredgeFishing] bone pile migrate failed: " + e.Message);
            }
        }
    }

    // v3.11.46：旧存档里的骨堆在鼠标悬停（生成 tooltip）时自动迁移到新门槛 / 新横版大堆。
    // v3.37.0 修复：类级多条 [HarmonyPatch] 会被 Harmony Merge 成「后者覆盖前者」，这里类上留
    // GetTooltipAdvanced，普通悬停 GetTooltip 用方法级特性 + [HarmonyPrefix] 单独挂。
    [HarmonyPatch(typeof(GameItemElement), nameof(GameItemElement.GetTooltipAdvanced))]
    internal static class BonePileLegacyTooltipPatch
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
                if (!BonePiles.IsBonePileId(id)) return;
                BonePiles.MigrateLegacy(item);
                BonePiles.RefreshDescription(item);
            }
            catch { }
        }
    }
}