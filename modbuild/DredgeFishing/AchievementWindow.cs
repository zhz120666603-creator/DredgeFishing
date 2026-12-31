using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace DredgeFishing
{
    public sealed class AchievementSwipe : MonoBehaviour, UnityEngine.EventSystems.IBeginDragHandler, UnityEngine.EventSystems.IDragHandler
    {
        private float origin;
        private bool vertical;
        private bool Local(Vector2 screen, UnityEngine.EventSystems.PointerEventData e, out Vector2 point)
        {
            return RectTransformUtility.ScreenPointToLocalPointInRectangle((RectTransform)transform, screen, e.pressEventCamera, out point);
        }
        public void OnBeginDrag(UnityEngine.EventSystems.PointerEventData e)
        {
            vertical = Local(e.pressPosition, e, out var start) && Mathf.Abs(e.position.y-e.pressPosition.y) >= Mathf.Abs(e.position.x-e.pressPosition.x);
            origin = start.y;
        }
        public void OnDrag(UnityEngine.EventSystems.PointerEventData e)
        {
            if (!vertical || !AchievementWindow.IsOpen || !Local(e.position, e, out var point)) return;
            int rows = (int)((point.y - origin) / 64f);
            if (rows == 0) return;
            origin += rows * 64f;
            e.eligibleForClick = false;
            AchievementWindow.Scroll(rows);
        }
    }

    /// <summary>
    /// 深空暗涌 · 成就窗口（v3.20.0 重绘）：
    ///   · 星空底纹 + 古金/青色双层边框 + 四角角花 + 顶部标题带（与银河钓场同一套海图质感）；
    ///   · 顶栏：徽章图标、标题、副标题、已获得进度条、成就点数、圆形图标关闭按钮（不再用缺字形的 TMP「×」）；
    ///   · 分类：全部 / 垂钓初遇 / 十钓老友 / 畸变图鉴 / 遗物收藏 / 远航里程（两行：名称 + 进度）；
    ///   · 状态筛选：全部 / 已获得 / 未获得（青色胶囊按钮）；
    ///   · 2 列 × 4 行 = 8 张圆角成就卡/页：金框=已解锁、暗框+剪影=未解锁，带图标框、标题、描述、点数、进度条；
    ///   · 底部分页与 Esc / 点击外侧关闭。
    /// </summary>
    public static class AchievementWindow
    {
        private const float PanelW = 1520f, PanelH = 920f;
        private const float CardW = 588f, CardH = 91f, ColGap = 16f, RowGap = 7f;
        private const float GridX = 164f, GridTop = 329f;
        private const float TabW = 165f, TabH = 47f, TabGap = 6f;
        private const float FilterW = 92f, FilterH = 34f, FilterGap = 7f;
        private const float BtnBorder = 24f;
        private const int PageSize = 8;

        private static bool _open;
        private static RectTransform _root;
        private static RectTransform _panel;
        private static int _catIndex;
        private static int _filter;
        private static int _first, _matches;
        internal static void Scroll(int rows)
        {
            int next = Mathf.Clamp(_first + rows * 2, 0, Mathf.Max(0, ((_matches + 1) / 2) * 2 - PageSize));
            if (next == _first) return;
            _first = next;
            Refresh();
        }

        private static Image _reward;
        private static TextMeshProUGUI _rewardLabel;
        private static TextMeshProUGUI _progressText, _rangeText, _emptyText, _pointsText;
        private static Image _progressFill;
        private static float _progressBarW;

        private static Image _closeImg;
        private static Sprite _closeNormal, _closeHover;

        private static readonly string[] CatKeys = { "ach.tab.all", "ach.tab.first", "ach.tab.ten", "ach.tab.ab", "ach.tab.relic", "ach.tab.altar", "ach.tab.mile", "ach.tab.craft" };
        private static readonly string[] FilterKeys = { "ach.filter.all", "ach.filter.got", "ach.filter.lock" };

        private sealed class TabBtn
        {
            public Image bg;
            public TextMeshProUGUI name, count;
        }

        private sealed class CardSlot
        {
            public GameObject root;
            public Image bg, iconSlot, icon, barBg, barFill, statusBg;
            public RectTransform barFillRt;
            public TextMeshProUGUI title, desc, status, progress, points, badge;
            public float barW;
        }

        private static readonly TabBtn[] _tabs = new TabBtn[CatKeys.Length];
        private static readonly TabBtn[] _filters = new TabBtn[3];
        private static readonly CardSlot[] _cards = new CardSlot[PageSize];
        private static bool _subscribed;

        private static Sprite _spBtn, _spBtnHover;
        private static Sprite _spCardOn, _spCardOff, _spSlotOn, _spSlotOff;
        private static Sprite _spBarBg, _spBarFill, _spChip, _spChipSel, _spChipGold;

        public static bool IsOpen { get { return _open; } }

        public static void Open()
        {
            FishAchievements.EnsureLoaded();
            // v3.20.0：打开窗口前兜底扫描一次已持有 / 已摆放的遗物，补齐遗物成就。
            try { FishAchievements.ScanOwnedRelics(false); } catch { }
            EnsureBuilt();
            if (_root == null) { _open = false; return; }
            FishExtraUi.FitOverlayPanel(_root, _panel, PanelW, PanelH);
            _open = true;
            _root.gameObject.SetActive(true);
            FishExtraUi.FitOverlayPanel(_root, _panel, PanelW, PanelH);
            try { _root.SetAsLastSibling(); } catch { }
            Refresh();
        }

        public static void Close()
        {
            _open = false;
            if (_root != null) _root.gameObject.SetActive(false);
        }

        public static void Toggle()
        {
            if (_open) Close(); else Open();
        }

        public static void Tick(float dt)
        {
            if (!_open) return;
            if (_root == null) { _open = false; return; }
            FishExtraUi.FitOverlayPanel(_root, _panel, PanelW, PanelH);
        }

        private static void OnFishChanged()
        {
            if (_open) Refresh();
        }

        // ------------------------------------------------------------------ 构建

        private static void EnsureSprites()
        {
            if (_spBtn == null) _spBtn = FishExtraUi.UiSprite("abyss_btn.png", 18f);
            if (_spBtnHover == null) _spBtnHover = FishExtraUi.UiSprite("abyss_btn_hover.png", 18f);
            if (_spCardOn == null) _spCardOn = FishExtraUi.UiSprite("abyss_card_on.png", 24f);
            if (_spCardOff == null) _spCardOff = FishExtraUi.UiSprite("abyss_card_off.png", 24f);
            if (_spSlotOn == null) _spSlotOn = FishExtraUi.UiSprite("abyss_slot_on.png", 16f);
            if (_spSlotOff == null) _spSlotOff = FishExtraUi.UiSprite("abyss_slot_off.png", 16f);
            if (_spBarBg == null) _spBarBg = FishExtraUi.UiSprite("abyss_bar_bg.png", 5f);
            if (_spBarFill == null) _spBarFill = FishExtraUi.UiSprite("abyss_bar_fill.png", 5f);
            if (_spChip == null) _spChip = FishExtraUi.UiSprite("abyss_chip.png", 12f);
            if (_spChipSel == null) _spChipSel = FishExtraUi.UiSprite("abyss_chip_sel.png", 12f);
            if (_spChipGold == null) _spChipGold = FishExtraUi.UiSprite("abyss_chip_gold.png", 12f);
            if (_closeNormal == null) _closeNormal = FishExtraUi.UiSprite("abyss_close.png");
            if (_closeHover == null) _closeHover = FishExtraUi.UiSprite("abyss_close_hover.png");
        }

        private static Image Sprite(string name, Transform parent, Sprite sp, Image.Type type = Image.Type.Sliced, bool raycast = false)
        {
            Image img = FishExtraUi.SpriteImage(name, parent, sp, sp != null ? type : Image.Type.Simple, Color.white, raycast);
            if (sp == null) img.color = FishExtraUi.PanelFill;
            return img;
        }

        private static void EnsureBuilt()
        {
            if (!_subscribed)
            {
                _subscribed = true;
                FishAchievements.OnChanged += OnFishChanged;
            }
            if (_root != null) return;
            CustomUIManager mgr = CustomUIManager.Instance;
            if (mgr == null) return;
            RectTransform layer = null;
            try { layer = mgr.GetLayerRoot("overlay"); } catch { }
            if (layer == null) return;

            EnsureSprites();
            _open = false;
            _catIndex = 0; _filter = 0; _first = 0;

            // 全屏遮罩（点击外侧关闭）
            _root = FishExtraUi.Rect("DredgeAchievementWindow", layer);
            FishExtraUi.PlaceStretch(_root, Vector2.zero, Vector2.one);
            Image dim = FishExtraUi.Image("dim", _root, new Color(0.025f, 0.012f, 0.035f, 0.84f), true);
            FishExtraUi.PlaceStretch(dim.rectTransform, Vector2.zero, Vector2.one);
            FishExtraUi.MakeButton(dim, Close, false);

            // 主面板：整幅星空金框背景；面板自身吞掉点击，避免误触遮罩关闭
            _panel = FishExtraUi.Rect("panel", _root);
            _panel.gameObject.AddComponent<AchievementSwipe>();
            FishExtraUi.Place(_panel, 0.5f, 0.5f, 0.5f, 0.5f, 0f, 0f, PanelW, PanelH);
            Image panelImg = Sprite("panel_bg", _panel, FishExtraUi.UiSprite("abyss_bg_ach.png"), Image.Type.Simple, true);
            FishExtraUi.PlaceStretch(panelImg.rectTransform, Vector2.zero, Vector2.one);
            Button blocker = panelImg.gameObject.AddComponent<Button>();
            blocker.targetGraphic = panelImg;
            blocker.transition = Selectable.Transition.None;
            blocker.navigation = new Navigation { mode = Navigation.Mode.None };

            // v3.38.0：顶部深色横条压暗标题区，避免标题压在赐福风雕花边框上。
            Image headerBand = Sprite("header_band", _panel, FishExtraUi.UiSprite("abyss_row_alt.png", 12f), Image.Type.Sliced);
            FishExtraUi.Place(headerBand.rectTransform, 0f, 1f, 0f, 1f, GridX, -205f, PanelW - GridX * 2f, 60f);
            headerBand.color = new Color(0.66f, 0.62f, 0.82f, 0.98f);

            // 标题区：左侧奖杯徽章 + 标题 + 副标题
            Sprite emblemSp = null;
            try { emblemSp = FishAchievements.CustomIcon("ach_trophy"); } catch { }
            Image emblem = FishExtraUi.SpriteImage("emblem", _panel, emblemSp, Image.Type.Simple, Color.white, false);
            emblem.preserveAspect = true;
            FishExtraUi.Place(emblem.rectTransform, 0f, 1f, 0f, 1f, 177f, -214f, 43f, 43f);

            TextMeshProUGUI title = FishExtraUi.Tmp("title", _panel, Loc.T("ach.window.title"), 29f, FishExtraUi.GoldBright, true, TextAlignmentOptions.TopLeft);
            FishExtraUi.Place(title.rectTransform, 0f, 1f, 0f, 1f, 230f, -211f, 510f, 35f);
            title.characterSpacing = 0.8f;
            FishExtraUi.FitLabel(title);

            TextMeshProUGUI sub = FishExtraUi.Tmp("subtitle", _panel, Loc.T("ach.window.subtitle"), 15f, FishExtraUi.TextMuted, false, TextAlignmentOptions.TopLeft);
            FishExtraUi.Place(sub.rectTransform, 0f, 1f, 0f, 1f, 231f, -245f, 510f, 20f);
            FishExtraUi.FitLabel(sub);

            // 右上角：进度文字、点数、进度条
            _progressText = FishExtraUi.Tmp("progress_text", _panel, "", 20f, FishExtraUi.TextMain, false, TextAlignmentOptions.TopRight);
            FishExtraUi.Place(_progressText.rectTransform, 1f, 1f, 1f, 1f, -225f, -210f, 430f, 25f);
            FishExtraUi.FitLabel(_progressText);

            _pointsText = FishExtraUi.Tmp("points_text", _panel, "", 17f, FishExtraUi.GoldBright, true, TextAlignmentOptions.TopRight);
            FishExtraUi.Place(_pointsText.rectTransform, 1f, 1f, 1f, 1f, -475f, -239f, 300f, 24f);
            FishExtraUi.FitLabel(_pointsText);

            Image pBarBg = Sprite("progress_bar_bg", _panel, _spBarBg);
            FishExtraUi.Place(pBarBg.rectTransform, 1f, 1f, 1f, 1f, -225f, -246f, 240f, 10f);
            _progressFill = Sprite("progress_bar_fill", pBarBg.transform, _spBarFill);
            _progressFill.rectTransform.anchorMin = new Vector2(0f, 0.5f);
            _progressFill.rectTransform.anchorMax = new Vector2(0f, 0.5f);
            _progressFill.rectTransform.pivot = new Vector2(0f, 0.5f);
            _progressFill.rectTransform.anchoredPosition = new Vector2(3f, 0f);
            _progressFill.rectTransform.sizeDelta = new Vector2(0f, 6f);
            _progressFill.color = FishExtraUi.GoldBright;
            _progressBarW = 234f;

            // 圆形图标关闭按钮（修复旧版 TMP「×」字形缺失导致的空方框）
            _closeImg = Sprite("close_btn", _panel, _closeNormal, Image.Type.Simple, true);
            FishExtraUi.Place(_closeImg.rectTransform, 1f, 1f, 1f, 1f, -178f, -217f, 36f, 36f);
            FishExtraUi.MakeButton(_closeImg, Close, false);
            FishExtraUi.Hover(_closeImg.gameObject,
                () =>
                {
                    if (_closeHover != null) _closeImg.sprite = _closeHover;
                    _closeImg.rectTransform.localScale = new Vector3(1.08f, 1.08f, 1f);
                },
                () =>
                {
                    if (_closeNormal != null) _closeImg.sprite = _closeNormal;
                    _closeImg.rectTransform.localScale = Vector3.one;
                });

            // 分类标签（7 个：名称 + 当前/总数 两行，均分整行宽度）
            float tx = GridX;
            float tabW = (PanelW - GridX * 2f - (_tabs.Length - 1) * TabGap) / _tabs.Length;
            for (int i = 0; i < _tabs.Length; i++)
            {
                int idx = i;
                Image bg = Sprite("cat_tab_" + i, _panel, _spBtn, Image.Type.Sliced, true);
                FishExtraUi.Place(bg.rectTransform, 0f, 1f, 0f, 1f, tx, -273f, tabW, TabH);
                FishExtraUi.MakeButton(bg, () => { _catIndex = idx; _first = 0; Refresh(); });
                TextMeshProUGUI nm = FishExtraUi.Tmp("name", bg.transform, Loc.T(CatKeys[i]), 17f, FishExtraUi.TextMuted, true, TextAlignmentOptions.Center);
                FishExtraUi.Place(nm.rectTransform, 0.5f, 1f, 0.5f, 1f, 0f, -4f, tabW - 18f, 24f);
                nm.enableAutoSizing = true;
                nm.fontSizeMin = 9f;
                nm.fontSizeMax = 13f;
                FishExtraUi.FitLabel(nm);
                TextMeshProUGUI ct = FishExtraUi.Tmp("count", bg.transform, "", 14f, FishExtraUi.TextDim, false, TextAlignmentOptions.Center);
                FishExtraUi.Place(ct.rectTransform, 0.5f, 1f, 0.5f, 1f, 0f, -27f, tabW - 18f, 17f);
                FishExtraUi.FitLabel(ct);
                _tabs[i] = new TabBtn { bg = bg, name = nm, count = ct };
                tx += tabW + TabGap;
            }

            // 状态筛选（卡片下方的空隙，靠右三个小胶囊；7 个分类标签占满上方整行）
            _reward=Sprite("milestone_reward",_panel,_spChip,Image.Type.Sliced,true);
            FishExtraUi.Place(_reward.rectTransform,0f,1f,0f,1f,GridX,-723f,525f,FilterH);
            _rewardLabel=FishExtraUi.Tmp("claim",_reward.transform,"",19f,FishExtraUi.GoldBright,true,TextAlignmentOptions.Center);
            FishExtraUi.PlaceStretch(_rewardLabel.rectTransform,Vector2.zero,Vector2.one);
            FishExtraUi.FitLabel(_rewardLabel);
            FishExtraUi.MakeButton(_reward,()=>{
                string result=FishAchievements.ClaimChest();
                Refresh();
                if (!string.IsNullOrEmpty(result)) StoreUIManager.Instance.Notify(result);
            });
            float fx = PanelW - GridX - (3f * FilterW + 2f * FilterGap);
            for (int i = 0; i < _filters.Length; i++)
            {
                int idx = i;
                Image bg = Sprite("filter_" + i, _panel, _spChip, Image.Type.Sliced, true);
                FishExtraUi.Place(bg.rectTransform, 0f, 1f, 0f, 1f, fx, -723f, FilterW, FilterH);
                FishExtraUi.MakeButton(bg, () => { _filter = idx; _first = 0; Refresh(); });
                TextMeshProUGUI lab = FishExtraUi.Tmp("label", bg.transform, Loc.T(FilterKeys[i]), 16f, FishExtraUi.TextMuted, true, TextAlignmentOptions.Center);
                FishExtraUi.PlaceStretch(lab.rectTransform, Vector2.zero, Vector2.one);
                lab.enableAutoSizing = true;
                lab.fontSizeMin = 9f;
                lab.fontSizeMax = 12.5f;
                FishExtraUi.FitLabel(lab);
                _filters[i] = new TabBtn { bg = bg, name = lab };
                fx += FilterW + FilterGap;
            }

            // 成就卡片 2×4
            for (int i = 0; i < PageSize; i++)
            {
                int col = i % 2, row = i / 2;
                float cx = GridX + col * (CardW + ColGap);
                float cy = -(GridTop + row * (CardH + RowGap));
                _cards[i] = BuildCard(i, cx, cy);
            }

            // 空状态
            _emptyText = FishExtraUi.Tmp("empty", _panel, Loc.T("ach.window.empty"), 17f, FishExtraUi.TextMuted, false, TextAlignmentOptions.Center);
            FishExtraUi.Place(_emptyText.rectTransform, 0.5f, 0.5f, 0.5f, 0.5f, 0f, -30f, 720f, 40f);
            FishExtraUi.FitLabel(_emptyText);
            _emptyText.gameObject.SetActive(false);

            // 底部分隔线
            Image footLine = FishExtraUi.Image("footer_line", _panel, new Color32(145, 106, 92, 170));
            FishExtraUi.Place(footLine.rectTransform, 0f, 0f, 0f, 0f, GridX, 162f, PanelW - GridX * 2f, 1.5f);

            _rangeText = FishExtraUi.Tmp("range_text", _panel, "", 18f, FishExtraUi.TextMain, true, TextAlignmentOptions.Center);
            FishExtraUi.Place(_rangeText.rectTransform, 0.5f, 0f, 0.5f, 0f, 0f, 128f, 540f, 27f);
            FishExtraUi.FitLabel(_rangeText);

            TextMeshProUGUI hint = FishExtraUi.Tmp("hint", _panel, Loc.T("ach.window.hint"), 15f, FishExtraUi.TextMuted, false, TextAlignmentOptions.MidlineLeft);
            FishExtraUi.Place(hint.rectTransform, 0f, 0f, 0f, 0f, GridX + 545f, 168f, 330f, 24f);
            FishExtraUi.FitLabel(hint);

            _root.gameObject.SetActive(false);
        }

        private static CardSlot BuildCard(int index, float x, float y)
        {
            CardSlot c = new CardSlot();
            RectTransform outer = FishExtraUi.Rect("card_" + index, _panel);
            FishExtraUi.Place(outer, 0f, 1f, 0f, 1f, x, y, CardW, CardH);
            c.root = outer.gameObject;

            c.bg = Sprite("bg", outer, _spCardOff, Image.Type.Sliced);
            FishExtraUi.PlaceStretch(c.bg.rectTransform, Vector2.zero, Vector2.one);
            Transform body = c.bg.transform;

            // 图标槽 68×68
            c.iconSlot = Sprite("icon_slot", body, _spSlotOff, Image.Type.Sliced);
            FishExtraUi.Place(c.iconSlot.rectTransform, 0f, 0.5f, 0f, 0.5f, 18f, 0f, 60f, 60f);
            c.icon = FishExtraUi.Image("icon", c.iconSlot.transform, Color.white);
            FishExtraUi.PlaceStretch(c.icon.rectTransform, Vector2.zero, Vector2.one, 9f, 9f, 9f, 9f);
            c.icon.preserveAspect = true;

            // 十钓角标（ASCII "x10"，避免 TMP 缺「×」字形）
            c.badge = FishExtraUi.Tmp("badge", c.iconSlot.transform, "", 12f, FishExtraUi.GoldBright, true, TextAlignmentOptions.BottomRight);
            FishExtraUi.Place(c.badge.rectTransform, 1f, 0f, 1f, 0f, -3f, 1f, 48f, 16f);
            c.badge.outlineWidth = 0.22f;
            c.badge.outlineColor = new Color32(8, 13, 20, 255);
            FishExtraUi.FitLabel(c.badge);

            // 标题
            c.title = FishExtraUi.Tmp("title", body, "", 22f, FishExtraUi.TextMain, true, TextAlignmentOptions.TopLeft);
            FishExtraUi.Place(c.title.rectTransform, 0f, 1f, 0f, 1f, 89f, -8f, 390f, 30f);
            c.title.enableAutoSizing = true;
            c.title.fontSizeMin = 14f;
            c.title.fontSizeMax = 22f;

            // 描述（最多两行）
            c.desc = FishExtraUi.Tmp("desc", body, "", 16f, FishExtraUi.TextMuted, false, TextAlignmentOptions.TopLeft);
            FishExtraUi.Place(c.desc.rectTransform, 0f, 1f, 0f, 1f, 89f, -38f, 475f, 29f);
            FishExtraUi.FitLabel(c.title);
            FishExtraUi.FitLabel(c.desc);
            c.desc.enableWordWrapping = true;
            c.desc.overflowMode = TextOverflowModes.Ellipsis;
            c.desc.maxVisibleLines = 2;
            c.desc.lineSpacing = -6f;

            // 点数
            c.points = FishExtraUi.Tmp("points", body, "", 16f, FishExtraUi.Gold, true, TextAlignmentOptions.TopRight);
            FishExtraUi.Place(c.points.rectTransform, 1f, 1f, 1f, 1f, -25f, -9f, 76f, 24f);
            FishExtraUi.FitLabel(c.points);

            // 进度条 + 数值
            c.barBg = Sprite("bar_bg", body, _spBarBg);
            FishExtraUi.Place(c.barBg.rectTransform, 0f, 0f, 0f, 0f, 90f, 13f, 277f, 10f);
            c.barW = 271f;
            c.barFill = Sprite("bar_fill", c.barBg.transform, _spBarFill);
            c.barFillRt = c.barFill.rectTransform;
            c.barFillRt.anchorMin = new Vector2(0f, 0.5f);
            c.barFillRt.anchorMax = new Vector2(0f, 0.5f);
            c.barFillRt.pivot = new Vector2(0f, 0.5f);
            c.barFillRt.anchoredPosition = new Vector2(3f, 0f);
            c.barFillRt.sizeDelta = new Vector2(0f, 6f);

            c.progress = FishExtraUi.Tmp("progress", body, "", 15f, FishExtraUi.TextMuted, false, TextAlignmentOptions.Left);
            FishExtraUi.Place(c.progress.rectTransform, 0f, 0f, 0f, 0f, 380f, 9f, 90f, 20f);
            FishExtraUi.FitLabel(c.progress);

            // 状态（已达成=金色胶囊，未达成=灰字）
            RectTransform statusWrap = FishExtraUi.Rect("status_wrap", body);
            FishExtraUi.Place(statusWrap, 1f, 0f, 1f, 0f, -17f, 7f, 91f, 24f);
            c.statusBg = Sprite("status_bg", statusWrap, _spChipGold);
            FishExtraUi.PlaceStretch(c.statusBg.rectTransform, Vector2.zero, Vector2.one);
            c.status = FishExtraUi.Tmp("status", statusWrap, "", 15f, FishExtraUi.GoldBright, true, TextAlignmentOptions.Center);
            FishExtraUi.PlaceStretch(c.status.rectTransform, Vector2.zero, Vector2.one);
            FishExtraUi.FitLabel(c.status);

            return c;
        }

        // ------------------------------------------------------------------ 刷新

        public static void Refresh()
        {
            if (_root == null) return;
            int total;
            string cat = FishAchievements.Categories[Mathf.Clamp(_catIndex, 0, FishAchievements.Categories.Length - 1)];
            int allForCat = CountMatches(cat, _filter);
            _matches = allForCat;
            int last = Mathf.Max(0, ((allForCat + 1) / 2) * 2 - PageSize);
            _first = Mathf.Clamp(_first, 0, last);
            List<AchView> list = FishAchievements.Query(cat, _filter, _first, PageSize, out total);
            total = allForCat;

            // 顶栏统计
            int unlocked = FishAchievements.UnlockedCount;
            int totalAch = FishAchievements.TotalCount;
            int points = FishAchievements.TotalPoints;
            int gate=FishAchievements.NextGate;
            bool ready=gate>0 && points>=gate;
            _reward.raycastTarget=ready;
            _rewardLabel.raycastTarget=false;
            _rewardLabel.color=ready ? FishExtraUi.GoldBright : FishExtraUi.TextMain;
            _rewardLabel.text=gate==0 ? Loc.T("ach.reward.done") : ready ? Loc.T("ach.reward.claim",gate) : Loc.T("ach.reward.next",points,gate);
            _progressText.text = Loc.T("ach.window.progress", unlocked, totalAch);
            _pointsText.text = Loc.T("ach.window.points", points);
            float ratio = totalAch > 0 ? Mathf.Clamp01((float)unlocked / totalAch) : 0f;
            _progressFill.rectTransform.sizeDelta = new Vector2(_progressBarW * ratio, 6f);

            // 分类标签
            string[] catIds = FishAchievements.Categories;
            for (int i = 0; i < _tabs.Length && i < catIds.Length; i++)
            {
                TabBtn t = _tabs[i];
                if (t == null) continue;
                int got = FishAchievements.CategoryUnlocked(catIds[i]);
                int tot = FishAchievements.CategoryTotal(catIds[i]);
                t.name.text = Loc.T(CatKeys[i]);
                t.count.text = got + " / " + tot;
                bool sel = i == _catIndex;
                if (t.bg != null)
                {
                    t.bg.sprite = sel ? _spBtnHover : _spBtn;
                    if (sel ? _spBtnHover == null : _spBtn == null) t.bg.color = sel ? FishExtraUi.Teal : FishExtraUi.CardFill;
                    else t.bg.color = Color.white;
                }
                t.name.color = sel ? FishExtraUi.GoldBright : FishExtraUi.TextMuted;
                t.count.color = sel ? FishExtraUi.GoldBright : new Color32(185, 192, 211, 255);
            }
            // 筛选按钮
            for (int i = 0; i < _filters.Length; i++)
            {
                TabBtn t = _filters[i];
                if (t == null) continue;
                bool sel = i == _filter;
                if (t.bg != null)
                {
                    t.bg.sprite = sel ? _spChipSel : _spChip;
                    if (sel ? _spChipSel == null : _spChip == null) t.bg.color = sel ? FishExtraUi.Teal : FishExtraUi.CardFill;
                    else t.bg.color = Color.white;
                }
                t.name.color = sel ? FishExtraUi.TextMain : FishExtraUi.TextMuted;
            }

            // 卡片
            for (int i = 0; i < PageSize; i++)
            {
                CardSlot c = _cards[i];
                if (c == null) continue;
                bool show = i < list.Count;
                c.root.SetActive(show);
                if (!show) continue;
                ApplyCard(c, list[i]);
            }
            _emptyText.gameObject.SetActive(total == 0);

            _rangeText.text = total == 0
                ? Loc.T("ach.window.empty")
                : (_first + 1) + "–" + Mathf.Min(total, _first + PageSize) + " / " + total;
        }

        private static int CountMatches(string cat, int filter)
        {
            int n = 0;
            IReadOnlyList<AchDef> defs = FishAchievements.AllDefs;
            for (int i = 0; i < defs.Count; i++)
            {
                AchDef d = defs[i];
                if (!string.IsNullOrEmpty(cat) && cat != "all" && d.Cat != cat) continue;
                bool on = FishAchievements.IsUnlocked(d.Id);
                if (filter == 1 && !on) continue;
                if (filter == 2 && on) continue;
                n++;
            }
            return n;
        }

        private static void ApplyCard(CardSlot c, AchView v)
        {
            AchDef d = v.Def;
            bool on = v.Unlocked;
            if (c.bg != null)
            {
                c.bg.sprite = on ? _spCardOn : _spCardOff;
                c.bg.color = Color.white;
            }
            if (c.iconSlot != null)
            {
                c.iconSlot.sprite = on ? _spSlotOn : _spSlotOff;
                c.iconSlot.color = Color.white;
            }
            float inset=FishAchievements.OceanIcon(d.IconKey)?3f:9f;
            FishExtraUi.PlaceStretch(c.icon.rectTransform, Vector2.zero, Vector2.one, inset,inset,inset,inset);
            c.icon.sprite = v.Icon;
            if (v.Icon != null)
            {
                c.icon.enabled = true;
                c.icon.color = on ? Color.white : new Color(0.42f, 0.50f, 0.60f, 0.80f);
            }
            else
            {
                c.icon.enabled = false;
            }
            c.title.text = v.Title ?? "";
            c.title.color = on ? FishExtraUi.GoldBright : new Color32(216, 222, 238, 255);
            c.desc.text = v.Desc ?? "";
            c.desc.color = on ? FishExtraUi.TextMain : new Color32(185, 192, 211, 255);
            c.points.text = "+" + d.Points;
            c.points.color = on ? FishExtraUi.GoldBright : FishExtraUi.TextMuted;
            c.badge.text = string.IsNullOrEmpty(v.Badge) ? "" : v.Badge;
            c.badge.color = on ? FishExtraUi.GoldBright : FishExtraUi.TextDim;

            float ratio = v.Target > 0 ? Mathf.Clamp01((float)v.Progress / v.Target) : 0f;
            c.barFill.color = on ? FishExtraUi.GoldBright : FishExtraUi.GoldBright;
            c.barFillRt.sizeDelta = new Vector2(c.barW * ratio, 6f);
            if (c.statusBg != null)
            {
                c.statusBg.enabled = on;
            }
            c.status.text = on ? Loc.T("ach.window.got") : Loc.T("ach.window.lock");
            c.status.color = on ? FishExtraUi.TextDark : FishExtraUi.TextMuted;
            c.progress.text = on ? "MAX" : (v.Progress + " / " + v.Target);
            c.progress.color = on ? FishExtraUi.GoldBright : FishExtraUi.TextMuted;
        }
    }
}