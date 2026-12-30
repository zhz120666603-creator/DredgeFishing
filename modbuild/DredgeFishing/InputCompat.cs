using System;
using HarmonyLib;
using UnityEngine;

namespace DredgeFishing
{
    // v3.11.10：兼容补丁——玩家反馈「双击打不开原版磁带箱（cassette_player），但右键『打开』可以」。
    // 原版 DoubleClickAction 里 interact = !EmporiumOption.SingleClickInteract：
    // 一旦玩家开了「单击交互」选项，双击分支就完全不会去开 contentWindow，机器类容器双击等于没反应。
    // 这里在原版逻辑之后再兜一层：凡是带内容窗口的物品（磁带箱等机器/容器），双击时若窗口还没打开就打开它。
    [HarmonyPatch(typeof(ItemMouseDoubleClickHandler), "DoubleClickAction")]
    internal static class ContainerDoubleClickCompatPatch
    {
        private static void Postfix(ItemMouseDoubleClickHandler __instance, GameItem newItem, Vector2 mousePosition)
        {
            try
            {
                if (__instance == null || newItem == null || newItem.contentWindow == null) return;
                // 原版 interact 分支已经处理过开/关切换的情况，不要重复打开。
                if (!EmporiumOption.SingleClickInteract) return;
                if (newItem.contentWindow.IsVisible()) return;
                __instance.OpenContentAction(newItem, mousePosition);
            }
            catch (Exception e)
            {
                Debug.LogWarning("[DredgeFishing] container double-click compat: " + e.Message);
            }
        }
    }
}