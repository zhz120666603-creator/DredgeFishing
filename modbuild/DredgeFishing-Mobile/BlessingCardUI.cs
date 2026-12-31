using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace DredgeFishing
{
    /// <summary>
    /// v3.23.0 深空暗涌 · 「邪神赐福」三选一卡牌界面（两套皮肤 + 每卡刷新 + 链式动态触须）：
    ///   · 两套皮肤：0 = 海洋之息（海玻璃 / 珍珠 / 海草藤蔓），1 = 深渊邪神（黑曜石 / 邪眼 / 触须握卡），
    ///     右上角「切换风格」按钮即时切换并写入存档（TideRoomState.SetBlessSkin）；
    ///   · 每张卡底部有刷新按钮：每次赐福每张卡可刷新 1 次（受「刷新装置」海克斯加成：1 + TideRoomState.BlessRefreshBonus），
    ///     刷新后换成与旧卡、另外两张都不重复的新海克斯，并记入成就；
    ///   · 触须改为 16 段链式骨骼：整条触须沿长度方向逐段正弦摆动 + 尖端卷曲，从屏幕右下方缓动伸入，另有一条小触须在左下呼应；
    ///   · 背景气泡 / 光尘粒子、顶部横幅与副标题（会提示本轮的「棱彩预兆 / 镀金之约 / 幸运潮汐」）。
    /// 独立 ScreenSpaceOverlay Canvas（sortingOrder 31500），打开期间 AltarUI.Update 冻结；Esc 可无消耗退出。
    /// </summary>
    public sealed class BlessingCardUI : MonoBehaviour
    {
        private const float DesignW = 1920f, DesignH = 1080f;
        private const float CardW = 360f, CardH = 560f, CardGap = 30f;
        private const int TentSliceCount = 16;
        private const float TentSliceH = 64f, TentOverlap = 12f;

        public static bool IsOpen { get; private set; }
        private static BlessingCardUI _instance;

        private sealed class CardSpark
        {
            public Image img;
            public RectTransform rt;
            public float p0, speed, phase, size, wobble, spin;
            public int colorIdx;
        }

        private sealed class CardView
        {
            public int id, rarity, refreshLeft;
            public RectTransform root, btnRect;
            public CanvasGroup cg;
            public Image glow, frame, ribbon, ring, icon, divider, chipBg, btnBg, btnIcon;
            public Image rays, sweep;
            public RectTransform sweepBand;
            public readonly List<CardSpark> sparks = new List<CardSpark>();
            public Color rayTint, sweepTint, sparkTint;
            public float flashT0 = -99f;
            public TextMeshProUGUI ribbonLabel, name, desc, chipLabel, btnLabel;
            public Vector2 targetPos, enterStart;
            public float enterDelay, enterRot;
            public float hoverAmt, btnHover;
            public bool refreshing, refreshSwapped;
            public float refreshT0;
            public int refreshNewId;
            // v3.29.3：刷新图标累计旋转角（负值 = 顺时针），避免悬停/刷新切换转速时角度跳变
            public float spinAngle;
        }

        private sealed class TentacleChain
        {
            public RectTransform root;
            public RectTransform[] segs;
            public Image[] imgs;
            public Vector2 restPos, startOff;
            public float delay, baseLean, waveAmp, waveSpeed, curlAmt, alpha, phase;
            public Color tint;
        }

        private sealed class Particle
        {
            public RectTransform rt;
            public Image img;
            public float x, y0, rise, drift, phase, speed, baseA;
            public Color col;
        }

        private readonly List<CardView> _cards = new List<CardView>(3);
        private readonly List<Particle> _particles = new List<Particle>();
        private readonly List<TentacleChain> _chains = new List<TentacleChain>();
        private int[] _ids;
        private int[] _refreshInit;
        private Action<int> _onPicked;
        private int _skin;
        private bool _dead;

        private Canvas _canvas;
        private Image _backdrop, _bg, _banner, _titleLine;
        private RectTransform _scene, _cardsRoot, _particlesRoot;
        private CanvasGroup _titleCg, _hintCg;
        private TextMeshProUGUI _titleText, _subText, _hintText;

        private int _phase; // 0=entering 1=ready 2=picking 3=leaving
        private float _t0, _pickT0, _leaveT0;
        private int _hoverIdx = -1, _pickIdx = -1;
        private bool _applied;
        private float _leaveDur = 0.34f;

        private readonly Dictionary<int, Sprite> _iconCache = new Dictionary<int, Sprite>();
        private AudioClip _refreshClip;
        private Sprite _spBg, _spBanner, _spDivider, _spChip, _spRefreshOn, _spRefreshOff, _spDot, _spBubble;
        private Sprite _spRays, _spSweep, _spStar;
        private readonly Sprite[] _spCard = new Sprite[3];
        private readonly Sprite[] _spGlow = new Sprite[3];
        private readonly Sprite[] _spRibbon = new Sprite[3];
        private readonly Sprite[] _spRing = new Sprite[3];

        // 棱彩流光调色板（卡牌光效循环用）
        private static readonly Color[] PrismFlow =
        {
            new Color(0.62f, 0.95f, 1.00f),  // 青
            new Color(0.80f, 0.74f, 1.00f),  // 紫
            new Color(1.00f, 0.70f, 0.94f),  // 粉
            new Color(1.00f, 0.88f, 0.64f),  // 金
            new Color(0.68f, 1.00f, 0.86f),  // 翠
        };

        private static readonly Color[] RarityRay =
        {
            new Color(0.70f, 0.86f, 1.00f),  // 银辉
            new Color(1.00f, 0.82f, 0.46f),  // 鎏金
            new Color(0.76f, 0.92f, 1.00f),  // 棱彩（动态循环）
        };

        private static readonly Color[] RarityColor =
        {
            new Color32(176, 214, 236, 255),  // 银辉（普通）
            new Color32(255, 214, 118, 255),  // 鎏金（稀有）
            new Color32(186, 244, 255, 255),  // 棱彩
        };
        private static readonly Color[] RarityColor2 =
        {
            new Color32(190, 214, 232, 255),
            new Color32(255, 206, 116, 255),
            new Color32(255, 176, 236, 255),
        };
        private static readonly Color[] RarityInk =
        {
            new Color32(18, 30, 44, 255),
            new Color32(46, 28, 6, 255),
            new Color32(34, 20, 58, 255),
        };

        // ------------------------------------------------------------------ open / close

        public static void Open(int[] ids, Action<int> onPicked)
        {
            OpenInternal(ids, onPicked, null);
        }

        private static void OpenInternal(int[] ids, Action<int> onPicked, int[] refreshInit)
        {
            if (IsOpen || ids == null || ids.Length == 0) return;
            try
            {
                EnsureEventSystem();
                GameObject go = new GameObject("DredgeFishing BlessingCards");
                Canvas canvas = go.AddComponent<Canvas>();
                canvas.renderMode = RenderMode.ScreenSpaceOverlay;
                canvas.sortingOrder = 31500;
                CanvasScaler scaler = go.AddComponent<CanvasScaler>();
                scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
                scaler.referenceResolution = new Vector2(DesignW, DesignH);
                float aspect = Screen.width / Mathf.Max(1f, (float)Screen.height);
                scaler.matchWidthOrHeight = aspect >= (DesignW / DesignH) ? 1f : 0f;
                go.AddComponent<GraphicRaycaster>();
                BlessingCardUI ui = go.AddComponent<BlessingCardUI>();
                ui._canvas = canvas;
                ui._ids = ids;
                ui._refreshInit = refreshInit;
                ui._onPicked = onPicked;
                ui.Build();
                _instance = ui;
                IsOpen = true;
            }
            catch (Exception e)
            {
                Debug.LogWarning("[DredgeFishing] blessing card ui open failed: " + e.Message);
                IsOpen = false;
            }
        }

        public static void CloseIfAny()
        {
            if (_instance != null)
            {
                try { _instance._dead = true; Destroy(_instance.gameObject); } catch { }
            }
            _instance = null;
            IsOpen = false;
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
            // v3.25.0：邪神赐福固定使用「深渊邪神」皮肤（第二套），不再显示切换风格按钮
            _skin = 1;
            bool ocean = false;
            const string sfx = "a";
            _spBg = FishExtraUi.UiSprite("bless_bg_abyss.png");
            _spBanner = FishExtraUi.UiSprite("bless_banner_abyss.png");
            _spDivider = FishExtraUi.UiSprite("bless_divider_abyss.png");
            _spChip = FishExtraUi.UiSprite("bless_chip.png", 14f);
            _spRefreshOn = FishExtraUi.UiSprite("bless_refresh_btn.png");   // v3.26.0：卡牌下方方形按钮底板（石雕+古铜框）
            _spRefreshOff = FishExtraUi.UiSprite("bless_refresh_icon.png"); // v3.26.0：循环刷新箭头图标
            _spDot = FishExtraUi.UiSprite("bless_dot.png");
            _spBubble = FishExtraUi.UiSprite("bless_bubble.png");
            _spRays = FishExtraUi.UiSprite("bless_rays.png");
            _spSweep = FishExtraUi.UiSprite("bless_sweep.png");
            _spStar = FishExtraUi.UiSprite("bless_star.png");
            for (int r = 0; r < 3; r++)
            {
                _spCard[r] = FishExtraUi.UiSprite("bless_card_" + sfx + "_" + r + ".png");
                _spGlow[r] = FishExtraUi.UiSprite("bless_glow_" + r + ".png");
                _spRibbon[r] = FishExtraUi.UiSprite("bless_ribbon_" + r + ".png");
                _spRing[r] = FishExtraUi.UiSprite("bless_ring_" + sfx + "_" + r + ".png");
            }

            // 全屏黑幕（淡入，挡住底层祭坛与场景）
            GameObject bd = new GameObject("Backdrop", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            bd.transform.SetParent(transform, false);
            RectTransform brt = bd.GetComponent<RectTransform>();
            brt.anchorMin = Vector2.zero; brt.anchorMax = Vector2.one;
            brt.offsetMin = Vector2.zero; brt.offsetMax = Vector2.zero;
            _backdrop = bd.GetComponent<Image>();
            _backdrop.color = new Color(0.010f, 0.008f, 0.018f, 0f);
            _backdrop.raycastTarget = true;
            bd.AddComponent<TreeNodeRender>();

            // 场景根（1920×1080 坐标系）
            _scene = FishExtraUi.Rect("Scene", transform);
            FishExtraUi.PlaceStretch(_scene, Vector2.zero, Vector2.one);

            _bg = Img(_scene, "Bg", _spBg, Image.Type.Simple, 0f);
            FishExtraUi.Place(_bg.rectTransform, 0f, 0f, 0.5f, 0.5f, DesignW * 0.5f, DesignH * 0.5f, DesignW, DesignH);
            _bg.color = new Color(1f, 1f, 1f, 0f);
            _bg.raycastTarget = false;

            // 粒子层（气泡 / 光尘）
            _particlesRoot = FishExtraUi.Rect("Particles", _scene);
            FishExtraUi.PlaceStretch(_particlesRoot, Vector2.zero, Vector2.one);
            BuildParticles();

            // 标题组（横幅 + 标题 + 副标题）
            RectTransform titleRoot = FishExtraUi.Rect("TitleGroup", _scene);
            FishExtraUi.PlaceStretch(titleRoot, Vector2.zero, Vector2.one);
            _titleCg = titleRoot.gameObject.AddComponent<CanvasGroup>();
            _titleCg.alpha = 0f;
            _titleCg.blocksRaycasts = false;

            _banner = Img(titleRoot, "Banner", _spBanner, Image.Type.Simple, 0f);
            FishExtraUi.Place(_banner.rectTransform, 0.5f, 1f, 0.5f, 0.5f, 0f, -70f, 760f, 96f);
            _banner.raycastTarget = false;

            _titleText = FishExtraUi.Tmp("title", titleRoot, Loc.T("bless.card.title"), 46f, ocean ? new Color32(255, 244, 208, 255) : new Color32(252, 232, 255, 255), true, TextAlignmentOptions.Center);
            FishExtraUi.Place(_titleText.rectTransform, 0.5f, 1f, 0.5f, 0.5f, 0f, -67f, 640f, 64f);
            _titleText.characterSpacing = 8f;
            FishExtraUi.NoClip(_titleText);

            _titleLine = Img(titleRoot, "title_line", _spDivider, Image.Type.Simple, 0f);
            FishExtraUi.Place(_titleLine.rectTransform, 0.5f, 1f, 0.5f, 0.5f, 0f, -142f, 380f, 14f);
            _titleLine.color = ocean ? new Color(0.72f, 1f, 0.96f, 0.9f) : new Color(0.92f, 0.76f, 1f, 0.9f);
            _titleLine.raycastTarget = false;

            string sub = Loc.T(ocean ? "bless.card.subtitle.ocean" : "bless.card.subtitle.abyss");
            string om = "";
            try
            {
                if (AltarSystem.OfferPrism) om = AltarSystem.BlessingName(AltarSystem.BlessPrismOath);
                else if (AltarSystem.OfferGild) om = AltarSystem.BlessingName(AltarSystem.BlessGildOath);
                if (AltarSystem.OfferLucky) om += (om.Length > 0 ? "  ·  " : "") + AltarSystem.BlessingName(AltarSystem.BlessLuckyTide);
            }
            catch { om = ""; }
            if (om.Length > 0) sub = sub + "  ·  " + om;
            _subText = FishExtraUi.Tmp("subtitle", titleRoot, sub, 20f, ocean ? new Color32(196, 232, 244, 255) : new Color32(202, 182, 242, 255), false, TextAlignmentOptions.Center);
            FishExtraUi.Place(_subText.rectTransform, 0.5f, 1f, 0.5f, 0.5f, 0f, -166f, 1500f, 30f);
            _subText.enableAutoSizing = true;
            _subText.fontSizeMin = 14f;
            _subText.fontSizeMax = 20f;
            FishExtraUi.NoClip(_subText);

            // 动态触须：主触须（右下，16 段）+ 呼应触须（左下，11 段），位于卡牌后方
            BuildChains(ocean);

            // 卡牌容器（屏幕中央）
            _cardsRoot = FishExtraUi.Rect("Cards", _scene);
            FishExtraUi.Place(_cardsRoot, 0.5f, 0.5f, 0.5f, 0.5f, 0f, -30f, 100f, 100f);

            int n = _ids.Length;
            for (int i = 0; i < n; i++)
            {
                CardView cv = BuildCard(i, _ids[i], n);
                _cards.Add(cv);
            }

            // 底部提示
            RectTransform hintRoot = FishExtraUi.Rect("HintGroup", _scene);
            FishExtraUi.PlaceStretch(hintRoot, Vector2.zero, Vector2.one);
            _hintCg = hintRoot.gameObject.AddComponent<CanvasGroup>();
            _hintCg.alpha = 0f;
            _hintCg.blocksRaycasts = false;
            _hintText = FishExtraUi.Tmp("hint", hintRoot, Loc.T(ocean ? "bless.card.hint.ocean" : "bless.card.hint.abyss"), 18f, ocean ? new Color32(150, 190, 206, 255) : new Color32(160, 144, 196, 255), false, TextAlignmentOptions.Center);
            FishExtraUi.Place(_hintText.rectTransform, 0.5f, 0f, 0.5f, 0.5f, 0f, 24f, 1200f, 28f);
            FishExtraUi.NoClip(_hintText);

            // 音效：触须游出声（v3.29.3：忽略 AudioListener.pause，避免全场运行时静音）
            try
            {
                AudioSource src = gameObject.AddComponent<AudioSource>();
                src.playOnAwake = false;
                src.loop = false;
                src.spatialBlend = 0f;
                src.ignoreListenerPause = true;
                AudioClip clip = AltarAudio.CreateTentacle();
                if (clip != null) src.PlayOneShot(clip, 0.9f);
            }
            catch { }

            _phase = 0;
            _t0 = Time.unscaledTime;
            UpdateVisual(Time.unscaledTime);
        }

        private static Image Img(Transform parent, string name, Sprite sp, Image.Type type, float border)
        {
            Image img = FishExtraUi.SpriteImage(name, parent, sp, sp != null ? type : Image.Type.Simple, Color.white, false);
            if (sp == null) img.color = new Color(0.08f, 0.11f, 0.17f, 0.96f);
            return img;
        }

        private void BuildParticles()
        {
            _particles.Clear();
            System.Random rnd = new System.Random(4177 + _skin * 131);
            int n = _skin == 0 ? 30 : 36;
            for (int i = 0; i < n; i++)
            {
                bool bubble = _skin == 0 && rnd.NextDouble() < 0.55;
                Image img;
                float size, baseA, rise, drift;
                Color col;
                if (bubble)
                {
                    img = Img(_particlesRoot, "Bubble" + i, _spBubble, Image.Type.Simple, 0f);
                    size = 10f + (float)rnd.NextDouble() * 28f;
                    baseA = 0.32f + (float)rnd.NextDouble() * 0.36f;
                    rise = 20f + (float)rnd.NextDouble() * 42f;
                    drift = 10f + (float)rnd.NextDouble() * 24f;
                    col = new Color(0.88f, 0.98f, 1f, 1f);
                }
                else
                {
                    img = Img(_particlesRoot, "Dot" + i, _spDot, Image.Type.Simple, 0f);
                    if (_skin == 0)
                    {
                        size = 8f + (float)rnd.NextDouble() * 16f;
                        baseA = 0.22f + (float)rnd.NextDouble() * 0.36f;
                        rise = 14f + (float)rnd.NextDouble() * 30f;
                        drift = 14f + (float)rnd.NextDouble() * 30f;
                        col = new Color(0.56f, 0.92f, 1f, 1f);
                    }
                    else
                    {
                        size = 6f + (float)rnd.NextDouble() * 22f;
                        baseA = 0.26f + (float)rnd.NextDouble() * 0.48f;
                        rise = 16f + (float)rnd.NextDouble() * 36f;
                        drift = 12f + (float)rnd.NextDouble() * 30f;
                        int c = rnd.Next(4);
                        col = c == 0 ? new Color(0.76f, 0.56f, 1f, 1f) : c == 1 ? new Color(1f, 0.52f, 0.88f, 1f) : c == 2 ? new Color(0.48f, 0.9f, 1f, 1f) : new Color(1f, 0.84f, 0.56f, 1f);
                    }
                }
                img.raycastTarget = false;
                float x = 30f + (float)rnd.NextDouble() * (DesignW - 60f);
                float y0 = (float)rnd.NextDouble() * (DesignH + 140f);
                float spd = 0.5f + (float)rnd.NextDouble() * 1.3f;
                img.color = new Color(col.r, col.g, col.b, 0f);
                FishExtraUi.Place(img.rectTransform, 0f, 1f, 0.5f, 0.5f, x, -y0, size, size);
                Particle p = new Particle();
                p.img = img; p.rt = img.rectTransform; p.x = x; p.y0 = y0; p.rise = rise; p.drift = drift;
                p.phase = (float)rnd.NextDouble() * 6.283f; p.speed = spd; p.baseA = baseA; p.col = col;
                _particles.Add(p);
            }
        }

        private static readonly Dictionary<string, Sprite[]> _tentSliceCache = new Dictionary<string, Sprite[]>(StringComparer.Ordinal);

        private static Sprite[] GetTentacleSlices(string fileName, int count, int sliceStart)
        {
            string key = fileName + "|" + count + "|" + sliceStart;
            Sprite[] arr;
            if (_tentSliceCache.TryGetValue(key, out arr) && arr != null && arr.Length == count && arr[0] != null) return arr;
            try
            {
                byte[] bytes = EmbeddedAssets.LoadBytes("Textures/UI/" + fileName);
                if (bytes == null || bytes.Length == 0) return null;
                Texture2D tex = new Texture2D(2, 2, TextureFormat.RGBA32, false);
                if (!ImageConversion.LoadImage(tex, bytes, false)) return null;
                tex.name = "dredge_tent_" + fileName;
                tex.filterMode = FilterMode.Bilinear;
                tex.wrapMode = TextureWrapMode.Clamp;
                tex.Apply(false, false);
                int sliceH = Mathf.Max(8, tex.height / TentSliceCount);
                arr = new Sprite[count];
                for (int i = 0; i < count; i++)
                {
                    int idx = Mathf.Clamp(sliceStart + i, 0, TentSliceCount - 1);
                    arr[i] = Sprite.Create(tex, new Rect(0f, idx * sliceH, tex.width, sliceH), new Vector2(0.5f, 0f), 100f, 0, SpriteMeshType.FullRect);
                    arr[i].name = fileName + "_seg" + idx;
                }
                _tentSliceCache[key] = arr;
                return arr;
            }
            catch (Exception e)
            {
                Debug.LogWarning("[DredgeFishing] tentacle slice load failed: " + e.Message);
                return null;
            }
        }

        private void BuildChains(bool ocean)
        {
            _chains.Clear();
            string fileName = ocean ? "bless_tentacle_ocean.png" : "bless_tentacle_abyss.png";
            // 主触须：右下角伸出，向左上方探到卡牌背后
            AddChain(fileName, true, 16, -168f, -74f, 250f, -560f, 0.05f, 20f, 0.62f, 1.55f, 1.2f, 7.4f, 0.98f, Color.white);
            // 呼应小触须：左下角伸出，向右上方轻摆
            AddChain(fileName, false, 11, 168f, -66f, -230f, -430f, 0.34f, -17f, 0.52f, 2.1f, 1.55f, -6.8f, 0.9f, ocean ? new Color(0.82f, 0.9f, 0.94f, 1f) : new Color(0.82f, 0.78f, 0.9f, 1f));
        }

        private void AddChain(string fileName, bool anchorRight, int count, float posX, float posY,
            float offX, float offY, float delay, float baseLean, float scale, float waveAmp, float waveSpeed, float curlAmt, float alpha, Color tint)
        {
            // v3.29.3 修复：贴图在 PNG 里自上而下是「尖 → 根」，Unity 切片自下而上（idx 0 = 根、idx 15 = 尖）。
            // 短链（左侧呼应小触须，11 段）若仍从 idx 0 取段，末端会停在粗身段被平切，看起来像断掉；
            // 改为跳过根端多余的段、取到贴图末端，让任何长度的链都以完整尖端收尾。
            int sliceStart = Mathf.Max(0, TentSliceCount - count);
            Sprite[] slices = GetTentacleSlices(fileName, count, sliceStart);
            if (slices == null) return;
            TentacleChain ch = new TentacleChain();
            ch.root = FishExtraUi.Rect("Chain_" + _chains.Count, _scene);
            float ax = anchorRight ? 1f : 0f;
            FishExtraUi.Place(ch.root, ax, 0f, 0.5f, 0f, posX, posY, 240f * scale, TentSliceH * scale);
            ch.restPos = new Vector2(posX, posY);
            ch.startOff = new Vector2(offX, offY);
            ch.delay = delay; ch.baseLean = baseLean; ch.waveAmp = waveAmp; ch.waveSpeed = waveSpeed;
            ch.curlAmt = curlAmt; ch.alpha = alpha; ch.tint = tint;
            ch.phase = _chains.Count * 1.9f + 0.4f;
            ch.segs = new RectTransform[count];
            ch.imgs = new Image[count];
            RectTransform parent = ch.root;
            for (int i = 0; i < count; i++)
            {
                Image img = Img(parent, "Seg" + i, slices[i], Image.Type.Simple, 0f);
                RectTransform rt = img.rectTransform;
                rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0f);
                rt.pivot = new Vector2(0.5f, 0f);
                rt.anchoredPosition = i == 0 ? Vector2.zero : new Vector2(0f, (TentSliceH - TentOverlap) * scale);
                rt.sizeDelta = new Vector2(240f * scale, TentSliceH * scale);
                img.raycastTarget = false;
                img.color = new Color(tint.r, tint.g, tint.b, 0f);
                ch.segs[i] = rt;
                ch.imgs[i] = img;
                parent = rt;
            }
            _chains.Add(ch);
        }

        private CardView BuildCard(int index, int id, int count)
        {
            CardView cv = new CardView();
            cv.refreshLeft = (_refreshInit != null && index < _refreshInit.Length) ? _refreshInit[index] : (1 + TideRoomState.BlessRefreshBonus);
            cv.root = FishExtraUi.Rect("Card_" + index, _cardsRoot);
            FishExtraUi.Place(cv.root, 0.5f, 0.5f, 0.5f, 0.5f, 0f, 0f, CardW, CardH);
            cv.cg = cv.root.gameObject.AddComponent<CanvasGroup>();
            cv.cg.alpha = 0f;
            cv.cg.interactable = false;
            cv.cg.blocksRaycasts = false;

            // v3.25.0 光效层 1：卡牌背后的旋转光芒射线（稀有度色，棱彩循环流光）
            cv.rays = Img(cv.root, "Rays", _spRays, Image.Type.Simple, 0f);
            FishExtraUi.Place(cv.rays.rectTransform, 0.5f, 0.5f, 0.5f, 0.5f, 0f, 0f, 640f, 860f);
            cv.rays.color = new Color(1f, 1f, 1f, 0f);
            cv.rays.raycastTarget = false;

            // 外发光
            cv.glow = Img(cv.root, "Glow", _spGlow[0], Image.Type.Simple, 0f);
            FishExtraUi.Place(cv.glow.rectTransform, 0.5f, 0.5f, 0.5f, 0.5f, 0f, 0f, CardW + 96f, CardH + 110f);
            cv.glow.color = new Color(1f, 1f, 1f, 0.55f);
            cv.glow.raycastTarget = false;

            // 卡框本体
            cv.frame = Img(cv.root, "Frame", _spCard[0], Image.Type.Simple, 0f);
            FishExtraUi.PlaceStretch(cv.frame.rectTransform, Vector2.zero, Vector2.one);
            cv.frame.raycastTarget = true;

            // v3.25.0 光效层 2：卡面斜向扫光（裁切在卡框内，位于文字 / 图标 / 按钮之下，不遮挡内容）
            RectTransform sweepClip = FishExtraUi.Rect("SweepClip", cv.root);
            FishExtraUi.Place(sweepClip, 0.5f, 0.5f, 0.5f, 0.5f, 0f, 0f, CardW - 22f, CardH - 22f);
            try { sweepClip.gameObject.AddComponent<RectMask2D>(); } catch { }
            cv.sweep = Img(sweepClip, "Sweep", _spSweep, Image.Type.Simple, 0f);
            cv.sweepBand = cv.sweep.rectTransform;
            cv.sweepBand.anchorMin = cv.sweepBand.anchorMax = new Vector2(0.5f, 0.5f);
            cv.sweepBand.pivot = new Vector2(0.5f, 0.5f);
            cv.sweepBand.sizeDelta = new Vector2(170f, CardH * 1.6f);
            cv.sweepBand.localRotation = Quaternion.Euler(0f, 0f, 22f);
            cv.sweep.color = new Color(1f, 1f, 1f, 0f);
            cv.sweep.raycastTarget = false;

            // v3.25.0 光效层 3：沿卡框四周缓缓游走的星屑
            BuildCardSparks(cv, index);

            // 稀有度横幅
            cv.ribbon = Img(cv.root, "Ribbon", _spRibbon[0], Image.Type.Simple, 0f);
            FishExtraUi.Place(cv.ribbon.rectTransform, 0.5f, 1f, 0.5f, 0.5f, 0f, -38f, 214f, 42f);
            cv.ribbon.raycastTarget = false;
            cv.ribbonLabel = FishExtraUi.Tmp("RibbonLabel", cv.ribbon.transform, "", 15f, RarityInk[0], true, TextAlignmentOptions.Center);
            FishExtraUi.PlaceStretch(cv.ribbonLabel.rectTransform, Vector2.zero, Vector2.one, 16f, 2f, 16f, 4f);
            cv.ribbonLabel.characterSpacing = 4f;
            FishExtraUi.NoClip(cv.ribbonLabel);

            // v3.27.0：图标环与卡框底图上的圆形徽章对齐（3 张卡统一：环 170px，圆心距卡顶 172px），图标按环内镂空 108px
            cv.ring = Img(cv.root, "IconRing", _spRing[0], Image.Type.Simple, 0f);
            FishExtraUi.Place(cv.ring.rectTransform, 0.5f, 1f, 0.5f, 0.5f, 0f, -172f, 170f, 170f);
            cv.ring.raycastTarget = false;

            cv.icon = Img(cv.root, "Icon", LoadBlessIcon(id), Image.Type.Simple, 0f);
            FishExtraUi.Place(cv.icon.rectTransform, 0.5f, 1f, 0.5f, 0.5f, 0f, -172f, 108f, 108f);
            cv.icon.preserveAspect = true;
            cv.icon.raycastTarget = false;

            // 福名
            cv.name = FishExtraUi.Tmp("Name", cv.root, "", 26f, RarityColor[0], true, TextAlignmentOptions.Center);
            FishExtraUi.Place(cv.name.rectTransform, 0.5f, 1f, 0.5f, 0.5f, 0f, -278f, CardW - 84f, 52f);
            cv.name.enableAutoSizing = true;
            cv.name.fontSizeMin = 15f;
            cv.name.fontSizeMax = 26f;
            cv.name.enableWordWrapping = true;
            cv.name.overflowMode = TextOverflowModes.Overflow;

            // 分隔纹饰
            cv.divider = Img(cv.root, "Divider", _spDivider, Image.Type.Simple, 0f);
            FishExtraUi.Place(cv.divider.rectTransform, 0.5f, 1f, 0.5f, 0.5f, 0f, -304f, 280f, 10f);
            cv.divider.raycastTarget = false;

            // 效果描述
            cv.desc = FishExtraUi.Tmp("Desc", cv.root, "", 19f, new Color32(226, 234, 246, 255), false, TextAlignmentOptions.Top);
            FishExtraUi.Place(cv.desc.rectTransform, 0.5f, 1f, 0.5f, 0.5f, 0f, -372f, CardW - 92f, 118f);
            cv.desc.enableWordWrapping = true;
            cv.desc.enableAutoSizing = true;
            cv.desc.fontSizeMin = 11f;
            cv.desc.fontSizeMax = 19f;
            cv.desc.lineSpacing = 6f;
            cv.desc.overflowMode = TextOverflowModes.Truncate;
            cv.desc.alignment = TextAlignmentOptions.Top;

            // v3.26.0：生效次数 / 即时生效胶囊移到卡牌下方，不再遮挡卡面
            cv.chipBg = Img(cv.root, "Chip", _spChip, Image.Type.Sliced, 14f);
            FishExtraUi.Place(cv.chipBg.rectTransform, 0.5f, 0f, 0.5f, 0.5f, 0f, -24f, 204f, 30f);
            cv.chipBg.color = Color.white;
            cv.chipBg.raycastTarget = false;
            cv.chipLabel = FishExtraUi.Tmp("ChipLabel", cv.chipBg.transform, "", 14.5f, RarityColor2[0], true, TextAlignmentOptions.Center);
            FishExtraUi.PlaceStretch(cv.chipLabel.rectTransform, Vector2.zero, Vector2.one, 14f, 1f, 14f, 1f);
            FishExtraUi.NoClip(cv.chipLabel);

            // v3.26.0：刷新按钮改为卡牌下方的方形图标按钮（石雕底板 + 循环箭头），同样不遮挡卡面
            cv.btnBg = Img(cv.root, "RefreshBtn", _spRefreshOn, Image.Type.Simple, 0f);
            FishExtraUi.Place(cv.btnBg.rectTransform, 0.5f, 0f, 0.5f, 0.5f, 0f, -86f, 64f, 64f);
            cv.btnBg.raycastTarget = false;
            cv.btnRect = cv.btnBg.rectTransform;
            cv.btnIcon = Img(cv.btnBg.transform, "RefreshIcon", _spRefreshOff, Image.Type.Simple, 0f);
            FishExtraUi.Place(cv.btnIcon.rectTransform, 0.5f, 0.5f, 0.5f, 0.5f, 0f, 0f, 38f, 38f);
            cv.btnIcon.raycastTarget = false;
            cv.btnLabel = FishExtraUi.Tmp("RefreshLabel", cv.root, "", 14f, new Color32(255, 226, 168, 255), true, TextAlignmentOptions.Center);
            FishExtraUi.Place(cv.btnLabel.rectTransform, 0.5f, 0f, 0.5f, 0.5f, 0f, -130f, 180f, 20f);
            FishExtraUi.NoClip(cv.btnLabel);

            ApplyCardData(cv, id);
            cv.enterDelay = 0.68f + index * 0.14f;
            cv.enterRot = 11f - index * 4f;
            float x = (index - (count - 1) * 0.5f) * (CardW + CardGap);
            cv.targetPos = new Vector2(x, 0f);
            cv.enterStart = new Vector2(560f + index * 16f - x * 0.35f, -470f - index * 22f);
            cv.root.anchoredPosition = cv.enterStart;
            cv.root.localScale = new Vector3(0.45f, 0.45f, 1f);
            cv.root.localRotation = Quaternion.Euler(0f, 0f, cv.enterRot);
            return cv;
        }

        private void BuildCardSparks(CardView cv, int index)
        {
            cv.sparks.Clear();
            if (_spStar == null) return;
            System.Random rnd = new System.Random(9109 + index * 733);
            int n = 9;
            for (int i = 0; i < n; i++)
            {
                Image img = Img(cv.root, "Spark" + i, _spStar, Image.Type.Simple, 0f);
                RectTransform rt = img.rectTransform;
                rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
                rt.pivot = new Vector2(0.5f, 0.5f);
                img.raycastTarget = false;
                float size = 9f + (float)rnd.NextDouble() * 13f;
                rt.sizeDelta = new Vector2(size, size);
                img.color = new Color(1f, 1f, 1f, 0f);
                CardSpark sp = new CardSpark();
                sp.img = img; sp.rt = rt;
                sp.p0 = (i + (float)rnd.NextDouble() * 0.8f) / n;
                sp.speed = (0.010f + (float)rnd.NextDouble() * 0.020f) * (rnd.NextDouble() < 0.5 ? 1f : -1f);
                sp.phase = (float)rnd.NextDouble() * 6.283f;
                sp.size = size;
                sp.wobble = 5f + (float)rnd.NextDouble() * 9f;
                sp.spin = (rnd.NextDouble() < 0.5 ? -1f : 1f) * (24f + (float)rnd.NextDouble() * 46f);
                sp.colorIdx = i;
                cv.sparks.Add(sp);
            }
        }

        private void ApplyCardData(CardView cv, int id)
        {
            int rarity = Mathf.Clamp(AltarSystem.BlessingRarity(id), 0, 2);
            cv.id = id;
            cv.rarity = rarity;
            cv.rayTint = RarityRay[rarity];
            cv.sweepTint = rarity == 2 ? new Color(1f, 0.86f, 1f, 1f) : (rarity == 1 ? new Color(1f, 0.9f, 0.68f, 1f) : new Color(0.84f, 0.94f, 1f, 1f));
            cv.sparkTint = RarityColor[rarity];
            cv.frame.sprite = _spCard[rarity];
            cv.glow.sprite = _spGlow[rarity];
            cv.ribbon.sprite = _spRibbon[rarity];
            cv.ring.sprite = _spRing[rarity];
            cv.icon.sprite = LoadBlessIcon(id);
            cv.ribbonLabel.text = AltarSystem.RarityName(rarity).ToUpperInvariant();
            cv.ribbonLabel.color = RarityInk[rarity];
            cv.name.text = AltarSystem.BlessingName(id);
            cv.name.color = RarityColor[rarity];
            Color rc = RarityColor[rarity];
            cv.divider.color = new Color(rc.r, rc.g, rc.b, 0.9f);
            cv.desc.text = AltarSystem.BlessingDesc(id);
            int charges = AltarSystem.BlessingCharges(id);
            if (id == AltarSystem.BlessSacrificeEcho) charges = 2;
            bool instant = id == AltarSystem.BlessRebate || id == AltarSystem.BlessTransmute || id == AltarSystem.BlessRefreshGear;
            string chipText = instant ? Loc.T("bless.card.instant") : (charges > 1 ? Loc.T("bless.card.charges", charges) : Loc.T("bless.card.once"));
            cv.chipLabel.text = chipText;
            cv.chipLabel.color = RarityColor2[rarity];
            UpdateRefreshButton(cv);
        }

        private void UpdateRefreshButton(CardView cv)
        {
            if (cv == null || cv.btnBg == null) return;
            bool can = cv.refreshLeft > 0;
            if (cv.btnIcon != null && _spRefreshOff != null) cv.btnIcon.sprite = _spRefreshOff;
            if (cv.btnLabel != null)
            {
                cv.btnLabel.text = can ? Loc.T("bless.card.refresh", cv.refreshLeft) : Loc.T("bless.card.refreshed");
                cv.btnLabel.color = can ? new Color32(255, 226, 168, 255) : new Color32(150, 156, 172, 255);
            }
            ApplyRefreshBtnTint(cv, 0f);
        }

        /// <summary>v3.26.0：刷新按钮（方形图标按钮）的底色 / 图标着色 / 缩放：可用=暖金，已用=灰暗；悬停提亮放大。</summary>
        private void ApplyRefreshBtnTint(CardView cv, float hover)
        {
            if (cv == null || cv.btnBg == null) return;
            bool can = cv.refreshLeft > 0;
            Color plate = can ? new Color(1f, 1f, 1f, 1f) : new Color(0.52f, 0.52f, 0.60f, 0.80f);
            if (can) plate = Color.Lerp(plate, new Color(1.18f, 1.11f, 0.95f, 1f), hover);
            cv.btnBg.color = plate;
            if (cv.btnIcon != null)
            {
                Color ic = can ? new Color(1f, 0.96f, 0.86f, 1f) : new Color(0.58f, 0.60f, 0.70f, 0.62f);
                if (can) ic = Color.Lerp(ic, Color.white, hover);
                cv.btnIcon.color = ic;
            }
            float s = (can ? 1f : 0.94f) + 0.10f * hover;
            cv.btnBg.rectTransform.localScale = new Vector3(s, s, 1f);
        }

        private Sprite LoadBlessIcon(int id)
        {
            Sprite sp;
            if (_iconCache.TryGetValue(id, out sp) && sp != null) return sp;
            try
            {
                byte[] bytes = EmbeddedAssets.LoadBytes("Textures/Blessings/bless_" + id + ".png");
                if (bytes != null && bytes.Length > 0)
                {
                    Texture2D tex = new Texture2D(2, 2, TextureFormat.RGBA32, false);
                    if (ImageConversion.LoadImage(tex, bytes, false))
                    {
                        tex.name = "dredge_bless_" + id;
                        tex.filterMode = FilterMode.Bilinear; // v3.24.0：海克斯图标改为厚涂 AI 美术（96×96），双线性采样避免锯齿
                        tex.wrapMode = TextureWrapMode.Clamp;
                        tex.Apply(false, false);
                        sp = Sprite.Create(tex, new Rect(0f, 0f, tex.width, tex.height), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect);
                        sp.name = "bless_" + id;
                        _iconCache[id] = sp;
                        return sp;
                    }
                }
            }
            catch (Exception e)
            {
                Debug.LogWarning("[DredgeFishing] blessing icon load failed (" + id + "): " + e.Message);
            }
            return null;
        }

        // ------------------------------------------------------------------ update / animation

        private void Update()
        {
            if (_dead) return;
            try
            {
                float now = Time.unscaledTime;
                if (_phase == 0)
                {
                    if (now - _t0 >= 0.68f + (_cards.Count - 1) * 0.14f + 0.48f)
                        _phase = 1;
                }
                else if (_phase == 1)
                {
                    if (Input.GetKeyDown(KeyCode.Escape))
                    {
                        FishExtraRuntime.ConsumeBack();
                        CancelAndClose();
                        return;
                    }
                    UpdateHover(now);
                    if (Input.GetMouseButtonDown(0))
                    {
                        Vector2 mouse = Input.mousePosition;
                        bool didRefresh = false;
                        // v3.26.0：刷新按钮位于卡牌下方（不在卡牌矩形内），单独检测点击
                        for (int i = 0; i < _cards.Count; i++)
                        {
                            CardView bcv = _cards[i];
                            if (bcv == null || bcv.refreshLeft <= 0 || bcv.refreshing || bcv.btnRect == null) continue;
                            if (RectTransformUtility.RectangleContainsScreenPoint(bcv.btnRect, mouse, null))
                            {
                                BeginRefresh(i, now);
                                didRefresh = true;
                                break;
                            }
                        }
                        if (!didRefresh && _hoverIdx >= 0 && _hoverIdx < _cards.Count && !AnyCardRefreshing())
                        {
                            CardView cv = _cards[_hoverIdx];
                            if (cv != null && !cv.refreshing) BeginPick(_hoverIdx, now);
                        }
                    }
                }
                else if (_phase == 2)
                {
                    float k = Mathf.Clamp01((now - _pickT0) / 0.62f);
                    if (!_applied && k >= 0.34f)
                    {
                        _applied = true;
                        int chosen = _cards[_pickIdx].id;
                        Action<int> cb = _onPicked;
                        _onPicked = null;
                        if (cb != null)
                        {
                            try { cb(chosen); } catch (Exception e) { Debug.LogWarning("[DredgeFishing] blessing pick callback failed: " + e.Message); }
                        }
                    }
                    if (k >= 0.92f)
                    {
                        _phase = 3;
                        _leaveT0 = now;
                        _leaveDur = 0.36f;
                    }
                }
                else if (_phase == 3)
                {
                    if (now - _leaveT0 >= _leaveDur)
                    {
                        _dead = true;
                        Destroy(gameObject);
                        return;
                    }
                }
                UpdateVisual(now);
            }
            catch (Exception e)
            {
                Debug.LogWarning("[DredgeFishing] blessing card ui update failed: " + e.Message);
            }
        }

        private void CancelAndClose()
        {
            if (_phase == 2 || _phase == 3) return;
            _onPicked = null;
            _phase = 3;
            _leaveT0 = Time.unscaledTime;
            _leaveDur = 0.26f;
        }

        private void UpdateHover(float now)
        {
            Vector2 mouse = Input.mousePosition;
            int hov = -1;
            for (int i = _cards.Count - 1; i >= 0; i--)
            {
                CardView cv = _cards[i];
                if (cv == null || cv.root == null) continue;
                float halfW = CardW * 0.5f * Mathf.Max(1f, cv.root.localScale.x);
                float halfH = CardH * 0.5f * Mathf.Max(1f, cv.root.localScale.y);
                Vector2 center = RectTransformUtility.WorldToScreenPoint(null, cv.root.position);
                float sc = (_canvas != null && _canvas.scaleFactor > 0f) ? _canvas.scaleFactor : 1f;
                if (Mathf.Abs(mouse.x - center.x) <= halfW * sc && Mathf.Abs(mouse.y - center.y) <= halfH * sc)
                {
                    hov = i;
                    break;
                }
            }
            if (hov != _hoverIdx)
            {
                _hoverIdx = hov;
                if (hov >= 0)
                {
                    try { AudioManager.Instance.Play2("click_vintage"); } catch { }
                }
            }
            // 刷新按钮悬停态（v3.26.0：按钮在卡牌下方，不依赖 _hoverIdx）
            float dt = Time.unscaledDeltaTime;
            for (int i = 0; i < _cards.Count; i++)
            {
                CardView cv = _cards[i];
                if (cv == null) continue;
                bool overBtn = _phase == 1 && cv.refreshLeft > 0 && !cv.refreshing && cv.btnRect != null
                    && RectTransformUtility.RectangleContainsScreenPoint(cv.btnRect, mouse, null);
                cv.btnHover = Mathf.MoveTowards(cv.btnHover, overBtn ? 1f : 0f, dt * 9f);
            }
        }

        // v3.29.1 修复：任意一张卡正在刷新换牌动画（0.44 秒）期间不允许选中卡牌。
        // 旧逻辑只拦了「正在刷新的那张卡」，这 0.44 秒内点别的卡会直接结束界面，已扣次数的刷新被吞掉。
        private bool AnyCardRefreshing()
        {
            for (int i = 0; i < _cards.Count; i++)
            {
                CardView cv = _cards[i];
                if (cv != null && cv.refreshing) return true;
            }
            return false;
        }

        private void BeginPick(int idx, float now)
        {
            if (idx < 0 || idx >= _cards.Count) return;
            if (AnyCardRefreshing() || _cards[idx].refreshing) return;
            _phase = 2;
            _pickIdx = idx;
            _pickT0 = now;
            _applied = false;
            try { AudioManager.Instance.Play2("click_vintage"); } catch { }
        }

        private void BeginRefresh(int idx, float now)
        {
            if (idx < 0 || idx >= _cards.Count) return;
            CardView cv = _cards[idx];
            if (cv == null || cv.refreshLeft <= 0 || cv.refreshing) return;
            int oldId = cv.id;
            int[] others = new int[_cards.Count - 1];
            int k = 0;
            for (int i = 0; i < _cards.Count; i++)
                if (i != idx) others[k++] = _cards[i].id;
            int newId;
            try { newId = AltarSystem.RollRefresh(oldId, others); } catch { newId = oldId; }
            if (newId == oldId || newId < 1) return;
            cv.refreshLeft = Mathf.Max(0, cv.refreshLeft - 1);
            cv.refreshing = true;
            cv.refreshT0 = now;
            cv.refreshSwapped = false;
            cv.refreshNewId = newId;
            UpdateRefreshButton(cv);
            try { AudioManager.Instance.Play2("click_vintage"); } catch { }
            PlayRefreshSfx();
        }

        /// <summary>v3.29.3：刷新专属音效（轻敲 + 气旋 + 琶音），走忽略 AudioListener.pause 的常驻播放器，任何暂停态下都能听到。</summary>
        private void PlayRefreshSfx()
        {
            try
            {
                if (_refreshClip == null) _refreshClip = AltarAudio.CreateRefresh();
                if (_refreshClip != null) FishExtraRuntime.PlayOneShot(_refreshClip, 0.92f);
            }
            catch { }
        }

        private void UpdateChain(TentacleChain ch, float t, float alphaMul, float retract)
        {
            if (ch == null || ch.root == null) return;
            float k = Mathf.Clamp01((t - ch.delay) / 1.05f);
            float e = EaseOutCubic(k);
            Vector2 p = Vector2.LerpUnclamped(ch.restPos + ch.startOff, ch.restPos, e);
            p += new Vector2(Mathf.Sin(t * 0.9f + ch.phase) * 8f, Mathf.Sin(t * 1.25f + ch.phase * 1.7f) * 6f);
            p.y -= retract * 560f;
            ch.root.anchoredPosition = p;
            ch.root.localRotation = Quaternion.Euler(0f, 0f, Mathf.Lerp(ch.baseLean * 1.8f, 0f, e));
            int n = ch.segs.Length;
            for (int i = 0; i < n; i++)
            {
                float f = n > 1 ? i / (float)(n - 1) : 0f;
                float ang = ch.baseLean / n;
                ang += ch.waveAmp * Mathf.Sin(t * ch.waveSpeed - i * 0.42f + ch.phase) * Mathf.Lerp(0.35f, 1.0f, f);
                ang += ch.waveAmp * 0.36f * Mathf.Sin(t * ch.waveSpeed * 1.9f - i * 0.71f + ch.phase * 2.1f + 1.2f) * Mathf.Lerp(0.3f, 1.25f, f);
                ang += ch.curlAmt * Mathf.Pow(f, 3.0f) * (0.72f + 0.28f * Mathf.Sin(t * 0.85f + ch.phase * 0.6f));
                ch.segs[i].localRotation = Quaternion.Euler(0f, 0f, ang);
                Image img = ch.imgs[i];
                if (img != null)
                {
                    float a = Mathf.Clamp01(k * 2.4f) * alphaMul * ch.alpha;
                    img.color = new Color(ch.tint.r, ch.tint.g, ch.tint.b, a);
                }
            }
        }

        private void UpdateVisual(float now)
        {
            float t = now - _t0;

            // 黑幕 / 背景
            float bgA = Mathf.Clamp01(t / 0.42f);
            bgA = bgA * bgA * (3f - 2f * bgA);
            float leaveA = 1f;
            if (_phase == 3)
            {
                float lk = Mathf.Clamp01((now - _leaveT0) / Mathf.Max(0.01f, _leaveDur));
                leaveA = 1f - lk * lk;
            }
            if (_backdrop != null) _backdrop.color = new Color(0.010f, 0.008f, 0.018f, 0.93f * bgA * leaveA);
            if (_bg != null) _bg.color = new Color(1f, 1f, 1f, 0.97f * bgA * leaveA);

            // 粒子
            for (int i = 0; i < _particles.Count; i++)
            {
                Particle p = _particles[i];
                if (p.rt == null) continue;
                float yy = Mathf.Repeat(p.y0 - t * p.rise, DesignH + 140f) - 40f;
                p.rt.anchoredPosition = new Vector2(p.x + Mathf.Sin(t * p.speed + p.phase) * p.drift, -yy);
                float tw = 0.62f + 0.38f * Mathf.Sin(t * p.speed * 1.6f + p.phase * 1.9f);
                p.img.color = new Color(p.col.r, p.col.g, p.col.b, p.baseA * tw * bgA * leaveA);
            }

            // 标题 / 提示淡入（v3.25.0：不再有风格切换按钮）
            float titleA = Mathf.Clamp01((t - 0.46f) / 0.42f);
            if (_titleCg != null) _titleCg.alpha = titleA * leaveA;
            if (_hintCg != null) _hintCg.alpha = Mathf.Clamp01((t - 1.35f) / 0.4f) * (0.75f + 0.25f * Mathf.Sin(t * 2.4f)) * leaveA;

            // 触须：从屏外缓动伸入，入位后逐段摆动；选中/退出时缩回
            float retract = 0f;
            if (_phase == 2) retract = Mathf.Clamp01((now - _pickT0) / 0.55f);
            else if (_phase == 3) retract = Mathf.Clamp01((now - _leaveT0) / Mathf.Max(0.01f, _leaveDur));
            for (int i = 0; i < _chains.Count; i++)
                UpdateChain(_chains[i], t, leaveA, retract);

            // 卡牌
            float dimAll = 1f;
            if (_phase == 3)
                dimAll = Mathf.Clamp01(1f - (now - _leaveT0) / Mathf.Max(0.01f, _leaveDur * 0.85f));

            float dt = Time.unscaledDeltaTime;
            for (int i = 0; i < _cards.Count; i++)
            {
                CardView cv = _cards[i];
                if (cv == null || cv.root == null) continue;
                float targetHover = (_phase == 1 && _hoverIdx == i) ? 1f : 0f;
                cv.hoverAmt = Mathf.MoveTowards(cv.hoverAmt, targetHover, dt * 7.5f);
                float h = cv.hoverAmt;
                float otherDim = (_phase == 1 && _hoverIdx >= 0 && _hoverIdx != i) ? 0.68f : 1f;
                float phaseDim = dimAll;
                float fxBoost = 0f;

                if (_phase == 0)
                {
                    float ck = Mathf.Clamp01((t - cv.enterDelay) / 0.48f);
                    if (ck <= 0f)
                    {
                        cv.cg.alpha = 0f;
                        cv.root.anchoredPosition = cv.enterStart;
                        cv.root.localScale = new Vector3(0.4f, 0.4f, 1f);
                        cv.root.localRotation = Quaternion.Euler(0f, 0f, cv.enterRot);
                        cv.glow.color = new Color(1f, 1f, 1f, 0f);
                        UpdateCardFx(cv, i, t, now, dt, 0f, 0f, 0f);
                        continue;
                    }
                    float e = EaseOutBack(ck);
                    Vector2 pos = Vector2.LerpUnclamped(cv.enterStart, cv.targetPos, e);
                    pos.y += Mathf.Sin(ck * Mathf.PI) * 26f;
                    cv.root.anchoredPosition = pos;
                    float sc = Mathf.LerpUnclamped(0.45f, 1f, e);
                    cv.root.localScale = new Vector3(sc, sc, 1f);
                    cv.root.localRotation = Quaternion.Euler(0f, 0f, Mathf.Lerp(cv.enterRot, 0f, EaseOutCubic(ck)));
                    cv.cg.alpha = Mathf.Clamp01(ck * 2.6f) * dimAll;
                    cv.glow.color = new Color(1f, 1f, 1f, (0.25f + 0.25f * Mathf.Sin(t * 2.2f + i * 1.4f)) * Mathf.Clamp01(ck));
                    cv.btnBg.color = Color.white;
                    ApplyRefreshBtnTint(cv, 0f);
                    // v3.29.3：顺时针旋转（Unity 正 Z = 逆时针，所以用负方向累加）
                    cv.spinAngle -= 14f * dt;
                    if (cv.btnIcon != null) cv.btnIcon.rectTransform.localRotation = Quaternion.Euler(0f, 0f, cv.spinAngle);
                    phaseDim = Mathf.Clamp01((ck - 0.35f) / 0.65f);
                    fxBoost = 0.35f * Mathf.Clamp01(ck) * (1f + 0.6f * Mathf.Sin(ck * Mathf.PI));
                }
                else if (_phase == 1)
                {
                    float sc = 1f + 0.06f * h;
                    Vector2 pos = cv.targetPos + new Vector2(0f, 18f * h + Mathf.Sin(t * 1.25f + i * 1.3f) * 3.5f);
                    Quaternion rot = Quaternion.identity;
                    if (cv.refreshing)
                    {
                        float rk = Mathf.Clamp01((now - cv.refreshT0) / 0.44f);
                        if (!cv.refreshSwapped && rk >= 0.45f)
                        {
                            cv.refreshSwapped = true;
                            ApplyCardData(cv, cv.refreshNewId);
                            cv.flashT0 = now;
                            try { FishAchievements.OnBlessingRefreshed(cv.rarity >= 2); } catch { }
                        }
                        if (rk >= 1f) cv.refreshing = false;
                        float sx = 0.14f + 0.86f * Mathf.Abs(Mathf.Cos(rk * Mathf.PI));
                        cv.root.localScale = new Vector3(sc * sx, sc, 1f);
                        rot = Quaternion.Euler(0f, 0f, Mathf.Sin(rk * Mathf.PI) * (rk < 0.5f ? 3.5f : -3.5f));
                        cv.glow.color = new Color(1f, 1f, 1f, Mathf.Clamp01(0.45f + 0.55f * Mathf.Sin(rk * Mathf.PI)));
                        cv.frame.color = Color.white;
                        cv.ribbon.color = Color.white;
                        cv.ring.color = Color.white;
                        cv.icon.color = Color.white;
                        fxBoost = Mathf.Sin(rk * Mathf.PI) * 0.85f;
                    }
                    else
                    {
                        cv.root.localScale = new Vector3(sc, sc, 1f);
                        int rarity = cv.rarity;
                        float gp = 0.5f + 0.5f * Mathf.Sin(t * (rarity == 2 ? 2.4f : 2.1f) + i * 1.5f);
                        float basePulse = rarity == 0 ? 0.30f + 0.16f * gp : (rarity == 1 ? 0.46f + 0.20f * gp : 0.56f + 0.26f * gp);
                        Color gc = rarity == 2 ? Color.Lerp(Color.white, PrismAt(t * 0.7f + i * 0.6f), 0.55f)
                            : (rarity == 1 ? new Color(1f, 0.95f, 0.84f) : Color.white);
                        cv.glow.color = new Color(gc.r, gc.g, gc.b, Mathf.Clamp01(basePulse + 0.45f * h) * otherDim);
                        float bright = Mathf.Lerp(otherDim, 1.08f, h);
                        cv.frame.color = new Color(bright, bright, bright, 1f);
                        cv.ribbon.color = new Color(bright, bright, bright, 1f);
                        cv.ring.color = new Color(bright, bright, bright, 1f);
                        cv.icon.color = new Color(bright, bright, bright, 1f);
                        // 图标徽章轻微悬浮 + 呼吸
                        float bob = Mathf.Sin(t * 1.55f + i * 1.1f) * 2.2f;
                        cv.ring.rectTransform.anchoredPosition = new Vector2(0f, -172f + bob);
                        cv.icon.rectTransform.anchoredPosition = new Vector2(0f, -172f + bob);
                        float rp = 1f + 0.018f * Mathf.Sin(t * 2.0f + i);
                        cv.ring.rectTransform.localScale = new Vector3(rp, rp, 1f);
                        fxBoost = 0.35f * h;
                    }
                    cv.root.anchoredPosition = pos;
                    cv.root.localRotation = rot;
                    cv.cg.alpha = dimAll;
                    // v3.29.3：顺时针自转（负 Z 累加）；悬停加速提亮，刷新换牌时高速旋转；次数用尽停在当前角度
                    ApplyRefreshBtnTint(cv, cv.btnHover);
                    float spinSpd = cv.refreshing ? 320f : (cv.refreshLeft > 0 ? 14f + 34f * cv.btnHover : 0f);
                    cv.spinAngle -= spinSpd * dt;
                    if (cv.btnIcon != null) cv.btnIcon.rectTransform.localRotation = Quaternion.Euler(0f, 0f, cv.spinAngle);
                    phaseDim = otherDim;
                }
                else if (_phase == 2)
                {
                    float pk = Mathf.Clamp01((now - _pickT0) / 0.62f);
                    cv.refreshing = false;
                    cv.spinAngle = 0f;
                    ApplyRefreshBtnTint(cv, 0f);
                    if (cv.btnIcon != null) cv.btnIcon.rectTransform.localRotation = Quaternion.identity;
                    if (i == _pickIdx)
                    {
                        float e = EaseOutCubic(pk);
                        float sc = Mathf.Lerp(1.06f, 1.17f, e);
                        cv.root.localScale = new Vector3(sc, sc, 1f);
                        cv.root.anchoredPosition = Vector2.Lerp(cv.targetPos + new Vector2(0f, 18f), cv.targetPos + new Vector2(0f, 42f), e);
                        cv.root.localRotation = Quaternion.identity;
                        cv.cg.alpha = 1f;
                        cv.glow.color = new Color(1f, 1f, 1f, Mathf.Lerp(0.8f, 1f, e));
                        cv.frame.color = new Color(1.08f, 1.08f, 1.08f, 1f);
                        phaseDim = 1f;
                        fxBoost = 0.35f + 0.75f * e;
                    }
                    else
                    {
                        float outK = Mathf.Clamp01(pk / 0.52f);
                        float e = outK * outK;
                        cv.cg.alpha = 1f - e;
                        cv.root.localScale = Vector3.one * Mathf.Lerp(1f, 0.86f, e);
                        cv.root.anchoredPosition = cv.targetPos + new Vector2((i - _pickIdx) * 60f * e, -30f * e);
                        cv.glow.color = new Color(1f, 1f, 1f, 0.4f * (1f - e));
                        phaseDim = 1f - e;
                    }
                }
                else
                {
                    // leaving
                    cv.cg.alpha = dimAll;
                    phaseDim = dimAll;
                }
                UpdateCardFx(cv, i, t, now, dt, h, phaseDim, fxBoost);
            }
        }

        private static Color PrismAt(float t)
        {
            float u = Mathf.Repeat(t, PrismFlow.Length);
            int a = Mathf.FloorToInt(u) % PrismFlow.Length;
            int b = (a + 1) % PrismFlow.Length;
            return Color.Lerp(PrismFlow[a], PrismFlow[b], u - Mathf.Floor(u));
        }

        /// <summary>v3.25.0 卡牌光效：背后旋转光芒射线 + 卡面斜向扫光 + 卡框游走星屑（全部位于卡面文字/图标之下或卡框外沿）。</summary>
        private void UpdateCardFx(CardView cv, int idx, float t, float now, float dt, float hover, float dim, float boost)
        {
            if (cv == null || cv.root == null) return;
            int rarity = cv.rarity;
            Color flow = rarity == 2 ? PrismAt(t * 0.55f + idx * 0.8f) : Color.white;

            // 1) 旋转光芒射线（卡后，只在卡牌外沿露出）
            if (cv.rays != null)
            {
                float baseA = rarity == 0 ? 0.16f : (rarity == 1 ? 0.30f : 0.46f);
                float pulse = 0.72f + 0.28f * Mathf.Sin(t * (rarity == 2 ? 2.6f : 1.9f) + idx * 1.7f);
                float a = Mathf.Clamp01((baseA * pulse + hover * 0.30f + boost * 0.45f) * dim);
                Color rc = rarity == 2 ? Color.Lerp(cv.rayTint, flow, 0.8f) : cv.rayTint;
                cv.rays.color = new Color(rc.r, rc.g, rc.b, a);
                float rotSpeed = rarity == 0 ? 3.2f : (rarity == 1 ? 6.5f : 15f);
                cv.rays.rectTransform.localRotation = Quaternion.Euler(0f, 0f, t * rotSpeed + idx * 23f);
                float rs = 1f + 0.05f * hover + 0.10f * boost + 0.025f * Mathf.Sin(t * 1.7f + idx);
                cv.rays.rectTransform.localScale = new Vector3(rs, rs, 1f);
            }

            // 2) 卡面斜向扫光（每张卡错峰循环；刷新换牌后额外爆闪一次）
            if (cv.sweep != null && cv.sweepBand != null)
            {
                float period = rarity == 2 ? 2.6f : (rarity == 1 ? 3.0f : 3.8f);
                float k = Mathf.Repeat(t + idx * 1.15f, period) / 0.92f;
                float sweepA = 0f;
                if (k < 1f)
                {
                    float ek = k * k * (3f - 2f * k);
                    float sx = Mathf.Lerp(-CardW * 0.98f, CardW * 0.98f, ek);
                    cv.sweepBand.anchoredPosition = new Vector2(sx, 0f);
                    float env = Mathf.Sin(Mathf.PI * k);
                    float strength = rarity == 0 ? 0.30f : (rarity == 1 ? 0.44f : 0.60f);
                    sweepA = Mathf.Pow(Mathf.Clamp01(env), 0.65f) * strength * (1f + hover * 0.6f + boost * 0.8f);
                }
                float flash = Mathf.Clamp01(1f - (now - cv.flashT0) / 0.55f);
                if (flash > 0f)
                {
                    cv.sweepBand.anchoredPosition = new Vector2(Mathf.Lerp(-CardW * 0.3f, CardW * 0.5f, 1f - flash), 0f);
                    sweepA = Mathf.Max(sweepA, flash * 0.85f);
                }
                sweepA = Mathf.Clamp01(sweepA * dim);
                Color sc = rarity == 2 ? Color.Lerp(cv.sweepTint, flow, 0.65f) : cv.sweepTint;
                cv.sweep.color = new Color(sc.r, sc.g, sc.b, sweepA);
            }

            // 3) 沿卡框四周缓缓游走的星屑（卡框边沿 & 外沿，不压卡面文字）
            if (cv.sparks != null)
            {
                float W = CardW + 26f, H = CardH + 26f;
                float per = 2f * (W + H);
                for (int s = 0; s < cv.sparks.Count; s++)
                {
                    CardSpark sp = cv.sparks[s];
                    if (sp == null || sp.rt == null) continue;
                    float d = Mathf.Repeat((sp.p0 + t * sp.speed) * per + per, per);
                    float x, y;
                    if (d < W) { x = -W * 0.5f + d; y = H * 0.5f; }
                    else if (d < W + H) { x = W * 0.5f; y = H * 0.5f - (d - W); }
                    else if (d < 2f * W + H) { x = W * 0.5f - (d - W - H); y = -H * 0.5f; }
                    else { x = -W * 0.5f; y = -H * 0.5f + (d - 2f * W - H); }
                    float wob = Mathf.Sin(t * 1.3f + sp.phase) * sp.wobble;
                    float len = Mathf.Max(0.001f, Mathf.Sqrt(x * x + y * y));
                    x += x / len * wob; y += y / len * wob;
                    sp.rt.anchoredPosition = new Vector2(x, y);
                    float tw = 0.5f + 0.5f * Mathf.Sin(t * (1.6f + Mathf.Abs(sp.speed) * 60f) + sp.phase);
                    float a = Mathf.Pow(tw, 1.6f) * (rarity == 0 ? 0.62f : (rarity == 1 ? 0.85f : 1.0f)) * (1f + hover * 0.35f + boost * 0.8f);
                    Color sc = cv.sparkTint;
                    if (rarity == 2) sc = PrismFlow[((sp.colorIdx + (int)(t * 0.6f)) % PrismFlow.Length + PrismFlow.Length) % PrismFlow.Length];
                    else if (rarity == 1) sc = Color.Lerp(cv.sparkTint, Color.white, 0.25f + 0.25f * Mathf.Sin(sp.phase));
                    sp.img.color = new Color(sc.r, sc.g, sc.b, Mathf.Clamp01(a * dim));
                    float pulse = 0.72f + 0.34f * tw;
                    sp.rt.localScale = new Vector3(pulse, pulse, 1f);
                    sp.rt.localRotation = Quaternion.Euler(0f, 0f, t * sp.spin + sp.phase * 57f);
                }
            }
        }

        private static float EaseOutCubic(float k)
        {
            k = Mathf.Clamp01(k);
            float u = 1f - k;
            return 1f - u * u * u;
        }

        private static float EaseOutBack(float k)
        {
            k = Mathf.Clamp01(k);
            const float c1 = 1.70158f;
            const float c3 = c1 + 1f;
            float u = k - 1f;
            return 1f + c3 * u * u * u + c1 * u * u;
        }
    }
}