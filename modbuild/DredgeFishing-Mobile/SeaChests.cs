using System;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using UnityEngine;

namespace DredgeFishing
{
    /// <summary>海底宝箱定义：木质 / 石质 / 银质 / 鎏金四款，占格 6×4、内仓 7×5（与原版补给箱一致）。</summary>
    public sealed class ChestDef
    {
        public string Kind;         // wood / stone / silver / gold
        public string Id;           // dredge_chest_wood ...
        public string Sprite;       // 贴图 key（Textures/Items/chest_<kind>.png），开启态为 <Sprite>_u
        public long Value;          // 箱子本身价值（解锁后恢复，避免被 LockHelper 重置为 15）
        public int MinItems;
        public int MaxItems;
        public int Weight;          // 钓鱼出箱权重
        public long GuaranteeValue; // 至少一件价值 >= 此值（0 = 无保底；对应保底品级）
        public float KeyChance;     // 箱内附带「深海金钥」的概率
        public float ToolChance;    // 每件槽位先掷「原版工具」的概率（工具同样受单件价值上限约束）
        public float HypertechChance; // 每件槽位掷「超科技溢出」的概率（仅金宝箱非 0；每箱最多 1 件）
        public long MaxItemValue;   // 单件物品价值上限（class 内普通掉落严格不超过；仅超科技溢出例外）
        public int[] BandWeights;   // 7 档价值区间抽中权重：1-29 / 30-59 / 60-99 / 100-249 / 250-499 / 500-999 / 1000-2000
        public Color Theme;         // 开箱界面主题色

        public string Name { get { return Loc.T("chest." + Kind + ".name"); } }
        public string Desc { get { return Loc.T("chest." + Kind + ".desc"); } }
        public string Flavor { get { return Loc.T("chest." + Kind + ".flavor"); } }
    }

    /// <summary>开箱界面展示用的一条收获。</summary>
    public sealed class ChestReward
    {
        public GameItem Item;
        public string Name;
        public long Value;
        public Sprite Icon;
    }

    public static class SeaChests
    {
        public const string KeyId = "dredge_chest_key";
        public const string KeySprite = "chest_key";
        public const string LockId = "LOCK_ID_DREDGE_SEA";
        public const string ChestTag = "DREDGE_SEA_CHEST_TAG";
        public const string KindTag = "DREDGE_SEA_CHEST_KIND";
        public const string ValueTag = "DREDGE_SEA_CHEST_VALUE";
        // v3.45.2：标记该宝箱的箱内物品已经结算过（在玩家真正解锁时一次性随机生成）。
        public const string GeneratedTag = "DREDGE_SEA_CHEST_CONTENTS_READY";

        public const int W = 6;
        public const int H = 4;
        public const int InnerW = 7;
        public const int InnerH = 5;
        public const string Mask = "111111111111111111111111"; // 6×4 全满

        private static Color Rgb(int r, int g, int b)
        {
            return new Color(r / 255f, g / 255f, b / 255f, 1f);
        }

        public const string LegacyIronId = "dredge_chest_iron";

        public static readonly ChestDef[] All =
        {
            new ChestDef
            {
                Kind = "wood", Id = "dredge_chest_wood", Sprite = "chest_wood",
                Value = 20, MinItems = 3, MaxItems = 4, Weight = 50,
                GuaranteeValue = 0, KeyChance = 0.10f, ToolChance = 0.15f, HypertechChance = 0f,
                MaxItemValue = 100, Theme = Rgb(224, 164, 90),
                BandWeights = new[] { 50, 32, 15, 3, 0, 0, 0 }
            },
            new ChestDef
            {
                Kind = "stone", Id = "dredge_chest_stone", Sprite = "chest_stone",
                Value = 50, MinItems = 4, MaxItems = 5, Weight = 28,
                GuaranteeValue = 60, KeyChance = 0.12f, ToolChance = 0.18f, HypertechChance = 0f,
                MaxItemValue = 500, Theme = Rgb(127, 212, 204),
                BandWeights = new[] { 28, 30, 20, 14, 8, 0, 0 }
            },
            new ChestDef
            {
                Kind = "silver", Id = "dredge_chest_silver", Sprite = "chest_silver",
                Value = 100, MinItems = 5, MaxItems = 6, Weight = 16,
                GuaranteeValue = 160, KeyChance = 0.16f, ToolChance = 0.20f, HypertechChance = 0f,
                MaxItemValue = 1000, Theme = Rgb(196, 216, 240),
                BandWeights = new[] { 15, 23, 22, 24, 12, 3, 1 }
            },
            new ChestDef
            {
                Kind = "gold", Id = "dredge_chest_gold", Sprite = "chest_gold",
                Value = 150, MinItems = 6, MaxItems = 7, Weight = 6,
                GuaranteeValue = 400, KeyChance = 0.30f, ToolChance = 0.22f, HypertechChance = 0.005f,
                MaxItemValue = 2000, Theme = Rgb(255, 200, 87),
                BandWeights = new[] { 8, 14, 18, 24, 22, 9, 5 }
            }
        };

        public static ChestDef Find(string kind)
        {
            if (string.IsNullOrEmpty(kind)) return null;
            if (kind == "iron") kind = "silver"; // 旧存档 / 旧调用兼容：铁宝箱已改为银宝箱
            for (int i = 0; i < All.Length; i++)
                if (All[i].Kind == kind) return All[i];
            return null;
        }

        public static bool IsSeaChest(GameItem item)
        {
            if (item == null) return false;
            try { return item.IsTag(ChestTag); } catch { return false; }
        }

        /// <summary>v3.44.0：宝箱已经打开且箱内没有物品 —— 空箱容器本身可以卖给周二收购商回收。</summary>
        public static bool IsEmptyChest(GameItem item)
        {
            if (!IsSeaChest(item)) return false;
            try
            {
                if (LockHelper.IsCurrentlyLocked(item)) return false;
                List<GameItem> kids = GraphUtils.FindAllChildrenType<GameItem>(item);
                return kids == null || kids.Count == 0;
            }
            catch { return false; }
        }

        public static ChestDef KindOf(GameItem chest)
        {
            if (chest == null) return null;
            try
            {
                if (chest.IsTag(ChestTag) && chest.IsTag(KindTag))
                    return Find(chest.GetTagReadonly(KindTag).GetString());
            }
            catch { }
            // 兜底：按物品 id 反查
            try
            {
                string id = chest.identifier;
                if (id == LegacyIronId) return Find("silver");
                for (int i = 0; i < All.Length; i++)
                    if (All[i].Id == id) return All[i];
            }
            catch { }
            return null;
        }

        // ---------- 注册 ----------

        public static void Register(ModItemDirectory dir)
        {
            if (dir == null) return;
            for (int i = 0; i < All.Length; i++)
            {
                if (dir.Has(All[i].Id)) continue;
                ChestDef def = All[i];
                dir.Add(def.Id, () => CreateRegisteredChest(def));
            }
            // 旧存档兼容：v3.39 之前的「铁宝箱」id 仍按银宝箱重建（外观/名称/掉落全部升级为银宝箱）。
            if (!dir.Has(LegacyIronId))
            {
                ChestDef silver = Find("silver");
                dir.Add(LegacyIronId, () => CreateRegisteredChest(silver));
            }
            if (!dir.Has(KeyId))
                dir.Add(KeyId, () => CreateKey());
        }

        /// <summary>
        /// 目录工厂。读档解码（SaveManager.DecodeNodes）会用工厂重建物品、再把存档里的子物品塞回内仓，
        /// 此时必须返回「空箱」，否则工厂装进去的随机物品会和存档内容叠加（每次读档白送一箱）。
        /// 其它场合（物品生成器 / 调试）仍给一只装好的完整宝箱。
        /// </summary>
        private static GameItem CreateRegisteredChest(ChestDef def)
        {
            bool decoding = false;
            try { decoding = SaveManager.IsDecoding; } catch { decoding = false; }
            if (decoding)
            {
                try { return CreateChestEmpty(def); }
                catch (Exception e)
                {
                    Debug.LogWarning("[DredgeFishing] rebuild chest failed (" + def.Kind + "): " + e);
                    return null;
                }
            }
            return CreateFilledChest(def);
        }

        // ---------- 物品创建 ----------

        private static GameItem CreateChestEmpty(ChestDef def)
        {
            DredgeFishingMod.EnsureSpritePPU();

            GameItemElement item = new GameItemElement(def.Id, "Items/itematlas", "unknown");
            item.SetName(def.Name);
            item.SetSpriteAndShapeFromMod(DredgeFishingMod.ModId, def.Sprite);

            GridShapeBuilder shape = new GridShapeBuilder(W, H);
            shape.SetData(Mask, W);
            item.SetShape(shape);
            try { item.ValidatePartialSprite(); } catch { }
            try { item.background.image.alphaHitTestMinimumThreshold = 0f; } catch { }

            // 介绍并进 shortDescription（原版以白色正体渲染）；flavorText 会被画成灰色斜体。
            item.shortDescription = def.Desc + "\n\n" + def.Flavor;
            item.flavorText = "";
            item.unitValue = def.Value;
            // 玩家钓获的物品必须带 IS_OWNED_TAG：否则 afterhourInventory 的
            // mayInventoryAddItemFunc / 钥匙的 canItemTargetItemFunc（IsItemOwned）全部不通过。
            item.EnableTag("IS_OWNED_TAG");
            item.EnableTag("IMPORTANT_TAG");
            item.EnableTag(ChestTag);
            item.ModifyTag(KindTag, state => { state.Enable().SetString(def.Kind); });
            item.ModifyTag(ValueTag, state => { state.Enable().SetLong(def.Value); });
            try { ModHelper.SetSource(item, DredgeFishingMod.ModId, Loc.T("mod.name")); } catch { }

            // 内仓 7×5（与原版补给箱相同）。上锁时保持为空，首次真正解锁后才生成内容。
            var created = DirectoryUtils.CreateInventoryWindow(InnerW, InnerH);
            PixelWindow win = created.Item1;
            GameInventory inv = created.Item2;
            item.SetContentWindow(win);
            LockHelper.InitLockedContainerItem(item, LockId, inv);
            return item;
        }

        /// <summary>
        /// v3.45.2：创建一只全新、上锁、箱内为空的「海底宝箱」。
        /// 箱内物品不再在钓鱼/生成时预先生成，而是在玩家真正解锁的那一刻由 EnsureContentsOnOpen 随机生成，
        /// 避免未开箱时内容已存在（现场回收界面也能看到/卖掉箱内鱼）。
        /// </summary>
        public static GameItem CreateFilledChest(ChestDef def)
        {
            if (def == null) return null;
            GameItem chest = null;
            try
            {
                chest = CreateChestEmpty(def);
                LockHelper.LockUpContainer(chest);
                return chest;
            }
            catch (Exception e)
            {
                Debug.LogWarning("[DredgeFishing] create chest failed (" + def.Kind + "): " + e);
                try { if (chest != null) chest.Destroy(); } catch { }
                return null;
            }
        }

        private static GameInventory GetInnerInventory(GameItem chest)
        {
            try
            {
                PixelWindow win = chest != null ? chest.contentWindow : null;
                return win != null ? win.child as GameInventory : null;
            }
            catch { return null; }
        }

        /// <summary>
        /// v3.45.2：玩家真正解锁宝箱时调用（SeaChestUnlockPatch 的 Postfix、force=false），
        /// 此时才随机生成箱内物品。旧存档里提前装了东西的宝箱若还带着物品，则视为已有内容，不重复生成。
        /// </summary>
        public static void EnsureContentsOnOpen(GameItem chest)
        {
            if (chest == null || !IsSeaChest(chest)) return;
            try
            {
                if (SaveManager.IsDecoding || chest.IsTag(GeneratedTag)) return;
                ChestDef def = KindOf(chest);
                if (def == null) return;

                if (LockHelper.IsCurrentlyLocked(chest) || chest.contentWindow == null || chest.contentWindow.isLocked) return;
                GameInventory inner = GetInnerInventory(chest);
                if (inner == null) return;
                if (inner != null && inner.childItems != null && inner.childItems.Count > 0)
                {
                    chest.EnableTag(GeneratedTag);
                    return;
                }

                // 解锁后的箱内格默认带有「只收已拥有物品」过滤；生成战利品时临时放开，
                // 避免部分本模组鱼卵/遗物因标签差异放不进去；生成后立刻恢复原过滤。
                Func<GameItem, GameInventory, bool> oldMay = inner != null ? inner.mayInventoryAddItemFunc : null;
                if (inner != null)
                    inner.mayInventoryAddItemFunc = (it, inv) => it != null && GeneralHelper.IsItemOwned(it);
                try { FillChest(chest, def); }
                finally
                {
                    if (inner != null) inner.mayInventoryAddItemFunc = oldMay;
                }
                chest.EnableTag(GeneratedTag);
                int placed = inner != null && inner.childItems != null ? inner.childItems.Count : 0;
                if (placed > 0) FishAchievements.CountSeaChest();
                Debug.Log("[DredgeFishing] sea chest contents generated on open: " + def.Kind + ", items=" + placed);
            }
            catch (Exception e)
            {
                Debug.LogWarning("[DredgeFishing] generate chest contents on open failed: " + e.Message);
            }
        }

        /// <summary>
        /// v3.45.2：读档时把旧版本提前预装在上锁宝箱里的内容清掉，等玩家解锁时再随机生成。
        /// 已打开（未上锁）的宝箱保留里面的收获，不动。
        /// </summary>
        private static void ClearLockedChestPrefilledContents(GameItem chest)
        {
            if (chest == null || !IsSeaChest(chest)) return;
            try
            {
                bool locked = false;
                try { locked = LockHelper.IsCurrentlyLocked(chest); } catch { locked = false; }
                if (!locked)
                {
                    // 已打开的旧箱子若还留着收获，视为已有内容，避免以后误重掷。
                    GameInventory openedInner = GetInnerInventory(chest);
                    if (openedInner != null && openedInner.childItems != null && openedInner.childItems.Count > 0)
                        chest.EnableTag(GeneratedTag);
                    return;
                }

                GameInventory inner = GetInnerInventory(chest);
                bool cleared = false;
                if (inner != null && inner.childItems != null && inner.childItems.Count > 0)
                {
                    List<GameItem> old = new List<GameItem>(inner.childItems);
                    for (int i = 0; i < old.Count; i++)
                    {
                        GameItem kid = old[i];
                        if (kid == null) continue;
                        try { kid.Destroy(); } catch { }
                    }
                    cleared = true;
                    Debug.Log("[DredgeFishing] cleared prefilled contents from locked chest: " + old.Count + " item(s)");
                }
                chest.DisableTag(GeneratedTag);
                if (cleared)
                {
                    try { LockHelper.LockUpContainer(chest); } catch { }
                }
            }
            catch (Exception e)
            {
                Debug.LogWarning("[DredgeFishing] clear locked chest contents failed: " + e.Message);
            }
        }

        /// <summary>「深海金钥」：1 格宽 × 2 格高，可对所有上锁的海底宝箱使用。</summary>
        public static GameItem CreateKey()
        {
            try
            {
                DredgeFishingMod.EnsureSpritePPU();

                GameItemElement item = new GameItemElement(KeyId, "Items/itematlas", "unknown");
                item.SetName(Loc.T("chest.key.name"));
                item.SetSpriteAndShapeFromMod(DredgeFishingMod.ModId, KeySprite);

                GridShapeBuilder shape = new GridShapeBuilder(1, 2);
                shape.SetData("11", 1);
                item.SetShape(shape);
                try { item.ValidatePartialSprite(); } catch { }
                try { item.background.image.alphaHitTestMinimumThreshold = 0f; } catch { }

                item.shortDescription = Loc.T("chest.key.desc") + "\n\n" + Loc.T("chest.key.flavor");
                item.flavorText = "";
                item.unitValue = 80L;
                item.EnableTag("IS_OWNED_TAG");
                item.EnableTag("IMPORTANT_TAG");
                item.EnableTag("DREDGE_SEA_KEY_TAG");
                try { ModHelper.SetSource(item, DredgeFishingMod.ModId, Loc.T("mod.name")); } catch { }

                Func<GameItem, GameItem, bool> canTarget = (s, t) =>
                {
                    try
                    {
                        return GeneralHelper.IsItemOwned(s) && GeneralHelper.IsItemOwned(t)
                               && IsSeaChest(t) && LockHelper.IsCurrentlyLocked(t);
                    }
                    catch { return false; }
                };
                item.maySelectSlotItemFunc = (s, inv, slot) => true;
                item.canSelectSlotItemFunc = (s, inv, slot) => true;
                item.mayItemTargetItemFunc = canTarget;
                item.canItemTargetItemFunc = canTarget;
                item.onItemTargetItemFunc = (s, t) =>
                {
                    try { LockHelper.TryOpenLock(s, t, LockId); }
                    catch (Exception e) { Debug.LogWarning("[DredgeFishing] open chest failed: " + e.Message); }
                };
                return item;
            }
            catch (Exception e)
            {
                Debug.LogWarning("[DredgeFishing] create key failed: " + e);
                return null;
            }
        }

        // ---------- 钓鱼随机 ----------

        /// <summary>按权重随机一款宝箱；鱼篓等级越高，银质/鎏金权重越大。</summary>
        public static ChestDef PickKind(int basketLevel)
        {
            int total = 0;
            int[] w = new int[All.Length];
            for (int i = 0; i < All.Length; i++)
            {
                int wi = All[i].Weight;
                if (basketLevel > 0)
                {
                    if (All[i].Kind == "silver") wi += basketLevel;
                    else if (All[i].Kind == "gold") wi += basketLevel * 2;
                }
                if (wi < 1) wi = 1;
                w[i] = wi;
                total += wi;
            }
            if (total <= 0) return All[0];
            int roll = UnityEngine.Random.Range(0, total);
            for (int i = 0; i < All.Length; i++)
            {
                roll -= w[i];
                if (roll < 0) return All[i];
            }
            return All[All.Length - 1];
        }

        // ---------- 箱内物品池：只收原版物品与本 mod 的鱼 / 鱼卵，排除其它 mod ----------
        // v3.39.0 起按「价值」分层（7 档），工具与超科技物品各自独立成池，不再混在普通池里：
        //   · 普通池：所有非工具、非超科技物品，价值 1 - 2000，按 7 档价值区间加权抽取；
        //   · 工具池：原版 TOOL 类物品（价值 <= 2000），各宝箱每件槽位独立概率触发（受单件价值上限过滤）；
        //   · 超科技池：仅金宝箱以极小概率触发（每箱最多 1 件，允许突破 2000 上限）。

        private const int BandCount = 7;
        private const long MaxPoolValue = 2000L; // 金宝箱单件上限，高于此价值的物品只走超科技池
        private static readonly long[] BandMin = { 1L, 30L, 60L, 100L, 250L, 500L, 1000L };
        private static readonly long[] BandMax = { 29L, 59L, 99L, 249L, 499L, 999L, 2000L };

        // 超科技溢出池：原版全部超科技 / 尖端相关物品（超科技走私商库存那 7 件里，hypertech_bay 是机器、形状进不了内仓，
        // 不放进来；其余 6 件全部纳入，含常被漏掉的「无限制神经核心模组」），权重仅相对彼此。
        private static readonly string[] HypertechIds =
        {
            "hypertech_electronic", "energy_credit_hyp", "mind_reprogrammer",
            "turbo_booster_hypertech", "module_programmer_hypertech", "system_uncapped_neural_core"
        };
        private static readonly int[] HypertechWeights = { 5, 5, 2, 1, 1, 1 };

        private sealed class PoolEntry
        {
            public string Id;
            public long Value;
            public int Weight;
            public int Band;
        }

        private static List<PoolEntry> _pool;
        private static int _poolTotalWeight;
        private static bool _poolBuilt;
        private static readonly List<PoolEntry>[] _poolByBand = CreateBandLists();
        private static readonly int[] _poolBandWeight = new int[BandCount];
        private static readonly List<PoolEntry> _toolPool = new List<PoolEntry>();
        private static int _toolTotalWeight;
        private static readonly List<PoolEntry> _hypertechPool = new List<PoolEntry>();
        private static int _hypertechTotalWeight;

        private static List<PoolEntry>[] CreateBandLists()
        {
            var lists = new List<PoolEntry>[BandCount];
            for (int i = 0; i < BandCount; i++) lists[i] = new List<PoolEntry>();
            return lists;
        }

        /// <summary>在通关/读档后的安全时机预热物品池（只跑一次，避免开箱瞬间卡顿）。</summary>
        public static void WarmPool()
        {
            try { EnsurePool(); } catch { }
        }

        private static void EnsurePool()
        {
            if (_poolBuilt && _pool != null && _pool.Count > 0) return;
            BuildPool();
        }

        private static void BuildPool()
        {
            _poolBuilt = true;
            var sw = System.Diagnostics.Stopwatch.StartNew();
            _pool = new List<PoolEntry>();
            _poolTotalWeight = 0;
            for (int b = 0; b < BandCount; b++)
            {
                _poolByBand[b].Clear();
                _poolBandWeight[b] = 0;
            }
            _toolPool.Clear();
            _toolTotalWeight = 0;
            _hypertechPool.Clear();
            _hypertechTotalWeight = 0;

            int probed = 0, skipped = 0, otherModSkipped = 0, modAdded = 0, toolAdded = 0, hyperAdded = 0;
            HashSet<string> seen = new HashSet<string>();
            try
            {
                List<string> ids = DirectoryMaster.GetIdentifierList<GameItem>();
                for (int i = 0; ids != null && i < ids.Count; i++)
                {
                    string id = ids[i];
                    if (string.IsNullOrEmpty(id)) continue;
                    // 注意：必须先排除再记入 seen。dredge_ 前缀的本 mod 物品后面会单独补进池，
                    // 若先 seen.Add 再 continue，后面的补池循环会把它们全部当成重复项跳过（v3.11.0 的 mod fish/roe 0 就是这个原因）。
                    if (IsExcludedId(id)) { skipped++; continue; }
                    if (!seen.Add(id)) continue;

                    GameItem probe = null;
                    try
                    {
                        Func<GameItem> factory = DirectoryMaster.GetFactory<GameItem>(id);
                        if (factory == null) continue;
                        // 先按工厂委托归属判断是否为其它 mod 的物品，避免为 2000+ 个第三方物品
                        // 逐个实例化再销毁（新档/读档时会造成几十秒主线程卡顿）。
                        if (IsOtherModFactory(factory)) { otherModSkipped++; skipped++; continue; }
                        probe = factory();
                        if (probe == null) continue;
                        probed++;

                        // 其它第三方 mod 注册进目录的物品不进池
                        if (IsOtherModItem(probe, factory)) { otherModSkipped++; skipped++; continue; }

                        // 超科技 / 尖端物品不进普通池与工具池，后面按白名单单独探测进超科技溢出池
                        if (IsHypertechItem(probe)) { skipped++; continue; }

                        if (!IsPoolCandidate(probe)) { skipped++; continue; }

                        // 原版工具：单独进工具池（仍受各宝箱的单件价值上限过滤）
                        bool isTool = false;
                        try { isTool = probe.IsGameItemType("TOOL"); } catch { }
                        if (isTool)
                        {
                            if (AddToolEntry(id, probe.unitValue)) toolAdded++;
                            else skipped++;
                            continue;
                        }

                        AddPoolEntry(id, probe.unitValue);
                    }
                    catch { skipped++; }
                    finally
                    {
                        if (probe != null)
                        {
                            try { probe.Destroy(); } catch { }
                        }
                    }
                }
            }
            catch (Exception e)
            {
                Debug.LogWarning("[DredgeFishing] build chest pool failed: " + e.Message);
            }

            // v3.1：本 mod 的鱼（含畸变变种）与鱼卵 / 幼体也进宝箱池。
            // 它们的 id 以 dredge_ 开头，会被 IsExcludedId 整段挡在通用循环外，这里按数据表直接补进池里
            // （全部鱼占格 ≤ 6×3，鱼卵 / 幼体恒 1×1，都放得进 7×5 内仓；肉、工具、图鉴、宝箱、钥匙仍不进池）。
            try
            {
                for (int i = 0; i < FishData.All.Length; i++)
                {
                    FishRecord f = FishData.All[i];
                    if (f == null || string.IsNullOrEmpty(f.Id)) continue;
                    // v3.22.0：人工畸变体（dredge_*_mut_N）只能通过畸变药剂处理受精卵孵化获得，不进入宝箱池。
                    if (f.Id.IndexOf("_mut_", StringComparison.Ordinal) >= 0) continue;
                    if (f.W <= 0 || f.H <= 0 || f.W > InnerW || f.H > InnerH) continue;
                    if (!seen.Add(f.Id)) continue;
                    AddPoolEntry(f.Id, f.Value);
                    modAdded++;
                }
                IReadOnlyList<RoeInfo> roes = DredgeFishingMod.RoeList;
                for (int i = 0; roes != null && i < roes.Count; i++)
                {
                    RoeInfo r = roes[i];
                    if (r == null || string.IsNullOrEmpty(r.RoeId)) continue;
                    if (!seen.Add(r.RoeId)) continue;
                    AddPoolEntry(r.RoeId, r.Value);
                    modAdded++;
                }
            }
            catch (Exception e)
            {
                Debug.LogWarning("[DredgeFishing] add mod fish to chest pool failed: " + e.Message);
            }

            // 超科技溢出池：按白名单探测原版超科技物品（即使它们带 contentWindow / IMPORTANT / 形状特殊，
            // 只要形状放得进 7×5 内仓就纳入；运行时若仍放置失败会安全回退到普通掉落）。
            for (int i = 0; i < HypertechIds.Length; i++)
            {
                string hid = HypertechIds[i];
                GameItem probe = null;
                try
                {
                    Func<GameItem> factory = DirectoryMaster.GetFactory<GameItem>(hid);
                    if (factory == null) continue;
                    if (IsOtherModFactory(factory)) continue;
                    probe = factory();
                    if (probe == null) continue;
                    if (IsOtherModItem(probe, factory)) continue;
                    long v = probe.unitValue;
                    if (v <= 0) continue;
                    GridShape sh = probe.shape;
                    if (sh == null || sh.width <= 0 || sh.height <= 0 || sh.width > InnerW || sh.height > InnerH) continue;
                    if (AddHypertechEntry(hid, v, HypertechWeights[i])) hyperAdded++;
                }
                catch { }
                finally
                {
                    if (probe != null)
                    {
                        try { probe.Destroy(); } catch { }
                    }
                }
            }

            string bandLog = "";
            for (int b = 0; b < BandCount; b++)
                bandLog += (b > 0 ? "/" : "") + _poolByBand[b].Count;

            Debug.Log("[DredgeFishing] chest loot pool: " + _pool.Count +
                      " items (vanilla probed " + probed + ", skipped " + skipped +
                      ", other mod excluded " + otherModSkipped +
                      ", mod fish/roe " + modAdded + ", bands " + bandLog +
                      ", tools " + _toolPool.Count + ", hypertech " + _hypertechPool.Count +
                      ", " + sw.ElapsedMilliseconds + " ms)");
        }

        private static bool IsHypertechItem(GameItem it)
        {
            if (it == null) return false;
            try
            {
                if (it.IsTag("TURBO_BOOST_HYPERTECH") || it.IsTag("MODULE_PROGRAMMER_HYPERTECH_TAG") ||
                    it.IsTag("HYPERTECH_BATTERY_TAG") || it.IsTag("MIND_REPROGRAMMER_TAG")) return true;
            }
            catch { }
            string id = "";
            try { id = it.identifier ?? ""; } catch { }
            if (id == "energy_credit_hyp" || id == "hypertech_electronic" || id == "mind_reprogrammer" ||
                id == "module_programmer_hypertech" || id == "turbo_booster_hypertech" || id == "hypertech_bay" ||
                id == "system_uncapped_neural_core")
                return true;
            return id.IndexOf("hypertech", StringComparison.OrdinalIgnoreCase) >= 0;
        }

        private static int BandFor(long value)
        {
            for (int b = 0; b < BandCount; b++)
                if (value >= BandMin[b] && value <= BandMax[b]) return b;
            return -1;
        }

        private static bool AddPoolEntry(string id, long value)
        {
            int band = BandFor(value);
            if (band < 0) return false;
            PoolEntry e = new PoolEntry { Id = id, Value = value, Weight = WeightFor(value), Band = band };
            _pool.Add(e);
            _poolTotalWeight += e.Weight;
            _poolByBand[band].Add(e);
            _poolBandWeight[band] += e.Weight;
            return true;
        }

        private static bool AddToolEntry(string id, long value)
        {
            int band = BandFor(value);
            if (band < 0) return false;
            PoolEntry e = new PoolEntry { Id = id, Value = value, Weight = WeightFor(value), Band = band };
            _toolPool.Add(e);
            _toolTotalWeight += e.Weight;
            return true;
        }

        private static bool AddHypertechEntry(string id, long value, int weight)
        {
            if (weight <= 0) return false;
            PoolEntry e = new PoolEntry { Id = id, Value = value, Weight = weight, Band = BandCount - 1 };
            _hypertechPool.Add(e);
            _hypertechTotalWeight += weight;
            return true;
        }

        private static bool IsExcludedId(string id)
        {
            if (id == "unknown") return true;
            if (id.StartsWith("dredge_", StringComparison.Ordinal)) return true;   // 本 mod 物品不进池
            if (id.StartsWith("save_bag", StringComparison.Ordinal)) return true;
            if (id.EndsWith("_save_bag", StringComparison.Ordinal)) return true;
            // 原版不可交易 / 非商品类物品：垃圾袋（没带背包出门时的塑料袋）、红魔鬼啤酒箱（空的 8×4 啤酒周转箱）。
            if (id == "plastic_bag") return true;
            if (id == "beerCase" || id == "beer_case") return true;
            return false;
        }

        /// <summary>仅凭工厂委托归属判断是否来自其它第三方 mod（无需实例化物品）。</summary>
        private static bool IsOtherModFactory(Func<GameItem> factory)
        {
            try
            {
                LoadedMod src = ModSourceHelper.FindModByDelegate(factory);
                if (src != null && src.Manifest != null && !string.IsNullOrEmpty(src.Manifest.ID) &&
                    !string.Equals(src.Manifest.ID, DredgeFishingMod.ModId, StringComparison.OrdinalIgnoreCase))
                    return true;
            }
            catch { }
            return false;
        }

        /// <summary>判定一个物品是否来自其它第三方 mod（本 mod 自己注册的物品不算）。</summary>
        private static bool IsOtherModItem(GameItem it, Func<GameItem> factory)
        {
            // 1) 物品自身携带的 MOD_ID_TAG
            try
            {
                if (it.IsTag("MOD_ID_TAG"))
                {
                    string modId = it.GetTagReadonly("MOD_ID_TAG").GetString();
                    if (!string.IsNullOrEmpty(modId) &&
                        !string.Equals(modId, DredgeFishingMod.ModId, StringComparison.OrdinalIgnoreCase))
                        return true;
                }
            }
            catch { }

            // 2) 物品使用了其它 mod 的自定义贴图集
            try
            {
                if (it.useSpriteFromMod && !string.IsNullOrEmpty(it.spriteAtlasPath) &&
                    !string.Equals(it.spriteAtlasPath, DredgeFishingMod.ModId, StringComparison.OrdinalIgnoreCase))
                    return true;
            }
            catch { }

            // 3) 物品工厂委托由哪个 mod 注册（原版物品解析为 null）
            try
            {
                LoadedMod src = ModSourceHelper.FindModByDelegate(factory);
                if (src != null && src.Manifest != null && !string.IsNullOrEmpty(src.Manifest.ID) &&
                    !string.Equals(src.Manifest.ID, DredgeFishingMod.ModId, StringComparison.OrdinalIgnoreCase))
                    return true;
            }
            catch { }

            return false;
        }

        private static bool IsPoolCandidate(GameItem it)
        {
            if (it == null) return false;

            // 机器（含家具类机器）
            if (it.IsGameItemType("MACHINE") || it.IsGameItemType("STANDARD_MACHINE_TAG")) return false;
            if (it.IsTag("STANDARD_MACHINE_TAG") || it.IsTag("MACHINE_TAG")) return false;

            // 背包、容器、收纳类
            if (it.IsTag("BACKPACK_TAG") || it.IsTag("CONTAINER_TAG") || it.IsTag("LOCKED_CONTAINER_TAG")) return false;
            if (it.IsTag("STORAGE") || it.IsTag("POUCH_TAG") || it.IsTag("CAGE_TAG")) return false;
            // PRE_CONTAINER_TAG：红魔鬼啤酒箱等「预置容器」（能装东西、不是普通商品）；带 contentWindow 的物品
            // （背包 / 箱子 / 种子袋 / 带电池仓的器具等）也不能作为宝箱里的随机战利品。
            if (it.IsTag("PRE_CONTAINER_TAG")) return false;
            try { if (it.contentWindow != null) return false; } catch { }
            // 任务 / 剧情 / 功能类物品：垃圾袋、钥匙卡、许可证、装置等，都不是可交易商品。
            if (it.IsTag("IMPORTANT_TAG") || it.IsTag("NOT_FOR_RESALE") || it.IsTag("ITEM_HIDDEN_TAG")) return false;
            // 没有售价（0 信用点）的物品本来就不能卖，也不能进宝箱。
            if (it.unitValue <= 0) return false;

            GridShape sh = it.shape;
            if (sh == null) return false;
            int w = sh.width, h = sh.height;
            if (w <= 0 || h <= 0) return false;
            if (w > InnerW || h > InnerH) return false;      // 内仓 7×5 放不下
            return true;
        }

        // 同档内的次级权重：价值越高权重越低，让同一档里更便宜的物品相对更常见。
        private static int WeightFor(long value)
        {
            if (value <= 0) return 6;
            if (value < 15) return 10;
            if (value < 40) return 9;
            if (value < 90) return 8;
            if (value < 180) return 6;
            if (value < 350) return 4;
            if (value < 700) return 2;
            return 1;
        }

        private static int BandChanceWeight(ChestDef def, int band)
        {
            if (def != null && def.BandWeights != null && band >= 0 && band < def.BandWeights.Length)
                return def.BandWeights[band] > 0 ? def.BandWeights[band] : 0;
            return 0;
        }

        /// <summary>该宝箱在该价值档是否有「不超过单件上限」的可抽条目。</summary>
        private static bool BandAvailable(ChestDef def, int band)
        {
            if (def == null || band < 0 || band >= BandCount) return false;
            List<PoolEntry> list = _poolByBand[band];
            if (list == null || list.Count == 0) return false;
            for (int i = 0; i < list.Count; i++)
                if (list[i].Value <= def.MaxItemValue) return true;
            return false;
        }

        private static PoolEntry PickFromBand(ChestDef def, int band)
        {
            if (def == null || band < 0 || band >= BandCount) return null;
            List<PoolEntry> list = _poolByBand[band];
            if (list == null || list.Count == 0) return null;
            int total = 0;
            for (int i = 0; i < list.Count; i++)
                if (list[i].Value <= def.MaxItemValue) total += list[i].Weight;
            if (total <= 0) return null;
            int roll = UnityEngine.Random.Range(0, total);
            for (int i = 0; i < list.Count; i++)
            {
                if (list[i].Value > def.MaxItemValue) continue;
                roll -= list[i].Weight;
                if (roll < 0) return list[i];
            }
            return null;
        }

        /// <summary>
        /// v3.39.0：按宝箱的 7 档价值权重抽普通物品；只抽 Value <= def.MaxItemValue 的条目。
        /// minBand > 0 用于沉船罗盘（直接从 250+ 档起抽，若该箱上限抽不到再退回全部档位）。
        /// </summary>
        private static PoolEntry PickNormal(ChestDef def, int minBand)
        {
            if (def == null || _pool == null || _pool.Count == 0) return null;
            if (minBand < 0) minBand = 0;
            if (minBand >= BandCount) minBand = BandCount - 1;
            int total = 0;
            for (int b = minBand; b < BandCount; b++)
                if (BandAvailable(def, b)) total += BandChanceWeight(def, b);

            if (total <= 0 && minBand > 0)
            {
                minBand = 0;
                for (int b = 0; b < BandCount; b++)
                    if (BandAvailable(def, b)) total += BandChanceWeight(def, b);
            }

            // 宝箱未配置档位权重（或被上限全部过滤）：在可用档位间等概率抽
            if (total <= 0)
            {
                int avail = 0;
                for (int b = 0; b < BandCount; b++)
                    if (BandAvailable(def, b)) avail++;
                if (avail <= 0) return null;
                int r = UnityEngine.Random.Range(0, avail);
                for (int b = 0; b < BandCount; b++)
                {
                    if (!BandAvailable(def, b)) continue;
                    if (r == 0) return PickFromBand(def, b);
                    r--;
                }
                return null;
            }

            int roll = UnityEngine.Random.Range(0, total);
            for (int b = minBand; b < BandCount; b++)
            {
                if (!BandAvailable(def, b)) continue;
                int w = BandChanceWeight(def, b);
                if (w <= 0) continue;
                roll -= w;
                if (roll < 0) return PickFromBand(def, b);
            }
            return null;
        }

        /// <summary>工具池：只在价值不超过该宝箱单件上限的原版工具里按权重抽。</summary>
        private static PoolEntry PickTool(ChestDef def)
        {
            if (def == null || _toolPool.Count == 0) return null;
            int total = 0;
            for (int i = 0; i < _toolPool.Count; i++)
                if (_toolPool[i].Value <= def.MaxItemValue) total += _toolPool[i].Weight;
            if (total <= 0) return null;
            int roll = UnityEngine.Random.Range(0, total);
            for (int i = 0; i < _toolPool.Count; i++)
            {
                if (_toolPool[i].Value > def.MaxItemValue) continue;
                roll -= _toolPool[i].Weight;
                if (roll < 0) return _toolPool[i];
            }
            return null;
        }

        /// <summary>超科技溢出池：仅金宝箱会调用，允许超过金宝箱 2000 的单件价值上限。</summary>
        private static PoolEntry PickHypertech()
        {
            if (_hypertechPool.Count == 0 || _hypertechTotalWeight <= 0) return null;
            int roll = UnityEngine.Random.Range(0, _hypertechTotalWeight);
            for (int i = 0; i < _hypertechPool.Count; i++)
            {
                roll -= _hypertechPool[i].Weight;
                if (roll < 0) return _hypertechPool[i];
            }
            return null;
        }

        /// <summary>保底：在 [minValue, MaxItemValue] 范围内按次级权重抽一件。</summary>
        private static PoolEntry PickGuarantee(ChestDef def, long minValue)
        {
            if (def == null || _pool == null || _pool.Count == 0) return null;
            int total = 0;
            for (int i = 0; i < _pool.Count; i++)
            {
                PoolEntry e = _pool[i];
                if (e.Value >= minValue && e.Value <= def.MaxItemValue) total += e.Weight;
            }
            if (total <= 0) return null;
            int roll = UnityEngine.Random.Range(0, total);
            for (int i = 0; i < _pool.Count; i++)
            {
                PoolEntry e = _pool[i];
                if (e.Value < minValue || e.Value > def.MaxItemValue) continue;
                roll -= e.Weight;
                if (roll < 0) return e;
            }
            return null;
        }

        private static bool TryPlace(GameItem chest, GameItem item)
        {
            if (chest == null || item == null) return false;
            try
            {
                int leftover = GraphUtils.TryAcceptAll(chest, item);
                if (leftover > 0 || item.parentInventory == null)
                {
                    try { item.Destroy(); } catch { }
                    return false;
                }
                return true;
            }
            catch (Exception e)
            {
                Debug.LogWarning("[DredgeFishing] place chest item failed: " + e.Message);
                try { item.Destroy(); } catch { }
                return false;
            }
        }

        private static void FillChest(GameItem chest, ChestDef def)
        {
            EnsurePool();
            if (_pool == null || _pool.Count == 0) return;

            // 潮汐收藏室：沉没礼拜堂十字架（开箱额外 +1 件，且每箱至少一件价值 ≥60）；
            // 沉船罗盘（3% 概率让单件直接从 250+ 价值档抽取）。
            bool cross = TideRoomState.IsActive("cross");
            bool compass = TideRoomState.IsActive("compass");

            int count = UnityEngine.Random.Range(def.MinItems, def.MaxItems + 1);
            if (cross) count += 1;
            int placed = 0;
            bool hyperPlaced = false;

            // v3.9.5：小概率直接开出「特殊藏品（深空遗珍）」，每箱最多 1 件、优先占位。
            // 概率 = 直接钓到遗物的概率 treasureChance × chestRelicChanceRatio（默认 0.8，略低于直接钓到）。
            // v3.39.0：藏品同样受该宝箱单件价值上限约束（例如木箱 100 上限不会出任何遗珍）。
            if (count > 0)
            {
                float baseChance = DredgeFishingMod.Config != null ? DredgeFishingMod.Config.treasureChance : 0.005f;
                float ratio = DredgeFishingMod.Config != null ? DredgeFishingMod.Config.chestRelicChanceRatio : 0.8f;
                float relicChance = Mathf.Clamp01(baseChance * ratio);
                if (relicChance > 0f && UnityEngine.Random.value < relicChance)
                {
                    TreasureDef relicKind = null;
                    try { relicKind = SpecialTreasures.PickKindAtMost(def.MaxItemValue); } catch { relicKind = null; }
                    if (relicKind != null)
                    {
                        GameItem relic = null;
                        try { relic = SpecialTreasures.Create(relicKind); } catch { relic = null; }
                        if (relic != null && TryPlace(chest, relic)) placed++;
                    }
                }
            }

            // 保底一件价值 >= GuaranteeValue 的普通物品；十字架生效时最少保底 60。
            // 范围严格夹在 [need, def.MaxItemValue] 内，绝不会突破单件价值上限。
            long need = def.GuaranteeValue;
            if (cross && need < 60L) need = 60L;
            if (need > def.MaxItemValue) need = def.MaxItemValue;
            if (need > 0L && placed < count)
            {
                PoolEntry g = PickGuarantee(def, need);
                if (g != null)
                {
                    GameItem it = null;
                    try { it = DirectoryMaster.Item(g.Id, true); } catch { it = null; }
                    // v3.11.39：开出的鱼补掷品级/体长/体型/售价，悬停可见「品质」
                    if (it != null) { try { DredgeFishingMod.FinalizeLootFish(it); } catch { } }
                    if (it != null && TryPlace(chest, it)) placed++;
                }
            }

            int attempts = 0;
            int maxAttempts = count * 5 + 12;
            while (placed < count && attempts < maxAttempts)
            {
                attempts++;

                // 1) 超科技溢出（仅金宝箱，每槽位独立 0.5% 掷骰、每箱最多 1 件）
                if (!hyperPlaced && def.HypertechChance > 0f && _hypertechPool.Count > 0 &&
                    UnityEngine.Random.value < def.HypertechChance)
                {
                    PoolEntry h = PickHypertech();
                    if (h != null)
                    {
                        GameItem hi = null;
                        try { hi = DirectoryMaster.Item(h.Id, true); } catch { hi = null; }
                        if (hi != null && TryPlace(chest, hi))
                        {
                            placed++;
                            hyperPlaced = true;
                            Debug.Log("[DredgeFishing] gold chest hypertech overflow: " + h.Id + " (value " + h.Value + ")");
                            continue;
                        }
                    }
                }

                // 2) 原版工具（每槽位独立概率；只从 <= 单件价值上限的工具里抽）
                if (_toolPool.Count > 0 && def.ToolChance > 0f && UnityEngine.Random.value < def.ToolChance)
                {
                    PoolEntry te = PickTool(def);
                    if (te != null)
                    {
                        GameItem ti = null;
                        try { ti = DirectoryMaster.Item(te.Id, true); } catch { ti = null; }
                        if (ti != null && TryPlace(chest, ti))
                        {
                            placed++;
                            continue;
                        }
                    }
                }

                // 3) 普通掉落：按价值档权重抽取（严格 <= 单件价值上限）
                int minBand = 0;
                if (compass && UnityEngine.Random.value < 0.03f) minBand = 4; // 250+ 价值档
                PoolEntry e = PickNormal(def, minBand);
                if (e == null) break;
                GameItem it = null;
                try { it = DirectoryMaster.Item(e.Id, true); } catch { it = null; }
                if (it == null) continue;
                try { DredgeFishingMod.FinalizeLootFish(it); } catch { }
                if (TryPlace(chest, it)) placed++;
            }

            // 箱内小概率附带一把金钥匙，避免玩家开了箱子却没有钥匙开下一只。
            if (def.KeyChance > 0f && UnityEngine.Random.value < def.KeyChance)
            {
                GameItem key = CreateKey();
                if (key != null) TryPlace(chest, key);
            }
        }

        // ---------- 开箱结算 ----------

        /// <summary>读取（已解锁）宝箱内的收获清单，供开箱界面展示。</summary>
        public static List<ChestReward> ReadRewards(GameItem chest)
        {
            List<ChestReward> list = new List<ChestReward>();
            if (chest == null) return list;
            try
            {
                PixelWindow win = chest.contentWindow;
                if (win == null) return list;
                GameInventory inv = win.child as GameInventory;
                if (inv == null || inv.childItems == null) return list;

                for (int i = 0; i < inv.childItems.Count; i++)
                {
                    GameItem it = inv.childItems[i];
                    if (it == null) continue;
                    ChestReward r = new ChestReward();
                    r.Item = it;
                    r.Name = it.GetDisplayName();
                    r.Value = Math.Max(0L, it.unitValue) * Math.Max(1, it.unitCount);
                    r.Icon = LoadItemIcon(it);
                    list.Add(r);
                }
            }
            catch (Exception e)
            {
                Debug.LogWarning("[DredgeFishing] read chest rewards failed: " + e.Message);
            }
            return list;
        }

        public static Sprite LoadItemIcon(GameItem it)
        {
            if (it == null) return null;
            Sprite sp = null;
            try
            {
                if (it.useSpriteFromMod)
                    sp = DredgeFishingMod.GetModSprite(it.spritePath);
            }
            catch { sp = null; }
            if (sp == null)
            {
                try { sp = RenderHandler.TryLoadFromAtlas(it.spriteAtlasPath, it.spritePath); } catch { sp = null; }
            }
            return sp;
        }

        /// <summary>LockHelper.UnlockContainer 会把 unitValue 改成 15；解锁后把箱子售价改回当前定义值。</summary>
        public static void RestoreValue(GameItem chest)
        {
            if (chest == null) return;
            try
            {
                if (!IsSeaChest(chest)) return;
                ChestDef def = KindOf(chest);
                if (def == null || def.Value <= 0L) return;
                try { chest.ModifyTag(ValueTag, state => { state.Enable().SetLong(def.Value); }); } catch { }
                chest.unitValue = def.Value;
            }
            catch { }
        }

        /// <summary>读档后把旧存档里宝箱的标价与价值标签刷新为当前版本的新价格。</summary>
        public static void RefreshPrices()
        {
            try
            {
                EmporiumEntry ee = EmporiumEntry.Instance;
                if (ee == null) return;
                List<GameItem> all = ee.GetAllOwnedItems();
                if (all == null) return;
                for (int i = 0; i < all.Count; i++)
                {
                    GameItem it = all[i];
                    if (it == null || !IsSeaChest(it)) continue;
                    // v3.45.2：旧版本会在钓鱼时就把箱内物品装进上锁宝箱；读档后清掉这些预装内容，
                    // 让尚未开启的宝箱改为在玩家解锁那一刻才随机生成（已打开的箱子不受影响）。
                    ClearLockedChestPrefilledContents(it);
                    ChestDef def = KindOf(it);
                    if (def == null || def.Value <= 0L) continue;
                    bool locked = false;
                    try { locked = LockHelper.IsCurrentlyLocked(it); } catch { locked = false; }
                    // v3.39.1：SaveManager.DecodeNodes 重建物品后会用存档里的旧 state / 名称 / 贴图覆盖工厂结果，
                    // 旧存档里的铁宝箱若不迁移，会保留「铁质宝箱」旧名字与 chest_iron 旧图标；统一迁成银宝箱外观。
                    if (IsLegacyIronChest(it))
                    {
                        try { MigrateLegacyIronChest(it, def, locked); }
                        catch (Exception ex) { Debug.LogWarning("[DredgeFishing] migrate legacy iron chest failed: " + ex.Message); }
                    }
                    try { it.ModifyTag(ValueTag, state => { state.Enable().SetLong(def.Value); }); } catch { }
                    if (!locked) it.unitValue = def.Value;
                }
            }
            catch (Exception e)
            {
                Debug.LogWarning("[DredgeFishing] chest price refresh failed: " + e.Message);
            }
        }

        private static bool IsLegacyIronChest(GameItem chest)
        {
            if (chest == null) return false;
            try
            {
                if (chest.IsTag(KindTag) && chest.GetTagReadonly(KindTag).GetString() == "iron") return true;
            }
            catch { }
            try { if (chest.identifier == LegacyIronId) return true; } catch { }
            try
            {
                string sp = chest.spritePath ?? "";
                if (sp == "chest_iron" || sp == "chest_iron_u") return true;
            }
            catch { }
            return false;
        }

        private static void MigrateLegacyIronChest(GameItem chest, ChestDef def, bool locked)
        {
            if (chest == null || def == null) return;
            try { chest.ModifyTag(KindTag, state => { state.Enable().SetString(def.Kind); }); } catch { }
            // 未上锁的旧铁箱原版会显示开启态 _u，上锁的显示闭合态。
            string spriteKey = locked ? def.Sprite : def.Sprite + "_u";
            try { chest.SetSpriteAndShapeFromMod(DredgeFishingMod.ModId, spriteKey); } catch { }
            try
            {
                GridShapeBuilder shape = new GridShapeBuilder(W, H);
                shape.SetData(Mask, W);
                chest.SetShape(shape);
            }
            catch { }
            try { GameItemElement el = chest as GameItemElement; if (el != null) el.ValidatePartialSprite(); } catch { }
            try
            {
                GameItemElement el = chest as GameItemElement;
                if (el != null && el.background != null && el.background.image != null)
                    el.background.image.alphaHitTestMinimumThreshold = 0f;
            }
            catch { }
            try { chest.SetName(def.Name); } catch { try { chest.name = def.Name; } catch { } }
            try
            {
                chest.shortDescription = def.Desc + "\n\n" + def.Flavor;
                chest.flavorText = "";
            }
            catch { }
        }

        // ---------- v3.34.0 外出（after-hour）宝箱规则 ----------
        // 问题：玩家钓到的宝箱落在外出「地面」（vanilla EmporiumEntry.afterhourInventory 12×9）里拖不动，
        // 也不能放进「口袋 #1 / 口袋 #2」（两个单格 GameSlotInventory）。修法：
        //   1) 给地面 + 两个口袋的 mayInventoryAddItemFunc 追加一条「已拥有的海底宝箱放行」（OR 合并，不动原规则）；
        //   2) Harmony 前缀接管地面格对宝箱的落点判定（只做几何校验：越界 / 与其它物品重叠），
        //      不再被原版内部的隐藏门槛挡成红色；
        //   3) 两张宝箱互相拖拽时直接交换位置（EndDrag 后处理），地面塞满时也能整理。
        private static GameInventory _hookedGround, _hookedLeft, _hookedRight;

        public static void EnsureAfterhourChestRules()
        {
            try
            {
                EmporiumEntry emp = EmporiumEntry.Instance;
                if (emp == null) return;
                HookSlot(emp.afterhourInventory, ref _hookedGround);
                HookSlot(emp.afterhourPocketSlotInvLeft, ref _hookedLeft);
                HookSlot(emp.afterhourPocketSlotInvRight, ref _hookedRight);
            }
            catch (Exception e)
            {
                Debug.LogWarning("[DredgeFishing] afterhour chest rules failed: " + e.Message);
            }
        }

        private static void HookSlot(GameInventory inv, ref GameInventory hooked)
        {
            if (inv == null || ReferenceEquals(inv, hooked)) return;
            Func<GameItem, GameInventory, bool> allow = (GameItem it, GameInventory _) =>
                it != null && IsSeaChest(it) && GeneralHelper.IsItemOwned(it);
            try
            {
                Func<GameItem, GameInventory, bool> old = inv.mayInventoryAddItemFunc;
                inv.mayInventoryAddItemFunc = old == null
                    ? allow
                    : (Func<GameItem, GameInventory, bool>)Delegate.Combine(old, allow);
                hooked = inv;
            }
            catch (Exception e)
            {
                Debug.LogWarning("[DredgeFishing] hook afterhour slot failed: " + e.Message);
            }
        }
    }

    /// <summary>
    /// v3.34.0：外出地面格对「海底宝箱」的落点判定改由我方接管 —— 只校验几何（不越界、不与其它物品重叠，
    /// 允许叠回自己原位），通过即 numTransfer = 1（拖拽高亮变绿）。其它物品照走原版逻辑。
    /// </summary>
    [HarmonyPatch(typeof(GameGridInventory), nameof(GameGridInventory.TryInventorySlot),
        new[] { typeof(GameItem), typeof(int), typeof(Vector2), typeof(GridShape), typeof(TagSystem) })]
    internal static class AfterhourChestGroundSlotPatch
    {
        private static bool Prefix(GameGridInventory __instance, GameItem item, int requestedNum, Vector2 itemGraphicsCenterPosition, GridShape tempShape, ref SlotMarker __result)
        {
            try
            {
                if (item == null || !SeaChests.IsSeaChest(item)) return true;
                if (!GeneralHelper.IsItemOwned(item)) return true;
                EmporiumEntry emp = EmporiumEntry.Instance;
                if (emp == null || !ReferenceEquals(__instance, emp.afterhourInventory)) return true;

                GridShape shape = tempShape ?? item.modifiedShape;
                if (shape == null) return true;
                if (float.IsFinite(itemGraphicsCenterPosition.x))
                    shape = SnapToGrid(__instance, itemGraphicsCenterPosition, shape);

                SlotMarker sm = new SlotMarker { item = item, inventory = __instance, itemGridShape = shape };
                if (!shape.FullyIntersects(__instance.inventoryShape, (byte b, byte bo) => b != 1 || bo == 0))
                {
                    __result = sm;
                    return false;
                }
                List<GameItem> kids = __instance.childItems;
                if (kids != null)
                {
                    for (int i = 0; i < kids.Count; i++)
                    {
                        GameItem o = kids[i];
                        if (o == null || ReferenceEquals(o, item)) continue;
                        if (shape.Intersects(o.modifiedShape))
                        {
                            __result = sm;
                            return false;
                        }
                    }
                }
                sm.numTransfer = 1;
                sm.priority = 4;
                __result = sm;
                return false;
            }
            catch
            {
                return true;
            }
        }

        // 与 GameGridInventory.GetGridPosition 完全一致（私有方法）：按鼠标点吸附到格子锚点。
        internal static GridShape SnapToGrid(GameGridInventory inv, Vector2 screenPos, GridShape shape)
        {
            float num = UISettings.current.gridSize;
            float w = (float)(shape.maxX - shape.minX + 1) * num;
            float h = (float)(shape.maxY - shape.minY + 1) * num;
            Vector2 p = inv.rectTransform.InverseTransformPoint(screenPos);
            p.y = 0f - p.y;
            p.x -= w / 2f;
            p.y -= h / 2f;
            return new GridShapeBuilder(shape).SetPosition((int)Math.Round(p.x / num), (int)Math.Round(p.y / num)).Build();
        }
    }

    /// <summary>
    /// v3.34.0：两张海底宝箱互相拖拽 → 直接交换位置（占格相同，6×4 或旋转后的 4×6 都可互换）。
    /// 原版把「拖到另一件物品上」当放入容器处理（上锁宝箱内格拒收 → 永远标红），这里在拖拽结束后补一次交换。
    /// </summary>
    [HarmonyPatch(typeof(ItemMouseDragHandler), "EndDrag")]
    internal static class AfterhourChestSwapPatch
    {
        private static readonly FieldInfo LastItemField = AccessTools.Field(typeof(ItemMouseDragHandler), "lastItem");
        private static readonly FieldInfo CurrentItemField = AccessTools.Field(typeof(ItemMouseDragHandler), "currentItem");

        private static void Postfix(ItemMouseDragHandler __instance)
        {
            try
            {
                if (__instance == null) return;
                GameItem last = LastItemField != null ? LastItemField.GetValue(__instance) as GameItem : null;
                GameItem cur = CurrentItemField != null ? CurrentItemField.GetValue(__instance) as GameItem : null;
                if (last == null || cur == null || ReferenceEquals(last, cur)) return;
                if (!SeaChests.IsSeaChest(last) || !SeaChests.IsSeaChest(cur)) return;
                EmporiumEntry emp = EmporiumEntry.Instance;
                if (emp == null || emp.afterhourInventory == null) return;
                GameGridInventory inv = emp.afterhourInventory;
                if (!ReferenceEquals(last.parentInventory, inv) || !ReferenceEquals(cur.parentInventory, inv)) return;

                GridShape sa = cur.modifiedShape, sb = last.modifiedShape;
                if (sa == null || sb == null) return;
                if (sa.globalWidth != sb.globalWidth || sa.globalHeight != sb.globalHeight)
                {
                    // 占格不同（例如一张旋转过）时也允许交换：交换的是各自的锚点 + 朝向。
                }
                inv.Expel(cur);
                inv.Expel(last);
                cur.modifiedShape = new GridShapeBuilder(sa).SetTransform(sb).Build();
                last.modifiedShape = new GridShapeBuilder(sb).SetTransform(sa).Build();
                inv.UncheckedAccept(cur);
                inv.UncheckedAccept(last);
                try { cur.ValidateShapeState(); } catch { }
                try { last.ValidateShapeState(); } catch { }
                try { OverlayHandler.current.UpdateInventoryStateUI(); } catch { }
                Debug.Log("[DredgeFishing] afterhour chests swapped");
            }
            catch (Exception e)
            {
                Debug.LogWarning("[DredgeFishing] chest swap failed: " + e.Message);
            }
        }
    }
}