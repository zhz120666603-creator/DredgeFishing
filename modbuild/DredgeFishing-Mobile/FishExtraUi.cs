using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace DredgeFishing
{
    /// <summary>成就窗口 / 排行榜窗口 / 图鉴侧标签共用的 TMP 与 uGUI 构建小工具（与成就弹窗同一套配色）。</summary>
    internal static class FishExtraUi
    {
        public static readonly Color BgDark = new Color32(13, 22, 34, 255);
        public static readonly Color PanelFill = new Color32(17, 29, 44, 255);
        public static readonly Color PanelDeep = new Color32(11, 19, 30, 255);
        public static readonly Color CardFill = new Color32(19, 33, 46, 255);
        public static readonly Color CardLocked = new Color32(15, 25, 38, 255);
        public static readonly Color BorderTeal = new Color32(59, 107, 120, 255);
        public static readonly Color BorderDim = new Color32(40, 60, 78, 255);
        public static readonly Color Gold = new Color32(199, 155, 69, 255);
        public static readonly Color GoldBright = new Color32(255, 216, 107, 255);
        public static readonly Color GoldSoft = new Color32(230, 180, 80, 255);
        public static readonly Color Teal = new Color32(57, 166, 181, 255);
        public static readonly Color TealBright = new Color32(127, 227, 255, 255);
        public static readonly Color TextMain = new Color32(255, 244, 220, 255);
        public static readonly Color TextMuted = new Color32(150, 168, 184, 255);
        public static readonly Color TextDim = new Color32(96, 114, 130, 255);
        public static readonly Color TextDark = new Color32(18, 28, 40, 255);
        public static readonly Color Green = new Color32(124, 214, 162, 255);
        public static readonly Color Red = new Color32(226, 116, 110, 255);

        public static TMP_FontAsset ResolveFont(bool bold)
        {
            TMP_FontAsset font = null;
            try
            {
                FontLoader fl = FontLoader.Instance;
                if (fl != null)
                {
                    if (Loc.IsChinese)
                    {
                        font = fl.simplifiedChineseFont;
                    }
                    if (font == null)
                    {
                        font = bold ? (fl.notoSans_Bold != null ? fl.notoSans_Bold : fl.notoSans)
                                    : (fl.notoSans_Normal != null ? fl.notoSans_Normal : fl.notoSans);
                    }
                    if (font == null) font = fl.notoSans != null ? fl.notoSans : fl.westernFont;
                }
            }
            catch { }
            if (font == null)
            {
                try
                {
                    CustomUIManager mgr = CustomUIManager.Instance;
                    if (mgr != null && mgr.labelPrefab != null)
                    {
                        TextMeshProUGUI tmp = mgr.labelPrefab.GetComponentInChildren<TextMeshProUGUI>(true);
                        if (tmp != null) font = tmp.font;
                    }
                }
                catch { }
            }
            if (font == null)
            {
                try { font = TMP_Settings.defaultFontAsset; } catch { }
            }
            return font;
        }

        public static RectTransform Rect(string name, Transform parent)
        {
            GameObject go = new GameObject(name, typeof(RectTransform));
            RectTransform rt = (RectTransform)go.transform;
            rt.SetParent(parent, false);
            return rt;
        }

        public static RectTransform Place(RectTransform rt, float ax, float ay, float px, float py, float x, float y, float w, float h)
        {
            rt.anchorMin = new Vector2(ax, ay);
            rt.anchorMax = new Vector2(ax, ay);
            rt.pivot = new Vector2(px, py);
            rt.anchoredPosition = new Vector2(x, y);
            rt.sizeDelta = new Vector2(w, h);
            return rt;
        }

        public static RectTransform PlaceStretch(RectTransform rt, Vector2 min, Vector2 max, float left = 0f, float bottom = 0f, float right = 0f, float top = 0f)
        {
            rt.anchorMin = min;
            rt.anchorMax = max;
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.offsetMin = new Vector2(left, bottom);
            rt.offsetMax = new Vector2(-right, -top);
            return rt;
        }

        public static Image Image(string name, Transform parent, Color color, bool raycast = false)
        {
            GameObject go = new GameObject(name, typeof(RectTransform), typeof(Image));
            RectTransform rt = (RectTransform)go.transform;
            rt.SetParent(parent, false);
            Image img = go.GetComponent<Image>();
            img.color = color;
            img.raycastTarget = raycast;
            return img;
        }

        /// <summary>带 2px 外框的矩形：返回内层底板（供再放内容），外框颜色由 border 指定。</summary>
        public static Image FramedPanel(string name, Transform parent, Color border, Color fill, float thickness = 2f)
        {
            Image outer = Image(name, parent, border);
            Image inner = Image("fill", outer.transform, fill);
            PlaceStretch(inner.rectTransform, Vector2.zero, Vector2.one, thickness, thickness, thickness, thickness);
            return inner;
        }

        public static TextMeshProUGUI Tmp(string name, Transform parent, string text, float fontSize, Color color,
            bool bold = false, TextAlignmentOptions align = TextAlignmentOptions.TopLeft, bool raycast = false)
        {
            GameObject go = new GameObject(name, typeof(RectTransform), typeof(TextMeshProUGUI));
            RectTransform rt = (RectTransform)go.transform;
            rt.SetParent(parent, false);
            TextMeshProUGUI t = go.GetComponent<TextMeshProUGUI>();
            t.font = ResolveFont(bold);
            t.fontSize = fontSize;
            t.color = color;
            t.fontStyle = bold ? FontStyles.Bold : FontStyles.Normal;
            t.alignment = align;
            t.richText = false;
            t.enableWordWrapping = false;
            t.overflowMode = TextOverflowModes.Ellipsis;
            t.raycastTarget = raycast;
            t.text = text ?? "";
            return t;
        }

        public static Button MakeButton(Image target, Action onClick, bool tint = true)
        {
            target.raycastTarget = true;
            Button b = target.gameObject.GetComponent<Button>();
            if (b == null) b = target.gameObject.AddComponent<Button>();
            b.targetGraphic = target;
            b.transition = tint ? Selectable.Transition.ColorTint : Selectable.Transition.None;
            if (tint)
            {
                ColorBlock cb = b.colors;
                cb.normalColor = Color.white;
                cb.highlightedColor = new Color(1.22f, 1.22f, 1.22f, 1f);
                cb.pressedColor = new Color(0.82f, 0.82f, 0.82f, 1f);
                cb.selectedColor = Color.white;
                cb.disabledColor = new Color(0.5f, 0.5f, 0.5f, 0.6f);
                cb.colorMultiplier = 1f;
                cb.fadeDuration = 0.08f;
                b.colors = cb;
            }
            b.navigation = new Navigation { mode = Navigation.Mode.None };
            if (onClick != null) b.onClick.AddListener(() => { try { onClick(); } catch (Exception e) { Debug.LogWarning("[DredgeFishing] button failed: " + e.Message); } });
            return b;
        }

        /// <summary>透明点击层（吞掉点击或作为关闭遮罩），不改变外观。</summary>
        public static Button ClickLayer(string name, Transform parent, Action onClick)
        {
            GameObject go = new GameObject(name, typeof(RectTransform), typeof(Image));
            RectTransform rt = (RectTransform)go.transform;
            rt.SetParent(parent, false);
            Image img = go.GetComponent<Image>();
            img.color = new Color(0f, 0f, 0f, 0f);
            img.raycastTarget = true;
            Button b = go.AddComponent<Button>();
            b.targetGraphic = img;
            b.transition = Selectable.Transition.None;
            b.navigation = new Navigation { mode = Navigation.Mode.None };
            if (onClick != null) b.onClick.AddListener(() => { try { onClick(); } catch { } });
            return b;
        }

        /// <summary>把当前对象提升到父节点最上层（避免被后建的兄弟节点遮盖）。</summary>
        public static void BringToFront(Component c)
        {
            if (c != null) c.transform.SetAsLastSibling();
        }

        public static RectTransform AddTopGoldLine(Transform parent, float left = 12f, float right = 12f)
        {
            Image line = Image("top_gold_line", parent, GoldSoft);
            RectTransform rt = line.rectTransform;
            rt.anchorMin = new Vector2(0f, 1f); rt.anchorMax = new Vector2(1f, 1f); rt.pivot = new Vector2(0.5f, 1f);
            rt.offsetMin = new Vector2(left, -2f); rt.offsetMax = new Vector2(-right, 0f);
            return rt;
        }

        public static string Num(int value)
        {
            try { return value.ToString("N0"); } catch { return value.ToString(); }
        }

        public static string SizeText(float cm)
        {
            if (cm >= 100f) return (cm / 100f).ToString("0.00") + " m";
            return cm.ToString("0.0") + " cm";
        }

        // ------------------------------------------------------------------
        // v3.20.0：高质感 UI 贴图加载（UI 目录下的 PNG，支持九宫格 border 与像素点采样）
        // ------------------------------------------------------------------
        private static readonly Dictionary<string, Sprite> _uiSpriteCache = new Dictionary<string, Sprite>(StringComparer.Ordinal);

        /// <summary>加载 EmbeddedAssets/Textures/UI 下的贴图并缓存为 Sprite。border>0 时启用九宫格。</summary>
        public static Sprite UiSprite(string fileName, float border = 0f, bool point = false)
        {
            if (string.IsNullOrEmpty(fileName)) return null;
            string key = fileName + "|" + border.ToString("0.##") + "|" + (point ? "p" : "b");
            Sprite sp;
            if (_uiSpriteCache.TryGetValue(key, out sp) && sp != null) return sp;
            try
            {
                byte[] bytes = EmbeddedAssets.LoadBytes("Textures/UI/" + fileName);
                if (bytes != null && bytes.Length > 0)
                {
                    Texture2D tex = new Texture2D(2, 2, TextureFormat.RGBA32, false);
                    if (ImageConversion.LoadImage(tex, bytes, false))
                    {
                        tex.name = "dredge_ui_" + fileName;
                        tex.filterMode = point ? FilterMode.Point : FilterMode.Bilinear;
                        tex.wrapMode = TextureWrapMode.Clamp;
                        tex.Apply(false, false);
                        sp = Sprite.Create(tex, new Rect(0f, 0f, tex.width, tex.height), new Vector2(0.5f, 0.5f), 100f, 0,
                            SpriteMeshType.FullRect, border > 0f ? new Vector4(border, border, border, border) : Vector4.zero);
                        sp.name = "ui_" + fileName;
                        _uiSpriteCache[key] = sp;
                        return sp;
                    }
                }
            }
            catch (Exception e)
            {
                Debug.LogWarning("[DredgeFishing] ui sprite load failed (" + fileName + "): " + e.Message);
            }
            return null;
        }

        /// <summary>创建带贴图的 Image；sprite 为空时退化为纯色块（绝不空白）。</summary>
        public static Image SpriteImage(string name, Transform parent, Sprite sprite, UnityEngine.UI.Image.Type type = UnityEngine.UI.Image.Type.Simple,
            Color? color = null, bool raycast = false)
        {
            Image img = Image(name, parent, color ?? Color.white, raycast);
            if (sprite != null)
            {
                img.sprite = sprite;
                img.type = type;
                if (type == UnityEngine.UI.Image.Type.Sliced) img.pixelsPerUnitMultiplier = 1f;
            }
            return img;
        }

        public static Image Board(string name, Transform parent, string fileName, float border, bool sliced = true, bool raycast = false)
        {
            Sprite sp = UiSprite(fileName, border);
            Image img = SpriteImage(name, parent, sp, sliced ? UnityEngine.UI.Image.Type.Sliced : UnityEngine.UI.Image.Type.Simple, Color.white, raycast);
            if (sp == null) img.color = PanelFill; // 贴图缺失时的兜底
            return img;
        }

        /// <summary>悬停 / 移出回调（不依赖 Button，用于侧标签、关闭按钮等自绘控件）。</summary>
        public sealed class HoverRelay : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler
        {
            public Action onEnter;
            public Action onExit;
            public void OnPointerEnter(PointerEventData e) { if (onEnter != null) try { onEnter(); } catch { } }
            public void OnPointerExit(PointerEventData e) { if (onExit != null) try { onExit(); } catch { } }
            private void OnDisable() { if (onExit != null) try { onExit(); } catch { } }
        }

        public static HoverRelay Hover(GameObject go, Action onEnter, Action onExit)
        {
            HoverRelay h = go.GetComponent<HoverRelay>();
            if (h == null) h = go.AddComponent<HoverRelay>();
            h.onEnter = onEnter;
            h.onExit = onExit;
            return h;
        }

        /// <summary>让 TMP 文本完整显示、不被行高裁切（标题类文本务必调用）。</summary>
        public static void FitOverlayPanel(RectTransform root, RectTransform panel, float width, float height)
        {
            if (root == null || panel == null || root.rect.width <= 0f || root.rect.height <= 0f) return;
            float scale = Mathf.Clamp(Mathf.Min((root.rect.width - 24f) / width, (root.rect.height - 24f) / height), 0.1f, 1f);
            panel.localScale = new Vector3(scale, scale, 1f);
        }
        public static void FitLabel(TextMeshProUGUI t)
        {
            if (t == null) return;
            t.enableWordWrapping = false;
            t.fontSizeMax = t.fontSize;
            t.fontSizeMin = Mathf.Max(10f, t.fontSize * 0.66f);
            t.enableAutoSizing = true;
            t.overflowMode = TextOverflowModes.Ellipsis;
        }
        public static TextMeshProUGUI NoClip(TextMeshProUGUI t)
        {
            if (t == null) return null;
            t.overflowMode = TextOverflowModes.Overflow;
            t.enableWordWrapping = false;
            return t;
        }
    }
}