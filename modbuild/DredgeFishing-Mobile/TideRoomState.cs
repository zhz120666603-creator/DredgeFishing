﻿using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using UnityEngine;

namespace DredgeFishing
{
    /// <summary>鱼缸里一条观赏鱼的存档快照（取出时按此数据重建原物品）。</summary>
    [Serializable]
    public class TankFishEntry
    {
        public string uid;
        public string id;
        public string name;
        public string spritePath;
        public string atlasPath;
        public bool useMod;
        public float cm;
        public int grade = -1;
        public long value;
        public int weightG;
        public bool aberration;
        public int enchant; // 灵鱼附魔标记：0 无 / 1 品质 / 2 体重 / 3 体长 / 4 价值
        public int feedDay = -1;   // v3.11.40 喂食生态：最近一次吃食的游戏日（dayCounter）
        public int feedCount;      // 当天已吃次数（每天最多 2 次）
        public float growScale = 1f; // v3.11.42 喂食后的视觉成长倍率（1 = 刚入缸的原始大小，上限 MaxVisualGrow）
        // v3.11.43 售价公式随机项与年龄：入缸快照保存、取出时还原，保证喂大后按新鱼价体系重算不丢加成
        public int age = 0; // 0 = 旧档未记录；记录的是 FISH_AGE_TAG（游戏日）
        public float qualMul;
        public float varMul;
        public float luckyMul;
        public float relicMul;
    }

    /// <summary>祭坛祝福条目：id = AltarSystem.Bless* 常量，left = 剩余生效次数（一次性祝福为 1）。</summary>
    [Serializable]
    public class BlessEntry
    {
        public int id;
        public int left;
    }

    /// <summary>v3.14.0 潮汐收藏室遗物自由摆放布局：设计坐标中心 / 等比缩放 / 水平翻转。</summary>
    [Serializable]
    public class RelicLayoutEntry
    {
        public string kind;
        public float x;
        public float y;
        public float scale = 1f;
        public bool flip;
    }

    [Serializable]
    internal class TideRoomSaveData
    {
        // v3.13.0：3 = 增加 rev/stamp 修订号，并在存档内 modData 再写一份（三重保险：图鉴书标签 / 存档内 modData / ModData 目录文件）
        public int ver;
        public int rev;          // 状态修订号：每次 Save +1，读档时选「修订号最新」的来源
        public long stamp;       // 保存时的 UTC Ticks（仅作同修订号时的兜底比较）
        // 本存档标识：仅用于校验备份是否属于当前存档，避免串档
        public string runKey = "";
        public int saveSlot = -1;
        public string tankBlob = "";
        public string blessBlob = "";
        public string placed = "";
        public RelicLayoutEntry[] relicLayout; // v3.14.0 遗物自由摆放的位置/缩放/翻转；旧档没有时按默认展位
        public TankFishEntry[] tank;
        public int bellDay = -1;
        // 石祭坛
        public int altarPoints;
        public int altarTotal;
        public int altarBlessing;       // 旧版单祝福字段：保留读写，兼容旧存档
        public int altarBlessingLeft;
        public BlessEntry[] blessList;  // v3.11.26：可并存的全部祝福
        // 深空潮汐鱼汛
        public int tideWeek = -1;
        public int tideStartWeekday = -1;
        public int tideStartDay = -1;
        public int tideKind;
        public string tideFishA = "";
        public string tideFishB = "";
        public int nextTideStartWeekday = -1;
        public int nextTideKind;
        public string nextTideFishA = "";
        public string nextTideFishB = "";
        // 灵鱼
        public int spiritRollDay = -1;
        public int spiritPresentDay = -1;
        public int spiritBuffEndDay = -1;
        public int spiritCaught;
        public int guideGift; // 0 未摆货，1 空间不足待领取，2 已领取
        // v3.11.1 银河钓场每日抛竿次数
        public int fishCastDay = -1;
        public int fishCastCount;
        // v3.15.0 鱼类成就（解锁 ID 集合 + 累计统计，见 FishAchievements.ExportBlob）
        public string achBlob = "";
        // v3.23.0 邪神赐福：永久刷新次数加成 + 赐福界面皮肤（0=海洋之息 / 1=深渊邪神）
        public int blessRefreshBonus;
        public int blessSkin;
        // v3.33.0 理智值系统（-1 = 旧档未初始化，读档后按满理智 100 处理）
        public int sanity = -1;
        public int sanityFishDay = -1;
        public int sanityFishCount;
        public int sanityMadDay = -1;
        // v3.35.0 新 NPC 状态：邪教分子累计收购次数 / 农妇吃下的畸变鱼数 / 贵族订单
        public int cultBought;
        public int farmwifeFed;
        // v3.46：周二收购商累计收购的畸变鱼数 / 三位收鱼 NPC 被报警或击杀后的永久退场标记（0/1）
        public int buyerMutatedFish;
        public int cultGone;
        public int farmwifeGone;
        public int buyerGone;
        public int cultRulesV346;   // 1=已按 v3.46 阈值迁移过旧档
        public int nobleOrderDay = -1;
        public string nobleOrderFish = "";
        public float nobleOrderCm;
        public int nobleOrderDoneDay = -1;
        // v3.47.0：旧日封箱保底计数（连续未出稀有 / 连续未出传说）
        public int sealedSinceRare;
        public int sealedSinceLegend;
    }

    /// <summary>
    /// 潮汐收藏室的本存档状态：13 件藏品的固定摆放、中央鱼缸里的鱼、幽灵船钟的每日首竿日期。
    /// 全部存在本存档「暗涌图鉴」物品的 DREDGE_ROOM_TAG 上，随存档走、不串档。
    /// 藏品能力只在摆进收藏室时生效（IsActive），同名不叠加。
    /// </summary>
    public static class TideRoomState
    {
        public const string RoomTag = "DREDGE_ROOM_TAG";
        public const int TankCapacity = 16;

        private static readonly HashSet<string> _placed = new HashSet<string>(StringComparer.Ordinal);
        private static readonly Dictionary<string, RelicLayoutEntry> _relicLayout = new Dictionary<string, RelicLayoutEntry>(StringComparer.Ordinal);
        private static readonly List<TankFishEntry> _tank = new List<TankFishEntry>();
        private static int _bellDay = -1;

        // v3.13.0：只有「已真正读过一次档 / 已开新游戏」之后才允许 Save 落盘。
        // 读档途中（OnGameLoadedInit 之后到 LoadFromBook 之前）任何存档事件都不得用空内存覆盖图鉴书标签和本地备份。
        private static bool _stateReady;
        private static int _rev;
        private const string ModDataKey = "tide_room_state";
        private const string SrcBook = "book_tag";
        private const string SrcModData = "save_moddata";
        private const string SrcBackup = "local_backup";

        // ---- v3.11.0 新状态（与 TideRoomSaveData 对应，全部随「暗涌图鉴」保存） ----
        internal static int _altarPoints, _altarTotal, _altarBlessing, _altarBlessingLeft;
        // v3.11.26：祭坛祝福可并存（同类型再次求得会合并次数，不同类型各占一条）
        private static readonly List<BlessEntry> _blessings = new List<BlessEntry>();
        // v3.23.0：每张卡额外可刷新次数（「刷新装置」永久累加）；赐福界面皮肤 0=海洋之息 1=深渊邪神
        internal static int _blessRefreshBonus = 0, _blessSkin = 1;
        // v3.33.0 理智值：_sanity < 0 表示本档还没初始化（按 100 处理）；_sanityFishDay/_sanityFishCount 当日钓场抛竿计数；
        // _sanityMadDay 记录「疯狂状态被治安部带走戒毒跳过一天」的最后一次触发日，防止同一天重复触发。
        internal static int _sanity = -1, _sanityFishDay = -1, _sanityFishCount, _sanityMadDay = -1;
        // v3.35.0 新 NPC：邪教分子累计收购次数（累计到阈值后外观变异）、农妇吃下的畸变鱼数、贵族订单（品种 + 最低体长 + 完成日）
        internal static int _cultBought, _farmwifeFed;
        internal static int _buyerMutatedFish;
        internal static int _cultGone, _farmwifeGone, _buyerGone;   // v3.46：1=被报警/击杀后永久退场
        internal static int _cultRulesV346 = 1;   // 新档默认已是最新规则；读旧档（字段缺失=0）时才做一次迁移
        internal static int _nobleOrderDay = -1, _nobleOrderDoneDay = -1;
        internal static string _nobleOrderFish = "";
        internal static float _nobleOrderCm;
        internal static int _sealedSinceRare, _sealedSinceLegend;
        internal static int _tideWeek = -1, _tideStartWeekday = -1, _tideStartDay = -1, _tideKind;
        internal static string _tideFishA = "", _tideFishB = "";
        internal static int _nextTideStartWeekday = -1, _nextTideKind;
        internal static string _nextTideFishA = "", _nextTideFishB = "";
        internal static int _spiritRollDay = -1, _spiritPresentDay = -1, _spiritBuffEndDay = -1;
        internal static int _spiritCaught;
        internal static int GuideGiftState { get; private set; }
        internal static void SetGuideGiftState(int value)
        {
            if (!_stateReady || value <= GuideGiftState || value > 2) return;
            GuideGiftState = value;
            Save();
        }
        internal static int _fishCastDay = -1, _fishCastCount;

        public static int AltarPoints { get { return _altarPoints; } }
        public static int AltarTotal { get { return _altarTotal; } }
        public static IReadOnlyList<BlessEntry> Blessings { get { return _blessings; } }
        /// <summary>v3.23.0：每次赐福时每张卡额外可刷新的次数（来自「刷新装置」祝福，永久累加）。</summary>
        public static int BlessRefreshBonus { get { return Mathf.Max(0, _blessRefreshBonus); } }
        /// <summary>v3.23.0：赐福界面皮肤 0=海洋之息 1=深渊邪神（下次打开沿用）。</summary>
        public static int BlessSkin { get { return _blessSkin == 0 ? 0 : 1; } }

        // ---- v3.33.0 理智值 ----
        public static bool IsSanityUninitialized { get { return _sanity < 0; } }
        public static int Sanity { get { return _sanity < 0 ? 100 : Mathf.Clamp(_sanity, 0, 100); } }
        public static int AddSanity(int delta)
        {
            int cur = Sanity;
            int v = Mathf.Clamp(cur + delta, 0, 100);
            if (_sanity != v) { _sanity = v; Save(); }
            return _sanity;
        }
        public static void SetSanity(int v)
        {
            v = Mathf.Clamp(v, 0, 100);
            if (_sanity != v) { _sanity = v; Save(); }
        }
        public static int SanityFishDay { get { return _sanityFishDay; } }
        public static int SanityFishCount { get { return _sanityFishCount; } }
        public static void SetSanityCast(int day, int count)
        {
            if (_sanityFishDay != day || _sanityFishCount != count)
            {
                _sanityFishDay = day; _sanityFishCount = count; Save();
            }
        }
        public static int SanityMadDay
        {
            get { return _sanityMadDay; }
            set { if (_sanityMadDay != value) { _sanityMadDay = value; Save(); } }
        }

        // ---- v3.35.0 新 NPC 状态 ----
        public static int CultBought { get { return _cultBought; } }
        public static int FarmwifeFed { get { return _farmwifeFed; } }
        public static int NobleOrderDay { get { return _nobleOrderDay; } }
        public static string NobleOrderFish { get { return _nobleOrderFish ?? ""; } }
        public static float NobleOrderCm { get { return _nobleOrderCm; } }
        public static int NobleOrderDoneDay { get { return _nobleOrderDoneDay; } }

        public static void AddCultBought(int n = 1)
        {
            int v = Mathf.Max(0, _cultBought + n);
            if (v != _cultBought) { _cultBought = v; Save(); }
        }
        public static void SetCultBought(int v)
        {
            v = Mathf.Max(0, v);
            if (v != _cultBought) { _cultBought = v; Save(); }
        }
        public static void AddFarmwifeFed(int n = 1)
        {
            int v = Mathf.Max(0, _farmwifeFed + n);
            if (v != _farmwifeFed) { _farmwifeFed = v; Save(); }
        }
        public static void SetFarmwifeFed(int v)
        {
            v = Mathf.Max(0, v);
            if (v != _farmwifeFed) { _farmwifeFed = v; Save(); }
        }
        // ---- v3.46：周二收购商畸变计数 + 收鱼 NPC 永久退场标记 ----
        public static int BuyerMutatedFish { get { return _buyerMutatedFish; } }
        public static bool CultGone { get { return _cultGone != 0; } }
        public static bool FarmwifeGone { get { return _farmwifeGone != 0; } }
        public static bool BuyerGone { get { return _buyerGone != 0; } }
        public static void AddBuyerMutatedFish(int n = 1)
        {
            int v = Mathf.Max(0, _buyerMutatedFish + n);
            if (v != _buyerMutatedFish) { _buyerMutatedFish = v; Save(); }
        }
        public static void SetCultGone()
        {
            if (_cultGone != 1) { _cultGone = 1; Save(); }
        }
        public static void SetFarmwifeGone()
        {
            if (_farmwifeGone != 1) { _farmwifeGone = 1; Save(); }
        }
        public static void SetBuyerGone()
        {
            if (_buyerGone != 1) { _buyerGone = 1; Save(); }
        }
        public static void SetNobleOrder(int day, string fishId, float cm)
        {
            _nobleOrderDay = day;
            _nobleOrderFish = fishId ?? "";
            _nobleOrderCm = Mathf.Max(0f, cm);
            _nobleOrderDoneDay = -1;
            Save();
        }
        public static void MarkNobleOrderDone(int day)
        {
            if (_nobleOrderDoneDay != day) { _nobleOrderDoneDay = day; Save(); }
        }
        public static void ClearNobleOrder()
        {
            _nobleOrderDay = -1; _nobleOrderFish = ""; _nobleOrderCm = 0f; _nobleOrderDoneDay = -1;
            Save();
        }

        public static void GetSealedBoxPity(out bool forceRare, out bool forceLegend)
        {
            forceLegend = _sealedSinceLegend + 1 >= 60;
            forceRare = _sealedSinceRare + 1 >= 10;
        }

        /// <summary>rarity: 0=普通 1=精良 2=稀有 3=传说；稀有重置 10 箱计数，传说同时重置 10/60 箱计数。</summary>
        public static void RecordSealedBoxResult(int rarity)
        {
            if (rarity >= 3) { _sealedSinceRare = 0; _sealedSinceLegend = 0; }
            else if (rarity >= 2) { _sealedSinceRare = 0; _sealedSinceLegend = Mathf.Max(0, _sealedSinceLegend + 1); }
            else { _sealedSinceRare++; _sealedSinceLegend++; }
            Save();
        }

        public static void AddBlessRefreshBonus(int n)
        {
            _blessRefreshBonus = Mathf.Clamp(_blessRefreshBonus + n, 0, 9);
            Save();
        }

        public static void SetBlessSkin(int skin)
        {
            int s = skin == 0 ? 0 : 1;
            if (_blessSkin == s) return;
            _blessSkin = s;
            Save();
        }

        /// <summary>v3.23.0「质变」：清空当前全部祝福，并按给定编号重建（每项按常规次数入列）。</summary>
        public static void ReplaceAllBlessings(List<int> ids)
        {
            _blessings.Clear();
            if (ids != null)
            {
                for (int i = 0; i < ids.Count; i++)
                {
                    int id = ids[i];
                    if (id < 1 || id > AltarSystem.BlessCount) continue;
                    int left = id == AltarSystem.BlessSacrificeEcho ? 2 : AltarSystem.BlessingCharges(id);
                    AddBlessing(id, Mathf.Max(1, left));
                }
            }
            SyncLegacyBlessingFields();
        }

        /// <summary>当前是否持有某种祝福（该类型至少还有 1 次剩余）。</summary>
        public static bool HasBlessing(int id)
        {
            if (id <= 0) return false;
            for (int i = 0; i < _blessings.Count; i++)
            {
                BlessEntry e = _blessings[i];
                if (e != null && e.id == id && e.left > 0) return true;
            }
            return false;
        }

        /// <summary>某种祝福的剩余总次数（多条同类型会累加）。</summary>
        public static int BlessingLeft(int id)
        {
            if (id <= 0) return 0;
            int n = 0;
            for (int i = 0; i < _blessings.Count; i++)
            {
                BlessEntry e = _blessings[i];
                if (e != null && e.id == id && e.left > 0) n += e.left;
            }
            return n;
        }

        /// <summary>求得一条祝福：同类型已存在则叠加次数，不同类型各自并存。</summary>
        public static void AddBlessing(int id, int left)
        {
            if (id <= 0) return;
            if (left <= 0) left = 1;
            for (int i = 0; i < _blessings.Count; i++)
            {
                BlessEntry e = _blessings[i];
                if (e != null && e.id == id)
                {
                    e.left = Math.Max(1, e.left) + left;
                    SyncLegacyBlessingFields();
                    return;
                }
            }
            _blessings.Add(new BlessEntry { id = id, left = left });
            SyncLegacyBlessingFields();
        }

        /// <summary>消耗一次某种祝福；用尽后移除该条。返回是否消耗成功。</summary>
        public static bool ConsumeBlessing(int id, int amount = 1)
        {
            if (id <= 0 || amount <= 0) return false;
            for (int i = 0; i < _blessings.Count; i++)
            {
                BlessEntry e = _blessings[i];
                if (e == null || e.id != id || e.left <= 0) continue;
                e.left -= amount;
                if (e.left <= 0) _blessings.RemoveAt(i);
                SyncLegacyBlessingFields();
                return true;
            }
            return false;
        }

        private static void SyncLegacyBlessingFields()
        {
            // 旧版字段只能存一条：同步写第一条，旧版本回退读档时不至于全丢。
            BlessEntry first = null;
            for (int i = 0; i < _blessings.Count; i++)
            {
                BlessEntry e = _blessings[i];
                if (e != null && e.id > 0 && e.left > 0) { first = e; break; }
            }
            if (first != null)
            {
                _altarBlessing = first.id;
                _altarBlessingLeft = first.left;
            }
            else
            {
                _altarBlessing = 0;
                _altarBlessingLeft = 0;
            }
        }
        public static string TideFishA { get { return _tideFishA; } }
        public static string TideFishB { get { return _tideFishB; } }
        public static int SpiritCaught { get { return _spiritCaught; } }

        public static int PlacedCount { get { return _placed.Count; } }
        public static int TankCount { get { return _tank.Count; } }
        public static IReadOnlyList<TankFishEntry> TankFish { get { return _tank; } }

        public static bool IsActive(string kind)
        {
            return !string.IsNullOrEmpty(kind) && _placed.Contains(kind);
        }

        public static bool IsPlaced(string kind)
        {
            return !string.IsNullOrEmpty(kind) && _placed.Contains(kind);
        }

        /// <summary>v3.20.0：把当前已摆放的遗物种类追加到指定列表（供遗物成就兜底扫描）。</summary>
        public static void AppendPlacedTreasures(List<string> buffer)
        {
            if (buffer == null) return;
            foreach (string k in _placed) buffer.Add(k);
        }

        /// <summary>v3.14.0：读取某件已摆放遗物的自由摆放布局；没有记录时返回 false（使用 UI 默认展位）。</summary>
        public static bool TryGetRelicLayout(string kind, out float x, out float y, out float scale, out bool flip)
        {
            x = 0f; y = 0f; scale = 1f; flip = false;
            if (string.IsNullOrEmpty(kind)) return false;
            RelicLayoutEntry e;
            if (!_relicLayout.TryGetValue(kind, out e) || e == null) return false;
            x = e.x; y = e.y; scale = e.scale; flip = e.flip;
            return true;
        }

        /// <summary>v3.14.0：保存某件已摆放遗物的位置 / 缩放 / 翻转，并写入三重存档渠道。</summary>
        public static void SetRelicLayout(string kind, float x, float y, float scale, bool flip)
        {
            if (string.IsNullOrEmpty(kind) || !_placed.Contains(kind)) return;
            if (float.IsNaN(x) || float.IsInfinity(x) || float.IsNaN(y) || float.IsInfinity(y)) return;
            if (float.IsNaN(scale) || float.IsInfinity(scale) || scale <= 0f) scale = 1f;
            scale = Mathf.Clamp(scale, 0.25f, 4f);
            RelicLayoutEntry e;
            if (!_relicLayout.TryGetValue(kind, out e) || e == null) e = new RelicLayoutEntry();
            e.kind = kind; e.x = x; e.y = y; e.scale = scale; e.flip = flip;
            _relicLayout[kind] = e;
            Save();
        }

        // ------------------------------------------------------------------ 存档读写

        /// <summary>新游戏初始化完成后调用：允许 Save 把空收藏室写进新存档。</summary>
        public static void MarkNewGameReady()
        {
            _rev = 0;
            _stateReady = true;
        }

        /// <summary>读档开始前调用（OnGameLoadedInit）：在 LoadFromBook 完成前禁止任何 Save 写入。</summary>
        public static void PrepareForLoad()
        {
            _stateReady = false;
        }

        public static void ResetForNewGame()
        {
            _stateReady = false;
            GuideGiftState = 0;
            _placed.Clear();
            _relicLayout.Clear();
            _tank.Clear();
            _bellDay = -1;
            _altarPoints = 0; _altarTotal = 0; _altarBlessing = 0; _altarBlessingLeft = 0;
            _blessings.Clear();
            _blessRefreshBonus = 0; _blessSkin = 1;
            _sanity = -1; _sanityFishDay = -1; _sanityFishCount = 0; _sanityMadDay = -1;
            _cultBought = 0; _farmwifeFed = 0;
            _buyerMutatedFish = 0; _cultGone = 0; _farmwifeGone = 0; _buyerGone = 0; _cultRulesV346 = 1;
            _nobleOrderDay = -1; _nobleOrderFish = ""; _nobleOrderCm = 0f; _nobleOrderDoneDay = -1;
            _sealedSinceRare = 0; _sealedSinceLegend = 0;
            _tideWeek = -1; _tideStartWeekday = -1; _tideStartDay = -1; _tideKind = 0;
            _tideFishA = ""; _tideFishB = "";
            _nextTideStartWeekday = -1; _nextTideKind = 0; _nextTideFishA = ""; _nextTideFishB = "";
            _spiritRollDay = -1; _spiritPresentDay = -1; _spiritBuffEndDay = -1; _spiritCaught = 0;
            _fishCastDay = -1; _fishCastCount = 0;
            _rev = 0;
            try { FishAchievements.ResetForNewGame(); } catch { }
        }

        /// <summary>
        /// 读档完成后调用：从当前存档里「暗涌图鉴」的 ROOM_TAG 还原收藏室状态。
        /// v3.13.0：三重存档渠道（图鉴书标签 / 存档内 PlayerStore.modData / ModData 目录滚动备份），
        /// 按修订号 rev 取最新的一份，而不是「哪边鱼多选哪边」；
        /// 只有读档真正完成后才允许 Save 写入，防止加载途中被空内存覆盖。
        /// </summary>
        public static void LoadFromBook()
        {
            ResetForNewGame();
            _stateReady = false;
            _rev = 0;
            try
            {
                if (EmporiumEntry.Instance == null || PlayerStore.Instance == null)
                {
                    Debug.LogWarning("[DredgeFishing] tide room load skipped: inventory/player not ready");
                    return;
                }

                bool earlierDay = IsLoadedEarlierDay();
                TideRoomSaveData best = null;
                string bestSrc = null;

                // 1) 图鉴书标签：扫描当前存档里所有「暗涌图鉴」，不再只看第一本。
                List<GameItem> books = FindBooks();
                for (int i = 0; i < books.Count; i++)
                {
                    string raw = ReadRoomTag(books[i]);
                    ConsiderCandidate(ParseRoomData(raw, "book"), SrcBook, ref best, ref bestSrc);
                }

                // 2) 存档内 modData：跟着槽位存档文件一起走，不怕图鉴书被换/丢/重复。
                string modRaw = null;
                try { modRaw = ModHelper.GetModData(DredgeFishingMod.ModId, ModDataKey, null); } catch { modRaw = null; }
                ConsiderCandidate(ParseRoomData(modRaw, "moddata"), SrcModData, ref best, ref bestSrc);

                // 3) ModData 目录本地备份（当前 + 上一份 + 旧版命名）。
                // 「更早某一天」的历史档不读取本地文件备份，避免把最新一天的鱼带进旧档（标签与存档内 modData 仍可用）。
                if (!earlierDay)
                {
                    List<string> backups = ReadBackupCandidates();
                    for (int i = 0; i < backups.Count; i++)
                    {
                        ConsiderCandidate(ParseRoomData(backups[i], "backup"), SrcBackup, ref best, ref bestSrc);
                    }
                }
                else
                {
                    Debug.Log("[DredgeFishing] tide room earlier-day load: local file backup skipped (tag/modData still used).");
                }

                if (best != null)
                {
                    _rev = Math.Max(0, best.rev);
                    ApplyData(best);
                    _stateReady = true;
                    Debug.Log("[DredgeFishing] tide room loaded. fish=" + _tank.Count + " src=" + bestSrc +
                              " rev=" + best.rev + " ver=" + best.ver);
                    // 三个渠道统一刷成同一份最新数据（含补写缺失渠道、升级旧格式 rev）。
                    Save();
                }
                else
                {
                    _stateReady = true;
                }
            }
            catch (Exception e)
            {
                _stateReady = false;
                Debug.LogWarning("[DredgeFishing] tide room load failed: " + e.Message);
            }
        }

        private static string ReadRoomTag(GameItem book)
        {
            if (book == null || !book.IsTag(RoomTag)) return null;
            try { return book.GetTagReadonly(RoomTag).GetString(); } catch { return null; }
        }

        private static TideRoomSaveData ParseRoomData(string raw, string kind)
        {
            if (string.IsNullOrEmpty(raw)) return null;
            try
            {
                TideRoomSaveData d = JsonUtility.FromJson<TideRoomSaveData>(raw);
                if (d == null) return null;
                return RunMatchesCurrent(d) ? d : null;
            }
            catch (Exception e)
            {
                Debug.LogWarning("[DredgeFishing] tide room " + kind + " parse failed: " + e.Message);
                return null;
            }
        }

        private static bool RunMatchesCurrent(TideRoomSaveData d)
        {
            if (d == null) return false;
            string run = CurrentRunId();
            if (!string.IsNullOrEmpty(d.runKey) && !string.IsNullOrEmpty(run) && d.runKey != run) return false;
            // 不再强制比较 saveSlot：复制存档会换槽但 runID 相同，slot 只是元信息，不能因为换槽就丢掉鱼。
            return true;
        }

        private static void ConsiderCandidate(TideRoomSaveData data, string src, ref TideRoomSaveData best, ref string bestSrc)
        {
            if (data == null) return;
            if (best == null || BetterRoomData(data, best))
            {
                best = data;
                bestSrc = src;
            }
        }

        /// <summary>修订号优先，其次保存时间，再次鱼数量与其它进度；旧版没有 rev/stamp 时自然退化为「鱼多者优先」。</summary>
        private static bool BetterRoomData(TideRoomSaveData a, TideRoomSaveData b)
        {
            if (b == null) return true;
            if (a.rev != b.rev) return a.rev > b.rev;
            if (a.stamp != b.stamp) return a.stamp > b.stamp;
            int ac = CountTankEntries(a), bc = CountTankEntries(b);
            if (ac != bc) return ac > bc;
            return StateWeight(a) > StateWeight(b);
        }

        private static int StateWeight(TideRoomSaveData d)
        {
            if (d == null) return 0;
            int n = 0;
            if (!string.IsNullOrEmpty(d.placed)) n += 2;
            if (!string.IsNullOrEmpty(d.blessBlob) || (d.blessList != null && d.blessList.Length > 0) || d.altarBlessing > 0) n++;
            if (d.altarPoints > 0 || d.altarTotal > 0) n++;
            if (d.tideStartDay >= 0 || d.tideWeek >= 0) n++;
            if (d.spiritCaught > 0) n++;
            if (d.guideGift > 0) n++;
            if (d.bellDay >= 0) n++;
            if (!string.IsNullOrEmpty(d.achBlob)) n += 2;
            return n;
        }

        /// <summary>把一份存档数据套用到当前内存状态；返回是否触发了鱼价重算（需要回写标签）。</summary>
        private static bool ApplyData(TideRoomSaveData data)
        {
            if (data == null) return false;
            bool revalued = false;
            if (!string.IsNullOrEmpty(data.placed))
            {
                string[] kinds = data.placed.Split(',');
                for (int i = 0; i < kinds.Length; i++)
                {
                    string k = kinds[i] == null ? "" : kinds[i].Trim();
                    try { if (SpecialTreasures.Find(k) != null) _placed.Add(k); } catch { }
                }
            }
            // v3.14.0 遗物自由摆放布局（只保留仍在收藏室里的遗物；旧档没有该数组时留空走默认展位）
            _relicLayout.Clear();
            if (data.relicLayout != null)
            {
                for (int i = 0; i < data.relicLayout.Length; i++)
                {
                    RelicLayoutEntry e = data.relicLayout[i];
                    if (e == null || string.IsNullOrEmpty(e.kind) || !_placed.Contains(e.kind)) continue;
                    float x = e.x, y = e.y, s = e.scale;
                    if (float.IsNaN(x) || float.IsInfinity(x) || float.IsNaN(y) || float.IsInfinity(y)) continue;
                    if (float.IsNaN(s) || float.IsInfinity(s) || s <= 0f) s = 1f;
                    s = Mathf.Clamp(s, 0.25f, 4f);
                    RelicLayoutEntry copy = new RelicLayoutEntry();
                    copy.kind = e.kind; copy.x = x; copy.y = y; copy.scale = s; copy.flip = e.flip;
                    _relicLayout[e.kind] = copy;
                }
            }

            // 鱼缸：优先纯字符串块 tankBlob（v3.11.56+），没有时再读旧格式的 tank 数组。
            List<TankFishEntry> tank = null;
            if (!string.IsNullOrEmpty(data.tankBlob))
            {
                try { tank = DecodeTankBlob(data.tankBlob); } catch { tank = null; }
            }
            if ((tank == null || tank.Count == 0) && data.tank != null && data.tank.Length > 0)
            {
                tank = new List<TankFishEntry>();
                for (int i = 0; i < data.tank.Length; i++)
                {
                    if (data.tank[i] != null) tank.Add(data.tank[i]);
                }
            }
            if (tank != null)
            {
                for (int i = 0; i < tank.Count && _tank.Count < TankCapacity; i++)
                {
                    try
                    {
                        TankFishEntry e = tank[i];
                        if (e == null || string.IsNullOrEmpty(e.id)) continue;
                        if (string.IsNullOrEmpty(e.uid)) e.uid = NextUid();
                        // v3.11.39：旧存档里没有品级的鱼，读档即补全（畸变→7，其余按售价倍率反推，兜底「普通」）
                        if (e.grade < 0 || e.grade >= Loc.GradeCount)
                            e.grade = FishHoverInfo.ResolveGrade(-1, DredgeFishingMod.FindFishRecord(e.id), e.value);
                        // v3.11.43：读档时把旧价目表存下的鱼价统一按新公式重算。
                        FishRecord loadRec = DredgeFishingMod.FindFishRecord(e.id);
                        if (loadRec != null)
                        {
                            long nv = ComputeEntryValue(loadRec, e);
                            if (nv != e.value) { e.value = nv; revalued = true; }
                        }
                        _tank.Add(e);
                    }
                    catch (Exception ex)
                    {
                        // 单条坏数据只跳过该条，不再让整座鱼缸/整个收藏室被清空。
                        Debug.LogWarning("[DredgeFishing] tide room skip bad fish entry: " + ex.Message);
                    }
                }
            }

            _bellDay = data.bellDay;
            _altarPoints = data.altarPoints; _altarTotal = data.altarTotal;
            _blessRefreshBonus = Mathf.Clamp(data.blessRefreshBonus, 0, 9);
            _blessSkin = data.blessSkin == 0 ? 0 : 1;
            _sanity = data.sanity < 0 ? -1 : Mathf.Clamp(data.sanity, 0, 100);
            _sanityFishDay = data.sanityFishDay;
            _sanityFishCount = Mathf.Max(0, data.sanityFishCount);
            _sanityMadDay = data.sanityMadDay;
            _cultBought = Mathf.Max(0, data.cultBought);
            _cultRulesV346 = data.cultRulesV346 != 0 ? 1 : 0;
            // 旧档兼容：旧版阈值 5 时已变异的存档（5~7 条）提升到新版轻度门槛，避免读档后外观退回正常人。
            // 只迁移一次（新档/迁移后 field=1），避免新档 5~7 条被反复抬到 8。
            if (_cultRulesV346 == 0)
            {
                if (_cultBought >= 5 && _cultBought < CultNpc.MutateLightAt) _cultBought = CultNpc.MutateLightAt;
                _cultRulesV346 = 1;
            }
            _farmwifeFed = Mathf.Max(0, data.farmwifeFed);
            _buyerMutatedFish = Mathf.Max(0, data.buyerMutatedFish);
            _cultGone = data.cultGone != 0 ? 1 : 0;
            _farmwifeGone = data.farmwifeGone != 0 ? 1 : 0;
            _buyerGone = data.buyerGone != 0 ? 1 : 0;
            _nobleOrderDay = data.nobleOrderDay;
            _nobleOrderFish = data.nobleOrderFish ?? "";
            _nobleOrderCm = Mathf.Max(0f, data.nobleOrderCm);
            _nobleOrderDoneDay = data.nobleOrderDoneDay;
            // v3.47.0：旧存档里的收藏家「畸变鱼」订单清空；新订单只认 13 件畸变造物。
            if (!string.IsNullOrEmpty(_nobleOrderFish) && !DredgeMaterials.IsCraftedId(_nobleOrderFish))
            {
                _nobleOrderDay = -1; _nobleOrderFish = ""; _nobleOrderCm = 0f; _nobleOrderDoneDay = -1;
            }
            _sealedSinceRare = Mathf.Max(0, data.sealedSinceRare);
            _sealedSinceLegend = Mathf.Max(0, data.sealedSinceLegend);
            _blessings.Clear();
            List<BlessEntry> bless = null;
            if (!string.IsNullOrEmpty(data.blessBlob))
            {
                try { bless = DecodeBlessBlob(data.blessBlob); } catch { bless = null; }
            }
            if ((bless == null || bless.Count == 0) && data.blessList != null && data.blessList.Length > 0)
            {
                bless = new List<BlessEntry>();
                for (int i = 0; i < data.blessList.Length; i++)
                {
                    if (data.blessList[i] != null) bless.Add(data.blessList[i]);
                }
            }
            if (bless != null)
            {
                for (int i = 0; i < bless.Count; i++)
                {
                    try
                    {
                        BlessEntry be = bless[i];
                        if (be == null || be.id <= 0) continue;
                        // 同类型合并，保证列表里一种祝福只占一条
                        bool merged = false;
                        for (int k = 0; k < _blessings.Count; k++)
                        {
                            if (_blessings[k].id == be.id) { _blessings[k].left += Math.Max(1, be.left); merged = true; break; }
                        }
                        if (!merged) _blessings.Add(new BlessEntry { id = be.id, left = Math.Max(1, be.left) });
                    }
                    catch { }
                }
            }
            else if (data.altarBlessing > 0)
            {
                // 旧存档迁移：旧版只有单条 altarBlessing / altarBlessingLeft
                _blessings.Add(new BlessEntry { id = data.altarBlessing, left = Math.Max(1, data.altarBlessingLeft) });
            }
            SyncLegacyBlessingFields();
            _tideWeek = data.tideWeek; _tideStartWeekday = data.tideStartWeekday;
            _tideStartDay = data.tideStartDay; _tideKind = data.tideKind;
            _tideFishA = data.tideFishA ?? ""; _tideFishB = data.tideFishB ?? "";
            _nextTideStartWeekday = data.nextTideStartWeekday; _nextTideKind = data.nextTideKind;
            _nextTideFishA = data.nextTideFishA ?? ""; _nextTideFishB = data.nextTideFishB ?? "";
            _spiritRollDay = data.spiritRollDay; _spiritPresentDay = data.spiritPresentDay;
            _spiritBuffEndDay = data.spiritBuffEndDay;
            _spiritCaught = Mathf.Max(0, data.spiritCaught);
            GuideGiftState = Mathf.Clamp(data.guideGift, 0, 2);
            _fishCastDay = data.fishCastDay;
            _fishCastCount = Mathf.Max(0, data.fishCastCount);
            try { FishAchievements.LoadFromBlob(data.achBlob); } catch { }
            return revalued;
        }

        private static bool HasAnyState()
        {
            return _placed.Count > 0 || _tank.Count > 0 || _blessings.Count > 0
                || _bellDay >= 0 || _altarPoints > 0 || _altarTotal > 0 || _altarBlessing > 0
                || _blessRefreshBonus > 0
                || _tideStartDay >= 0 || _tideWeek >= 0 || _spiritCaught > 0 || GuideGiftState > 0
                || _spiritRollDay >= 0 || _spiritPresentDay >= 0 || _spiritBuffEndDay >= 0
                || _fishCastCount > 0 || _fishCastDay >= 0 || FishAchievements.HasAnyData;
        }

        /// <summary>v3.15.0 存档格式版本：5 = 增加成就数据 achBlob；v3.42.0 起 8 = 移除标本室与全部展示鱼缸（旧字段忽略）。</summary>
        public const int SaveFormatVersion = 8;

        public static bool IsReadyForSave { get { return _stateReady; } }

        public static void Save()
        {
            if (!_stateReady)
            {
                Debug.LogWarning("[DredgeFishing] tide room save skipped: state not ready (load not finished)");
                return;
            }
            try
            {
                _rev = _rev + 1;
                TideRoomSaveData data = BuildSaveData();
                string json = JsonUtility.ToJson(data);
                // 三重写入：存档内 modData（随存档文件走）+ ModData 目录滚动备份 + 所有图鉴书标签。
                WriteModDataCopy(json);
                if (!IsLoadedEarlierDay()) WriteBackup(json);
                if (!WriteBookTags(json))
                {
                    Debug.LogWarning("[DredgeFishing] tide room save deferred: codex book not found");
                }
            }
            catch (Exception e)
            {
                Debug.LogWarning("[DredgeFishing] tide room save failed: " + e.Message);
            }
        }

        private static void WriteModDataCopy(string json)
        {
            if (string.IsNullOrEmpty(json)) return;
            try { ModHelper.SetModData(DredgeFishingMod.ModId, ModDataKey, json); }
            catch (Exception e) { Debug.LogWarning("[DredgeFishing] tide room modData write failed: " + e.Message); }
        }

        private static bool WriteBookTags(string json)
        {
            List<GameItem> books = FindBooks();
            if (books.Count == 0) return false;
            for (int i = 0; i < books.Count; i++)
            {
                GameItem book = books[i];
                if (book == null) continue;
                try
                {
                    book.ModifyTag(RoomTag, state =>
                    {
                        if (string.IsNullOrEmpty(json)) state.Disable().SetString("");
                        else state.Enable().SetString(json);
                    });
                }
                catch (Exception e)
                {
                    Debug.LogWarning("[DredgeFishing] tide room write book tag failed: " + e.Message);
                }
            }
            return true;
        }

        /// <summary>
        /// 读档后 CodexBook.EnsureGifted() 可能回收旧书并补发新书（新书没有 ROOM_TAG）。
        /// 在补发完成后再把当前内存状态同步进所有图鉴书，避免只靠本地备份兜底。
        /// </summary>
        public static void SyncToBooksAfterGift()
        {
            if (!_stateReady) return;
            try
            {
                TideRoomSaveData data = BuildSaveData();
                WriteBookTags(JsonUtility.ToJson(data));
            }
            catch (Exception e)
            {
                Debug.LogWarning("[DredgeFishing] tide room sync book failed: " + e.Message);
            }
        }

        private static TideRoomSaveData BuildSaveData()
        {
            TideRoomSaveData data = new TideRoomSaveData();
            data.ver = SaveFormatVersion;
            data.rev = _rev;
            data.stamp = DateTime.UtcNow.Ticks;
            data.runKey = CurrentRunId();
            data.saveSlot = CurrentSlotId();
            List<string> kinds = new List<string>(_placed);
            kinds.Sort(StringComparer.Ordinal);
            data.placed = string.Join(",", kinds.ToArray());
            List<RelicLayoutEntry> layouts = new List<RelicLayoutEntry>();
            for (int i = 0; i < kinds.Count; i++)
            {
                RelicLayoutEntry e;
                if (_relicLayout.TryGetValue(kinds[i], out e) && e != null)
                {
                    RelicLayoutEntry copy = new RelicLayoutEntry();
                    copy.kind = e.kind; copy.x = e.x; copy.y = e.y; copy.scale = e.scale; copy.flip = e.flip;
                    layouts.Add(copy);
                }
            }
            data.relicLayout = layouts.ToArray();
            data.tank = _tank.ToArray();
            data.tankBlob = EncodeTankBlob(_tank);
            data.bellDay = _bellDay;
            data.altarPoints = _altarPoints; data.altarTotal = _altarTotal;
            data.blessRefreshBonus = _blessRefreshBonus; data.blessSkin = _blessSkin;
            data.sanity = _sanity; data.sanityFishDay = _sanityFishDay;
            data.sanityFishCount = _sanityFishCount; data.sanityMadDay = _sanityMadDay;
            data.cultBought = _cultBought; data.farmwifeFed = _farmwifeFed;
            data.buyerMutatedFish = _buyerMutatedFish;
            data.cultGone = _cultGone; data.farmwifeGone = _farmwifeGone; data.buyerGone = _buyerGone;
            data.cultRulesV346 = 1;
            data.nobleOrderDay = _nobleOrderDay; data.nobleOrderFish = _nobleOrderFish ?? "";
            data.nobleOrderCm = _nobleOrderCm; data.nobleOrderDoneDay = _nobleOrderDoneDay;
            data.sealedSinceRare = _sealedSinceRare; data.sealedSinceLegend = _sealedSinceLegend;
            SyncLegacyBlessingFields();
            data.altarBlessing = _altarBlessing; data.altarBlessingLeft = _altarBlessingLeft;
            data.blessList = _blessings.ToArray();
            data.blessBlob = EncodeBlessBlob(_blessings);
            data.tideWeek = _tideWeek; data.tideStartWeekday = _tideStartWeekday;
            data.tideStartDay = _tideStartDay; data.tideKind = _tideKind;
            data.tideFishA = _tideFishA ?? ""; data.tideFishB = _tideFishB ?? "";
            data.nextTideStartWeekday = _nextTideStartWeekday; data.nextTideKind = _nextTideKind;
            data.nextTideFishA = _nextTideFishA ?? ""; data.nextTideFishB = _nextTideFishB ?? "";
            data.spiritRollDay = _spiritRollDay; data.spiritPresentDay = _spiritPresentDay;
            data.spiritBuffEndDay = _spiritBuffEndDay;
            data.spiritCaught = _spiritCaught;
            data.guideGift = GuideGiftState;
            data.fishCastDay = _fishCastDay;
            data.fishCastCount = _fishCastCount;
            try { data.achBlob = FishAchievements.ExportBlob(); } catch { data.achBlob = ""; }
            return data;
        }

        /// <summary>
        /// 收集当前存档里的所有「暗涌图鉴」：主背包/后排/柜台/展示柜/文档格/垃圾桶/隐藏格/夜间窗口/售货机等，
        /// 以及隐藏暗格、海报背面、磁带、店员背包、暂存物品。读写都面向全部书，避免重复书时选到旧的那本。
        /// </summary>
        private static List<GameItem> FindBooks()
        {
            List<GameItem> result = new List<GameItem>();
            try
            {
                EmporiumEntry emp = EmporiumEntry.Instance;
                if (emp == null) return result;
                HashSet<GameItem> seen = new HashSet<GameItem>();
                AddBooks(emp.GetAllOwnedItems(), false, seen, result);
                AddBooks(emp.GetAllItems(), true, seen, result);
                // 原版 GetAllOwnedItems / GetAllItems 都没覆盖的角落：隐藏暗格、海报背面、磁带、店员背包、暂存物品。
                try
                {
                    List<GameItem> extra = new List<GameItem>();
                    GraphUtils.CollectAllChildrenType(emp.stashHolderElement, extra);
                    AddBooks(extra, true, seen, result);
                    extra.Clear();
                    GraphUtils.CollectAllChildrenType(emp.posterHolderElement, extra);
                    AddBooks(extra, true, seen, result);
                    extra.Clear();
                    GraphUtils.CollectAllChildrenType(emp.cassettePlayerElement, extra);
                    AddBooks(extra, true, seen, result);
                    extra.Clear();
                    GraphUtils.CollectAllChildrenType(emp.hirelingInv, extra);
                    AddBooks(extra, true, seen, result);
                    AddBooks(HiddenStashHelper.GetParkedItems(), true, seen, result);
                    AddBooks(StorePosterHelper.GetHeldItems(), true, seen, result);
                }
                catch { }
            }
            catch { }
            return result;
        }

        private static void AddBooks(List<GameItem> all, bool ownedOnly, HashSet<GameItem> seen, List<GameItem> result)
        {
            if (all == null) return;
            for (int i = 0; i < all.Count; i++)
            {
                try
                {
                    GameItem it = all[i];
                    if (it == null || it.identifier != CodexBook.ItemId) continue;
                    if (seen.Contains(it)) continue;
                    if (ownedOnly && !it.IsTag("IS_OWNED_TAG")) continue;
                    seen.Add(it);
                    result.Add(it);
                }
                catch { }
            }
        }

        // ------------------------------------------------------------------ 纯字符串块编解码（v3.11.56）
        // 把鱼缸条目 / 祝福条目编码成一行一条的文本再 Base64，完全绕开 JsonUtility 对嵌套对象数组的序列化，
        // 同时写进 ROOM_TAG 与独立备份文件；旧格式的 tank / blessList 数组仍保留用于兼容旧存档读取。

        private static string EncTank(TankFishEntry e)
        {
            StringBuilder sb = new StringBuilder(256);
            sb.Append(Esc(e.uid)).Append('|');
            sb.Append(Esc(e.id)).Append('|');
            sb.Append(Esc(e.name)).Append('|');
            sb.Append(Esc(e.spritePath)).Append('|');
            sb.Append(Esc(e.atlasPath)).Append('|');
            sb.Append(e.useMod ? '1' : '0').Append('|');
            sb.Append(Flt(e.cm)).Append('|');
            sb.Append(e.grade.ToString(CultureInfo.InvariantCulture)).Append('|');
            sb.Append(e.value.ToString(CultureInfo.InvariantCulture)).Append('|');
            sb.Append(e.weightG.ToString(CultureInfo.InvariantCulture)).Append('|');
            sb.Append(e.aberration ? '1' : '0').Append('|');
            sb.Append(e.enchant.ToString(CultureInfo.InvariantCulture)).Append('|');
            sb.Append(e.feedDay.ToString(CultureInfo.InvariantCulture)).Append('|');
            sb.Append(e.feedCount.ToString(CultureInfo.InvariantCulture)).Append('|');
            sb.Append(Flt(e.growScale)).Append('|');
            sb.Append(e.age.ToString(CultureInfo.InvariantCulture)).Append('|');
            sb.Append(Flt(e.qualMul)).Append('|');
            sb.Append(Flt(e.varMul)).Append('|');
            sb.Append(Flt(e.luckyMul)).Append('|');
            sb.Append(Flt(e.relicMul));
            return sb.ToString();
        }

        private static TankFishEntry DecTank(string line)
        {
            if (string.IsNullOrEmpty(line)) return null;
            string[] p = line.Split('|');
            // v3.13.0：兼容旧版本较短的行（以前写死 20 段，旧版/未来增删字段会把整缸鱼当坏数据跳过）。
            if (p.Length < 8) return null;
            TankFishEntry e = new TankFishEntry();
            e.uid = Unesc(p[0]);
            e.id = Unesc(p[1]);
            e.name = Unesc(p[2]);
            e.spritePath = Unesc(p[3]);
            e.atlasPath = Unesc(p[4]);
            e.useMod = p[5] == "1";
            e.cm = PFlt(p[6], 0f);
            e.grade = PInt(p[7], -1);
            e.value = p.Length > 8 ? PLong(p[8], 0L) : 0L;
            e.weightG = p.Length > 9 ? PInt(p[9], 0) : 0;
            e.aberration = p.Length > 10 && p[10] == "1";
            e.enchant = p.Length > 11 ? PInt(p[11], 0) : 0;
            e.feedDay = p.Length > 12 ? PInt(p[12], -1) : -1;
            e.feedCount = p.Length > 13 ? PInt(p[13], 0) : 0;
            e.growScale = p.Length > 14 ? PFlt(p[14], 1f) : 1f;
            e.age = p.Length > 15 ? PInt(p[15], 0) : 0;
            e.qualMul = p.Length > 16 ? PFlt(p[16], 0f) : 0f;
            e.varMul = p.Length > 17 ? PFlt(p[17], 0f) : 0f;
            e.luckyMul = p.Length > 18 ? PFlt(p[18], 0f) : 0f;
            e.relicMul = p.Length > 19 ? PFlt(p[19], 0f) : 0f;
            if (string.IsNullOrEmpty(e.id)) return null;
            return e;
        }

        private static string EncodeTankBlob(List<TankFishEntry> list)
        {
            if (list == null || list.Count == 0) return "";
            StringBuilder sb = new StringBuilder();
            for (int i = 0; i < list.Count; i++)
            {
                TankFishEntry e = list[i];
                if (e == null) continue;
                if (sb.Length > 0) sb.Append('\n');
                sb.Append(EncTank(e));
            }
            if (sb.Length == 0) return "";
            return Convert.ToBase64String(Encoding.UTF8.GetBytes(sb.ToString()));
        }

        private static List<TankFishEntry> DecodeTankBlob(string blob)
        {
            List<TankFishEntry> list = new List<TankFishEntry>();
            if (string.IsNullOrEmpty(blob)) return list;
            string text;
            try { text = Encoding.UTF8.GetString(Convert.FromBase64String(blob)); }
            catch { return list; }
            string[] lines = text.Split('\n');
            for (int i = 0; i < lines.Length; i++)
            {
                try
                {
                    TankFishEntry e = DecTank(lines[i]);
                    if (e != null) list.Add(e);
                }
                catch { }
            }
            return list;
        }

        private static string EncodeBlessBlob(List<BlessEntry> list)
        {
            if (list == null || list.Count == 0) return "";
            StringBuilder sb = new StringBuilder();
            for (int i = 0; i < list.Count; i++)
            {
                BlessEntry e = list[i];
                if (e == null || e.id <= 0) continue;
                if (sb.Length > 0) sb.Append('\n');
                sb.Append(e.id.ToString(CultureInfo.InvariantCulture)).Append('|').Append(e.left.ToString(CultureInfo.InvariantCulture));
            }
            if (sb.Length == 0) return "";
            return Convert.ToBase64String(Encoding.UTF8.GetBytes(sb.ToString()));
        }

        private static List<BlessEntry> DecodeBlessBlob(string blob)
        {
            List<BlessEntry> list = new List<BlessEntry>();
            if (string.IsNullOrEmpty(blob)) return list;
            string text;
            try { text = Encoding.UTF8.GetString(Convert.FromBase64String(blob)); }
            catch { return list; }
            string[] lines = text.Split('\n');
            for (int i = 0; i < lines.Length; i++)
            {
                if (string.IsNullOrEmpty(lines[i])) continue;
                string[] p = lines[i].Split('|');
                if (p.Length < 2) continue;
                int id = PInt(p[0], 0);
                int left = PInt(p[1], 1);
                if (id > 0) list.Add(new BlessEntry { id = id, left = Math.Max(1, left) });
            }
            return list;
        }

        private static string Esc(string s)
        {
            return Uri.EscapeDataString(s ?? "");
        }

        private static string Unesc(string s)
        {
            if (string.IsNullOrEmpty(s)) return "";
            try { return Uri.UnescapeDataString(s); } catch { return s; }
        }

        private static string Flt(float v)
        {
            if (float.IsNaN(v) || float.IsInfinity(v)) v = 0f;
            return v.ToString("R", CultureInfo.InvariantCulture);
        }

        private static int PInt(string s, int def)
        {
            int v;
            return int.TryParse(s, NumberStyles.Integer, CultureInfo.InvariantCulture, out v) ? v : def;
        }

        private static long PLong(string s, long def)
        {
            long v;
            return long.TryParse(s, NumberStyles.Integer, CultureInfo.InvariantCulture, out v) ? v : def;
        }

        private static float PFlt(string s, float def)
        {
            float v;
            if (float.TryParse(s, NumberStyles.Float, CultureInfo.InvariantCulture, out v) && !float.IsNaN(v) && !float.IsInfinity(v)) return v;
            return def;
        }

        private static int CountTankEntries(TideRoomSaveData data)
        {
            if (data == null) return 0;
            if (!string.IsNullOrEmpty(data.tankBlob))
            {
                try { return DecodeTankBlob(data.tankBlob).Count; } catch { }
            }
            if (data.tank != null)
            {
                int n = 0;
                for (int i = 0; i < data.tank.Length; i++) if (data.tank[i] != null && !string.IsNullOrEmpty(data.tank[i].id)) n++;
                return n;
            }
            return 0;
        }

        // ------------------------------------------------------------------ 本存档独立滚动备份（ModData/dredge_fishing/room_backup_<run12>.txt + .bak.txt）
        // v3.13.0：备份文件名改为只按 runID（不再依赖 saveSlot，复制存档/槽位重排也不会失联），
        // 覆盖前把上一份有效备份滚到 .bak.txt；同时兼容读取旧版的 room_backup_s<slot>_<run>.txt。

        private static string CurrentRunId()
        {
            try
            {
                PlayerStore ps = PlayerStore.Instance;
                return (ps != null && ps.runID != null) ? ps.runID : "";
            }
            catch { return ""; }
        }

        private static int CurrentSlotId()
        {
            try
            {
                PlayerStore ps = PlayerStore.Instance;
                return ps != null ? ps.saveSlotId : -1;
            }
            catch { return -1; }
        }

        private static string RunHex(string run)
        {
            StringBuilder sb = new StringBuilder();
            if (!string.IsNullOrEmpty(run))
            {
                for (int i = 0; i < run.Length && sb.Length < 12; i++)
                {
                    char c = run[i];
                    if ((c >= '0' && c <= '9') || (c >= 'a' && c <= 'f') || (c >= 'A' && c <= 'F')) sb.Append(char.ToLowerInvariant(c));
                }
            }
            if (sb.Length == 0) sb.Append("norun");
            return sb.ToString();
        }

        private static string BackupFileName(string run)
        {
            return "room_backup_" + RunHex(run) + ".txt";
        }

        private static string BackupPrevName(string run)
        {
            return "room_backup_" + RunHex(run) + ".bak.txt";
        }

        private static void WriteBackup(string json)
        {
            try
            {
                string run = CurrentRunId();
                if (string.IsNullOrEmpty(run) || string.IsNullOrEmpty(json)) return;
                string curName = BackupFileName(run);
                string bakName = BackupPrevName(run);
                try
                {
                    string old = ModHelper.ReadModDataFileText(DredgeFishingMod.ModId, curName);
                    if (!string.IsNullOrEmpty(old) && old != json)
                    {
                        TideRoomSaveData od = null;
                        try { od = JsonUtility.FromJson<TideRoomSaveData>(old); } catch { od = null; }
                        if (od != null && RunMatchesCurrent(od))
                            ModHelper.WriteModDataFileText(DredgeFishingMod.ModId, bakName, old);
                    }
                }
                catch { }
                ModHelper.WriteModDataFileText(DredgeFishingMod.ModId, curName, json);
            }
            catch (Exception e)
            {
                Debug.LogWarning("[DredgeFishing] tide room backup write failed: " + e.Message);
            }
        }

        private static List<string> ReadBackupCandidates()
        {
            List<string> result = new List<string>();
            try
            {
                string run = CurrentRunId();
                if (string.IsNullOrEmpty(run)) return result;
                int slot = CurrentSlotId();
                string hex = RunHex(run);
                string[] names = new string[]
                {
                    "room_backup_" + hex + ".txt",
                    "room_backup_" + hex + ".bak.txt",
                    "room_backup_s" + slot + "_" + hex + ".txt"
                };
                for (int i = 0; i < names.Length; i++)
                {
                    string raw = null;
                    try { raw = ModHelper.ReadModDataFileText(DredgeFishingMod.ModId, names[i]); } catch { raw = null; }
                    if (!string.IsNullOrEmpty(raw) && !result.Contains(raw)) result.Add(raw);
                }
            }
            catch { }
            return result;
        }

        /// <summary>
        /// 当前读入的是不是「更早某一天」的历史档。
        /// v3.11.56：只读 NewGameData.saveFile（加载历史档时由原版 LoadGameUI 填入），
        /// 不再调用 SaveFiles.ResolveLoadFile / SaveFiles.Slot —— ModLoader 审计会把它们判为未声明的文件权限。
        /// </summary>
        private static bool IsLoadedEarlierDay()
        {
            try
            {
                NewGameData ng = NewGameData.Instance;
                return ng != null && !string.IsNullOrEmpty(ng.saveFile);
            }
            catch { return false; }
        }

        // ------------------------------------------------------------------ 藏品固定展位：放入 / 收回

        /// <summary>玩家当前是否持有某件藏品（背包 / 后排 / 柜台 / 展示柜 / 夜间背包 / 暗格等）。</summary>
        public static bool OwnsTreasure(string kind)
        {
            return FindOwnedTreasureItem(kind) != null;
        }

        private static GameItem FindOwnedTreasureItem(string kind)
        {
            if (string.IsNullOrEmpty(kind)) return null;
            try
            {
                EmporiumEntry emp = EmporiumEntry.Instance;
                if (emp == null) return null;
                List<GameItem> all = emp.GetAllOwnedItems();
                if (all == null) return null;
                for (int i = 0; i < all.Count; i++)
                {
                    GameItem it = all[i];
                    if (it == null || !SpecialTreasures.IsTreasure(it)) continue;
                    TreasureDef def = SpecialTreasures.KindOf(it);
                    if (def != null && def.Kind == kind) return it;
                }
            }
            catch { }
            return null;
        }

        /// <summary>空展位点击：从玩家物品中取出一件对应藏品并固定摆进收藏室。</summary>
        public static bool TryPlaceTreasure(string kind, out string failReason)
        {
            failReason = null;
            TreasureDef def = SpecialTreasures.Find(kind);
            if (def == null) return false;
            if (_placed.Contains(kind)) { failReason = "already"; return false; }
            GameItem item = FindOwnedTreasureItem(kind);
            if (item == null) { failReason = "notOwned"; return false; }
            try { item.Destroy(); }
            catch { failReason = "error"; return false; }
            _placed.Add(kind);
            _relicLayout.Remove(kind); // 新放入的遗物先回到默认展位，玩家可再自由移动/缩放/翻转
            try { FishAchievements.OnRelicObtained(kind); } catch { }
            Save();
            return true;
        }

        /// <summary>已占用展位点击：把藏品收回玩家主背包（背包满时不收回）。</summary>
        public static bool TryRetrieveTreasure(string kind, out string failReason)
        {
            failReason = null;
            if (!_placed.Contains(kind)) { failReason = "notPlaced"; return false; }
            TreasureDef def = SpecialTreasures.Find(kind);
            if (def == null) { failReason = "error"; return false; }
            GameItem item = null;
            try { item = SpecialTreasures.Create(def); } catch { item = null; }
            if (item == null) { failReason = "error"; return false; }
            try { GeneralHelper.SetItemOwned(item, true); } catch { }
            bool placed = false;
            try
            {
                GraphUtils.EmporiumTryAdd(EmporiumEntry.Instance.invElement, item);
                placed = item.parentInventory != null;
            }
            catch { placed = false; }
            if (!placed)
            {
                try { item.Destroy(); } catch { }
                failReason = "bagFull";
                return false;
            }
            _placed.Remove(kind);
            _relicLayout.Remove(kind); // 收回后清除自由摆放布局，下次再放入从默认展位开始
            try { FishAchievements.OnRelicObtained(kind); } catch { }
            Save();
            return true;
        }

        // ------------------------------------------------------------------ 中央鱼缸：放鱼 / 取鱼

        /// <summary>玩家当前物品里可以放入鱼缸的活鱼（本 mod 鱼与原版鱼均可，排除鱼卵、鱼群、死鱼）。</summary>
        public static List<GameItem> CollectOwnedFish()
        {
            List<GameItem> list = new List<GameItem>();
            try
            {
                EmporiumEntry emp = EmporiumEntry.Instance;
                if (emp == null) return list;
                List<GameItem> all = emp.GetAllOwnedItems();
                if (all == null) return list;
                for (int i = 0; i < all.Count; i++)
                {
                    GameItem it = all[i];
                    if (it == null) continue;
                    if (!IsAquariumFish(it)) continue;
                    list.Add(it);
                }
            }
            catch { }
            list.Sort((a, b) =>
            {
                long va = SafeValue(a), vb = SafeValue(b);
                int c = vb.CompareTo(va);
                if (c != 0) return c;
                return string.CompareOrdinal(SafeName(a), SafeName(b));
            });
            return list;
        }

        public static bool IsAquariumFish(GameItem it)
        {
            if (it == null) return false;
            try
            {
                if (!AquacultureHelper.IsFish(it)) return false;
                if (AquacultureHelper.IsGroup(it)) return false;
                if (AquacultureHelper.IsDead(it)) return false;
                if (it.IsTag("DREDGE_ROE_TAG")) return false;
                if (it.IsTag("FISH_CARCASS_TAG")) return false;
                string id = it.identifier;
                if (!string.IsNullOrEmpty(id) && id.EndsWith("_roe", StringComparison.Ordinal)) return false;
                return true;
            }
            catch { return false; }
        }

        private static long SafeValue(GameItem it)
        {
            try { return Math.Max(0L, it.unitValue); } catch { return 0L; }
        }

        private static string SafeName(GameItem it)
        {
            try { return it.GetDisplayName(true) ?? ""; } catch { return ""; }
        }

        /// <summary>把一件玩家背包里的鱼放进鱼缸：先从原物品抓快照，再从背包移除，最后入缸存档。</summary>
        public static bool TryAddFish(GameItem item, out string failReason)
        {
            failReason = null;
            if (item == null || !IsAquariumFish(item)) { failReason = "invalid"; return false; }
            if (_tank.Count >= TankCapacity) { failReason = "full"; return false; }
            TankFishEntry e = Snapshot(item);
            if (e == null || string.IsNullOrEmpty(e.id)) { failReason = "error"; return false; }
            try { item.Destroy(); }
            catch (Exception ex)
            {
                Debug.LogWarning("[DredgeFishing] tank remove fish failed: " + ex.Message);
                failReason = "error";
                return false;
            }
            _tank.Add(e);
            Save();
            return true;
        }

        private static TankFishEntry Snapshot(GameItem item)
        {
            // v3.11.43：入缸前先按新鱼价体系刷新一次（旧存档历史低价鱼在此迁移，cm 跟着当前体重同步）
            try { DredgeFishingMod.RefreshFishPrice(item); } catch { }
            TankFishEntry e = new TankFishEntry();
            e.uid = NextUid();
            e.id = item.identifier ?? "";
            e.name = SafeName(item);
            try
            {
                e.useMod = item.useSpriteFromMod;
                e.spritePath = item.spritePath ?? "";
                e.atlasPath = item.spriteAtlasPath ?? "";
            }
            catch { }
            FishRecord rec = DredgeFishingMod.FindFishRecord(e.id);
            if (rec != null)
            {
                e.useMod = true;
                if (string.IsNullOrEmpty(e.spritePath) || e.spritePath == "unknown") e.spritePath = rec.Sprite;
                e.aberration = rec.Aberration;
            }
            try
            {
                if (item.IsTag("DREDGE_CM_TAG")) e.cm = item.GetTagReadonly("DREDGE_CM_TAG").GetFloat();
            }
            catch { e.cm = 0f; }
            try
            {
                if (item.IsTag(DredgeFishingMod.GradeTag)) e.grade = item.GetTagReadonly(DredgeFishingMod.GradeTag).GetInt();
                else if (rec != null && rec.Aberration) e.grade = 7;
            }
            catch { e.grade = -1; }
            try { e.value = item.unitValue; } catch { e.value = 0L; }
            // v3.11.39：没有品级记录的鱼（旧存档 / 宝箱等非钓获渠道）入缸时按畸形或售价倍率反推品级，保证鱼缸悬停始终显示「品质」
            if (e.grade < 0) e.grade = FishHoverInfo.ResolveGrade(-1, rec, e.value);
            try { e.weightG = AquacultureHelper.GetWeightGrams(item); } catch { e.weightG = 0; }
            try
            {
                if (item.IsTag("DREDGE_ENCHANT_TAG")) e.enchant = item.GetTagReadonly("DREDGE_ENCHANT_TAG").GetInt();
            }
            catch { e.enchant = 0; }
            // v3.11.42：鱼取出再放回时保留喂食长大后的视觉体型
            try
            {
                if (item.IsTag(GrowTag)) e.growScale = Mathf.Clamp(item.GetTagReadonly(GrowTag).GetFloat(), 1f, MaxVisualGrow);
                else e.growScale = 1f;
            }
            catch { e.growScale = 1f; }
            // v3.11.43：保存年龄与售价随机项（品质 / 波动 / 幸运 / 遗物），取出重建时原样还原
            try { e.age = Mathf.Max(0, DredgeFishingMod.GetIntTag(item, "FISH_AGE_TAG", 0)); } catch { e.age = 0; }
            e.qualMul = DredgeFishingMod.GetFloatTag(item, FishPricing.QualityTag, 1f);
            e.varMul = DredgeFishingMod.GetFloatTag(item, FishPricing.VarianceTag, 1f);
            e.luckyMul = DredgeFishingMod.GetFloatTag(item, FishPricing.LuckyTag, 1f);
            e.relicMul = DredgeFishingMod.GetFloatTag(item, FishPricing.RelicTag, 1f);
            return e;
        }

        public static TankFishEntry FindTankEntry(string uid)
        {
            if (string.IsNullOrEmpty(uid)) return null;
            for (int i = 0; i < _tank.Count; i++)
                if (_tank[i] != null && _tank[i].uid == uid) return _tank[i];
            return null;
        }

        /// <summary>把鱼缸里的一条鱼收回玩家主背包（背包满时不收回，原数据尽可能还原）。</summary>
        public static bool TryRemoveFish(string uid, out string failReason)
        {
            failReason = null;
            TankFishEntry e = FindTankEntry(uid);
            if (e == null) { failReason = "missing"; return false; }
            GameItem fish = null;
            try { fish = ItemSpawner.Spawn(e.id); } catch { fish = null; }
            if (fish == null)
            {
                try { fish = DirectoryMaster.Item(e.id, true); } catch { fish = null; }
            }
            if (fish == null) { failReason = "error"; return false; }
            ApplySnapshot(fish, e);
            bool placed = false;
            try
            {
                GraphUtils.EmporiumTryAdd(EmporiumEntry.Instance.invElement, fish);
                placed = fish.parentInventory != null;
            }
            catch { placed = false; }
            if (!placed)
            {
                try { fish.Destroy(); } catch { }
                failReason = "bagFull";
                return false;
            }
            _tank.Remove(e);
            Save();
            return true;
        }

        private static void ApplySnapshot(GameItem fish, TankFishEntry e)
        {
            try
            {
                fish.EnableTag("IS_OWNED_TAG");
                GeneralHelper.SetItemOwned(fish, true);
            }
            catch { }
            try
            {
                int grade = e.grade;
                if (grade < 0 && DredgeFishingMod.FindFishRecord(e.id) != null)
                {
                    FishRecord rec = DredgeFishingMod.FindFishRecord(e.id);
                    if (rec != null && rec.Aberration) grade = 7;
                }
                if (grade >= 0)
                {
                    fish.ModifyTag(DredgeFishingMod.GradeTag, state => { state.Enable().SetInt(grade); });
                }
            }
            catch { }
            try
            {
                if (e.cm > 0f)
                {
                    float cm = e.cm;
                    fish.ModifyTag("DREDGE_CM_TAG", state => { state.Enable().SetFloat(cm); });
                }
            }
            catch { }
            try
            {
                if (e.value > 0L) fish.unitValue = e.value;
            }
            catch { }
            // 还原克重：把入缸前的体重重新写回 FISH_KCAL_* 标签，取回后体型/售价描述与原鱼一致。
            try
            {
                if (e.weightG > 0 && !string.IsNullOrEmpty(e.id))
                {
                    FishRecord rec = DredgeFishingMod.FindFishRecord(e.id);
                    // 本模组鱼走物种表映射；原版鱼的商品 id 就是 FishSpecies.speciesID，同样可还原克重。
                    string spId = rec != null ? DredgeFishingMod.SpeciesId(rec) : e.id;
                    FishSpecies sp;
                    if (FishSpecies.All.TryGetValue(spId, out sp) && sp != null)
                    {
                        float grams = e.weightG;
                        // v3.11.46：体重要还原的是「品质体型倍率之前的基础克重」——GetWeightGrams 补丁
                        // 取回背包时会再乘一次 GradeSizeMul，这里先除回去，避免取出后体重越滚越大。
                        if (rec != null)
                        {
                            int g = e.grade >= 0 ? e.grade : FishHoverInfo.ResolveGrade(-1, rec, e.value);
                            if (rec.Aberration) g = 7;
                            grams /= FishPricing.SizeMul(g);
                        }
                        float lo = 0f, hi = 200000f;
                        for (int k = 0; k < 32; k++)
                        {
                            float mid = (lo + hi) * 0.5f;
                            if (AquacultureHelper.GetWeightForBodyKcal(sp, mid) < grams) lo = mid;
                            else hi = mid;
                        }
                        float kcal = hi;
                        fish.ModifyTag("FISH_KCAL_GROWN_TAG", state => { state.Enable().SetFloat(kcal); });
                        fish.ModifyTag("FISH_KCAL_EATEN_TAG", state => { state.Enable().SetFloat(kcal); });
                    }
                }
            }
            catch { }
            try
            {
                if (e.enchant > 0)
                {
                    int enchant = e.enchant;
                    fish.ModifyTag("DREDGE_ENCHANT_TAG", state => { state.Enable().SetInt(enchant); });
                }
            }
            catch { }
            // v3.11.42：喂食长大后的视觉体型随鱼一起带回背包
            try
            {
                float gs = VisualGrow(e);
                if (gs > 1.001f)
                {
                    fish.ModifyTag(GrowTag, state => { state.Enable().SetFloat(gs); });
                }
            }
            catch { }
            // v3.11.43：还原年龄与售价随机项；随后 RefreshFishInfo 里的 RefreshFishPrice 会按
            // 「品质 × 体重 × 体长 × 物种 × 生长天数」重算售价（与鱼缸里显示的 e.value 一致）。
            try
            {
                if (e.age > 0)
                {
                    int age = e.age;
                    fish.ModifyTag("FISH_AGE_TAG", state => { state.Enable().SetInt(age); });
                }
            }
            catch { }
            try
            {
                DredgeFishingMod.SetFloatTag(fish, FishPricing.QualityTag, e.qualMul > 0f ? e.qualMul : 1f);
                DredgeFishingMod.SetFloatTag(fish, FishPricing.VarianceTag, e.varMul > 0f ? e.varMul : 1f);
                DredgeFishingMod.SetFloatTag(fish, FishPricing.LuckyTag, e.luckyMul > 0f ? e.luckyMul : 1f);
                DredgeFishingMod.SetFloatTag(fish, FishPricing.RelicTag, e.relicMul > 0f ? e.relicMul : 1f);
                DredgeFishingMod.SetIntTag(fish, FishPricing.VerTag, FishPricing.Version);
            }
            catch { }
            try { DredgeFishingMod.RefreshFishInfo(fish); } catch { }
        }

        public static string FishDisplayName(TankFishEntry e)
        {
            if (e == null) return "";
            FishRecord rec = DredgeFishingMod.FindFishRecord(e.id);
            if (rec != null)
            {
                string name = Loc.FishName(rec);
                if (!string.IsNullOrEmpty(name)) return name;
            }
            if (!string.IsNullOrEmpty(e.name)) return e.name;
            return e.id ?? "";
        }

        /// <summary>解析鱼缸/列表用的贴图：本 mod 鱼优先用注入 Sprites，原版鱼走图集。</summary>
        public static Sprite ResolveFishSprite(TankFishEntry e)
        {
            if (e == null) return null;
            FishRecord rec = DredgeFishingMod.FindFishRecord(e.id);
            Sprite sp = null;
            if (e.useMod || rec != null)
            {
                string key = e.spritePath;
                if (string.IsNullOrEmpty(key) || key == "unknown") key = rec != null ? rec.Sprite : e.id;
                if (!string.IsNullOrEmpty(key))
                {
                    try { sp = DredgeFishingMod.GetModSprite(key); } catch { sp = null; }
                }
                if (sp == null && rec != null)
                {
                    try { sp = DredgeFishingMod.LoadItemSprite(rec); } catch { sp = null; }
                }
            }
            if (sp == null && !string.IsNullOrEmpty(e.atlasPath) && !string.IsNullOrEmpty(e.spritePath)
                && e.spritePath != "unknown")
            {
                try { sp = RenderHandler.TryLoadFromAtlas(e.atlasPath, e.spritePath); } catch { sp = null; }
            }
            if (sp == null && rec != null)
            {
                try { sp = DredgeFishingMod.LoadItemSprite(rec); } catch { sp = null; }
            }
            return sp;
        }

        /// <summary>生态鱼缸游动显示用贴图：弯曲/L 形鱼改用已拉直的水平游动贴图；其余鱼运行时裁掉透明留白，按真实比例渲染。</summary>
        public static Sprite ResolveTankDisplaySprite(TankFishEntry e)
        {
            if (e == null) return null;
            FishRecord rec = DredgeFishingMod.FindFishRecord(e.id);
            string key = e.spritePath;
            if (string.IsNullOrEmpty(key) || key == "unknown") key = rec != null ? rec.Sprite : e.id;
            Sprite sp = null;
            if (!string.IsNullOrEmpty(key))
            {
                try { sp = DredgeFishingMod.LoadTankFishSprite(key); } catch { sp = null; }
                // 旧存档 / 原版鱼可能只记录短名（char、cod_ab_1），自动映射到带 dredge_ 前缀的拉直贴图。
                if (sp == null && !key.StartsWith("dredge_", StringComparison.OrdinalIgnoreCase))
                {
                    try { sp = DredgeFishingMod.LoadTankFishSprite("dredge_" + key); } catch { sp = null; }
                }
                if (sp == null && rec != null && !string.Equals(rec.Sprite, key, StringComparison.OrdinalIgnoreCase))
                {
                    try { sp = DredgeFishingMod.LoadTankFishSprite(rec.Sprite); } catch { sp = null; }
                }
            }
            if (sp != null) return sp;
            return ResolveFishSprite(e);
        }

        public static Sprite ResolveItemIcon(GameItem it)
        {
            if (it == null) return null;
            Sprite sp = null;
            try { sp = SeaChests.LoadItemIcon(it); } catch { sp = null; }
            if (sp != null) return sp;
            try
            {
                string id = it.identifier;
                FishRecord rec = DredgeFishingMod.FindFishRecord(id);
                if (rec != null) sp = DredgeFishingMod.LoadItemSprite(rec);
            }
            catch { }
            return sp;
        }

        private static string NextUid()
        {
            // 跨存档/跨场景唯一（Guid，避免递增序号在跨存档/跨场景时重复）。
            return "f" + Guid.NewGuid().ToString("N").Substring(0, 12);
        }

        // ------------------------------------------------------------------ 幽灵船钟：每日首竿

        private static int CurrentDay()
        {
            try
            {
                if (StoreStation.Instance != null) return StoreStation.Instance.dayCounter;
            }
            catch { }
            return 0;
        }

        // ------------------------------------------------------------------ 鱼缸喂食生态（v3.11.40）

        /// <summary>每条鱼每天最多吃 2 次；吃完 2 次后不再参与抢食，次日自动重置。</summary>
        public const int MaxFeedsPerFishPerDay = 2;

        // v3.11.42：喂食视觉成长——每次进食在鱼缸里实际变大一点（贴图/灵光/避让半径同步），封顶 +50%
        public const float MaxVisualGrow = 1.5f;
        public const string GrowTag = "DREDGE_GROW_TAG";

        /// <summary>这条鱼当前喂食养大的视觉倍率（旧档 / 缺省为 1，范围 1 ~ MaxVisualGrow）。</summary>
        public static float VisualGrow(TankFishEntry e)
        {
            if (e == null) return 1f;
            if (float.IsNaN(e.growScale) || e.growScale < 1f) return 1f;
            return Mathf.Min(e.growScale, MaxVisualGrow);
        }

        /// <summary>这条鱼今天已经吃了几次（跨天后自动归零）。</summary>
        public static int FeedsToday(TankFishEntry e)
        {
            if (e == null) return 0;
            return e.feedDay == CurrentDay() ? Mathf.Max(0, e.feedCount) : 0;
        }

        /// <summary>这条鱼今天还能吃几次。</summary>
        public static int FeedsLeftToday(TankFishEntry e)
        {
            return Mathf.Max(0, MaxFeedsPerFishPerDay - FeedsToday(e));
        }

        /// <summary>
        /// 喂食一条鱼：随机长大一点点（本模组鱼按物种体长区间的 0.8%~2.0% 增长，上限图鉴最大体长的 105%；
        /// 原版/外来鱼按当前体长的 0.6%~1.6% 增长），同时同步体重、价值并写入图鉴书存档。
        /// 每日次数上限 2 次，超出返回 false。
        /// </summary>
        public static bool TryFeedFish(TankFishEntry e, out float grewCm)
        {
            grewCm = 0f;
            if (e == null) return false;
            int day = CurrentDay();
            if (e.feedDay != day) { e.feedDay = day; e.feedCount = 0; }
            if (e.feedCount >= MaxFeedsPerFishPerDay) return false;

            FishRecord rec = null;
            try
            {
                rec = DredgeFishingMod.FindFishRecord(e.id);
                if (rec != null && rec.MaxSize > rec.MinSize)
                {
                    // v3.11.46 品质成长：高品质进食长得快，体长上限与养殖水箱一样按鱼种和年龄计算。
                    int g = e.grade >= 0 ? e.grade : FishHoverInfo.ResolveGrade(-1, rec, e.value);
                    if (rec.Aberration) g = 7;
                    float speedMul = FishPricing.SpeedMul(g);

                    float minS = rec.MinSize, maxS = rec.MaxSize;
                    float cur = e.cm > 0f ? e.cm : (minS + maxS) * 0.5f;
                    float oldCur = cur;
                    // Display tank snacks do not advance vanilla age or trigger mortality.
                    float cap = FishPricing.LengthAt(rec,1f,e.age);
                    float delta = (maxS - minS) * UnityEngine.Random.Range(0.008f, 0.020f) * speedMul;
                    if (cur >= cap) delta = 0f;
                    else delta = Mathf.Min(delta, cap - cur);
                    float newCm = cur + delta;
                    e.cm = newCm;
                    if (delta > 0f)
                    {
                        // 体重按体长相对增幅的 1.5 倍左右小幅增加
                        if (e.weightG > 0 && oldCur > 0f)
                        {
                            double nw = e.weightG * (1.0 + 1.5 * (delta / oldCur));
                            e.weightG = Mathf.Max(e.weightG + 1, (int)Math.Round(nw));
                        }
                    }
                    grewCm = delta;
                }
                else if (e.cm > 0f)
                {
                    float cur = e.cm;
                    float delta = cur * UnityEngine.Random.Range(0.006f, 0.016f);
                    e.cm = cur + delta;
                    float rel = delta / cur;
                    if (e.weightG > 0)
                        e.weightG = Mathf.Max(e.weightG + 1, (int)Math.Round(e.weightG * (1.0 + 1.5 * rel)));
                    if (e.value > 0L)
                        e.value = Math.Max(1L, (long)Math.Round(e.value * (1.0 + 0.75 * rel)));
                    grewCm = delta;
                }
                else
                {
                    // 既没有图鉴资料也没有体长记录的外来鱼：只小幅加体重/价值，避免凭空编造体长
                    if (e.weightG > 0)
                        e.weightG = Mathf.Max(e.weightG + 1, (int)Math.Round(e.weightG * UnityEngine.Random.Range(1.05f, 1.10f)));
                    if (e.value > 0L)
                        e.value = Math.Max(1L, (long)Math.Round(e.value * UnityEngine.Random.Range(1.03f, 1.06f)));
                }
            }
            catch (Exception ex)
            {
                Debug.LogWarning("[DredgeFishing] feed fish failed: " + ex.Message);
            }
            // v3.11.43：本模组鱼按「品质 × 体重 × 体长 × 物种 × 生长天数」重算价值——
            // 喂大后体重、体长一起涨，价值也跟着涨（不再用旧版 0.82+0.63t 曲线按百分比硬乘）。
            if (rec != null)
            {
                try { e.value = ComputeEntryValue(rec, e); }
                catch (Exception ex) { Debug.LogWarning("[DredgeFishing] feed revalue failed: " + ex.Message); }
            }
            // v3.11.42：每次进食让鱼在鱼缸里慢慢变大一点（平均每次 +4% 左右，每天 2 次，封顶 +50%）
            float curGrow = VisualGrow(e);
            if (curGrow < MaxVisualGrow - 0.0005f)
            {
                float gain = UnityEngine.Random.Range(0.032f, 0.048f);
                e.growScale = Mathf.Min(MaxVisualGrow, curGrow + gain);
            }
            else
            {
                e.growScale = MaxVisualGrow;
            }
            e.feedCount++;
            try { FishAchievements.OnFishFed(e.id, false, false); } catch { }
            Save();
            return true;
        }

        /// <summary>
        /// v3.11.43：鱼缸快照按新鱼价公式重算价值（与 FishPricing.Compute 一致），
        /// 喂食长大 / 入缸迁移时刷新 e.value，悬停面板与取出后背包售价保持一致。
        /// </summary>
        private static long ComputeEntryValue(FishRecord rec, TankFishEntry e)
        {
            if (rec == null || e == null) return e != null ? e.value : 0L;
            int grade = e.grade >= 0 ? e.grade : FishHoverInfo.ResolveGrade(-1, rec, e.value);
            if (rec.Aberration) grade = 7;

            float cm = e.cm;
            int grams = e.weightG;
            if (grams <= 0 && cm > 0f)
            {
                float lt = Mathf.Clamp01(Mathf.InverseLerp(FishPricing.CmMin(rec), FishPricing.CmMax(rec), cm));
                FishPricing.WeightStages(rec, out int wj, out _, out _, out int we);
                grams = Mathf.RoundToInt(Mathf.Lerp(wj, we, lt));
            }
            if (grams <= 0)
            {
                FishPricing.WeightStages(rec, out int wjBase, out _, out _, out _);
                grams = wjBase;
            }

            int age = e.age > 0
                ? e.age
                : FishPricing.AgeFromProgress(rec, Mathf.Clamp01(FishPricing.WeightProgress(rec, grams)));

            return FishPricing.Compute(rec, grade, cm, grams, age,
                e.qualMul > 0f ? e.qualMul : 1f,
                e.varMul > 0f ? e.varMul : 1f,
                e.luckyMul > 0f ? e.luckyMul : 1f,
                e.relicMul > 0f ? e.relicMul : 1f);
        }

        // ------------------------------------------------------------------ 银河钓场：每日抛竿次数

        /// <summary>今日已抛竿次数（按游戏日 dayCounter 自动跨天清零）。</summary>
        public static int FishCastsToday
        {
            get
            {
                int day = CurrentDay();
                return _fishCastDay == day ? _fishCastCount : 0;
            }
        }

        /// <summary>记录一次今日抛竿，并立即写入图鉴书随存档保存。</summary>
        public static void AddFishCastToday()
        {
            int day = CurrentDay();
            if (_fishCastDay != day) { _fishCastDay = day; _fishCastCount = 0; }
            _fishCastCount++;
            try { FishAchievements.OnCast(_fishCastCount, false); } catch { }
            Save();
        }

        /// <summary>若幽灵船钟已摆放且今日尚未使用，消耗今日首竿免费并返回 true。</summary>
        public static bool TryConsumeBellFirstCastToday()
        {
            if (!IsActive("bell")) return false;
            int day = CurrentDay();
            if (_bellDay == day) return false;
            _bellDay = day;
            Save();
            return true;
        }
    }
}
