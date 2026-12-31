using System;
using HarmonyLib;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace DredgeFishing
{
    // Own both controls. Never add content to the shared status section.
    internal static class StatusSanityBar
    {
        private const float CardW = 1080f;
        private const float CardH = 196f;
        private const float CardY = 48f;
        private const float TrackX = 160f;
        private const float TrackW = 862f;
        private const float TrackH = 30f;
        private const float TrackPad = 4f;
        private const float TrackY = -24f;

        private const string PageId = "DredgeSanityPage";
        private const string TabId = "DredgeSanityTab";

        internal static string TodaySummary()
        {
            int casts = StoreStation.Instance != null && TideRoomState.SanityFishDay == StoreStation.Instance.dayCounter
                ? TideRoomState.SanityFishCount : 0;
            return Loc.T("sanity.today", casts, Math.Max(0, SanitySystem.CastFreeLimit - casts),
                SanitySystem.AberrationMul.ToString("0.#"));
        }

        internal static int StateIndex(int val) => val >= SanitySystem.T_Unease ? 0
            : val >= SanitySystem.T_Distort ? 1 : val >= SanitySystem.T_Deep ? 2
            : val >= SanitySystem.T_Mad ? 3 : 4;

        internal static string StateKey(int val)
        {
            switch (StateIndex(val))
            {
                case 0: return "sanity.tab.lucid";
                case 1: return "sanity.tab.unease";
                case 2: return "sanity.tab.distort";
                case 3: return "sanity.tab.deep";
                default: return "sanity.tab.mad";
            }
        }

        internal static void FillActiveBlessings(System.Collections.Generic.List<BlessEntry> active)
        {
            active.Clear();
            foreach (var entry in TideRoomState.Blessings)
                if (entry != null && entry.id > 0 && entry.left > 0) active.Add(entry);
        }

        internal static void Hide(AdvCalendarUIManager mgr)
        {
            if (mgr.statusSection == null || mgr.statusButton == null) return;
            var page = mgr.statusSection.transform.parent.Find(PageId);
            if (page != null) page.gameObject.SetActive(false);
            var tab = mgr.statusButton.transform.parent.Find(TabId);
            if (tab != null) tab.GetComponent<Image>().color = mgr.normalColor;
        }

        private static TextMeshProUGUI Label(Transform parent, string key, float x, float y, float w,
            float h, float size, Color ink, TextMeshProUGUI style, bool wrap = false)
        {
            var t = MakeTmp(key, parent, Loc.T(key), size, ink, true,
                wrap ? TextAlignmentOptions.MidlineLeft : TextAlignmentOptions.Center, style);
            FishExtraUi.Place(t.rectTransform, .5f, .5f, .5f, .5f, x, y, w, h);
            FishExtraUi.FitLabel(t);
            t.enableWordWrapping = wrap;
            return t;
        }

        internal static void Ensure(AdvCalendarUIManager mgr)
        {
            if (mgr.statusSection == null || mgr.statusButton == null || mgr.calendarButton == null) return;
            var src = (RectTransform)mgr.statusButton.transform;
            var calendar = (RectTransform)mgr.calendarButton.transform;
            var host = (RectTransform)mgr.statusSection.transform;
            var existing = src.parent.Find(TabId);
            if (existing != null)
            {
                existing.GetComponentInChildren<TextMeshProUGUI>(true).text = Loc.T("sanity.page");
                var existingPage = host.parent.Find(PageId);
                if (existingPage != null)
                    foreach (var label in existingPage.GetComponentsInChildren<TextMeshProUGUI>(true))
                        SetCalendarFont(label, (label.fontStyle & FontStyles.Bold) != 0, null);
                BindTab(calendar, (RectTransform)existing);
                return;
            }

            // Match the native page coordinate space without cloning its children or any third-party UI.
            var page = FishExtraUi.Rect(PageId, host.parent);
            page.gameObject.SetActive(false);
            page.gameObject.AddComponent<LayoutElement>().ignoreLayout = true;
            page.anchorMin = host.anchorMin;
            page.anchorMax = host.anchorMax;
            page.pivot = host.pivot;
            page.sizeDelta = host.sizeDelta;
            page.anchoredPosition = host.anchoredPosition;
            page.localScale = host.localScale;
            var style = src.GetComponentInChildren<TextMeshProUGUI>(true);
            var ink = new Color32(74, 55, 47, 255);
            var red = new Color32(140, 46, 37, 255);
            var top = FishExtraUi.Rect("SanityOverview", page);
            FishExtraUi.Place(top, .5f, .5f, .5f, .5f, 0, 0, CardW, 380);
            Build(mgr, top);
            var shortcut = FishExtraUi.Image("RoomShortcut", page, new Color(.19f,.32f,.29f,1f), true);
            FishExtraUi.Place(shortcut.rectTransform,.5f,.5f,.5f,.5f,324,202,264,60);
            Label(shortcut.transform,"room.entryTitle",0,0,250,54,28,Color.white,style);
            var openRoom=shortcut.gameObject.AddComponent<Button>();
            openRoom.targetGraphic=shortcut;
            openRoom.onClick.AddListener(()=>{
                if (TideRoomEntry.CanEnterFromCalendar()) {
                    mgr.CloseUI();
                    TideRoomUI.Open();
                }
            });
            var summary = Label(page, "sanity.page", -177, 202, 710, 58, 30, red, style);
            var help = FishExtraUi.Rect("Help", page);
            FishExtraUi.Place(help, .5f, .5f, .5f, .5f, 0, -202, CardW, 272);
            var labels = new TextMeshProUGUI[6];
            string[] keys = { "sanity.gain", "sanity.loss", "sanity.effect" };
            for (int i = 0; i < keys.Length; i++)
            {
                float y = 90 - 90 * i;
                var band = FishExtraUi.Image("Row", help, new Color(0.58f, .24f, .08f, i == 1 ? .05f : .11f));
                FishExtraUi.Place(band.rectTransform, .5f, .5f, .5f, .5f, 0, y, CardW, 86);
                labels[i*2] = Label(help, keys[i], -443, y, 180, 74, 26, red, style);
                labels[i*2+1] = Label(help, keys[i]+".body", 96, y, 858, 82, 23, ink, style, true);
            }
            var gifts = FishExtraUi.Rect("Blessings", page);
            FishExtraUi.Place(gifts, .5f, .5f, .5f, .5f, 0, -202, CardW, 272);
            var heading = Label(gifts, "altar.blessTitle", 0, 110, 830, 50, 27, red, style);
            var names = new TextMeshProUGUI[2];
            var effects = new TextMeshProUGUI[2];
            for (int i = 0; i < 2; i++)
            {
                float y = 27 - i * 108;
                var band = FishExtraUi.Image("BlessingRow", gifts, new Color(.58f,.24f,.08f,.09f));
                FishExtraUi.Place(band.rectTransform,.5f,.5f,.5f,.5f,0,y,CardW,102);
                names[i] = Label(band.transform, "altar.blessingNone", -360, 0, 328, 86, 25, red, style, true);
                effects[i] = Label(band.transform, "altar.blessingNone", 170, 0, 704, 92, 23, ink, style, true);
            }
            var prev = PageButton(gifts, -486, "◀", style);
            var next = PageButton(gifts, 486, "▶", style);
            var active = new System.Collections.Generic.List<BlessEntry>();
            int index = 0;
            Action render = () => {
                int pages = (active.Count + 1) / 2;
                heading.text = Loc.T("altar.blessTitle") + (pages > 1 ? $"   {index+1} / {pages}" : "");
                prev.gameObject.SetActive(pages > 1);
                next.gameObject.SetActive(pages > 1);
                for (int i = 0; i < 2; i++)
                {
                    int pos = index * 2 + i;
                    names[i].transform.parent.gameObject.SetActive(pos < active.Count || (i == 0 && active.Count == 0));
                    if (pos < active.Count)
                    {
                        var entry = active[pos];
                        names[i].text = AltarSystem.BlessingName(entry.id) + "\n" + Loc.T("altar.blessingLeft", entry.left);
                        effects[i].text = AltarSystem.BlessingDesc(entry.id);
                    }
                    else
                    {
                        names[i].text = Loc.T("altar.blessingNone");
                        effects[i].text = Loc.T("altar.blessingNeed", AltarSystem.BlessingThreshold);
                    }
                }
            };
            prev.onClick.AddListener(() => { index = index > 0 ? index - 1 : (active.Count - 1) / 2; render(); });
            next.onClick.AddListener(() => { index = (index + 1) * 2 < active.Count ? index + 1 : 0; render(); });
            var toggle = FishExtraUi.Image("HelpToggle", page, new Color(.28f,.28f,.28f,.13f), true);
            FishExtraUi.Place(toggle.rectTransform, .5f, .5f, .5f, .5f, 506, 202, 66, 60);
            var glyph = MakeTmp("Question", toggle.transform, "?", 37, new Color32(88,87,84,255), true,
                TextAlignmentOptions.Center, style);
            FishExtraUi.Place(glyph.rectTransform,.5f,.5f,.5f,.5f,0,0,66,60);
            var question = toggle.gameObject.AddComponent<Button>();
            question.targetGraphic = toggle;
            question.onClick.AddListener(() => {
                help.gameObject.SetActive(!help.gameObject.activeSelf);
                gifts.gameObject.SetActive(!help.gameObject.activeSelf);
                glyph.text = help.gameObject.activeSelf ? "×" : "?";
            });

            // Copy only the visual style. Cloning the vanilla button would copy persistent status callbacks.
            var tab = FishExtraUi.Image(TabId, src.parent, mgr.normalColor, true);
            tab.gameObject.AddComponent<LayoutElement>().ignoreLayout = true;
            tab.sprite = mgr.statusButton.image.sprite;
            tab.type = mgr.statusButton.image.type;
            var nativeText = src.GetComponentInChildren<TextMeshProUGUI>(true);
            var caption = Label(tab.transform, "sanity.page", 0, 0, 0, 0,
                nativeText != null ? nativeText.fontSize : 28, nativeText != null ? nativeText.color : Color.white, nativeText);
            caption.rectTransform.anchorMin = Vector2.zero;
            caption.rectTransform.anchorMax = Vector2.one;
            caption.rectTransform.sizeDelta = new Vector2(-8, -2);
            var button = tab.gameObject.AddComponent<Button>();
            button.targetGraphic = tab;
            button.onClick.AddListener(() => {
                mgr.OnAnySectionButtonClicked();
                tab.color = mgr.selectedColor;
                shortcut.gameObject.SetActive(TideRoomEntry.CanEnterFromCalendar());
                summary.text = TodaySummary();
                foreach (var label in labels) label.text = Loc.T(label.gameObject.name);
                FillActiveBlessings(active);
                index = 0;
                render();
                gifts.gameObject.SetActive(true);
                glyph.text = "?";
                help.gameObject.SetActive(false);
                page.gameObject.SetActive(true);
            });
            BindTab(calendar, tab.rectTransform);
        }

        private static Button PageButton(Transform parent, float x, string sign, TextMeshProUGUI style)
        {
            var bg = FishExtraUi.Image(sign, parent, new Color(.52f,.21f,.11f,.16f), true);
            FishExtraUi.Place(bg.rectTransform,.5f,.5f,.5f,.5f,x,110,100,52);
            var text = MakeTmp("Arrow", bg.transform, sign, 26, new Color32(140,46,37,255), true, TextAlignmentOptions.Center, style);
            FishExtraUi.Place(text.rectTransform,.5f,.5f,.5f,.5f,0,0,98,50);
            var button = bg.gameObject.AddComponent<Button>();
            button.targetGraphic = bg;
            return button;
        }

        private static void BindTab(RectTransform calendar, RectTransform tab)
        {
            var anchor = tab.GetComponent<SanityTabAnchor>();
            if (anchor == null) anchor = tab.gameObject.AddComponent<SanityTabAnchor>();
            anchor.Bind(calendar, tab);
        }

        // Follow only our own tab, leaving vanilla and other mods' layouts untouched.
        internal static void PositionTab(RectTransform calendar, RectTransform tab)
        {
            if (calendar == null || tab == null) return;
            float w = calendar.rect.width, h = calendar.rect.height;
            if (w <= 0 || h <= 0) return;
            var size = new Vector2(w * .72f, h);
            var pivot = new Vector2(1, .5f);
            var position = calendar.TransformPoint(new Vector3(calendar.rect.xMin - w * .045f,
                calendar.rect.center.y, 0));
            if (tab.localScale != calendar.localScale) tab.localScale = calendar.localScale;
            if (tab.pivot != pivot) tab.pivot = pivot;
            if (tab.sizeDelta != size) tab.sizeDelta = size;
            if (tab.position != position) tab.position = position;
        }

        private static void Build(AdvCalendarUIManager mgr, Transform host)
        {
            TextMeshProUGUI style = mgr.statusButton.GetComponentInChildren<TextMeshProUGUI>(true);

            RectTransform card = FishExtraUi.Rect("DredgeSanityCard", host);
            card.anchorMin = card.anchorMax = new Vector2(0.5f, 0.5f);
            card.pivot = new Vector2(0.5f, 0.5f);
            card.anchoredPosition = new Vector2(0f, CardY);
            card.sizeDelta = new Vector2(CardW, CardH);

            Sprite spPanel = DredgeFishingMod.LoadUiSprite("status_sanity_panel.png");
            Sprite spTrack = DredgeFishingMod.LoadUiSprite("status_sanity_track.png");
            Sprite spFill = DredgeFishingMod.LoadUiSprite("status_sanity_fill.png");
            Sprite spMedal = DredgeFishingMod.LoadUiSprite("status_sanity_medallion.png");
            Sprite spAura = DredgeFishingMod.LoadUiSprite("status_sanity_aura.png");
            Sprite spPill = DredgeFishingMod.LoadUiSprite("status_sanity_pill.png", new Vector4(16f, 16f, 16f, 16f));
            Sprite spCursor = DredgeFishingMod.LoadUiSprite("status_sanity_cursor.png");

            // 投影
            Image shadow = FishExtraUi.SpriteImage("Shadow", card, spPanel, Image.Type.Simple, new Color(0.22f, 0.08f, 0.06f, 0.28f));
            FishExtraUi.Place(shadow.rectTransform, 0.5f, 0.5f, 0.5f, 0.5f, 0f, -6f, CardW - 8f, CardH - 4f);

            // 面板
            Image bg = FishExtraUi.SpriteImage("Panel", card, spPanel, Image.Type.Simple, Color.white);
            FishExtraUi.Place(bg.rectTransform, 0.5f, 0.5f, 0.5f, 0.5f, 0f, 0f, CardW, CardH);

            // 邪眼柔光 + 徽章
            Image aura = FishExtraUi.SpriteImage("Aura", card, spAura, Image.Type.Simple, new Color(0.36f, 0.75f, 0.66f, 0.0f));
            FishExtraUi.Place(aura.rectTransform, 0f, 0.5f, 0.5f, 0.5f, 76f, 0f, 170f, 170f);
            Image medal = FishExtraUi.SpriteImage("Medallion", card, spMedal, Image.Type.Simple, Color.white);
            FishExtraUi.Place(medal.rectTransform, 0f, 0.5f, 0.5f, 0.5f, 76f, 0f, 130f, 130f);

            // 标题
            var title = MakeTmp("Title", card, Loc.T("sanity.tab.title"), 32f,
                new Color32(143, 47, 43, 255), true, TextAlignmentOptions.MidlineLeft, style);
            FishExtraUi.Place(title.rectTransform, 0f, 0.5f, 0f, 0.5f, 162f, 52f, 300f, 46f);

            // 状态胶囊（宽度随文字自适应）
            RectTransform pillRt = FishExtraUi.Rect("StatePill", card);
            FishExtraUi.Place(pillRt, 0f, 0.5f, 0f, 0.5f, 162f, 8f, 96f, 30f);
            Image pillBg = FishExtraUi.SpriteImage("Bg", pillRt, spPill, Image.Type.Sliced, new Color32(63, 122, 107, 255));
            FishExtraUi.PlaceStretch(pillBg.rectTransform, Vector2.zero, Vector2.one, 0f, 0f, 0f, 0f);
            var pillText = MakeTmp("Text", pillRt, Loc.T("sanity.tab.lucid"), 18f,
                new Color32(247, 236, 207, 255), true, TextAlignmentOptions.Center, style);
            FishExtraUi.PlaceStretch(pillText.rectTransform, Vector2.zero, Vector2.one, 8f, 1f, 8f, 1f);

            // 右侧数值
            var value = MakeTmp("Value", card, "100", 46f,
                new Color32(47, 107, 93, 255), true, TextAlignmentOptions.MidlineRight, style);
            FishExtraUi.Place(value.rectTransform, 1f, 0.5f, 1f, 0.5f, -142f, 52f, 126f, 56f);
            var maxText = MakeTmp("Max", card, "/ " + SanitySystem.MaxSanity, 21f,
                new Color32(157, 96, 70, 255), false, TextAlignmentOptions.MidlineRight, style);
            FishExtraUi.Place(maxText.rectTransform, 1f, 0.5f, 1f, 0.5f, -58f, 50f, 82f, 38f);

            // 进度槽
            RectTransform track = FishExtraUi.Rect("Track", card);
            FishExtraUi.Place(track, 0f, 0.5f, 0f, 0.5f, TrackX, TrackY, TrackW, TrackH);
            Image trackImg = FishExtraUi.SpriteImage("Bg", track, spTrack, Image.Type.Simple, Color.white);
            FishExtraUi.PlaceStretch(trackImg.rectTransform, Vector2.zero, Vector2.one, 0f, 0f, 0f, 0f);

            float innerW = TrackW - TrackPad * 2f;
            float innerH = TrackH - TrackPad * 2f - 4f;

            var fillGo = new GameObject("Fill", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            RectTransform fillRt = fillGo.GetComponent<RectTransform>();
            fillRt.SetParent(track, false);
            fillRt.anchorMin = new Vector2(0f, 0.5f);
            fillRt.anchorMax = new Vector2(0f, 0.5f);
            fillRt.pivot = new Vector2(0f, 0.5f);
            fillRt.anchoredPosition = new Vector2(TrackPad, 0f);
            fillRt.sizeDelta = new Vector2(innerW, innerH);
            Image fillImg = fillGo.GetComponent<Image>();
            fillImg.sprite = spFill;
            fillImg.type = Image.Type.Filled;
            fillImg.fillMethod = Image.FillMethod.Horizontal;
            fillImg.fillOrigin = (int)Image.OriginHorizontal.Left;
            fillImg.fillAmount = 1f;
            fillImg.raycastTarget = false;
            fillImg.preserveAspect = false;

            // 阈值刻度（60 不安 / 40 扭曲 / 25 深渊 / 10 疯狂）与游标
            float[] ticks = { 0.10f, 0.25f, 0.40f, 0.60f };
            string[] tickLabels = { "10", "25", "40", "60" };
            for (int i = 0; i < ticks.Length; i++)
            {
                float tx = TrackPad + innerW * ticks[i];
                Image tick = FishExtraUi.Image("Tick" + tickLabels[i], track, new Color(1f, 0.96f, 0.82f, 0.52f));
                tick.sprite = null;
                FishExtraUi.Place(tick.rectTransform, 0f, 0.5f, 0.5f, 0.5f, tx, 0f, 2f, innerH - 4f);
                tick.raycastTarget = false;

                var tl = MakeTmp("TickLabel" + tickLabels[i], card, tickLabels[i], 16f,
                    new Color32(147, 87, 63, 235), false, TextAlignmentOptions.Center, style);
                FishExtraUi.Place(tl.rectTransform, 0f, 0.5f, 0.5f, 0.5f, TrackX + tx, -53f, 46f, 20f);
            }

            Image cursor = FishExtraUi.SpriteImage("Cursor", track, spCursor, Image.Type.Simple, Color.white);
            FishExtraUi.Place(cursor.rectTransform, 0f, 0.5f, 0.5f, 0.5f, TrackPad + innerW, 0f, 20f, 20f);

            // 底部说明（字号自适应，长外文不溢出）
            var caption = MakeTmp("Caption", card, Loc.T("sanity.tab.hint"), 17f,
                new Color32(138, 86, 65, 245), false, TextAlignmentOptions.MidlineLeft, style);
            caption.enableAutoSizing = true;
            caption.fontSizeMin = 11f;
            caption.fontSizeMax = 17f;
            caption.overflowMode = TextOverflowModes.Ellipsis;
            FishExtraUi.Place(caption.rectTransform, 0f, 0.5f, 0f, 0.5f, 162f, -78f, 860f, 22f);

            var view = card.gameObject.AddComponent<StatusSanityBarView>();
            view.Bind(card, title, pillRt, pillBg, pillText, value, maxText, fillImg, cursor, aura, caption, style);
            Debug.Log("[DredgeFishing] sanity page created");
        }

        // The vanilla wealth counters use a Latin/number-only atlas. Select the
        // game's language-bearing font and its own material, not the counter material.
        private static void SetCalendarFont(TextMeshProUGUI target, bool bold, TextMeshProUGUI fallback)
        {
            if (target == null) return;
            TMP_FontAsset font = null;
            var loader = FontLoader.Instance;
            if (loader != null)
            {
                switch (Loc.CurrentLanguage)
                {
                    case "zh": font = loader.simplifiedChineseFont; break;
                    case "ja": font = loader.japaneseFont; break;
                    case "ko": font = loader.koreanFont; break;
                    default: font = bold ? loader.notoSans_Bold : loader.notoSans_Normal; break;
                }
            }
            if (font == null) font = fallback != null ? fallback.font : null;
            if (font == null) font = FishExtraUi.ResolveFont(bold);
            if (font == null) return;
            if (target.font != font) target.font = font;
            if (font.material != null && target.fontSharedMaterial != font.material)
                target.fontSharedMaterial = font.material;
        }

        internal static TextMeshProUGUI MakeTmp(string name, Transform parent, string text, float size, Color color,
            bool bold, TextAlignmentOptions align, TextMeshProUGUI style)
        {
            GameObject go = new GameObject(name, typeof(RectTransform), typeof(TextMeshProUGUI));
            RectTransform rt = (RectTransform)go.transform;
            rt.SetParent(parent, false);
            TextMeshProUGUI t = go.GetComponent<TextMeshProUGUI>();
            SetCalendarFont(t, bold, style);
            t.fontSize = size;
            t.color = color;
            t.fontStyle = bold ? FontStyles.Bold : FontStyles.Normal;
            t.alignment = align;
            t.richText = false;
            t.enableWordWrapping = false;
            t.enableAutoSizing = false;
            t.overflowMode = TextOverflowModes.Overflow;
            t.raycastTarget = false;
            t.text = text ?? "";
            return t;
        }
    }

    internal sealed class SanityTabAnchor : MonoBehaviour
    {
        private RectTransform calendar, tab;
        internal void Bind(RectTransform source, RectTransform ownTab)
        {
            calendar = source;
            tab = ownTab;
            StatusSanityBar.PositionTab(calendar, tab);
        }
        private void LateUpdate() => StatusSanityBar.PositionTab(calendar, tab);
    }

    /// <summary>状态页理智条视图：每次打开/每帧刷新数值、颜色、胶囊宽度与低理智脉动。</summary>
    internal sealed class StatusSanityBarView : MonoBehaviour
    {
        private RectTransform _card, _pillRt;
        private TextMeshProUGUI _title, _pillText, _value, _maxText, _caption;
        private Image _pillBg, _fill, _cursor, _aura;
        private TextMeshProUGUI _style;
        private string _lastStateKey, _lastTitleKey, _lastHintKey;
        private int _lastVal = -1;

        private const float TrackW = 862f, TrackPad = 4f;

        private static readonly Color[] StatePill =
        {
            new Color32(63, 122, 107, 255),   // 清醒
            new Color32(165, 109, 44, 255),   // 不安
            new Color32(178, 80, 40, 255),    // 认知扭曲
            new Color32(140, 46, 46, 255),    // 深渊凝视
            new Color32(109, 22, 34, 255),    // 疯狂
        };
        private static readonly Color[] StateInk =
        {
            new Color32(47, 107, 93, 255),
            new Color32(154, 91, 37, 255),
            new Color32(164, 67, 34, 255),
            new Color32(127, 36, 39, 255),
            new Color32(109, 22, 34, 255),
        };
        private static readonly Color[] StateGlow =
        {
            new Color(0.36f, 0.75f, 0.66f, 1f),
            new Color(0.90f, 0.66f, 0.30f, 1f),
            new Color(0.93f, 0.45f, 0.22f, 1f),
            new Color(0.82f, 0.24f, 0.24f, 1f),
            new Color(0.72f, 0.12f, 0.22f, 1f),
        };
        private static readonly string[] StateKeys =
        {
            "sanity.tab.lucid", "sanity.tab.unease", "sanity.tab.distort", "sanity.tab.deep", "sanity.tab.mad"
        };

        public void Bind(RectTransform card, TextMeshProUGUI title, RectTransform pillRt, Image pillBg,
            TextMeshProUGUI pillText, TextMeshProUGUI value, TextMeshProUGUI maxText, Image fill,
            Image cursor, Image aura, TextMeshProUGUI caption, TextMeshProUGUI style)
        {
            _card = card; _title = title; _pillRt = pillRt; _pillBg = pillBg; _pillText = pillText;
            _value = value; _maxText = maxText; _fill = fill; _cursor = cursor; _aura = aura;
            _caption = caption; _style = style;
        }

        private void OnEnable()
        {
            _lastTitleKey = _lastHintKey = _lastStateKey = null;
            Refresh();
        }
        private void Update() { Refresh(); }

        private void Refresh()
        {
            try
            {
                if (_card == null || _fill == null) return;
                int val = Mathf.Clamp(SanitySystem.Value, 0, SanitySystem.MaxSanity);
                int state = StatusSanityBar.StateIndex(val);

                string titleKey = "sanity.tab.title";
                string hintKey = "sanity.tab.hint";
                if (_title != null && _lastTitleKey != titleKey)
                {
                    _title.text = Loc.T(titleKey);
                    _lastTitleKey = titleKey;
                }
                if (_caption != null && _lastHintKey != hintKey)
                {
                    _caption.text = Loc.T(hintKey);
                    _lastHintKey = hintKey;
                }

                string sk = StatusSanityBar.StateKey(val);
                if (_pillText != null && _lastStateKey != sk)
                {
                    _pillText.text = Loc.T(sk);
                    _lastStateKey = sk;
                    // 胶囊宽度跟随文字
                    float tw = 64f;
                    try { tw = _pillText.GetPreferredValues(_pillText.text).x; } catch { }
                    float pw = Mathf.Clamp(tw + 24f, 62f, 300f);
                    if (_pillRt != null)
                    {
                        Vector2 sz = _pillRt.sizeDelta; sz.x = pw; _pillRt.sizeDelta = sz;
                    }

                }

                if (_lastVal != val)
                {
                    _lastVal = val;
                    if (_value != null) _value.text = val.ToString();
                }
                if (_maxText != null && _maxText.text != "/ " + SanitySystem.MaxSanity)
                    _maxText.text = "/ " + SanitySystem.MaxSanity;

                float ratio = Mathf.Clamp01(val / (float)SanitySystem.MaxSanity);
                if (_fill != null) _fill.fillAmount = ratio;
                if (_cursor != null)
                {
                    float x = TrackPad + (TrackW - TrackPad * 2f) * ratio;
                    RectTransform crt = _cursor.rectTransform;
                    crt.anchoredPosition = new Vector2(x, 0f);
                }

                Color pill = StatePill[state];
                Color ink = StateInk[state];
                Color glow = StateGlow[state];
                if (_pillBg != null) _pillBg.color = pill;
                if (_value != null) _value.color = ink;

                // 低理智：徽章柔光与游标缓慢脉动；理智 ≥ 40 时只保留柔和呼吸
                float t = Time.unscaledTime;
                bool danger = val < SanitySystem.T_Distort;
                bool critical = val < SanitySystem.T_Mad;
                float speed = critical ? 5.2f : (danger ? 3.6f : 1.5f);
                float pulse = 0.5f + 0.5f * Mathf.Sin(t * speed);
                if (_aura != null)
                {
                    Color ac = glow;
                    ac.a = danger ? Mathf.Lerp(0.16f, 0.50f, pulse) : Mathf.Lerp(0.05f, 0.12f, pulse);
                    _aura.color = ac;
                }
                if (_cursor != null)
                {
                    float s = danger ? (1f + 0.10f * pulse) : 1f;
                    _cursor.rectTransform.localScale = new Vector3(s, s, 1f);
                    _cursor.color = Color.Lerp(Color.white, ink, 0.35f);
                }
            }
            catch { }
        }
    }

    [HarmonyPatch(typeof(AdvCalendarUIManager), nameof(AdvCalendarUIManager.OnAnySectionButtonClicked))]
    internal static class SanitySectionResetPatch
    {
        private static void Postfix(AdvCalendarUIManager __instance) => StatusSanityBar.Hide(__instance);
    }

    [HarmonyPatch(typeof(AdvCalendarUIManager), nameof(AdvCalendarUIManager.OpenUI))]
    internal static class StatusSanityTabPatch
    {
        private static void Postfix(AdvCalendarUIManager __instance)
        {
            try { StatusSanityBar.Ensure(__instance); }
            catch (Exception e) { Debug.LogWarning("[DredgeFishing] status sanity bar patch failed: " + e.Message); }
        }
    }
}