using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace DredgeFishing
{
    /// <summary>
    /// v3.17.0 银河钓场界面（替代原版 CustomUI 褐色小窗口）：
    ///   · 深海星夜 + 古铜藤壶边框面板；信息卡片化（消耗 / 剩余次数 / 鱼竿鱼箱等级）。
    ///   · 新增「现场回收」：把本次钓场里钓到的鱼按标价现场回收，信用点立即到账。
    /// 手动轮询输入（与 AltarUI / TideRoomUI 一致），1920×1080 设计坐标。
    /// </summary>
    public sealed class GalaxyFishingUI : MonoBehaviour
    {
        private const float DesignW = 1920f, DesignH = 1080f;
        // v3.37.0：面板整体缩到 62%（约 562×374），移到右上方空档；
        // v3.37.1：改为直接锚定画布右上角（锚点与轴心都在右上），右边只留 PanelRightGap 的小缝紧贴屏幕边，
        //   头顶距 88（在右上角信用点 HUD 底边 y≈83 之下）。1920×1080 下实际占位 x≈1244~1914、y 88~534，
        //   仍不压住外出「地面/口袋」褐色窗口（顶边约在 y=541）。
        private const float UiScale = 0.52f;
        private const float PanelRightGap = 8f, PanelTopGap = 88f;
        private const float PanelW = 1080f, PanelH = 720f;
        private const int RecycleRowsPerPage = 5;

        public static bool IsOpen { get; private set; }
        private static GalaxyFishingUI _instance;
        private static float _lastAutoRefresh = -999f;

        private GameObject _root;
        private RectTransform _panel;
        internal static void ShowReelMenu(bool visible)
        {
            if (_instance != null && _instance._panel != null)
                _instance._panel.gameObject.SetActive(visible);
        }
        private RectTransform _recycleRoot;
        private RectTransform _recyclePanel;

        // 主面板动态文本
        private Text _costValue;
        private Text _remainValue;
        private Text _rodTitle, _rodSub, _basketTitle, _basketSub;
        private Text _recycleSummary;
        private UiBtn _castBtn, _recycleBtn, _returnBtn;
        // v3.34.0：主面板右上角 × 已删除（点 × 后 MapUIManager 的 locationPanel 被关掉，
        // 但 Current 仍停在钓场，玩家无法返回当铺而卡死）。返回只走「返回」按钮 / Esc → CloseAndReturn。

        // 回收面板
        private bool _recycleOpen;
        private Text _recycleStatus;
        private Text _recyclePageText;
        private RectTransform _recycleRowsLayer;
        private UiBtn _sellBtn, _selectAllBtn, _recyclePrevBtn, _recycleNextBtn, _recycleCloseBtn;
        private readonly List<RecycleRow> _recycleRows = new List<RecycleRow>();
        private List<GameItem> _sellFish = new List<GameItem>();
        private readonly HashSet<GameItem> _sellPicked = new HashSet<GameItem>();
        private int _sellPage;

        private sealed class UiBtn
        {
            public RectTransform Rect;
            public Image Bg;
            public Text Label;
            public Action Click;
            public bool Enabled = true;
            public bool Hover;
        }

        private sealed class RecycleRow
        {
            public GameItem Item;
            public RectTransform Rect;
            public Image Bg;
            public Image Check;
            public Text Label;
            public Text Sub;
            public Text Price;
        }

        private Sprite _spPanel, _spBtn, _spBtnHover, _spBtnDisabled, _spRow, _spRowHover, _spCheckOff, _spCheckOn;
        private readonly List<UiBtn> _buttons = new List<UiBtn>();

        private static readonly Color Gold = new Color(1f, 0.89f, 0.64f, 1f);
        private static readonly Color LightGold = new Color(1f, 0.95f, 0.83f, 1f);
        private static readonly Color Teal = new Color(0.64f, 0.93f, 0.94f, 1f);
        private static readonly Color Muted = new Color(0.72f, 0.82f, 0.9f, 1f);
        private static readonly Color SoftWhite = new Color(0.92f, 0.96f, 1f, 1f);

        // ------------------------------------------------------------------ open / close

        public static GameObject Open()
        {
            if (_instance != null && _instance._root != null)
            {
                _instance._root.SetActive(true);
                _instance.RefreshAll();
                return _instance._root;
            }
            GameObject go = null;
            try
            {
                EnsureEventSystem();
                go = new GameObject("DredgeFishing Galaxy Fishing UI");
                _pendingRoot = go;
                Canvas canvas = go.AddComponent<Canvas>();
                canvas.renderMode = RenderMode.ScreenSpaceOverlay;
                canvas.sortingOrder = 27000; // 高于当铺 UI，低于收藏室(27500)/展示(32000)
                CanvasScaler scaler = go.AddComponent<CanvasScaler>();
                scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
                scaler.referenceResolution = new Vector2(DesignW, DesignH);
                float aspect = Screen.width / Mathf.Max(1f, (float)Screen.height);
                scaler.matchWidthOrHeight = aspect >= (DesignW / DesignH) ? 1f : 0f;
                go.AddComponent<GraphicRaycaster>();

                GalaxyFishingUI ui = go.AddComponent<GalaxyFishingUI>();
                ui._root = go;
                ui.Build();
                _pendingRoot = null;
                _instance = ui;
                IsOpen = true;
                return go;
            }
            catch (Exception e)
            {
                Debug.LogWarning("[DredgeFishing] galaxy ui open failed: " + e.Message);
                // v3.36.0：构建失败必须把半成品界面销毁（以前会永久残留在场景里，成为别的场景里关不掉的钓鱼菜单）。
                try { if (go != null) Destroy(go); } catch { }
                _pendingRoot = null;
                _instance = null;
                IsOpen = false;
                return null;
            }
        }

        private static GameObject _fallbackGo;
        // v3.36.0：正在构建中的界面根节点。Build() 抛异常时 `_instance` 还没赋值，
        // 以前的 catch 直接 return null，半成品的 Canvas（sortingOrder 27000）就永远留在场景里：
        // 玩家看到的就是「钓鱼菜单在别的场景里一直显示、关不掉」。现在构建失败会立即销毁它。
        private static GameObject _pendingRoot;

        // v3.36.0：银河钓场界面只允许在银河钓场出现。返回当铺 / 去了别的地点 / 读档后
        // MapUIManager.Current 不再是本钓场，界面必须立刻自毁（兜底，杜绝残留）。
        internal static bool IsAtGalaxyLocation()
        {
            try
            {
                MapUIManager map = MapUIManager.Instance;
                return map != null && map.Current != null && map.Current.Id == DredgeFishingMod.LocationId;
            }
            catch { return false; }
        }

        /// <summary>v3.34.0：开界面绝不允许返回 null。美化面板构建失败时退回最小的「返回」面板，
        /// 保证玩家永远有一条回到当铺的路（原版 fallback 的褐色 CustomUI 面板不会再出现）。</summary>
        public static GameObject OpenSafe()
        {
            try
            {
                GameObject go = Open();
                if (go != null) return go;
            }
            catch (Exception e)
            {
                Debug.LogWarning("[DredgeFishing] galaxy ui open (safe) failed: " + e.Message);
            }
            try
            {
                return OpenFallback();
            }
            catch (Exception e)
            {
                Debug.LogWarning("[DredgeFishing] galaxy ui fallback failed: " + e.Message);
                return null;
            }
        }

        private static GameObject OpenFallback()
        {
            if (_fallbackGo != null)
            {
                _fallbackGo.SetActive(true);
                return _fallbackGo;
            }
            EnsureEventSystem();
            GameObject go = new GameObject("DredgeFishing Galaxy Fallback UI");
            Canvas canvas = go.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 27000;
            CanvasScaler scaler = go.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(DesignW, DesignH);
            scaler.matchWidthOrHeight = 0.5f;
            go.AddComponent<GraphicRaycaster>();
            GalaxyFishingFallbackUI fb = go.AddComponent<GalaxyFishingFallbackUI>();
            fb.Build(go.transform);
            _fallbackGo = go;
            return go;
        }

        public static void CloseIfAny()
        {
            // v3.36.0：连同“构建中/构建失败残留”的根节点一起清掉，保证任何情况下都不留界面。
            if (_pendingRoot != null)
            {
                try { Destroy(_pendingRoot); } catch { }
                _pendingRoot = null;
            }
            if (_fallbackGo != null)
            {
                try { Destroy(_fallbackGo); } catch { }
                _fallbackGo = null;
            }
            if (_instance != null)
            {
                try { Destroy(_instance.gameObject); } catch { }
            }
            _instance = null;
            IsOpen = false;
        }

        public static void RefreshIfOpen()
        {
            if (_instance != null && _instance._root != null)
            {
                _lastAutoRefresh = Time.unscaledTime;
                _instance.RefreshAll();
            }
        }

        /// <summary>OnTick 每帧调用：限流到 4 次/秒，避免每帧递归扫描渔获袋与排序造成 GC。</summary>
        public static void TickRefreshIfOpen()
        {
            if (_instance == null || _instance._root == null) return;
            float now = Time.unscaledTime;
            if (now - _lastAutoRefresh < 0.25f) return;
            _lastAutoRefresh = now;
            _instance.RefreshAll();
        }

        private void OnDestroy()
        {
            if (_instance == this)
            {
                _instance = null;
                IsOpen = false;
            }
        }

        private static void EnsureEventSystem()
        {
            try
            {
                if (UnityEngine.Object.FindObjectOfType<UnityEngine.EventSystems.EventSystem>() != null) return;
                GameObject es = new GameObject("EventSystem");
                es.AddComponent<UnityEngine.EventSystems.EventSystem>();
                es.AddComponent<UnityEngine.EventSystems.StandaloneInputModule>();
            }
            catch { }
        }

        // ------------------------------------------------------------------ build

        private void Build()
        {
            _spPanel = DredgeFishingMod.LoadUiSprite("galaxy_panel.png");
            Vector4 btnBorder = new Vector4(28f, 28f, 28f, 28f);
            _spBtn = DredgeFishingMod.LoadUiSprite("galaxy_btn.png", btnBorder);
            _spBtnHover = DredgeFishingMod.LoadUiSprite("galaxy_btn_hover.png", btnBorder);
            _spBtnDisabled = DredgeFishingMod.LoadUiSprite("galaxy_btn_disabled.png", btnBorder);
            _spRow = DredgeFishingMod.LoadUiSprite("room_row.png", new Vector4(14f, 14f, 14f, 14f));
            _spRowHover = DredgeFishingMod.LoadUiSprite("room_row_hover.png", new Vector4(14f, 14f, 14f, 14f));
            _spCheckOff = DredgeFishingMod.LoadUiSprite("galaxy_check_off.png");
            _spCheckOn = DredgeFishingMod.LoadUiSprite("galaxy_check_on.png");

            BuildMainPanel();
            BuildRecyclePanel();
            RefreshAll();
        }

        private void BuildMainPanel()
        {
            _panel = Node(transform, "GalaxyPanel", DesignW * 0.5f, DesignH * 0.5f, PanelW, PanelH);
            // v3.37.1：贴屏幕右上角——锚点和轴心都放右上角，任何宽高比下右边都紧贴屏幕右边。
            _panel.anchorMin = _panel.anchorMax = new Vector2(1f, 1f);
            _panel.pivot = new Vector2(1f, 1f);
            _panel.anchoredPosition = new Vector2(-PanelRightGap, -PanelTopGap);
            // v3.37.0：面板内部仍按 1080×720 设计坐标排版，整体等比缩到 UiScale（约 562×374），同时把字号预先放大补偿。
            _panel.localScale = new Vector3(UiScale, UiScale, 1f);
            Image bg = _panel.gameObject.AddComponent<Image>();
            bg.sprite = _spPanel;
            bg.type = Image.Type.Simple;
            bg.preserveAspect = true;
            bg.color = Color.white;
            bg.raycastTarget = true;

            // Keep the center below the frame's hanging brass ornament.
            Text title = LocalText(_panel, "Title", Loc.T("location.title"), 0f, 198f, 744f, 43f, 39, LightGold, TextAnchor.MiddleCenter, true);
            AddShadow(title, new Color(0f, 0f, 0f, 0.85f), new Vector2(2f, -2f));
            BestFit(title, 22, 39);
            Text sub = LocalText(_panel, "Sub", Loc.T("gf.riskSubtitle"), 0f, 158f, 670f, 30f, 25, Muted, TextAnchor.MiddleCenter, false);
            AddShadow(sub, new Color(0f, 0f, 0f, 0.7f), new Vector2(1.5f, -1.5f));
            BestFit(sub, 15, 25);
            LocalImage(_panel, "HeaderRuleL", -365f, 151f, 38f, 2f, null, new Color(0.75f, 0.60f, 0.34f, 0.72f));
            LocalImage(_panel, "HeaderRuleR", 365f, 151f, 38f, 2f, null, new Color(0.75f, 0.60f, 0.34f, 0.72f));

            // Two tiers of matching inlaid, non-interactive nautical instrument cards.
            RectTransform costCard = InlaidCard(_panel, "CostCard", -205f, 101f, 386f, 78f, Gold);
            Text costLabel = LocalText(costCard, "Label", Loc.T("gf.costLabel"), 0f, 19f, 346f, 29f, 25, Muted, TextAnchor.MiddleCenter, true);
            BestFit(costLabel, 16, 25);
            _costValue = LocalText(costCard, "Value", "", 0f, -15f, 346f, 32f, 31, Gold, TextAnchor.MiddleCenter, true);
            BestFit(_costValue, 17, 31);

            RectTransform remainCard = InlaidCard(_panel, "RemainCard", 205f, 101f, 386f, 78f, Teal);
            Text remainLabel = LocalText(remainCard, "Label", Loc.T("gf.castCountLabel"), 0f, 19f, 346f, 29f, 25, Muted, TextAnchor.MiddleCenter, true);
            BestFit(remainLabel, 16, 25);
            _remainValue = LocalText(remainCard, "Value", "", 0f, -15f, 346f, 32f, 31, Teal, TextAnchor.MiddleCenter, true);
            BestFit(_remainValue, 14, 31);

            RectTransform rodCard = InlaidCard(_panel, "RodCard", -205f, 8f, 386f, 85f, Gold);
            _rodTitle = LocalText(rodCard, "RodTitle", "", 0f, 19f, 346f, 29f, 27, Gold, TextAnchor.MiddleCenter, true);
            _rodSub = LocalText(rodCard, "RodSub", "", 0f, -14f, 354f, 36f, 25, SoftWhite, TextAnchor.MiddleCenter, true);
            BestFit(_rodTitle, 16, 27);
            BestFit(_rodSub, 14, 25);
            RectTransform basketCard = InlaidCard(_panel, "BasketCard", 205f, 8f, 386f, 85f, Teal);
            _basketTitle = LocalText(basketCard, "BasketTitle", "", 0f, 19f, 346f, 29f, 27, Gold, TextAnchor.MiddleCenter, true);
            _basketSub = LocalText(basketCard, "BasketSub", "", 0f, -14f, 354f, 36f, 25, SoftWhite, TextAnchor.MiddleCenter, true);
            BestFit(_basketTitle, 16, 27);
            BestFit(_basketSub, 14, 25);

            _castBtn = AddButton(_panel, "CastBtn", "", 0f, -80f, 640f, 74f, GalaxyFishingLocation.CastFromUI, 36, LightGold);
            _recycleBtn = AddButton(_panel, "RecycleBtn", Loc.T("gf.recycleButton"), -200f, -162f, 396f, 54f, OpenRecycle, 26, Teal);
            _returnBtn = AddButton(_panel, "ReturnBtn", Loc.T("gf.returnButton"), 200f, -162f, 396f, 54f, CloseAndReturn, 26, SoftWhite);

            _recycleSummary = LocalText(_panel, "RecycleSummary", "", 0f, -210f, 800f, 34f, 28, SoftWhite, TextAnchor.MiddleCenter, true);
            BestFit(_recycleSummary, 18, 28);
        }

        // Reuses native UI Images only, no generated bitmap and no per-frame updates.
        // A muted aged-brass bevel plus dark glass, soft top wash and four
        // inset corner brackets echo the existing ornate seafaring frame.
        private static RectTransform InlaidCard(Transform parent, string name, float x, float y, float w, float h, Color accent)
        {
            RectTransform card = LocalNode(parent, name, x, y, w, h);
            Color bronze = new Color(0.40f, 0.32f, 0.18f, 0.95f);
            Color bevel = new Color(0.82f, 0.67f, 0.39f, 0.54f);
            LocalImage(card, "Shadow", 1f, -3f, w, h, null, new Color(0.015f, 0.028f, 0.043f, 0.80f));
            LocalImage(card, "OuterFrame", 0f, 0f, w, h, null, bronze);
            LocalImage(card, "Bevel", 0f, 0f, w - 4f, h - 4f, null, bevel);
            LocalImage(card, "DarkGlass", 0f, 0f, w - 8f, h - 8f, null, new Color(0.038f, 0.092f, 0.137f, 0.98f));
            LocalImage(card, "UpperWash", 0f, h * 0.22f, w - 10f, h * 0.36f, null, new Color(0.15f, 0.26f, 0.29f, 0.16f));
            Color glint = new Color(accent.r, accent.g, accent.b, 0.63f);
            LocalImage(card, "Accent", 0f, h * 0.5f - 4f, 48f, 2f, null, glint);
            for (int i = 0; i < 4; i++)
            {
                float sx = (i & 1) == 0 ? -1f : 1f;
                float sy = (i & 2) == 0 ? -1f : 1f;
                float edgeX = sx * (w * 0.5f - 6f);
                float edgeY = sy * (h * 0.5f - 6f);
                LocalImage(card, "CornerH" + i, edgeX - sx * 9f, edgeY, 18f, 2.5f, null, bevel);
                LocalImage(card, "CornerV" + i, edgeX, edgeY - sy * 7f, 2.5f, 14f, null, bevel);
            }
            return card;
        }

        private void BuildRecyclePanel()
        {
            _recycleRoot = Node(transform, "RecycleRoot", DesignW * 0.5f, DesignH * 0.5f, DesignW, DesignH);
            _recycleRoot.gameObject.SetActive(false);

            Image dim = _recycleRoot.gameObject.AddComponent<Image>();
            dim.color = new Color(0.01f, 0.012f, 0.02f, 0.72f);
            dim.raycastTarget = true;
            // 与祭坛同款：挂空 TreeNodeRender 挡住原版 RenderHandler 的鼠标穿透。
            _recycleRoot.gameObject.AddComponent<TreeNodeRender>();

            _recyclePanel = Node(_recycleRoot, "RecyclePanel", DesignW * 0.5f, DesignH * 0.5f, PanelW, PanelH);
            // v3.38.0：现场回收子弹窗缩至 84%（约 907×605），居中显示；主面板仍保持 52% 贴右上角。
            _recyclePanel.localScale = new Vector3(0.84f, 0.84f, 1f);
            Image bg = _recyclePanel.gameObject.AddComponent<Image>();
            bg.sprite = _spPanel;
            bg.type = Image.Type.Simple;
            bg.preserveAspect = true;
            bg.raycastTarget = true;

            Text title = LocalText(_recyclePanel, "Title", Loc.T("gf.recycleTitle"), -100f, 214f, 440f, 46f, 38, LightGold, TextAnchor.MiddleLeft, true);
            AddShadow(title, new Color(0f, 0f, 0f, 0.85f), new Vector2(2f, -2f));
            Text hint = LocalText(_recyclePanel, "Hint", Loc.T("gf.recycleHint"), -100f, 174f, 580f, 24f, 21, Muted, TextAnchor.MiddleLeft, false);
            AddShadow(hint, new Color(0f, 0f, 0f, 0.7f), new Vector2(1.5f, -1.5f));
            BestFit(hint, 12, 21);
            _recycleStatus = LocalText(_recyclePanel, "Status", "", 120f, 214f, 380f, 32f, 24, Gold, TextAnchor.MiddleRight, true);
            BestFit(_recycleStatus, 12, 24);
            _recycleCloseBtn = AddButton(_recyclePanel, "RecycleCloseX", "×", 364f, 208f, 60f, 60f, CloseRecycle, 36, LightGold);

            _recycleRowsLayer = LocalNode(_recyclePanel, "Rows", 0f, 0f, PanelW, PanelH);

            _recyclePrevBtn = AddButton(_recyclePanel, "RecyclePrev", Loc.T("altar.prev"), -340f, -216f, 110f, 46f, () => { if (_sellPage > 0) { _sellPage--; RefreshRecycle(); } }, 22, SoftWhite);
            _recyclePageText = LocalText(_recyclePanel, "RecyclePage", "", -222f, -216f, 116f, 30f, 22, SoftWhite, TextAnchor.MiddleCenter, false);
            _recycleNextBtn = AddButton(_recyclePanel, "RecycleNext", Loc.T("altar.next"), -108f, -216f, 110f, 46f, () => { _sellPage++; RefreshRecycle(); }, 22, SoftWhite);
            _selectAllBtn = AddButton(_recyclePanel, "RecycleAllBtn", "", 40f, -216f, 170f, 46f, ToggleSelectAll, 22, Teal);
            _sellBtn = AddButton(_recyclePanel, "RecycleSellBtn", "", 265f, -216f, 270f, 46f, SellPicked, 24, LightGold);
            _sellBtn.Label.resizeTextForBestFit = true;
            _sellBtn.Label.resizeTextMinSize = 12;
            _sellBtn.Label.resizeTextMaxSize = 24;
        }

        private UiBtn AddButton(Transform parent, string name, string label, float lx, float ly, float w, float h, Action click, int fontSize, Color textColor)
        {
            RectTransform rt = LocalNode(parent, name, lx, ly, w, h);
            Image bg = rt.gameObject.AddComponent<Image>();
            bg.sprite = _spBtn;
            bg.type = Image.Type.Sliced;
            bg.raycastTarget = false;
            Text t = LocalText(rt, "Label", label, 0f, 0f, w - 26f, h - 8f, fontSize, textColor, TextAnchor.MiddleCenter, true);
            t.resizeTextForBestFit = true;
            t.resizeTextMinSize = 12;
            t.resizeTextMaxSize = fontSize;
            AddShadow(t, new Color(0f, 0f, 0f, 0.75f), new Vector2(1.5f, -1.5f));
            UiBtn b = new UiBtn { Rect = rt, Bg = bg, Label = t, Click = click };
            _buttons.Add(b);
            return b;
        }

        private static void BestFit(Text t, int min, int max)
        {
            if (t == null) return;
            t.resizeTextForBestFit = true;
            t.resizeTextMinSize = min;
            t.resizeTextMaxSize = max;
            t.verticalOverflow = VerticalWrapMode.Truncate;
            t.horizontalOverflow = HorizontalWrapMode.Wrap;
        }

        private static void AddShadow(Text t, Color color, Vector2 dist)
        {
            if (t == null) return;
            try
            {
                Shadow sh = t.gameObject.AddComponent<Shadow>();
                sh.effectColor = color;
                sh.effectDistance = dist;
            }
            catch { }
        }

        // ------------------------------------------------------------------ layout helpers

        private static RectTransform Node(Transform parent, string name, float cx, float cy, float w, float h)
        {
            GameObject go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            RectTransform rt = go.GetComponent<RectTransform>();
            rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = new Vector2(cx - DesignW * 0.5f, DesignH * 0.5f - cy);
            rt.sizeDelta = new Vector2(w, h);
            return rt;
        }

        private static RectTransform LocalNode(Transform parent, string name, float lx, float ly, float w, float h)
        {
            RectTransform rt = Node(parent, name, DesignW * 0.5f, DesignH * 0.5f, w, h);
            rt.anchoredPosition = new Vector2(lx, ly);
            return rt;
        }

        private static Image LocalImage(Transform parent, string name, float lx, float ly, float w, float h, Sprite sprite, Color color)
        {
            RectTransform rt = LocalNode(parent, name, lx, ly, w, h);
            Image img = rt.gameObject.AddComponent<Image>();
            img.sprite = sprite;
            img.color = color;
            img.raycastTarget = false;
            return img;
        }

        private static Text LocalText(Transform parent, string name, string text, float lx, float ly, float w, float h, int size, Color color, TextAnchor anchor, bool bold)
        {
            RectTransform rt = LocalNode(parent, name, lx, ly, w, h);
            Text t = rt.gameObject.AddComponent<Text>();
            t.text = text;
            t.font = Loc.UiFont();
            t.fontSize = size;
            t.color = color;
            t.alignment = anchor;
            t.supportRichText = false;
            t.raycastTarget = false;
            t.horizontalOverflow = HorizontalWrapMode.Overflow;
            t.verticalOverflow = VerticalWrapMode.Overflow;
            if (bold) t.fontStyle = FontStyle.Bold;
            return t;
        }

        private static bool Contains(RectTransform rt, Vector2 mouse)
        {
            return rt != null && RectTransformUtility.RectangleContainsScreenPoint(rt, mouse, null);
        }

        // ------------------------------------------------------------------ data / refresh

        private static long SafePrice(GameItem it)
        {
            try { return Math.Max(0L, it.unitValue); } catch { return 0L; }
        }

        // v3.43.2：现场回收只按标价 80% 结算（少 20%）；带回当铺后按正常标价出售。
        private static long RecyclePrice(GameItem it)
        {
            long value = SafePrice(it);
            return value <= 0 ? 0L : (value * 80L) / 100L;
        }

        private static string SafeName(GameItem it)
        {
            try { return it.GetDisplayName(true) ?? ""; } catch { return it != null ? it.identifier : ""; }
        }

        private static int SafeGrade(GameItem it)
        {
            try
            {
                int g = DredgeFishingMod.GradeForItem(it);
                if (g < 0) g = 0;
                return Mathf.Clamp(g, 0, 7);
            }
            catch { return 0; }
        }

        /// <summary>
        /// v3.45.2：容器物品（海底宝箱、上锁容器、背包 / 鱼箱等有 contentWindow 的物品）内部的东西
        /// 不属于「外出渔获袋里可直接现场回收的鱼」，扫描时必须止步于容器，绝不把未开箱的鱼算进来。
        /// </summary>
        private static bool IsRecycleContainer(GameItem it)
        {
            if (it == null) return false;
            try
            {
                if (SeaChests.IsSeaChest(it)) return true;
                if (it.IsTag("LOCKED_CONTAINER_TAG") || it.IsTag("CONTAINER_TAG") || it.IsTag("BACKPACK_TAG")) return true;
                if (it.contentWindow != null) return true;
            }
            catch { }
            return false;
        }

        private static bool IsInsideRecycleContainer(GameItem it, GameInventory stopAt)
        {
            try
            {
                GameInventory inv = it != null ? it.parentInventory : null;
                int guard = 0;
                while (inv != null && guard++ < 64)
                {
                    if (ReferenceEquals(inv, stopAt)) return false;
                    GameItem owner = null;
                    try { owner = inv.GetParentItem(); } catch { owner = null; }
                    if (owner == null) return false;
                    if (IsRecycleContainer(owner)) return true;
                    inv = owner.parentInventory;
                }
            }
            catch { }
            return false;
        }

        /// <summary>本次银河钓场行程里钓到、仍放在外出渔获袋（afterhourInventory）里的活鱼 / 鱼获。</summary>
        private static bool IsRecycleEgg(GameItem item)
        {
            if (item == null) return false;
            try
            {
                var info=DredgeFishingMod.FindRoeInfo(item.identifier);
                if (info != null) return !info.IsFry;
                return TechTankAquaculture.IsRoe(item);
            }
            catch { return false; }
        }

        private static List<GameItem> CollectRecycleFish()
        {
            List<GameItem> list = new List<GameItem>();
            try
            {
                EmporiumEntry emp = EmporiumEntry.Instance;
                if (emp == null || emp.afterhourInventory == null) return list;
                // 第三参 passthrough：遇到宝箱/容器/背包就停止向下递归，只扫描直接摆在渔获袋里的鱼。
                List<GameItem> all = GraphUtils.FindAllChildrenType<GameItem>(
                    emp.afterhourInventory, null, c => !IsRecycleContainer(c));
                if (all == null) return list;
                for (int i = 0; i < all.Count; i++)
                {
                    GameItem it = all[i];
                    if (it == null) continue;
                    try
                    {
                        bool egg=IsRecycleEgg(it);
                        if (!egg && (!AquacultureHelper.IsFish(it) || AquacultureHelper.IsGroup(it) ||
                            it.IsTag("DREDGE_ROE_TAG"))) continue;
                        if (it.IsTag("FISH_CARCASS_TAG")) continue;
                        if (it.parentInventory == null) continue;
                        // 双保险：任何在容器/宝箱内部的鱼都不进入现场回收列表。
                        if (IsInsideRecycleContainer(it, emp.afterhourInventory)) continue;
                        list.Add(it);
                    }
                    catch { }
                }
            }
            catch { }
            list.Sort((a, b) =>
            {
                long va = SafePrice(a), vb = SafePrice(b);
                int c = vb.CompareTo(va);
                if (c != 0) return c;
                return string.CompareOrdinal(SafeName(a), SafeName(b));
            });
            return list;
        }

        private static long TotalOf(List<GameItem> list)
        {
            long total = 0L;
            if (list == null) return 0L;
            for (int i = 0; i < list.Count; i++) total += RecyclePrice(list[i]);
            return total;
        }

        private void RefreshAll()
        {
            if (_root == null) return;
            try
            {
                int cost = GalaxyFishingLocation.CurrentCastCost;
                int castsToday = TideRoomState.FishCastsToday;
                bool over = castsToday >= FishingRiskRules.SanityFreeCasts;
                bool wounded = GalaxyFishingLocation.CastBlockedByWound;
                bool noSanity = GalaxyFishingLocation.CastBlockedBySanity;
                int rod = FishingTools.RodLevel;
                int basket = FishingTools.BasketLevel;
                int pearlBonus = TideRoomState.IsActive("pearl") ? 4 : 0;
                int pipeBonus = TideRoomState.IsActive("pipe") ? 3 : 0;
                int largeBonus = FishingTools.FishBonusPercent(rod) + pearlBonus + pipeBonus;
                int rareBonus = FishingTools.FishBonusPercent(basket) + pipeBonus;

                if (_costValue != null) _costValue.text = Loc.T("gf.costValue", cost);
                if (_remainValue != null)
                {
                    _remainValue.text = Loc.T(over ? "gf.castCountOver" : "gf.castCountValue", castsToday);
                    _remainValue.color = over ? LightGold : Teal;
                }
                if (_rodTitle != null) _rodTitle.text = Loc.T("gf.rodTitle", rod);
                if (_rodSub != null) _rodSub.text = Loc.T("gf.rodSub", largeBonus) + " · " + Loc.T("gf.chestBonus", SeaChests.EquipmentChestBonusPercent(rod, 0));
                if (_basketTitle != null) _basketTitle.text = Loc.T("gf.basketTitle", basket);
                if (_basketSub != null) _basketSub.text = Loc.T("gf.basketSub", rareBonus) + " · " + Loc.T("gf.chestBonus", SeaChests.EquipmentChestBonusPercent(0, basket));
                if (_castBtn != null && _castBtn.Label != null)
                {
                    _castBtn.Enabled = !wounded && !noSanity;
                    _castBtn.Label.text = wounded ? Loc.T("gf.woundBtn") :
                        noSanity ? Loc.T("gf.sanityBtn") : Loc.T("gf.castButton", cost);
                    BestFit(_castBtn.Label, 16, 36);
                }

                List<GameItem> fish = CollectRecycleFish();
                int count = fish.Count;
                long total = TotalOf(fish);
                if (_recycleSummary != null)
                    _recycleSummary.text = count > 0 ? Loc.T("gf.recycleSummary", count, total) : Loc.T("gf.recycleSummaryEmpty");
                if (_recycleBtn != null && _recycleBtn.Label != null)
                    _recycleBtn.Label.text = count > 0 ? Loc.T("gf.recycleButtonN", count) : Loc.T("gf.recycleButton");
                if (_recycleOpen) RefreshRecycle();
            }
            catch (Exception e)
            {
                Debug.LogWarning("[DredgeFishing] galaxy ui refresh failed: " + e.Message);
            }
        }

        // ------------------------------------------------------------------ actions

        private static void CloseAndReturn()
        {
            try
            {
                if (IsAtGalaxyLocation())
                {
                    MapUIManager.Instance.Return();
                    return;
                }
                // v3.36.0：Current 已经不是银河钓场（界面残留/异常状态）：点「返回」或 Esc 直接自毁，绝不把玩家卡在界面里。
                CloseIfAny();
            }
            catch { }
        }

        private void OpenRecycle()
        {
            List<GameItem> fish = CollectRecycleFish();
            if (fish.Count == 0)
            {
                try { StoreUIManager.Instance.Notify(Loc.T("gf.recycleNone")); } catch { }
                return;
            }
            _recycleOpen = true;
            _sellPage = 0;
            _sellPicked.Clear();
            if (_recycleRoot != null) _recycleRoot.gameObject.SetActive(true);
            RefreshRecycle();
        }

        private void CloseRecycle()
        {
            _recycleOpen = false;
            _sellPicked.Clear();
            if (_recycleRoot != null) _recycleRoot.gameObject.SetActive(false);
            RefreshAll();
        }

        private void ToggleSelectAll()
        {
            bool allSelected = _sellFish.Count > 0;
            for (int i = 0; i < _sellFish.Count && allSelected; i++)
                if (!_sellPicked.Contains(_sellFish[i])) allSelected = false;
            _sellPicked.Clear();
            if (!allSelected)
                for (int i = 0; i < _sellFish.Count; i++) _sellPicked.Add(_sellFish[i]);
            RefreshRecycle();
        }

        private void ToggleRecycleRow(RecycleRow row)
        {
            if (row == null || row.Item == null) return;
            if (_sellPicked.Contains(row.Item)) _sellPicked.Remove(row.Item);
            else _sellPicked.Add(row.Item);
            RefreshRecycle();
        }

        private void RefreshRecycle()
        {
            if (_recycleRoot == null) return;
            _recycleRows.Clear();
            if (_recycleRowsLayer != null)
            {
                for (int i = _recycleRowsLayer.childCount - 1; i >= 0; i--)
                {
                    Transform ch = _recycleRowsLayer.GetChild(i);
                    if (ch != null) Destroy(ch.gameObject);
                }
            }
            _sellFish = CollectRecycleFish();
            // 钓获袋里已经卖掉的 / 被挪走的鱼从选中集合里剔除
            if (_sellPicked.Count > 0)
            {
                List<GameItem> drop = null;
                foreach (GameItem g in _sellPicked)
                    if (g == null || g.parentInventory == null || !_sellFish.Contains(g))
                    {
                        if (drop == null) drop = new List<GameItem>();
                        drop.Add(g);
                    }
                if (drop != null) for (int k = 0; k < drop.Count; k++) _sellPicked.Remove(drop[k]);
            }

            int pages = Mathf.Max(1, (_sellFish.Count + RecycleRowsPerPage - 1) / RecycleRowsPerPage);
            _sellPage = Mathf.Clamp(_sellPage, 0, pages - 1);

            if (_sellFish.Count == 0)
            {
                LocalText(_recycleRowsLayer, "Empty", Loc.T("gf.recycleEmpty"), 0f, 20f, 760f, 60f, 28, Muted, TextAnchor.MiddleCenter, false);
            }

            int start = _sellPage * RecycleRowsPerPage;
            for (int i = 0; i < RecycleRowsPerPage; i++)
            {
                int idx = start + i;
                if (idx >= _sellFish.Count) break;
                GameItem fish = _sellFish[idx];
                bool sel = _sellPicked.Contains(fish);
                float cy = 122f - i * 68f;
                RectTransform row = LocalNode(_recycleRowsLayer, "Row_" + i, 0f, cy, 800f, 64f);
                Image bg = row.gameObject.AddComponent<Image>();
                bg.sprite = sel ? _spRowHover : _spRow;
                bg.type = Image.Type.Sliced;
                bg.color = sel ? new Color(1f, 0.97f, 0.88f, 1f) : new Color(1f, 1f, 1f, 0.96f);
                bg.raycastTarget = false;

                Image check = LocalImage(row, "Check", -364f, 0f, 32f, 32f, sel ? _spCheckOn : _spCheckOff, Color.white);
                check.preserveAspect = true;

                Sprite sp = TideRoomState.ResolveItemIcon(fish);
                Image icon = LocalImage(row, "Icon", -318f, 0f, 60f, 60f, sp, sp != null ? Color.white : new Color(1f, 1f, 1f, 0.25f));
                icon.preserveAspect = true;

                int grade = SafeGrade(fish);
                Text name = LocalText(row, "Name", SafeName(fish), -104f, 12f, 360f, 30f, 26, LightGold, TextAnchor.MiddleLeft, true);
                string meta;
                float cm = DredgeFishingMod.GetFloatTag(fish, "DREDGE_CM_TAG", 0f);
                if (IsRecycleEgg(fish))
                    meta = Loc.T(TechTankAquaculture.IsFertilizedRoe(fish) || DredgeFishingMod.IsRoeFertilized(fish)
                        ? "gf.recycleRoeFert" : "gf.recycleRoeUnfert");
                else if (cm > 0.05f) meta = Loc.T("gf.recycleMetaCm", Loc.GradeName(grade), cm.ToString("0.0"));
                else meta = Loc.T("gf.recycleMeta", Loc.GradeName(grade));
                Text sub = LocalText(row, "Sub", meta, -104f, -14f, 360f, 24f, 20, Muted, TextAnchor.MiddleLeft, false);
                Text price = LocalText(row, "Price", Loc.T("gf.priceText", RecyclePrice(fish)), 290f, 0f, 200f, 32f, 26, Gold, TextAnchor.MiddleRight, true);
                BestFit(name, 14, 26); BestFit(sub, 12, 20); BestFit(price, 14, 26);

                _recycleRows.Add(new RecycleRow { Item = fish, Rect = row, Bg = bg, Check = check, Label = name, Sub = sub, Price = price });
            }

            int selCount = 0;
            long selTotal = 0L;
            for (int i = 0; i < _sellFish.Count; i++)
                if (_sellPicked.Contains(_sellFish[i])) { selCount++; selTotal += RecyclePrice(_sellFish[i]); }
            if (_recyclePageText != null) _recyclePageText.text = Loc.T("altar.page", _sellPage + 1, pages);
            if (_recycleStatus != null) _recycleStatus.text = Loc.T("gf.recycleStatus", selCount, selTotal);
            if (_recyclePrevBtn != null) _recyclePrevBtn.Enabled = _sellPage > 0;
            if (_recycleNextBtn != null) _recycleNextBtn.Enabled = _sellPage < pages - 1;
            if (_selectAllBtn != null)
            {
                bool allSelected = _sellFish.Count > 0;
                for (int i = 0; i < _sellFish.Count && allSelected; i++)
                    if (!_sellPicked.Contains(_sellFish[i])) allSelected = false;
                _selectAllBtn.Enabled = _sellFish.Count > 0;
                if (_selectAllBtn.Label != null) _selectAllBtn.Label.text = allSelected ? Loc.T("gf.recycleUnselectAll") : Loc.T("gf.recycleSelectAll");
            }
            if (_sellBtn != null)
            {
                _sellBtn.Enabled = selCount > 0;
                if (_sellBtn.Label != null) _sellBtn.Label.text = selCount > 0 ? Loc.T("gf.recycleSell", selCount, selTotal) : Loc.T("gf.recycleSellNone");
            }
        }

        private void SellPicked()
        {
            if (_sellPicked.Count == 0) { try { StoreUIManager.Instance.Notify(Loc.T("gf.recycleNoneSelected")); } catch { } return; }
            int count = 0;
            long total = 0L;
            List<GameItem> targets = new List<GameItem>();
            // Revalidate immediately before selling, so moving a selection into
            // a protected chest/backpack cannot bypass the existing container boundary.
            var eligible=new HashSet<GameItem>(CollectRecycleFish());
            for (int i = 0; i < _sellFish.Count; i++)
                if (_sellFish[i] != null && _sellPicked.Contains(_sellFish[i]) && eligible.Contains(_sellFish[i]))
                    targets.Add(_sellFish[i]);
            FishAchievements.Trophy bestFish = default;
            int bestPaid = 0;
            long saleIncome = 0;
            int recycledEggs = 0;
            for (int i = 0; i < targets.Count; i++)
            {
                GameItem fish = targets[i];
                if (fish == null || fish.parentInventory == null) continue;
                long price = RecyclePrice(fish);
                bool isEgg = IsRecycleEgg(fish);
                var specimen = isEgg ? default(FishAchievements.Trophy) : FishAchievements.Trophy.Capture(fish);
                try
                {
                    GeneralHelper.SetItemOwned(fish, false);
                    fish.Destroy();
                }
                catch { continue; }
                count++;
                int paid = (int)Math.Min(price, Math.Max(0L, 2000000000L-total));
                if (isEgg && paid > 0) recycledEggs++;
                if (specimen.Id != null)
                {
                    saleIncome += paid;
                    if (paid > bestPaid) { bestPaid=paid; bestFish=specimen; }
                }
                total += price;
            }
            if (count > 0)
            {
                try { if (PlayerStore.Instance != null)
                {
                    PlayerStore.Instance.playerCash += (int)Math.Min(2000000000L, total);
                    FishAchievements.RecordSale(saleIncome,bestPaid,bestFish);
                    FishAchievements.OnModernEggsRecycled(recycledEggs);
                } } catch { }
                try { AudioManager.Instance.Play2("click_vintage"); } catch { }
                try { StoreUIManager.Instance.Notify(Loc.T("gf.recycleToast", count, total)); } catch { }
                try { AutosaveHelper.BeginSave(); } catch { }
            }
            _sellPicked.Clear();
            RefreshAll();
            if (_recycleOpen)
            {
                if (CollectRecycleFish().Count == 0)
                {
                    CloseRecycle();
                }
                else
                {
                    RefreshRecycle();
                }
            }
            GalaxyFishingLocation.NotifyCreditChanged();
        }

        // ------------------------------------------------------------------ update

        private RectTransform dragging;
        private Vector2 grab;
        private bool HandleDrag(Vector2 mouse, bool down)
        {
            RectTransform panel = _recycleOpen ? _recyclePanel : _panel;
            if (panel == null) return false;
            RectTransform parent = (RectTransform)panel.parent;
            if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(parent, mouse, null, out Vector2 point)) return false;
            if (down)
            {
                dragging = null;
                if (RectTransformUtility.ScreenPointToLocalPointInRectangle(panel, mouse, null, out Vector2 local))
                {
                    Vector2 p = local - panel.rect.center;
                    if (p.y >= 160f && p.y <= 280f && Mathf.Abs(p.x) <= 421f &&
                        (!_recycleOpen || !Contains(_recycleCloseBtn.Rect,mouse)))
                    {
                        dragging = panel;
                        grab = point - (Vector2)panel.localPosition;
                    }
                }
            }
            bool active = dragging == panel;
            if (active && !Input.GetMouseButton(0)) dragging = null;
            Vector2 offset = Vector2.Scale(panel.rect.center, (Vector2)panel.localScale);
            Vector2 center = (active ? point-grab : (Vector2)panel.localPosition) + offset;
            Vector2 limit = Vector2.Max(Vector2.zero,(parent.rect.size - Vector2.Scale(panel.rect.size,(Vector2)panel.localScale))*.5f);
            Vector2 origin = parent.rect.center;
            center.x = Mathf.Clamp(center.x,origin.x-limit.x,origin.x+limit.x);
            center.y = Mathf.Clamp(center.y,origin.y-limit.y,origin.y+limit.y);
            panel.localPosition = center-offset;
            return active;
        }

        private void Update()
        {
            try
            {
                // v3.36.0：界面只在银河钓场显示。玩家一旦回到当铺 / 去了别的地点（MapUIManager.Current 不再是本钓场），
                // 立即整体销毁，杜绝「外出后别的场景里还挂着钓鱼菜单、按返回也没反应」。
                if (!IsAtGalaxyLocation())
                {
                    CloseIfAny();
                    return;
                }
                if (ReelGame.Blocks || AltarUI.BlocksGalaxy || FishExtraRuntime.BackConsumed) { dragging = null; return; }
                if (Input.GetKeyDown(KeyCode.Escape))
                {
                    dragging = null;
                    if (_recycleOpen) CloseRecycle();
                    else CloseAndReturn();
                    return;
                }
                Vector2 mouse = Input.mousePosition;
                bool down = Input.GetMouseButtonDown(0);
                if (HandleDrag(mouse,down)) return;

                for (int i = 0; i < _buttons.Count; i++)
                {
                    UiBtn b = _buttons[i];
                    if (b.Rect == null || !b.Rect.gameObject.activeInHierarchy) continue;
                    bool hov = Contains(b.Rect, mouse);
                    b.Hover = hov;
                    if (b.Bg != null) b.Bg.sprite = b.Enabled ? (hov ? _spBtnHover : _spBtn) : _spBtnDisabled;
                }

                if (_recycleOpen)
                {
                    for (int i = 0; i < _recycleRows.Count; i++)
                    {
                        RecycleRow r = _recycleRows[i];
                        if (r.Rect == null || r.Bg == null) continue;
                        bool hov = Contains(r.Rect, mouse);
                        bool sel = r.Item != null && _sellPicked.Contains(r.Item);
                        r.Bg.sprite = (hov || sel) ? _spRowHover : _spRow;
                        r.Bg.color = sel ? new Color(1f, 0.97f, 0.88f, 1f) : new Color(1f, 1f, 1f, 0.96f);
                    }
                    if (down)
                    {
                        for (int i = 0; i < _recycleRows.Count; i++)
                        {
                            if (Contains(_recycleRows[i].Rect, mouse)) { PlayClick(); ToggleRecycleRow(_recycleRows[i]); return; }
                        }
                        for (int i = 0; i < _buttons.Count; i++)
                        {
                            UiBtn b = _buttons[i];
                            if (b.Rect == null || !b.Rect.gameObject.activeInHierarchy) continue;
                            if (!b.Rect.IsChildOf(_recycleRoot)) continue;
                            if (!Contains(b.Rect, mouse)) continue;
                            if (b.Enabled && b.Click != null) { PlayClick(); b.Click(); }
                            return;
                        }
                    }
                    return;
                }

                if (down)
                {
                    for (int i = 0; i < _buttons.Count; i++)
                    {
                        UiBtn b = _buttons[i];
                        if (b.Rect == null || !b.Rect.gameObject.activeInHierarchy) continue;
                        if (b.Rect.IsChildOf(_recycleRoot)) continue;
                        if (!Contains(b.Rect, mouse)) continue;
                        if (b.Enabled && b.Click != null) { PlayClick(); b.Click(); }
                        return;
                    }
                }
            }
            catch (Exception e)
            {
                Debug.LogWarning("[DredgeFishing] galaxy ui update failed: " + e.Message);
            }
        }

        private static void PlayClick()
        {
            try { AudioManager.Instance.Play2("click_vintage"); } catch { }
        }
    }

    /// <summary>v3.34.0 兜底面板：只在美化面板构建失败时出现，只保留标题与「返回」按钮（+Esc）。</summary>
    public sealed class GalaxyFishingFallbackUI : MonoBehaviour
    {
        private RectTransform _returnRect;
        private Image _returnBg;
        private Sprite _btn, _btnHover;

        public void Build(Transform root)
        {
            _btn = DredgeFishingMod.LoadUiSprite("galaxy_btn.png", new Vector4(28f, 28f, 28f, 28f));
            _btnHover = DredgeFishingMod.LoadUiSprite("galaxy_btn_hover.png", new Vector4(28f, 28f, 28f, 28f));

            GameObject bg = new GameObject("Dim", typeof(RectTransform), typeof(Image));
            bg.transform.SetParent(root, false);
            RectTransform brt = bg.GetComponent<RectTransform>();
            brt.anchorMin = Vector2.zero; brt.anchorMax = Vector2.one;
            brt.offsetMin = Vector2.zero; brt.offsetMax = Vector2.zero;
            Image bimg = bg.GetComponent<Image>();
            bimg.color = new Color(0.02f, 0.03f, 0.05f, 0.55f);
            bimg.raycastTarget = true;

            GameObject titleGo = new GameObject("Title", typeof(RectTransform));
            titleGo.transform.SetParent(root, false);
            RectTransform trt = titleGo.GetComponent<RectTransform>();
            trt.anchorMin = trt.anchorMax = new Vector2(0.5f, 0.5f);
            trt.pivot = new Vector2(0.5f, 0.5f);
            trt.anchoredPosition = new Vector2(0f, 80f);
            trt.sizeDelta = new Vector2(800f, 60f);
            Text t = titleGo.AddComponent<Text>();
            t.text = Loc.T("location.title");
            t.font = Loc.UiFont();
            t.fontSize = 40;
            t.alignment = TextAnchor.MiddleCenter;
            t.color = new Color(1f, 0.89f, 0.64f, 1f);
            t.fontStyle = FontStyle.Bold;
            t.raycastTarget = false;
            t.supportRichText = false;
            t.horizontalOverflow = HorizontalWrapMode.Overflow;
            t.verticalOverflow = VerticalWrapMode.Overflow;

            GameObject btnGo = new GameObject("ReturnBtn", typeof(RectTransform), typeof(Image));
            btnGo.transform.SetParent(root, false);
            _returnRect = btnGo.GetComponent<RectTransform>();
            _returnRect.anchorMin = _returnRect.anchorMax = new Vector2(0.5f, 0.5f);
            _returnRect.pivot = new Vector2(0.5f, 0.5f);
            _returnRect.anchoredPosition = new Vector2(0f, -40f);
            _returnRect.sizeDelta = new Vector2(360f, 64f);
            _returnBg = btnGo.GetComponent<Image>();
            _returnBg.sprite = _btn;
            _returnBg.type = Image.Type.Sliced;
            _returnBg.raycastTarget = true;

            GameObject labelGo = new GameObject("Label", typeof(RectTransform));
            labelGo.transform.SetParent(btnGo.transform, false);
            RectTransform lrt = labelGo.GetComponent<RectTransform>();
            lrt.anchorMin = Vector2.zero; lrt.anchorMax = Vector2.one;
            lrt.offsetMin = Vector2.zero; lrt.offsetMax = Vector2.zero;
            Text lt = labelGo.AddComponent<Text>();
            lt.text = Loc.T("gf.returnButton");
            lt.font = Loc.UiFont();
            lt.fontSize = 24;
            lt.alignment = TextAnchor.MiddleCenter;
            lt.color = new Color(1f, 0.95f, 0.83f, 1f);
            lt.fontStyle = FontStyle.Bold;
            lt.raycastTarget = false;
            lt.supportRichText = false;
            lt.horizontalOverflow = HorizontalWrapMode.Overflow;
            lt.verticalOverflow = VerticalWrapMode.Overflow;
        }

        private void Update()
        {
            try
            {
                if (!GalaxyFishingUI.IsAtGalaxyLocation())
                {
                    GalaxyFishingUI.CloseIfAny();
                    return;
                }
                if (ReelGame.Blocks || AltarUI.BlocksGalaxy || FishExtraRuntime.BackConsumed || _returnRect == null) return;
                Vector2 mouse = Input.mousePosition;
                bool hov = RectTransformUtility.RectangleContainsScreenPoint(_returnRect, mouse, null);
                if (_returnBg != null && _btn != null) _returnBg.sprite = (hov && _btnHover != null) ? _btnHover : _btn;
                bool esc = Input.GetKeyDown(KeyCode.Escape);
                if ((Input.GetMouseButtonDown(0) && hov) || esc)
                {
                    MapUIManager map = MapUIManager.Instance;
                    if (map != null && map.Current != null && map.Current.Id == DredgeFishingMod.LocationId) map.Return();
                }
            }
            catch { }
        }
    }
}