using System;
using System.Collections.Generic;
using HarmonyLib;
using UnityEngine;

namespace DredgeFishing
{
    /// <summary>
    /// v3.35.0 邪教分子 / 怪人 NPC：
    ///  - 隔几天上门一次（理智低于 40 时来得更勤），只收购畸变鱼（野生 _ab_N 与人工畸变体 _mut_N）。
    ///  - 对话只言片语透露世界观（海面下的东西、黑暗里的眼睛）。
    ///  - v3.38.8：不再自建报警/开枪面板和自建赏金。邪教徒登记为原版通缉客户（StoreClient.SetWanted + shotCountsAsCapture），
    ///    玩家使用原版治安部报警按钮或原版霰弹枪处理，赏金/结算单/声望全部走原版 GrantWantedCaptureReward 流程。
    /// </summary>
    public static class CultNpc
    {
        public const string ClientId = "dredge_cultist";
        public const string BuyTag = "DREDGE_ABERRANT_BUY_TAG";
        public const int ReportReward = 350;
        // v3.46：累计收购畸变鱼达到阈值后依次进入 轻度 / 中度 / 重度 畸变（每次来客按当前阶段换立绘、名字和赏金）。
        public const int MutateLightAt = 8;
        public const int MutateMediumAt = 14;
        public const int MutateAt = 20;
        public const int LightReportBonus = 60;
        public const int MediumReportBonus = 130;
        public const int MutatedReportBonus = 200;

        /// <summary>按累计收购数算畸变阶段：0=正常 1=轻度 2=中度 3=重度。</summary>
        public static int StageOf(int count)
        {
            if (count >= MutateAt) return 3;
            if (count >= MutateMediumAt) return 2;
            if (count >= MutateLightAt) return 1;
            return 0;
        }

        public static int StageNow { get { return StageOf(TideRoomState.CultBought); } }

        /// <summary>当前是否已进入任一畸变阶段（累计收购畸变鱼 ≥ MutateLightAt）。</summary>
        public static bool IsMutatedNow { get { return StageNow > 0; } }

        private static int _lastDay = -1;

        public static void Init()
        {
            try
            {
                ModHook.OnGenerateCustomerNormal -= OnCustomerGenerated;
                ModHook.OnGenerateCustomerNormal += OnCustomerGenerated;
                NpcSprites.RegisterAll();
                // v3.35.0：把「畸变鱼货」兴趣标签登记进原版标签表，议价界面「兴趣」一栏才会显示它
                try { if (!TypeHelper.ALL_TYPES_LIST.Contains(BuyTag)) TypeHelper.ALL_TYPES_LIST.Add(BuyTag); } catch { }
            }
            catch (Exception e) { Debug.LogWarning("[DredgeFishing] cult npc hook failed: " + e.Message); }
        }

        /// <summary>只有畸变鱼（mod 的鱼：DREDGE_FISH_TAG / dredge_ 前缀；含人工畸变 _mut_N）才收。</summary>
        public static bool IsAberrantFish(GameItem item)
        {
            if (item == null) return false;
            try
            {
                string id = item.identifier ?? "";
                if (!FunctionalFish.IsAberrantId(id)) return false;
                return id.StartsWith("dredge_", StringComparison.Ordinal) || item.IsTag("DREDGE_FISH_TAG") || item.IsTag("FISH_ITEM_TAG");
            }
            catch { return false; }
        }

        private static void OnCustomerGenerated(StoreClientManager mgr)
        {
            try
            {
                if (mgr == null || mgr.clientStack == null) return;
                if (TideRoomState.CultGone) return;   // v3.46：被治安部带走/击毙后永久退场
                int day = StoreStation.Instance != null ? StoreStation.Instance.dayCounter : 0;
                if (day < 3) return;
                int sanity = SanitySystem.Value;
                bool want = (day % 3 == 0) || (sanity < SanitySystem.T_Distort && (day % 2 == 0));
                if (!want) return;
                if (_lastDay == day) return;
                foreach (StoreClient c in mgr.clientStack)
                    if (c != null && c.identifier == ClientId) return;

                StoreClient npc = CreateCultist(day, sanity);
                if (npc == null) return;
                _lastDay = day;
                mgr.AddClient(npc);
                // v3.38.8：不再提前弹自建面板/到店提示；等 NPC 走到柜台，由原版 OnNextClientArrived 自动播放 mainDialogue 对话。
                Debug.Log("[DredgeFishing] cultist queued for day " + day + " sanity=" + sanity);
            }
            catch (Exception e)
            {
                Debug.LogWarning("[DredgeFishing] cult npc queue failed: " + e.Message);
            }
        }

        private static StoreClient CreateCultist(int day, int sanity)
        {
            try
            {
                // v3.38.8：从全新 StoreClient 构建，像原版客户一样统一走 AddBasicDialog + CompleteClientCreation。
                StoreClient c = new StoreClient();
                c.identifier = ClientId;
                int stage = StageNow;
                string nameKey = stage >= 3 ? "npc.cultistMut" : (stage == 2 ? "npc.cultistMedium" : (stage == 1 ? "npc.cultistLight" : "npc.cultist"));
                string spriteKey = stage >= 3 ? NpcSprites.CultistMut : (stage == 2 ? NpcSprites.CultistMedium : (stage == 1 ? NpcSprites.CultistLight : NpcSprites.Cultist));
                c.displayName = Loc.T(nameKey);
                c.spriteName = spriteKey;
                StoreClientFactionSetup.InitLowerLevelCitizen(c);

                c.clientIntent = StoreClient.ClientIntent.BUY;
                c.isRegularSellDisable = true;

                // 原版通缉客户：报警按钮、治安部到场、通缉结算单、抓获取赏、治安声望全部使用游戏自带流程。
                // v3.46：轻/中/重畸变都可被举报或击杀；被抓/被杀后永久退场（CultGone），原形态也不再回来。
                int bonus = stage >= 3 ? MutatedReportBonus : (stage == 2 ? MediumReportBonus : (stage == 1 ? LightReportBonus : 0));
                c.nonShootable = false;
                c.arrestable = true;
                c.dismissable = true;
                c.SetWanted(ReportReward + bonus);
                c.shotCountsAsCapture = true;
                c.reportDegradesFaction = false;
                c.reportImprovesFaction = true;
                c.onCaptureAction = () =>
                {
                    try { TideRoomState.SetCultGone(); } catch { }
                };
                c.customOnArrestDialogue = BuildArrestDialogue(stage >= 3);
                c.shotCaptureDialogue = () => BuildShotDialogue(stage >= 3);

                try
                {
                    // v3.47.0：1200 + day×25 + 低理智 300 + 已畸变 600（素材本身不推进畸变计数）
                    int budget = 1200 + day * 25 + (sanity < SanitySystem.T_Distort ? 300 : 0) + (stage >= 1 ? 600 : 0);
                    c.SetBudget(budget);
                }
                catch { try { c.SetBudget(1200); } catch { } }

                if (c.clientBuyingTagList == null) c.clientBuyingTagList = new List<string>();
                c.clientBuyingTagList.Clear();
                c.clientBuyingTagList.Add(BuyTag);
                c.clientBuyingTagList.Add(DredgeMaterials.MaterialTag);
                // 收畸变鱼（原价）+ 48 种畸变素材（+10% 由 DredgeMaterialPricePatch 按标签乘算）。
                // 素材是中级违禁品，显式在 CompleteClientCreation 前允许接收。
                c.AcceptingContrabandOverride = true;
                c.willAcceptItem = item => IsAberrantFish(item) || DredgeMaterials.IsMaterial(item);

                // v3.46：每卖给邪教分子一条畸变鱼，累计计数 +1；跨过阈值后他下次来就换成更畸形的外观。
                c.onItemBought = (item, cost) => OnCultistBought(item);

                try
                {
                    if (c.mainDialogue != null)
                    {
                        string dn = c.displayName;
                        // v3.46：正常/轻度/中度/重度各自一套独立台词，不再复用同一段。
                        string linePrefix = stage >= 3 ? "npc.cultistMutLine"
                            : (stage == 2 ? "npc.cultistMediumLine"
                            : (stage == 1 ? "npc.cultistLightLine" : "npc.cultistLine"));
                        c.mainDialogue.SetText(dn, Loc.T(linePrefix + "1"));
                        Dialogue line2 = c.mainDialogue.NextDialogue();
                        line2.SetText(dn, Loc.T(linePrefix + "2"));
                        Dialogue line3 = line2.NextDialogue();
                        line3.SetText(dn, Loc.T(linePrefix + "3"));
                    }
                }
                catch (Exception e) { Debug.LogWarning("[DredgeFishing] cultist dialogue failed: " + e.Message); }

                c.AddBasicDialog();
                c.CompleteClientCreation();
                c.noAcceptingContraband = false;
                c.AcceptingContrabandOverride = true;
                return c;
            }
            catch (Exception e)
            {
                Debug.LogWarning("[DredgeFishing] create cultist failed: " + e.Message);
                return null;
            }
        }

        private static Dialogue BuildArrestDialogue(bool mutated)
        {
            Dialogue d = new Dialogue();
            d.SetText("CLIENT", Loc.T(mutated ? "npc.cultistMutArrestClient1" : "npc.cultistArrestClient1"));
            Dialogue sec1 = d.NextDialogue();
            sec1.SetText("SEC", Loc.T(mutated ? "npc.cultistMutArrestSec1" : "npc.cultistArrestSec1"));
            Dialogue sec2 = sec1.NextDialogue();
            sec2.SetText("SEC", Loc.T(mutated ? "npc.cultistMutArrestSec2" : "npc.cultistArrestSec2"));
            sec2.SetEndAction(() => { try { StoreUIManager.Instance.OnArrestDialoguePlayed(); } catch { } });
            return d;
        }

        private static Dialogue BuildShotDialogue(bool mutated)
        {
            Dialogue d = new Dialogue();
            d.SetText("SEC", Loc.T(mutated ? "npc.cultistMutShotSec1" : "npc.cultistShotSec1"));
            Dialogue sec2 = d.NextDialogue();
            sec2.SetText("SEC", Loc.T(mutated ? "npc.cultistMutShotSec2" : "npc.cultistShotSec2"));
            return d;
        }

        private static void OnCultistBought(GameItem item)
        {
            try
            {
                if (item == null || !IsAberrantFish(item)) return;
                int before = TideRoomState.CultBought;
                TideRoomState.AddCultBought(1);
                int after = TideRoomState.CultBought;
                int beforeStage = StageOf(before);
                int afterStage = StageOf(after);
                if (beforeStage < 1 && afterStage >= 1)
                {
                    try { StoreUIManager.Instance.Notify(Loc.T("npc.cultistBecomeLight")); } catch { }
                }
                else if (beforeStage < 2 && afterStage >= 2)
                {
                    try { StoreUIManager.Instance.Notify(Loc.T("npc.cultistBecomeMedium")); } catch { }
                }
                else if (beforeStage < 3 && afterStage >= 3)
                {
                    try { StoreUIManager.Instance.Notify(Loc.T("npc.cultistMutating")); } catch { }
                }
                Debug.Log("[DredgeFishing] cultist bought aberrant fish: " + before + " -> " + after);
            }
            catch (Exception e) { Debug.LogWarning("[DredgeFishing] cult bought hook failed: " + e.Message); }
        }
    }

    /// <summary>议价界面「兴趣」标签：把我们的畸变鱼收购标签显示成「畸变鱼货」。</summary>
    [HarmonyPatch(typeof(TypeHelper), nameof(TypeHelper.GetTypeDisplayName))]
    internal static class CultBuyTagDisplayPatch
    {
        private static bool Prefix(string typeConst, ref string __result)
        {
            if (typeConst != CultNpc.BuyTag) return true;
            __result = Loc.T("npc.cultistTag");
            return false;
        }
    }
}