using System;
using System.Collections.Generic;
using HarmonyLib;
using UnityEngine;

namespace DredgeFishing
{
    /// <summary>
    /// v3.22.0 特殊商人「深渊标本商」：
    ///   · 入门门槛——原版王尔德网络（Wild Network）里的一个可购买节点，花信用点解锁后，手机电话簿里才会出现他的号码；
    ///   · 联系途径——在当铺的电话簿里拨打他的号码，预约「明天上门」，次日他在柜台后开张（只卖不买）；
    ///   · 货架——畸变药剂（2 瓶）、畸变萃取机（1 台）、
    ///     已受精的鳗鱼卵（2 枚）与原版罗非鱼受精卵（2 枚）。展示鱼缸已在 v3.42.0 全面移除。
    /// </summary>
    public static class DredgeMerchant
    {
        public const string NodeId = "DREDGE_SPECIMEN_MERCHANT";
        public const string ClientId = "dredge_specimen_merchant";
        public const string ClientLocId = "name_dredge_merchant";
        public const string PhoneDialogId = "DredgeSpecimenMerchant";
        public const long PhoneNumber = 74129L;

        public const int NodeCost = 600;
        public const int MaxMutagen = 2;
        public const int MaxEelRoe = 2;
        public const int MaxTilapiaRoe = 2;

        private const string TilapiaRoeId = "tilapia_roe";
        private const int ArriveDelayDays = 1;

        private static bool _nodeRegistered;
        private static bool _installed;

        // ------------------------------------------------------------------ 安装 / 反安装

        public static void Install()
        {
            if (_installed) return;
            _installed = true;
            try { EnsureRegistered(); } catch (Exception e) { Debug.LogWarning("[DredgeFishing] merchant register failed: " + e.Message); }
            try { InjectIcon(); } catch { }
        }

        public static void Unhook()
        {
            _installed = false;
            _nodeRegistered = false;
            try { PhoneClientList.DialogFuncs.Remove(PhoneDialogId); } catch { }
        }

        // 每次初始化 / 读档 / 新档后调用：保证顾客工厂在字典里、已解锁的玩家电话簿里有这个号码。
        public static void EnsureRegistered()
        {
            // In the menu the network and phone dictionaries may not exist yet.
            // Retry on new game / save load, without flagging a failed call as successful.
            try
            {
                PlayerStore store = TryGetReadyStore();
                if (store != null && NetworkUpgradeList.UnlockActions != null) RegisterNode(store);
            }
            catch (Exception e) { Debug.LogWarning("[DredgeFishing] merchant node deferred: " + e.Message); }
            try
            {
                if (PhoneClientList.DialogFuncs != null && !PhoneClientList.DialogFuncs.ContainsKey(PhoneDialogId))
                    HookPhoneDialog();
            }
            catch (Exception e) { Debug.LogWarning("[DredgeFishing] merchant phone deferred: " + e.Message); }
            try
            {
                StoreClientListDict.storeClientDict[ClientId] = () => CreateStoreClient();
                try { StoreClientListDict.ClearDisplayNameCache(); } catch { }
            }
            catch (Exception e)
            {
                Debug.LogWarning("[DredgeFishing] merchant factory register failed: " + e.Message);
            }
            EnsurePhoneRegisteredIfUnlocked();
        }

        // ------------------------------------------------------------------ 王尔德网络节点

        // PlayerStore.Instance lazily constructs a store; reading it before NewGameData is ready
        // throws in the native constructor and can initialize state while still in the menu.
        private static PlayerStore TryGetReadyStore()
        {
            NewGameData data = NewGameData.Instance;
            if (data == null || data.isInMainMenu || !PlayerStore.HasInstance) return null;
            PlayerStore store = PlayerStore.Instance;
            return store != null && store.networkUpgrade != null ? store : null;
        }

        private static void RegisterNode(PlayerStore store)
        {
            if (_nodeRegistered && NetworkUpgradeList.UnlockActions.ContainsKey(NodeId)
                && store.networkUpgrade.ContainsKey(NodeId)) return;
            ModHelper.AddNetworkUpgrade(
                DredgeFishingMod.ModId,
                NodeId,
                NodeCost,
                "DredgeSpecimenMerchant",
                () => Loc.T("merchant.node.title"),
                () => Loc.T("merchant.node.desc"),
                OnNodeUnlocked,
                null,
                DredgeFishingMod.ModId + ":abyss_peddler",
                null,
                0,
                () => Loc.T("merchant.node.subtitle"),
                () => Loc.T("merchant.node.bought"),
                false);
            _nodeRegistered = true;
            Debug.Log("[DredgeFishing] merchant network node registered: " + NodeId + " cost=" + NodeCost);
        }

        private static void OnNodeUnlocked()
        {
            try
            {
                EnsurePhoneRegisteredIfUnlocked();
                try { StoreUIManager.Instance.Notify(Loc.T("merchant.unlocked")); } catch { }
                Debug.Log("[DredgeFishing] merchant unlocked, phone=" + PhoneNumber);
            }
            catch (Exception e)
            {
                Debug.LogWarning("[DredgeFishing] merchant unlock action failed: " + e.Message);
            }
        }

        public static bool IsUnlocked()
        {
            try { return TryGetReadyStore() != null && NetworkUpgrade.IsUnlocked(NodeId); }
            catch { return false; }
        }

        // Resolve the icon when the network builds its slots as well as at startup:
        // the loaded sprite dictionary may not be ready during Install.
        [HarmonyPatch(typeof(WildNetworkUI), "BuildSlot")]
        internal static class MerchantSlotPatch
        {
            private static void Prefix(string __1)
            {
                if (__1 == NodeId) InjectIcon();
            }

            private static void Postfix(RectTransform __0, string __1)
            {
                if (__1 != NodeId || __0 == null || __0.childCount == 0) return;
                var slot = __0.GetChild(__0.childCount - 1);
                if (slot.name != "slot_" + NodeId) return;
                var icon = slot.Find("icon")?.GetComponent<UnityEngine.UI.Image>();
                var sprite = DredgeFishingMod.LoadUiSprite("abyss_peddler.png");
                if (icon != null && sprite != null) icon.sprite = sprite;
                var tip = slot.GetComponent<CustomUITooltipTrigger>() ?? slot.gameObject.AddComponent<CustomUITooltipTrigger>();
                tip.tooltipText = Loc.T("merchant.name") + "\n" + Loc.T("merchant.node.desc");
            }
        }

        private static void InjectIcon()
        {
            try
            {
                LoadedMod loaded = ModLoader.Mods.Find(m => m.Manifest != null && m.Manifest.ID == DredgeFishingMod.ModId);
                if (loaded == null || loaded.Sprites == null) return;
                Sprite old;
                if (loaded.Sprites.TryGetValue("abyss_peddler", out old) && old != null) return;

                var sprite = DredgeFishingMod.LoadUiSprite("abyss_peddler.png");
                if (sprite == null) return;
                sprite.texture.filterMode = FilterMode.Point;
                loaded.Sprites["abyss_peddler"] = sprite;
            }
            catch (Exception e)
            {
                Debug.LogWarning("[DredgeFishing] merchant icon inject failed: " + e.Message);
            }
        }

        // ------------------------------------------------------------------ 电话簿

        private static StorePhoneClient CreatePhoneClient()
        {
            return new StorePhoneClient
            {
                displayName = Loc.T("merchant.name"),
                locID = ClientLocId,
                dialogFuncId = PhoneDialogId,
                cooldownDuration = 1,
                currentCooldown = 0,
                dialedBefore = true,
                phoneState = StorePhoneClient.PhoneState.Regular
            };
        }

        public static void EnsurePhoneRegisteredIfUnlocked()
        {
            try
            {
                PlayerStore store = TryGetReadyStore();
                if (store == null || store.PhoneClientDict == null) return;
                if (!IsUnlocked()) return;
                if (!store.PhoneClientDict.TryGetValue(PhoneNumber, out StorePhoneClient pc) || pc == null)
                {
                    store.PhoneClientDict[PhoneNumber] = CreatePhoneClient();
                    Debug.Log("[DredgeFishing] merchant phone client added: " + PhoneNumber);
                }
                else
                {
                    if (string.IsNullOrEmpty(pc.dialogFuncId)) pc.dialogFuncId = PhoneDialogId;
                }
            }
            catch (Exception e)
            {
                Debug.LogWarning("[DredgeFishing] merchant phone register failed: " + e);
            }
        }

        private static void HookPhoneDialog()
        {
            PhoneClientList.DialogFuncs[PhoneDialogId] = client =>
            {
                try { return BuildPhoneDialog(client); }
                catch (Exception e)
                {
                    Debug.LogWarning("[DredgeFishing] merchant phone dialog failed: " + e.Message);
                    return PhoneDialogList.GenericCooldown(Loc.T("merchant.name"));
                }
            };
        }

        private static bool IsQueued()
        {
            try
            {
                PlayerStore ps = PlayerStore.Instance;
                if (ps == null || ps.futurStoreClientIdQueue == null) return false;
                return ps.futurStoreClientIdQueue.Contains(ClientId);
            }
            catch { return false; }
        }

        private static bool CanOrder()
        {
            return !IsQueued();
        }

        private static void EndPhone()
        {
            try { PhoneUIManager.Instance.OnPhoneDialogEnd(); } catch { }
        }

        private static Dialogue BuildPhoneDialog(StorePhoneClient client)
        {
            string me = Loc.T("merchant.name");
            // 已下单、商人正在路上：原版同款冷却对白。
            if (client != null && client.phoneState == StorePhoneClient.PhoneState.Cooldown)
                return PhoneDialogList.GenericCooldown(me);

            Dialogue d = new Dialogue();
            d.SetText(me, Loc.T("merchant.phone.line1"));
            Dialogue d2 = d.NextDialogue();
            d2.SetText(me, Loc.T("merchant.phone.line2"));
            Dialogue d3 = d2.NextDialogue();
            d3.SetText(me, Loc.T("merchant.phone.line3"));

            Dialogue yes = new Dialogue();
            yes.SetText("PLAYER", Loc.T("merchant.phone.orderYes"));
            Dialogue no = new Dialogue();
            no.SetText("PLAYER", Loc.T("merchant.phone.orderNo"));

            d3.AddChoice(DirectoryMaster.Item("$"), "", "", yes, () =>
            {
                try
                {
                    if (CanOrder())
                    {
                        PlayerStore.Instance.QueueFuturClient(ClientId, ArriveDelayDays);
                        try { if (client != null) client.UseService(); } catch { }
                        yes.NextDialogue().SetText(me, Loc.T("merchant.phone.ordered"))
                            .SetEndAction(EndPhone);
                        Debug.Log("[DredgeFishing] merchant ordered for next day");
                    }
                    else
                    {
                        yes.NextDialogue().SetText(me, Loc.T("merchant.phone.already"))
                            .SetEndAction(EndPhone);
                    }
                }
                catch (Exception e)
                {
                    Debug.LogWarning("[DredgeFishing] merchant order failed: " + e.Message);
                }
            }, CanOrder);
            d3.AddChoice(DirectoryMaster.Item("$"), "", "", no, () =>
            {
                try
                {
                    no.NextDialogue().SetText(me, Loc.T("merchant.phone.goodbye"))
                        .SetEndAction(EndPhone);
                }
                catch (Exception e)
                {
                    Debug.LogWarning("[DredgeFishing] merchant decline failed: " + e.Message);
                }
            });
            return d;
        }

        // ------------------------------------------------------------------ 上门店铺

        private static StoreClient CreateStoreClient()
        {
            try
            {
                StoreClient c = StoreClientListSpec.CreateRetiredAquafarmer();
                if (c == null) return null;

                c.identifier = ClientId;
                c.displayName = Loc.T("merchant.name");
                c.clientIntent = StoreClient.ClientIntent.SELL;
                c.isRegularSellDisable = false;
                if (c.clientBuyingTagList != null) c.clientBuyingTagList.Clear();

                if (c.mainDialogue != null)
                {
                    c.mainDialogue.SetText(c.displayName, Loc.T("merchant.line1"));
                    c.mainDialogue.SetEndAction(() =>
                    {
                        try { StockGoods(); }
                        catch (Exception e) { Debug.LogWarning("[DredgeFishing] merchant stock failed: " + e.Message); }
                    });
                }

                Debug.Log("[DredgeFishing] specimen merchant store client created: " + c.displayName);
                return c;
            }
            catch (Exception e)
            {
                Debug.LogWarning("[DredgeFishing] create specimen merchant failed: " + e.Message);
                return null;
            }
        }

        private static int CountFront(GameGridInventory front, string id)
        {
            if (front == null || front.childItems == null) return 0;
            int n = 0;
            foreach (GameItem it in front.childItems)
                if (it != null && it.identifier == id) n++;
            return n;
        }

        private static bool OfferToCounter(GameItem item, string displayName)
        {
            if (item == null) return false;
            bool ok = false;
            try { ok = PlayerStore.Instance.TryAddDirectSellingItemToTable(item, false); }
            catch (Exception e) { Debug.LogWarning("[DredgeFishing] merchant offer failed: " + e.Message); }
            if (!ok)
            {
                Debug.LogWarning("[DredgeFishing] merchant counter full or offer rejected: " + item.identifier);
                try { item.Destroy(); } catch { }
                return false;
            }
            try { StoreUIManager.Instance.Notify(Loc.T("merchant.offer", displayName)); } catch { }
            return true;
        }

        private static bool OfferId(string id, string displayName)
        {
            GameItem it = ItemSpawner.Spawn(id);
            if (it == null)
            {
                Debug.LogWarning("[DredgeFishing] merchant Spawn returned null for " + id);
                return false;
            }
            return OfferToCounter(it, displayName);
        }

        private static void StockGoods()
        {
            GameGridInventory front = EmporiumEntry.Instance != null ? EmporiumEntry.Instance.frontInvinvElement : null;
            if (front == null) return;

            bool stocked = false;
            int before = front.childItems != null ? front.childItems.Count : 0;

            // v3.47.0：三台畸变素材加工机器排在最前上架（每次上门各 1 台，未售出下次补足、不叠加）。
            string[] machineIds = { DredgeMaterials.ArmoryMachineId, DredgeMaterials.CurioMachineId, DredgeMaterials.BoxPressMachineId };
            for (int m = 0; m < machineIds.Length; m++)
            {
                string mid = machineIds[m];
                int machineNeed = 1 - CountFront(front, mid);
                for (int k = 0; k < machineNeed; k++)
                    stocked |= OfferId(mid, Loc.T("item." + mid + ".name"));
            }

            // 畸变药剂：固定最多 2 瓶。
            int mutNeed = MaxMutagen - CountFront(front, DredgeMutagen.MutagenId);
            for (int k = 0; k < mutNeed; k++) stocked |= OfferId(DredgeMutagen.MutagenId, Loc.T("item.dredge_mutagen.name"));

            // 畸变萃取机：1 台。
            int exNeed = 1 - CountFront(front, DredgeMutagen.ExtractorId);
            for (int k = 0; k < exNeed; k++) stocked |= OfferId(DredgeMutagen.ExtractorId, Loc.T("item.dredge_mutagen_extractor.name"));

            // 鳗鱼受精卵：2 枚。
            int eelNeed = MaxEelRoe - CountFront(front, DredgeMutagen.EelRoeId);
            for (int k = 0; k < eelNeed; k++) stocked |= OfferId(DredgeMutagen.EelRoeId, Loc.T("item.dredge_eel_roe.fert.name"));

            // 原版罗非鱼受精卵：2 枚。
            int tilNeed = MaxTilapiaRoe - CountFront(front, TilapiaRoeId);
            for (int k = 0; k < tilNeed; k++)
            {
                try
                {
                    FishSpecies sp = null;
                    if (!FishSpecies.All.TryGetValue("FISH_TILAPIA", out sp) || sp == null) break;
                    GameItem roe = AquacultureItems.SpawnFertilizedRoe(sp);
                    if (roe == null) break;
                    stocked |= OfferToCounter(roe, Loc.T("merchant.roeName"));
                }
                catch (Exception e)
                {
                    Debug.LogWarning("[DredgeFishing] merchant tilapia roe offer failed: " + e.Message);
                    break;
                }
            }

            if (stocked) GuideGift.OnStocked();
            Debug.Log("[DredgeFishing] specimen merchant stocked: front " + before + " -> " +
                      (front.childItems != null ? front.childItems.Count : 0));
        }
    }

    // 电话簿 / 来电界面显示特殊商人的本地化名字（避开 LocHelper 查原版 ClientName 表报错）。
    [HarmonyPatch(typeof(LocHelper), nameof(LocHelper.GetLocalizedClientName))]
    internal static class DredgeMerchantClientNamePatch
    {
        private static bool Prefix(string key, ref string __result)
        {
            if (key != DredgeMerchant.ClientLocId) return true;
            __result = Loc.T("merchant.name");
            return false;
        }
    }
}