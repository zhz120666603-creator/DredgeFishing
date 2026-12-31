using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace DredgeFishing
{
    /// <summary>
    /// 深空暗涌 · 全球排行榜窗口（v3.20.0 重绘，与成就窗口共用同一套星空金框视觉）：
    ///   · 6 个榜单标签：累计垂钓 / 累计渔获 / 稀有渔获 / 最大体长 / 图鉴收集 / 成就点数；
    ///   · 我的成绩条（青蓝渐变底板 + 左侧高亮条）；
    ///   · 8 行榜单（# 奖牌 / 玩家 / 成绩，前三名金银铜奖牌、自己高亮底板）；
    ///   · 底部分页（银河同款金边按钮）、刷新、状态提示；
    ///   · 圆形图标关闭按钮（不再用缺字形的 TMP「×」）。
    /// </summary>
    public static class LeaderboardWindow
    {
        private const float PanelW = 1520f, PanelH = 920f;
        private const float GridX = 229f, GridW = PanelW - GridX * 2f;
        private const float RowH = 35f, RowGap = 4f, HeaderTop = 407f;
        private const float TabH = 42f, TabGap = 7f, BtnBorder = 24f;

        private static bool _open;
        private static RectTransform _root, _panel;
        private static bool _subscribed;
        private static int _boundTab = -1;

        private sealed class TabBtn
        {
            public Image bg;
            public TextMeshProUGUI label;
        }

        private sealed class RowSlot
        {
            public GameObject root;
            public Image bg, medal;
            public TextMeshProUGUI rank, name, score, fish;
            public Image trophy;
        }

        private static readonly TabBtn[] _tabs = new TabBtn[LeaderboardService.BoardCount];
        private static readonly RowSlot[] _rows = new RowSlot[LeaderboardService.PageSize];
        private static TextMeshProUGUI _myScore, _myRank, _myBoard, _rangeText, _statusText, _centerText;
        private static TextMeshProUGUI _fishHeading, _scoreHeading;
        private static Image _refreshBg;
        private static Image _closeImg;
        private static string _lastLoadingDots;

        private static Sprite _spBtn, _spBtnHover;
        private static Sprite _spRow, _spRowAlt, _spRowSelf, _spMedal;
        private static Sprite _closeNormal, _closeHover, _refreshNormal, _refreshHover;

        public static bool IsOpen { get { return _open; } }

        public static void Open()
        {
            EnsureBuilt();
            if (_root == null) { _open = false; return; }
            FishExtraUi.FitOverlayPanel(_root, _panel, PanelW, PanelH);
            _open = true;
            _root.gameObject.SetActive(true);
            FishExtraUi.FitOverlayPanel(_root, _panel, PanelW, PanelH);
            try { _root.SetAsLastSibling(); } catch { }
            LeaderboardService.OpenTab(LeaderboardService.CurrentTab, false);
            RefreshView();
        }

        public static void Close()
        {
            _open = false;
            if (_root != null) _root.gameObject.SetActive(false);
            LeaderboardService.CancelPending();
        }

        public static void Toggle()
        {
            if (_open) Close(); else Open();
        }

        public static void Tick(float dt)
        {
            if (!_open) return;
            if (_root == null) { _open = false; LeaderboardService.CancelPending(); return; }
            if (LeaderboardService.Loading)
            {
                string dots = new string('.', 1 + (int)((Time.unscaledTime * 2f) % 4f));
                if (dots != _lastLoadingDots)
                {
                    _lastLoadingDots = dots;
                    RefreshView();
                }
            }
        }

        private static void OnServiceChanged()
        {
            if (_open) RefreshView();
        }

        // ------------------------------------------------------------------ 构建

        private static void EnsureSprites()
        {
            if (_spBtn == null) _spBtn = FishExtraUi.UiSprite("abyss_btn.png", 18f);
            if (_spBtnHover == null) _spBtnHover = FishExtraUi.UiSprite("abyss_btn_hover.png", 18f);
            if (_spRow == null) _spRow = FishExtraUi.UiSprite("abyss_row.png", 12f);
            if (_spRowAlt == null) _spRowAlt = FishExtraUi.UiSprite("abyss_row_alt.png", 12f);
            if (_spRowSelf == null) _spRowSelf = FishExtraUi.UiSprite("abyss_row_self.png", 12f);
            if (_spMedal == null) _spMedal = FishExtraUi.UiSprite("extra_medal.png");
            if (_closeNormal == null) _closeNormal = FishExtraUi.UiSprite("abyss_close.png");
            if (_closeHover == null) _closeHover = FishExtraUi.UiSprite("abyss_close_hover.png");
            if (_refreshNormal == null) _refreshNormal = FishExtraUi.UiSprite("abyss_btn.png", 18f);
            if (_refreshHover == null) _refreshHover = FishExtraUi.UiSprite("abyss_btn_hover.png", 18f);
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
                LeaderboardService.OnChanged += OnServiceChanged;
            }
            if (_root != null) return;
            CustomUIManager mgr = CustomUIManager.Instance;
            if (mgr == null) return;
            RectTransform layer = null;
            try { layer = mgr.GetLayerRoot("overlay"); } catch { }
            if (layer == null) return;
            _open = false;
            _boundTab = -1;
            EnsureSprites();

            _root = FishExtraUi.Rect("DredgeLeaderboardWindow", layer);
            FishExtraUi.PlaceStretch(_root, Vector2.zero, Vector2.one);
            Image dim = FishExtraUi.Image("dim", _root, new Color(0.025f, 0.012f, 0.035f, 0.58f), true);
            FishExtraUi.PlaceStretch(dim.rectTransform, Vector2.zero, Vector2.one);
            FishExtraUi.MakeButton(dim, Close, false);

            // 主面板：星空金框背景
            _panel = FishExtraUi.Rect("panel", _root);
            FishExtraUi.Place(_panel, 0.5f, 0.5f, 0.5f, 0.5f, 0f, 0f, PanelW, PanelH);
            Image panelImg = Sprite("panel_bg", _panel, FishExtraUi.UiSprite("abyss_bg_lb.png"), Image.Type.Simple, true);
            FishExtraUi.PlaceStretch(panelImg.rectTransform, Vector2.zero, Vector2.one);
            Button blocker = panelImg.gameObject.AddComponent<Button>();
            blocker.targetGraphic = panelImg;
            blocker.transition = Selectable.Transition.None;
            blocker.navigation = new Navigation { mode = Navigation.Mode.None };

            // v3.38.0：顶部深色横条压暗标题区，避免标题压在赐福风雕花边框上。
            Image headerBand = Sprite("header_band", _panel, FishExtraUi.UiSprite("abyss_row_alt.png", 12f), Image.Type.Sliced);
            FishExtraUi.Place(headerBand.rectTransform, 0f, 1f, 0f, 1f, GridX, -192f, GridW, 60f);
            headerBand.color = new Color(0.66f, 0.62f, 0.82f, 0.98f);

            // 标题区：左侧冠冕徽章 + 标题 + 副标题
            Sprite emblemSp = null;
            try { emblemSp = FishAchievements.CustomIcon("ach_crown"); } catch { }
            Image emblem = FishExtraUi.SpriteImage("emblem", _panel, emblemSp, Image.Type.Simple, Color.white, false);
            emblem.preserveAspect = true;
            FishExtraUi.Place(emblem.rectTransform, 0f, 1f, 0f, 1f, 242f, -201f, 43f, 43f);

            TextMeshProUGUI title = FishExtraUi.Tmp("title", _panel, Loc.T("lb.window.title"), 29f, FishExtraUi.GoldBright, true, TextAlignmentOptions.TopLeft);
            FishExtraUi.Place(title.rectTransform, 0f, 1f, 0f, 1f, 295f, -198f, 560f, 35f);
            title.characterSpacing = 0.8f;
            FishExtraUi.FitLabel(title);

            TextMeshProUGUI sub = seasonTitle = FishExtraUi.Tmp("subtitle", _panel, Loc.T("lb.window.subtitle",FishAchievements.NextReset), 15f, FishExtraUi.TextMuted, false, TextAlignmentOptions.TopLeft);
            FishExtraUi.Place(sub.rectTransform, 0f, 1f, 0f, 1f, 295f, -232f, 560f, 20f);
            FishExtraUi.FitLabel(sub);

            // 圆形图标关闭按钮
            _closeImg = Sprite("close_btn", _panel, _closeNormal, Image.Type.Simple, true);
            FishExtraUi.Place(_closeImg.rectTransform, 1f, 1f, 1f, 1f, -242f, -204f, 36f, 36f);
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

            // 刷新按钮（银河同款金边按钮，悬停切高亮贴图）
            _refreshBg = Sprite("refresh_btn", _panel, _refreshNormal, Image.Type.Sliced, true);
            FishExtraUi.Place(_refreshBg.rectTransform, 1f, 1f, 1f, 1f, -290f, -203f, 120f, 38f);
            FishExtraUi.MakeButton(_refreshBg, () => { LeaderboardService.Refresh(); }, false);
            TextMeshProUGUI refreshTxt = FishExtraUi.Tmp("label", _refreshBg.transform, Loc.T("lb.window.refresh"), 17f, FishExtraUi.GoldBright, true, TextAlignmentOptions.Center);
            FishExtraUi.PlaceStretch(refreshTxt.rectTransform, Vector2.zero, Vector2.one, 12f, 4f, 12f, 4f);
            FishExtraUi.FitLabel(refreshTxt);
            FishExtraUi.Hover(_refreshBg.gameObject,
                () => { if (_refreshHover != null) _refreshBg.sprite = _refreshHover; refreshTxt.color = FishExtraUi.TextMain; },
                () => { if (_refreshNormal != null) _refreshBg.sprite = _refreshNormal; refreshTxt.color = FishExtraUi.GoldBright; });

            // 榜单标签（6 个，银河金边按钮）
            float tabW = (GridW - TabGap * (LeaderboardService.BoardCount - 1)) / LeaderboardService.BoardCount;
            float tx = GridX;
            for (int i = 0; i < LeaderboardService.BoardCount; i++)
            {
                int idx = i;
                Image bg = Sprite("board_tab_" + i, _panel, _spBtn, Image.Type.Sliced, true);
                FishExtraUi.Place(bg.rectTransform, 0f, 1f, 0f, 1f, tx, -260f, tabW, TabH);
                FishExtraUi.MakeButton(bg, () =>
                {
                    if (LeaderboardService.Loading) return;
                    LeaderboardService.OpenTab(idx, true);
                });
                TextMeshProUGUI lab = FishExtraUi.Tmp("label", bg.transform, Loc.T(LeaderboardService.BoardTitleKeys[i]), 17f, FishExtraUi.TextMuted, true, TextAlignmentOptions.Center);
                FishExtraUi.PlaceStretch(lab.rectTransform, Vector2.zero, Vector2.one, 16f, 4f, 16f, 4f);
                lab.enableAutoSizing = true;
                lab.fontSizeMin = 9.5f;
                lab.fontSizeMax = 14f;
                FishExtraUi.FitLabel(lab);
                _tabs[i] = new TabBtn { bg = bg, label = lab };
                tx += tabW + TabGap;
            }

            // 我的成绩条
            Image myBg = Sprite("my_strip", _panel, FishExtraUi.UiSprite("abyss_strip.png", 14f), Image.Type.Sliced);
            FishExtraUi.Place(myBg.rectTransform, 0f, 1f, 0f, 1f, GridX, -309f, GridW, 58f);
            Image accent = FishExtraUi.Image("accent", myBg.transform, new Color32(196, 142, 255, 255));
            accent.rectTransform.anchorMin = new Vector2(0f, 0f);
            accent.rectTransform.anchorMax = new Vector2(0f, 1f);
            accent.rectTransform.pivot = new Vector2(0f, 0.5f);
            accent.rectTransform.anchoredPosition = new Vector2(9f, 0f);
            accent.rectTransform.sizeDelta = new Vector2(3f, -22f);

            TextMeshProUGUI myLab = FishExtraUi.Tmp("my_label", myBg.transform, Loc.T("lb.my.label"), 15f, FishExtraUi.TextMuted, false, TextAlignmentOptions.TopLeft);
            FishExtraUi.Place(myLab.rectTransform, 0f, 1f, 0f, 1f, 24f, -5f, 330f, 22f);
            FishExtraUi.FitLabel(myLab);
            _myScore = FishExtraUi.Tmp("my_score", myBg.transform, "", 26f, FishExtraUi.GoldBright, true, TextAlignmentOptions.BottomLeft);
            FishExtraUi.Place(_myScore.rectTransform, 0f, 0f, 0f, 0f, 24f, 4f, 320f, 29f);
            FishExtraUi.FitLabel(_myScore);
            _myRank = FishExtraUi.Tmp("my_rank", myBg.transform, "", 19f, FishExtraUi.TextMain, false, TextAlignmentOptions.Center);
            FishExtraUi.Place(_myRank.rectTransform, 0.5f, 0.5f, 0.5f, 0.5f, 0f, 0f, 350f, 30f);
            FishExtraUi.FitLabel(_myRank);
            _myBoard = FishExtraUi.Tmp("my_board", myBg.transform, "", 16f, FishExtraUi.TextMuted, false, TextAlignmentOptions.MidlineRight);
            FishExtraUi.Place(_myBoard.rectTransform, 1f, 0.5f, 1f, 0.5f, -22f, 0f, 315f, 28f);
            FishExtraUi.FitLabel(_myBoard);

            // 表头
            Image headBg = Sprite("table_head", _panel, _spRowAlt, Image.Type.Sliced);
            FishExtraUi.Place(headBg.rectTransform, 0f, 1f, 0f, 1f, GridX, -375f, GridW, 27f);
            TextMeshProUGUI colRank = FishExtraUi.Tmp("col_rank", headBg.transform, Loc.T("lb.col.rank"), 16f, FishExtraUi.TextMuted, true, TextAlignmentOptions.Center);
            FishExtraUi.Place(colRank.rectTransform, 0f, 0.5f, 0f, 0.5f, 10f, 0f, 84f, 25f);
            FishExtraUi.FitLabel(colRank);
            TextMeshProUGUI colName = FishExtraUi.Tmp("col_name", headBg.transform, Loc.T("lb.col.player"), 16f, FishExtraUi.TextMuted, true, TextAlignmentOptions.MidlineLeft);
            FishExtraUi.Place(colName.rectTransform, 0f, 0.5f, 0f, 0.5f, 112f, 0f, 540f, 25f);
            FishExtraUi.FitLabel(colName);
            _fishHeading = FishExtraUi.Tmp("fish_heading", headBg.transform, Loc.T("lb.singleFish"), 16f, FishExtraUi.TextMuted, true, TextAlignmentOptions.MidlineLeft);
            FishExtraUi.Place(_fishHeading.rectTransform, 0f, .5f, 0f, .5f, 365f, 0f, 465f, 25f);
            FishExtraUi.FitLabel(_fishHeading);
            TextMeshProUGUI colScore = FishExtraUi.Tmp("col_score", headBg.transform, Loc.T("lb.col.score"), 16f, FishExtraUi.TextMuted, true, TextAlignmentOptions.MidlineRight);
            FishExtraUi.Place(colScore.rectTransform, 1f, 0.5f, 1f, 0.5f, -26f, 0f, 320f, 25f);
            FishExtraUi.FitLabel(colScore);
            _scoreHeading=colScore;

            // 榜单行
            for (int i = 0; i < LeaderboardService.PageSize; i++)
            {
                _rows[i] = BuildRow(i, -(HeaderTop + 2f + i * (RowH + RowGap)));
            }

            // 中间提示（加载中 / 空榜 / 错误）
            _centerText = FishExtraUi.Tmp("center_text", _panel, "", 17f, FishExtraUi.TextMuted, false, TextAlignmentOptions.Center);
            FishExtraUi.Place(_centerText.rectTransform, 0.5f, 0.5f, 0.5f, 0.5f, 0f, -74f, 860f, 60f);
            _centerText.enableWordWrapping = true;
            _centerText.overflowMode = TextOverflowModes.Ellipsis;
            _centerText.maxVisibleLines = 2;

            // 状态行
            _statusText = FishExtraUi.Tmp("status", _panel, "", 15f, FishExtraUi.TextMuted, false, TextAlignmentOptions.MidlineLeft);
            FishExtraUi.Place(_statusText.rectTransform, 0f, 0f, 0f, 0f, GridX + 2f, 175f, GridW - 4f, 25f);
            FishExtraUi.FitLabel(_statusText);

            // 底栏
            Image footLine = FishExtraUi.Image("footer_line", _panel, new Color32(145, 106, 92, 170));
            FishExtraUi.Place(footLine.rectTransform, 0f, 0f, 0f, 0f, GridX, 166f, GridW, 1.5f);

            _rangeText = FishExtraUi.Tmp("range_text", _panel, "", 18f, FishExtraUi.TextMain, true, TextAlignmentOptions.Center);
            FishExtraUi.Place(_rangeText.rectTransform, 0.5f, 0f, 0.5f, 0f, 0f, 132f, 560f, 27f);
            FishExtraUi.FitLabel(_rangeText);

            _root.gameObject.SetActive(false);
        }

        private static RowSlot BuildRow(int index, float topY)
        {
            RowSlot r = new RowSlot();
            RectTransform outer = FishExtraUi.Rect("row_" + index, _panel);
            FishExtraUi.Place(outer, 0f, 1f, 0f, 1f, GridX, topY, GridW, RowH);
            r.root = outer.gameObject;

            r.bg = Sprite("bg", outer, _spRow, Image.Type.Sliced);
            FishExtraUi.PlaceStretch(r.bg.rectTransform, Vector2.zero, Vector2.one);
            Transform body = r.bg.transform;

            // 名次区：前三名带奖牌底；其余显示裸数字
            RectTransform rankWrap = FishExtraUi.Rect("rank_wrap", body);
            FishExtraUi.Place(rankWrap, 0f, 0.5f, 0f, 0.5f, 10f, 0f, 84f, 30f);
            r.medal = FishExtraUi.SpriteImage("medal", rankWrap, _spMedal, Image.Type.Simple, Color.white, false);
            FishExtraUi.Place(r.medal.rectTransform, 0.5f, 0.5f, 0.5f, 0.5f, 0f, 0f, 28f, 28f);
            r.rank = FishExtraUi.Tmp("rank", rankWrap, "", 17f, FishExtraUi.TextMain, true, TextAlignmentOptions.Center);
            FishExtraUi.PlaceStretch(r.rank.rectTransform, Vector2.zero, Vector2.one);
            FishExtraUi.FitLabel(r.rank);

            r.name = FishExtraUi.Tmp("name", body, "", 20f, FishExtraUi.TextMain, false, TextAlignmentOptions.MidlineLeft);
            FishExtraUi.Place(r.name.rectTransform, 0f, 0.5f, 0f, 0.5f, 112f, 0f, 590f, 31f);
            FishExtraUi.FitLabel(r.name);
            r.name.overflowMode = TextOverflowModes.Ellipsis;
            r.name.richText = false;
            r.fish = FishExtraUi.Tmp("fish", body, "", 17f, FishExtraUi.TextMain, false, TextAlignmentOptions.MidlineLeft);
            FishExtraUi.Place(r.fish.rectTransform, 0f, .5f, 0f, .5f, 365f, 0f, 465f, 31f);
            FishExtraUi.FitLabel(r.fish);
            r.trophy = FishExtraUi.Image("trophy",body,Color.white);
            r.trophy.sprite = FishExtraUi.UiSprite("codex_tab_ach_trophy_v2.png");
            r.trophy.preserveAspect = true;
            FishExtraUi.Place(r.trophy.rectTransform,0f,.5f,0f,.5f,365f,0f,28f,28f);
            r.trophy.gameObject.SetActive(false);
            r.score = FishExtraUi.Tmp("score", body, "", 22f, FishExtraUi.GoldBright, true, TextAlignmentOptions.MidlineRight);
            FishExtraUi.Place(r.score.rectTransform, 1f, 0.5f, 1f, 0.5f, -26f, 0f, 320f, 31f);
            FishExtraUi.FitLabel(r.score);
            return r;
        }

        // ------------------------------------------------------------------ 刷新

        private static TextMeshProUGUI seasonTitle;
        public static void RefreshView()
        {
            if (seasonTitle!=null) seasonTitle.text=Loc.T("lb.window.subtitle",FishAchievements.NextReset);
            if (_root == null) return;
            if (_boundTab != LeaderboardService.CurrentTab)
            {
                _boundTab = LeaderboardService.CurrentTab;
            }
            int tab = Mathf.Clamp(LeaderboardService.CurrentTab, 0, LeaderboardService.BoardCount - 1);
            bool loading = LeaderboardService.Loading;
            int local = LeaderboardService.LocalScore(tab);

            // 标签样式
            for (int i = 0; i < _tabs.Length; i++)
            {
                TabBtn t = _tabs[i];
                if (t == null) continue;
                bool sel = i == LeaderboardService.CurrentTab;
                if (t.bg != null)
                {
                    t.bg.sprite = sel ? _spBtnHover : _spBtn;
                    t.bg.color = Color.white;
                }
                t.label.color = sel ? FishExtraUi.GoldBright : FishExtraUi.TextMuted;
            }

            // 我的成绩条
            _myScore.text = LeaderboardService.FormatScore(tab, local);
            string loadDots = "";
            if (loading) loadDots = new string('.', 1 + (int)((Time.unscaledTime * 2f) % 4f));
            if (loading && !LeaderboardService.HasLoadedPage)
            {
                _myRank.text = Loc.T("lb.my.loading") + loadDots;
                _myBoard.text = "";
            }
            else if (LeaderboardService.HasMyRank)
            {
                _myRank.text = Loc.T("lb.my.rank", LeaderboardService.MyRank, LeaderboardService.TotalPlayers);
                _myBoard.text = LeaderboardService.HasFish(tab) && !string.IsNullOrEmpty(LeaderboardService.MyFish) && LeaderboardService.MyFish != "—"
                    ? LeaderboardService.MyFish + "  /  " + LeaderboardService.FormatScore(tab, LeaderboardService.MyBoardScore)
                    : Loc.T("lb.my.boardScore", LeaderboardService.FormatScore(tab, LeaderboardService.MyBoardScore));
            }
            else
            {
                _myRank.text = local > 0 ? Loc.T("lb.my.unranked") : Loc.T("lb.my.noscore");
                _myBoard.text = "";
            }

            // 行
            bool showFish=LeaderboardService.HasFish(tab);
            _fishHeading.gameObject.SetActive(showFish);
            _fishHeading.text = Loc.T("lb.singleFish");
            _scoreHeading.text = Loc.T(tab==1 ? "lb.catchCount" : tab==5 ? "lb.boxCount" : tab==6 ? "lb.catchCount" : "lb.col.score");
            int rowCount = LeaderboardService.Rows.Count;
            ulong selfId = LeaderboardService.SelfIdOrZero();
            for (int i = 0; i < _rows.Length; i++)
            {
                RowSlot r = _rows[i];
                if (r == null) continue;
                bool show = LeaderboardService.First + i < rowCount;
                r.root.SetActive(show);
                if (!show) continue;
                LeaderboardRow row = LeaderboardService.Rows[LeaderboardService.First + i];
                bool self = selfId != 0UL && row.SteamId == selfId;

                if (r.bg != null)
                {
                    r.bg.sprite = self ? _spRowSelf : (i % 2 == 0 ? _spRow : _spRowAlt);
                    r.bg.color = Color.white;
                }
                r.rank.text = "#" + row.Rank;
                bool top3 = row.Rank >= 1 && row.Rank <= 3;
                if (r.medal != null)
                {
                    r.medal.gameObject.SetActive(top3);
                    if (row.Rank == 1) r.medal.color = new Color32(255, 216, 107, 255);
                    else if (row.Rank == 2) r.medal.color = new Color32(206, 214, 222, 255);
                    else r.medal.color = new Color32(222, 158, 100, 255);
                }
                if (top3) r.rank.color = new Color32(18, 28, 40, 255);
                else r.rank.color = self ? FishExtraUi.GoldBright : FishExtraUi.TextMuted;

                r.name.rectTransform.sizeDelta = new Vector2(showFish ? 238f : 590f,31f);
                r.score.rectTransform.sizeDelta = new Vector2(showFish ? 194f : 320f,31f);
                r.fish.gameObject.SetActive(showFish);
                string prefix = "[" + Loc.T("gf.trophy") + "] ";
                bool medal = showFish && r.trophy.sprite != null && row.Fish.StartsWith(prefix, System.StringComparison.Ordinal);
                r.trophy.gameObject.SetActive(medal);
                if (showFish)
                {
                    float dx = medal ? 30f : 0f;
                    FishExtraUi.Place(r.fish.rectTransform,0f,.5f,0f,.5f,365f+dx,0f,465f-dx,31f);
                    r.fish.text = medal ? row.Fish.Substring(prefix.Length) : row.Fish;
                }
                r.name.text = row.Name ?? "";
                r.name.color = self ? FishExtraUi.GoldBright : FishExtraUi.TextMain;
                r.name.fontStyle = self ? FontStyles.Bold : FontStyles.Normal;
                r.score.text = LeaderboardService.FormatScore(tab, row.Score);
                r.score.color = self ? FishExtraUi.GoldBright : FishExtraUi.Gold;
            }

            _rangeText.text = rowCount == 0 ? "" : (LeaderboardService.First + 1) + "–" +
                Mathf.Min(rowCount, LeaderboardService.First + LeaderboardService.PageSize) + " / " + rowCount;

            // 状态行
            if (LeaderboardService.IsError)
            {
                _statusText.text = LeaderboardService.Message ?? "";
                _statusText.color = FishExtraUi.Red;
            }
            else if (!string.IsNullOrEmpty(LeaderboardService.Message))
            {
                _statusText.text = LeaderboardService.Message;
                _statusText.color = FishExtraUi.Gold;
            }
            else if (!loading && LeaderboardService.HasLoadedPage)
            {
                _statusText.text = Loc.T("lb.status.synced");
                _statusText.color = new Color32(185, 192, 211, 255);
            }
            else
            {
                _statusText.text = "";
            }

            // 中央提示
            bool showCenter = false;
            string center = "";
            Color cc = FishExtraUi.TextMuted;
            if (loading && rowCount == 0)
            {
                showCenter = true;
                center = Loc.T("lb.loading");
                cc = FishExtraUi.TextMuted;
            }
            else if (!loading && rowCount == 0)
            {
                showCenter = true;
                if (LeaderboardService.IsError)
                {
                    center = LeaderboardService.Message ?? Loc.T("lb.err.unknown");
                    cc = FishExtraUi.Red;
                }
                else
                {
                    center = Loc.T("lb.empty");
                    cc = FishExtraUi.TextMuted;
                }
            }
            _centerText.gameObject.SetActive(showCenter);
            if (showCenter)
            {
                _centerText.text = center;
                _centerText.color = cc;
            }
        }
    }
}