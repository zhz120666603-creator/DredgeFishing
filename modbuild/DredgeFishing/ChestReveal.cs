using System;
using System.Collections.Generic;
using HarmonyLib;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using TMPro;

namespace DredgeFishing
{
    // 海底宝箱解锁时弹出「开箱时刻」风格的开箱演出：
    //   Opening(2.65s) 材质开箱动画 → 逐件展示收获(自动逐件 1.6s/件，可点击/空格提前切下一件，「全部展示」直达汇总)
    //   → 汇总全部物品卡片 + 总价值 count-up → 只有点击「确定」才关闭。
    // 输入：点击 / 空格 / 回车 = 下一件；Esc = 全部展示；汇总界面仅「确定」按钮可关闭。
    [HarmonyPatch(typeof(LockHelper), "UnlockContainer")]
    internal static class SeaChestUnlockPatch
    {
        [HarmonyPrefix]
        internal static void Prefix(GameItem item, bool force, out bool __state)
        {
            __state = false;
            try
            {
                __state = !force && item != null && !SaveManager.IsDecoding
                    && SeaChests.IsSeaChest(item) && LockHelper.IsCurrentlyLocked(item);
            }
            catch { }
        }

        [HarmonyPostfix]
        internal static void Postfix(GameItem item, bool force, bool __state)
        {
            try
            {
                if (item == null || !SeaChests.IsSeaChest(item)) return;

                // LockHelper.UnlockContainer 会把 unitValue 改成 15，这里改回箱子售价。
                SeaChests.RestoreAppearance(item);
                SeaChests.RestoreValue(item);

                // 读档时 LoadLockedContainer → UnlockContainer(force:true) 自动解锁，不弹演出。
                if (force || !__state) return;
                if (item.GetTagReadonly("LOCK_STATUS").GetBool()) return;

                // v3.45.2：箱内物品必须在玩家真正解锁的这一刻才随机生成，不能提前预装。
                SeaChests.EnsureContentsOnOpen(item);
                List<ChestReward> rewards = SeaChests.ReadRewards(item);
                // v3.20.0：宝箱开出的遗物在揭晓时记入遗物收藏成就。
                try
                {
                    if (rewards != null)
                    {
                        for (int i = 0; i < rewards.Count; i++)
                        {
                            GameItem ri = rewards[i] != null ? rewards[i].Item : null;
                            if (ri == null || !SpecialTreasures.IsTreasure(ri)) continue;
                            TreasureDef rdef = SpecialTreasures.KindOf(ri);
                            if (rdef != null) FishAchievements.OnRelicObtained(rdef.Kind);
                        }
                    }
                }
                catch { }
                ChestReveal.Present(item, rewards);
            }
            catch (Exception e)
            {
                Debug.LogWarning("[DredgeFishing] chest unlock reveal failed: " + e.Message);
            }
        }
    }

    public static class ChestReveal
    {
        private static GameObject _current;

        public static void Present(GameItem chest, List<ChestReward> rewards)
        {
            try
            {
                ChestDef def = SeaChests.KindOf(chest);
                if (def == null && chest != null)
                {
                    string cid = "";
                    try { cid = chest.identifier ?? ""; } catch { }
                    if (cid == DredgeMaterials.OldSealedBoxId)
                    {
                        def = new ChestDef
                        {
                            Kind = "oldseal",
                            Id = DredgeMaterials.OldSealedBoxId,
                            Sprite = DredgeMaterials.OldSealedBoxId,
                            Value = 450L,
                            Theme = new Color(0.62f, 0.52f, 0.86f, 1f)
                        };
                    }
                }
                if (def == null) return;
                if (rewards == null) rewards = new List<ChestReward>();
                if (_current != null) UnityEngine.Object.Destroy(_current);

                GameObject go = new GameObject("DredgeFishing Chest Reveal");
                ChestRevealController comp = go.AddComponent<ChestRevealController>();
                comp.Configure(def, rewards);
                _current = go;
            }
            catch (Exception e)
            {
                Debug.LogWarning("[DredgeFishing] chest reveal open failed: " + e.Message);
            }
        }
    }

    public sealed class ChestRevealController : MonoBehaviour
    {
        private const float UiScale = 0.70f;
        private const float PanelW = 1040f;
        private const float PanelH = 660f;
        private const float OpenSeconds = 2.65f;
        private const float OpenMoment = 1.55f;
        private const float ChestY = 22f;
        private const float ChestW = 436f;
        private const float ChestH = 291f;

        private static readonly Color TextMain = new Color(0.96f, 0.975f, 0.99f, 1f);
        private static readonly Color TextMuted = new Color(0.62f, 0.69f, 0.77f, 1f);
        private static readonly Color ChipDark = new Color(0.035f, 0.055f, 0.09f, 0.82f);
        private static readonly Color BtnInk = new Color(0.05f, 0.075f, 0.12f, 1f);

        private enum Phase { Opening, Item, Summary }

        private sealed class UIButton
        {
            public RectTransform Root;
            public Image Glow, Fill, Border;
            public Text Label;
            public bool Primary;
            public float HoverT, PressT;
        }

        private sealed class Mote
        {
            public RectTransform Rect;
            public Image Image;
            public Color Tint;
            public float X, Y, Speed, Sway, Phase, Twinkle, BaseAlpha;
        }

        private sealed class SumCard
        {
            public RectTransform Root;
            public CanvasGroup Group;
            public Image Glow, Fill, Border, Icon;
            public Text Name, Value;
        }

        // ---- 数据 ----
        private ChestDef _def;
        private List<ChestReward> _rewards;
        private Color _tint, _bright, _deep;
        private Sprite _closedSprite, _openSprite;
        private long _total;
        private Phase _phase;
        private float _phaseStart;
        private float _phaseAt;
        private int _index = -1;
        private bool _closing;
        private float _closeT;

        // ---- 根 ----
        private CanvasGroup _group;
        private RectTransform _panel;
        private ChestTidalFilaments _tidalFilaments;
        private float _tidalStart;
        private Image _dim, _bgGlow, _vignette, _flash;
        private readonly List<Mote> _bokeh = new List<Mote>();
        private readonly List<Mote> _dust = new List<Mote>();
        // v3.11.21 面板华丽装饰：四角宝石辉光、顶部纹章宝石、沿边框游走的流光
        private readonly List<Image> _cornerGlows = new List<Image>();
        private readonly List<Image> _cornerGems = new List<Image>();
        private Image _crestGlow, _crestGem, _glintTop, _glintBottom, _glintLeft, _glintRight;

        // ---- 开箱阶段 ----
        private RectTransform _openRoot, _chestRect;
        private Image _aura, _ringA, _ringB, _floorGlow, _chestGlow, _chestImg, _pillar, _pillarL, _pillarR, _burstRing, _burstRing2, _burstRing3, _whiteFlash;
        private Image _sigilOuter, _sigilInner, _floorRing;
        private readonly List<Image> _openRays = new List<Image>();
        private Image _progressBg, _progressFill;
        private Text _openingLabel;
        private readonly List<Image> _sparks = new List<Image>();
        private readonly List<float> _sparkSeed = new List<float>();
        private bool _openMomentPlayed;

        // ---- 单件展示 ----
        private RectTransform _itemRoot;
        private Image _itemGlow, _itemDisc, _itemRingA, _itemRingB, _itemRingC, _itemSigil, _itemBeam, _itemFloorRing, _itemMask, _itemSweep, _itemIcon, _itemFlash, _itemChip;
        private readonly List<Image> _itemRays = new List<Image>();
        private readonly List<Image> _itemStars = new List<Image>();
        private Text _itemGot, _itemCount, _itemName, _itemValue;
        private Color _itemTint, _itemBright;

        // ---- 汇总 ----
        private RectTransform _sumRoot;
        private Image _sumSigil, _sumCrestGlow;
        private Text _sumTitle, _sumTotalLabel, _sumTotal;
        private readonly List<SumCard> _cards = new List<SumCard>();

        // ---- 按钮 ----
        private UIButton _btnNext, _btnAll, _btnDone;
        private bool _btnNextHover, _btnNextPress, _btnAllHover, _btnAllPress, _btnDoneHover, _btnDonePress;

        // ---- 音频 ----
        private AudioSource _source;
        private AudioClip _openChime, _openClip, _itemClip;

        // ================================================================ 初始化

        public void Configure(ChestDef def, List<ChestReward> rewards)
        {
            _def = def;
            _rewards = rewards ?? new List<ChestReward>();
            _tint = def.Theme;
            _bright = Color.Lerp(_tint, Color.white, 0.55f);
            _deep = Color.Lerp(_tint, new Color(0.03f, 0.05f, 0.09f), 0.64f);

            _closedSprite = DredgeFishingMod.GetModSprite(def.Sprite);
            _openSprite = DredgeFishingMod.GetModSprite(def.Sprite + "_u");

            _total = 0L;
            for (int i = 0; i < _rewards.Count; i++)
            {
                if (_rewards[i] != null) _total += Math.Max(0L, _rewards[i].Value);
            }

            EnsureEventSystem();
            BuildAudio();
            BuildLayout();
            BuildSummaryCards();
            HideVanillaTooltip(); // 清掉打开宝箱前可能残留的原版物品详情浮窗
            BeginOpening();
        }

        private void BuildAudio()
        {
            try
            {
                _source = gameObject.AddComponent<AudioSource>();
                _source.playOnAwake = false;
                _source.spatialBlend = 0f;
                _openChime = ShowcaseSynth.Reveal(2);
                _openClip = ShowcaseSynth.ChestOpen(_def != null ? _def.Kind : "wood");
    
                try
                {
                    EmporiumAudioPlayer player = EmporiumAudioPlayer.Instance;
                    if (player != null && player.audioButton3 != null)
                    {
                        _source.outputAudioMixerGroup = player.audioButton3.outputAudioMixerGroup;
                        _source.volume = player.audioButton3.volume;
                        _source.mute = player.audioButton3.mute;
                    }
                }
                catch { }
            }
            catch { _source = null; }
        }

        // ================================================================ 布局

        private void BuildLayout()
        {
            Canvas canvas = gameObject.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 32001;

            CanvasScaler scaler = gameObject.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1200f / UiScale, 760f / UiScale);
            // 遮罩层设为可接收射线并挂 GraphicRaycaster，阻止开箱演出期间点击穿透到后面的商店/背包界面。
            gameObject.AddComponent<GraphicRaycaster>();

            _group = gameObject.AddComponent<CanvasGroup>();
            _group.alpha = 0f;
            _group.blocksRaycasts = true;
            _group.interactable = true;

            BuildBackdrop();
            BuildPanelFrame();
            BuildOpeningStage();
            BuildItemStage();
            BuildSummaryStage();
            BuildButtons();

            // 最上层闪白
            _flash = FullImage("Flash", new Color(1f, 1f, 1f, 0f));
            _flash.transform.SetAsLastSibling();
        }

        private void BuildBackdrop()
        {
            _dim = FullImage("Dim", new Color(0.015f, 0.025f, 0.045f, 0.88f));
            _dim.raycastTarget = true; // 全屏拦截点击，防止误触底层界面导致物品被移动/出售
            // v3.39.0：原版 RenderHandler.RaycastElement<T> 用 EventSystem.RaycastAll 遍历命中物，
            // 但只在命中带 TreeNodeRender 的物体时才会停下返回；普通 Image 遮罩会被跳过，
            // 导致鼠标继续命中背后背包/窗口里的物品，弹出「工具箱」等原版详情并触发交互。
            // 这里给全屏遮罩挂一个空 TreeNodeRender（window/element/parent 均为空时 FindParentElement 返回 default），
            // 射线遍历到这一层立即停止，鼠标与开箱界面背后的元素彻底隔离。
            try { _dim.gameObject.AddComponent<TreeNodeRender>(); } catch { }
            _dim.transform.SetAsFirstSibling();

            _bgGlow = CImage(transform, "Backdrop glow", 0f, 20f, 2000f, 1400f, Alpha(_tint, 0.18f));
            _bgGlow.sprite = ShowcaseSprites.Glow;
            _bgGlow.transform.SetAsFirstSibling();

            System.Random rnd = new System.Random(4111 + _def.Kind.GetHashCode() * 131);
            for (int i = 0; i < 5; i++)
            {
                float sz = 150f + (float)rnd.NextDouble() * 190f;
                Image orb = CImage(transform, "Bokeh " + i, 0f, 0f, sz, sz, Alpha(_tint, 0.05f));
                orb.sprite = ShowcaseSprites.Glow;
                Mote m = new Mote
                {
                    Rect = orb.rectTransform, Image = orb,
                    Tint = i % 2 == 0 ? _tint : _bright,
                    X = ((float)rnd.NextDouble() * 2f - 1f) * 820f,
                    Y = ((float)rnd.NextDouble() * 2f - 1f) * 500f,
                    Speed = 5f + (float)rnd.NextDouble() * 9f,
                    Sway = 0.25f + (float)rnd.NextDouble() * 0.35f,
                    Phase = (float)rnd.NextDouble() * 6.28f,
                    Twinkle = 0.4f + (float)rnd.NextDouble() * 0.5f,
                    BaseAlpha = 0.035f + (float)rnd.NextDouble() * 0.035f
                };
                _bokeh.Add(m);
                orb.transform.SetAsFirstSibling();
            }
            for (int i = 0; i < 26; i++)
            {
                float sz = 3f + (float)rnd.NextDouble() * 5f;
                Image dot = CImage(transform, "Dust " + i, 0f, 0f, sz, sz, Alpha(Color.white, 0.3f));
                dot.sprite = ShowcaseSprites.Glow;
                Mote m = new Mote
                {
                    Rect = dot.rectTransform, Image = dot,
                    Tint = i % 3 == 0 ? Color.white : (i % 3 == 1 ? _tint : _bright),
                    X = ((float)rnd.NextDouble() * 2f - 1f) * 800f,
                    Y = ((float)rnd.NextDouble() * 2f - 1f) * 480f,
                    Speed = 10f + (float)rnd.NextDouble() * 24f,
                    Sway = 0.5f + (float)rnd.NextDouble() * 0.9f,
                    Phase = (float)rnd.NextDouble() * 6.28f,
                    Twinkle = 1.2f + (float)rnd.NextDouble() * 2.2f,
                    BaseAlpha = 0.18f + (float)rnd.NextDouble() * 0.30f
                };
                _dust.Add(m);
                dot.transform.SetAsFirstSibling();
            }

            _vignette = FullImage("Vignette", new Color(1f, 1f, 1f, 0.85f));
            _vignette.sprite = ShowcaseSprites.Vignette;
        }

        private void BuildPanelFrame()
        {
            _panel = CNode(transform, "Chest panel", 0f, 0f, PanelW, PanelH);

            Image shadow = CImage(_panel, "Panel shadow", 0f, -8f, PanelW + 26f, PanelH + 26f, new Color(0f, 0f, 0f, 0.5f));
            shadow.sprite = ShowcaseSprites.RoundFill; shadow.type = Image.Type.Sliced;

            // 外圈主题辉光描边（画在面板底板之下，仅露出面板外侧一圈柔光，形成网游品质感的外发光边框）
            Image outerGlow = CImage(_panel, "Panel outer glow", 0f, 0f, PanelW + 24f, PanelH + 24f, Alpha(_tint, 0.38f));
            outerGlow.sprite = ShowcaseSprites.RoundBorder; outerGlow.type = Image.Type.Sliced;

            Color fillCol = Color.Lerp(new Color(0.055f, 0.08f, 0.13f, 1f), _deep, 0.38f);
            Image fill = CImage(_panel, "Panel fill", 0f, 0f, PanelW, PanelH, new Color(fillCol.r, fillCol.g, fillCol.b, 0.97f));
            fill.sprite = ShowcaseSprites.RoundFill; fill.type = Image.Type.Sliced;

            Image haze = CImage(_panel, "Panel haze", 0f, 50f, 980f, 600f, Alpha(_tint, 0.11f));
            haze.sprite = ShowcaseSprites.Glow;

            var tideNode = CNode(_panel, "Tidal filaments", 0f, 0f, PanelW - 22f, PanelH - 24f);
            _tidalFilaments = tideNode.gameObject.AddComponent<ChestTidalFilaments>();
            _tidalFilaments.Configure(ShowcaseSprites.TideVeil, Alpha(_bright, .42f));
            _tidalStart = Time.unscaledTime;


            Image border = CImage(_panel, "Panel border", 0f, 0f, PanelW, PanelH, Alpha(_tint, 0.62f));
            border.sprite = ShowcaseSprites.RoundBorder; border.type = Image.Type.Sliced;
            Image innerLine = CImage(_panel, "Panel inner line", 0f, 0f, PanelW - 12f, PanelH - 12f, Alpha(_bright, 0.16f));
            innerLine.sprite = ShowcaseSprites.RoundBorder; innerLine.type = Image.Type.Sliced;

            for (int sx = -1; sx <= 1; sx += 2)
            {
                for (int sy = -1; sy <= 1; sy += 2)
                {
                    float cx = sx * (PanelW * 0.5f - 18f);
                    float cy = sy * (PanelH * 0.5f - 18f);
                    Image h1 = CImage(_panel, "Corner h", cx - sx * 30f, cy, 64f, 3f, Alpha(_bright, 0.85f));
                    Image v1 = CImage(_panel, "Corner v", cx, cy - sy * 30f, 3f, 64f, Alpha(_bright, 0.85f));
                    Image h2 = CImage(_panel, "Corner h2", cx - sx * 42f, cy - sy * 9f, 44f, 2f, Alpha(_tint, 0.4f));
                    Image v2 = CImage(_panel, "Corner v2", cx - sx * 9f, cy - sy * 42f, 2f, 44f, Alpha(_tint, 0.4f));
                    Image gem = CImage(_panel, "Corner gem", cx - sx * 15f, cy - sy * 15f, 10f, 10f, _bright);
                    gem.sprite = ShowcaseSprites.Diamond;
                    Image cg = CImage(_panel, "Corner gem glow", cx - sx * 15f, cy - sy * 15f, 44f, 44f, Alpha(_bright, 0.30f));
                    cg.sprite = ShowcaseSprites.Glow;
                    cg.transform.SetSiblingIndex(gem.transform.GetSiblingIndex() - 1);
                    _cornerGems.Add(gem);
                    _cornerGlows.Add(cg);
                }
            }

            // 顶部中央纹章：发光宝石 + 两侧展开的翼线 + 翼尖小钻
            // v3.39.0：整组纹章下移到上边框内侧（crestY），Diamond 精灵本身已是菱形，不再额外旋转 45°
            //（之前旋转后菱形变方块、中心又压在上边框线上，脉冲放大时直接凸出面板外框）。
            float crestY = PanelH * 0.5f - 18f;
            _crestGlow = CImage(_panel, "Crest glow", 0f, crestY - 16f, 200f, 64f, Alpha(_bright, 0.26f));
            _crestGlow.sprite = ShowcaseSprites.Glow;
            for (int s = -1; s <= 1; s += 2)
            {
                Image wing = CImage(_panel, "Crest wing", s * 72f, crestY, 108f, 4f, Alpha(_bright, 0.78f));
                wing.sprite = ShowcaseSprites.LineGlow;
                wing.rectTransform.localRotation = Quaternion.Euler(0f, 0f, s * 9f);
                Image tip = CImage(_panel, "Crest wing tip", s * 126f, crestY + 7f, 9f, 9f, _bright);
                tip.sprite = ShowcaseSprites.Diamond; // 保持直立菱形，不再旋转成方块
            }
            _crestGem = CImage(_panel, "Crest gem", 0f, crestY, 24f, 24f, _bright);
            _crestGem.sprite = ShowcaseSprites.Diamond;

            // 沿四条边循环游走的流光条（中段亮、两端渐隐）
            Color glintCol = Color.Lerp(_bright, Color.white, 0.25f);
            _glintTop = CImage(_panel, "Border glint top", 0f, PanelH * 0.5f, 190f, 7f, Alpha(glintCol, 0f));
            _glintTop.sprite = ShowcaseSprites.LineGlow;
            _glintBottom = CImage(_panel, "Border glint bottom", 0f, -PanelH * 0.5f, 190f, 7f, Alpha(glintCol, 0f));
            _glintBottom.sprite = ShowcaseSprites.LineGlow;
            _glintLeft = CImage(_panel, "Border glint left", -PanelW * 0.5f, 0f, 190f, 7f, Alpha(glintCol, 0f));
            _glintLeft.sprite = ShowcaseSprites.LineGlow; _glintLeft.rectTransform.localRotation = Quaternion.Euler(0f, 0f, 90f);
            _glintRight = CImage(_panel, "Border glint right", PanelW * 0.5f, 0f, 190f, 7f, Alpha(glintCol, 0f));
            _glintRight.sprite = ShowcaseSprites.LineGlow; _glintRight.rectTransform.localRotation = Quaternion.Euler(0f, 0f, 90f);
        }

        private void BuildOpeningStage()
        {
            _openRoot = CNode(_panel, "Opening stage", 0f, 0f, PanelW, PanelH);

            _aura = CImage(_openRoot, "Aura", 0f, ChestY, 700f, 700f, Alpha(_tint, 0.18f));
            _aura.sprite = ShowcaseSprites.Glow;

            // 华丽星盘法阵：外层八芒星纹章缓慢旋转，内层双弧流光反向旋转；开箱前蓄能、开盖瞬间爆发
            _sigilOuter = CImage(_openRoot, "Sigil outer", 0f, ChestY - 4f, 650f, 650f, Alpha(_bright, 0f));
            _sigilOuter.sprite = ShowcaseSprites.Sigil;
            _sigilInner = CImage(_openRoot, "Sigil inner", 0f, ChestY - 4f, 460f, 460f, Alpha(_tint, 0f));
            _sigilInner.sprite = ShowcaseSprites.ArcRing;

            _ringA = CImage(_openRoot, "Ring A", 0f, ChestY, 560f, 560f, Alpha(_bright, 0.26f));
            _ringA.sprite = ShowcaseSprites.TideOrbit;

            _ringB = CImage(_openRoot, "Ring B", 0f, ChestY, 610f, 610f, Alpha(_tint, 0.32f));
            _ringB.sprite = ShowcaseSprites.TickRing;

            _pillar = CImage(_openRoot, "Pillar", 0f, ChestY - 30f, 250f, 560f, Alpha(_bright, 0f));
            _pillar.sprite = ShowcaseSprites.Beam;
            _pillar.rectTransform.pivot = new Vector2(0.5f, 0.5f);

            // 开盖后从宝箱口向两侧扇形张开的三重神光：中央主光柱 + 左右斜射副光柱
            _pillarL = CImage(_openRoot, "Pillar L", -64f, ChestY - 20f, 170f, 560f, Alpha(_bright, 0f));
            _pillarL.sprite = ShowcaseSprites.Beam;
            _pillarL.rectTransform.localRotation = Quaternion.Euler(0f, 0f, 11f);
            _pillarR = CImage(_openRoot, "Pillar R", 64f, ChestY - 20f, 170f, 560f, Alpha(_bright, 0f));
            _pillarR.sprite = ShowcaseSprites.Beam;
            _pillarR.rectTransform.localRotation = Quaternion.Euler(0f, 0f, -11f);

            _floorGlow = CImage(_openRoot, "Floor glow", 0f, ChestY - 132f, 560f, 150f, Alpha(_tint, 0.22f));
            _floorGlow.sprite = ShowcaseSprites.Glow;

            // 地面透视法阵环
            _floorRing = CImage(_openRoot, "Floor ring", 0f, ChestY - 136f, 560f, 190f, Alpha(_bright, 0f));
            _floorRing.sprite = ShowcaseSprites.RingY;

            // 开箱瞬间的放射光翼：12 道自箱底向四周均匀展开的细光束
            for (int k = 0; k < 12; k++)
            {
                Image ray = CImage(_openRoot, "Open ray " + k, 0f, ChestY - 18f, 58f, 430f, Alpha(_bright, 0f));
                ray.sprite = ShowcaseSprites.Beam;
                ray.rectTransform.pivot = new Vector2(0.5f, 0f);
                ray.rectTransform.anchoredPosition = new Vector2(0f, ChestY - 18f);
                ray.rectTransform.localRotation = Quaternion.Euler(0f, 0f, k * 30f);
                _openRays.Add(ray);
            }

            _burstRing = CImage(_openRoot, "Burst ring", 0f, ChestY, 420f, 420f, Alpha(_bright, 0f));
            _burstRing.sprite = ShowcaseSprites.Ring;
            _burstRing2 = CImage(_openRoot, "Burst ring 2", 0f, ChestY, 470f, 470f, Alpha(_bright, 0f));
            _burstRing2.sprite = ShowcaseSprites.Ring;
            _burstRing3 = CImage(_openRoot, "Burst ring 3", 0f, ChestY, 540f, 540f, Alpha(_tint, 0f));
            _burstRing3.sprite = ShowcaseSprites.Ring;

            _chestGlow = CImage(_openRoot, "Chest glow", 0f, ChestY, 600f, 600f, Alpha(_tint, 0.16f));
            _chestGlow.sprite = ShowcaseSprites.Glow;

            _chestRect = CNode(_openRoot, "Chest", 0f, ChestY, ChestW, ChestH);
            _chestImg = CImage(_chestRect, "Chest image", 0f, 0f, ChestW, ChestH, Color.white);
            _chestImg.sprite = _closedSprite;
            _chestImg.preserveAspect = true;

            // 星火粒子：开箱前绕箱汇聚，开盖瞬间向外炸开；后 16 颗在开箱后成为自箱中不断升腾的金色财宝光点
            System.Random rnd = new System.Random(9973 + _def.Kind.Length * 71);
            for (int i = 0; i < 42; i++)
            {
                bool star = i % 3 == 0;
                bool diamond = i >= 26 && i % 4 == 1;
                float sz = diamond ? (12f + (float)rnd.NextDouble() * 8f)
                    : (star ? (16f + (float)rnd.NextDouble() * 12f) : (12f + (float)rnd.NextDouble() * 22f));
                Image sp = CImage(_openRoot, "Spark " + i, 0f, ChestY, sz, sz, Alpha(i % 2 == 0 ? _bright : _tint, 0f));
                sp.sprite = diamond ? ShowcaseSprites.Diamond : (star ? ShowcaseSprites.Sparkle : ShowcaseSprites.Glow);
                // v3.39.0：Diamond 精灵本身就是菱形，不再额外旋转 45°（否则碎钻会变成小方块）
                _sparks.Add(sp);
                _sparkSeed.Add((float)rnd.NextDouble());
            }

            _whiteFlash = CImage(_openRoot, "White flash", 0f, ChestY, 900f, 600f, new Color(1f, 0.98f, 0.9f, 0f));
            _whiteFlash.sprite = ShowcaseSprites.Glow;

            _progressBg = CImage(_openRoot, "Progress bg", 0f, -238f, 460f, 12f, new Color(0.02f, 0.035f, 0.06f, 0.85f));
            _progressBg.sprite = ShowcaseSprites.RoundFill; _progressBg.type = Image.Type.Sliced;

            _progressFill = CImage(_progressBg.transform, "Progress fill", 0f, 0f, 0f, 8f, _bright);
            _progressFill.sprite = ShowcaseSprites.RoundFill; _progressFill.type = Image.Type.Sliced;
            _progressFill.rectTransform.pivot = new Vector2(0f, 0.5f);
            _progressFill.rectTransform.anchorMin = new Vector2(0.5f, 0.5f);
            _progressFill.rectTransform.anchorMax = new Vector2(0.5f, 0.5f);
            _progressFill.rectTransform.anchoredPosition = new Vector2(-228f, 0f);
            _progressFill.rectTransform.sizeDelta = new Vector2(0f, 8f);

            _openingLabel = CText(_openRoot, "Opening label", Loc.T("chest.reveal.opening"), 0f, -196f, 600f, 40f, 30, TextMain, TextAnchor.MiddleCenter);
            _openingLabel.fontStyle = FontStyle.Bold;
            AddShadow(_openingLabel, new Color(0f, 0f, 0f, 0.6f), new Vector2(0f, -2f));
        }

        private void BuildItemStage()
        {
            _itemRoot = CNode(_panel, "Item stage", 0f, 0f, PanelW, PanelH);

            _itemGlow = CImage(_itemRoot, "Item glow", 0f, 26f, 580f, 580f, Alpha(_tint, 0.2f));
            _itemGlow.sprite = ShowcaseSprites.Glow;

            // 单件展示的华丽星盘背景 + 竖向神光（随物品品级换色）
            _itemSigil = CImage(_itemRoot, "Item sigil", 0f, 26f, 500f, 500f, Alpha(_bright, 0.22f));
            _itemSigil.sprite = ShowcaseSprites.Sigil;
            _itemBeam = CImage(_itemRoot, "Item beam", 0f, 26f, 240f, 540f, Alpha(_bright, 0.12f));
            _itemBeam.sprite = ShowcaseSprites.Beam;

            _itemDisc = CImage(_itemRoot, "Item disc", 0f, 26f, 330f, 330f, new Color(1f, 1f, 1f, 0.05f));
            _itemDisc.sprite = ShowcaseSprites.Disc;

            for (int k = 0; k < 12; k++)
            {
                Image ray = CImage(_itemRoot, "Item ray " + k, 0f, 26f, 64f, 400f, Alpha(_bright, 0.07f));
                ray.sprite = ShowcaseSprites.Beam;
                ray.rectTransform.pivot = new Vector2(0.5f, 0f);
                ray.rectTransform.anchoredPosition = new Vector2(0f, 26f);
                ray.rectTransform.localRotation = Quaternion.Euler(0f, 0f, k * 30f);
                _itemRays.Add(ray);
            }

            _itemRingA = CImage(_itemRoot, "Item ring A", 0f, 26f, 430f, 430f, Alpha(_bright, 0.26f));
            _itemRingA.sprite = ShowcaseSprites.TideOrbit;

            _itemRingB = CImage(_itemRoot, "Item ring B", 0f, 26f, 470f, 470f, Alpha(_tint, 0.32f));
            _itemRingB.sprite = ShowcaseSprites.TickRing;

            _itemRingC = CImage(_itemRoot, "Item ring C", 0f, 26f, 390f, 390f, Alpha(_tint, 0.28f));
            _itemRingC.sprite = ShowcaseSprites.TideOrbit;

            _itemFloorRing = CImage(_itemRoot, "Item floor ring", 0f, -104f, 440f, 150f, Alpha(_tint, 0.30f));
            _itemFloorRing.sprite = ShowcaseSprites.RingY;

            _itemIcon = CImage(_itemRoot, "Item icon", 0f, 26f, 220f, 200f, Color.white);
            _itemIcon.preserveAspect = true;

            _itemFlash = CImage(_itemRoot, "Item flash", 0f, 26f, 380f, 380f, new Color(1f, 1f, 1f, 0f));
            _itemFlash.sprite = ShowcaseSprites.Glow;

            // 宝物揭晓时斜向扫过图标的金色高光带
            _itemMask = CImage(_itemRoot, "Reward silhouette",0f,26f,220f,200f,Color.white);
            _itemMask.gameObject.AddComponent<UnityEngine.UI.Mask>().showMaskGraphic=false;
            _itemSweep = CImage(_itemMask.rectTransform, "Item sweep", 0f, 0f, 82f, 450f, new Color(1f, 0.98f, 0.9f, 0f));
            _itemSweep.sprite = ShowcaseSprites.SheenBand;
            _itemSweep.rectTransform.localRotation = Quaternion.Euler(0f, 0f, 24f);

            for (int i = 0; i < 12; i++)
            {
                Image star = CImage(_itemRoot, "Item star " + i, 0f, 26f, 20f, 20f, Alpha(Color.white, 0.7f));
                star.sprite = (i % 2 == 0) ? ShowcaseSprites.Sparkle : ShowcaseSprites.Diamond;
                _itemStars.Add(star);
            }

            foreach(int side in new[]{-1,1})
            {
                CImage(_itemRoot,"Ripple",side*213f,248f,178f,4f,Alpha(_bright,.75f)).sprite=ShowcaseSprites.LineGlow;
                CImage(_itemRoot,"Pearl",side*112f,248f,14f,14f,_bright).sprite=ShowcaseSprites.Diamond;
            }
            _itemGot = CText(_itemRoot, "Item got", Loc.T("chest.reveal.got"), 0f, 248f, 208f, 42f, 28, _bright, TextAnchor.MiddleCenter);
            _itemGot.fontStyle = FontStyle.Bold;
            _itemCount = CText(_itemRoot, "Item count", "", 372f, 280f, 240f, 30f, 24, TextMain, TextAnchor.MiddleRight);

            _itemName = CText(_itemRoot, "Item name", "", 0f, -152f, 880f, 52f, 38, TextMain, TextAnchor.MiddleCenter);
            _itemName.resizeTextForBestFit=true; _itemName.resizeTextMinSize=18; _itemName.resizeTextMaxSize=38;
            _itemName.fontStyle = FontStyle.Bold;
            _itemName.horizontalOverflow = HorizontalWrapMode.Wrap;
            _itemName.verticalOverflow = VerticalWrapMode.Truncate;
            AddShadow(_itemName, new Color(0f, 0f, 0f, 0.65f), new Vector2(0f, -2f));

            _itemChip = CImage(_itemRoot, "Item chip", 0f, -206f, 320f, 46f, ChipDark);
            _itemChip.sprite = ShowcaseSprites.RoundFill; _itemChip.type = Image.Type.Sliced;

            _itemValue = CText(_itemChip.transform, "Item value", "", 0f, 0f, 300f, 42f, 24, _bright, TextAnchor.MiddleCenter);
            _itemValue.fontStyle = FontStyle.Bold;
        }

        private void BuildSummaryStage()
        {
            _sumRoot = CNode(_panel, "Summary stage", 0f, 0f, PanelW, PanelH);

            Image glow = CImage(_sumRoot, "Sum glow", 0f, 30f, 900f, 620f, Alpha(_tint, 0.10f));
            glow.sprite = ShowcaseSprites.Glow;

            // 汇总界面背后的淡金大星盘 + 顶部纹章辉光
            _sumSigil = CImage(_sumRoot, "Sum sigil", 0f, 36f, 780f, 780f, Alpha(_tint, 0.08f));
            _sumSigil.sprite = ShowcaseSprites.Sigil;
            _sumCrestGlow = CImage(_sumRoot, "Sum crest glow", 0f, 272f, 240f, 92f, Alpha(_bright, 0.20f));
            _sumCrestGlow.sprite = ShowcaseSprites.Glow;

            _sumTitle = CText(_sumRoot, "Sum title", Loc.T("chest.reveal.summary"), 0f, 270f, 700f, 54f, 44, _bright, TextAnchor.MiddleCenter);
            _sumTitle.fontStyle = FontStyle.Bold;
            AddShadow(_sumTitle, new Color(0f, 0f, 0f, 0.6f), new Vector2(0f, -2f));

            // 标题两侧装饰线
            for (int s = -1; s <= 1; s += 2)
            {
                Image line = CImage(_sumRoot, "Sum line", s * 232f, 270f, 120f, 2f, Alpha(_tint, 0.55f));
                Image gem = CImage(_sumRoot, "Sum gem", s * 166f, 270f, 10f, 10f, _bright);
                gem.sprite = ShowcaseSprites.Diamond;
            }

            _sumTotalLabel = CText(_sumRoot, "Sum total label", Loc.T("chest.reveal.total"), 0f, -198f, 400f, 28f, 22, TextMuted, TextAnchor.MiddleCenter);
            _sumTotal = CText(_sumRoot, "Sum total", "", 0f, -238f, 700f, 46f, 36, _bright, TextAnchor.MiddleCenter);
            _sumTotal.fontStyle = FontStyle.Bold;
            AddShadow(_sumTotal, new Color(0f, 0f, 0f, 0.6f), new Vector2(0f, -2f));
        }

        private void BuildSummaryCards()
        {
            int count = _rewards.Count;
            if (count <= 0) return;
            int cols = count<=5 ? count : count<=8 ? 4 : count<=10 ? 5 : count<=18 ? 6 : count<=28 ? 7 : 9;
            int rows = (count + cols - 1) / cols;
            float cardW=Mathf.Min(142f, 918f/cols - 8f);
            float rowStep=Mathf.Min(172f,400f/rows);
            float baseY=25f+(rows-1)*rowStep*.5f;
            const float gapX=8f;

            for (int i = 0; i < count; i++)
            {
                int row = i / cols;
                int col = i % cols;
                int inRow = Mathf.Min(cols, count - row * cols);
                float x = (col - (inRow - 1) * 0.5f) * (cardW + gapX);
                float y = baseY - row * rowStep;
                _cards.Add(CreateCard(i, x, y,cardW,rowStep-8f));
            }
        }

        private SumCard CreateCard(int index, float x, float y,float cardW,float cardH)
        {
            ChestReward r = _rewards[index];
            int tier = ShowcaseStyle.FeedbackTier(r.Value);
            Color tc = ShowcaseStyle.ForTier(tier).Tint;
            Color tb = Color.Lerp(tc, Color.white, 0.5f);
            float iconH=cardH-54f;
            float iconW=cardW-12f;

            SumCard c = new SumCard();
            c.Root = CNode(_sumRoot, "Reward " + index, x, y, cardW, cardH);
            c.Group = c.Root.gameObject.AddComponent<CanvasGroup>();
            c.Group.alpha = 0f;
            c.Group.interactable = false;
            c.Group.blocksRaycasts = false;

            c.Glow = CImage(c.Root, "Glow", 0f, 0f, cardW+20f, cardH+20f, Alpha(tc, 0.18f));
            c.Glow.sprite = ShowcaseSprites.Glow;

            c.Fill = CImage(c.Root, "Fill", 0f, 0f, cardW, cardH, Color.Lerp(new Color(.025f,.055f,.09f,1f),tc,.13f));
            c.Fill.sprite = ShowcaseSprites.RoundFill; c.Fill.type = Image.Type.Sliced;

            c.Border = CImage(c.Root, "Border", 0f, 0f, cardW, cardH, Alpha(tc, 0.75f));
            c.Border.sprite = ShowcaseSprites.RoundBorder; c.Border.type = Image.Type.Sliced;

            CImage(c.Root,"Lustre",0f,cardH*.5f-3f,cardW*.81f,5f,tb).sprite=ShowcaseSprites.LineGlow;
            c.Icon = CImage(c.Root, "Icon", 0f, 24f, iconW, iconH, Color.white);
            c.Icon.sprite = r.Icon;
            c.Icon.preserveAspect = true;
            FitIcon(c.Icon, r.Icon, iconW, iconH);
            c.Icon.enabled = r.Icon != null;

            Text val = CText(c.Root, "Value", FormatNumber(r.Value), 0f, 36f-cardH*.5f, cardW-6f, 21f, 17, tb, TextAnchor.MiddleCenter);
            val.fontStyle = FontStyle.Bold;
            c.Value = val;

            c.Name = CText(c.Root, "Name", r.Name ?? "", 0f, 15f-cardH*.5f, cardW-6f, 26f, 16, TextMain, TextAnchor.MiddleCenter);
            c.Name.resizeTextForBestFit=true; c.Name.resizeTextMinSize=10; c.Name.resizeTextMaxSize=16;
            c.Name.horizontalOverflow = HorizontalWrapMode.Wrap;
            c.Name.verticalOverflow = VerticalWrapMode.Truncate;
            c.Name.lineSpacing = 0.86f;
            return c;
        }

        private void BuildButtons()
        {
            _btnNext = CreateButton(_panel, "Btn next", 0f, -288f, 264f, 56f, true);
            _btnAll = CreateButton(_panel, "Btn all", 376f, -288f, 186f, 46f, false);
            _btnDone = CreateButton(_panel, "Btn done", 0f, -296f, 300f, 56f, true);

            _btnNext.Label.text = Loc.T("chest.reveal.next");
            _btnAll.Label.text = Loc.T("chest.reveal.showall");
            _btnDone.Label.text = Loc.T("chest.reveal.done");

            _btnNext.Root.gameObject.SetActive(false);
            _btnAll.Root.gameObject.SetActive(false);
            _btnDone.Root.gameObject.SetActive(false);
        }

        private UIButton CreateButton(Transform parent, string name, float x, float y, float w, float h, bool primary)
        {
            UIButton b = new UIButton();
            b.Primary = primary;
            b.Root = CNode(parent, name, x, y, w, h);

            b.Glow = CImage(b.Root, "Glow", 0f, 0f, w * 1.55f, h * 2.7f, Alpha(_bright, primary ? 0.22f : 0.06f));
            b.Glow.sprite = ShowcaseSprites.Glow;

            b.Fill = CImage(b.Root, "Fill", 0f, 0f, w, h, primary ? _tint : ChipDark);
            b.Fill.sprite = ShowcaseSprites.RoundFill; b.Fill.type = Image.Type.Sliced;

            b.Border = CImage(b.Root, "Border", 0f, 0f, w, h, primary ? Alpha(_bright, 0.85f) : Alpha(_bright, 0.45f));
            b.Border.sprite = ShowcaseSprites.RoundBorder; b.Border.type = Image.Type.Sliced;

            b.Label = CText(b.Root, "Label", "", 0f, 0f, w - 18f, h, primary ? 30 : 24,
                primary ? BtnInk : TextMain, TextAnchor.MiddleCenter);
            b.Label.fontStyle = FontStyle.Bold;
            return b;
        }

        // ================================================================ 阶段切换

        private void SetButtonActive(UIButton b, bool on)
        {
            if (b != null && b.Root != null) b.Root.gameObject.SetActive(on);
        }

        private void BeginOpening()
        {
            _phase = Phase.Opening;
            _phaseStart = Time.unscaledTime;
            _phaseAt = _phaseStart;
            _openMomentPlayed = false;

            SetButtonActive(_btnNext, false);
            SetButtonActive(_btnAll, false);
            SetButtonActive(_btnDone, false);
            // 清掉底层界面可能残留的选中按钮，避免空格/回车误触发原界面按钮。
            try { if (EventSystem.current != null) EventSystem.current.SetSelectedGameObject(null); } catch { }
            _itemRoot.gameObject.SetActive(false);
            _sumRoot.gameObject.SetActive(false);
            _openRoot.gameObject.SetActive(true);

            _chestImg.sprite = _closedSprite;
            _chestImg.color = new Color(1f, 1f, 1f, 0f);
            _chestRect.anchoredPosition = new Vector2(0f, ChestY);
            _chestRect.localScale = Vector3.one;
            _chestRect.localRotation = Quaternion.identity;
            _whiteFlash.color = new Color(1f, 0.98f, 0.9f, 0f);
            _burstRing.color = Alpha(_bright, 0f);
            _burstRing.rectTransform.localScale = Vector3.one;
            _pillar.color = Alpha(_bright, 0f);
            _progressFill.rectTransform.sizeDelta = new Vector2(0f, 8f);
            _openingLabel.text = Loc.T("chest.reveal.opening");
            for (int i = 0; i < _sparks.Count; i++) _sparks[i].color = Alpha(_bright, 0f);

            PlayClip(_openChime, 0.27f);
        }

        private void OnOpenMoment()
        {
            if (_openSprite != null) _chestImg.sprite = _openSprite;
            // 开盖音效按箱体材质区分：木板嘎吱 / 沉闷石声 / 金属铰链 / 鎏金共鸣。
            PlayClip(_openClip, 0.72f);

        }

        private void EnterItem(int index)
        {
            if (index < 0 || index >= _rewards.Count) { EnterSummary(); return; }
            _phase = Phase.Item;
            _index = index;
            _phaseStart = Time.unscaledTime;
            _phaseAt = _phaseStart;

            _openRoot.gameObject.SetActive(false);
            _sumRoot.gameObject.SetActive(false);
            _itemRoot.gameObject.SetActive(true);

            ChestReward r = _rewards[index];
            int tier = ShowcaseStyle.FeedbackTier(r.Value);
            Color tt = ShowcaseStyle.ForTier(tier).Tint;
            _itemTint = Color.Lerp(tt, _tint, 0.35f);
            _itemBright = Color.Lerp(_itemTint, Color.white, 0.55f);
            _tintForItemGlow();

            _itemIcon.sprite = r.Icon;
            _itemIcon.enabled = r.Icon != null;
            FitIcon(_itemIcon, r.Icon, 300f, 225f);
            _itemMask.gameObject.SetActive(r.Icon!=null);
            _itemMask.sprite=r.Icon;
            _itemMask.rectTransform.sizeDelta=_itemIcon.rectTransform.sizeDelta;
            _itemIcon.color = new Color(1f, 1f, 1f, 0f);

            _itemName.text = r.Name ?? "";
            _itemName.color = Alpha(TextMain, 0f);
            _itemValue.text = FormatNumber(r.Value) + "  " + Loc.T("chest.reveal.credits");
            _itemValue.color = Alpha(_itemBright, 0f);
            _itemGot.color = Alpha(_itemBright, 0f);
            _itemCount.text = Loc.T("chest.reveal.item", index + 1, _rewards.Count);
            _itemChip.color = new Color(ChipDark.r, ChipDark.g, ChipDark.b, 0f);

            bool last = index >= _rewards.Count - 1;
            _btnNext.Label.text = last ? Loc.T("chest.reveal.finish") : Loc.T("chest.reveal.next");
            _btnNext.HoverT = 0f; _btnNext.PressT = 0f;
            _btnAll.HoverT = 0f; _btnAll.PressT = 0f;
            SetButtonActive(_btnNext, true);
            SetButtonActive(_btnAll, !last);
            SetButtonActive(_btnDone, false);

            if (_itemClip != null) { try { UnityEngine.Object.Destroy(_itemClip); } catch { } }
            try { _itemClip = ShowcaseSynth.Reveal(tier); } catch { _itemClip = null; }
            PlayClip(_itemClip, 0.43f);
        }

        private void _tintForItemGlow()
        {
            // 让舞台圆环/光晕跟随当前物品的品级色（面板主题色仍保留在边角装饰上）
            _itemGlow.color = Alpha(_itemTint, 0.2f);
            _itemRingA.color = Alpha(_itemBright, 0.26f);
            _itemRingB.color = Alpha(_itemTint, 0.32f);
            _itemDisc.color = new Color(1f, 1f, 1f, 0.05f);
        }

        private void AdvanceItem()
        {
            if (_index + 1 >= _rewards.Count) EnterSummary();
            else EnterItem(_index + 1);
        }

        private void EnterSummary()
        {
            _phase = Phase.Summary;
            _phaseStart = Time.unscaledTime;
            _phaseAt = _phaseStart;

            _openRoot.gameObject.SetActive(false);
            _itemRoot.gameObject.SetActive(false);
            _sumRoot.gameObject.SetActive(true);

            SetButtonActive(_btnNext, false);
            SetButtonActive(_btnAll, false);
            SetButtonActive(_btnDone, true);
            _btnDone.HoverT = 0f; _btnDone.PressT = 0f;

            for (int i = 0; i < _cards.Count; i++)
            {
                _cards[i].Group.alpha = 0f;
                _cards[i].Root.localScale = Vector3.one;
            }
            _sumTotal.text = FormatNumber(0L) + "  " + Loc.T("chest.reveal.credits");
            // Opening Foley plays only at the lid opening, not again on the summary.
        }

        private void BeginClose()
        {
            if (_closing) return;
            _closing = true;
            _closeT = 0f;
        }

        private static void HideVanillaTooltip()
        {
            try { if (OverlayHandler.current != null) OverlayHandler.current.HideTooltip(); } catch { }
        }

        // ================================================================ 帧更新

        private void Update()
        {
            float dt = Time.unscaledDeltaTime;
            if (_group == null) return;
            HideVanillaTooltip(); // 开箱演出期间全程压制原版 tooltip，避免背后物品详情浮窗透出

            if (_closing)
            {
                _closeT += dt;
                _group.alpha = Mathf.Clamp01(1f - _closeT / 0.18f);
                if (_closeT >= 0.18f) Destroy(gameObject);
                return;
            }

            float raw = Time.unscaledTime - _phaseStart;
            float fade = EaseOutCubic01(Mathf.Clamp01(raw / 0.28f));
            _group.alpha = fade;

            float inPop = 0.965f + 0.035f * BackOut(Mathf.Clamp01(raw / 0.38f));
            _panel.localScale = Vector3.one * inPop;
            _panel.anchoredPosition = new Vector2(0f, -10f * (1f - fade));

            UpdateBackdrop(raw);
            if (_tidalFilaments != null) _tidalFilaments.Tick(Time.unscaledTime - _tidalStart);

            float age = Time.unscaledTime - _phaseAt;
            if (_phase == Phase.Opening) UpdateOpening(raw, dt);
            else if (_phase == Phase.Item) UpdateItem(age, dt);
            else UpdateSummary(age, dt);

            float phaseAge = Time.unscaledTime - _phaseStart;
            bool inputOk = _phase != Phase.Opening && raw > 0.22f &&
                           phaseAge > (_phase == Phase.Summary ? 0.35f : 0.12f);
            UpdateButtons(dt, raw, inputOk);
            UpdateInput(inputOk);
        }

        private void UpdateBackdrop(float age)
        {
            float breathe = 0.5f + 0.5f * Mathf.Sin(age * 0.9f);
            _bgGlow.color = Alpha(_tint, 0.15f + 0.07f * breathe);

            // ---- 面板华丽装饰呼吸 / 四角宝石脉冲 / 沿边框游走的流光 ----
            for (int i = 0; i < _cornerGems.Count; i++)
            {
                float ph = age * 2.3f + i * 1.57f;
                float pulse = 0.5f + 0.5f * Mathf.Sin(ph);
                if (_cornerGlows[i] != null) _cornerGlows[i].color = Alpha(_bright, 0.16f + 0.34f * pulse);
                if (_cornerGems[i] != null)
                {
                    float gs = 1f + 0.22f * pulse;
                    _cornerGems[i].rectTransform.localScale = new Vector3(gs, gs, 1f);
                }
            }
            if (_crestGlow != null)
            {
                float cp = 0.5f + 0.5f * Mathf.Sin(age * 2.0f + 0.6f);
                _crestGlow.color = Alpha(_bright, 0.16f + 0.22f * cp);
                // 缩小脉冲幅度并只在 ±6° 内轻摆，保证整枚纹章始终留在上边框内侧
                float cs = 1f + 0.12f * cp;
                _crestGem.rectTransform.localScale = new Vector3(cs, cs, 1f);
                _crestGem.rectTransform.localRotation = Quaternion.Euler(0f, 0f, 6f * Mathf.Sin(age * 1.1f));
            }
            if (_glintTop != null)
            {
                Color gc = Color.Lerp(_bright, Color.white, 0.28f);
                float gt = Time.unscaledTime;
                float per = Mathf.Repeat(gt * 0.17f + 0.08f, 1f);
                float tx = Mathf.Lerp(-PanelW * 0.5f + 96f, PanelW * 0.5f - 96f, per);
                _glintTop.rectTransform.anchoredPosition = new Vector2(tx, PanelH * 0.5f);
                _glintTop.color = Alpha(gc, Mathf.Sin(per * Mathf.PI) * 0.9f);

                float perB = Mathf.Repeat(gt * 0.17f + 0.58f, 1f);
                float bx = Mathf.Lerp(PanelW * 0.5f - 96f, -PanelW * 0.5f + 96f, perB);
                _glintBottom.rectTransform.anchoredPosition = new Vector2(bx, -PanelH * 0.5f);
                _glintBottom.color = Alpha(gc, Mathf.Sin(perB * Mathf.PI) * 0.72f);

                float perL = Mathf.Repeat(gt * 0.13f + 0.30f, 1f);
                float ly = Mathf.Lerp(-PanelH * 0.5f + 70f, PanelH * 0.5f - 70f, perL);
                _glintLeft.rectTransform.anchoredPosition = new Vector2(-PanelW * 0.5f, ly);
                _glintLeft.color = Alpha(gc, Mathf.Sin(perL * Mathf.PI) * 0.70f);

                float perR = Mathf.Repeat(gt * 0.13f + 0.80f, 1f);
                float ry = Mathf.Lerp(PanelH * 0.5f - 70f, -PanelH * 0.5f + 70f, perR);
                _glintRight.rectTransform.anchoredPosition = new Vector2(PanelW * 0.5f, ry);
                _glintRight.color = Alpha(gc, Mathf.Sin(perR * Mathf.PI) * 0.70f);
            }

            for (int i = 0; i < _bokeh.Count; i++)
            {
                Mote m = _bokeh[i];
                float y = Mathf.Repeat(m.Y + 500f + age * m.Speed, 1000f) - 500f;
                float x = m.X + Mathf.Sin(age * m.Sway + m.Phase) * 28f;
                m.Rect.anchoredPosition = new Vector2(x, y);
                float a = m.BaseAlpha * (0.7f + 0.3f * Mathf.Sin(age * 0.6f + m.Phase));
                m.Image.color = Alpha(m.Tint, a);
            }
            for (int i = 0; i < _dust.Count; i++)
            {
                Mote m = _dust[i];
                float y = Mathf.Repeat(m.Y + 480f + age * m.Speed, 960f) - 480f;
                float x = m.X + Mathf.Sin(age * m.Sway + m.Phase) * 22f;
                m.Rect.anchoredPosition = new Vector2(x, y);
                float tw = 0.5f + 0.5f * Mathf.Sin(age * m.Twinkle + m.Phase);
                m.Image.color = Alpha(m.Tint, m.BaseAlpha * (0.35f + 0.65f * tw));
            }
        }

        private void UpdateOpening(float t, float dt)
        {
            float enter = EaseOutCubic01(Mathf.Clamp01(t / 0.35f));
            bool open = t >= OpenMoment;
            float u = open ? t - OpenMoment : 0f;

            _aura.color = Alpha(_tint, (0.14f + 0.05f * Mathf.Sin(t * 2.4f)) * enter);
            _ringA.rectTransform.localRotation = Quaternion.Euler(0f, 0f, t * 26f);
            _ringB.rectTransform.localRotation = Quaternion.Euler(0f, 0f, -t * 18f);
            _ringA.color = Alpha(_bright, 0.94f * enter);
            _ringB.color = Alpha(_tint, 0.65f * enter);
            _floorGlow.color = Alpha(_tint, (0.16f + 0.06f * Mathf.Sin(t * 3f)) * enter);

            // 星盘法阵 + 地面透视法阵环：开箱前蓄能加速，开盖后爆发并持续流转
            if (!open)
            {
                float rampPre = Mathf.Clamp01(t / OpenMoment);
                _sigilOuter.rectTransform.localRotation = Quaternion.Euler(0f, 0f, t * 16f);
                _sigilOuter.rectTransform.localScale = Vector3.one * (0.94f + 0.07f * rampPre);
                _sigilOuter.color = Alpha(_bright, (0.06f + 0.28f * rampPre * rampPre) * enter);
                _sigilInner.rectTransform.localRotation = Quaternion.Euler(0f, 0f, -t * 26f);
                _sigilInner.rectTransform.localScale = Vector3.one * (0.92f + 0.08f * rampPre);
                _sigilInner.color = Alpha(_tint, (0.10f + 0.34f * rampPre) * enter);
                _floorRing.rectTransform.localScale = Vector3.one;
                _floorRing.color = Alpha(_bright, (0.12f + 0.26f * rampPre) * enter);
            }
            else
            {
                float fast = EaseOutCubic01(Mathf.Clamp01(u / 0.55f));
                _sigilOuter.rectTransform.localRotation = Quaternion.Euler(0f, 0f, OpenMoment * 16f + u * 30f);
                _sigilOuter.rectTransform.localScale = Vector3.one * (1.01f + 0.08f * fast + 0.012f * Mathf.Sin(u * 4.2f));
                _sigilOuter.color = Alpha(_bright, 0.32f + 0.09f * Mathf.Sin(u * 3.6f) + 0.30f * Mathf.Clamp01(1f - u / 0.35f));
                _sigilInner.rectTransform.localRotation = Quaternion.Euler(0f, 0f, -OpenMoment * 26f - u * 42f);
                _sigilInner.rectTransform.localScale = Vector3.one * (1.0f + 0.06f * fast);
                _sigilInner.color = Alpha(_tint, 0.38f + 0.08f * Mathf.Sin(u * 4.4f));
                float flPulse = 1.04f + 0.03f * Mathf.Sin(u * 5.5f);
                _floorRing.rectTransform.localScale = new Vector3(flPulse, flPulse, 1f);
                _floorRing.color = Alpha(_bright, 0.38f + 0.10f * Mathf.Sin(u * 5.5f));
            }

            float prog = Mathf.Clamp01(t / OpenSeconds);
            _progressFill.rectTransform.sizeDelta = new Vector2(452f * prog, 8f);
            int dots = 1 + ((int)(t * 2.4f)) % 3;
            _openingLabel.text = Loc.T("chest.reveal.opening") + new string('.', dots);
            _openingLabel.color = Alpha(TextMain, enter * 0.95f);

            if (!open)
            {
                float ramp = Mathf.Clamp01(t / OpenMoment);
                float amp = 1.2f + 7.5f * ramp * ramp;
                float sx = Mathf.Sin(t * 57f) * amp;
                float sy = Mathf.Cos(t * 43f) * amp * 0.6f;
                _chestRect.anchoredPosition = new Vector2(sx, ChestY + sy);
                _chestRect.localRotation = Quaternion.Euler(0f, 0f, Mathf.Sin(t * 49f) * 1.4f * ramp);
                float pulse = 1f + 0.028f * Mathf.Sin(t * 9f) * ramp;
                _chestRect.localScale = new Vector3(pulse, pulse, 1f);
                _chestImg.color = new Color(1f, 1f, 1f, enter);
                _chestGlow.color = Alpha(_tint, (0.10f + 0.26f * ramp) * (0.8f + 0.2f * Mathf.Sin(t * 8f)) * enter);
                _pillar.color = Alpha(_bright, 0f);
                _pillarL.color = Alpha(_bright, 0f);
                _pillarR.color = Alpha(_bright, 0f);
                _burstRing2.color = Alpha(_bright, 0f);
                _burstRing3.color = Alpha(_tint, 0f);
                for (int k = 0; k < _openRays.Count; k++) _openRays[k].color = Alpha(_bright, 0f);
                _whiteFlash.color = new Color(1f, 0.98f, 0.9f, 0f);
            }
            else
            {
                if (!_openMomentPlayed)
                {
                    _openMomentPlayed = true;
                    OnOpenMoment();
                }
                float popK = Mathf.Clamp01(u / 0.42f);
                float pop = 0.86f + 0.14f * BackOut(popK);
                float hop = Mathf.Sin(Mathf.Clamp01(u / 0.32f) * Mathf.PI) * 9f;
                _chestRect.anchoredPosition = new Vector2(0f, ChestY + hop);
                _chestRect.localScale = new Vector3(pop, pop, 1f);
                _chestRect.localRotation = Quaternion.identity;
                _chestImg.color = new Color(1f, 1f, 1f, 1f);

                float glow = 0.46f - 0.12f * Mathf.Clamp01(u / 1.1f);
                _chestGlow.color = Alpha(_tint, glow * (0.82f + 0.18f * Mathf.Sin(u * 6f)));

                // 多重冲击环：主亮环 + 延迟出现的副环 + 外层主题色大环
                float bu = Mathf.Clamp01(u / 0.58f);
                _burstRing.rectTransform.localScale = Vector3.one * (0.55f + 1.0f * EaseOutCubic01(bu));
                _burstRing.color = Alpha(_bright, (1f - bu) * 0.85f);
                float bu2 = Mathf.Clamp01((u - 0.10f) / 0.62f);
                _burstRing2.rectTransform.localScale = Vector3.one * (0.50f + 1.15f * EaseOutCubic01(bu2));
                _burstRing2.color = Alpha(_bright, (1f - bu2) * 0.62f);
                float bu3 = Mathf.Clamp01((u - 0.24f) / 0.72f);
                _burstRing3.rectTransform.localScale = Vector3.one * (0.45f + 1.45f * EaseOutCubic01(bu3));
                _burstRing3.color = Alpha(_tint, (1f - bu3) * 0.48f);

                _whiteFlash.color = new Color(1f, 0.98f, 0.9f, Mathf.Max(0f, 0.62f * (1f - Mathf.Clamp01(u / 0.35f))));

                // 中央主光柱 + 左右扇形副光柱
                float pu = EaseOutCubic01(Mathf.Clamp01(u / 0.30f));
                float fadeOut = 1f - 0.5f * Mathf.Clamp01((u - 0.3f) / 0.8f);
                _pillar.color = Alpha(_bright, 0.34f * pu * fadeOut);
                float sideFade = 1f - Mathf.Clamp01((u - 0.25f) / 0.85f);
                _pillarL.color = Alpha(_bright, 0.24f * pu * sideFade);
                _pillarR.color = Alpha(_bright, 0.24f * pu * sideFade);
                float swing = 2.4f * Mathf.Sin(u * 3.1f);
                _pillarL.rectTransform.localRotation = Quaternion.Euler(0f, 0f, 11f + swing);
                _pillarR.rectTransform.localRotation = Quaternion.Euler(0f, 0f, -11f - swing);

                // 12 道放射光翼：自宝箱口向外旋转展开，带逐道微闪
                float rayEnv = EaseOutCubic01(Mathf.Clamp01(u / 0.32f)) * (1f - 0.5f * Mathf.Clamp01((u - 0.30f) / 0.85f));
                for (int k = 0; k < _openRays.Count; k++)
                {
                    Image ray = _openRays[k];
                    ray.rectTransform.localRotation = Quaternion.Euler(0f, 0f, k * 30f + u * 20f);
                    float shimmer = 0.72f + 0.28f * Mathf.Sin(u * 4.6f + k * 0.95f);
                    ray.color = Alpha(k % 3 == 0 ? Color.Lerp(_bright, Color.white, 0.35f) : _bright, 0.22f * rayEnv * shimmer);
                }
            }

            // 星火粒子：前 26 颗开箱瞬间炸开，后 16 颗在开盖后循环从箱中升腾
            for (int i = 0; i < _sparks.Count; i++)
            {
                Image sp = _sparks[i];
                float seed = _sparkSeed[i];
                if (!open)
                {
                    float life = Mathf.Repeat(t * 0.55f + seed * 3f, 1f);
                    float dir = (i % 2 == 0) ? 1f : -1f;
                    float ang = seed * 6.283f + dir * t * (1.1f + seed * 0.9f);
                    float r = Mathf.Lerp(360f, 70f, life);
                    float x = Mathf.Cos(ang) * r;
                    float y = ChestY + Mathf.Sin(ang) * r * 0.72f;
                    sp.rectTransform.anchoredPosition = new Vector2(x, y);
                    float a = Mathf.Sin(life * Mathf.PI) * 0.85f * enter;
                    sp.color = Alpha((i % 2 == 0) ? _bright : _tint, a);
                    float s = 0.55f + 0.55f * (1f - life);
                    sp.rectTransform.localScale = new Vector3(s, s, 1f);
                }
                else if (i < 26)
                {
                    float life = Mathf.Clamp01(u / 0.95f);
                    if (life >= 1f)
                    {
                        sp.color = Alpha(_bright, 0f);
                    }
                    else
                    {
                        float ang = seed * 6.283f * 3f + 0.4f;
                        float dist = 36f + EaseOutCubic01(life) * (250f + 260f * seed);
                        float x = Mathf.Cos(ang) * dist;
                        float y = ChestY + 18f + Mathf.Sin(ang) * dist * 0.72f - 110f * life * life;
                        sp.rectTransform.anchoredPosition = new Vector2(x, y);
                        sp.color = Alpha((i % 2 == 0) ? _bright : _tint, (1f - life) * 0.95f);
                        float s = 1.15f - 0.7f * life;
                        sp.rectTransform.localScale = new Vector3(s, s, 1f);
                    }
                }
                else
                {
                    int ri = i - 26;
                    float delay = ri * 0.06f;
                    float ru = u - delay;
                    if (ru <= 0f)
                    {
                        sp.color = Alpha(_bright, 0f);
                    }
                    else
                    {
                        float life = Mathf.Repeat(ru / 1.25f, 1f);
                        float rise = EaseOutCubic01(life);
                        float bx = (seed - 0.5f) * 170f + Mathf.Sin(ru * 1.9f + seed * 12f) * 30f;
                        float by = ChestY + 18f + rise * 270f;
                        sp.rectTransform.anchoredPosition = new Vector2(bx, by);
                        sp.rectTransform.localRotation = Quaternion.Euler(0f, 0f, seed * 40f + Mathf.Sin(ru * 2.4f + seed * 9f) * 18f); // 小角度轻摆，菱形碎钻不变方块
                        float fadeIn = Mathf.Clamp01(ru / 0.22f);
                        float tw = 0.62f + 0.38f * Mathf.Sin(ru * 5.2f + seed * 9f);
                        float a = Mathf.Sin(life * Mathf.PI) * 0.95f * fadeIn * tw;
                        Color rc = ri % 3 == 0 ? Color.Lerp(_bright, Color.white, 0.35f) : _bright;
                        sp.color = Alpha(rc, Mathf.Max(0f, a));
                        float s = 0.55f + 0.45f * Mathf.Sin(life * Mathf.PI);
                        sp.rectTransform.localScale = new Vector3(s, s, 1f);
                    }
                }
            }

            if (t >= OpenSeconds)
            {
                if (_rewards.Count == 0) EnterSummary();
                else EnterItem(0);
            }
        }

        private void UpdateItem(float age, float dt)
        {
            float enter = EaseOutCubic01(Mathf.Clamp01(age / 0.26f));

            _itemRingA.rectTransform.localRotation = Quaternion.Euler(0f, 0f, age * 22f);
            _itemRingB.rectTransform.localRotation = Quaternion.Euler(0f, 0f, -age * 14f);
            _itemRingC.rectTransform.localRotation = Quaternion.Euler(0f, 0f, -age * 29f + 91f);

            // 背后的大星盘法阵缓慢旋转
            _itemSigil.rectTransform.localRotation = Quaternion.Euler(0f, 0f, age * 9f);
            float sigPulse = 1f + 0.02f * Mathf.Sin(age * 1.6f);
            _itemSigil.rectTransform.localScale = new Vector3(sigPulse, sigPulse, 1f);
            _itemSigil.color = Alpha(_itemBright, (.07f + .025f * Mathf.Sin(age * 1.7f)) * enter);
            _itemBeam.color = Alpha(_itemBright, (0.11f + 0.05f * Mathf.Sin(age * 2.1f)) * enter);
            float flp = 1f + 0.04f * Mathf.Sin(age * 2.2f);
            _itemFloorRing.rectTransform.localScale = new Vector3(flp, flp, 1f);
            _itemFloorRing.color = Alpha(_itemTint, (0.28f + 0.10f * Mathf.Sin(age * 2.4f)) * enter);

            float flashK = Mathf.Clamp01(age / 0.45f);
            float breathe = 0.5f + 0.5f * Mathf.Sin(age * 3f);
            _itemGlow.color = Alpha(_itemTint, (0.16f + 0.07f * breathe) + 0.35f * (1f - flashK));
            _itemRingA.color = Alpha(_itemBright, 0.94f * enter);
            _itemRingB.color = Alpha(_itemTint, 0.32f * enter);
            _itemRingC.color = Alpha(_itemTint, 0.65f * enter);

            for (int k = 0; k < _itemRays.Count; k++)
            {
                Image ray = _itemRays[k];
                ray.rectTransform.localRotation = Quaternion.Euler(0f, 0f, k * 30f + age * 9f);
                ray.color = Alpha(_itemBright, 0.18f * (0.65f + 0.35f * Mathf.Sin(age * 1.7f + k * 0.8f)) * enter);
            }

            // 斜向扫过宝物的金色高光带（仅在入场时，按物品透明轮廓裁切）
            float swAge = age - 0.22f;
            if (swAge > 0f)
            {
                float swp = Mathf.Clamp01(swAge / .66f);
                float swx = Mathf.Lerp(-235f, 235f, swp);
                _itemSweep.rectTransform.anchoredPosition = new Vector2(swx, 0f);
                float swA = Mathf.Sin(swp * Mathf.PI) * 0.29f * enter;
                _itemSweep.color = new Color(1f, 0.98f, 0.9f, swA);
            }
            else
            {
                _itemSweep.color = new Color(1f, 0.98f, 0.9f, 0f);
            }

            float k2 = Mathf.Clamp01(age / 0.30f);
            float pop = 0.72f + 0.28f * BackOut(k2);
            _itemIcon.rectTransform.localScale = new Vector3(pop, pop, 1f);
            _itemIcon.rectTransform.anchoredPosition = new Vector2(0f, 26f + (1f - EaseOutCubic01(k2)) * 26f);
            _itemMask.rectTransform.localScale=_itemIcon.rectTransform.localScale;
            _itemMask.rectTransform.anchoredPosition=_itemIcon.rectTransform.anchoredPosition;
            _itemIcon.color = new Color(1f, 1f, 1f, Mathf.Clamp01(k2 * 1.4f));

            _itemFlash.color = new Color(1f, 1f, 1f, 0.5f * (1f - Mathf.Clamp01(age / 0.35f)));
            float fk = 1f - Mathf.Clamp01((age - 0.05f) / 0.4f);
            _itemFlash.rectTransform.localScale = Vector3.one * (0.7f + 0.6f * (1f - fk));

            float na = EaseOutCubic01(Mathf.Clamp01((age - 0.10f) / 0.30f));
            _itemName.color = Alpha(TextMain, na);
            _itemName.rectTransform.anchoredPosition = new Vector2(0f, -152f - 12f * (1f - na));
            _itemChip.color = new Color(ChipDark.r, ChipDark.g, ChipDark.b, ChipDark.a * na);
            _itemValue.color = Alpha(_itemBright, na);
            _itemGot.color = Alpha(_itemBright, na * 0.9f);

            for (int i = 0; i < _itemStars.Count; i++)
            {
                Image st = _itemStars[i];
                float ang = i * (6.283f / _itemStars.Count) + age * (0.55f + 0.08f * (i % 3));
                float r = 205f + 22f * Mathf.Sin(age * 1.8f + i * 1.3f);
                float x = Mathf.Cos(ang) * r;
                float y = 26f + Mathf.Sin(ang) * r * 0.62f;
                st.rectTransform.anchoredPosition = new Vector2(x, y);
                float tw = Mathf.Abs(Mathf.Sin(age * 2.6f + i * 1.1f));
                st.color = Alpha((i % 2 == 0) ? Color.white : _itemBright, (0.25f + 0.6f * tw) * enter);
                float s = 0.6f + 0.6f * tw;
                st.rectTransform.localScale = new Vector3(s, s, 1f);
            }

            // 像「开箱时刻」一样每件自动停留约 1.6s；点击 / 空格可提前切到下一件。
            // Reward remains until the player selects Next / Show all.
        }

        private void UpdateSummary(float age, float dt)
        {
            float enter = EaseOutCubic01(Mathf.Clamp01(age / 0.28f));
            _sumTitle.color = Alpha(_bright, enter);
            _sumTitle.rectTransform.anchoredPosition = new Vector2(0f, 270f + 10f * (1f - enter));

            // 汇总界面：背后大星盘缓转、顶部纹章辉光呼吸
            float sumRot = age * 7f;
            _sumSigil.rectTransform.localRotation = Quaternion.Euler(0f, 0f, sumRot);
            float sumPulse = 1f + 0.025f * Mathf.Sin(age * 1.5f);
            _sumSigil.rectTransform.localScale = new Vector3(sumPulse, sumPulse, 1f);
            _sumSigil.color = Alpha(_tint, (0.075f + 0.03f * Mathf.Sin(age * 1.3f)) * enter);
            _sumCrestGlow.color = Alpha(_bright, (0.16f + 0.10f * Mathf.Sin(age * 2.4f)) * enter);

            for (int i = 0; i < _cards.Count; i++)
            {
                SumCard c = _cards[i];
                float k = Mathf.Clamp01((age - 0.08f - i * Mathf.Min(.055f,.55f/_cards.Count)) / 0.26f);
                float s = 0.70f + 0.30f * BackOut(k);
                c.Root.localScale = new Vector3(s, s, 1f);
                c.Group.alpha = Mathf.Clamp01(k * 1.25f);
            }

            float ct = EaseOutCubic01(Mathf.Clamp01((age - 0.22f) / 0.85f));
            long shown = (long)Math.Round(_total * (double)ct);
            _sumTotal.text = FormatNumber(shown) + "  " + Loc.T("chest.reveal.credits");
            _sumTotalLabel.color = Alpha(TextMuted, enter);
            _sumTotal.color = Alpha(_bright, enter);
        }

        // ================================================================ 输入 / 按钮

        private void UpdateButtons(float dt, float age, bool inputOk)
        {
            Vector2 mp = Input.mousePosition;
            _btnNextHover = inputOk && IsActive(_btnNext) && RectContains(_btnNext.Root, mp);
            _btnNextPress = _btnNextHover && Input.GetMouseButton(0);
            _btnAllHover = inputOk && IsActive(_btnAll) && RectContains(_btnAll.Root, mp);
            _btnAllPress = _btnAllHover && Input.GetMouseButton(0);
            _btnDoneHover = inputOk && IsActive(_btnDone) && RectContains(_btnDone.Root, mp);
            _btnDonePress = _btnDoneHover && Input.GetMouseButton(0);

            if (IsActive(_btnNext)) StyleButton(_btnNext, _btnNextHover, _btnNextPress, dt, age);
            if (IsActive(_btnAll)) StyleButton(_btnAll, _btnAllHover, _btnAllPress, dt, age);
            if (IsActive(_btnDone)) StyleButton(_btnDone, _btnDoneHover, _btnDonePress, dt, age);
        }

        private static bool IsActive(UIButton b)
        {
            return b != null && b.Root != null && b.Root.gameObject.activeSelf;
        }

        private void StyleButton(UIButton b, bool hover, bool press, float dt, float age)
        {
            b.HoverT = Mathf.MoveTowards(b.HoverT, hover ? 1f : 0f, dt * 9f);
            b.PressT = Mathf.MoveTowards(b.PressT, press ? 1f : 0f, dt * 18f);
            float s = 1f + 0.04f * b.HoverT - 0.055f * b.PressT;
            b.Root.localScale = new Vector3(s, s, 1f);

            if (b.Primary)
            {
                float breathe = 0.5f + 0.5f * Mathf.Sin(age * 3.1f);
                b.Glow.color = Alpha(_bright, 0.14f + 0.10f * breathe + 0.20f * b.HoverT);
                b.Fill.color = Color.Lerp(_tint, Color.Lerp(_tint, Color.white, 0.30f), b.HoverT);
                b.Border.color = Alpha(_bright, 0.80f + 0.20f * b.HoverT);
                b.Label.color = BtnInk;
            }
            else
            {
                b.Glow.color = Alpha(_bright, 0.06f + 0.10f * b.HoverT);
                b.Fill.color = new Color(ChipDark.r + 0.05f * b.HoverT, ChipDark.g + 0.06f * b.HoverT,
                    ChipDark.b + 0.07f * b.HoverT, 0.86f);
                b.Border.color = Alpha(_bright, 0.40f + 0.45f * b.HoverT);
                b.Label.color = Color.Lerp(TextMain, _bright, b.HoverT);
            }
        }

        private void UpdateInput(bool inputOk)
        {
            if (!inputOk) return;

            bool advanceKey = Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.Space) ||
                              Input.GetKeyDown(KeyCode.KeypadEnter);

            if (_phase == Phase.Item)
            {
                if (Input.GetMouseButtonDown(0))
                {
                    if (_btnAllHover && IsActive(_btnAll)) { EnterSummary(); return; }
                    if (_btnNextHover && IsActive(_btnNext)) { AdvanceItem(); return; }
                    return;
                }
                if (advanceKey) { AdvanceItem(); return; }
            }
            else if (_phase == Phase.Summary)
            {
                // 汇总界面不会自动消失，也不响应 Esc / 空格；只有玩家亲自点击「确定」才关闭。
                if (Input.GetMouseButtonDown(0) && _btnDoneHover && IsActive(_btnDone)) { BeginClose(); return; }
            }
        }

        // ================================================================ 工具

        private void PlayClip(AudioClip clip, float vol)
        {
            if (_source == null || clip == null) return;
            try { _source.PlayOneShot(clip, vol); } catch { }
        }

        private void OnDestroy()
        {
            if (_openChime != null) { try { UnityEngine.Object.Destroy(_openChime); } catch { } }
            if (_openClip != null) { try { UnityEngine.Object.Destroy(_openClip); } catch { } }
            if (_itemClip != null) { try { UnityEngine.Object.Destroy(_itemClip); } catch { } }

        }

        private static bool RectContains(RectTransform rt, Vector2 screenPoint)
        {
            if (rt == null || !rt.gameObject.activeInHierarchy) return false;
            try { return RectTransformUtility.RectangleContainsScreenPoint(rt, screenPoint); }
            catch { return false; }
        }

        private static void FitIcon(Image img, Sprite sp, float maxW, float maxH)
        {
            float w = maxW, h = maxH;
            if (sp != null && sp.rect.height > 0f)
            {
                float a = sp.rect.width / sp.rect.height;
                w = maxW; h = maxW / a;
                if (h > maxH) { h = maxH; w = maxH * a; }
            }
            if (img != null) img.rectTransform.sizeDelta = new Vector2(w, h);
        }

        private static string FormatNumber(long v)
        {
            return v.ToString("N0", System.Globalization.CultureInfo.InvariantCulture);
        }

        private static float EaseOutCubic01(float v)
        {
            v = Mathf.Clamp01(v);
            return 1f - Mathf.Pow(1f - v, 3f);
        }

        private static float BackOut(float t)
        {
            if (t <= 0f) return 0f;
            if (t >= 1f) return 1f;
            const float c1 = 1.70158f;
            const float c3 = c1 + 1f;
            float u = t - 1f;
            return 1f + c3 * u * u * u + c1 * u * u;
        }

        private static Color Alpha(Color color, float alpha)
        {
            return new Color(color.r, color.g, color.b, Mathf.Clamp01(alpha));
        }

        private static void AddShadow(Text t, Color color, Vector2 dist)
        {
            if (t == null) return;
            Shadow s = t.gameObject.AddComponent<Shadow>();
            s.effectColor = color;
            s.effectDistance = dist;
        }

        private static RectTransform CNode(Transform parent, string name, float x, float y, float w, float h)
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

        private static Image CImage(Transform parent, string name, float x, float y, float w, float h, Color color)
        {
            RectTransform rt = CNode(parent, name, x, y, w, h);
            Image img = rt.gameObject.AddComponent<Image>();
            img.color = color;
            img.raycastTarget = false;
            return img;
        }

        private Image FullImage(string name, Color color)
        {
            GameObject go = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            go.transform.SetParent(transform, false);
            RectTransform rt = go.GetComponent<RectTransform>();
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;
            Image img = go.GetComponent<Image>();
            img.color = color;
            img.raycastTarget = false;
            return img;
        }

        private Text CText(Transform parent, string name, string content, float x, float y, float w, float h,
            int size, Color color, TextAnchor anchor)
        {
            RectTransform rt = CNode(parent, name, x, y, w, h);
            Text t = rt.gameObject.AddComponent<Text>();
            t.text = content ?? "";
            t.font = GetFont();
            t.fontSize = size;
            t.color = color;
            t.alignment = anchor;
            t.supportRichText = false;
            t.raycastTarget = false;
            t.horizontalOverflow = HorizontalWrapMode.Overflow;
            t.verticalOverflow = VerticalWrapMode.Overflow;
            return t;
        }

        private static void EnsureEventSystem()
        {
            if (UnityEngine.Object.FindObjectOfType<EventSystem>() != null) return;
            GameObject es = new GameObject("EventSystem");
            es.AddComponent<EventSystem>();
            es.AddComponent<StandaloneInputModule>();
        }

        // v3.5：字体按当前游戏语言由 Loc.UiFont() 统一挑选（中文/日文/西文/俄文各自取游戏内置字体，切换语言自动重选）。
        private static Font GetFont()
        {
            return Loc.UiFont();
        }
    }

    // The existing tide-veil artwork is warped by a small fixed grid; no new image
    // or per-frame object allocation, and all four edges stay inside the original panel.
    internal sealed class ChestTidalFilaments : MaskableGraphic
    {
        private const int Columns = 32, Rows = 10;
        private Sprite _sprite;
        private float _age, _nextUpdate;
        public override Texture mainTexture => _sprite != null ? _sprite.texture : s_WhiteTexture;

        internal void Configure(Sprite sprite, Color tint)
        {
            _sprite = sprite;
            color = tint;
            raycastTarget = false;
            SetAllDirty();
        }

        internal void Tick(float age)
        {
            if (age < _nextUpdate) return;
            _age = age;
            _nextUpdate = age + 1f / 30f;
            SetVerticesDirty();
        }

        internal static Vector2 Offset(float u, float v, float age)
        {
            float edge = Mathf.Sin(Mathf.PI * u) * Mathf.Sin(Mathf.PI * v);
            float phase = age * 0.75f;
            float dx = 11f * edge * Mathf.Sin(v * 6.283185f + phase * 0.72f);
            float dy = edge * (12f * Mathf.Sin(u * 7.1f - phase) +
                              4f * Mathf.Sin(u * 13.4f + v * 3f + phase * 0.55f));
            return new Vector2(dx, dy);
        }

        protected override void OnPopulateMesh(VertexHelper vh)
        {
            vh.Clear();
            if (_sprite == null) return;
            Rect r = GetPixelAdjustedRect();
            Vector4 uv = UnityEngine.Sprites.DataUtility.GetOuterUV(_sprite);
            Color32 tint = new Color(color.r, color.g, color.b,
                color.a * (0.92f + 0.08f * Mathf.Sin(_age * 0.55f)));
            for (int y = 0; y <= Rows; y++)
            for (int x = 0; x <= Columns; x++)
            {
                float u = x / (float)Columns, v = y / (float)Rows;
                Vector2 o = Offset(u, v, _age);
                Vector3 pos = new Vector3(Mathf.Clamp(Mathf.Lerp(r.xMin, r.xMax, u) + o.x, r.xMin, r.xMax),
                    Mathf.Clamp(Mathf.Lerp(r.yMin, r.yMax, v) + o.y, r.yMin, r.yMax), 0f);
                vh.AddVert(pos, tint, new Vector2(Mathf.Lerp(uv.x, uv.z, u), Mathf.Lerp(uv.y, uv.w, v)));
            }
            for (int y = 0; y < Rows; y++)
            for (int x = 0; x < Columns; x++)
            {
                int i = y * (Columns + 1) + x, j = i + Columns + 1;
                vh.AddTriangle(i, j, j + 1);
                vh.AddTriangle(j + 1, i + 1, i);
            }
        }
    }
}