using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace DredgeFishing
{
    /// <summary>
    /// v3.11.0 石祭坛：3×3 克苏鲁石雕物品（仅钓鱼概率获得）、鱼骨头杂物、献祭值与随机祝福。
    /// 状态存在「暗涌图鉴」的 DREDGE_ROOM_TAG（TideRoomState）里，随存档保存。
    /// </summary>
    public static class AltarSystem
    {
        public const string AltarId = "dredge_altar";
        public const string AltarSprite = "altar_stone";
        public const string FishBonesId = "dredge_fish_bones";
        public const string FishBonesSprite = "fish_bones";
        public const string FishBonesTag = "DREDGE_FISH_BONES_TAG";

        public const int GridSize = 3;
        public const int BlessingThreshold = 100;
        public const float AltarDropChance = 0.004f;   // 钓鱼 0.4% 概率（仅在尚未持有时）
        public const float SacrificeNoteChance = 0f;   // v3.11.7：祭坛不再掉残页；残页只在拿刀杀鱼后极小概率掉落

        // 祝福类型
        public const int BlessNone = 0;
        public const int BlessTideFine = 1;     // 下次鱼汛必出精良及以上
        public const int BlessTideRare = 2;     // 下次鱼汛必出稀有及以上
        public const int BlessFreeCasts = 3;    // 免 3 次抛竿费
        public const int BlessBigNext = 4;      // 下次钓获必出大体型
        public const int BlessAberrantUp = 5;   // 3 次钓获内稀有/畸变率提高
        public const int BlessAberrantDown = 6; // 3 次钓获内稀有/畸变率降低
        public const int BlessGradeUp = 7;      // 下次钓获品级 +1
        // v3.18.0 新增祝福
        public const int BlessTwinTail = 8;      // 下次钓获额外多出一条同种同品阶的鱼
        public const int BlessPureWater = 9;     // 接下来 3 次抛竿必为鱼获（跳过杂物/海草/鱼卵/宝箱等）
        public const int BlessChestNext = 10;    // 下一竿必得海底宝箱
        public const int BlessAbyssalEgg = 11;   // 下一枚养成的鱼苗必为畸变体
        public const int BlessStarGrade = 12;    // 下次钓获品级至少为棱彩
        public const int BlessGamble = 13;       // 下次钓获品级在普通与传说之间二选一
        public const int BlessGoldScale = 14;    // 接下来 3 条钓获售价 +50%
        public const int BlessTransform = 15;    // 接下来 3 次科技鱼箱手喂，达门槛必进阶
        public const int BlessLifeEgg = 16;      // 下一竿必得一枚受精鱼卵
        // v3.21.0 新增「海克斯」风祝福（三选一卡牌）
        public const int BlessDualHook = 17;       // 接下来 3 次鱼获额外多 1 条随机鱼
        public const int BlessAdvantage = 18;      // 接下来 5 次鱼获品级掷两次取高
        public const int BlessLootBoost = 19;      // 接下来 3 竿宝箱/金钥/藏品掉率 ×3
        public const int BlessMaxSize = 20;        // 下次鱼获体型拉满
        public const int BlessRebate = 21;         // 立刻返还 60 祭坛值
        public const int BlessSacrificeEcho = 22;  // 接下来 2 次献祭点数翻倍
        public const int BlessUnseen = 23;         // 接下来 5 竿优先未收录鱼种
        public const int BlessAberrantMirror = 24; // 下次钓到普通鱼，额外附赠同种畸变体
        public const int BlessGoldenTouch = 25;    // 接下来 5 条鱼获售价 +35%
        public const int BlessGrowth = 26;         // 接下来 3 次鱼箱手喂成长量翻倍
        public const int BlessLuckyStrike = 27;    // 下次鱼获售价翻倍
        public const int BlessRareTide = 28;       // 接下来 3 竿必为鱼获且品级至少稀有
        // v3.23.0 新增「概率 / 质变 / 刷新」系海克斯
        public const int BlessPrismOath = 29;      // 棱彩预兆：下一次赐福的 3 张海克斯全部必为棱彩
        public const int BlessTransmute = 30;      // 质变：立刻把当前已获得的所有海克斯随机质变为新的海克斯（即时生效）
        public const int BlessLuckyTide = 31;      // 幸运潮汐：下一次赐福中棱彩海克斯出现概率大幅提升
        public const int BlessRefreshGear = 32;    // 刷新装置：永久使每次赐福每张海克斯额外多刷新 1 次
        public const int BlessGildOath = 33;       // 镀金之约：下一次赐福的 3 张海克斯至少为稀有品质
        public const int BlessCount = 33;

        // 祝福稀有度（决定卡牌颜色/边框与抽卡权重）：0 普通（银辉） / 1 稀有（鎏金） / 2 棱彩
        public const int RarityCommon = 0;
        public const int RarityRare = 1;
        public const int RarityEpic = 2;

        public static int BlessingRarity(int id)
        {
            switch (id)
            {
                case BlessChestNext:
                case BlessStarGrade:
                case BlessMaxSize:
                case BlessAberrantMirror:
                case BlessRareTide:
                case BlessPrismOath:
                case BlessTransmute:
                    return RarityEpic;
                case BlessLuckyTide:
                case BlessRefreshGear:
                case BlessGildOath:
                case BlessTideRare:
                case BlessAberrantDown:
                case BlessTwinTail:
                case BlessPureWater:
                case BlessAbyssalEgg:
                case BlessGamble:
                case BlessLifeEgg:
                case BlessDualHook:
                case BlessLootBoost:
                case BlessRebate:
                case BlessSacrificeEcho:
                case BlessLuckyStrike:
                    return RarityRare;
                default:
                    return RarityCommon;
            }
        }

        public static string RarityName(int rarity)
        {
            switch (rarity)
            {
                case RarityEpic: return Loc.T("bless.rarity.2");
                case RarityRare: return Loc.T("bless.rarity.1");
                default: return Loc.T("bless.rarity.0");
            }
        }

        public static int SacrificeValueForGrade(int grade)
        {
            switch (grade)
            {
                case 0: return 1;   // 普通
                case 1: return 2;   // 良好
                case 2: return 3;   // 精良
                case 3: return 4;   // 珍稀
                case 4: return 6;   // 稀有
                case 5: return 8;   // 棱彩
                case 6: return 12;  // 传说
                case 7: return 20;  // 畸变
                default: return 1;
            }
        }

        public static string BlessingName(int id) { return Loc.T("altar.bless." + id + ".name"); }
        public static string BlessingDesc(int id) { return Loc.T("altar.bless." + id + ".desc"); }

        /// <summary>单次求得该祝福时的生效次数（按次数的祝福在下方列出，其余一次）。</summary>
        public static int BlessingCharges(int id)
        {
            switch (id)
            {
                case BlessFreeCasts:
                case BlessAberrantUp:
                case BlessAberrantDown:
                case BlessPureWater:
                case BlessGoldScale:
                case BlessTransform:
                case BlessDualHook:
                case BlessLootBoost:
                case BlessSacrificeEcho:
                case BlessRareTide: return 3;
                case BlessAdvantage:
                case BlessUnseen:
                case BlessGoldenTouch: return 5;
                case BlessGrowth: return 3;
                default: return 1;
            }
        }

        public static bool HasBlessing(int id)
        {
            return TideRoomState.HasBlessing(id);
        }

        /// <summary>v3.11.26：只要献祭值攒满就能求取，已有祝福不再阻挡（新旧祝福可并存）。</summary>
        public static bool CanClaimBlessing()
        {
            return TideRoomState.AltarPoints >= BlessingThreshold;
        }

        /// <summary>v3.23.0：本次赐福（含刷新）沿用的「预兆」状态，由 RollOffer 在抽牌前消耗对应祝福后记录。</summary>
        private static bool _offerPrism, _offerGild, _offerLucky;
        public static bool OfferPrism { get { return _offerPrism; } }
        public static bool OfferGild { get { return _offerGild; } }
        public static bool OfferLucky { get { return _offerLucky; } }

        /// <summary>
        /// v3.23.0：从 1..BlessCount 里「完全随机」抽 count 张互不重复的海克斯（等概率，不再按稀有度加权，也没有保底）。
        /// 抽牌前先消耗「棱彩预兆 / 镀金之约 / 幸运潮汐」等预兆类祝福，并让本次赐福的所有刷新沿用同一套规则。
        /// </summary>
        public static int[] RollOffer(int count = 3)
        {
            if (count < 1) count = 1;
            if (count > BlessCount) count = BlessCount;
            _offerPrism = false; _offerGild = false; _offerLucky = false;
            bool consumed = false;
            if (TideRoomState.ConsumeBlessing(BlessPrismOath, 1)) { _offerPrism = true; consumed = true; }
            else if (TideRoomState.ConsumeBlessing(BlessGildOath, 1)) { _offerGild = true; consumed = true; }
            if (TideRoomState.ConsumeBlessing(BlessLuckyTide, 1)) { _offerLucky = true; consumed = true; }
            if (consumed) TideRoomState.Save();

            int[] picked = new int[count];
            List<int> pool = new List<int>(BlessCount);
            for (int i = 1; i <= BlessCount; i++) pool.Add(i);
            for (int k = 0; k < count; k++)
            {
                int chosenIdx = PickOfferIndex(pool);
                picked[k] = pool[chosenIdx];
                pool.RemoveAt(chosenIdx);
            }
            return picked;
        }

        /// <summary>在当前候选池里按本次预兆规则挑一个下标：平时等概率；棱彩预兆只出棱彩；镀金之约只出稀有/棱彩；幸运潮汐提高高等稀有度权重。</summary>
        private static int PickOfferIndex(List<int> pool)
        {
            List<int> cand = new List<int>(pool.Count);
            for (int i = 0; i < pool.Count; i++)
            {
                int r = BlessingRarity(pool[i]);
                if (_offerPrism && r != RarityEpic) continue;
                if (_offerGild && r < RarityRare) continue;
                cand.Add(i);
            }
            if (cand.Count == 0)
            {
                for (int i = 0; i < pool.Count; i++) cand.Add(i);
            }
            int total = 0;
            for (int i = 0; i < cand.Count; i++) total += OfferWeight(BlessingRarity(pool[cand[i]]));
            int roll = UnityEngine.Random.Range(0, Mathf.Max(1, total));
            int last = cand[0];
            for (int i = 0; i < cand.Count; i++)
            {
                last = cand[i];
                roll -= OfferWeight(BlessingRarity(pool[last]));
                if (roll < 0) return last;
            }
            return last;
        }

        private static int OfferWeight(int rarity)
        {
            if (!_offerLucky) return 1;                  // 完全随机：每个海克斯等概率
            if (rarity == RarityEpic) return 6;          // 幸运潮汐：棱彩权重 ×6
            if (rarity == RarityRare) return 2;          //          稀有权重 ×2
            return 1;
        }

        /// <summary>v3.23.0：刷新一张卡 —— 换成一张「与旧卡不同、也与另外两张不重复」的海克斯（沿用本次赐福的预兆规则）。</summary>
        public static int RollRefresh(int oldId, int[] otherIds)
        {
            List<int> pool = new List<int>(BlessCount);
            for (int i = 1; i <= BlessCount; i++)
            {
                if (i == oldId) continue;
                bool dup = false;
                if (otherIds != null)
                {
                    for (int k = 0; k < otherIds.Length; k++)
                        if (otherIds[k] == i) { dup = true; break; }
                }
                if (!dup) pool.Add(i);
            }
            if (pool.Count == 0) return oldId;
            int idx = PickOfferIndex(pool);
            return pool[idx];
        }

        /// <summary>
        /// v3.23.0「质变」：把当前已获得的所有海克斯（按种类）随机质变为同数量的新海克斯；没有可质变的海克斯时改为赠予 2 个随机海克斯。
        /// 返回质变后的新海克斯编号列表（用于提示）。
        /// </summary>
        public static List<int> TransmuteAllBlessings()
        {
            List<int> oldIds = new List<int>();
            IReadOnlyList<BlessEntry> list = TideRoomState.Blessings;
            if (list != null)
            {
                for (int i = 0; i < list.Count; i++)
                {
                    BlessEntry e = list[i];
                    if (e != null && e.id > 0 && e.left > 0 && !oldIds.Contains(e.id)) oldIds.Add(e.id);
                }
            }
            int want = oldIds.Count > 0 ? oldIds.Count : 2;
            List<int> pool = new List<int>();
            for (int i = 1; i <= BlessCount; i++)
            {
                if (i == BlessTransmute) continue;   // 不会质变成「质变」本身
                if (i == BlessRebate) continue;      // 即时类不进祝福列表
                if (i == BlessRefreshGear) continue; // 永久类不进祝福列表
                if (oldIds.Contains(i)) continue;    // 保证变成的是「新的」
                pool.Add(i);
            }
            List<int> result = new List<int>();
            for (int k = 0; k < want && pool.Count > 0; k++)
            {
                int idx = UnityEngine.Random.Range(0, pool.Count);
                result.Add(pool[idx]);
                pool.RemoveAt(idx);
            }
            if (result.Count == 0) return result;
            // v3.29.1 修复：可换的「全新」赐福不够时，旧实现会直接用更少的赐福整表替换，把玩家已有的其他赐福全部抹掉。
            // 现在把没被换掉的旧赐福按原种类保留下来，补足「同数量」；只有候选池够时才全部焕新。
            if (result.Count < want && oldIds.Count > 0)
            {
                for (int i = 0; i < oldIds.Count && result.Count < want; i++)
                {
                    int keep = oldIds[i];
                    if (keep > 0 && !result.Contains(keep)) result.Add(keep);
                }
            }
            TideRoomState.ReplaceAllBlessings(result);
            return result;
        }

        /// <summary>当前同时持有的不同祝福种类数。</summary>
        public static int ActiveDistinctCount()
        {
            IReadOnlyList<BlessEntry> list = TideRoomState.Blessings;
            if (list == null || list.Count == 0) return 0;
            HashSet<int> seen = new HashSet<int>();
            for (int i = 0; i < list.Count; i++)
            {
                BlessEntry e = list[i];
                if (e != null && e.id > 0 && e.left > 0) seen.Add(e.id);
            }
            return seen.Count;
        }

        /// <summary>v3.21.0：玩家在卡牌三选一中选定一张后才扣 100 祭坛值、发祝福并记录成就；未选不扣点。</summary>
        public static int ApplyBlessingChoice(int id)
        {
            if (id < 1 || id > BlessCount) return BlessNone;
            if (!CanClaimBlessing()) return BlessNone;
            TideRoomState._altarPoints = Mathf.Max(0, TideRoomState._altarPoints - BlessingThreshold);
            if (id == BlessRebate)
            {
                // 「即时补给」：立刻返还 60 祭坛值，不进入祝福列表
                TideRoomState._altarPoints += 60;
            }
            else if (id == BlessSacrificeEcho)
            {
                // 「回响之祭」：仅接下来 2 次献祭翻倍（与文案一致）
                TideRoomState.AddBlessing(id, 2);
            }
            else if (id == BlessTransmute)
            {
                // v3.23.0「质变」：立刻把当前已获得的海克斯全部随机质变成新的海克斯（即时生效，不进入祝福列表）
                TransmuteAllBlessings();
            }
            else if (id == BlessRefreshGear)
            {
                // v3.23.0「刷新装置」：永久提升每次赐福时每张卡可额外刷新的次数（不进入祝福列表）
                TideRoomState.AddBlessRefreshBonus(1);
            }
            else
            {
                // 同类型叠次数，不同类型并存
                TideRoomState.AddBlessing(id, BlessingCharges(id));
            }
            TideRoomState.Save();
            try
            {
                FishAchievements.OnBlessingChosen(id, BlessingRarity(id), ActiveDistinctCount());
                if (id == BlessTransmute) FishAchievements.OnBlessingTransmuted();
            }
            catch { }
            return id;
        }

        /// <summary>旧接口保留：直接按旧随机池求取一个祝福（供兼容调用）。</summary>
        public static int ClaimBlessing()
        {
            if (!CanClaimBlessing()) return BlessNone;
            int[] offer = RollOffer(3);
            if (offer == null || offer.Length == 0) return BlessNone;
            return ApplyBlessingChoice(offer[0]);
        }

        /// <summary>免抛竿费祝福：返回 true 表示本次免费并消耗一次。</summary>
        public static bool TryConsumeFreeCast()
        {
            if (!TideRoomState.ConsumeBlessing(BlessFreeCasts, 1)) return false;
            TideRoomState.Save();
            return true;
        }

        /// <summary>稀有/畸变率修正（祝福）：按“是否持有”生效，多次求得同一祝福只叠加次数（延长生效次数），不放大单次幅度。</summary>
        public static float LuckyChanceDelta()
        {
            float delta = 0f;
            if (TideRoomState.BlessingLeft(BlessAberrantUp) > 0) delta += 0.10f;
            if (TideRoomState.BlessingLeft(BlessAberrantDown) > 0) delta -= 0.15f;
            return delta;
        }

        /// <summary>v3.18.0：通用按次消耗（新祝福用）。</summary>
        public static void ConsumeOne(int id)
        {
            if (TideRoomState.ConsumeBlessing(id, 1)) TideRoomState.Save();
        }

        /// <summary>钓获鱼时消耗按次数的祝福（体型/品级/畸变修正 + 星辉/赌局/点金/双尾 + v3.21.0 新祝福）。</summary>
        public static void ConsumeOnFishCatch(bool usedBig, bool usedGrade, bool usedLucky,
            bool usedStar = false, bool usedGamble = false, bool usedGold = false, bool usedTwin = false,
            bool usedAdvantage = false, bool usedMaxSize = false, bool usedGoldenTouch = false,
            bool usedLuckyStrike = false, bool usedUnseen = false, bool usedAberrantMirror = false,
            bool usedDualHook = false)
        {
            bool changed = false;
            if (usedBig && TideRoomState.ConsumeBlessing(BlessBigNext, 1)) changed = true;
            if (usedGrade && TideRoomState.ConsumeBlessing(BlessGradeUp, 1)) changed = true;
            if (usedLucky)
            {
                // 同时存在「躁动」和「静潮」时优先消耗增益（躁动）
                if (TideRoomState.ConsumeBlessing(BlessAberrantUp, 1)) changed = true;
                else if (TideRoomState.ConsumeBlessing(BlessAberrantDown, 1)) changed = true;
            }
            if (usedStar && TideRoomState.ConsumeBlessing(BlessStarGrade, 1)) changed = true;
            if (usedGamble && TideRoomState.ConsumeBlessing(BlessGamble, 1)) changed = true;
            if (usedGold && TideRoomState.ConsumeBlessing(BlessGoldScale, 1)) changed = true;
            if (usedTwin && TideRoomState.ConsumeBlessing(BlessTwinTail, 1)) changed = true;
            if (usedAdvantage && TideRoomState.ConsumeBlessing(BlessAdvantage, 1)) changed = true;
            if (usedMaxSize && TideRoomState.ConsumeBlessing(BlessMaxSize, 1)) changed = true;
            if (usedGoldenTouch && TideRoomState.ConsumeBlessing(BlessGoldenTouch, 1)) changed = true;
            if (usedLuckyStrike && TideRoomState.ConsumeBlessing(BlessLuckyStrike, 1)) changed = true;
            if (usedUnseen && TideRoomState.ConsumeBlessing(BlessUnseen, 1)) changed = true;
            if (usedAberrantMirror && TideRoomState.ConsumeBlessing(BlessAberrantMirror, 1)) changed = true;
            if (usedDualHook && TideRoomState.ConsumeBlessing(BlessDualHook, 1)) changed = true;
            if (changed) TideRoomState.Save();
        }

        public static void ConsumeTideBlessing()
        {
            bool changed = false;
            // 同时持有「稀有」与「精良」时先消耗更强的稀有
            if (TideRoomState.ConsumeBlessing(BlessTideRare, 1)) changed = true;
            else if (TideRoomState.ConsumeBlessing(BlessTideFine, 1)) changed = true;
            if (changed) TideRoomState.Save();
        }

        // ------------------------------------------------------------------ items

        public static void Register(ModItemDirectory dir)
        {
            if (dir == null) return;
            if (!dir.Has(AltarId)) dir.Add(AltarId, () => CreateAltar());
            if (!dir.Has(FishBonesId)) dir.Add(FishBonesId, () => CreateFishBones());
        }

        public static bool IsAltar(GameItem item)
        {
            if (item == null) return false;
            try { return item.identifier == AltarId; } catch { return false; }
        }

        public static bool OwnsAltar()
        {
            try
            {
                EmporiumEntry emp = EmporiumEntry.Instance;
                if (emp == null) return false;
                List<GameItem> all = emp.GetAllOwnedItems();
                if (all == null) return false;
                for (int i = 0; i < all.Count; i++)
                    if (all[i] != null && all[i].identifier == AltarId) return true;
            }
            catch { }
            return false;
        }

        public static GameItem CreateAltar()
        {
            try
            {
                DredgeFishingMod.EnsureSpritePPU();
                GameItemElement item = new GameItemElement(AltarId, "Items/itematlas", "unknown");
                item.SetName(Loc.T("altar.name"));
                item.SetSpriteAndShapeFromMod(DredgeFishingMod.ModId, AltarSprite);
                GridShapeBuilder shape = new GridShapeBuilder(3, 3);
                shape.SetData("111111111", 3);
                item.SetShape(shape);
                try { item.ValidatePartialSprite(); } catch { }
                try { item.background.image.alphaHitTestMinimumThreshold = 0f; } catch { }
                item.shortDescription = Loc.T("altar.desc");
                item.flavorText = "";
                item.unitValue = 0L;
                item.EnableTag("IS_OWNED_TAG");
                item.EnableTag("ALTAR_ITEM_TAG");
                item.SetGameItemType("HOUSEHOLD_GOOD");
                item.canActivateSlotItemFunc = (s, inv, slot) => true;
                item.mayActivateSlotItemFunc = (s, inv, slot) => true;
                item.onActivateSlotItemFunc = (s, inv, slot) => { AltarUI.Open(); };
                try { ModHelper.SetSource(item, DredgeFishingMod.ModId, Loc.T("mod.name")); } catch { }
                RefreshAltarTooltip(item);
                item.onLoaded = (Action<GameItem>)Delegate.Combine(item.onLoaded, (Action<GameItem>)(loaded =>
                {
                    try { RefreshAltarTooltip(loaded); } catch { }
                }));
                return item;
            }
            catch (Exception e)
            {
                Debug.LogError("[DredgeFishing] altar item create failed: " + e);
                return null;
            }
        }

        public static void RefreshAltarTooltip(GameItem item)
        {
            if (item == null) return;
            try
            {
                item.shortDescription = Loc.T("altar.desc") + "\n" + Loc.T("altar.acc", TideRoomState.AltarPoints, BlessingThreshold);
                try { item.Validate(); } catch { }
            }
            catch { }
        }

        public static GameItem CreateFishBones()
        {
            try
            {
                DredgeFishingMod.EnsureSpritePPU();
                GameItemElement item = new GameItemElement(FishBonesId, "Items/itematlas", "unknown");
                item.SetName(Loc.T("fishbones.name"));
                item.SetSpriteAndShapeFromMod(DredgeFishingMod.ModId, FishBonesSprite);
                // v3.11.26：鱼骨头改为 2 格宽 × 1 格高（贴图 256×128）
                GridShapeBuilder shape = new GridShapeBuilder(2, 1);
                shape.SetData("11", 2);
                item.SetShape(shape);
                try { item.ValidatePartialSprite(); } catch { }
                try { item.background.image.alphaHitTestMinimumThreshold = 0f; } catch { }
                item.shortDescription = Loc.T("fishbones.desc");
                item.flavorText = "";
                // v3.11.41：鱼骨头不再走原版堆叠（MaxNumAdd=1 也叠不起来，且会盖过合成高亮）；
                // 改为拖到另一根鱼骨头/骨堆上，由 BonePiles 判定合成。每根价值 8 信用点。
                item.unitValue = BonePiles.BoneValue;
                item.unitCount = 1;
                item.EnableTag("IS_OWNED_TAG");
                item.EnableTag(FishBonesTag);
                try { item.ModifyTag(BonePiles.CountTag, st => { st.Enable(); st.SetInt(1); }, true); } catch { }
                item.SetGameItemType("MATERIAL");
                item.mayStackItemFunc = (a, b) => false;
                item.mayThisTargetItemFunc = (s, t) => BonePiles.CanBoneTarget(s, t);
                item.canThisTargetItemFunc = (s, t) => BonePiles.CanBoneTarget(s, t);
                item.onThisTargetItemFunc = (s, t) => BonePiles.OnBoneTarget(s, t);
                // v3.11.59：单根鱼骨头拿起 / 放下播前半段骨头声（两声「咔哒、咔嗒」）
                try
                {
                    if (BonePileAudio.EnsureMoveClipRegistered())
                    {
                        item.soundDragStart = BonePileAudio.MoveSoundId;
                        item.soundDragEnd = BonePileAudio.MoveSoundId;
                    }
                }
                catch { }
                try { ModHelper.SetSource(item, DredgeFishingMod.ModId, Loc.T("mod.name")); } catch { }
                return item;
            }
            catch (Exception e)
            {
                Debug.LogError("[DredgeFishing] fish bones item create failed: " + e);
                return null;
            }
        }

        // Only the upper shopping table is eligible. Never redirect bones into a backpack.
        internal static bool TrySacrificeOnTable(GameItem fish)
        {
            if (fish == null || fish.parentInventory == null) return false;
            var emp = EmporiumEntry.Instance;
            var table = emp != null ? emp.frontInvinvElement : null;
            if (table == null) return false;
            GameItem bones = null;
            bool committed = false;
            try
            {
                bones = CreateFishBones();
                if (bones == null) return false;
                if (GraphUtils.TryAcceptAll(table, bones) != 0 || bones.parentInventory != table) return false;
                fish.Destroy();
                committed = true;
                return true;
            }
            catch (Exception ex) { Debug.LogWarning("[DredgeFishing] altar delivery: " + ex.Message); return false; }
            finally
            {
                if (!committed && bones != null) { try { bones.Destroy(); } catch { } }
            }
        }

        public static bool GiveToPlayer(GameItem item)
        {
            if (item == null) return false;
            try
            {
                EmporiumEntry emp = EmporiumEntry.Instance;
                if (emp == null) return false;
                try
                {
                    GraphUtils.EmporiumTryAdd(emp.invElement, item);
                    if (item.parentInventory != null) return true;
                }
                catch { }
                try
                {
                    int leftover = GraphUtils.TryAcceptAll(emp.afterhourInventory, item);
                    if (leftover <= 0) return true;
                }
                catch { }
                try
                {
                    GraphUtils.EmporiumTryAdd(emp.backInvinvElement, item);
                    if (item.parentInventory != null) return true;
                }
                catch { }
            }
            catch { }
            return item.parentInventory != null;
        }
    }
}