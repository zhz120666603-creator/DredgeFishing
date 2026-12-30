using System;
using System.Collections.Generic;
using System.Reflection;
using System.Text;
using HarmonyLib;
using UnityEngine;

namespace DredgeFishing
{
    /// <summary>
    /// v3.44.0 读档 / 场景加载兼容保护：
    /// 1) SpriteDict.ProcessEntriesToDict 空条目容错（任意一条空项不再中断整个精灵字典初始化，避免原版 NPC 立绘全灭、门铃叫客 KeyNotFoundException）。
    /// 2) SaveManager.DecodeNodes 存档节点清洗：剔除已不存在/工厂为空的物品节点、补齐缺失的字段与形状、清理悬空子引用后再交给原本的解码流程；
    ///    若原流程仍被其它模组挂在 DecodeNodes 上的补丁炸掉，则由 Finalizer 用原版 DecodeNodesInternal 兜底重试，保住整箱物品。
    /// 3) SpriteHelper.UpdateWaterContainerSprite 保护：异常时记录一次并跳过，不让文档/普通物品被跳过后续加载步骤或刷屏。
    /// </summary>
    internal static class GameLoadRescue
    {
        private static readonly HashSet<string> _loggedWaterFailures = new HashSet<string>(StringComparer.Ordinal);
        private static bool _loggedPatchList;

        // ---------------- SpriteDict.ProcessEntriesToDict ----------------
        [HarmonyPatch(typeof(SpriteDict), "ProcessEntriesToDict")]
        internal static class SpriteDictProcessEntriesSafePatch
        {
            // Leave registration and duplicate resolution to the game and other mods.
            // Repair only the argument passed to this call; never mutate another mod's list.
            private static void Prefix(SpriteDict __instance, ref List<SpriteDict.SpriteEntry> __0)
            {
                if (__instance != null && __instance.spriteDictionary == null)
                    __instance.spriteDictionary = new Dictionary<string, Sprite>();
                if (__0 == null) __0 = new List<SpriteDict.SpriteEntry>();
                else if (__0.Contains(null)) __0 = __0.FindAll(entry => entry != null);
            }
        }

        // ---------------- SaveManager.DecodeNodes ----------------
        [HarmonyPatch(typeof (SaveManager), nameof(SaveManager.DecodeNodes))]
        internal static class SaveManagerDecodeRescuePatch
        {
            private static readonly MethodInfo DecodeInternalMethod =
                AccessTools.Method(typeof(SaveManager), "DecodeNodesInternal", new[] { typeof(List<SaveItemNode>) });
            private static readonly PropertyInfo IsDecodingProperty =
                AccessTools.Property(typeof(SaveManager), nameof(SaveManager.IsDecoding));

            [HarmonyPriority(900)]
            private static bool Prefix(List<SaveItemNode> __0, out List<SaveItemNode> __state)
            {
                __state = null;
                try
                {
                    if (__0 == null)
                    {
                        Debug.LogWarning("[DredgeFishing] DecodeNodes got null node list.");
                        return true;
                    }

                    string summary;
                    List<SaveItemNode> clean = SanitizeNodes(__0, out summary);
                    if (summary.Length > 0)
                        Debug.LogWarning("[DredgeFishing] DecodeNodes sanitized: " + summary);

                    if (!ReferenceEquals(clean, __0))
                    {
                        __0.Clear();
                        __0.AddRange(clean);
                    }
                    __state = __0;
                    return true;
                }
                catch (Exception e)
                {
                    Debug.LogWarning("[DredgeFishing] DecodeNodes sanitize failed (continuing original): " + e);
                    __state = __0;
                    return true;
                }
            }

            private static Exception Finalizer(List<SaveItemNode> __state, ref GameItem __result, Exception __exception)
            {
                if (__exception == null) return null;
                Debug.LogError("[DredgeFishing] DecodeNodes original path failed: " + __exception);
                LogDecodePatchesOnce();

                if (__state == null || __state.Count == 0)
                    return __exception;

                try
                {
                    if (DecodeInternalMethod == null)
                    {
                        Debug.LogWarning("[DredgeFishing] DecodeNodesInternal not found; cannot rescue decode.");
                        return __exception;
                    }
                    bool oldDecoding = SaveManager.IsDecoding;
                    try
                    {
                        if (IsDecodingProperty != null && IsDecodingProperty.CanWrite)
                            IsDecodingProperty.SetValue(null, true, null);
                        __result = (GameItem)DecodeInternalMethod.Invoke(null, new object[] { __state });
                    }
                    finally
                    {
                        if (IsDecodingProperty != null && IsDecodingProperty.CanWrite)
                            IsDecodingProperty.SetValue(null, oldDecoding, null);
                    }
                    Debug.LogWarning("[DredgeFishing] DecodeNodes rescued via native DecodeNodesInternal; saved items preserved.");
                    return null; // 吞掉异常，保住已解码出来的整箱物品
                }
                catch (TargetInvocationException tie)
                {
                    Debug.LogError("[DredgeFishing] DecodeNodes rescue decode failed: " + (tie.InnerException ?? tie));
                    return __exception;
                }
                catch (Exception e)
                {
                    Debug.LogError("[DredgeFishing] DecodeNodes rescue failed: " + e);
                    return __exception;
                }
            }

            private static void LogDecodePatchesOnce()
            {
                if (_loggedPatchList) return;
                _loggedPatchList = true;
                try
                {
                    MethodBase method = AccessTools.Method(typeof(SaveManager), nameof(SaveManager.DecodeNodes));
                    Patches info = Harmony.GetPatchInfo(method);
                    if (info == null) return;
                    StringBuilder sb = new StringBuilder("[DredgeFishing] DecodeNodes patches:");
                    foreach (Patch p in info.Prefixes) sb.Append(" [Prefix ").Append(p.owner).Append("]");
                    foreach (Patch p in info.Postfixes) sb.Append(" [Postfix ").Append(p.owner).Append("]");
                    foreach (Patch p in info.Finalizers) sb.Append(" [Finalizer ").Append(p.owner).Append("]");
                    Debug.LogWarning(sb.ToString());
                }
                catch (Exception e) { Debug.LogWarning("[DredgeFishing] list DecodeNodes patches failed: " + e.Message); }
            }

            private static List<SaveItemNode> SanitizeNodes(List<SaveItemNode> input, out string summary)
            {
                StringBuilder sb = new StringBuilder();
                List<SaveItemNode> list = new List<SaveItemNode>(input.Count);
                HashSet<long> seenUuids = new HashSet<long>();
                HashSet<long> removedUuids = new HashSet<long>();
                int nullNodes = 0, missingId = 0, dupUuid = 0, fixedState = 0, fixedShape = 0, fixedLists = 0, fixedRefs = 0;
                long nextUuid = 1;
                for (int i = 0; i < input.Count; i++)
                {
                    long u;
                    if (input[i] != null && input[i].uuid >= nextUuid) nextUuid = input[i].uuid + 1;
                }

                for (int i = 0; i < input.Count; i++)
                {
                    SaveItemNode node = input[i];
                    if (node == null) { nullNodes++; continue; }

                    bool isCharacter = node.itemType == typeof(GameCharacterItem).FullName;
                    bool exists = false;
                    try
                    {
                        exists = isCharacter
                            ? DirectoryMaster.Has<GameCharacterItem>(node.identifier)
                            : DirectoryMaster.Has<GameItem>(node.identifier);
                    }
                    catch { exists = false; }

                    if (!exists || string.IsNullOrEmpty(node.identifier))
                    {
                        missingId++;
                        removedUuids.Add(node.uuid);
                        if (sb.Length < 900) sb.Append(" missing[").Append(node.identifier ?? "null").Append("]");
                        continue;
                    }

                    // 注意：原版 SaveManager.EncodeNodes 从 currentUUID = 0 开始编号，
                    // 每个存档里第一个节点（通常是根节点）的 uuid 合法地就是 0，绝不能当成非法值改写，
                    // 否则它所有 childItems 引用都会被当成悬空引用清掉，整棵物品树会在读档后消失。
                    if (seenUuids.Contains(node.uuid))
                    {
                        long old = node.uuid;
                        node.uuid = nextUuid++;
                        dupUuid++;
                        if (sb.Length < 900) sb.Append(" dupUuid[").Append(node.identifier).Append(":").Append(old).Append("->").Append(node.uuid).Append("]");
                    }
                    seenUuids.Add(node.uuid);

                    if (node.itemState == null || node.itemState.dict == null)
                    {
                        node.itemState = new TagSystem();
                        fixedState++;
                    }
                    else
                    {
                        List<string> badKeys = null;
                        foreach (KeyValuePair<string, TagState> kv in node.itemState.dict)
                        {
                            if (kv.Key == null || kv.Value == null)
                            {
                                if (badKeys == null) badKeys = new List<string>();
                                badKeys.Add(kv.Key);
                            }
                        }
                        if (badKeys != null)
                        {
                            for (int b = 0; b < badKeys.Count; b++)
                            {
                                try { node.itemState.dict.Remove(badKeys[b]); } catch { }
                            }
                            fixedState++;
                        }
                    }

                    if (node.itemShape == null)
                    {
                        node.itemShape = new GridShapeBuilder(1, 1).SetDataFill(1, 1, 1);
                        fixedShape++;
                    }
                    if (node.itemModifiedShape == null)
                    {
                        node.itemModifiedShape = node.itemShape;
                        fixedShape++;
                    }
                    if (node.itemTypes == null) { node.itemTypes = new List<string>(); fixedLists++; }
                    if (node.childItems == null) { node.childItems = new List<long>(); fixedLists++; }
                    if (node.childItemInventoryNode == null) { node.childItemInventoryNode = new List<int>(); fixedLists++; }
                    list.Add(node);
                }

                // 清理悬空子引用 + zip 长度对齐
                for (int i = 0; i < list.Count; i++)
                {
                    SaveItemNode node = list[i];
                    int count = Math.Min(node.childItems.Count, node.childItemInventoryNode.Count);
                    if (node.childItems.Count != node.childItemInventoryNode.Count) { fixedRefs++; }
                    List<long> kids = new List<long>(count);
                    List<int> invs = new List<int>(count);
                    for (int j = 0; j < count; j++)
                    {
                        long kid = node.childItems[j];
                        if (kid == node.uuid || removedUuids.Contains(kid) || !seenUuids.Contains(kid))
                        {
                            fixedRefs++;
                            continue;
                        }
                        kids.Add(kid);
                        invs.Add(node.childItemInventoryNode[j]);
                    }
                    node.childItems = kids;
                    node.childItemInventoryNode = invs;
                }

                if (nullNodes + missingId + dupUuid + fixedState + fixedShape + fixedLists + fixedRefs == 0)
                {
                    summary = "";
                    return input;
                }
                if (nullNodes + missingId + dupUuid + fixedState + fixedShape + fixedLists + fixedRefs > 0)
                {
                    sb.Insert(0, "removedNull=" + nullNodes + " missingId=" + missingId + " dupUuid=" + dupUuid +
                                 " fixedState=" + fixedState + " fixedShape=" + fixedShape + " fixedLists=" + fixedLists + " fixedRefs=" + fixedRefs + ";");
                }
                if (sb.Length > 1200) sb.Length = 1200;
                summary = sb.ToString();
                return list;
            }
        }

        // ---------------- 诊断：其它模组挂在关键方法上的补丁 --------
        internal static void LogPatchOwnersOnce(string key, MethodBase method)
        {
            try
            {
                Patches info = Harmony.GetPatchInfo(method);
                if (info == null) { Debug.LogWarning("[DredgeFishing] diag " + key + ": no harmony patches"); return; }
                StringBuilder sb = new StringBuilder("[DredgeFishing] diag " + key + " patches:");
                foreach (Patch p in info.Prefixes) sb.Append(" [Pre ").Append(p.owner).Append(".").Append(p.PatchMethod.Name).Append("]");
                foreach (Patch p in info.Postfixes) sb.Append(" [Post ").Append(p.owner).Append(".").Append(p.PatchMethod.Name).Append("]");
                foreach (Patch p in info.Finalizers) sb.Append(" [Fin ").Append(p.owner).Append(".").Append(p.PatchMethod.Name).Append("]");
                Debug.LogWarning(sb.ToString());
            }
            catch (Exception e) { Debug.LogWarning("[DredgeFishing] diag " + key + " list failed: " + e.Message); }
        }

        [HarmonyPatch(typeof(SlotMarker), nameof(SlotMarker.TryAcceptOnce))]
        internal static class SlotMarkerTryAcceptDiagPatch
        {
            private static bool _logged;

            private static void Finalizer(SlotMarker __instance, int __0, Exception __exception)
            {
                if (__exception == null || _logged) return;
                _logged = true;
                GameItem it = __instance != null ? __instance.item : null;
                Debug.LogError("[DredgeFishing] diag TryAcceptOnce failed: item=" + (it != null ? it.identifier : "null") +
                    " unitCount=" + (it != null ? it.unitCount.ToString() : "-") +
                    " parent=" + (it != null && it.parentInventory != null ? it.parentInventory.identifier : "null") +
                    " modifiedShape=" + (it != null && it.modifiedShape != null ? "ok" : "NULL") +
                    " targetItem=" + (__instance != null && __instance.targetItem != null ? __instance.targetItem.identifier : "null") +
                    " inv=" + (__instance != null && __instance.inventory != null ? __instance.inventory.identifier : "null") +
                    " amount=" + __0 + " err=" + __exception);
                LogPatchOwnersOnce("TryAcceptOnce", AccessTools.Method(typeof(SlotMarker), nameof(SlotMarker.TryAcceptOnce)));
            }
        }

        [HarmonyPatch(typeof(GameGridInventory), nameof(GameGridInventory.UncheckedAccept))]
        internal static class UncheckedAcceptDiagPatch
        {
            private static bool _logged;

            private static void Finalizer(GameGridInventory __instance, GameItem __0, Exception __exception)
            {
                if (__exception == null || _logged) return;
                _logged = true;
                Debug.LogError("[DredgeFishing] diag UncheckedAccept failed: item=" + (__0 != null ? __0.identifier : "null") +
                    " inv=" + (__instance != null ? __instance.identifier : "null") +
                    " err=" + __exception);
                LogPatchOwnersOnce("UncheckedAccept", AccessTools.Method(typeof(GameGridInventory), nameof(GameGridInventory.UncheckedAccept)));
            }
        }

        // ---------------- SpriteHelper.UpdateWaterContainerSprite ----------------
        [HarmonyPatch(typeof(SpriteHelper), nameof(SpriteHelper.UpdateWaterContainerSprite))]
        internal static class WaterContainerSpriteSafePatch
        {
            private static Exception Finalizer(GameItem gameItem, Exception __exception)
            {
                if (__exception == null) return null;
                string id = gameItem != null ? gameItem.identifier : "null";
                if (_loggedWaterFailures.Add(id ?? "null"))
                {
                    Debug.LogWarning("[DredgeFishing] UpdateWaterContainerSprite failed for '" + id + "' but was skipped safely: " + __exception);
                }
                return null;
            }
        }
    }

    /// <summary>
    /// 保护 WindowsHandler.TryRemoveWindow：已确认有第三方模组（RuinedMachineSafety）挂在它上面的 Postfix 在场景切换后访问已销毁的旧网络界面会抛 NRE，
    /// 而原版每个 PixelWindow 构造末尾都会调用 Hide() → TryRemoveWindow()，一旦异常会把 EmporiumEntry.Start 整段打断，所有窗口为 null，表现为整个当铺界面/物品全部消失。
    /// 这里只兜底吞掉该清理步骤的异常并记录一次，不影响窗口正常隐藏。
    /// </summary>
    internal static class WindowRemoveSafetyPatch
    {
        private static bool _loggedOwners;
        private static bool _loggedStack;

        [HarmonyPatch(typeof(WindowsHandler), nameof(WindowsHandler.TryRemoveWindow))]
        internal static class WindowsHandlerTryRemoveSafePatch
        {
            private static Exception Finalizer(Exception __exception, PixelWindow window, ref bool __result)
            {
                if (__exception == null) return null;
                __result = false;
                if (!_loggedOwners)
                {
                    _loggedOwners = true;
                    GameLoadRescue.LogPatchOwnersOnce("TryRemoveWindow", AccessTools.Method(typeof(WindowsHandler), nameof(WindowsHandler.TryRemoveWindow)));
                }
                if (!_loggedStack)
                {
                    _loggedStack = true;
                    Debug.LogWarning("[DredgeFishing] WindowsHandler.TryRemoveWindow failed but was skipped safely (window=" + (window != null ? window.ToString() : "null") + "): " + __exception);
                }
                return null;
            }
        }
    }

    /// <summary>
    /// 保护原版物品悬浮提示的每帧更新：读档/切场景过渡期间 PlayerStore 或 OverlayHandler 尚未就绪时原版会逐帧 NRE 刷屏（日志暴涨、卡顿），
    /// 这里在依赖未就绪时直接跳过本帧并在异常时兜底，窗口/提示恢复正常后自动继续工作。
    /// </summary>
    internal static class TooltipUpdateSafetyPatch
    {
        private static bool _logged;

        [HarmonyPatch(typeof(ItemTooltipHandler), "OnEventUpdate")]
        internal static class ItemTooltipUpdateSafePatch
        {
            [HarmonyPriority(900)]
            private static bool Prefix()
            {
                if (PlayerStore.Instance != null && OverlayHandler.current != null) return true;
                if (!_logged)
                {
                    _logged = true;
                    Debug.LogWarning("[DredgeFishing] ItemTooltipHandler.OnEventUpdate skipped safely: PlayerStore=" + (PlayerStore.Instance != null) + ", OverlayHandler=" + (OverlayHandler.current != null));
                }
                return false;
            }

            private static Exception Finalizer(Exception __exception, ref bool __result)
            {
                if (__exception == null) return null;
                if (!_logged)
                {
                    _logged = true;
                    Debug.LogWarning("[DredgeFishing] ItemTooltipHandler.OnEventUpdate failed but was skipped safely: " + __exception);
                }
                __result = false;
                return null;
            }
        }
    }
}