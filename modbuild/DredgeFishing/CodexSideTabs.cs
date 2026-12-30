using System;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace DredgeFishing
{
    /// <summary>
    /// v3.20.0：图鉴右侧的「成就 / 排行榜」标签改为纯图标像素徽章（不再直接写字）。
    /// 两枚标签复用成就系统同套像素图标（奖杯 / 冠冕），悬停时放大提亮并在右侧弹出提示小框。
    /// </summary>
    internal static class CodexSideTabs
    {
        // v3.38.0：标签整块挂在书页右侧外沿（用户圈注位置），不再压住书页。
        private const float TabOutset = 3f;
        private const float TabTop = -62f;
        private const float TabW = 96f;
        private const float TabH = 96f;
        private const float TabGap = 6f;
        private const string RootName = "DredgeCodexSideTabs";

        private static Sprite _badgeNormal;
        private static Sprite _badgeHover;
        private static Sprite _tipSprite;
        private static Sprite _tipArrow;

        private static void EnsureSprites()
        {
            if (_badgeNormal == null) _badgeNormal = FishExtraUi.UiSprite("extra_tab_badge.png", 0f, true);
            if (_badgeHover == null) _badgeHover = FishExtraUi.UiSprite("extra_tab_badge_hover.png", 0f, true);
            if (_tipSprite == null) _tipSprite = FishExtraUi.UiSprite("extra_tip.png", 14f, true);
            if (_tipArrow == null) _tipArrow = FishExtraUi.UiSprite("extra_tip_arrow.png", 0f, true);
        }

        public static void Attach(PaperUI ui)
        {
            if (ui == null || ui.Root == null) return;
            try
            {
                Transform old = ui.Root.transform.Find(RootName);
                if (old != null)
                {
                    old.name = RootName + "_old";
                    UnityEngine.Object.Destroy(old.gameObject);
                }
            }
            catch { }

            EnsureSprites();
            RectTransform root = FishExtraUi.Rect(RootName, ui.Root.transform);
            root.anchorMin = new Vector2(1f, 1f);
            root.anchorMax = new Vector2(1f, 1f);
            // v3.38.0：轴心改左上，锚点仍在书右缘，x 正向外推 → 徽章整块落在书外。
            root.pivot = new Vector2(0f, 1f);
            root.anchoredPosition = new Vector2(TabOutset, TabTop);
            root.sizeDelta = new Vector2(TabW, TabH * 2f + TabGap);

            BuildTab(root, 0, "ach_trophy", "ach.tab.side.ach.tip", () => AchievementWindow.Open());
            BuildTab(root, 1, "ach_crown", "ach.tab.side.lb.tip", () => LeaderboardWindow.Open());
        }

        public static void EnsureAttached(PaperUI ui)
        {
            if (ui == null || ui.Root == null) return;
            FishExtraRuntime.Ensure();
            Transform existing = null;
            try { existing = ui.Root.transform.Find(RootName); } catch { }
            if (existing == null || !existing.gameObject.activeInHierarchy || existing.childCount < 2)
                Attach(ui);
        }

        private static void BuildTab(Transform parent, int index, string iconKey, string tipKey, Action onClick)
        {
            RectTransform tab = FishExtraUi.Rect("side_tab_" + index, parent);
            tab.anchorMin = new Vector2(1f, 1f);
            tab.anchorMax = new Vector2(1f, 1f);
            tab.pivot = new Vector2(1f, 1f);
            tab.anchoredPosition = new Vector2(0f, -index * (TabH + TabGap));
            tab.sizeDelta = new Vector2(TabW, TabH);

            RectTransform visual = FishExtraUi.Rect("visual", tab);
            visual.anchorMin = Vector2.zero;
            visual.anchorMax = Vector2.one;
            visual.pivot = new Vector2(0.5f, 0.5f);
            visual.offsetMin = Vector2.zero;
            visual.offsetMax = Vector2.zero;

            Sprite medal = FishExtraUi.UiSprite("codex_tab_" + iconKey + "_v2.png", 0f, false);
            Image badge = FishExtraUi.SpriteImage("badge", visual, medal != null ? medal : _badgeNormal, Image.Type.Simple, Color.white, true);
            FishExtraUi.PlaceStretch(badge.rectTransform, Vector2.zero, Vector2.one);
            if (medal == null && _badgeNormal == null) badge.color = FishExtraUi.PanelFill;

            // 拖拽拦截：避免点击侧标签时拖动图鉴书窗口
            badge.gameObject.AddComponent<DragBlocker>();
            FishExtraUi.MakeButton(badge, onClick, false);

            // 图标：48×48（96px 源图的 0.5 倍点采样），居中放在 76×76 徽章内
            Sprite iconSp = null;
            try { iconSp = FishAchievements.CustomIcon(iconKey); } catch { }
            Image icon = FishExtraUi.SpriteImage("icon", visual, iconSp, Image.Type.Simple, Color.white, false);
            icon.preserveAspect = true;
            icon.enabled = medal == null;
            RectTransform iconRt = icon.rectTransform;
            iconRt.anchorMin = new Vector2(0.5f, 0.5f);
            iconRt.anchorMax = new Vector2(0.5f, 0.5f);
            iconRt.pivot = new Vector2(0.5f, 0.5f);
            iconRt.anchoredPosition = new Vector2(0f, 0f);
            iconRt.sizeDelta = new Vector2(48f, 48f);

            // 悬停提示框：像素风小框 + 左向箭头，挂在标签右侧（不随 visual 缩放）
            string tipText = Loc.T(tipKey);
            if (string.IsNullOrEmpty(tipText) || tipText == tipKey) tipText = iconKey == "ach_trophy" ? "成就" : "排行榜";
            float tipW = Mathf.Clamp(28f + tipText.Length * 15f, 86f, 200f);
            float tipH = 38f;

            RectTransform tip = FishExtraUi.Rect("tip", tab);
            tip.anchorMin = new Vector2(1f, 0.5f);
            tip.anchorMax = new Vector2(1f, 0.5f);
            tip.pivot = new Vector2(0f, 0.5f);
            tip.anchoredPosition = new Vector2(12f, 0f);
            tip.sizeDelta = new Vector2(tipW, tipH);
            Image tipBg = FishExtraUi.SpriteImage("tip_bg", tip, _tipSprite, Image.Type.Sliced, Color.white, false);
            FishExtraUi.PlaceStretch(tipBg.rectTransform, Vector2.zero, Vector2.one);
            if (_tipSprite == null) tipBg.color = FishExtraUi.PanelDeep;

            Image arrow = FishExtraUi.SpriteImage("tip_arrow", tip, _tipArrow, Image.Type.Simple, Color.white, false);
            RectTransform arrowRt = arrow.rectTransform;
            arrowRt.anchorMin = new Vector2(0f, 0.5f);
            arrowRt.anchorMax = new Vector2(0f, 0.5f);
            arrowRt.pivot = new Vector2(0.5f, 0.5f);
            arrowRt.anchoredPosition = new Vector2(2f, 0f);
            arrowRt.sizeDelta = new Vector2(12f, 12f);

            TextMeshProUGUI tipTxt = FishExtraUi.Tmp("tip_text", tip, tipText, 14f, FishExtraUi.GoldBright, true,
                TextAlignmentOptions.Center);
            tipTxt.rectTransform.anchorMin = Vector2.zero;
            tipTxt.rectTransform.anchorMax = Vector2.one;
            tipTxt.rectTransform.offsetMin = new Vector2(16f, 2f);
            tipTxt.rectTransform.offsetMax = new Vector2(-12f, -2f);
            FishExtraUi.NoClip(tipTxt);
            tip.gameObject.SetActive(false);

            FishExtraUi.Hover(badge.gameObject,
                () =>
                {
                    visual.localScale = new Vector3(1.06f, 1.06f, 1f);
                    if (medal == null && _badgeHover != null) badge.sprite = _badgeHover;
                    badge.color = Color.white;
                    icon.color = new Color(1f, 1f, 1f, 1f);
                    tip.gameObject.SetActive(true);
                    tip.SetAsLastSibling();
                },
                () =>
                {
                    visual.localScale = Vector3.one;
                    if (medal == null && _badgeNormal != null) badge.sprite = _badgeNormal;
                    icon.color = new Color(0.96f, 0.96f, 0.96f, 1f);
                    tip.gameObject.SetActive(false);
                });
            icon.color = new Color(0.96f, 0.96f, 0.96f, 1f);
        }

        /// <summary>吞掉按下/拖动/抬起事件，防止点击侧标签时把底下的图鉴书拖走。</summary>
        private sealed class DragBlocker : MonoBehaviour, IPointerDownHandler, IBeginDragHandler, IDragHandler, IEndDragHandler
        {
            public void OnPointerDown(PointerEventData eventData) { }
            public void OnBeginDrag(PointerEventData eventData) { }
            public void OnDrag(PointerEventData eventData) { }
            public void OnEndDrag(PointerEventData eventData) { }
        }
    }
}