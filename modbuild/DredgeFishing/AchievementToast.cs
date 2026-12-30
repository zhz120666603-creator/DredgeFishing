using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace DredgeFishing
{
    /// <summary>
    /// 成就达成提示卡：完全参考《深空成就:可能是成就系统》的 ToastPresenter：
    ///   · 右上角 360×84 卡片；锚点/轴心 (1,1)，距边距 24；
    ///   · 入场 0.25s SmoothStep 从右滑入 56px，停留到 3.75s，再用 0.35s 向右滑出 24px 并整体淡出（总时长 4.1s）；
    ///   · 外框深青 (59,107,120)、底色 (13,22,34)、顶部金线 (230,180,80) 2px、左侧青色竖条 (57,166,181) 3px；
    ///   · 56×56 金色图标框 (199,155,69)，内嵌 46×46 图标，带细角饰；
    ///   · 标签 13px 粗体 (255,216,107)，标题 22px 粗体自动缩到 13px (255,244,220)，来源 12px 普通 (150,168,184)；
    ///   · 队列一次只显示一张，出现时播放 achievement_chime.wav（作者已授权）。
    /// 独立实现，不订阅 probably_achievements 也能正常弹出。
    /// </summary>
    public static class AchievementToast
    {
        private const float Width = 360f, Height = 84f, Edge = 24f;
        private const float SlideIn = 56f, SlideOut = 24f, SlideInTime = 0.25f, Hold = 3.75f, FadeTime = 0.35f, Life = 4.1f;
        private const int MaxQueue = 8;

        private struct Entry
        {
            public string Id, Title, Badge;
            public Sprite Icon;
        }

        private static readonly Queue<Entry> _queue = new Queue<Entry>();
        private static Entry _active;
        private static bool _hasActive;
        private static float _elapsed;

        private static RectTransform _root;
        private static CanvasGroup _group;
        private static Image _rootImage, _iconFrame, _iconImage, _leftAccent, _topLine, _iconGlowTl, _iconGlowBr;
        private static TextMeshProUGUI _label, _title, _source, _badge;
        private static AudioClip _chime;
        private static bool _chimeTried;

        public static void Enqueue(AchDef d, string title, Sprite icon, string badge)
        {
            if (d == null) return;
            EnqueueDirect(d.Id, title, icon, badge);
        }

        public static void EnqueueDirect(string id, string title, Sprite icon, string badge)
        {
            if (string.IsNullOrEmpty(id)) return;
            if (_hasActive && _active.Id == id) return;
            foreach (Entry e in _queue) if (e.Id == id) return;
            if (_queue.Count >= MaxQueue) return;
            _queue.Enqueue(new Entry { Id = id, Title = title ?? "", Icon = icon, Badge = badge ?? "" });
            FishExtraRuntime.Ensure();
        }

        public static void EnqueueMany(List<AchDef> defs)
        {
            if (defs == null) return;
            for (int i = 0; i < defs.Count; i++)
            {
                AchDef d = defs[i];
                if (d == null) continue;
                // 同一次事件批量解锁时只显示一条（一般一次只升一档，极少数跨多档时顺延显示）
                Enqueue(d, FishAchievements.TitleOf(d), FishAchievements.IconOf(d), d.Badge);
            }
        }

        public static void Clear()
        {
            _queue.Clear();
            _hasActive = false;
            _elapsed = 0f;
            if (_root != null) _root.gameObject.SetActive(false);
        }

        public static void Tick(float dt)
        {
            if (!_hasActive && _queue.Count == 0) return;

            if (!_hasActive)
            {
                if (_queue.Count == 0) return;
                _active = _queue.Dequeue();
                _hasActive = true;
                _elapsed = 0f;
                if (EnsureNode())
                {
                    ApplyContent(_active);
                    PlayChime();
                }
            }
            if (!_hasActive) return;

            _elapsed += dt;
            if (_elapsed >= Life)
            {
                _hasActive = false;
                if (_group != null) _group.alpha = 0f;
                if (_root != null) _root.gameObject.SetActive(false);
                return;
            }
            if (EnsureNode()) ApplyVisual(_elapsed);
        }

        private static bool EnsureNode()
        {
            if (_root != null) return true;
            CustomUIManager mgr = CustomUIManager.Instance;
            if (mgr == null) return false;
            RectTransform layer = null;
            try { layer = mgr.GetLayerRoot("overlay"); } catch { layer = null; }
            if (layer == null) return false;

            GameObject rootObj = new GameObject("DredgeAchievementToast", typeof(RectTransform), typeof(CanvasGroup), typeof(Image));
            _root = rootObj.GetComponent<RectTransform>();
            _root.SetParent(layer, false);
            _root.anchorMin = new Vector2(1f, 1f);
            _root.anchorMax = new Vector2(1f, 1f);
            _root.pivot = new Vector2(1f, 1f);
            _root.sizeDelta = new Vector2(Width, Height);
            _root.anchoredPosition = new Vector2(Edge, -Edge);
            _group = rootObj.GetComponent<CanvasGroup>();
            _group.alpha = 0f;
            _group.blocksRaycasts = false;
            _group.interactable = false;
            _rootImage = rootObj.GetComponent<Image>();
            // v3.38.0：整体换成赐福卡牌同款深渊画风——紫黑星云玻璃牌 + 古铜雕花 + 左侧紫眼徽章。
            _rootImage.sprite = FishExtraUi.UiSprite("abyss_toast.png");
            _rootImage.type = Image.Type.Simple;
            _rootImage.color = Color.white;
            _rootImage.raycastTarget = false;

            // 图标框直接复用深渊图标槽，压在背景左侧的紫眼徽章位置。
            _iconFrame = NewImage("icon_frame", _root, Color.white).GetComponent<Image>();
            _iconFrame.sprite = FishExtraUi.UiSprite("abyss_slot_on.png", 16f);
            _iconFrame.type = Image.Type.Sliced;
            RectTransform f = _iconFrame.rectTransform;
            f.anchorMin = new Vector2(0f, 0.5f); f.anchorMax = new Vector2(0f, 0.5f); f.pivot = new Vector2(0f, 0.5f);
            f.sizeDelta = new Vector2(54f, 54f); f.anchoredPosition = new Vector2(17f, 0f);

            GameObject iconObj = NewImage("icon", _iconFrame.transform, Color.white);
            _iconImage = iconObj.GetComponent<Image>();
            RectTransform ir = _iconImage.rectTransform;
            ir.anchorMin = new Vector2(0.5f, 0.5f); ir.anchorMax = new Vector2(0.5f, 0.5f); ir.pivot = new Vector2(0.5f, 0.5f);
            ir.sizeDelta = new Vector2(40f, 40f); ir.anchoredPosition = Vector2.zero;
            _iconImage.preserveAspect = true;
            _iconImage.raycastTarget = false;

            _label = CreateText("toast_label", _root, 13f, new Color32(255, 216, 107, 255), true);
            RectTransform lr = _label.rectTransform;
            lr.anchorMin = new Vector2(0f, 1f); lr.anchorMax = new Vector2(0f, 1f); lr.pivot = new Vector2(0f, 1f);
            lr.sizeDelta = new Vector2(250f, 20f); lr.anchoredPosition = new Vector2(94f, -7f);
            _label.text = Loc.T("ach.toast.label");
            _label.characterSpacing = 1.5f;

            _title = CreateText("toast_title", _root, 22f, new Color32(255, 244, 220, 255), true);
            RectTransform tr = _title.rectTransform;
            tr.anchorMin = new Vector2(0f, 1f); tr.anchorMax = new Vector2(0f, 1f); tr.pivot = new Vector2(0f, 1f);
            tr.sizeDelta = new Vector2(250f, 34f); tr.anchoredPosition = new Vector2(94f, -23f);
            _title.enableAutoSizing = true;
            _title.fontSizeMin = 13f;
            _title.fontSizeMax = 22f;
            _title.enableWordWrapping = false;
            _title.overflowMode = TextOverflowModes.Ellipsis;

            _source = CreateText("toast_source", _root, 12f, new Color32(150, 168, 184, 255), false);
            RectTransform sr = _source.rectTransform;
            sr.anchorMin = new Vector2(0f, 1f); sr.anchorMax = new Vector2(0f, 1f); sr.pivot = new Vector2(0f, 1f);
            sr.sizeDelta = new Vector2(250f, 20f); sr.anchoredPosition = new Vector2(94f, -56f);
            _source.enableWordWrapping = false;
            _source.overflowMode = TextOverflowModes.Ellipsis;
            _source.text = Loc.T("mod.name");
            Color sc;
            if (!ColorUtility.TryParseHtmlString("#CDB0FF", out sc)) sc = new Color32(205, 176, 255, 255);
            _source.color = sc;

            _badge = CreateText("toast_badge", _iconFrame.transform, 12f, new Color32(255, 232, 168, 255), true);
            RectTransform br = _badge.rectTransform;
            br.anchorMin = new Vector2(1f, 0f); br.anchorMax = new Vector2(1f, 0f); br.pivot = new Vector2(1f, 0f);
            br.sizeDelta = new Vector2(44f, 16f); br.anchoredPosition = new Vector2(-1f, 0f);
            _badge.alignment = TextAlignmentOptions.BottomRight;
            _badge.outlineWidth = 0.22f;
            _badge.outlineColor = new Color32(8, 13, 20, 255);
            _badge.text = "";

            rootObj.SetActive(false);
            return true;
        }

        private static void ApplyContent(Entry e)
        {
            if (_root == null) return;
            _root.gameObject.SetActive(true);
            try { _root.SetAsLastSibling(); } catch { }
            _title.text = e.Title ?? "";
            _iconImage.sprite = e.Icon;
            _iconImage.color = e.Icon != null ? Color.white : new Color(1f, 1f, 1f, 0f);
            _badge.text = e.Badge ?? "";
            _badge.gameObject.SetActive(!string.IsNullOrEmpty(e.Badge));
        }

        private static void ApplyVisual(float age)
        {
            float offset, alpha;
            if (age < SlideInTime)
            {
                offset = SlideIn * Mathf.SmoothStep(0f, 1f, age / SlideInTime);
                alpha = 1f;
            }
            else if (age < Hold)
            {
                offset = 0f;
                alpha = 1f;
            }
            else
            {
                float t = Mathf.Clamp01((age - Hold) / FadeTime);
                offset = SlideOut * Mathf.SmoothStep(0f, 1f, t);
                alpha = 1f - t;
            }
            _root.anchoredPosition = new Vector2(-Edge + offset, -Edge);
            _group.alpha = alpha;
        }

        private static void PlayChime()
        {
            try
            {
                if (!_chimeTried)
                {
                    _chimeTried = true;
                    float[] data = AltarAudio.DecodeWav("achievement_chime.wav");
                    if (data != null && data.Length > 0)
                    {
                        float[] res = AltarAudio.Resample(data, 44100, 48000);
                        _chime = AudioClip.Create("dredge_achievement_chime", res.Length, 1, 48000, false);
                        _chime.SetData(res, 0);
                    }
                }
                if (_chime != null) FishExtraRuntime.PlayOneShot(_chime, 1f);
            }
            catch (Exception e)
            {
                Debug.LogWarning("[DredgeFishing] achievement chime failed: " + e.Message);
            }
        }

        // ------------------------------------------------------------------ UI 小工具

        private static GameObject NewImage(string name, Transform parent, Color color)
        {
            GameObject go = new GameObject(name, typeof(RectTransform), typeof(Image));
            RectTransform rt = go.GetComponent<RectTransform>();
            rt.SetParent(parent, false);
            Image img = go.GetComponent<Image>();
            img.color = color;
            img.raycastTarget = false;
            return go;
        }

        private static void Stretch(RectTransform rt, Vector2 min, Vector2 max)
        {
            rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one; rt.pivot = new Vector2(0.5f, 0.5f);
            rt.offsetMin = min; rt.offsetMax = max;
        }

        private static TextMeshProUGUI CreateText(string name, Transform parent, float fontSize, Color color, bool bold)
        {
            GameObject go = new GameObject(name, typeof(RectTransform), typeof(TextMeshProUGUI));
            RectTransform rt = go.GetComponent<RectTransform>();
            rt.SetParent(parent, false);
            rt.anchorMin = new Vector2(0f, 1f); rt.anchorMax = new Vector2(0f, 1f); rt.pivot = new Vector2(0f, 1f);
            rt.anchoredPosition = Vector2.zero; rt.sizeDelta = new Vector2(258f, 20f);

            TextMeshProUGUI t = go.GetComponent<TextMeshProUGUI>();
            t.font = ResolveFont(bold);
            t.fontSize = fontSize;
            t.color = color;
            t.fontStyle = bold ? FontStyles.Bold : FontStyles.Normal;
            t.alignment = TextAlignmentOptions.TopLeft;
            t.richText = false;
            t.raycastTarget = false;
            return t;
        }

        private static TMP_FontAsset ResolveFont(bool bold)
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
    }
}