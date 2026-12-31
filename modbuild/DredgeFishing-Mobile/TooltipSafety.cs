using System;
using System.Collections.Generic;
using System.Text;
using HarmonyLib;
using UnityEngine;

namespace DredgeFishing
{
    /// <summary>
    /// v3.13.1：物品悬停详情兜底保护。
    /// 其它模组/旧存档物品偶发在 GameItemElement.GetTooltipBasic 里触发空引用，一帧一次刷屏并导致
    /// 整个悬停窗不显示（右键菜单不受影响）。这里做两件事：
    ///   1. 最高优先级 Prefix：把可能为空的展示字段补齐，避免空引用；
    ///   2. Finalizer：万一仍有异常，记录一次物品标识和堆栈，并返回一个最简的可显示提示，保证悬停详情不消失。
    /// 只做兜底，不会改变正常物品的提示内容与排版。
    /// </summary>
    // A durability tag without the matching discovered feature can occur on
    // old items or with other mods. Vanilla 1.0.2.2 dereferences it unconditionally.
    // Skip ONLY this optional durability row; the full tooltip, prices and tags survive.
    [HarmonyPatch(typeof(DurabilityHelper), nameof(DurabilityHelper.CreateIngotTooltip))]
    internal static class DurabilityTooltipFeatureGuard
    {
        [HarmonyPriority(Priority.First)]
        private static bool Prefix(RichTextBuilder builder, GameItem item)
        {
            if (builder == null || item == null) return false;
            try
            {
                return !item.IsTag("DURABILITY_TAG") ||
                    item.FindItemFeatureByID("DURABILITY_TAG") != null;
            }
            catch (NullReferenceException) { return false; }
        }
    }

    // Native 1.0.2.2 optional developer-only injector annotations.
    // A live log showed this helper throws for unrelated backpacks and fish
    // when a tooltip observer is present. Keep the original condition while
    // avoiding dispatch for non-injectors, and isolate only this helper's NRE.
    [HarmonyPatch(typeof(InsInjectorHelper), nameof(InsInjectorHelper.CreateDebugTooltip))]
    internal static class InjectorDebugTooltipGuard
    {
        [HarmonyPriority(Priority.First)]
        private static bool Prefix(RichTextBuilder builder, GameItem item)
        {
            if (builder == null || item == null) return false;
            try
            {
                return item.IsTag("INS_INJECTOR_TAG") &&
                    PlayerStore.Instance != null && PlayerStore.Instance.devMode;
            }
            catch (NullReferenceException) { return false; }
        }

        [HarmonyPriority(Priority.Last)]
        private static Exception Finalizer(Exception __exception)
        {
            // Native debug-only diagnostic is not required for normal item
            // cards; preserve the builder accumulated by all other helpers.
            return __exception is NullReferenceException ? null : __exception;
        }
    }

    [HarmonyPatch(typeof(GameItemElement), "GetTooltipBasic")]
    internal static class TooltipBasicSafetyPatch
    {
        private static readonly HashSet<string> Logged = new HashSet<string>();
        private const int MaxLogEntries = 200;

        [HarmonyPriority(Priority.First)]
        private static void Prefix(GameItemElement __instance)
        {
            try
            {
                if (__instance == null) return;
                if (__instance.shortDescription == null) __instance.shortDescription = "";
                if (__instance.flavorText == null) __instance.flavorText = "";
                if (__instance.identifier == null) __instance.identifier = "";
                if (__instance.name == null) __instance.name = "";
                if (__instance.state == null) __instance.state = new TagSystem();
                if (__instance.modifiedState == null)
                {
                    try { __instance.modifiedState = __instance.state.Clone(); }
                    catch { __instance.modifiedState = new TagSystem(); }
                }
                if (__instance.shape == null) __instance.shape = new GridShapeBuilder(1, 1);
                if (__instance.modifiedShape == null)
                {
                    try { __instance.modifiedShape = __instance.shape.Clone(); }
                    catch { __instance.modifiedShape = __instance.shape; }
                }
                if (__instance.itemTypes == null) __instance.itemTypes = new List<string>();
                if (__instance.itemFeatures == null) __instance.itemFeatures = new List<ItemFeature>();
            }
            catch { }
        }

        private static Exception Finalizer(GameItemElement __instance, Exception __exception, ref RichTextBuilder __result)
        {
            if (__exception == null) return null;
            try
            {
                string id = __instance != null ? (__instance.identifier ?? "") : "";
                string key = id + "|" + __exception.GetType().Name;
                if (Logged.Count < MaxLogEntries && Logged.Add(key))
                {
                    StringBuilder sb = new StringBuilder();
                    sb.Append("[DredgeFishing] tooltip recovered: id=").Append(string.IsNullOrEmpty(id) ? "<null>" : id)
                      .Append(" name=").Append(__instance != null ? (__instance.name ?? "") : "")
                      .Append(" err=").Append(__exception.GetType().Name).Append(": ").Append(__exception.Message);
                    try { sb.Append("\n").Append(__exception.StackTrace); } catch { }
                    Debug.LogWarning(sb.ToString());
                }
                if (__instance != null)
                {
                    __result = BuildFallback(__instance);
                    return null;
                }
            }
            catch { }
            return __exception;
        }

        private static RichTextBuilder BuildFallback(GameItemElement el)
        {
            RichTextBuilder b = new RichTextBuilder(40);
            string title = null;
            try { title = el.GetDisplayName(); } catch { }
            if (string.IsNullOrEmpty(title)) { try { title = el.name; } catch { } }
            if (string.IsNullOrEmpty(title)) { try { title = el.identifier; } catch { } }
            try { b.AddLine(string.IsNullOrEmpty(title) ? "?" : title, true, RenderHandler.ColorPalette.White, true); } catch { }

            string desc = null;
            try { desc = el.shortDescription; } catch { }
            if (!string.IsNullOrEmpty(desc))
            {
                try { b.AddLine(desc, true, RenderHandler.ColorPalette.White); } catch { }
            }

            string flavor = null;
            try { flavor = el.flavorText; } catch { }
            if (!string.IsNullOrEmpty(flavor))
            {
                try { b.AddLine(" " + flavor, true, RenderHandler.ColorPalette.Gray, false, true); } catch { }
            }
            return b;
        }
    }
}