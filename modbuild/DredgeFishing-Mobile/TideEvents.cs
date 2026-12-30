using System;
using System.Collections.Generic;
using UnityEngine;
using HarmonyLib;

namespace DredgeFishing
{
    /// <summary>
    /// v3.11.0 深空潮汐鱼汛：每周 2 晚（每周起始日不同，存档记录），
    /// 每天报纸固定插入一条「银河钓场潮汐预报」，只报当天实况：
    /// 鱼汛夜播报今夜鱼汛，其余日子一律报「今日风平浪静」（不提前预告未发生的鱼汛）。
    /// 鱼汛夜指定两种鱼出现率、品级、稀有/畸变率提升。
    /// </summary>
    public static class TideEvents
    {
        public const string NewsId = "dredge_tide_news";

        public static int CurrentDay()
        {
            try { if (StoreStation.Instance != null) return StoreStation.Instance.dayCounter; } catch { }
            return 0;
        }

        public static string KindName(int kind)
        {
            return Loc.T("tide.kind." + Mathf.Clamp(kind, 0, 2));
        }

        private static string FishName(string id)
        {
            FishRecord rec = DredgeFishingMod.FindFishRecord(id);
            if (rec != null)
            {
                string n = Loc.FishName(rec);
                if (!string.IsNullOrEmpty(n)) return n;
            }
            return string.IsNullOrEmpty(id) ? "???" : id;
        }

        private static void PickFishPair(out string a, out string b)
        {
            List<FishRecord> list = new List<FishRecord>();
            if (FishData.All != null)
            {
                for (int i = 0; i < FishData.All.Length; i++)
                {
                    FishRecord f = FishData.All[i];
                    if (f != null && !f.Aberration) list.Add(f);
                }
            }
            if (list.Count == 0) { a = ""; b = ""; return; }
            if (list.Count == 1) { a = list[0].Id; b = list[0].Id; return; }
            int i1 = UnityEngine.Random.Range(0, list.Count);
            int i2 = UnityEngine.Random.Range(0, list.Count - 1);
            if (i2 >= i1) i2++;
            a = list[i1].Id;
            b = list[i2].Id;
        }

        private static int PickStartWeekday(int avoid)
        {
            // 只在周一~周六里选（1..6），保证两晚都落在同一周内：
            // 1=周一周二, 2=周二周三, 3=周三周四, 4=周四周五, 5=周五周六, 6=周六周日
            // 周一~周六共 6 个候选；首次排期 avoid=-1 时不能退化成 6 个写入长度 5 的数组。
            int[] allow = new int[6];
            int n = 0;
            for (int wd = 1; wd <= 6; wd++)
                if (wd != avoid) allow[n++] = wd;
            return allow[UnityEngine.Random.Range(0, n)];
        }

        public static void EnsureSchedule()
        {
            int day = CurrentDay();
            if (day <= 0) return;
            int week = (day - 1) / 7;
            if (TideRoomState._tideWeek == week && TideRoomState._tideStartDay > 0
                && !string.IsNullOrEmpty(TideRoomState._tideFishA) && !string.IsNullOrEmpty(TideRoomState._tideFishB))
                return;

            // 晋升上一轮预排的下周鱼汛；没有就现生成。
            int ws;
            if (TideRoomState._nextTideStartWeekday >= 1 && TideRoomState._nextTideStartWeekday <= 6
                && !string.IsNullOrEmpty(TideRoomState._nextTideFishA) && !string.IsNullOrEmpty(TideRoomState._nextTideFishB))
            {
                ws = TideRoomState._nextTideStartWeekday;
                TideRoomState._tideKind = TideRoomState._nextTideKind;
                TideRoomState._tideFishA = TideRoomState._nextTideFishA;
                TideRoomState._tideFishB = TideRoomState._nextTideFishB;
            }
            else
            {
                int avoid = TideRoomState._tideStartWeekday >= 1 && TideRoomState._tideStartWeekday <= 6
                    ? TideRoomState._tideStartWeekday : -1;
                ws = PickStartWeekday(avoid);
                TideRoomState._tideKind = UnityEngine.Random.Range(0, 3);
                string a, b; PickFishPair(out a, out b);
                TideRoomState._tideFishA = a; TideRoomState._tideFishB = b;
            }
            TideRoomState._tideWeek = week;
            TideRoomState._tideStartWeekday = ws;
            TideRoomState._tideStartDay = week * 7 + 1 + (ws - 1);

            // 预排下一周（起始日必须与本周不同）
            int nws = PickStartWeekday(ws);
            TideRoomState._nextTideStartWeekday = nws;
            TideRoomState._nextTideKind = UnityEngine.Random.Range(0, 3);
            string na, nb; PickFishPair(out na, out nb);
            TideRoomState._nextTideFishA = na; TideRoomState._nextTideFishB = nb;
            TideRoomState.Save();
            Debug.Log("[DredgeFishing] tide schedule week=" + week + " startDay=" + TideRoomState._tideStartDay +
                      " kind=" + TideRoomState._tideKind + " fish=" + TideRoomState._tideFishA + "," + TideRoomState._tideFishB);
        }

        public static bool IsTideNight()
        {
            // 排期失败（例如坏档 / 旧版本遗留状态）不能反过来把钓鱼、品级结算一起拖崩；
            // 排期失败时按“今晚不是鱼汛夜”降级处理，下一次 EnsureSchedule 成功后再恢复。
            try { EnsureSchedule(); } catch (Exception e) { Debug.LogWarning("[DredgeFishing] tide ensure failed: " + e.Message); return false; }
            int day = CurrentDay();
            int sd = TideRoomState._tideStartDay;
            return sd > 0 && (day == sd || day == sd + 1);
        }

        public static bool IsTideNight(int day)
        {
            try { EnsureSchedule(); } catch (Exception e) { Debug.LogWarning("[DredgeFishing] tide ensure failed: " + e.Message); return false; }
            int sd = TideRoomState._tideStartDay;
            return sd > 0 && (day == sd || day == sd + 1);
        }

        public static bool IsBoostedFish(string fishId)
        {
            if (string.IsNullOrEmpty(fishId) || !IsTideNight()) return false;
            return fishId == TideRoomState._tideFishA || fishId == TideRoomState._tideFishB;
        }

        public static float LuckyChanceDelta()
        {
            if (!IsTideNight()) return 0f;
            switch (TideRoomState._tideKind)
            {
                case 1: return 0.06f;
                case 2: return 0.10f;
                default: return 0.03f;
            }
        }

        // ------------------------------------------------------------------ newspaper

        public static StoreEvent BuildNewsEvent()
        {
            try
            {
                EnsureSchedule();
                int day = CurrentDay();
                if (day <= 0 || TideRoomState._tideStartDay <= 0) return null;
                int sd = TideRoomState._tideStartDay;
                string desc;
                bool tideToday = day == sd || day == sd + 1;
                // 报纸配图跟随当天实况：鱼汛日（今夜/明夜）用月夜鱼汛图；其余日子换成「风平浪静」静海图。
                // 两张图共用同一个 Texture2D 实例（报纸模组内部字典持有它的引用），按日原地换像素即可。
                ApplyBetterPicture(!tideToday);
                if (day == sd)
                {
                    desc = Loc.T("tide.news.now", FishName(TideRoomState._tideFishA),
                        FishName(TideRoomState._tideFishB), KindName(TideRoomState._tideKind));
                }
                else if (day == sd + 1)
                {
                    desc = Loc.T("tide.news.second", FishName(TideRoomState._tideFishA),
                        FishName(TideRoomState._tideFishB), KindName(TideRoomState._tideKind));
                }
                else
                {
                    // 不是鱼汛夜：当天报纸只报风平浪静，不提前泄漏后续鱼汛。
                    desc = Loc.T("tide.news.lull");
                }
                StoreEvent ev = new StoreEvent();
                ev.identifier = NewsId;
                ev.eventType = StoreEvent.EventType.COSMETIC;
                ev.eventArea = StoreEvent.EventArea.ALL;
                ev.newsName = Loc.T("tide.news.title");
                ev.displayName = ev.newsName;
                ev.newsDescription = desc;
                ev.duration = 1;
                ev.isPermanent = true;
                ev.isHiddenFromNewsPaper = false;
                ev.importance = 999;
                return ev;
            }
            catch (Exception e)
            {
                Debug.LogWarning("[DredgeFishing] tide news build failed: " + e.Message);
                return null;
            }
        }

        // ------------------------------------------------------------------ "更好的报纸" 兼容
        // 该模组（local.newspaper.illustrations）用自己的 NewspaperPages 接管 SelectLayout / PopulateUI
        // 的排版，支持多页翻页与事件配图。我们完全不 Patch PopulateUI，只做两件事：
        //  1) 在它的 SelectLayout Prefix（Priority 0）之前，把潮汐预报事件追加进它的事件列表；
        //  2) 在它的 OnModAssetsLoaded 回调之前，把内嵌的黑白像素插画（512×384，5 色旧报纸油墨）
        //     以 "dredge_tide_news" 键塞进它的 Textures，由它按事件配图显示。
        // 未启用该模组时：第 1 步退化为把潮汐预报插进原版事件列表第一位，PopulateUI 仍由原版执行
        // （纯文字排版），第 2 步不会触发，因此玩家没装报纸模组时仍是原版纯文字报纸。
        //  - 它的 EditorialOrder 对「非头条、无议价、非抽奖」的事件按 importance 升序排；
        //    我们的事件设 importance=999、IsPriority=false、startDay=-1，即排到该类末尾、落在分页末页。
        // 全程只用游戏自身的 ModLoader/ModHook 公开数据，不对其它模组做反射，
        // 否则 ModScanner 会以 reflection-external 拒绝加载整个模组。
        private const string BetterNewsModId = "local.newspaper.illustrations";
        private const string BetterPictureRel = "Textures/UI/tide_news_illus.png";      // 鱼汛夜：月夜潮汐图
        private const string CalmPictureRel = "Textures/UI/tide_news_calm.png";         // 平静日：风平浪静静海图
        private static Texture2D _betterPicture;
        private static byte[] _betterBytesStorm;
        private static byte[] _betterBytesCalm;
        private static bool _betterPictureIsCalm;

        private static bool BetterNewsActive()
        {
            try
            {
                List<LoadedMod> mods = ModLoader.Mods;
                if (mods != null)
                {
                    for (int i = 0; i < mods.Count; i++)
                    {
                        LoadedMod m = mods[i];
                        if (m != null && m.IsEnabled && m.Instance != null && m.Manifest != null && m.Manifest.ID == BetterNewsModId)
                            return true;
                    }
                }
            }
            catch { }
            return false;
        }

        private static Texture2D BetterPicture()
        {
            if (_betterPicture != null && _betterPictureIsCalm) ApplyBetterPicture(false);
            if (_betterPicture != null) return _betterPicture;
            try
            {
                _betterBytesStorm = EmbeddedAssets.LoadBytes(BetterPictureRel);
                if (_betterBytesStorm == null) return null;
                Texture2D tex = new Texture2D(2, 2, TextureFormat.RGBA32, false);
                if (!tex.LoadImage(_betterBytesStorm, false)) return null;
                tex.name = "tide_news_illus";
                tex.wrapMode = TextureWrapMode.Clamp;
                tex.filterMode = FilterMode.Point;
                _betterPicture = tex;
                _betterPictureIsCalm = false;
            }
            catch (Exception e)
            {
                Debug.LogWarning("[DredgeFishing] better newspaper picture build failed: " + e.Message);
            }
            return _betterPicture;
        }

        // 原地把已喂给报纸模组的同一张 Texture2D 切换成平静日 / 鱼汛日插画。
        // 不新增键、不改其它模组字段：报纸模组内部字典和已建好的 UI 都仍指向这一张贴图对象。
        private static void ApplyBetterPicture(bool calm)
        {
            try
            {
                if (_betterPicture == null) return;
                if (_betterPictureIsCalm == calm) return;
                byte[] bytes = calm ? _betterBytesCalm : _betterBytesStorm;
                if (bytes == null)
                {
                    bytes = EmbeddedAssets.LoadBytes(calm ? CalmPictureRel : BetterPictureRel);
                    if (calm) _betterBytesCalm = bytes; else _betterBytesStorm = bytes;
                }
                if (bytes == null) return;
                if (_betterPicture.LoadImage(bytes, false))
                {
                    _betterPicture.wrapMode = TextureWrapMode.Clamp;
                    _betterPicture.filterMode = FilterMode.Point;
                    _betterPictureIsCalm = calm;
                }
            }
            catch (Exception e)
            {
                Debug.LogWarning("[DredgeFishing] better newspaper picture switch failed: " + e.Message);
            }
        }

        // 在 "更好的报纸" 的 OnModAssetsLoaded 回调执行之前，把潮汐预报插画放进它这次加载的贴图表。
        [HarmonyPatch(typeof(ModHook), "FireOnModAssetsLoaded")]
        internal static class BetterNewsTextureFeedPatch
        {
            private static void Prefix(LoadedMod mod)
            {
                try
                {
                    if (mod == null || mod.Manifest == null || mod.Manifest.ID != BetterNewsModId) return;
                    if (mod.Textures == null) return;
                    Texture2D existing;
                    if (mod.Textures.TryGetValue(NewsId, out existing) && existing != null) return;
                    Texture2D tex = BetterPicture();
                    if (tex != null) mod.Textures[NewsId] = tex;
                }
                catch (Exception e)
                {
                    Debug.LogWarning("[DredgeFishing] better newspaper picture feed failed: " + e.Message);
                }
            }
        }

        // 在 "更好的报纸" SelectLayout Prefix（Priority 0）之前把我们的潮汐预报塞进事件列表。
        //  - 启用报纸模组：把潮汐预报追加进它的事件列表，由它的多页图文排版展示，配图由
        //    BetterNewsTextureFeedPatch 喂给它的 Textures；插画只属于该模组。
        //  - 未启用报纸模组：只插进原版事件列表第一位，完全不接管 PopulateUI，也不注入任何图片，
        //    原版报纸继续走自己的纯文字排版（玩家没装报纸模组时保持原版纯文字报纸）。
        [HarmonyPatch(typeof(NewsUIManager), "SelectLayout")]
        internal static class TideNewsSelectPatch
        {
            [HarmonyPriority(100)]
            private static void Prefix(ref List<StoreEvent> __0)
            {
                try
                {
                    if (__0 == null) return;
                    __0.RemoveAll(e => e == null || e.identifier == NewsId);
                    StoreEvent tideEv = BuildNewsEvent();
                    if (tideEv == null) return;
                    if (BetterNewsActive()) __0.Add(tideEv);
                    else __0.Insert(0, tideEv);
                }
                catch (Exception e)
                {
                    Debug.LogWarning("[DredgeFishing] tide news select inject failed: " + e.Message);
                }
            }
        }

        // 快速交通界面（TransitUI）里每张地点卡下方列的是 AfterhourLocation.ActiveEvents。
        // 原版地点只在特定星期/随机有事时才显示文字，没事的日子就是空白；
        // 给银河钓场补一条常显的潮汐预报公告（即使当天还没跑过新一天随机，也保证卡片有内容）。
        [HarmonyPatch(typeof(AfterhourLocation), "get_ActiveEvents")]
        internal static class TideBulletinCardPatch
        {
            private static void Postfix(AfterhourLocation __instance, List<AfterhourEventDefinition> __result)
            {
                try
                {
                    AfterhourEventDefinition def = DredgeFishingMod.TideBulletinDef;
                    if (def == null || __instance == null || __result == null) return;
                    if (__instance.Id != DredgeFishingMod.LocationId) return;
                    for (int i = 0; i < __result.Count; i++)
                        if (__result[i] != null && __result[i].id == def.id) return;
                    __result.Add(def);
                }
                catch { }
            }
        }
    }
}