using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace DredgeFishing
{
    /// <summary>v3.22.0 通用小界面工具：设计坐标 2048×1152 的 Canvas / 文本 / 按钮 / 悬停提示。</summary>
    internal static class DredgeUI
    {
        public const float DW = 2048f, DH = 1152f;

        private static Font _font;

        public static Font UiFont()
        {
            try { return Loc.UiFont(); } catch { }
            if (_font == null)
            {
                try { _font = Resources.GetBuiltinResource<Font>("Arial.ttf"); } catch { }
            }
            return _font;
        }

        public static void EnsureEventSystem()
        {
            try
            {
                if (UnityEngine.Object.FindObjectOfType<EventSystem>() != null) return;
                GameObject es = new GameObject("EventSystem");
                es.AddComponent<EventSystem>();
                es.AddComponent<StandaloneInputModule>();
            }
            catch { }
        }

        public static Canvas CreateCanvas(string name, int order, out float scaleRef)
        {
            EnsureEventSystem();
            GameObject go = new GameObject(name);
            Canvas canvas = go.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = order;
            CanvasScaler scaler = go.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(DW, DH);
            float aspect = Screen.width / Mathf.Max(1f, (float)Screen.height);
            scaler.matchWidthOrHeight = aspect >= (DW / DH) ? 1f : 0f;
            go.AddComponent<GraphicRaycaster>();
            scaleRef = aspect;
            return canvas;
        }

        /// <summary>按设计尺寸铺一张全屏遮底（拦截下层输入）并可选半透明染色。</summary>
        public static Image FullBackdrop(Transform parent, Color col, bool blockRaycast = true)
        {
            GameObject go = new GameObject("Backdrop", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            go.transform.SetParent(parent, false);
            RectTransform rt = go.GetComponent<RectTransform>();
            rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one;
            rt.offsetMin = Vector2.zero; rt.offsetMax = Vector2.zero;
            Image img = go.GetComponent<Image>();
            img.color = col;
            img.raycastTarget = blockRaycast;
            return img;
        }

        /// <summary>设计坐标节点：(cx, cy) 以左上角为原点，单位 = 2048×1152 设计像素。</summary>
        public static RectTransform Node(Transform parent, string name, float cx, float cy, float w, float h)
        {
            GameObject go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            RectTransform rt = go.GetComponent<RectTransform>();
            rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = new Vector2(cx - DW * 0.5f, DH * 0.5f - cy);
            rt.sizeDelta = new Vector2(w, h);
            return rt;
        }

        public static Image Img(Transform parent, string name, float cx, float cy, float w, float h, Sprite sp, Color col,
            bool raycast = false, bool preserveAspect = false)
        {
            RectTransform rt = Node(parent, name, cx, cy, w, h);
            Image img = rt.gameObject.AddComponent<Image>();
            img.sprite = sp;
            img.color = col;
            img.raycastTarget = raycast;
            img.preserveAspect = preserveAspect;
            return img;
        }

        /// <summary>相对父节点中心 (x 向右为正, y 向上为正) 的局部节点。</summary>
        public static RectTransform Local(Transform parent, string name, float x, float y, float w, float h)
        {
            GameObject go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            RectTransform rt = go.GetComponent<RectTransform>();
            rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = new Vector2(x, y);
            rt.sizeDelta = new Vector2(w, h);
            return rt;
        }

        public static Image ImgLocal(Transform parent, string name, float x, float y, float w, float h, Sprite sp, Color col, bool preserveAspect = false)
        {
            RectTransform rt = Local(parent, name, x, y, w, h);
            Image img = rt.gameObject.AddComponent<Image>();
            img.sprite = sp; img.color = col; img.raycastTarget = false; img.preserveAspect = preserveAspect;
            return img;
        }

        public static Text TxtLocal(Transform parent, string name, string text, float x, float y, float w, float h,
            int size, Color col, TextAnchor anchor, bool bold = false, bool wrap = false)
        {
            RectTransform rt = Local(parent, name, x, y, w, h);
            Text t = rt.gameObject.AddComponent<Text>();
            t.text = text; t.font = UiFont(); t.fontSize = size; t.color = col; t.alignment = anchor;
            t.supportRichText = false; t.raycastTarget = false;
            t.horizontalOverflow = wrap ? HorizontalWrapMode.Wrap : HorizontalWrapMode.Overflow;
            t.verticalOverflow = wrap ? VerticalWrapMode.Truncate : VerticalWrapMode.Overflow;
            if (bold) t.fontStyle = FontStyle.Bold;
            return t;
        }

        public static Text Txt(Transform parent, string name, string text, float cx, float cy, float w, float h,
            int size, Color col, TextAnchor anchor, bool bold = false, bool wrap = false)
        {
            RectTransform rt = Node(parent, name, cx, cy, w, h);
            Text t = rt.gameObject.AddComponent<Text>();
            t.text = text;
            t.font = UiFont();
            t.fontSize = size;
            t.color = col;
            t.alignment = anchor;
            t.supportRichText = false;
            t.raycastTarget = false;
            t.horizontalOverflow = wrap ? HorizontalWrapMode.Wrap : HorizontalWrapMode.Overflow;
            t.verticalOverflow = wrap ? VerticalWrapMode.Truncate : VerticalWrapMode.Overflow;
            if (bold) t.fontStyle = FontStyle.Bold;
            return t;
        }

        public static void AddShadow(Text t, Color col, Vector2 dist)
        {
            if (t == null) return;
            try
            {
                Shadow s = t.gameObject.AddComponent<Shadow>();
                s.effectColor = col; s.effectDistance = dist;
            }
            catch { }
        }

        public static void BestFit(Text t, int min, int max)
        {
            if (t == null) return;
            t.resizeTextForBestFit = true;
            t.resizeTextMinSize = min;
            t.resizeTextMaxSize = max;
            t.horizontalOverflow = HorizontalWrapMode.Wrap;
            t.verticalOverflow = VerticalWrapMode.Truncate;
        }

        /// <summary>v3.29.2 单行自适应：先缩字号直到塞进 maxWidth；到最小字号仍放不下时按字符截短并加「…」，避免换行被裁成半截。</summary>
        public static void FitSingleLine(Text t, float maxWidth, int min, int max)
        {
            if (t == null) return;
            t.resizeTextForBestFit = false;
            t.horizontalOverflow = HorizontalWrapMode.Overflow;
            t.verticalOverflow = VerticalWrapMode.Truncate;
            string full = t.text;
            if (string.IsNullOrEmpty(full) || maxWidth <= 1f) return;
            if (max < min) max = min;
            try
            {
                int size = max;
                for (; size >= min; size--)
                {
                    t.fontSize = size;
                    if (t.preferredWidth <= maxWidth) return;
                }
                // 最小字号仍超宽：二分找能连省略号一起放下的最长前缀
                t.fontSize = min;
                int lo = 0, hi = full.Length;
                while (lo < hi)
                {
                    int mid = (lo + hi + 1) >> 1;
                    t.text = full.Substring(0, mid) + "…";
                    if (t.preferredWidth <= maxWidth) lo = mid;
                    else hi = mid - 1;
                }
                t.text = lo > 0 ? full.Substring(0, lo) + "…" : "…";
            }
            catch
            {
                // 极端字体环境下取不到宽度时退回 Unity 自带的自适应，至少不中断整个界面构建
                try { t.text = full; BestFit(t, min, max); } catch { }
            }
        }

        public static Button MakeButton(Transform parent, string name, float cx, float cy, float w, float h, string label,
            Action onClick, int fontSize = 30, bool danger = false)
        {
            RectTransform rt = Node(parent, name, cx, cy, w, h);
            Image img = rt.gameObject.AddComponent<Image>();
            Sprite normal = DredgeFishingMod.LoadUiSprite("room_button.png", new Vector4(14, 14, 14, 14));
            Sprite hover = DredgeFishingMod.LoadUiSprite("room_button_hover.png", new Vector4(14, 14, 14, 14));
            Sprite disabled = DredgeFishingMod.LoadUiSprite("room_button_disabled.png", new Vector4(14, 14, 14, 14));
            if (normal != null) { img.sprite = normal; img.type = Image.Type.Sliced; }
            img.color = danger ? new Color(1f, 0.86f, 0.86f, 1f) : Color.white;
            img.raycastTarget = true;
            Button btn = rt.gameObject.AddComponent<Button>();
            btn.targetGraphic = img;
            try
            {
                btn.transition = Selectable.Transition.SpriteSwap;
                SpriteState st = new SpriteState();
                st.highlightedSprite = hover != null ? hover : normal;
                st.pressedSprite = hover != null ? hover : normal;
                st.selectedSprite = normal;
                st.disabledSprite = disabled != null ? disabled : normal;
                btn.spriteState = st;
            }
            catch { }
            Text t = TxtLocal(rt, "Label", label, 0f, 0f, w - 10f, h - 4f, fontSize, new Color(0.95f, 0.97f, 0.94f, 1f), TextAnchor.MiddleCenter, true);
            AddShadow(t, new Color(0f, 0f, 0f, 0.65f), new Vector2(1.5f, -1.5f));
            if (onClick != null)
            {
                btn.onClick.AddListener(() =>
                {
                    try { onClick(); }
                    catch (Exception e) { Debug.LogWarning("[DredgeFishing] button click failed: " + e.Message); }
                });
            }
            return btn;
        }
    }

    /// <summary>v3.22.0 通用物品选择弹窗：网格 + 翻页 + 关闭。用于畸变药剂选卵 / 提取机选鱼 / 展示缸选鱼。</summary>
    public sealed class DredgePickUI : MonoBehaviour
    {
        private static DredgePickUI _instance;
        /// <summary>v3.29.2：本帧是否已由选择弹窗消费 Esc；下层标本室据此避免同帧连退两级界面。</summary>
        public static int LastEscFrame = -1;

        private string _title;
        private string _subtitle;
        private string _emptyText;
        private Func<List<GameItem>> _collector;
        private Func<GameItem, string> _label;
        private Func<GameItem, string> _subLabel;
        private Action<GameItem> _onPick;
        private Action _onClose;
        // v3.33.0：可选「额外操作」按钮（例：畸变药剂选择界面的「自己喝下去」）。
        private string _extraLabel;
        private Action _extraAction;

        private RectTransform _gridRoot;
        private Text _pageText;
        private Text _subText;
        private Button _btnPrev;
        private Button _btnNext;
        private float _openedAt;
        private readonly List<GameItem> _items = new List<GameItem>();
        private int _page;

        private const int Cols = 5;
        private const int Rows = 3;
        private const int PageSize = Cols * Rows;

        public static bool IsOpen { get { return _instance != null; } }

        public static void CloseIfAny()
        {
            if (_instance != null)
            {
                try { Destroy(_instance.gameObject); } catch { }
            }
            _instance = null;
        }

        public static void Open(string title, string subtitle, string emptyText, Func<List<GameItem>> collector,
            Func<GameItem, string> label, Func<GameItem, string> subLabel, Action<GameItem> onPick, Action onClose = null,
            string extraLabel = null, Action extraAction = null)
        {
            CloseIfAny();
            try
            {
                float sr;
                Canvas canvas = DredgeUI.CreateCanvas("DredgeFishing PickUI", 28700, out sr);
                DredgePickUI ui = canvas.gameObject.AddComponent<DredgePickUI>();
                ui._title = title ?? ""; ui._subtitle = subtitle ?? ""; ui._emptyText = emptyText ?? "";
                ui._collector = collector; ui._label = label; ui._subLabel = subLabel;
                ui._onPick = onPick; ui._onClose = onClose;
                ui._extraLabel = extraLabel; ui._extraAction = extraAction;
                ui._openedAt = Time.unscaledTime;
                // v3.29.1 修复：先登记实例再构建，异常时 CloseIfAny 才能清理掉半成品 Canvas。
                _instance = ui;
                ui.Build(canvas.transform);
                ui.Reload();
            }
            catch (Exception e)
            {
                Debug.LogWarning("[DredgeFishing] pick UI open failed: " + e.Message);
                CloseIfAny();
            }
        }

        private void OnDestroy()
        {
            if (_instance == this) _instance = null;
        }

        private void Build(Transform root)
        {
            Image bd = DredgeUI.FullBackdrop(root, new Color(0f, 0f, 0f, 0.62f));
            bd.raycastTarget = true;
            // v3.29.2：点击面板外的暗色遮底也能关闭（0.12 秒内忽略，防误触）
            Button bdBtn = bd.gameObject.AddComponent<Button>();
            bdBtn.transition = Selectable.Transition.None;
            bdBtn.onClick.AddListener(OnBackdropClick);
            // v3.30.0：空挂 TreeNodeRender，挡住原版 RenderHandler.RaycastElement 穿透点到下层物品。
            bd.gameObject.AddComponent<TreeNodeRender>();

            Sprite panel = DredgeFishingMod.LoadUiSprite("room_panel.png", new Vector4(22, 22, 22, 22));
            DredgeUI.Img(root, "Panel", 1024f, 620f, 1380f, 900f, panel, Color.white, true).type = Image.Type.Sliced;

            Text title = DredgeUI.Txt(root, "Title", _title, 1024f, 232f, 1200f, 56f, 42, new Color(0.96f, 0.9f, 0.72f, 1f), TextAnchor.MiddleCenter, true);
            DredgeUI.AddShadow(title, new Color(0f, 0f, 0f, 0.6f), new Vector2(2f, -2f));
            _subText = DredgeUI.Txt(root, "Sub", _subtitle, 1024f, 286f, 1240f, 40f, 24, new Color(0.75f, 0.86f, 0.88f, 1f), TextAnchor.MiddleCenter, false, true);

            _gridRoot = DredgeUI.Node(root, "Grid", 1024f, 610f, 1300f, 560f);

            _btnPrev = DredgeUI.MakeButton(root, "Prev", 470f, 950f, 150f, 62f, Loc.T("pick.prev"), () => { if (_page > 0) { _page--; Refresh(); } }, 26);
            _pageText = DredgeUI.Txt(root, "Page", "", 1024f, 950f, 360f, 44f, 28, new Color(0.9f, 0.94f, 0.95f, 1f), TextAnchor.MiddleCenter, true);
            _btnNext = DredgeUI.MakeButton(root, "Next", 1578f, 950f, 150f, 62f, Loc.T("pick.next"), () => { if ((_page + 1) * PageSize < _items.Count) { _page++; Refresh(); } }, 26);
            DredgeUI.MakeButton(root, "Close", 1024f, 1024f, 260f, 66f, Loc.T("ui.close"), Close, 28);
            if (!string.IsNullOrEmpty(_extraLabel))
            {
                Action act = _extraAction;
                DredgeUI.MakeButton(root, "Extra", 680f, 1024f, 420f, 66f, _extraLabel, () =>
                {
                    CloseIfAny();
                    try { if (act != null) act(); } catch (Exception e) { Debug.LogWarning("[DredgeFishing] pick extra action failed: " + e.Message); }
                }, 26);
            }
        }

        private void Update()
        {
            // v3.29.2：Esc 关闭选择弹窗；不触发上层业务回调，也不连带关闭标本室/鱼缸详情。
            if (_instance == this && Input.GetKeyDown(KeyCode.Escape) && Time.unscaledTime - _openedAt >= 0.12f)
            {
                LastEscFrame = Time.frameCount;
                Close();
            }
        }

        private void OnBackdropClick()
        {
            if (Time.unscaledTime - _openedAt < 0.12f) return;
            Close();
        }

        private void Close()
        {
            Action cb = _onClose;
            CloseIfAny();
            try { if (cb != null) cb(); } catch { }
        }

        private void Reload()
        {
            _items.Clear();
            try
            {
                List<GameItem> got = _collector != null ? _collector() : null;
                if (got != null) _items.AddRange(got);
            }
            catch (Exception e) { Debug.LogWarning("[DredgeFishing] pick collect failed: " + e.Message); }
            if (_page * PageSize >= _items.Count) _page = 0;
            Refresh();
        }

        private void Refresh()
        {
            if (_subText != null)
            {
                string sub = _emptyText ?? "";
                if (_items.Count > 0)
                {
                    sub = _subtitle ?? "";
                    try { if (sub.IndexOf('{') >= 0) sub = string.Format(sub, _items.Count); }
                    catch { sub = _subtitle ?? ""; }
                }
                _subText.text = sub;
            }
            if (_gridRoot != null)
            {
                for (int i = _gridRoot.childCount - 1; i >= 0; i--)
                    Destroy(_gridRoot.GetChild(i).gameObject);
            }
            if (_pageText != null) _pageText.text = _items.Count <= PageSize ? Loc.T("pick.count", _items.Count) : Loc.T("pick.page", _page + 1, (_items.Count + PageSize - 1) / PageSize, _items.Count);
            if (_btnPrev != null) _btnPrev.interactable = _page > 0;
            if (_btnNext != null) _btnNext.interactable = (_page + 1) * PageSize < _items.Count;
            if (_items.Count == 0) return;

            float cw = 248f, ch = 170f, gapX = 12f, gapY = 10f;
            float totalW = Cols * cw + (Cols - 1) * gapX;
            float totalH = Rows * ch + (Rows - 1) * gapY;
            int start = _page * PageSize;
            for (int k = 0; k < PageSize; k++)
            {
                int idx = start + k;
                if (idx >= _items.Count) break;
                GameItem it = _items[idx];
                if (it == null) continue;
                int col = k % Cols, row = k / Cols;
                float cx = -totalW * 0.5f + cw * 0.5f + col * (cw + gapX);
                float cy = totalH * 0.5f - ch * 0.5f - row * (ch + gapY);
                RectTransform cell = DredgeUI.Local(_gridRoot, "Cell_" + idx, cx, cy, cw, ch);
                Image bg = cell.gameObject.AddComponent<Image>();
                Sprite rowSp = DredgeFishingMod.LoadUiSprite("room_row.png", new Vector4(14, 14, 14, 14));
                if (rowSp != null) { bg.sprite = rowSp; bg.type = Image.Type.Sliced; }
                bg.color = new Color(0.92f, 0.95f, 1f, 1f);
                bg.raycastTarget = true;
                Button btn = cell.gameObject.AddComponent<Button>();
                btn.targetGraphic = bg;
                try
                {
                    btn.transition = Selectable.Transition.ColorTint;
                    ColorBlock cb = btn.colors;
                    cb.highlightedColor = new Color(1f, 0.94f, 0.72f, 1f);
                    cb.pressedColor = new Color(0.86f, 0.8f, 0.62f, 1f);
                    btn.colors = cb;
                }
                catch { }

                Sprite icon = TideRoomState.ResolveItemIcon(it) ?? TideRoomState.ResolveTankDisplaySprite(ToEntry(it));
                DredgeUI.ImgLocal(cell, "Icon", -cw * 0.5f + 52f, 0f, 88f, 88f, icon, Color.white, true);
                string label = "";
                try { label = _label != null ? _label(it) : it.GetDisplayName(true); } catch { label = it != null ? it.identifier : ""; }
                string sub = "";
                try { sub = _subLabel != null ? _subLabel(it) : ""; } catch { sub = ""; }
                // v3.30.0：文字列整体右移并收窄，与左侧图标留出间距，不再压到图标上。
                Text lt = DredgeUI.TxtLocal(cell, "Label", label ?? "", 44f, 28f, cw - 118f, 58f, 22, new Color(0.96f, 0.93f, 0.82f, 1f), TextAnchor.MiddleLeft, true, true);
                DredgeUI.BestFit(lt, 14, 22);
                Text st = DredgeUI.TxtLocal(cell, "Sub", sub ?? "", 44f, -22f, cw - 118f, 44f, 17, new Color(0.68f, 0.84f, 0.86f, 1f), TextAnchor.MiddleLeft, false, true);
                DredgeUI.BestFit(st, 10, 17);

                GameItem captured = it;
                btn.onClick.AddListener(() =>
                {
                    Action<GameItem> cb2 = _onPick;
                    try { if (cb2 != null) cb2(captured); }
                    catch (Exception e) { Debug.LogWarning("[DredgeFishing] pick callback failed: " + e.Message); }
                    if (_instance == this) Reload();
                });
            }
        }

        private static TankFishEntry ToEntry(GameItem it)
        {
            if (it == null) return null;
            TankFishEntry e = new TankFishEntry();
            e.id = it.identifier; e.useMod = true;
            return e;
        }
    }
}