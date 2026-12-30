using System;
using System.Collections.Generic;
using HarmonyLib;
using UnityEngine;
using UnityEngine.UI;

namespace DredgeFishing
{
    /// <summary>
    /// v3.35.0 NPC 肖像注册：把 `素材` 文件夹处理好的透明底半身像注册进原版 SpriteDict，
    /// 供 邪教分子 / 邪教分子变异 / 收藏家贵族 / 贫困者 / 下层居民 / 农妇三形态 / 治安官 / 线人 使用。
    /// v3.46：删除未使用的「被吞噬者」备用立绘（Eaten）；线人立绘暂放入下层居民随机外观池。
    /// v3.45.1：新增戴兜帽的信徒「奥德里克·韦恩」（dredge_npc_hooded，取自《渔帆暗涌》戴兜帽的人截图抠图）。
    /// 素材尺寸 576×422 是原版客户帧 288×211 的 2 倍，所以精灵用 PPU=200 创建，与原版客户同屏尺寸一致。
    /// </summary>
    public static class NpcSprites
    {
        public const string Cultist = "dredge_npc_cultist";
        public const string CultistLight = "dredge_npc_cultist_light";
        public const string CultistMedium = "dredge_npc_cultist_medium";
        public const string CultistMut = "dredge_npc_cultist_mut";
        public const string Noble = "dredge_npc_noble";
        public const string Poor = "dredge_npc_poor";
        public const string LowerA = "dredge_npc_lower_a";
        public const string LowerB = "dredge_npc_lower_b";
        public const string Farmwife = "dredge_npc_farmwife";
        public const string FarmwifeLight = "dredge_npc_farmwife_light";
        public const string FarmwifeMedium = "dredge_npc_farmwife_medium";
        public const string FarmwifeMut = "dredge_npc_farmwife_mut";
        public const string Buyer = "dredge_npc_buyer";
        public const string BuyerLight = "dredge_npc_buyer_light";
        public const string BuyerMedium = "dredge_npc_buyer_medium";
        public const string BuyerHeavy = "dredge_npc_buyer_heavy";
        public const string Sheriff = "dredge_npc_sheriff";
        public const string Informant = "dredge_npc_informant";
        public const string Hooded = "dredge_npc_hooded";

        private static readonly string[] AllKeys =
        {
            Cultist, CultistLight, CultistMedium, CultistMut, Noble, Poor, LowerA, LowerB,
            Farmwife, FarmwifeLight, FarmwifeMedium, FarmwifeMut,
            Buyer, BuyerLight, BuyerMedium, BuyerHeavy, Sheriff, Informant, Hooded
        };

        private static readonly Dictionary<string, Sprite> _cache = new Dictionary<string, Sprite>(StringComparer.Ordinal);

        /// <summary>把全部 NPC 精灵塞进 SpriteDict.Instance.spriteDictionary（可重复调用；字典重建后会重新填入）。</summary>
        public static void RegisterAll()
        {
            try
            {
                SpriteDict dict = SpriteDict.Instance;
                if (dict == null || dict.spriteDictionary == null) return;
                for (int i = 0; i < AllKeys.Length; i++)
                {
                    string key = AllKeys[i];
                    if (dict.spriteDictionary.ContainsKey(key)) continue;
                    Sprite sp = Load(key);
                    if (sp != null) dict.spriteDictionary[key] = sp;
                }
            }
            catch (Exception e) { Debug.LogWarning("[DredgeFishing] npc sprite register failed: " + e.Message); }
        }

        private static Sprite Load(string key)
        {
            Sprite s;
            if (_cache.TryGetValue(key, out s) && s != null) return s;
            try
            {
                byte[] bytes = EmbeddedAssets.LoadBytes("Textures/UI/" + key + ".png");
                if (bytes == null) return null;
                Texture2D tex = new Texture2D(2, 2, TextureFormat.RGBA32, false);
                if (!ImageConversion.LoadImage(tex, bytes, false)) { UnityEngine.Object.Destroy(tex); return null; }
                tex.name = "dredge_npc_tex_" + key;
                tex.wrapMode = TextureWrapMode.Clamp;
                tex.filterMode = FilterMode.Bilinear;
                Sprite sp = Sprite.Create(tex, new Rect(0f, 0f, tex.width, tex.height), new Vector2(0.5f, 0.5f),
                    200f, 0, SpriteMeshType.FullRect);
                sp.name = key;
                _cache[key] = sp;
                return sp;
            }
            catch (Exception e)
            {
                Debug.LogWarning("[DredgeFishing] npc sprite load failed for " + key + ": " + e.Message);
                return null;
            }
        }

        /// <summary>按 key 直接取我们内嵌的 NPC 立绘（不依赖 SpriteDict 字典是否已重建/已注入）。</summary>
        public static Sprite Get(string key)
        {
            if (string.IsNullOrEmpty(key) || !key.StartsWith("dredge_npc_", StringComparison.Ordinal)
                || Array.IndexOf(AllKeys, key) < 0) return null;
            return Load(key);
        }
    }

    /// <summary>
    /// v3.38.8：自定义 NPC 立绘兜底。原版 StoreClient.GetSprite() 会走 SpriteDict.GetSprite(key)，
    /// 原版找不到 key 就回退随机拾荒者立绘；即使 SpriteDict.Awake 之后我们注册过，字典也可能在换场景时重建。
    /// 这里直接对 dredge_npc_* 返回内嵌立绘，保证所有自定义 NPC 永远显示自己的贴图。
    /// </summary>
    [HarmonyPatch(typeof(SpriteDict), nameof(SpriteDict.GetSprite))]
    internal static class SpriteDictGetNpcSpritePatch
    {
        // Missing foreign keys can be supplied lazily by other mods. Never answer on their behalf.
        private static bool Prefix(string key, ref Sprite __result)
        {
            Sprite own = NpcSprites.Get(key);
            if (own == null) return true;
            __result = own;
            return false;
        }
    }

    [HarmonyPatch(typeof(SpriteDict), "Awake")]
    internal static class SpriteDictRegisterNpcPatch
    {
        private static void Postfix() { NpcSprites.RegisterAll(); }
    }

    /// <summary>
    /// v3.35.0 新 NPC 阵容：
    ///  - 收藏家贵族：每 5 天上门一次，只收畸变鱼（收购价 +50%）；到场时 55% 概率下订单，指名一种畸变鱼并指定最低体长，
    ///    交上符合条件的鱼立刻额外打一笔赏金（订单保留 4 天）。
    ///  - 贫困者 / 下层居民：每 4 天（day%4==1）上门一次，把自己钓到的鱼便宜 35% 卖给玩家，玩家可以低买高卖。
    ///  - 农妇：每 3 天（day%3==1）上门一次，四阶段——正常（卖自家便宜鱼 + 收畸变鱼解馋）→ 轻度畸变 → 中度畸变
    ///    → 重度畸变（v3.46：删除旧「疯狂」形态，畸变后依然来消费；任一畸变阶段都可被报警或击杀，
    ///    被带走/击毙后永久退场，由 TideRoomState.FarmwifeGone 记录）。
    ///  - 戴兜帽的信徒「奥德里克·韦恩」（v3.45.1）：每 5 天（day%5==3，第 8 天首次）偶尔上门，只卖不买；
    ///    对话结束后把 1~3 条自然畸变鱼摆上柜台，玩家自行决定是否按标价买下。
    /// </summary>
    public static class DredgeNpcs
    {
        public const string NobleId = "dredge_noble_collector";
        public const string PoorId = "dredge_poor_seller";
        public const string FarmwifeId = "dredge_farmwife";
        public const string HoodedId = "dredge_hooded_believer";

        public const int OrderExpireDays = 4;
        public const int FarmwifeLightAt = 1;
        public const int FarmwifeMediumAt = 2;
        public const int FarmwifeMutAt = 4;
        public const int FarmwifeReportReward = 420;

        private static int _nobleDay = -1;
        private static int _poorDay = -1;
        private static int _farmwifeDay = -1;
        private static int _hoodedDay = -1;

        public static void Init()
        {
            try
            {
                ModHook.OnGenerateCustomerNormal -= OnCustomerGenerated;
                ModHook.OnGenerateCustomerNormal += OnCustomerGenerated;
                NpcSprites.RegisterAll();
                Debug.Log("[DredgeFishing] dredge npcs hooked");
            }
            catch (Exception e) { Debug.LogWarning("[DredgeFishing] npc hook failed: " + e.Message); }
        }

        // ───────────────────────────── 公共小工具 ─────────────────────────────

        private static int Today()
        {
            try { return StoreStation.Instance != null ? StoreStation.Instance.dayCounter : 0; }
            catch { return 0; }
        }

        private static bool InStack(StoreClientManager mgr, string id)
        {
            if (mgr == null || mgr.clientStack == null) return false;
            foreach (StoreClient c in mgr.clientStack)
                if (c != null && c.identifier == id) return true;
            return false;
        }

        private static void Notify(string key)
        {
            try { StoreUIManager.Instance.Notify(Loc.T(key)); } catch { }
        }

        private static void Notify(string key, params object[] args)
        {
            try { StoreUIManager.Instance.Notify(Loc.T(key, args)); } catch { }
        }

        private static void Click()
        {
            try { AudioManager.Instance.Play3("click_vintage"); } catch { }
        }

        private static void Pay(int amount)
        {
            try { if (PlayerStore.Instance != null) PlayerStore.Instance.playerCash += amount; } catch { }
        }

        public static float GetCm(GameItem item)
        {
            if (item == null) return 0f;
            try { if (item.IsTag("DREDGE_CM_TAG")) return item.GetTagReadonly("DREDGE_CM_TAG").GetFloat(); }
            catch { }
            return 0f;
        }

        // ───────────────────────────── 顾客生成入口 ─────────────────────────────

        private static void OnCustomerGenerated(StoreClientManager mgr)
        {
            try
            {
                if (mgr == null || mgr.clientStack == null) return;
                int day = Today();
                if (day < 3) return;
                NpcSprites.RegisterAll();

                TryQueueNoble(day, mgr);
                TryQueuePoorSeller(day, mgr);
                TryQueueFarmwife(day, mgr);
                TryQueueHoodedBeliever(day, mgr);
            }
            catch (Exception e)
            {
                Debug.LogWarning("[DredgeFishing] dredge npc queue failed: " + e.Message);
            }
        }

        // ═════════════════════════════ 收藏家贵族 ═════════════════════════════

        /// <summary>订单是否仍在有效期内（未完成、未过期）。v3.47：只认 13 件畸变造物。</summary>
        public static bool HasActiveOrder(int day)
        {
            int d = TideRoomState.NobleOrderDay;
            string item = TideRoomState.NobleOrderFish;
            if (d < 0 || string.IsNullOrEmpty(item)) return false;
            if (!DredgeMaterials.IsCraftedId(item)) return false;
            if (TideRoomState.NobleOrderDoneDay >= d) return false;
            if (day > d + OrderExpireDays) return false;
            return true;
        }

        private static DredgeMaterials.CraftedDef OrderCrafted()
        {
            return DredgeMaterials.CraftedOf(TideRoomState.NobleOrderFish);
        }

        private static int OrderBonusFor(DredgeMaterials.CraftedDef def)
        {
            long v = def != null ? def.Value : 480L;
            return Mathf.Clamp((int)(v * 0.8f), 200, 1500);
        }

        private static DredgeMaterials.CraftedDef PickOrderCrafted()
        {
            List<DredgeMaterials.CraftedDef> pool = new List<DredgeMaterials.CraftedDef>();
            for (int i = 0; i < DredgeMaterials.AllCrafted.Length; i++)
            {
                DredgeMaterials.CraftedDef d = DredgeMaterials.AllCrafted[i];
                if (d != null && d.Reworked && DredgeMaterials.IsCraftedId(d.Id)) pool.Add(d);
            }
            if (pool.Count == 0) return null;
            return pool[UnityEngine.Random.Range(0, pool.Count)];
        }

        private static void TryQueueNoble(int day, StoreClientManager mgr)
        {
            if (day < 5 || day % 5 != 0) return;
            if (_nobleDay == day || InStack(mgr, NobleId)) return;
            StoreClient npc = CreateNoble(day);
            if (npc == null) return;
            _nobleDay = day;
            mgr.AddClient(npc);
            // v3.38.8：不再提前播到店通知；等顾客走到柜台，由原版对话逻辑自动播 mainDialogue（含订单内容）。
            Debug.Log("[DredgeFishing] noble collector queued for day " + day);
        }

        private static StoreClient CreateNoble(int day)
        {
            try
            {
                StoreClient c = new StoreClient();
                c.identifier = NobleId;
                c.nonShootable = true;
                c.displayName = Loc.T("npc.noble");
                c.spriteName = NpcSprites.Noble;
                StoreClientFactionSetup.InitUpperLevelCitizen(c);

                c.clientIntent = StoreClient.ClientIntent.BUY;
                c.isRegularSellDisable = true;
                c.noAcceptingContraband = false;
                c.AcceptingContrabandOverride = true;
                try { c.SetBudget(2600 + day * 60); } catch { try { c.SetBudget(2600); } catch { } }

                if (c.clientBuyingTagList == null) c.clientBuyingTagList = new List<string>();
                c.clientBuyingTagList.Clear();
                c.clientBuyingTagList.Add(DredgeMaterials.CraftedTag);
                c.clientBuyingTagList.Add(DredgeMaterials.MaterialTag);
                // v3.47.0：只收 13 件畸变造物（+50%）与 48 种畸变素材（-20%）；鱼和旧日封箱一律不收。
                // 价格差由 DredgeMaterialPricePatch 按物品标签分别乘算，不再挂全局 premiumBuy。
                c.willAcceptItem = item => DredgeMaterials.IsCrafted(item) || DredgeMaterials.IsMaterial(item);

                // 订单：沿用仍在有效期内的；完成了今天不再发新单；否则 55% 概率发新单
                bool active = HasActiveOrder(day);
                bool completedToday = TideRoomState.NobleOrderDoneDay == day;
                if (!active && !completedToday && RNG.Roll(55))
                {
                    DredgeMaterials.CraftedDef pick = PickOrderCrafted();
                    if (pick != null)
                    {
                        TideRoomState.SetNobleOrder(day, pick.Id, 0f);
                        active = true;
                    }
                }

                try
                {
                    if (c.mainDialogue != null)
                    {
                        c.mainDialogue.SetText(Loc.T("npc.noble"), Loc.T("npc.nobleLine1"));
                        Dialogue line2 = c.mainDialogue.NextDialogue();
                        if (active)
                        {
                            DredgeMaterials.CraftedDef def = OrderCrafted();
                            string iname = def != null ? Loc.T("item." + def.Id + ".name") : TideRoomState.NobleOrderFish;
                            int bonus = OrderBonusFor(def);
                            line2.SetText(Loc.T("npc.noble"), Loc.T("npc.nobleOrderLine", iname, bonus));
                            Dialogue line3 = line2.NextDialogue();
                            line3.SetText(Loc.T("npc.noble"), Loc.T("npc.nobleOrderLine2"));
                            line3.SetEndAction(() => { });
                        }
                        else
                        {
                            line2.SetText(Loc.T("npc.noble"), Loc.T("npc.nobleLine2"));
                            Dialogue line3 = line2.NextDialogue();
                            line3.SetText(Loc.T("npc.noble"), Loc.T("npc.nobleLine3"));
                            line3.SetEndAction(() => { });
                        }
                    }
                }
                catch (Exception e) { Debug.LogWarning("[DredgeFishing] noble dialogue failed: " + e.Message); }

                c.onItemBought = (item, cost) => OnNobleBought(item, day);

                c.AddBasicDialog();
                c.CompleteClientCreation();
                return c;
            }
            catch (Exception e)
            {
                Debug.LogWarning("[DredgeFishing] create noble failed: " + e.Message);
                return null;
            }
        }

        private static void OnNobleBought(GameItem item, int day)
        {
            try
            {
                if (item == null || !DredgeMaterials.IsCrafted(item) || !DredgeMaterials.IsFreshCrafted(item)) return;
                if (!HasActiveOrder(day)) return;
                string wanted = TideRoomState.NobleOrderFish;
                if (!string.Equals(item.identifier, wanted, StringComparison.Ordinal)) return;

                DredgeMaterials.CraftedDef def = OrderCrafted();
                int bonus = OrderBonusFor(def);
                TideRoomState.MarkNobleOrderDone(day);
                Pay(bonus);
                Notify("npc.nobleOrderDone", def != null ? Loc.T("item." + def.Id + ".name") : wanted, bonus);
                Click();
                Debug.Log("[DredgeFishing] noble order done: " + wanted + " bonus=" + bonus);
            }
            catch (Exception e) { Debug.LogWarning("[DredgeFishing] noble order check failed: " + e.Message); }
        }

        // ═════════════════════════ 贫困者 / 下层居民（低价卖鱼） ═════════════════════════

        private static void TryQueuePoorSeller(int day, StoreClientManager mgr)
        {
            if (day < 3 || day % 4 != 1) return;
            if (_poorDay == day || InStack(mgr, PoorId)) return;
            StoreClient npc = CreatePoorSeller(day);
            if (npc == null) return;
            _poorDay = day;
            mgr.AddClient(npc);
            Debug.Log("[DredgeFishing] poor fish seller queued for day " + day);
        }

        private static StoreClient CreatePoorSeller(int day)
        {
            try
            {
                StoreClient c = new StoreClient();
                c.identifier = PoorId;
                c.nonShootable = true;
                c.displayName = Loc.T("npc.poor");
                string[] sprites = { NpcSprites.Poor, NpcSprites.LowerA, NpcSprites.LowerB };
                c.spriteName = sprites[UnityEngine.Random.Range(0, sprites.Length)];
                StoreClientFactionSetup.InitLowerLevelCitizen(c);

                c.clientIntent = StoreClient.ClientIntent.SELL;
                c.isRegularSellDisable = false;
                // 穷人急着出手：玩家从他们手里买鱼打 65 折（-35%），转手按原价卖给别人赚差价
                try { c.buyPriceModifier = -35; } catch { }
                try { c.SetBudget(70 + day * 5); } catch { }
                if (c.clientBuyingTagList != null) c.clientBuyingTagList.Clear();
                c.willAcceptItem = item => false;

                try
                {
                    if (c.mainDialogue != null)
                    {
                        c.mainDialogue.SetText(c.displayName, Loc.T("npc.poorLine1"));
                        Dialogue line2 = c.mainDialogue.NextDialogue();
                        line2.SetText(c.displayName, Loc.T("npc.poorLine2"));
                        Dialogue line3 = line2.NextDialogue();
                        line3.SetText(c.displayName, Loc.T("npc.poorLine3"));
                        line3.SetEndAction(() => OfferPoorFish());
                    }
                }
                catch (Exception e) { Debug.LogWarning("[DredgeFishing] poor dialogue failed: " + e.Message); }

                c.AddBasicDialog();
                c.CompleteClientCreation();
                return c;
            }
            catch (Exception e)
            {
                Debug.LogWarning("[DredgeFishing] create poor seller failed: " + e.Message);
                return null;
            }
        }

        private static readonly List<FishRecord> _poorPool = new List<FishRecord>();

        private static void EnsurePoorPool()
        {
            if (_poorPool.Count > 0) return;
            for (int i = 0; i < FishData.All.Length; i++)
            {
                FishRecord r = FishData.All[i];
                if (r == null || r.Aberration) continue;
                if (string.IsNullOrEmpty(r.Id) || !r.Id.StartsWith("dredge_", StringComparison.Ordinal)) continue;
                if (r.Value > 150L) continue; // 穷人卖的都是便宜鱼；贵的留着给收藏家 / 贵客
                _poorPool.Add(r);
            }
        }

        /// <summary>贫困者上门时摆到柜台上的 2~3 条便宜鱼（强制普通~精良品阶，不打包票有好货）。</summary>
        private static void OfferPoorFish()
        {
            try
            {
                EnsurePoorPool();
                if (_poorPool.Count == 0) return;
                int count = RNG.Roll(45) ? 3 : 2;
                for (int i = 0; i < count; i++)
                {
                    FishRecord rec = _poorPool[UnityEngine.Random.Range(0, _poorPool.Count)];
                    GameItem item = ItemSpawner.Spawn(rec.Id);
                    if (item == null) continue;
                    // 穷人钓的：普通~精良（0~2），体长/体重随机，售价按原版公式折算
                    int grade = UnityEngine.Random.Range(0, 3);
                    try { DredgeFishingMod.FinalizeFish(item, rec, 1f, false, false, false, false, false, false, grade); } catch { }
                    bool ok = false;
                    try { ok = PlayerStore.Instance.TryAddDirectSellingItemToTable(item, false); } catch { }
                    if (!ok) { try { item.Destroy(); } catch { } break; }
                }
            }
            catch (Exception e) { Debug.LogWarning("[DredgeFishing] offer poor fish failed: " + e.Message); }
        }

        // ═════════════════════════════ 农妇（正常 / 轻度 / 中度 / 重度四阶段） ═════════════════════════════

        /// <summary>0=正常 1=轻度畸变 2=中度畸变 3=重度畸变（v3.46 删除旧「疯狂」阶段）。</summary>
        public static int FarmwifeStage()
        {
            int fed = TideRoomState.FarmwifeFed;
            if (fed >= FarmwifeMutAt) return 3;
            if (fed >= FarmwifeMediumAt) return 2;
            if (fed >= FarmwifeLightAt) return 1;
            return 0;
        }

        private static string FarmwifeNameKey(int stage)
        {
            if (stage >= 3) return "npc.farmwifeMut";
            if (stage == 2) return "npc.farmwifeMedium";
            if (stage == 1) return "npc.farmwifeLight";
            return "npc.farmwife";
        }

        private static string FarmwifeSpriteKey(int stage)
        {
            if (stage >= 3) return NpcSprites.FarmwifeMut;
            if (stage == 2) return NpcSprites.FarmwifeMedium;
            if (stage == 1) return NpcSprites.FarmwifeLight;
            return NpcSprites.Farmwife;
        }

        private static void TryQueueFarmwife(int day, StoreClientManager mgr)
        {
            if (day < 4 || day % 3 != 1) return;
            if (TideRoomState.FarmwifeGone) return;   // 被治安部带走/击毙后永久退场
            if (_farmwifeDay == day || InStack(mgr, FarmwifeId)) return;
            int stage = FarmwifeStage();
            StoreClient npc = CreateFarmwife(day, stage);
            if (npc == null) return;
            _farmwifeDay = day;
            mgr.AddClient(npc);
            // v3.38.8：不再提前播到店提示，也不再弹自建选择面板；原版对话/报警/枪击直接接管。
            Debug.Log("[DredgeFishing] farmwife queued for day " + day + " stage=" + stage);
        }

        private static StoreClient CreateFarmwife(int day, int stage)
        {
            try
            {
                StoreClient c = new StoreClient();
                c.identifier = FarmwifeId;
                c.nonShootable = stage < 1;   // 一旦开始畸变就可以被枪击/报警
                c.displayName = Loc.T(FarmwifeNameKey(stage));
                c.spriteName = FarmwifeSpriteKey(stage);
                StoreClientFactionSetup.InitLowerLevelCitizen(c);

                if (c.clientBuyingTagList == null) c.clientBuyingTagList = new List<string>();
                c.clientBuyingTagList.Clear();

                if (stage >= 1)
                {
                    // v3.46：轻度/中度/重度畸变都仍然来当铺消费——只收畸变鱼，不再卖鱼。
                    // 任一畸变阶段都登记为原版通缉客户；报警或击杀后永久退场（FarmwifeGone），原形态也不再出现。
                    c.clientIntent = StoreClient.ClientIntent.BUY;
                    c.isRegularSellDisable = true;
                    int budget = stage == 1 ? 520 + day * 10 : (stage == 2 ? 700 + day * 12 : 900 + day * 14);
                    try { c.SetBudget(budget); } catch { }
                    c.clientBuyingTagList.Add(CultNpc.BuyTag);
                    c.willAcceptItem = CultNpc.IsAberrantFish;
                    c.onItemBought = (item, cost) => OnFarmwifeAte(item);

                    c.nonShootable = false;
                    c.arrestable = true;
                    c.dismissable = true;
                    c.SetWanted(FarmwifeReportReward + (stage - 1) * 80);
                    c.shotCountsAsCapture = true;
                    c.reportDegradesFaction = false;
                    c.reportImprovesFaction = true;
                    c.onCaptureAction = () =>
                    {
                        // v3.46：被治安部带走/击毙后永久退场，不再清零重来。
                        try { TideRoomState.SetFarmwifeGone(); _farmwifeDay = -1; } catch { }
                    };
                    if (stage >= 3)
                    {
                        c.customOnArrestDialogue = BuildFarmwifeArrestDialogue();
                        c.shotCaptureDialogue = () => BuildFarmwifeShotDialogue();
                        SetupFarmwifeDialogue(c, "npc.farmwifeMutLine1", "npc.farmwifeMutLine2", "npc.farmwifeMutLine3", null);
                    }
                    else
                    {
                        // 轻/中度：沿用原版通用通缉逮捕对话与击杀对话；文字用新轻度/中度台词。
                        string prefix = stage == 2 ? "npc.farmwifeMediumLine" : "npc.farmwifeLightLine";
                        SetupFarmwifeDialogue(c, prefix + "1", prefix + "2", prefix + "3", null);
                    }
                }
                else
                {
                    // 正常形态：卖自家塘里的便宜鱼（SELLNBUY），同时收畸变鱼"解馋"（每吃一条，畸变加深一步）
                    c.clientIntent = StoreClient.ClientIntent.SELLNBUY;
                    c.isRegularSellDisable = false;
                    try { c.SetBudget(260 + day * 8); } catch { }
                    c.clientBuyingTagList.Add(CultNpc.BuyTag);
                    c.willAcceptItem = CultNpc.IsAberrantFish;
                    c.onItemBought = (item, cost) => OnFarmwifeAte(item);
                    SetupFarmwifeDialogue(c, "npc.farmwifeLine1", "npc.farmwifeLine2", "npc.farmwifeLine3", () => OfferPoorFish());
                }

                c.AddBasicDialog();
                c.CompleteClientCreation();
                return c;
            }
            catch (Exception e)
            {
                Debug.LogWarning("[DredgeFishing] create farmwife failed: " + e.Message);
                return null;
            }
        }

        private static void SetupFarmwifeDialogue(StoreClient c, string l1, string l2, string l3, Action endAction)
        {
            try
            {
                if (c.mainDialogue == null) return;
                c.mainDialogue.SetText(c.displayName, Loc.T(l1));
                Dialogue line2 = c.mainDialogue.NextDialogue();
                line2.SetText(c.displayName, Loc.T(l2));
                Dialogue line3 = line2.NextDialogue();
                line3.SetText(c.displayName, Loc.T(l3));
                line3.SetEndAction(endAction ?? (() => { }));
            }
            catch (Exception e) { Debug.LogWarning("[DredgeFishing] farmwife dialogue failed: " + e.Message); }
        }

        /// <summary>农妇吃下一条畸变鱼：计数推进形态，跨过阈值时提示玩家她的变化。</summary>
        private static void OnFarmwifeAte(GameItem item)
        {
            try
            {
                if (item == null || !CultNpc.IsAberrantFish(item)) return;
                int before = TideRoomState.FarmwifeFed;
                TideRoomState.AddFarmwifeFed(1);
                int after = TideRoomState.FarmwifeFed;
                if (before < FarmwifeLightAt && after >= FarmwifeLightAt)
                    Notify("npc.farmwifeBecomeLight");
                else if (before < FarmwifeMediumAt && after >= FarmwifeMediumAt)
                    Notify("npc.farmwifeBecomeMedium");
                else if (before < FarmwifeMutAt && after >= FarmwifeMutAt)
                    Notify("npc.farmwifeBecomeMut");
                Debug.Log("[DredgeFishing] farmwife ate aberrant fish: " + before + " -> " + after);
            }
            catch (Exception e) { Debug.LogWarning("[DredgeFishing] farmwife ate hook failed: " + e.Message); }
        }

        /// <summary>变异农妇被原版治安部逮捕时的对话（结尾必须调用原版 OnArrestDialoguePlayed 走完流程）。</summary>
        private static Dialogue BuildFarmwifeArrestDialogue()
        {
            Dialogue d = new Dialogue();
            d.SetText("CLIENT", Loc.T("npc.farmwifeMutArrestClient1"));
            Dialogue sec1 = d.NextDialogue();
            sec1.SetText("SEC", Loc.T("npc.farmwifeMutArrestSec1"));
            Dialogue sec2 = sec1.NextDialogue();
            sec2.SetText("SEC", Loc.T("npc.farmwifeMutArrestSec2"));
            sec2.SetEndAction(() => { try { StoreUIManager.Instance.OnArrestDialoguePlayed(); } catch { } });
            return d;
        }

        /// <summary>变异农妇被原版霰弹枪击毙后，治安部到场认领现场时的对话。</summary>
        private static Dialogue BuildFarmwifeShotDialogue()
        {
            Dialogue d = new Dialogue();
            d.SetText("SEC", Loc.T("npc.farmwifeMutShotSec1"));
            Dialogue sec2 = d.NextDialogue();
            sec2.SetText("SEC", Loc.T("npc.farmwifeMutShotSec2"));
            return d;
        }

        // ═════════════════════════ 戴兜帽的信徒（偶尔带畸变鱼来卖） ═════════════════════════

        /// <summary>
        /// v3.45.1：每 5 天来一次（day%5==3，第 8 天首次），避开收藏家（day%5==0）与周一/周二的固定客人。
        /// 带着 1~3 条自然畸变鱼来卖：只卖不买，不登记通缉、不可枪击，玩家可以选择买下或任其留在柜台上。
        /// </summary>
        private static void TryQueueHoodedBeliever(int day, StoreClientManager mgr)
        {
            if (day < 4 || day % 5 != 3) return;
            if (_hoodedDay == day || InStack(mgr, HoodedId)) return;
            StoreClient npc = CreateHoodedBeliever(day);
            if (npc == null) return;
            _hoodedDay = day;
            mgr.AddClient(npc);
            // 与其它自定义 NPC 一致：不提前播到店提示，由原版对话流程自动播 mainDialogue。
            Debug.Log("[DredgeFishing] hooded believer queued for day " + day);
        }

        private static StoreClient CreateHoodedBeliever(int day)
        {
            try
            {
                StoreClient c = new StoreClient();
                c.identifier = HoodedId;
                c.nonShootable = true;
                c.displayName = Loc.T("npc.hooded");
                c.spriteName = NpcSprites.Hooded;
                StoreClientFactionSetup.InitLowerLevelCitizen(c);

                // 只卖不买：把带来的畸变鱼摆到柜台上，玩家按标价自行决定是否买下。
                c.clientIntent = StoreClient.ClientIntent.SELL;
                c.isRegularSellDisable = false;
                if (c.clientBuyingTagList == null) c.clientBuyingTagList = new List<string>();
                c.clientBuyingTagList.Clear();
                c.willAcceptItem = item => false;
                try { c.SetBudget(120 + day * 6); } catch { }

                try
                {
                    if (c.mainDialogue != null)
                    {
                        c.mainDialogue.SetText(c.displayName, Loc.T("npc.hoodedLine1"));
                        Dialogue line2 = c.mainDialogue.NextDialogue();
                        line2.SetText(c.displayName, Loc.T("npc.hoodedLine2"));
                        Dialogue line3 = line2.NextDialogue();
                        line3.SetText(c.displayName, Loc.T("npc.hoodedLine3"));
                        line3.SetEndAction(() => OfferHoodedFish());
                    }
                }
                catch (Exception e) { Debug.LogWarning("[DredgeFishing] hooded dialogue failed: " + e.Message); }

                c.AddBasicDialog();
                c.CompleteClientCreation();
                return c;
            }
            catch (Exception e)
            {
                Debug.LogWarning("[DredgeFishing] create hooded believer failed: " + e.Message);
                return null;
            }
        }

        private static readonly List<FishRecord> _hoodedPool = new List<FishRecord>();

        private static void EnsureHoodedPool()
        {
            if (_hoodedPool.Count > 0) return;
            for (int i = 0; i < FishData.All.Length; i++)
            {
                FishRecord r = FishData.All[i];
                if (r == null || !r.Aberration) continue;
                if (string.IsNullOrEmpty(r.Id) || !r.Id.StartsWith("dredge_", StringComparison.Ordinal)) continue;
                // 只带自然畸变鱼（钓场可钓到的 _ab_ 变种）；人工畸变（_mut_）不在其中。
                if (r.Id.IndexOf("_ab_", StringComparison.Ordinal) < 0) continue;
                _hoodedPool.Add(r);
            }
            if (_hoodedPool.Count == 0)
            {
                for (int i = 0; i < FishData.All.Length; i++)
                {
                    FishRecord r = FishData.All[i];
                    if (r == null || !r.Aberration) continue;
                    if (string.IsNullOrEmpty(r.Id) || !r.Id.StartsWith("dredge_", StringComparison.Ordinal)) continue;
                    _hoodedPool.Add(r);
                }
            }
            Debug.Log("[DredgeFishing] hooded pool size=" + _hoodedPool.Count);
        }

        /// <summary>从自然畸变鱼池里挑 1~3 条互不重复的鱼，按正常品阶（畸变固定 7）与普通标价摆上柜台。</summary>
        private static void OfferHoodedFish()
        {
            try
            {
                EnsureHoodedPool();
                if (_hoodedPool.Count == 0) return;
                int count = RNG.Roll(20) ? 3 : (RNG.Roll(60) ? 2 : 1);
                List<FishRecord> pool = new List<FishRecord>(_hoodedPool);
                for (int i = 0; i < count && pool.Count > 0; i++)
                {
                    int idx = UnityEngine.Random.Range(0, pool.Count);
                    FishRecord rec = pool[idx];
                    pool.RemoveAt(idx);
                    GameItem item = ItemSpawner.Spawn(rec.Id);
                    if (item == null) continue;
                    try { DredgeFishingMod.FinalizeFish(item, rec, 1f, false, false, false, false, false, false, 7); } catch { }
                    bool ok = false;
                    try { ok = PlayerStore.Instance.TryAddDirectSellingItemToTable(item, false); } catch { }
                    if (!ok) { try { item.Destroy(); } catch { } break; }
                }
            }
            catch (Exception e) { Debug.LogWarning("[DredgeFishing] offer hooded fish failed: " + e.Message); }
        }
    }
}