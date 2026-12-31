using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace DredgeFishing
{
    /// <summary>
    /// v3.11.0 石祭坛界面：左侧 3×3 祭品格，右侧竖形献祭进度条与祝福信息；
    /// 献祭后鱼消失 → 鱼骨头 + 献祭值 + 低概率线索纸条；进度满可求取随机祝福。
    /// 2048×1152 设计坐标，手动输入（与 TideRoomUI 一致）。
    /// </summary>
    public sealed class AltarUI : MonoBehaviour
    {
        private const float DesignW = 2048f, DesignH = 1152f;
        private const float BoardSize = 412f;
        private const float CellPitch = BoardSize / 3f;
        private const float GridX0 = 545f, GridY0 = 318f;
        private RectTransform[,] _cellRects;
        private Image _cellHover;
        private int _pickCellX = -1, _pickCellY = -1;

        public static bool IsOpen { get; private set; }
        private static int closedFrame = -1;
        internal static bool BlocksGalaxy => IsOpen || BlessingCardUI.IsOpen || closedFrame == Time.frameCount;
        private static AltarUI _instance;

        private sealed class Staged
        {
            public GameItem Item;
            public int Gx, Gy, Gw, Gh;
            public Image Img;
            public RectTransform Rt;
        }

        private sealed class UiBtn
        {
            public RectTransform Rect;
            public Image Bg;
            public Text Label;
            public Action Click;
            public bool Enabled = true;
            public bool Hover;
            public bool Primary;
        }

        private sealed class PickRow
        {
            public GameItem Item;
            public RectTransform Rect;
            public Image Icon;
            public Text Label;
            public Text Sub;
            public Image Bg;
        }

        private Canvas _canvas;
        private RectTransform _panel;
        private RectTransform _gridLayer;
        private RectTransform _pickerRoot;
        private RectTransform _pickRowsLayer;
        private Image _barFill;
        private Text _pointsText;
        private Text _totalText;
        private Text _blessText;
        private Text _blessDesc;
        // v3.11.26：多条祝福并存时，在右栏BlessList容器里动态排成「名称 + 说明」列表
        private RectTransform _blessList;
        private readonly List<GameObject> _blessRows = new List<GameObject>();
        private const float BlessListTop = 534f, BlessListBottom = 740f, BlessListW = 424f;
        private Text _toastText;
        private float _toastUntil;

        private Sprite _spPanel, _spBoard, _spHover, _spBarFrame, _spBarFill, _spBtn, _spBtnHover, _spBtnDisabled;
        private Sprite _spRow, _spRowHover, _spTip, _spCheckOff, _spCheckOn;
        private Vector2 _openMouse;
        private bool _hoverArmed;
        private readonly List<Staged> _staged = new List<Staged>();
        private readonly List<GameObject> _iconRoots = new List<GameObject>();
        private readonly List<UiBtn> _buttons = new List<UiBtn>();
        private readonly List<PickRow> _pickRows = new List<PickRow>();
        private bool[,] _occ = new bool[AltarSystem.GridSize, AltarSystem.GridSize];

        // 鱼的详细情况悬浮窗（鼠标停在选鱼行 / 祭坛上的鱼时显示）
        private RectTransform _tipRoot;
        private Text _tipTitle;
        private Text _tipBody;
        private GameItem _tipFish;
        private float _tipW = 720f;
        private float _tipH = 200f;

        // 音效（v3.11.25：献祭吞噬 / 求得祝福的邪神低语）
        private AudioSource _audio;
        private AudioClip _clipSacrifice;
        private AudioClip _clipBless;

        // 选鱼页（v3.17.0：同一界面内逐条多选，点「确定放入」后一次性摆上祭坛）
        private bool _pickerOpen;
        private List<GameItem> _pickFish = new List<GameItem>();
        private readonly HashSet<GameItem> _picked = new HashSet<GameItem>();
        private int _pickPage;
        private const int PickRowsPerPage = 5;
        private Text _pickStatus;
        private Text _pickPageText;
        private UiBtn _pickPrevBtn, _pickNextBtn, _pickClearBtn, _pickConfirmBtn;

        // ------------------------------------------------------------------ open/close

        public static void Open()
        {
            if (IsOpen && _instance != null) return;
            try
            {
                EnsureEventSystem();
                GameObject go = new GameObject("DredgeFishing Altar");
                Canvas canvas = go.AddComponent<Canvas>();
                canvas.renderMode = RenderMode.ScreenSpaceOverlay;
                canvas.sortingOrder = 27300; // 高于当铺 UI，低于收藏室(27500)/展示(32000)
                CanvasScaler scaler = go.AddComponent<CanvasScaler>();
                scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
                scaler.referenceResolution = new Vector2(DesignW, DesignH);
                float aspect = Screen.width / Mathf.Max(1f, (float)Screen.height);
                scaler.matchWidthOrHeight = aspect >= (DesignW / DesignH) ? 1f : 0f;
                go.AddComponent<GraphicRaycaster>();
                AltarUI ui = go.AddComponent<AltarUI>();
                ui._canvas = canvas;
                ui.Build();
                _instance = ui;
                IsOpen = true;
            }
            catch (Exception e)
            {
                Debug.LogWarning("[DredgeFishing] altar ui open failed: " + e.Message);
            }
        }

        public static void CloseIfAny()
        {
            if (_instance != null) { try { Destroy(_instance.gameObject); } catch { } }
            _instance = null;
            if (IsOpen) closedFrame = Time.frameCount;
            IsOpen = false;
        }

        private void OnDestroy()
        {
            try { BlessingCardUI.CloseIfAny(); } catch { }
            if (_instance == this) _instance = null;
            if (IsOpen) closedFrame = Time.frameCount;
            IsOpen = false;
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
            _spPanel = DredgeFishingMod.LoadUiSprite("altar_panel.png");
            _spBoard = DredgeFishingMod.LoadUiSprite("altar_board.png");
            _spHover = DredgeFishingMod.LoadUiSprite("altar_cell_highlight.png");
            _spBarFrame = DredgeFishingMod.LoadUiSprite("altar_progress_frame.png", new Vector4(18, 18, 18, 18));
            _spBarFill = DredgeFishingMod.LoadUiSprite("altar_progress_fill.png");
            _spBtn = DredgeFishingMod.LoadUiSprite("altar_btn_stone.png", new Vector4(20, 20, 20, 20));
            _spBtnHover = DredgeFishingMod.LoadUiSprite("altar_btn_stone_hover.png", new Vector4(20, 20, 20, 20));
            _spBtnDisabled = DredgeFishingMod.LoadUiSprite("altar_btn_stone_disabled.png", new Vector4(20, 20, 20, 20));
            _spRow = DredgeFishingMod.LoadUiSprite("room_row.png", new Vector4(14, 14, 14, 14));
            _spRowHover = DredgeFishingMod.LoadUiSprite("room_row_hover.png", new Vector4(14, 14, 14, 14));
            _spTip = DredgeFishingMod.LoadUiSprite("room_panel_dark.png", new Vector4(20, 20, 20, 20));
            _spCheckOff = DredgeFishingMod.LoadUiSprite("altar_check_off.png");
            _spCheckOn = DredgeFishingMod.LoadUiSprite("altar_check_on.png");

            // 全屏遮底
            GameObject bd = new GameObject("Backdrop", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            bd.transform.SetParent(transform, false);
            RectTransform brt = bd.GetComponent<RectTransform>();
            brt.anchorMin = Vector2.zero; brt.anchorMax = Vector2.one; brt.offsetMin = Vector2.zero; brt.offsetMax = Vector2.zero;
            Image bimg = bd.GetComponent<Image>();
            bimg.color = new Color(0.015f, 0.012f, 0.02f, 0.86f);
            bimg.raycastTarget = true;
            // v3.11.25：原版当铺的 RenderHandler.RaycastElement 只认带 TreeNodeRender 的命中物，
            // 全屏底板只有 Image 会被跳过，鼠标就会穿透到祭坛后面的商品/背包上（弹出底层悬停提示、可拖动）。
            // 空挂一个 TreeNodeRender（element 为空 → FindParentElement 返回 default）即可挡住全部穿透。
            bd.AddComponent<TreeNodeRender>();

            // 音效源（献祭 / 求得祝福）
            try
            {
                _audio = gameObject.AddComponent<AudioSource>();
                _audio.playOnAwake = false;
                _audio.loop = false;
                _audio.spatialBlend = 0f;
                _clipSacrifice = AltarAudio.CreateSacrifice();
                _clipBless = AltarAudio.CreateBlessWhisper();
            }
            catch (Exception e) { Debug.LogWarning("[DredgeFishing] altar audio init failed: " + e.Message); }

            // 主面板
            _panel = Node(transform, "AltarPanel", 1024f, 576f, 1180f, 760f);
            Image panelImg = _panel.gameObject.AddComponent<Image>();
            panelImg.sprite = _spPanel;
            panelImg.type = Image.Type.Simple;
            panelImg.raycastTarget = true;

            MakeText(_panel, "Title", Loc.T("altar.title"), 752f, 284f, 440f, 46f, 34, new Color(1f, 0.88f, 0.62f, 1f), TextAnchor.MiddleCenter, true);

            // 3×3 格子：整块五芒星石板 + 九宫格刻线，格子上只做透明点击区与悬停高亮
            _gridLayer = Node(_panel, "Grid", 1024f, 576f, DesignW, DesignH);
            float boardCx = GridX0 + BoardSize * 0.5f, boardCy = GridY0 + BoardSize * 0.5f;
            Image board = MakeImage(_gridLayer, "Board", boardCx, boardCy, BoardSize, BoardSize, _spBoard, Color.white);
            board.raycastTarget = false;
            _cellRects = new RectTransform[AltarSystem.GridSize, AltarSystem.GridSize];
            for (int r = 0; r < AltarSystem.GridSize; r++)
            {
                for (int c = 0; c < AltarSystem.GridSize; c++)
                {
                    float cx = GridX0 + (c + 0.5f) * CellPitch;
                    float cy = GridY0 + (r + 0.5f) * CellPitch;
                    _cellRects[r, c] = Node(_gridLayer, "CellHit_" + r + "_" + c, cx, cy, CellPitch, CellPitch);
                }
            }
            _cellHover = MakeImage(_gridLayer, "CellHover", boardCx, boardCy, CellPitch, CellPitch, _spHover, Color.white);
            _cellHover.raycastTarget = false;
            _cellHover.gameObject.SetActive(false);
            MakeText(_panel, "GridHint", Loc.T("altar.gridHint"), 752f, 756f, 440f, 26f, 19, new Color(0.8f, 0.86f, 0.9f, 1f), TextAnchor.MiddleCenter, false);

            // 竖形进度条（右）：对齐面板顶部眼睛的瞳孔中心（面板水平中心 x=1024）
            _barFill = MakeImage(_panel, "BarFill", 1024f, 590f, 40f, 500f, _spBarFill, Color.white);
            _barFill.type = Image.Type.Filled;
            _barFill.fillMethod = Image.FillMethod.Vertical;
            _barFill.fillOrigin = (int)Image.OriginVertical.Bottom;
            _barFill.fillAmount = 0f;
            _barFill.raycastTarget = false;
            Image frame = MakeImage(_panel, "BarFrame", 1024f, 590f, 76f, 560f, _spBarFrame, Color.white);
            frame.type = Image.Type.Sliced;
            frame.raycastTarget = false;
            MakeText(_panel, "BarLabel", Loc.T("altar.barLabel"), 1024f, 886f, 150f, 26f, 19, new Color(0.72f, 0.95f, 0.9f, 1f), TextAnchor.MiddleCenter, true);

            // 右侧信息（v3.11.25：整块在右栏内水平+垂直居中；右栏 = 进度条右侧 ~ 面板右缘，中心 x=1326、y≈570）
            const float RColX = 1326f;
            _pointsText = MakeText(_panel, "Points", "", RColX, 441f, 400f, 40f, 27, new Color(1f, 0.92f, 0.72f, 1f), TextAnchor.MiddleCenter, true);
            _totalText = MakeText(_panel, "Total", "", RColX, 477f, 400f, 28f, 21, new Color(0.85f, 0.91f, 0.96f, 1f), TextAnchor.MiddleCenter, false);
            MakeText(_panel, "BlessTitle", Loc.T("altar.blessTitle"), RColX, 519f, 400f, 32f, 23, new Color(0.62f, 0.95f, 0.9f, 1f), TextAnchor.MiddleCenter, true);
            _blessText = MakeText(_panel, "BlessName", "", RColX, 570f, 390f, 58f, 24, new Color(1f, 0.86f, 0.62f, 1f), TextAnchor.MiddleCenter, true);
            _blessDesc = MakeText(_panel, "BlessDesc", "", RColX, 663f, 390f, 112f, 20, new Color(0.92f, 0.95f, 0.99f, 1f), TextAnchor.MiddleCenter, false);
            _blessText.horizontalOverflow = HorizontalWrapMode.Wrap;
            _blessText.verticalOverflow = VerticalWrapMode.Overflow;
            _blessDesc.horizontalOverflow = HorizontalWrapMode.Wrap;
            _blessDesc.verticalOverflow = VerticalWrapMode.Truncate;
            // 多祝福列表容器：与右栏同宽，纵跨 BlessTitle 下方到「求取祝福」按钮上方的全部空间
            _blessList = Node(_panel, "BlessList", RColX, (BlessListTop + BlessListBottom) * 0.5f, BlessListW, BlessListBottom - BlessListTop);

            // 按钮
            AddButton(_panel, "AddBtn", Loc.T("altar.addFish"), 613f, 804f, 136f, 48f, () => OpenPickerAt(-1, -1), false);
            AddButton(_panel, "SacrificeBtn", Loc.T("altar.sacrifice"), 768f, 804f, 158f, 48f, OnSacrificeClicked, true);
            AddButton(_panel, "ClaimBtn", Loc.T("altar.claim"), RColX, 768f, 220f, 50f, OnClaimClicked, false);
            AddButton(_panel, "CloseBtn", Loc.T("altar.close"), 907f, 804f, 104f, 48f, Close, false);

            _toastText = MakeText(_panel, "Toast", "", 1024f, 905f, 1000f, 32f, 22, new Color(1f, 0.9f, 0.7f, 1f), TextAnchor.MiddleCenter, true);
            _toastText.gameObject.SetActive(false);

            // 选鱼弹窗（初始隐藏）
            BuildPicker();
            // 鱼的详细情况悬浮窗（最顶层，选鱼列表和祭坛格子里都能用）
            BuildTooltip();

            RefreshAll();
            // 刚打开时鼠标常停在屏幕中央：记录初始位置，鼠标真正移动过之后再启用空格 hover 高亮，
            // 避免一打开界面中间那格就亮起来（像被默认选中一样）。
            _openMouse = Input.mousePosition;
            _hoverArmed = false;
        }

        private void AddButton(Transform parent, string name, string label, float cx, float cy, float w, float h, Action click, bool primary)
        {
            RectTransform rt = Node(parent, name, cx, cy, w, h);
            Image bg = rt.gameObject.AddComponent<Image>();
            bg.sprite = _spBtn;
            bg.type = Image.Type.Sliced;
            bg.raycastTarget = false;
            Text t = LocalText(rt, "Label", label, 0f, 0f, w - 20f, h - 8f, 23, primary ? new Color(1f, 0.9f, 0.66f, 1f) : new Color(0.9f, 0.95f, 1f, 1f), TextAnchor.MiddleCenter, true);
            t.resizeTextForBestFit = true;
            t.resizeTextMinSize = 14;
            t.resizeTextMaxSize = 23;
            UiBtn b = new UiBtn { Rect = rt, Bg = bg, Label = t, Click = click, Primary = primary };
            _buttons.Add(b);
        }

        private void BuildPicker()
        {
            _pickerRoot = Node(transform, "PickerRoot", 1024f, 576f, DesignW, DesignH);
            _pickerRoot.gameObject.SetActive(false);
            Image block = _pickerRoot.gameObject.AddComponent<Image>();
            block.color = new Color(0.008f, 0.008f, 0.014f, 0.82f);
            block.raycastTarget = true;

            // 与主祭坛同款石质面板，直接覆盖在主界面之上，保持整体材质统一。
            RectTransform pp = Node(_pickerRoot, "PickPanel", 1024f, 576f, 1180f, 760f);
            Image bg = pp.gameObject.AddComponent<Image>();
            bg.sprite = _spPanel;
            bg.type = Image.Type.Simple;
            bg.raycastTarget = true;

            MakeText(pp, "PickTitle", Loc.T("altar.pickTitle"), 1024f, 286f, 720f, 46f, 33, new Color(1f, 0.88f, 0.62f, 1f), TextAnchor.MiddleCenter, true);
            MakeText(pp, "PickSub", Loc.T("altar.pickHint"), 1024f, 324f, 900f, 28f, 20, new Color(0.84f, 0.89f, 0.93f, 1f), TextAnchor.MiddleCenter, false);
            _pickStatus = MakeText(pp, "PickStatus", "", 1024f, 356f, 900f, 26f, 20, new Color(1f, 0.9f, 0.66f, 1f), TextAnchor.MiddleCenter, true);

            _pickRowsLayer = Node(pp, "Rows", 1024f, 576f, DesignW, DesignH);

            _pickPrevBtn = AddPickerButton(pp, "Prev", Loc.T("altar.prev"), 596f, 822f, 128f, 48f, () => { if (_pickPage > 0) { _pickPage--; RefreshPicker(); } });
            _pickNextBtn = AddPickerButton(pp, "Next", Loc.T("altar.next"), 906f, 822f, 128f, 48f, () => { _pickPage++; RefreshPicker(); });
            _pickPageText = MakeText(pp, "PageText", "", 751f, 822f, 150f, 32f, 22, new Color(0.86f, 0.94f, 0.97f, 1f), TextAnchor.MiddleCenter, false);
            _pickClearBtn = AddPickerButton(pp, "PickClear", Loc.T("altar.btnPickClear"), 1084f, 822f, 156f, 48f, () => { if (_picked.Count > 0) { _picked.Clear(); RefreshPicker(); } });
            _pickConfirmBtn = AddPickerButton(pp, "PickConfirm", Loc.T("altar.btnPickConfirm"), 1286f, 822f, 208f, 48f, ConfirmPicked);
            AddPickerButton(pp, "PickClose", Loc.T("altar.close"), 1462f, 822f, 124f, 48f, HidePicker);
        }

        private UiBtn AddPickerButton(Transform parent, string name, string label, float cx, float cy, float w, float h, Action click)
        {
            RectTransform rt = Node(parent, name, cx, cy, w, h);
            Image bg = rt.gameObject.AddComponent<Image>();
            bg.sprite = _spBtn;
            bg.type = Image.Type.Sliced;
            bg.raycastTarget = false;
            Text t = LocalText(rt, "Label", label, 0f, 0f, w - 18f, h - 8f, 21, new Color(0.92f, 0.96f, 1f, 1f), TextAnchor.MiddleCenter, true);
            t.resizeTextForBestFit = true;
            t.resizeTextMinSize = 12;
            t.resizeTextMaxSize = 21;
            UiBtn b = new UiBtn { Rect = rt, Bg = bg, Label = t, Click = click };
            _buttons.Add(b);
            return b;
        }

        // ------------------------------------------------------------------ fish detail tooltip (v3.11.25)

        private void BuildTooltip()
        {
            _tipRoot = Node(transform, "AltarFishTip", 0f, 0f, _tipW, 200f);
            _tipRoot.pivot = new Vector2(0f, 1f);
            Image bg = _tipRoot.gameObject.AddComponent<Image>();
            bg.sprite = _spTip;
            bg.type = Image.Type.Sliced;
            bg.color = new Color(1f, 1f, 1f, 0.99f);
            bg.raycastTarget = false;

            _tipTitle = MakeTipText(_tipRoot, "TipTitle", 30, new Color(1f, 0.88f, 0.62f, 1f), true);
            _tipTitle.rectTransform.sizeDelta = new Vector2(_tipW - 44f, 42f);
            _tipBody = MakeTipText(_tipRoot, "TipBody", 22, new Color(0.98f, 0.98f, 1f, 1f), false);
            _tipBody.lineSpacing = 1.12f;
            _tipBody.horizontalOverflow = HorizontalWrapMode.Wrap;
            _tipBody.verticalOverflow = VerticalWrapMode.Truncate;
            _tipRoot.gameObject.SetActive(false);
        }

        private Text MakeTipText(Transform parent, string name, int size, Color color, bool bold)
        {
            GameObject go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            RectTransform rt = go.GetComponent<RectTransform>();
            rt.anchorMin = rt.anchorMax = new Vector2(0f, 1f);
            rt.pivot = new Vector2(0f, 1f);
            rt.anchoredPosition = new Vector2(22f, -13f);
            rt.sizeDelta = new Vector2(_tipW - 44f, 28f);
            Text t = go.AddComponent<Text>();
            t.font = Loc.UiFont();
            t.fontSize = size;
            t.color = color;
            t.alignment = TextAnchor.UpperLeft;
            t.supportRichText = false;
            t.raycastTarget = false;
            if (bold) t.fontStyle = FontStyle.Bold;
            return t;
        }

        /// <summary>鱼的各种详细情况：直接取原版悬停提示的纯文本（品级 / 体长 / 价值 / 描述 / 养殖信息等），末尾补一行献祭值。</summary>
        private static string BuildFishDetailText(GameItem fish)
        {
            string body = FishHoverInfo.FromItemTooltip(fish, SafeName(fish));
            if (string.IsNullOrEmpty(body))
            {
                // 兜底：极端情况下取不到原版 tooltip 时，至少给出品级 / 献祭值 / 描述
                int g0 = GradeOfItem(fish);
                string desc = "";
                try { desc = fish.shortDescription ?? ""; } catch { }
                try { desc = System.Text.RegularExpressions.Regex.Replace(desc, "<[^>]+>", ""); } catch { }
                body = Loc.GradeName(g0) + " · " + Loc.T("altar.tipValue", AltarSystem.SacrificeValueForGrade(g0));
                if (!string.IsNullOrEmpty(desc)) body += "\n" + desc;
                return body;
            }
            int grade = GradeOfItem(fish);
            body += "\n\n" + Loc.T("altar.tipValue", AltarSystem.SacrificeValueForGrade(grade));
            return body;
        }

        private void ShowFishTip(GameItem fish, Vector2 mouse)
        {
            if (_tipRoot == null) return;
            if (fish == null) { HideFishTip(); return; }
            if (!ReferenceEquals(_tipFish, fish) || _tipFish == null)
            {
                _tipFish = fish;
                _tipTitle.text = SafeName(fish);
                _tipBody.text = BuildFishDetailText(fish);
                float bodyW = _tipW - 44f;
                // 默认 22 号（比旧版 18 号大一档、更清楚）；太长依次降到 19 / 17 号，仍超长则截断，保证悬浮窗不出屏
                float bodyH = 0f;
                float[] sizes = { 22f, 19f, 17f };
                for (int si = 0; si < sizes.Length; si++)
                {
                    _tipBody.fontSize = (int)sizes[si];
                    _tipBody.rectTransform.sizeDelta = new Vector2(bodyW, 40f);
                    bodyH = Mathf.Clamp(_tipBody.preferredHeight, 32f, 780f);
                    if (bodyH < 780f) break;
                }
                _tipBody.rectTransform.sizeDelta = new Vector2(bodyW, bodyH);
                _tipBody.rectTransform.anchoredPosition = new Vector2(22f, -(13f + 42f + 8f));
                _tipH = 13f + 42f + 8f + bodyH + 16f;
                _tipRoot.sizeDelta = new Vector2(_tipW, _tipH);
            }
            if (!_tipRoot.gameObject.activeSelf) _tipRoot.gameObject.SetActive(true);
            PositionFishTip(mouse);
        }

        private void HideFishTip()
        {
            _tipFish = null;
            if (_tipRoot != null && _tipRoot.gameObject.activeSelf) _tipRoot.gameObject.SetActive(false);
        }

        private void PositionFishTip(Vector2 mouse)
        {
            Vector2 lp;
            RectTransform canvasRt = transform as RectTransform;
            if (canvasRt == null || !RectTransformUtility.ScreenPointToLocalPointInRectangle(canvasRt, mouse, null, out lp))
            {
                lp = new Vector2(mouse.x / Mathf.Max(1, Screen.width) * DesignW - DesignW * 0.5f,
                                 mouse.y / Mathf.Max(1, Screen.height) * DesignH - DesignH * 0.5f);
            }
            float dx = lp.x + DesignW * 0.5f;
            float dy = DesignH * 0.5f - lp.y;
            float left = dx + 26f;
            if (left + _tipW > DesignW - 14f) left = dx - 26f - _tipW;
            left = Mathf.Clamp(left, 14f, DesignW - _tipW - 14f);
            float top = dy + 18f;
            if (top + _tipH > DesignH - 12f) top = DesignH - 12f - _tipH;
            top = Mathf.Clamp(top, 12f, Mathf.Max(12f, DesignH - _tipH - 12f));
            _tipRoot.anchoredPosition = new Vector2(left - DesignW * 0.5f, DesignH * 0.5f - top);
        }

        private void PlayClip(AudioClip clip, float vol)
        {
            if (_audio == null || clip == null) return;
            try { _audio.PlayOneShot(clip, vol); } catch { }
        }

        // ------------------------------------------------------------------ helpers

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

        private static Image MakeImage(Transform parent, string name, float cx, float cy, float w, float h, Sprite sprite, Color color)
        {
            RectTransform rt = Node(parent, name, cx, cy, w, h);
            Image img = rt.gameObject.AddComponent<Image>();
            img.sprite = sprite;
            img.color = color;
            img.raycastTarget = false;
            return img;
        }

        private static Text MakeText(Transform parent, string name, string text, float cx, float cy, float w, float h, int size, Color color, TextAnchor anchor, bool bold)
        {
            RectTransform rt = Node(parent, name, cx, cy, w, h);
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

        // 嵌套节点专用：坐标以父节点中心为原点（lx 向右为正，ly 向上为正）。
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

        // ------------------------------------------------------------------ state / refresh

        private void RefreshAll()
        {
            RebuildGrid();
            RefreshTexts();
        }

        private void RefreshTexts()
        {
            int pts = TideRoomState.AltarPoints;
            int total = TideRoomState.AltarTotal;
            int th = AltarSystem.BlessingThreshold;
            if (_barFill != null) _barFill.fillAmount = Mathf.Clamp01(pts / (float)th);
            if (_pointsText != null) _pointsText.text = Loc.T("altar.points", pts, th);
            if (_totalText != null) _totalText.text = Loc.T("altar.total", total);
            // v3.11.26：祝福可并存 —— 无祝福时显示原「尚无祝福 / 提示」，有祝福时改为列表
            RefreshBlessList(pts, th);
            // 按钮可用状态
            for (int i = 0; i < _buttons.Count; i++)
            {
                UiBtn b = _buttons[i];
                if (b.Rect == null) continue;
                bool enabled = true;
                if (b.Rect.name == "SacrificeBtn") enabled = _staged.Count > 0;
                else if (b.Rect.name == "ClaimBtn") enabled = AltarSystem.CanClaimBlessing();
                else if (b.Rect.name == "Prev" || b.Rect.name == "Next" || b.Rect.name == "PickClear" || b.Rect.name == "PickConfirm") continue;
                b.Enabled = enabled;
                if (b.Bg != null) b.Bg.sprite = enabled ? (b.Hover ? _spBtnHover : _spBtn) : _spBtnDisabled;
            }
        }

        // v3.11.26：右栏多祝福列表。每条 = 金色名称（多于 1 次时带“剩余次数：N”）+ 浅色说明；
        // 条目越多自动收紧字号/间距；实在放不下时末尾省略并用“另有 N 项祝福生效中”提示。
        private void RefreshBlessList(int pts, int th)
        {
            for (int i = 0; i < _blessRows.Count; i++)
                if (_blessRows[i] != null) Destroy(_blessRows[i]);
            _blessRows.Clear();

            List<BlessEntry> entries = new List<BlessEntry>();
            IReadOnlyList<BlessEntry> all = TideRoomState.Blessings;
            for (int i = 0; i < all.Count; i++)
            {
                BlessEntry be = all[i];
                if (be != null && be.id > 0 && be.left > 0) entries.Add(be);
            }

            bool hasAny = entries.Count > 0;
            if (_blessText != null) _blessText.gameObject.SetActive(!hasAny);
            if (_blessDesc != null) _blessDesc.gameObject.SetActive(!hasAny);
            if (_blessList != null) _blessList.gameObject.SetActive(hasAny);
            if (!hasAny)
            {
                if (_blessText != null) _blessText.text = Loc.T("altar.blessingNone");
                if (_blessDesc != null)
                    _blessDesc.text = pts >= th ? Loc.T("altar.blessingReady") : Loc.T("altar.blessingNeed", th - pts);
                return;
            }
            if (_blessList == null) return;

            int count = entries.Count;
            List<Text> names = new List<Text>(count);
            List<Text> descs = new List<Text>(count);
            for (int i = 0; i < count; i++)
            {
                BlessEntry be = entries[i];
                RectTransform nrt = LocalNode(_blessList, "BlessName_" + i, 0f, 0f, BlessListW, 24f);
                Text nt = nrt.gameObject.AddComponent<Text>();
                nt.font = Loc.UiFont();
                nt.fontStyle = FontStyle.Bold;
                nt.alignment = TextAnchor.MiddleCenter;
                nt.supportRichText = false;
                nt.raycastTarget = false;
                nt.horizontalOverflow = HorizontalWrapMode.Wrap;
                nt.verticalOverflow = VerticalWrapMode.Overflow;
                nt.color = new Color(1f, 0.86f, 0.62f, 1f);
                string nm = AltarSystem.BlessingName(be.id);
                // v3.33.0：赐福名字后面标出品质（银辉 / 鎏金 / 棱彩）
                int rar = Mathf.Clamp(AltarSystem.BlessingRarity(be.id), 0, 2);
                nm += " · " + AltarSystem.RarityName(rar);
                if (be.left > 1) nm += " · " + Loc.T("altar.blessingLeft", be.left);
                nt.text = nm;
                names.Add(nt);

                RectTransform drt = LocalNode(_blessList, "BlessDesc_" + i, 0f, 0f, BlessListW, 20f);
                Text dt = drt.gameObject.AddComponent<Text>();
                dt.font = Loc.UiFont();
                dt.alignment = TextAnchor.MiddleCenter;
                dt.supportRichText = false;
                dt.raycastTarget = false;
                dt.horizontalOverflow = HorizontalWrapMode.Wrap;
                dt.verticalOverflow = VerticalWrapMode.Overflow;
                dt.color = new Color(0.86f, 0.9f, 0.94f, 1f);
                dt.text = AltarSystem.BlessingDesc(be.id);
                descs.Add(dt);

                _blessRows.Add(nrt.gameObject);
                _blessRows.Add(drt.gameObject);
            }

            // 字号档位：{名称字号, 说明字号, 条间空隙}
            int[][] presets =
            {
                new[] { 24, 18, 8 },
                new[] { 23, 17, 7 },
                new[] { 22, 16, 6 },
                new[] { 21, 15, 5 },
                new[] { 20, 14, 4 },
                new[] { 18, 13, 3 },
                new[] { 16, 12, 2 },
            };
            float availH = BlessListBottom - BlessListTop;
            float[] nameH = new float[count];
            float[] descH = new float[count];
            int nameSize = presets[0][0], descSize = presets[0][1];
            float gap = presets[0][2];
            bool fit = false;
            for (int p = 0; p < presets.Length; p++)
            {
                nameSize = presets[p][0]; descSize = presets[p][1]; gap = presets[p][2];
                float sum = 0f;
                for (int i = 0; i < count; i++)
                {
                    names[i].fontSize = nameSize;
                    descs[i].fontSize = descSize;
                    nameH[i] = Mathf.Ceil(names[i].preferredHeight) + 2f;
                    descH[i] = Mathf.Ceil(descs[i].preferredHeight) + 2f;
                    sum += nameH[i] + descH[i] + (i > 0 ? gap : 0f);
                }
                if (sum <= availH) { fit = true; break; }
            }

            int show = count;
            if (!fit)
            {
                // 最小字号仍放不下：从末尾省略，留一行提示
                float noteH = nameSize + 8f;
                float budget = availH - noteH - gap;
                float acc = 0f;
                show = 0;
                for (int i = 0; i < count; i++)
                {
                    float h = nameH[i] + descH[i] + (i > 0 ? gap : 0f);
                    if (i > 0 && acc + h > budget) break;
                    acc += h;
                    show++;
                }
                if (show < 1) show = 1;
            }
            for (int i = show; i < count; i++)
            {
                names[i].gameObject.SetActive(false);
                descs[i].gameObject.SetActive(false);
            }

            float totalH = 0f;
            for (int i = 0; i < show; i++)
                totalH += nameH[i] + descH[i] + (i > 0 ? gap : 0f);

            Text note = null;
            float noteH2 = 0f;
            int hidden = count - show;
            if (hidden > 0)
            {
                RectTransform nrt = LocalNode(_blessList, "BlessMore", 0f, 0f, BlessListW, nameSize + 8f);
                note = nrt.gameObject.AddComponent<Text>();
                note.font = Loc.UiFont();
                note.fontSize = Mathf.Max(12, descSize);
                note.alignment = TextAnchor.MiddleCenter;
                note.color = new Color(0.62f, 0.95f, 0.9f, 1f);
                note.raycastTarget = false;
                note.supportRichText = false;
                note.horizontalOverflow = HorizontalWrapMode.Wrap;
                note.verticalOverflow = VerticalWrapMode.Overflow;
                note.text = Loc.T("altar.blessMore", hidden);
                noteH2 = Mathf.Ceil(note.preferredHeight) + gap;
                _blessRows.Add(nrt.gameObject);
                totalH += noteH2;
            }

            // 从上往下排；内容比容器矮时整体在容器内垂直居中
            float top = availH * 0.5f - Mathf.Max(0f, (availH - totalH) * 0.5f);
            for (int i = 0; i < show; i++)
            {
                names[i].rectTransform.sizeDelta = new Vector2(BlessListW, nameH[i]);
                names[i].rectTransform.anchoredPosition = new Vector2(0f, top - nameH[i] * 0.5f);
                top -= nameH[i];
                descs[i].rectTransform.sizeDelta = new Vector2(BlessListW, descH[i]);
                descs[i].rectTransform.anchoredPosition = new Vector2(0f, top - descH[i] * 0.5f);
                top -= descH[i] + gap;
            }
            if (note != null)
            {
                float nh = noteH2 - gap;
                note.rectTransform.sizeDelta = new Vector2(BlessListW, nh);
                note.rectTransform.anchoredPosition = new Vector2(0f, top - nh * 0.5f);
            }
        }

        private void RebuildGrid()
        {
            // v3.11.25：先销毁上一轮画出来的全部鱼图标。旧实现只遍历当前 _staged 销毁，
            // 献祭（_staged.Clear）或点击取回（RemoveAt）之后，被移出列表的鱼图标永远留在祭坛上。
            for (int i = 0; i < _iconRoots.Count; i++)
                if (_iconRoots[i] != null) Destroy(_iconRoots[i]);
            _iconRoots.Clear();
            for (int i = 0; i < _staged.Count; i++) { _staged[i].Img = null; _staged[i].Rt = null; }
            _occ = new bool[AltarSystem.GridSize, AltarSystem.GridSize];
            // 清掉失效引用（理论上不会）
            _staged.RemoveAll(s => !CanOfferFish(s.Item));
            for (int i = 0; i < _staged.Count; i++)
            {
                Staged s = _staged[i];
                for (int r = 0; r < s.Gh; r++)
                    for (int c = 0; c < s.Gw; c++)
                        if (s.Gy + r < AltarSystem.GridSize && s.Gx + c < AltarSystem.GridSize)
                            _occ[s.Gy + r, s.Gx + c] = true;
            }
            for (int i = 0; i < _staged.Count; i++)
            {
                Staged s = _staged[i];
                // 每格只放一条鱼：占格固定 1×1，整格作为点击取回区域；
                // v3.11.25：鱼图放大到格子的 94%（此前 76% 显得太小），仍留在本格内不越界。
                float cx = GridX0 + (s.Gx + 0.5f) * CellPitch;
                float cy = GridY0 + (s.Gy + 0.5f) * CellPitch;
                s.Rt = Node(_gridLayer, "Staged_" + i, cx, cy, CellPitch, CellPitch);
                _iconRoots.Add(s.Rt.gameObject);
                float box = CellPitch * 0.94f;
                // Node() 的 anchoredPosition 是按设计画布中心换算的；父节点是格子时这里显式归零到格子中心。
                RectTransform irt = Node(s.Rt, "Icon", DesignW * 0.5f, DesignH * 0.5f, box, box);
                irt.anchoredPosition = Vector2.zero;
                s.Img = irt.gameObject.AddComponent<Image>();
                Sprite sp = TideRoomState.ResolveItemIcon(s.Item);
                s.Img.sprite = sp;
                s.Img.preserveAspect = true;
                s.Img.raycastTarget = false;
                s.Img.color = sp != null ? Color.white : new Color(1f, 1f, 1f, 0.25f);
            }
        }

        private bool TryPlace(int gw, int gh, out int gx, out int gy)
        {
            gw = Mathf.Clamp(gw, 1, AltarSystem.GridSize);
            gh = Mathf.Clamp(gh, 1, AltarSystem.GridSize);
            for (int r = 0; r <= AltarSystem.GridSize - gh; r++)
            {
                for (int c = 0; c <= AltarSystem.GridSize - gw; c++)
                {
                    bool ok = true;
                    for (int rr = 0; rr < gh && ok; rr++)
                        for (int cc = 0; cc < gw; cc++)
                            if (_occ[r + rr, c + cc]) { ok = false; break; }
                    if (ok) { gx = c; gy = r; return true; }
                }
            }
            gx = 0; gy = 0;
            return false;
        }

        private static int GradeOfItem(GameItem it)
        {
            try
            {
                if (it.IsTag(DredgeFishingMod.GradeTag)) return it.GetTagReadonly(DredgeFishingMod.GradeTag).GetInt();
                FishRecord rec = DredgeFishingMod.FindFishRecord(it.identifier);
                if (rec != null && rec.Aberration) return 7;
            }
            catch { }
            return 0;
        }

        private bool TryPlaceNear(int gw, int gh, int prefGx, int prefGy, out int gx, out int gy)
        {
            if (prefGx < 0 || prefGy < 0) return TryPlace(gw, gh, out gx, out gy);
            int bestScore = int.MaxValue; gx = 0; gy = 0;
            for (int r = 0; r <= AltarSystem.GridSize - gh; r++)
            {
                for (int c = 0; c <= AltarSystem.GridSize - gw; c++)
                {
                    bool ok = true;
                    for (int rr = 0; rr < gh && ok; rr++)
                        for (int cc = 0; cc < gw; cc++)
                            if (_occ[r + rr, c + cc]) { ok = false; break; }
                    if (!ok) continue;
                    int dx = c - prefGx, dy = r - prefGy;
                    int score = dx * dx + dy * dy;
                    if (score < bestScore) { bestScore = score; gx = c; gy = r; }
                }
            }
            return bestScore != int.MaxValue;
        }

        private bool TryAddStaged(GameItem fish, int prefGx = -1, int prefGy = -1, bool silent = false)
        {
            if (!CanOfferFish(fish)) return false;
            if (_staged.Count >= AltarSystem.GridSize * AltarSystem.GridSize) { if (!silent) ShowToast(Loc.T("altar.toast.full")); return false; }
            // 祭坛 3×3 是「一格一条鱼」的献祭格：无论鱼在背包里占 2×2 还是 6×2，放入祭坛都统一按 1×1 占格显示。
            int gw = 1, gh = 1;
            int gx, gy;
            // 重新计算占位
            _occ = new bool[AltarSystem.GridSize, AltarSystem.GridSize];
            for (int i = 0; i < _staged.Count; i++)
            {
                Staged s = _staged[i];
                for (int r = 0; r < s.Gh; r++)
                    for (int c = 0; c < s.Gw; c++)
                        if (s.Gy + r < AltarSystem.GridSize && s.Gx + c < AltarSystem.GridSize) _occ[s.Gy + r, s.Gx + c] = true;
            }
            if (!TryPlaceNear(gw, gh, prefGx, prefGy, out gx, out gy)) { if (!silent) ShowToast(Loc.T("altar.toast.full")); return false; }
            _staged.Add(new Staged { Item = fish, Gx = gx, Gy = gy, Gw = gw, Gh = gh });
            RebuildGrid();
            RefreshTexts();
            if (!silent) ShowToast(Loc.T("altar.toast.added", SafeName(fish)));
            return true;
        }

        private static string SafeName(GameItem it)
        {
            try { return it.GetDisplayName(true) ?? ""; } catch { return it != null ? it.identifier : ""; }
        }

        private void OnSacrificeClicked()
        {
            if (_staged.Count == 0) { ShowToast(Loc.T("altar.toast.noStaged")); return; }
            int gained = 0, count = 0, maxSacGrade = -1;
            bool full = false;
            // Reserve the player's reward before consuming this fish. Keep any remainder staged.
            while (_staged.Count > 0)
            {
                GameItem fish = _staged[0].Item;
                if (!CanOfferFish(fish)) { _staged.RemoveAt(0); continue; }
                int g = GradeOfItem(fish);
                int val = AltarSystem.SacrificeValueForGrade(g);
                if (!AltarSystem.TrySacrificeOnTable(fish)) { full = true; break; }
                _staged.RemoveAt(0);
                gained += val; count++;
                if (g > maxSacGrade) maxSacGrade = g;
            }
            HideFishTip();
            if (count > 0)
            {
                PlayClip(_clipSacrifice, 0.92f);
                // v3.21.0「回响之祭」：接下来 2 次献祭点数翻倍。
                bool sacrificeEcho = AltarSystem.HasBlessing(AltarSystem.BlessSacrificeEcho);
                if (sacrificeEcho)
                {
                    gained *= 2;
                    AltarSystem.ConsumeOne(AltarSystem.BlessSacrificeEcho);
                }
                TideRoomState._altarPoints += gained;
                TideRoomState._altarTotal += gained;
                TideRoomState.Save();
                try { FishAchievements.OnSacrifice(count, maxSacGrade); } catch { }
                // 每次献祭行动按鱼条数额外判定线索纸条（概率低）
                int notes = 0;
                for (int i = 0; i < count; i++)
                {
                    if (LoreNotes.TryDropToPlayer(AltarSystem.SacrificeNoteChance)) notes++;
                }
                RefreshOwnedAltarTooltips();
                RefreshAll();
                string msg = Loc.T("altar.toast.sacrificed", count, gained);
                if (notes > 0) msg += "  " + Loc.T("altar.toast.note", notes);
                if (full) msg += "  " + Loc.T("altar.tableSpace");
                ShowToast(msg);
            }
            else
            {
                RefreshAll();
                if (full) ShowToast(Loc.T("altar.tableSpace"));
            }
        }

        private void OnClaimClicked()
        {
            if (BlessingCardUI.IsOpen) return;
            if (!AltarSystem.CanClaimBlessing())
            {
                ShowToast(Loc.T("altar.toast.notEnough"));
                return;
            }
            // v3.21.0：邪神祝福改为「黑暗中触须递出 3 张卡牌，三选一」；选定后才扣祭坛值。
            int[] offer = AltarSystem.RollOffer(3);
            if (offer == null || offer.Length == 0) return;
            BlessingCardUI.Open(offer, OnBlessingPicked);
        }

        private void OnBlessingPicked(int id)
        {
            int b = AltarSystem.ApplyBlessingChoice(id);
            if (b == AltarSystem.BlessNone) return;
            // 选定祝福 → 播放邪神低语音效（恶魔低笑素材）
            PlayClip(_clipBless, 0.95f);
            RefreshOwnedAltarTooltips();
            RefreshAll();
            // v3.23.0「质变」：提示把哪些海克斯质变成了哪些新海克斯
            if (b == AltarSystem.BlessTransmute)
            {
                string names = "";
                IReadOnlyList<BlessEntry> list = TideRoomState.Blessings;
                if (list != null)
                {
                    for (int i = 0; i < list.Count; i++)
                    {
                        BlessEntry e = list[i];
                        if (e == null || e.id <= 0 || e.left <= 0) continue;
                        if (names.Length > 0) names += "、";
                        names += AltarSystem.BlessingName(e.id);
                    }
                }
                if (names.Length > 0) { ShowToast(Loc.T("altar.toast.transmuted", names)); return; }
            }
            ShowToast(Loc.T("altar.toast.claimed", AltarSystem.BlessingName(b)));
        }

        private void RefreshOwnedAltarTooltips()
        {
            try
            {
                EmporiumEntry emp = EmporiumEntry.Instance;
                if (emp == null) return;
                List<GameItem> all = emp.GetAllOwnedItems();
                if (all == null) return;
                for (int i = 0; i < all.Count; i++)
                    if (AltarSystem.IsAltar(all[i])) AltarSystem.RefreshAltarTooltip(all[i]);
            }
            catch { }
        }

        private void ShowToast(string msg)
        {
            if (_toastText == null) return;
            _toastText.text = msg;
            _toastText.gameObject.SetActive(true);
            _toastUntil = Time.unscaledTime + 2.6f;
        }

        // ------------------------------------------------------------------ picker

        private List<GameItem> CollectSacrificeFish()
        {
            List<GameItem> list = new List<GameItem>();
            try
            {
                EmporiumEntry emp = EmporiumEntry.Instance;
                if (emp == null) return list;
                List<GameItem> all = emp.GetAllOwnedItems();
                if (all == null) return list;
                for (int i = 0; i < all.Count; i++)
                {
                    GameItem it = all[i];
                    if (it == null) continue;
                    try
                    {
                        if (!CanOfferFish(it)) continue;
                        bool already = false;
                        for (int k = 0; k < _staged.Count; k++)
                            if (_staged[k].Item == it) { already = true; break; }
                        if (already) continue;
                        list.Add(it);
                    }
                    catch { }
                }
            }
            catch { }
            list.Sort((a, b) =>
            {
                long va = SafeValue(a), vb = SafeValue(b);
                int c = vb.CompareTo(va);
                if (c != 0) return c;
                return string.CompareOrdinal(SafeName(a), SafeName(b));
            });
            return list;
        }

        // Shared by enumeration, staging, redraw and commit. An unreadable or cyclic chain fails closed.
        private static bool CanOfferFish(GameItem fish)
        {
            try
            {
                if (fish == null || fish.parentInventory == null || !GeneralHelper.IsItemOwned(fish)) return false;
                GameItem cursor = fish;
                for (int depth = 0; depth < 32; depth++)
                {
                    if (cursor.IsTag("ITEM_BEHIND_LOCK_TAG")) return false;
                    GameInventory inv = cursor.parentInventory;
                    if (inv == null) return false;
                    if (inv.IsTag(FishingTools.TankGridTag) || AquacultureHelper.IsInTank(inv)) return false;
                    GameItem owner = inv.GetParentItem();
                    if (owner == null)
                        return AquacultureHelper.IsFish(fish) && !AquacultureHelper.IsGroup(fish)
                            && !fish.IsTag("DREDGE_ROE_TAG") && !fish.IsTag("FISH_CARCASS_TAG");
                    if (LockHelper.IsCurrentlyLocked(owner) || (owner.contentWindow != null && owner.contentWindow.isLocked)) return false;
                    if (SeaChests.IsSeaChest(owner) && !owner.IsTag(SeaChests.GeneratedTag)) return false;
                    cursor = owner;
                }
            }
            catch { }
            return false;
        }

        private static long SafeValue(GameItem it)
        {
            try { return Math.Max(0L, it.unitValue); } catch { return 0L; }
        }

        private void OpenPickerAt(int gx, int gy)
        {
            HideFishTip();
            _pickerOpen = true;
            _pickPage = 0;
            _pickCellX = gx;
            _pickCellY = gy;
            _picked.Clear();
            _pickFish = CollectSacrificeFish();
            _pickerRoot.gameObject.SetActive(true);
            RefreshPicker();
        }

        private void HidePicker()
        {
            HideFishTip();
            _pickerOpen = false;
            _picked.Clear();
            _pickerRoot.gameObject.SetActive(false);
        }

        private void RefreshPicker()
        {
            _pickRows.Clear();
            // 清掉已不在候选列表里的选中项（鱼被移动 / 销毁 / 已摆上祭坛）
            if (_picked.Count > 0)
            {
                List<GameItem> drop = null;
                foreach (GameItem g in _picked)
                {
                    if (g == null || g.parentInventory == null || !_pickFish.Contains(g))
                    {
                        if (drop == null) drop = new List<GameItem>();
                        drop.Add(g);
                    }
                }
                if (drop != null) for (int k = 0; k < drop.Count; k++) _picked.Remove(drop[k]);
            }
            if (_pickRowsLayer != null)
            {
                for (int i = _pickRowsLayer.childCount - 1; i >= 0; i--)
                {
                    Transform ch = _pickRowsLayer.GetChild(i);
                    if (ch != null) Destroy(ch.gameObject);
                }
            }
            int pages = Mathf.Max(1, (_pickFish.Count + PickRowsPerPage - 1) / PickRowsPerPage);
            _pickPage = Mathf.Clamp(_pickPage, 0, pages - 1);
            int remainSlots = Mathf.Max(0, AltarSystem.GridSize * AltarSystem.GridSize - _staged.Count);
            if (_pickFish.Count == 0)
            {
                MakeText(_pickRowsLayer, "Empty", Loc.T("altar.pickEmpty"), 1024f, 548f, 760f, 60f, 25, new Color(0.8f, 0.86f, 0.9f, 1f), TextAnchor.MiddleCenter, false);
            }
            int start = _pickPage * PickRowsPerPage;
            for (int i = 0; i < PickRowsPerPage; i++)
            {
                int idx = start + i;
                if (idx >= _pickFish.Count) break;
                GameItem fish = _pickFish[idx];
                bool selected = _picked.Contains(fish);
                float cy = 406f + i * 82f;
                RectTransform row = Node(_pickRowsLayer, "Row_" + i, 1024f, cy, 860f, 74f);
                Image bg = row.gameObject.AddComponent<Image>();
                bg.sprite = selected ? _spRowHover : _spRow;
                bg.type = Image.Type.Sliced;
                bg.color = selected ? new Color(1f, 0.97f, 0.88f, 1f) : new Color(1f, 1f, 1f, 0.98f);
                bg.raycastTarget = false;

                // 左侧勾选框（多选，不关闭界面）
                Image check = LocalImage(row, "Check", -390f, 0f, 34f, 34f, selected ? _spCheckOn : _spCheckOff, Color.white);
                check.preserveAspect = true;

                // 鱼图直接放大到 70px 显示
                Sprite sp = TideRoomState.ResolveItemIcon(fish);
                Image icon = LocalImage(row, "Icon", -334f, 0f, 70f, 70f, sp, sp != null ? Color.white : new Color(1f, 1f, 1f, 0.25f));
                icon.preserveAspect = true;

                int grade = GradeOfItem(fish);
                // 文本左缘统一对齐到 -288：Name 宽 440 → 中心 -68；Sub 宽 500 → 中心 -38。
                Text name = LocalText(row, "Name", SafeName(fish), -68f, 13f, 440f, 32f, 25, new Color(1f, 0.93f, 0.8f, 1f), TextAnchor.MiddleLeft, true);
                name.horizontalOverflow = HorizontalWrapMode.Wrap;
                Text sub = LocalText(row, "Sub", Loc.T("altar.pickMeta", Loc.GradeName(grade), SafeValue(fish), AltarSystem.SacrificeValueForGrade(grade)), -38f, -15f, 500f, 26f, 19, new Color(0.84f, 0.91f, 0.96f, 1f), TextAnchor.MiddleLeft, false);
                sub.horizontalOverflow = HorizontalWrapMode.Wrap;

                // 右侧「选择 / 已选」按钮（整行可点）
                RectTransform addRt = LocalNode(row, "Add", 346f, 0f, 112f, 40f);
                Image addBg = addRt.gameObject.AddComponent<Image>();
                addBg.sprite = selected ? _spBtnHover : _spBtn;
                addBg.type = Image.Type.Sliced;
                addBg.raycastTarget = false;
                Text addTxt = LocalText(addRt, "Label", selected ? Loc.T("altar.btnSelected") : Loc.T("altar.btnPick"), 0f, 0f, 96f, 32f, 20,
                    selected ? new Color(1f, 0.92f, 0.66f, 1f) : new Color(0.82f, 1f, 0.95f, 1f), TextAnchor.MiddleCenter, true);
                addTxt.resizeTextForBestFit = true;
                addTxt.resizeTextMinSize = 12;
                addTxt.resizeTextMaxSize = 20;

                _pickRows.Add(new PickRow { Item = fish, Rect = row, Icon = icon, Label = name, Sub = sub, Bg = bg });
            }
            if (_pickPageText != null) _pickPageText.text = Loc.T("altar.page", _pickPage + 1, pages);
            if (_pickStatus != null) _pickStatus.text = Loc.T("altar.pickStatus", _picked.Count, remainSlots);
            if (_pickPrevBtn != null) _pickPrevBtn.Enabled = _pickPage > 0;
            if (_pickNextBtn != null) _pickNextBtn.Enabled = _pickPage < pages - 1;
            if (_pickClearBtn != null) _pickClearBtn.Enabled = _picked.Count > 0;
            if (_pickConfirmBtn != null) _pickConfirmBtn.Enabled = _picked.Count > 0;
        }

        private void OnPickRowClicked(PickRow row)
        {
            if (row == null || row.Item == null) return;
            if (_picked.Contains(row.Item))
            {
                _picked.Remove(row.Item);
                RefreshPicker();
                return;
            }
            int remainSlots = Mathf.Max(0, AltarSystem.GridSize * AltarSystem.GridSize - _staged.Count);
            if (_picked.Count >= remainSlots)
            {
                ShowToast(Loc.T("altar.toast.capacity"));
                return;
            }
            _picked.Add(row.Item);
            RefreshPicker();
        }

        /// <summary>v3.17.0：把选鱼界面里勾选的全部鱼一次性摆上祭坛（不直接献祭，仍需在祭坛点「献祭」）。</summary>
        private void ConfirmPicked()
        {
            if (_picked.Count == 0) { ShowToast(Loc.T("altar.toast.nonePicked")); return; }
            int added = 0;
            List<GameItem> picked = new List<GameItem>();
            for (int i = 0; i < _pickFish.Count; i++)
                if (_pickFish[i] != null && _picked.Contains(_pickFish[i])) picked.Add(_pickFish[i]);
            for (int i = 0; i < picked.Count; i++)
            {
                GameItem fish = picked[i];
                if (fish == null || fish.parentInventory == null) continue;
                if (_staged.Count >= AltarSystem.GridSize * AltarSystem.GridSize) break;
                if (TryAddStaged(fish, -1, -1, true)) added++;
            }
            HidePicker();
            RefreshAll();
            if (added > 0) ShowToast(Loc.T("altar.toast.stagedMany", added));
            else ShowToast(Loc.T("altar.toast.capacity"));
        }

        // ------------------------------------------------------------------ update

        private void Update()
        {
            try
            {
                // v3.21.0：祝福卡牌三选一弹层开启期间，祭坛底层界面冻结，避免点到后面的按钮或被 Esc 直接关掉。
                if (BlessingCardUI.IsOpen || FishExtraRuntime.BackConsumed) return;
                float now = Time.unscaledTime;
                if (_toastText != null && _toastText.gameObject.activeSelf && now > _toastUntil)
                    _toastText.gameObject.SetActive(false);

                if (Input.GetKeyDown(KeyCode.Escape))
                {
                    FishExtraRuntime.ConsumeBack();
                    if (_pickerOpen) HidePicker();
                    else Close();
                    return;
                }
                Vector2 mouse = Input.mousePosition;
                bool down = Input.GetMouseButtonDown(0);
                if (!_hoverArmed && (mouse - _openMouse).sqrMagnitude > 25f) _hoverArmed = true;

                // 按钮悬停/点击
                for (int i = 0; i < _buttons.Count; i++)
                {
                    UiBtn b = _buttons[i];
                    if (b.Rect == null || !b.Rect.gameObject.activeInHierarchy) continue;
                    bool hov = Contains(b.Rect, mouse);
                    b.Hover = hov;
                    if (b.Bg != null) b.Bg.sprite = b.Enabled ? (hov ? _spBtnHover : _spBtn) : _spBtnDisabled;
                }

                // 空格子悬停高亮
                if (_cellHover != null)
                {
                    bool showHover = false;
                    int hr = -1, hc = -1;
                    if (!_pickerOpen && _hoverArmed && _cellRects != null)
                    {
                        for (int r = 0; r < AltarSystem.GridSize && !showHover; r++)
                        {
                            for (int c = 0; c < AltarSystem.GridSize; c++)
                            {
                                if (_occ[r, c]) continue;
                                RectTransform cr = _cellRects[r, c];
                                if (cr != null && Contains(cr, mouse)) { hr = r; hc = c; showHover = true; break; }
                            }
                        }
                    }
                    if (showHover)
                    {
                        float hx = GridX0 + (hc + 0.5f) * CellPitch;
                        float hy = GridY0 + (hr + 0.5f) * CellPitch;
                        _cellHover.rectTransform.anchoredPosition = new Vector2(hx - DesignW * 0.5f, DesignH * 0.5f - hy);
                        if (!_cellHover.gameObject.activeSelf) _cellHover.gameObject.SetActive(true);
                    }
                    else if (_cellHover.gameObject.activeSelf)
                    {
                        _cellHover.gameObject.SetActive(false);
                    }
                }

                if (_pickerOpen)
                {
                    GameItem hoverPick = null;
                    for (int i = 0; i < _pickRows.Count; i++)
                    {
                        PickRow r = _pickRows[i];
                        if (r.Rect == null || r.Bg == null) continue;
                        bool hov = Contains(r.Rect, mouse);
                        bool sel = r.Item != null && _picked.Contains(r.Item);
                        r.Bg.sprite = (hov || sel) ? _spRowHover : _spRow;
                        r.Bg.color = sel ? new Color(1f, 0.97f, 0.88f, 1f) : new Color(1f, 1f, 1f, 0.98f);
                        if (hov) hoverPick = r.Item;
                    }
                    // 鼠标移到某条鱼上 → 显示这条鱼的详细情况（原版完整悬停提示）
                    if (hoverPick != null) ShowFishTip(hoverPick, mouse);
                    else HideFishTip();
                    if (down)
                    {
                        for (int i = 0; i < _pickRows.Count; i++)
                        {
                            if (Contains(_pickRows[i].Rect, mouse)) { PlayClick(); OnPickRowClicked(_pickRows[i]); return; }
                        }
                        for (int i = 0; i < _buttons.Count; i++)
                        {
                            UiBtn b = _buttons[i];
                            if (b.Rect == null || !b.Rect.gameObject.activeInHierarchy) continue;
                            if (!b.Rect.IsChildOf(_pickerRoot)) continue;
                            if (Contains(b.Rect, mouse))
                            {
                                if (!b.Enabled) return;
                                PlayClick();
                                if (b.Click != null) b.Click();
                                return;
                            }
                        }
                    }
                    return;
                }

                // 鼠标移到祭坛上已放入的鱼 → 显示这条鱼的详细情况
                {
                    GameItem hoverStaged = null;
                    for (int i = _staged.Count - 1; i >= 0; i--)
                    {
                        if (_staged[i].Rt != null && Contains(_staged[i].Rt, mouse)) { hoverStaged = _staged[i].Item; break; }
                    }
                    if (hoverStaged != null) ShowFishTip(hoverStaged, mouse);
                    else HideFishTip();
                }

                if (down)
                {
                    // 先检查网格里的鱼（点击取回）
                    for (int i = _staged.Count - 1; i >= 0; i--)
                    {
                        if (_staged[i].Rt != null && Contains(_staged[i].Rt, mouse))
                        {
                            PlayClick();
                            _staged.RemoveAt(i);
                            RebuildGrid();
                            RefreshTexts();
                            return;
                        }
                    }
                    // 点击空格子 → 打开选鱼列表，选中的鱼优先放到这个格子
                    if (_cellRects != null)
                    {
                        for (int r = 0; r < AltarSystem.GridSize; r++)
                        {
                            for (int c = 0; c < AltarSystem.GridSize; c++)
                            {
                                if (_occ[r, c]) continue;
                                RectTransform cr = _cellRects[r, c];
                                if (cr != null && Contains(cr, mouse))
                                {
                                    PlayClick();
                                    OpenPickerAt(c, r);
                                    return;
                                }
                            }
                        }
                    }
                    for (int i = 0; i < _buttons.Count; i++)
                    {
                        UiBtn b = _buttons[i];
                        if (b.Rect == null || !b.Rect.gameObject.activeInHierarchy) continue;
                        if (b.Rect.IsChildOf(_pickerRoot)) continue;
                        if (!Contains(b.Rect, mouse)) continue;
                        if (b.Enabled && b.Click != null) { PlayClick(); b.Click(); }
                        return;
                    }
                }
            }
            catch (Exception e)
            {
                Debug.LogWarning("[DredgeFishing] altar ui update failed: " + e.Message);
            }
        }

        private void Close()
        {
            // 关闭界面时放弃所有暂存祭品：鱼从未离开原背包格，自然留在原位
            _staged.Clear();
            CloseIfAny();
        }

        private static void PlayClick()
        {
            try { AudioManager.Instance.Play2("click_vintage"); } catch { }
        }
    }
}