using System;
using HarmonyLib;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace DredgeFishing
{
    /// <summary>
    /// v3.45.0：把玩家理智值作为一条美化进度条放进原版「状态」页（AdvCalendarUIManager 的 statusSection）。
    /// 位置：真版「已激活特性」橙色横带与底部「信用点 / 预估总资产」横带之间的留白区，不遮挡原版内容。
    /// 视觉：与原版状态页一致的米黄 / 赭橙 / 铁锈红面板 + 邪眼铜环徽章 + 渐变刻度进度条。
    /// 说明：该页仅通过原版按钮打开，本组件挂在 statusSection 下，随原版页签切换自动显示/隐藏。
    /// </summary>
    internal static class StatusSanityBar
    {
        private const float CardW = 1080f;
        private const float CardH = 196f;
        private const float CardY = -77f;          // 原版状态页：特性橙带下沿 +79，底部资产标签可见上沿约 -233；卡片 196 高居中于 -77，上下各留约 58
        private const float TrackX = 160f;
        private const float TrackW = 862f;
        private const float TrackH = 30f;
        private const float TrackPad = 4f;
        private const float TrackY = -24f;

        public static void Ensure(AdvCalendarUIManager mgr)
        {
            if (mgr == null || mgr.statusSection == null) return;
            Transform host = mgr.statusSection.transform;
            Transform old = host.Find("DredgeSanityCard");
            if (old != null)
            {
                StatusSanityBarView v0 = old.GetComponent<StatusSanityBarView>();
                if (v0 != null) v0.RefreshNow();
                return;
            }
            Build(mgr, host);
        }

        private static void Build(AdvCalendarUIManager mgr, Transform host)
        {
            TextMeshProUGUI style = mgr.totalWealthTMP != null ? mgr.totalWealthTMP : mgr.currentCreditTMP;
            if (style == null) style = mgr.statusSection.GetComponentInChildren<TextMeshProUGUI>(true);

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
            view.RefreshNow();
            Debug.Log("[DredgeFishing] status sanity bar created under vanilla status tab");
        }

        internal static TextMeshProUGUI MakeTmp(string name, Transform parent, string text, float size, Color color,
            bool bold, TextAlignmentOptions align, TextMeshProUGUI style)
        {
            GameObject go = new GameObject(name, typeof(RectTransform), typeof(TextMeshProUGUI));
            RectTransform rt = (RectTransform)go.transform;
            rt.SetParent(parent, false);
            TextMeshProUGUI t = go.GetComponent<TextMeshProUGUI>();
            bool styled = false;
            if (style != null && style.font != null)
            {
                try
                {
                    t.font = style.font;
                    if (style.fontSharedMaterial != null) t.fontSharedMaterial = style.fontSharedMaterial;
                    styled = true;
                }
                catch { styled = false; }
            }
            if (!styled) t.font = FishExtraUi.ResolveFont(bold);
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

        public void RefreshNow() { Refresh(); }

        private void OnEnable() { Refresh(); }
        private void Update() { Refresh(); }

        private void Refresh()
        {
            try
            {
                if (_card == null || _fill == null) return;
                int val = Mathf.Clamp(SanitySystem.Value, 0, SanitySystem.MaxSanity);
                int state = val >= SanitySystem.T_Unease ? 0
                    : val >= SanitySystem.T_Distort ? 1
                    : val >= SanitySystem.T_Deep ? 2
                    : val >= SanitySystem.T_Mad ? 3 : 4;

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

                string sk = StateKeys[state];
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

    /// <summary>原版「状态」页签点击后挂载我们的理智条（幂等，只创建一次）。</summary>
    [HarmonyPatch(typeof(AdvCalendarUIManager), nameof(AdvCalendarUIManager.OnStatusButtonClicked))]
    internal static class StatusSanityTabPatch
    {
        private static void Postfix(AdvCalendarUIManager __instance)
        {
            try { StatusSanityBar.Ensure(__instance); }
            catch (Exception e) { Debug.LogWarning("[DredgeFishing] status sanity bar patch failed: " + e.Message); }
        }
    }
}