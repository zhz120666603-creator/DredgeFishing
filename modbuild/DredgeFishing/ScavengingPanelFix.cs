using System;
using System.Collections.Generic;
using HarmonyLib;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace DredgeFishing
{
    /// <summary>
    /// v3.38.0：垃圾场「拾荒」面板兜底修复。
    /// 1) 面板预置的 TMP 引用为 null 时（UpdateScavUI 会整段跳过，文字永远停在预制体英文默认值），
    ///    在运行时按文本内容重新找回三条状态 TMP 并写回 MapUIManager 字段，再兜底刷新本地化文本。
    /// 2) 保证面板在最前、Canvas 有 GraphicRaycaster、按钮 interactable 且事件监听可用；
    ///    若预制体按钮监听丢失，则按「返回 / 拾荒」兜底接上 MapUIManager 的对应方法。
    /// </summary>
    internal static class ScavengingPanelFix
    {
        private static TextMeshProUGUI _cachedAttempts, _cachedMinor, _cachedMajor;

        [HarmonyPatch(typeof(MapUIManager), "OpenLocationPanel")]
        internal static class OpenLocationPanelPatch
        {
            private static void Postfix(MapUIManager __instance)
            {
                try
                {
                    if (__instance == null) return;
                    if (__instance.UIScavengingPanel == null || !__instance.UIScavengingPanel.activeInHierarchy) return;
                    Ensure(__instance);
                }
                catch (Exception e)
                {
                    Debug.LogWarning("[DredgeFishing] scavenging panel open fix: " + e.Message);
                }
            }
        }

        [HarmonyPatch(typeof(MapUIManager), nameof(MapUIManager.UpdateScavUI))]
        internal static class UpdateScavUiPatch
        {
            private static void Postfix(MapUIManager __instance)
            {
                try
                {
                    if (__instance == null) return;
                    if (__instance.UIScavengingPanel == null || !__instance.UIScavengingPanel.activeInHierarchy) return;
                    Ensure(__instance);
                    RefreshTexts(__instance);
                }
                catch (Exception e)
                {
                    Debug.LogWarning("[DredgeFishing] scavenging ui refresh fix: " + e.Message);
                }
            }
        }

        [HarmonyPatch(typeof(DumpingGroundLocation), nameof(DumpingGroundLocation.Arrive))]
        internal static class DumpingGroundArrivePatch
        {
            private static void Postfix()
            {
                try
                {
                    MapUIManager map = MapUIManager.Instance;
                    if (map == null || map.UIScavengingPanel == null || !map.UIScavengingPanel.activeInHierarchy) return;
                    Ensure(map);
                    RefreshTexts(map);
                }
                catch (Exception e)
                {
                    Debug.LogWarning("[DredgeFishing] dumping ground arrive fix: " + e.Message);
                }
            }
        }

        private static void Ensure(MapUIManager map)
        {
            GameObject panel = map.UIScavengingPanel;
            if (panel == null) return;

            try { panel.SetActive(true); } catch { }
            try { panel.transform.SetAsLastSibling(); } catch { }
            try
            {
                Canvas canvas = panel.GetComponentInParent<Canvas>();
                if (canvas != null)
                {
                    if (canvas.GetComponent<GraphicRaycaster>() == null) canvas.gameObject.AddComponent<GraphicRaycaster>();
                }
            }
            catch { }
            try
            {
                CanvasGroup cg = panel.GetComponent<CanvasGroup>();
                if (cg != null)
                {
                    cg.interactable = true;
                    cg.blocksRaycasts = true;
                    if (cg.alpha <= 0.01f) cg.alpha = 1f;
                }
            }
            catch { }

            // 找回三条状态文本（优先复用仍存活的缓存）
            if (IsAlive(map.scavTimeRemainingTMP)) _cachedAttempts = map.scavTimeRemainingTMP;
            if (IsAlive(map.minorWoundChanceTMP)) _cachedMinor = map.minorWoundChanceTMP;
            if (IsAlive(map.majorWoundChanceTMP)) _cachedMajor = map.majorWoundChanceTMP;

            TextMeshProUGUI[] all = panel.GetComponentsInChildren<TextMeshProUGUI>(true);
            if (all != null && all.Length > 0)
            {
                List<TextMeshProUGUI> percents = new List<TextMeshProUGUI>();
                TextMeshProUGUI attempts = null;
                for (int i = 0; i < all.Length; i++)
                {
                    TextMeshProUGUI t = all[i];
                    if (t == null) continue;
                    string s = (t.text ?? "").Trim();
                    string lower = s.ToLowerInvariant();
                    if (s.IndexOf('%') >= 0 || s.IndexOf('％') >= 0 || lower.Contains("chance") || lower.Contains("wound") || s.Contains("几率") || s.Contains("概率"))
                    {
                        if (s.Length > 0 && s != "%") percents.Add(t);
                    }
                    else if (attempts == null && (lower.Contains("attempt") || s.Contains("尝试") || s.Contains("次数") ||
                             (HasDigit(s) && !s.Contains("拾荒") && !s.Contains("返回"))))
                    {
                        attempts = t;
                    }
                }
                // 按上下位置排：上面的为轻伤，下面的为重伤；即使已本地化/换了语言也成立。
                if (percents.Count >= 2)
                {
                    percents.Sort((a, b) => b.transform.position.y.CompareTo(a.transform.position.y));
                    if (!IsAlive(_cachedMinor)) _cachedMinor = percents[0];
                    if (!IsAlive(_cachedMajor)) _cachedMajor = percents[1];
                }
                if (attempts != null && !IsAlive(_cachedAttempts)) _cachedAttempts = attempts;
            }

            if (_cachedAttempts != null) map.scavTimeRemainingTMP = _cachedAttempts;
            if (_cachedMinor != null) map.minorWoundChanceTMP = _cachedMinor;
            if (_cachedMajor != null) map.majorWoundChanceTMP = _cachedMajor;

            // 按钮兜底：确保可点击，丢失监听时补上原版行为。
            // Only the two serialized native controls may receive a fallback.
            // The 1.0.2.2 scene paths are _ULScavenging/Panel/{ScavButton,ReturnButton}.
            // Never enumerate, enable, or attach handlers to third-party controls.
            Transform nativePanel = panel.transform;
            if (nativePanel.name == "_ULScavenging") nativePanel = nativePanel.Find("Panel");
            if (nativePanel == null || nativePanel.name != "Panel" ||
                nativePanel.parent == null || nativePanel.parent.name != "_ULScavenging") return;
            EnsureNativeButton(nativePanel.Find("ScavButton"), nameof(MapUIManager.ScavengeButtonClick), InvokeScavenge);
            EnsureNativeButton(nativePanel.Find("ReturnButton"), nameof(MapUIManager.LeaveScavenging), InvokeLeave);
        }

        // A UnityEvent's public persistent count cannot see runtime listeners.
        // Read the installed Unity version's runtime list, and fail closed if unavailable.
        private static readonly System.Reflection.FieldInfo CallsField =
            typeof(UnityEngine.Events.UnityEventBase).GetField("m_Calls", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
        private static readonly System.Reflection.FieldInfo RuntimeCallsField =
            AccessTools.Field("UnityEngine.Events.InvokableCallList:m_RuntimeCalls");

        private sealed class FallbackBinding
        {
            internal UnityEngine.Events.UnityAction Action;
        }
        private static readonly System.Runtime.CompilerServices.ConditionalWeakTable<Button.ButtonClickedEvent, FallbackBinding>
            Fallbacks = new System.Runtime.CompilerServices.ConditionalWeakTable<Button.ButtonClickedEvent, FallbackBinding>();

        private static void EnsureNativeButton(Transform control, string expectedMethod, UnityEngine.Events.UnityAction action)
        {
            if (control == null) return;
            Button button = control.GetComponent<Button>();
            if (button == null || button.onClick == null) return;
            var click = button.onClick;
            try
            {
                // Preserve any existing valid persistent listener, explicit Off state,
                // or unknown serialized handler even if its target is currently missing.
                bool preserve = false;
                for (int i = 0; i < click.GetPersistentEventCount(); i++)
                {
                    if (click.GetPersistentTarget(i) != null ||
                        click.GetPersistentListenerState(i) == UnityEngine.Events.UnityEventCallState.Off ||
                        !string.Equals(click.GetPersistentMethodName(i), expectedMethod, StringComparison.Ordinal))
                    { preserve = true; break; }
                }
                var calls = CallsField?.GetValue(click);
                var runtime = calls == null ? null : RuntimeCallsField?.GetValue(calls) as System.Collections.ICollection;
                if (runtime == null) return;

                if (Fallbacks.TryGetValue(click, out FallbackBinding existing))
                {
                    if (!preserve && runtime.Count == 1) return; // Already bound (or replaced by another listener).
                    // Remove only our exact delegate: never clear the other mod's runtime handlers.
                    click.RemoveListener(existing.Action);
                    Fallbacks.Remove(click);
                }
                if (preserve || runtime.Count != 0) return;
                click.AddListener(action);
                Fallbacks.Add(click, new FallbackBinding { Action = action });
            }
            catch (Exception e)
            {
                Debug.LogWarning("[DredgeFishing] native scavenging listener: " + e.Message);
            }
        }

        private static void InvokeScavenge()
        {
            try { MapUIManager.Instance?.ScavengeButtonClick(); } catch { }
        }

        private static void InvokeLeave()
        {
            try { MapUIManager.Instance?.LeaveScavenging(); } catch { }
        }

        /// <summary>直接用与原版相同的公式刷新三条文本，接口引用缺失时也不至于停在英文预制体默认值。</summary>
        private static void RefreshTexts(MapUIManager map)
        {
            if (map == null) return;
            TextMeshProUGUI a = IsAlive(map.scavTimeRemainingTMP) ? map.scavTimeRemainingTMP : _cachedAttempts;
            TextMeshProUGUI mi = IsAlive(map.minorWoundChanceTMP) ? map.minorWoundChanceTMP : _cachedMinor;
            TextMeshProUGUI ma = IsAlive(map.majorWoundChanceTMP) ? map.majorWoundChanceTMP : _cachedMajor;
            if (a == null && mi == null && ma == null) return;

            try
            {
                bool wounded = PlayerStore.Instance != null && PlayerStore.Instance.healthData.isWoundedFresh;
                string attempts = wounded
                    ? LocHelper.GetLocalizedMechanic("afterhour_attempts_wounded")
                    : LocHelper.GetLocalizedMechanic("afterhour_attempts_remaining", ScavHelper.GetScavTimeLeft());
                string minor = LocHelper.GetLocalizedMechanic("afterhour_minor_wound_chance", ScavHelper.GetMinorWoundChance().ToString("F2"));
                string major = LocHelper.GetLocalizedMechanic("afterhour_major_wound_chance", ScavHelper.GetMajorWoundChance().ToString("F2"));
                if (a != null && !string.IsNullOrEmpty(attempts) && a.text != attempts) a.text = attempts;
                if (mi != null && !string.IsNullOrEmpty(minor) && mi.text != minor) mi.text = minor;
                if (ma != null && !string.IsNullOrEmpty(major) && ma.text != major) ma.text = major;
            }
            catch (Exception e)
            {
                Debug.LogWarning("[DredgeFishing] scavenging text refresh: " + e.Message);
            }
        }

        private static bool IsAlive(TextMeshProUGUI t)
        {
            try { return t != null; } catch { return false; }
        }

        private static bool HasDigit(string s)
        {
            if (string.IsNullOrEmpty(s)) return false;
            for (int i = 0; i < s.Length; i++) if (char.IsDigit(s[i])) return true;
            return false;
        }
    }

    /// <summary>
    /// v3.38.0：带着「钓鱼佬套装」去垃圾场时，原版 afterhour 背包槽（stealUI=true）会把套装
    /// 自带的 8×8 科技鱼箱大窗口塞进 3×3 槽位内联显示，把底部地面窗口撑宽到压住右侧拾荒面板，
    /// 同时还可能拦截鼠标导致面板按钮失效。在垃圾场背包槽里只显示 4×4 套装图标，不再内联展开。
    /// </summary>
    [HarmonyPatch(typeof(GameSlotInventory), nameof(GameSlotInventory.UncheckedAccept))]
    internal static class AfterhourKitNoInlineUiPatch
    {
        private static readonly AccessTools.FieldRef<GameSlotInventory, PixelElement> StolenUiField =
            AccessTools.FieldRefAccess<GameSlotInventory, PixelElement>("stolenUI");

        private static void Postfix(GameSlotInventory __instance, GameItem item, bool __result)
        {
            try
            {
                if (!__result || __instance == null || item == null) return;
                if (item.identifier != FishingTools.KitId) return;
                EmporiumEntry emp = EmporiumEntry.Instance;
                if (emp == null || !ReferenceEquals(__instance, emp.afterhourPocketSlotInvBackpack)) return;

                PixelWindow pw = item.child as PixelWindow;
                if (pw == null) return;
                PixelElement stolen = StolenUiField(__instance);
                if (stolen == null) return;

                // 还原成未偷 UI 的状态：把套装子元素挂回套装自己的窗口内并解锁，槽位只画物品图标。
                // 与原版 GameSlotInventory.Expel 的逆向操作保持完全一致，避免套装锁定或占格持续膨胀。
                try { stolen.SetRenderingParent(pw); } catch { }
                StolenUiField(__instance) = null;
                try { pw.Unlock(); } catch { }
                try { __instance.Validate(); } catch { }
                try { emp.afterhourWindow?.Validate(); } catch { }
            }
            catch (Exception e)
            {
                Debug.LogWarning("[DredgeFishing] afterhour kit inline-ui skip: " + e.Message);
            }
        }
    }
}