using System;
using System.Collections.Generic;
using DredgeFishing.Tank;
using DredgeFishing.Tank.Core;
using UnityEngine;
using UnityEngine.UI;

namespace DredgeFishing
{
    /// <summary>
    /// 潮汐收藏室全屏界面（自建 Canvas，手动输入，和鱼获展示 / 图鉴书保持同一套交互习惯）：
    /// 房间背景 + 13 个固定展位（点击放入/收回）+ 中央动态鱼缸（flipbook 水草/水体 + 玩家鱼悠闲巡游）+ 鱼缸管理弹窗。
    /// 2D 设计坐标 2048×1152，左上角为 (0,0)。
    /// </summary>
    public sealed partial class TideRoomUI : MonoBehaviour
    {
        public const float DesignW = 2048f;
        public const float DesignH = 1152f;

        // v3.12 新展廊背景：严格正面平视的一点透视展厅（2048×1152，无柜门玻璃）
        // 鱼缸外壳与可游泳水域（设计坐标，按新背景逐像素测点）
        private const float TankX0 = 790f, TankY0 = 145f, TankW = 406f, TankH = 795f;
        private const float WaterX0 = 835f, WaterY0 = 272f, WaterX1 = 1155f, WaterY1 = 770f;

        public static bool IsOpen { get; private set; }
        private static TideRoomUI _instance;

        // 藏品固定展位（按新展廊背景的展柜搁板 / 壁龛 / 挂杆 / 背板 / 搁架 / 矮台 / 长案逐件落位）
        private sealed class SlotSpec
        {
            public string Kind;
            public float Cx, Cy, W, H;       // 贴图中心 / 尺寸（设计坐标）
            public float HitCx, HitCy, HitW, HitH;
            public Color Tint;
            public bool WallHung;            // 壁挂（铃/提灯/徽章）：投影用轮廓偏移影；其余用接触阴影
        }

        private static readonly SlotSpec[] Specs =
        {
            // 左侧开放式展示柜（无玻璃）：顶层 人鱼贝 + 深渊明珠，中层 烟斗，下层 潜水盔
            new SlotSpec { Kind = "shell",     Cx = 1306,  Cy = 472,  W = 83, H = 83, HitCx = 1306,  HitCy = 468,  HitW = 94, HitH = 86, Tint = Color.white },
            new SlotSpec { Kind = "pearl",     Cx = 378,  Cy = 713,  W = 82,  H = 82,  HitCx = 378,  HitCy = 711,  HitW = 85,  HitH = 92, Tint = Color.white },
            new SlotSpec { Kind = "pipe",      Cx = 388,  Cy = 550,  W = 134, H = 101, HitCx = 386,  HitCy = 540,  HitW = 134, HitH = 99, Tint = Color.white },
            new SlotSpec { Kind = "helmet",    Cx = 377,  Cy = 885,  W = 144, H = 96,  HitCx = 377,  HitCy = 885,  HitW = 142, HitH = 94, Tint = Color.white },
            // 左侧壁挂列：拱形壁龛吊钟 / 黄铜挂杆提灯 / 木背板徽章
            new SlotSpec { Kind = "bell",      Cx = 687,  Cy = 376,  W = 95,  H = 95,  HitCx = 686,  HitCy = 374,  HitW = 90, HitH = 93, Tint = Color.white, WallHung = true },
            new SlotSpec { Kind = "lantern",   Cx = 688,  Cy = 543,  W = 70,  H = 105,  HitCx = 688,  HitCy = 542,  HitW = 76,  HitH = 99, Tint = Color.white, WallHung = true },
            new SlotSpec { Kind = "emblem",    Cx = 1321,  Cy = 759,  W = 114, H = 57,  HitCx = 1318,  HitCy = 756,  HitW = 124, HitH = 58,  Tint = Color.white },
            // 右侧壁挂列：上层木搁板 罗盘 / 中层木搁板 黑匣子 / 落地矮铁台 双联供气瓶
            new SlotSpec { Kind = "compass",   Cx = 1307, Cy = 330,  W = 92,  H = 92,  HitCx = 1308, HitCy = 326,  HitW = 101, HitH = 94, Tint = Color.white },
            new SlotSpec { Kind = "recorder",  Cx = 1587, Cy = 691,  W = 88, H = 88, HitCx = 1587, HitCy = 689,  HitW = 86, HitH = 87, Tint = Color.white },
            new SlotSpec { Kind = "cylinders", Cx = 1734, Cy = 903,  W = 116, H = 116, HitCx = 1735, HitCy = 903,  HitW = 128, HitH = 122, Tint = Color.white, WallHung = true },
            // 右侧观景窗下展示长案：海妖螺号 / 深渊王冠 / 沉没十字架
            new SlotSpec { Kind = "conch",     Cx = 1921, Cy = 702,  W = 94, H = 62,  HitCx = 1923, HitCy = 700,  HitW = 103, HitH = 66, Tint = Color.white },
            new SlotSpec { Kind = "crown",     Cx = 1743, Cy = 692,  W = 94, H = 94, HitCx = 1743, HitCy = 688,  HitW = 96, HitH = 95, Tint = Color.white },
            new SlotSpec { Kind = "cross",     Cx = 689, Cy = 699,  W = 84,  H = 112, HitCx = 687, HitCy = 693,  HitW = 94, HitH = 116, Tint = Color.white, WallHung = true },
        };

        private sealed class SlotView
        {
            public SlotSpec Spec;
            public TreasureDef Def;
            public Image Img;
            public Image Shadow;
            public RectTransform Hit;
            // v3.14.0 自由摆放：当前中心 / 缩放 / 水平翻转（旧档无布局数据时取 Spec 默认值）
            public float Cx, Cy;
            public float Scale = 1f;
            public bool Flip;
        }

        private sealed class FishView
        {
            public TankFishEntry Entry;
            public FishGraphic Graphic;
            public Image Glow;
            public Color GlowColor = Color.white;
            public RectTransform Rt;
            public Swimmer Motion;
            public float BodyW, BodyH, Phase, Seed, Facing = 1f, Turn;
            public bool Eel;
            public float EatPause;   // v3.11.40 吃到鱼食后的短暂停顿（秒），让其它鱼有机会抢食
            // v3.11.42 喂食视觉成长：贴图/发光按 Grow 倍率缩放（BaseW/H 为 1.0 成长基准尺寸）
            public float BaseW, BaseH;
            public float Grow = 1f;        // 当前显示成长倍率，每帧平滑逼近 GrowTarget
            public float GrowTarget = 1f;  // 目标成长倍率（来自 Entry.growScale）
            public float GrowBounce;       // 吃到鱼食后「鼓一下」的短促弹性（1 → 0）
            // v3.11.49 领地鱼群：同种鱼成群、不同鱼种分领地
            public string SchoolKey;
            public int SchoolSlot;
            public int SchoolCount;
            public SchoolTerritory Territory;
            public bool Chasing;
            public bool Returning;  // v3.13.2：追食后离开领地，正在平滑游回（期间不做领地硬钳位）
        }

        // v3.11.40 鱼缸喂食生态：一粒沉落的鱼食
        private sealed class FoodBit
        {
            public RectTransform Rt;
            public Image Img;
            public float X, Y;          // 水体局部坐标（原点左下，与 Swimmer 一致）
            public float VX, FallSpeed, WobbleAmp, Phase, Size;
            public float BaseAlpha = 1f;
            public float RestT = -1f;   // <0 表示仍在下沉；>=0 表示已沉底并开始计时消失
            public float RestMax = 14f;
            public float RestY = 34f;
            public float Tilt;          // v3.11.42 薄片自身姿态角（下沉时轻摆、沉底后躺稳）
            public bool Gone;
        }

        private sealed class GrowFloat
        {
            public RectTransform Rt;
            public Text Txt;
            public float X, Y, Age, Life;
        }

        private sealed class HitButton
        {
            public RectTransform Rect;
            public Image Bg;
            public Sprite NormalSprite;
            public Sprite HoverSprite;
            public Text Label;
            public Color LabelNormal = Color.white;
            public Color LabelHover = new Color(1f, 0.94f, 0.76f, 1f);
            public Action Click;
            public bool Enabled = true;
            public bool Hover;
        }

        private struct BubbleState
        {
            public RectTransform Rt;
            public Image Img;
            public float X, Y, Speed, Phase, Wobble, Size, BaseAlpha, Freq;
        }

        private Canvas _canvas;
        private RectTransform _roomRoot;
        private RectTransform _tankDecorLayer;
        private RectTransform _tankWaterClip;
        private RectTransform _fishLayer;
        private RawImage _causticImage;
        private RawImage _surfaceImage;
        private Texture2D _causticTex;
        private Texture2D _surfaceTex;
        private float _waterW, _waterH;
        private readonly List<BubbleState> _bubbles = new List<BubbleState>();
        private readonly List<TankKelpGraphic> _kelps = new List<TankKelpGraphic>();
        private readonly List<FishView> _fishViews = new List<FishView>();
        private readonly Dictionary<string, SchoolTerritory> _territories = new Dictionary<string, SchoolTerritory>(StringComparer.Ordinal);
        private readonly List<double[]> _territoryZones = new List<double[]>();
        private readonly List<SlotView> _slots = new List<SlotView>();
        // 喂食生态
        private RectTransform _foodLayer;
        private readonly List<FoodBit> _food = new List<FoodBit>();
        private readonly List<GrowFloat> _growFloats = new List<GrowFloat>();
        private RectTransform _feedBtnRect;
        private Image _feedBtnBg;
        private Text _feedBtnLabel;
        private bool _feedBtnHover;
        private int _foodUid;

        // UI 贴图
        private Sprite _spPanel, _spPanelDark, _spBtn, _spBtnHover, _spBtnDisabled, _spTab, _spTabActive, _spRow, _spRowHover, _spSlotHl;
        private Sprite _spRoomBg, _spContactShadow, _spBubble;
        private Sprite _spTankFg;
        private Sprite _spFishFood; // v3.11.42：旧单张鱼食已废弃，保留字段以兼容旧引用（不再使用）
        private Sprite[] _spFishFoods; // v3.11.42：4 款手绘鱼食（卷曲虾红薄片 / 琥珀圆粒 / 金黄薄片 / 藻绿脆片）
        private Sprite _spSpiritFish, _spSpiritGlow, _spSpiritSpark;
        // 灵鱼 / 鱼缸灵光特效
        private RectTransform _spiritFishRt;
        private Image _spiritFishImg;
        private Text _spiritHint;
        private Image _tankAura;
        private readonly List<Image> _sparkles = new List<Image>();
        private string _lastSpiritState = "";

        // 顶部 UI
        private RectTransform _backRect;
        private Image _backBg;
        private Text _backLabel;
        private Text _statusText;

        // 悬停提示
        private RectTransform _slotHl;
        private RectTransform _tooltipRoot;
        private Text _tooltipTitle;
        private Text _tooltipDesc;

        // 鱼缸点击区
        private RectTransform _tankHit;

        // 提示条
        private CanvasGroup _toastGroup;
        private Text _toastText;
        private float _toastUntil;

        // 鱼缸管理弹窗
        private RectTransform _modalRoot;
        private RectTransform _modalPanel;
        private readonly List<HitButton> _modalButtons = new List<HitButton>();
        private List<GameItem> _ownedFish = new List<GameItem>();
        private bool _modalOpen;
        private int _fishTab;     // 0 = 放入鱼， 1 = 缸内鱼
        private int _fishPage;
        private const int RowsPerPage = 5;

        private bool _fishDirty = true;
        private bool _backHover;

        // ------------------------------------------------------------------ open / close

        public static bool Open()
        {
            if (IsOpen && _instance != null) return true;
            try
            {
                EnsureEventSystem();
                GameObject go = new GameObject("DredgeFishing Tide Room");
                Canvas canvas = go.AddComponent<Canvas>();
                canvas.renderMode = RenderMode.ScreenSpaceOverlay;
                canvas.sortingOrder = 27500; // 当铺入口 26000 之上、鱼获展示 32000 之下

                CanvasScaler scaler = go.AddComponent<CanvasScaler>();
                scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
                scaler.referenceResolution = new Vector2(DesignW, DesignH);
                // 保证整间房间完整可见：宽屏按高度适配（左右留黑边），窄屏按宽度适配（上下留黑边）
                float aspect = Screen.width / Mathf.Max(1f, (float)Screen.height);
                scaler.matchWidthOrHeight = aspect >= (DesignW / DesignH) ? 1f : 0f;

                go.AddComponent<GraphicRaycaster>();
                TideRoomUI ui = go.AddComponent<TideRoomUI>();
                ui._canvas = canvas;
                ui.Build();
                _instance = ui;
                IsOpen = true;
                return true;
            }
            catch (Exception e)
            {
                Debug.LogWarning("[DredgeFishing] tide room open failed: " + e.Message);
                return false;
            }
        }

        public static void CloseIfAny()
        {
            if (_instance != null)
            {
                try { Destroy(_instance.gameObject); } catch { }
            }
            _instance = null;
            IsOpen = false;
        }

        private void OnDestroy()
        {
            if (_instance == this) _instance = null;
            IsOpen = false;
            if (_causticTex != null) { try { Destroy(_causticTex); } catch { } _causticTex = null; }
            if (_surfaceTex != null) { try { Destroy(_surfaceTex); } catch { } _surfaceTex = null; }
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
            // 贴图
            _spRoomBg = DredgeFishingMod.LoadUiSprite("room_bg.png");
            _spChestOpen = DredgeFishingMod.LoadUiSprite("room_chest_open.png");
            _spPanel = DredgeFishingMod.LoadUiSprite("room_panel.png", new Vector4(22, 22, 22, 22));
            _spPanelDark = DredgeFishingMod.LoadUiSprite("room_panel_dark.png", new Vector4(20, 20, 20, 20));
            _spBtn = DredgeFishingMod.LoadUiSprite("room_button.png", new Vector4(14, 14, 14, 14));
            _spBtnHover = DredgeFishingMod.LoadUiSprite("room_button_hover.png", new Vector4(14, 14, 14, 14));
            _spBtnDisabled = DredgeFishingMod.LoadUiSprite("room_button_disabled.png", new Vector4(14, 14, 14, 14));
            _spTab = DredgeFishingMod.LoadUiSprite("room_tab.png", new Vector4(12, 12, 12, 12));
            _spTabActive = DredgeFishingMod.LoadUiSprite("room_tab_active.png", new Vector4(12, 12, 12, 12));
            _spRow = DredgeFishingMod.LoadUiSprite("room_row.png", new Vector4(14, 14, 14, 14));
            _spRowHover = DredgeFishingMod.LoadUiSprite("room_row_hover.png", new Vector4(14, 14, 14, 14));
            _spSlotHl = DredgeFishingMod.LoadUiSprite("room_slot_hl.png", new Vector4(14, 14, 14, 14));
            _spContactShadow = DredgeFishingMod.LoadUiSprite("room_contact_shadow.png");
            _spBubble = DredgeFishingMod.LoadUiSprite("room_tank_bubble.png");
            _spTankFg = DredgeFishingMod.LoadUiSprite("room_tank_fg.png");
            // v3.11.42：鱼食重做——4 款手绘薄片/颗粒/藻片，替换以前的橙色小圆点
            _spFishFoods = new Sprite[4];
            for (int fi = 0; fi < 4; fi++)
                _spFishFoods[fi] = DredgeFishingMod.LoadUiSprite("room_fish_food_" + (fi + 1) + ".png");
            _spFishFood = _spFishFoods[0];
            _causticTex = LoadRawTexture("Textures/UI/room_tank_caustics.png");
            _surfaceTex = LoadRawTexture("Textures/UI/room_tank_surface.png");
            _spSpiritFish = DredgeFishingMod.LoadUiSprite("spirit_fish.png");
            _spSpiritGlow = DredgeFishingMod.LoadUiSprite("spirit_glow.png");
            _spSpiritSpark = DredgeFishingMod.LoadUiSprite("spirit_spark.png");

            // 全屏遮底（拦截下层点击）
            GameObject backdrop = new GameObject("Backdrop", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            backdrop.transform.SetParent(transform, false);
            RectTransform brt = backdrop.GetComponent<RectTransform>();
            brt.anchorMin = Vector2.zero; brt.anchorMax = Vector2.one; brt.offsetMin = Vector2.zero; brt.offsetMax = Vector2.zero;
            Image bimg = backdrop.GetComponent<Image>();
            bimg.color = new Color(0.012f, 0.018f, 0.03f, 1f);
            bimg.raycastTarget = true;
            // 原版当铺的 RenderHandler.RaycastElement 只认带 TreeNodeRender 的命中物；
            // 全屏底板只有 Image 会被跳过，点击就会穿透到当铺的陈列物/名片上。
            // 空挂一个 TreeNodeRender（element 为空 → FindParentElement 返回 default）即可挡住全部穿透。
            backdrop.AddComponent<TreeNodeRender>();

            _roomRoot = Node(transform, "Room", 1024f, 576f, DesignW, DesignH);

            // 房间空景
            Image bg = MakeImage(_roomRoot, "RoomBg", 1024f, 576f, DesignW, DesignH, _spRoomBg, Color.white);
            bg.raycastTarget = false;

            // v3.11.29 观景窗动态星空：叠在房间背景之上、其余 UI 之下（含闪烁星 / 飞船 / 流星 / 宇航员彩蛋）
            TideSpaceWindow.Create(_roomRoot);

            _waterW = WaterX1 - WaterX0;
            _waterH = WaterY1 - WaterY0;
            float waterCx = (WaterX0 + WaterX1) * 0.5f, waterCy = (WaterY0 + WaterY1) * 0.5f;

            // 灵鱼特效：鱼缸灵光（在水层下面，点亮整缸）
            _tankAura = MakeImage(_roomRoot, "TankSpiritAura",
                waterCx, waterCy + 6f, TankW + 130f, TankH + 90f,
                _spSpiritGlow, new Color(0.55f, 0.95f, 1f, 0.42f));
            _tankAura.raycastTarget = false;
            _tankAura.gameObject.SetActive(false);

            // 鱼缸造景层（水草 + 前景沙石遮挡条）：放在水体/焦散层下面，让焦散与水色覆盖水草；
            // 底部由前景沙石遮挡条收口，水草像从礁石后长出来。
            _tankDecorLayer = Node(_roomRoot, "TankDecorLayer", 1024f, 576f, DesignW, DesignH);

            // 1) 焦散流光层：无缝贴图 UV 缓慢漂移。放在水体剪裁层之外、造景层之上，
            // 覆盖到缸底沙石（y 272~856），避免焦散底边在珊瑚/宝箱上切出一条水平亮线。
            const float causticH = 584f;
            RectTransform causticRt = Node(_roomRoot, "TankCaustics", waterCx, 272f + causticH * 0.5f, _waterW, causticH);
            _causticImage = causticRt.gameObject.AddComponent<RawImage>();
            _causticImage.texture = _causticTex;
            _causticImage.color = new Color(0.78f, 1f, 0.97f, 0.40f);
            _causticImage.raycastTarget = false;
            _causticImage.enabled = _causticTex != null;
            if (_causticTex != null) _causticImage.uvRect = new Rect(0f, 0f, _waterW / 320f, causticH / 320f);

            // 鱼缸水体剪裁层：清澈背景水体 + 水面波光 + 上升气泡（逐帧平滑动画，替代低清 flipbook）
            _tankWaterClip = Node(_roomRoot, "TankWater", waterCx, waterCy, _waterW, _waterH);
            RectMask2D mask = _tankWaterClip.gameObject.AddComponent<RectMask2D>();
            mask.padding = Vector4.zero;
            _fishLayer = _tankWaterClip;
            // v3.11.40：鱼食与“+cm”飘字层（与水体同尺寸，始终压在鱼群之上，由 RefreshFishViews/生成时置顶）
            _foodLayer = Node(_tankWaterClip, "FoodLayer", 1024f, 576f, _waterW, _waterH);

            // 2) 水面波光层：顶部窄条横向漂移
            float surfH = 52f;
            RectTransform surfRt = Node(_tankWaterClip, "SurfaceRipple", 1024f, 576f, _waterW, surfH);
            surfRt.anchoredPosition = new Vector2(0f, _waterH * 0.5f - surfH * 0.5f - 6f);
            _surfaceImage = surfRt.gameObject.AddComponent<RawImage>();
            _surfaceImage.texture = _surfaceTex;
            _surfaceImage.color = new Color(0.86f, 1f, 0.99f, 0.72f);
            _surfaceImage.raycastTarget = false;
            _surfaceImage.enabled = _surfaceTex != null;
            if (_surfaceTex != null) _surfaceImage.uvRect = new Rect(0f, 0f, _waterW / 300f, 1f);

            // 3) 气泡：18 颗匀速上升 + 左右轻摆（跟随屏幕刷新率平滑运动）
            _bubbles.Clear();
            for (int i = 0; i < 18; i++)
            {
                float r1 = Mathf.Repeat(Mathf.Sin(i * 12.9898f + 1.7f) * 43758.5453f, 1f);
                float r2 = Mathf.Repeat(Mathf.Sin(i * 78.233f + 4.1f) * 12543.123f, 1f);
                float r3 = Mathf.Repeat(Mathf.Sin(i * 39.346f + 7.3f) * 9381.77f, 1f);
                float size = Mathf.Lerp(6f, 19f, r3 * r3);
                Image bub = MakeImage(_tankWaterClip, "Bubble_" + i, 1024f, 576f, size, size, _spBubble, new Color(0.88f, 1f, 1f, 0.72f));
                bub.preserveAspect = true;
                if (_spBubble == null) bub.gameObject.SetActive(false);
                BubbleState bs = new BubbleState();
                bs.Img = bub;
                bs.Rt = bub.rectTransform;
                bs.Size = size;
                bs.X = Mathf.Lerp(-_waterW * 0.42f, _waterW * 0.42f, r1);
                bs.Y = Mathf.Lerp(-_waterH * 0.46f, _waterH * 0.36f, r2);
                bs.Speed = Mathf.Lerp(26f, 72f, r3);
                bs.Phase = r1 * 6.283f;
                bs.Wobble = Mathf.Lerp(0.9f, 2.0f, r2);
                bs.Freq = Mathf.Lerp(0.35f, 0.75f, r3);
                bs.BaseAlpha = Mathf.Lerp(0.40f, 0.82f, r2);
                _bubbles.Add(bs);
            }

            // 3.5) 鱼缸造景：摇曳水草（程序化网格，逐帧摆动）+ 前景沙石遮挡条（珊瑚丛与沉船小宝箱已画进 room_bg 背景画）。
            // 造景放在焦散层之下、鱼层之下：焦散与水色覆盖水草，鱼从水草和宝箱前方游过。
            BuildTankDecorations();

            // 被提灯吸引来的灵鱼：点击收集（只在拉帘后且有提灯入位时出现）
            _spiritFishRt = Node(_fishLayer, "SpiritFish", 1024f, 576f, 92f, 62f);
            _spiritFishImg = _spiritFishRt.gameObject.AddComponent<Image>();
            _spiritFishImg.sprite = _spSpiritFish;
            _spiritFishImg.preserveAspect = true;
            _spiritFishImg.raycastTarget = false;
            _spiritFishRt.gameObject.SetActive(false);

            _spiritHint = MakeText(_roomRoot, "SpiritHint", Loc.T("spirit.clickHint"), 1024f, 300f, 320f, 34f, 21,
                new Color(0.76f, 1f, 0.96f, 1f), TextAnchor.MiddleCenter, true);
            _spiritHint.gameObject.SetActive(false);

            // 13 个固定展位（新展廊无玻璃门，所以不再叠加柜门/鱼缸全屏反光层）
            for (int i = 0; i < Specs.Length; i++) BuildSlot(Specs[i]);

            // 灵光微粒（鱼缸灵光 buff 激活时闪烁）
            for (int i = 0; i < 4; i++)
            {
                Image sp = MakeImage(_roomRoot, "SpiritSpark_" + i, 1024f, 520f, 26f, 26f, _spSpiritSpark, new Color(0.8f, 1f, 0.98f, 0.9f));
                sp.gameObject.SetActive(false);
                _sparkles.Add(sp);
            }

            // 悬停高亮框
            _slotHl = Node(_roomRoot, "SlotHighlight", 1024f, 576f, 80f, 80f);
            Image hli = _slotHl.gameObject.AddComponent<Image>();
            hli.sprite = _spSlotHl; hli.type = Image.Type.Sliced; hli.raycastTarget = false;
            hli.color = new Color(1f, 1f, 1f, 1f);
            _slotHl.gameObject.SetActive(false);

            // 遗物选中方框（缩放四角 + 翻转按钮）：在遗物之上、顶栏与提示窗之下
            BuildRelicSelectionFrame();

            // 鱼缸点击区
            _tankHit = Node(_roomRoot, "TankHit", (TankX0 + TankW * 0.5f), (TankY0 + TankH * 0.5f) + 10f, TankW - 40f, TankH - 100f);

            // 顶部 UI
            BuildTopBar();
            // 顶部「放入遗物」按钮
            BuildPutRelicButton();
            // 鱼缸顶部喂食按钮
            BuildFeedButton();

            // 悬停提示
            BuildTooltip();

            // 提示条
            BuildToast();

            // v3.22.0：观景窗右下角的移动箭头 → 隔壁「标本室」。
            
            RefreshRelicViews();
            RefreshStatus();
            _fishDirty = true;
        }

        private void BuildSlot(SlotSpec spec)
        {
            SlotView v = new SlotView();
            v.Spec = spec;
            v.Def = SpecialTreasures.Find(spec.Kind);
            Sprite sp = SpecialTreasures.Icon(v.Def);
            // 所有展位统一满不透明显示（默认 Color 的 alpha 为 0，会造成除柜内三件外全部隐形/只剩黑影）
            Color tint = spec.Tint;
            if (tint.a < 0.05f) tint = Color.white;
            tint.a = 1f;

            if (sp != null)
            {
                if (spec.WallHung)
                {
                    // 壁挂件：沿轮廓的柔和偏移投影
                    Image shadow = MakeImage(_roomRoot, "SlotShadow_" + spec.Kind,
                        spec.Cx + 4f, spec.Cy + 5f, spec.W, spec.H, sp, new Color(0f, 0f, 0f, 0.30f));
                    shadow.raycastTarget = false;
                    v.Shadow = shadow;
                }
                else if (_spContactShadow != null)
                {
                    // 落地/坐架件：底部椭圆接触阴影，让物品真正“坐在”搁板/长案上
                    float baseY = spec.Cy + spec.H * 0.5f - 2f;
                    float sw = spec.W * 0.96f, sh = Mathf.Max(14f, spec.H * 0.20f);
                    Image shadow = MakeImage(_roomRoot, "SlotShadow_" + spec.Kind,
                        spec.Cx, baseY - sh * 0.36f, sw, sh, _spContactShadow, new Color(0f, 0f, 0f, 0.90f));
                    shadow.raycastTarget = false;
                    v.Shadow = shadow;
                }
            }
            if (sp != null)
            {
                Image img = MakeImage(_roomRoot, "Slot_" + spec.Kind, spec.Cx, spec.Cy, spec.W, spec.H, sp, tint);
                img.raycastTarget = false;
                img.preserveAspect = true;
                v.Img = img;
            }
            else
            {
                Debug.LogWarning("[DredgeFishing] treasure icon missing: " + spec.Kind);
            }
            v.Hit = Node(_roomRoot, "SlotHit_" + spec.Kind, spec.HitCx, spec.HitCy, spec.HitW, spec.HitH);
            v.Cx = spec.Cx; v.Cy = spec.Cy; v.Scale = 1f; v.Flip = false;
            _slots.Add(v);
            ApplyRelicSlotLayout(v);
        }

        private void BuildTopBar()
        {
            // 左上标题牌
            Image titleBg = MakeImage(_roomRoot, "TitlePanel", 190f, 61f, 330f, 68f, _spPanel, new Color(1f, 1f, 1f, 1f));
            titleBg.type = Image.Type.Sliced;
            titleBg.raycastTarget = false;
            Text title = MakeText(_roomRoot, "Title", Loc.T("room.title"), 190f, 60f, 310f, 48f, 35, new Color(1f, 0.94f, 0.80f, 1f), TextAnchor.MiddleCenter, true);
            AddShadow(title, new Color(0f, 0f, 0f, 0.85f), new Vector2(2f, -2f));

            // 右上状态 + 返回按钮
            Image rightBg = MakeImage(_roomRoot, "RightPanel", 1668f, 61f, 704f, 68f, _spPanel, Color.white);
            rightBg.type = Image.Type.Sliced;
            rightBg.raycastTarget = false;
            _statusText = MakeText(_roomRoot, "Status", "", 1536f, 60f, 500f, 48f, 31, new Color(0.98f, 0.95f, 0.88f, 1f), TextAnchor.MiddleCenter, true);
            AddShadow(_statusText, new Color(0f, 0f, 0f, 0.88f), new Vector2(2f, -2f));

            _backRect = Node(_roomRoot, "BackButton", 1902f, 61f, 190f, 52f);
            _backBg = _backRect.gameObject.AddComponent<Image>();
            _backBg.sprite = _spBtn; _backBg.type = Image.Type.Sliced; _backBg.raycastTarget = false;
            _backLabel = MakeText(_backRect, "BackLabel", Loc.T("room.back"), 0f, 0f, 180f, 40f, 26, new Color(1f, 0.95f, 0.84f, 1f), TextAnchor.MiddleCenter, true, true);
            AddShadow(_backLabel, new Color(0f, 0f, 0f, 0.8f), new Vector2(2f, -2f));
            MakeBestFit(_backLabel, 14, 26);
            MakeBestFit(_statusText, 22, 31);
        }

        /// <summary>v3.11.40：鱼缸顶部（黄铜缸盖正中）的「喂食」按钮。</summary>
        private void BuildFeedButton()
        {
            float bx = TankX0 + TankW * 0.5f;   // 993：鱼缸正中
            float by = 192f;                     // 黄铜缸盖带中央
            _feedBtnRect = Node(_roomRoot, "FeedButton", bx, by, 132f, 46f);
            _feedBtnBg = _feedBtnRect.gameObject.AddComponent<Image>();
            _feedBtnBg.sprite = _spBtn;
            _feedBtnBg.type = Image.Type.Sliced;
            _feedBtnBg.raycastTarget = false;
            _feedBtnLabel = MakeText(_feedBtnRect, "T", Loc.T("room.feed.btn"), 0f, 0f, 124f, 38f, 24,
                new Color(1f, 0.94f, 0.82f, 1f), TextAnchor.MiddleCenter, true, true);
            MakeBestFit(_feedBtnLabel, 16, 24);
        }

        private void BuildTooltip()
        {
            _tooltipRoot = Node(_roomRoot, "Tooltip", 0f, 0f, 588f, 240f);
            _tooltipRoot.pivot = new Vector2(0f, 1f);
            Image bg = _tooltipRoot.gameObject.AddComponent<Image>();
            bg.sprite = _spPanelDark; bg.type = Image.Type.Sliced; bg.raycastTarget = false;

            // v3.11.29：子元素统一改成左上锚点，支持按内容动态算高（鱼详情很长，悬停窗要能自适应撑开）
            _tooltipTitle = MakeText(_tooltipRoot, "TipTitle", "", 0f, 0f, 536f, 42f, 28, new Color(1f, 0.88f, 0.62f, 1f), TextAnchor.MiddleLeft, true);
            _tooltipTitle.rectTransform.anchorMin = _tooltipTitle.rectTransform.anchorMax = new Vector2(0f, 1f);
            _tooltipTitle.rectTransform.pivot = new Vector2(0f, 1f);
            _tooltipTitle.rectTransform.anchoredPosition = new Vector2(26f, -16f);
            _tooltipTitle.rectTransform.sizeDelta = new Vector2(536f, 42f);
            _tooltipDesc = MakeText(_tooltipRoot, "TipDesc", "", 0f, 0f, 650f, 120f, 24, new Color(0.95f, 0.97f, 1f, 1f), TextAnchor.UpperLeft, true);
            _tooltipDesc.horizontalOverflow = HorizontalWrapMode.Wrap;
            _tooltipDesc.verticalOverflow = VerticalWrapMode.Overflow;
            _tooltipDesc.lineSpacing = 1.16f;
            _tooltipDesc.rectTransform.anchorMin = _tooltipDesc.rectTransform.anchorMax = new Vector2(0f, 1f);
            _tooltipDesc.rectTransform.pivot = new Vector2(0f, 1f);
            _tooltipDesc.rectTransform.anchoredPosition = new Vector2(26f, -66f);
            _tooltipDesc.rectTransform.sizeDelta = new Vector2(650f, 120f);
            _tooltipRoot.gameObject.SetActive(false);
        }

        private string _tipLastTitle = null, _tipLastDesc = null;
        private bool _tipLastFish;
        private FishView _hoverFishView;

        /// <summary>按内容排版悬停窗：鱼详情字号更大、宽度更宽、高度自适应；普通提示保持原样式。</summary>
        private void LayoutTooltip(string title, string desc, bool fishInfo)
        {
            if (_tooltipRoot == null) return;
            title = title ?? ""; desc = desc ?? "";
            if (_tipLastTitle == title && _tipLastDesc == desc && _tipLastFish == fishInfo) return;
            _tipLastTitle = title; _tipLastDesc = desc; _tipLastFish = fishInfo;
            float tw = fishInfo ? 800f : 600f;
            float innerW = tw - 52f;
            float titleH = fishInfo ? 48f : 42f;
            _tooltipTitle.fontSize = fishInfo ? 34 : 30;
            _tooltipTitle.rectTransform.sizeDelta = new Vector2(innerW, titleH);
            // ★ v3.11.39 修复：必须先把新文本写入 Text 再量 preferredHeight。
            // 旧代码先量后写，量到的是上一条（或空）文本的高度 → 面板高度按旧内容算，新鱼的长详情直接溢出方框外。
            if (_tooltipTitle.text != title) _tooltipTitle.text = title;
            if (_tooltipDesc.text != desc) _tooltipDesc.text = desc;
            _tooltipDesc.horizontalOverflow = HorizontalWrapMode.Wrap;
            _tooltipDesc.verticalOverflow = VerticalWrapMode.Overflow;
            int[] sizes = fishInfo ? new[] { 25, 23, 21, 19 } : new[] { 24, 22, 20 };
            float maxBody = fishInfo ? 860f : 420f;
            float need = 30f;
            for (int i = 0; i < sizes.Length; i++)
            {
                _tooltipDesc.fontSize = sizes[i];
                _tooltipDesc.rectTransform.sizeDelta = new Vector2(innerW, 20f);
                need = _tooltipDesc.preferredHeight;
                if (need <= maxBody) break;
            }
            float bodyH = Mathf.Clamp(need + 2f, 30f, maxBody);
            _tooltipDesc.rectTransform.sizeDelta = new Vector2(innerW, bodyH);
            float padTop = 18f, gap = 10f, padBottom = 20f;
            _tooltipDesc.rectTransform.anchoredPosition = new Vector2(26f, -(padTop + titleH + gap));
            _tooltipRoot.sizeDelta = new Vector2(tw, padTop + titleH + gap + bodyH + padBottom);
        }

        /// <summary>鼠标命中的鱼缸鱼（按每条鱼屏幕包围盒判定，取离鼠标最近的一条）。</summary>
        private FishView FindFishUnderMouse(Vector2 mouse)
        {
            FishView best = null;
            float bestD = float.MaxValue;
            for (int i = 0; i < _fishViews.Count; i++)
            {
                FishView f = _fishViews[i];
                if (f == null || f.Rt == null || !f.Rt.gameObject.activeInHierarchy) continue;
                Vector2 lp;
                if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(f.Rt, mouse, null, out lp)) continue;
                Rect r = f.Rt.rect;
                // 命中框比精灵略放宽一点（尾巴左右摆动会超出包围盒，鱼身两侧留手）
                float hw = r.width * 0.5f + Mathf.Min(10f, r.height * 0.2f);
                float hh = r.height * 0.5f + 4f;
                if (Mathf.Abs(lp.x) > hw || Mathf.Abs(lp.y) > hh) continue;
                float d = lp.x * lp.x + lp.y * lp.y;
                if (d < bestD) { bestD = d; best = f; }
            }
            return best;
        }

        private void BuildToast()
        {
            GameObject go = new GameObject("Toast", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            go.transform.SetParent(transform, false);
            RectTransform rt = go.GetComponent<RectTransform>();
            rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0f);
            rt.pivot = new Vector2(0.5f, 0f);
            rt.anchoredPosition = new Vector2(0f, 56f);
            rt.sizeDelta = new Vector2(720f, 58f);
            Image bg = go.GetComponent<Image>();
            bg.sprite = _spPanelDark; bg.type = Image.Type.Sliced; bg.raycastTarget = false;
            _toastGroup = go.AddComponent<CanvasGroup>();
            _toastGroup.alpha = 0f;
            _toastGroup.blocksRaycasts = false;
            _toastGroup.interactable = false;
            _toastText = MakeText(go.transform, "ToastText", "", 0f, 0f, 690f, 44f, 25, new Color(1f, 0.94f, 0.82f, 1f), TextAnchor.MiddleCenter, false, true);
        }

        // ------------------------------------------------------------------ UI helpers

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
            img.preserveAspect = false;
            return img;
        }

        private static Text MakeText(Transform parent, string name, string text, float cx, float cy, float w, float h,
            int size, Color color, TextAnchor anchor, bool bold, bool insideParent = false)
        {
            RectTransform rt;
            if (insideParent)
            {
                rt = Node(parent, name, DesignW * 0.5f, DesignH * 0.5f, w, h);
            }
            else
            {
                rt = Node(parent, name, cx, cy, w, h);
            }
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

        private static void AddShadow(Text t, Color color, Vector2 dist)
        {
            Shadow s = t.gameObject.AddComponent<Shadow>();
            s.effectColor = color;
            s.effectDistance = dist;
        }

        private static void MakeBestFit(Text t, int min, int max)
        {
            if (t == null) return;
            t.resizeTextForBestFit = true;
            t.resizeTextMinSize = min;
            t.resizeTextMaxSize = max;
            t.horizontalOverflow = HorizontalWrapMode.Wrap;
            t.verticalOverflow = VerticalWrapMode.Truncate;
        }

        // v3.29.1 修复：收藏室每次重建都会加载 Caustic/Surface 两张原始贴图，按路径缓存复用，避免重复开房间泄漏显存。
        private static readonly Dictionary<string, Texture2D> _rawTexCache = new Dictionary<string, Texture2D>(StringComparer.Ordinal);

        private static Texture2D LoadRawTexture(string relPath)
        {
            if (string.IsNullOrEmpty(relPath)) return null;
            Texture2D cached;
            if (_rawTexCache.TryGetValue(relPath, out cached) && cached != null) return cached;
            try
            {
                byte[] bytes = EmbeddedAssets.LoadBytes(relPath);
                if (bytes == null) return null;
                Texture2D tex = new Texture2D(2, 2, TextureFormat.RGBA32, false);
                if (!tex.LoadImage(bytes, false)) { UnityEngine.Object.Destroy(tex); return null; }
                tex.wrapMode = TextureWrapMode.Repeat;
                tex.filterMode = FilterMode.Bilinear;
                tex.name = System.IO.Path.GetFileNameWithoutExtension(relPath);
                _rawTexCache[relPath] = tex;
                return tex;
            }
            catch (Exception e)
            {
                Debug.LogWarning("[DredgeFishing] raw texture load failed: " + relPath + " " + e.Message);
                return null;
            }
        }

        private void BuildTankDecorations()
        {
            _kelps.Clear();
            if (_tankDecorLayer == null) return;
            // 珊瑚丛与沉船小宝箱已直接画进鱼缸背景画（与岩石、沙底、水色同一图层），这里只保留程序化摇曳水草。
            // 水草根部落在新背景的沙石线后方（设计坐标 y≈802），再由前景沙石遮挡条盖住基部，看起来从石缝里长出来。
            Color baseTeal = new Color(0.050f, 0.200f, 0.190f, 1f);
            Color tipTeal = new Color(0.30f, 0.40f, 0.25f, 1f);
            Color baseOlive = new Color(0.13f, 0.18f, 0.10f, 1f);
            Color tipOlive = new Color(0.42f, 0.40f, 0.22f, 1f);
            // 左后高水草（躲在大块礁石后，只露出顶部随水流摇曳）
            AddKelpClump(870f, 802f, 72f, 178f, 0.35f, 4, 9.0f, 0.94f, baseTeal, tipTeal);
            // 左中矮水草（珊瑚后侧）
            AddKelpClump(952f, 804f, 50f, 120f, 2.15f, 4, 7.5f, 0.92f, baseOlive, tipOlive);
            // 右后高水草（右侧礁石后）
            AddKelpClump(1116f, 802f, 62f, 156f, 4.05f, 4, 8.5f, 0.94f, baseTeal, tipTeal);
            // 右缘小水草（宝箱右后方）
            AddKelpClump(1143f, 805f, 46f, 96f, 5.3f, 3, 6.5f, 0.90f, baseOlive, tipOlive);

            // 前景沙石遮挡条：与新 room_bg 底部像素完全一致，只盖住水草根部使其自然融入沙地。
            if (_spTankFg != null)
            {
                Image fg = MakeImage(_tankDecorLayer, "TankForeground", 999f, 821f, 334f, 82f, _spTankFg, Color.white);
                fg.preserveAspect = false;
            }
        }

        private void AddKelpClump(float cx, float bottomDesignY, float width, float height, float phase, int stems,
            float swayAmp, float alpha, Color baseColor, Color tipColor)
        {
            GameObject go = new GameObject("TankKelp_" + _kelps.Count, typeof(RectTransform), typeof(CanvasRenderer), typeof(TankKelpGraphic));
            RectTransform rt = go.GetComponent<RectTransform>();
            rt.SetParent(_tankDecorLayer, false);
            rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.pivot = new Vector2(0.5f, 0f);
            rt.sizeDelta = new Vector2(width, height);
            rt.anchoredPosition = new Vector2(cx - DesignW * 0.5f, DesignH * 0.5f - bottomDesignY);
            TankKelpGraphic g = go.GetComponent<TankKelpGraphic>();
            g.Phase = phase;
            g.BladeCount = stems;
            g.SwayAmp = swayAmp;
            g.BaseWidth = Mathf.Clamp(width * 0.165f, 7.5f, 12f);
            g.BaseColor = baseColor;
            g.TipColor = tipColor;
            g.color = new Color(1f, 1f, 1f, alpha);
            g.raycastTarget = false;
            _kelps.Add(g);
        }

        private void UpdateTankWater(float dt, float now)
        {
            // 焦散流光：无缝贴图 UV 缓慢漂移（逐帧插值，无帧率台阶）
            if (_causticImage != null && _causticTex != null)
                _causticImage.uvRect = new Rect(Mathf.Repeat(now * 0.011f, 1f), Mathf.Repeat(now * 0.006f, 1f),
                    _waterW / 320f, 584f / 320f);
            // 水面波光：横向缓流 + 轻微呼吸
            if (_surfaceImage != null && _surfaceTex != null)
            {
                _surfaceImage.uvRect = new Rect(-Mathf.Repeat(now * 0.045f, 1f), 0f, _waterW / 300f, 1f);
                float sa = 0.60f + 0.18f * Mathf.Sin(now * 1.45f);
                _surfaceImage.color = new Color(0.86f, 1f, 0.99f, sa);
            }
            // 气泡：匀速上浮 + 正弦轻摆 + 上下淡出
            float halfW = _waterW * 0.5f, halfH = _waterH * 0.5f;
            for (int i = 0; i < _bubbles.Count; i++)
            {
                BubbleState b = _bubbles[i];
                if (b.Rt == null || !b.Rt.gameObject.activeSelf) continue;
                b.Y += b.Speed * dt;
                if (b.Y > halfH - 2f) b.Y = -halfH + 4f;
                float sway = Mathf.Sin(now * b.Wobble + b.Phase) * 9f;
                b.Rt.anchoredPosition = new Vector2(b.X + sway, b.Y);
                float edge = Mathf.Clamp01((b.Y + halfH) / 36f) * Mathf.Clamp01((halfH - b.Y) / 44f);
                float pulse = 0.86f + 0.14f * Mathf.Sin(now * 2.4f + b.Phase * 1.7f);
                if (b.Img != null) b.Img.color = new Color(0.88f, 1f, 1f, b.BaseAlpha * edge * pulse);
                float sc = 0.92f + 0.10f * Mathf.Sin(now * 1.8f + b.Phase);
                b.Rt.localScale = new Vector3(sc, sc, 1f);
                _bubbles[i] = b;
            }
            // 水草随风摇曳（逐帧传入时间，叶尖摆幅大于根部）
            for (int i = 0; i < _kelps.Count; i++)
            {
                TankKelpGraphic k = _kelps[i];
                if (k != null && k.gameObject.activeInHierarchy) k.SetTime(now);
            }
        }

        // ------------------------------------------------------------------ 鱼缸喂食生态（v3.11.40）

        /// <summary>点击顶部「喂食」按钮：从缸口上方撒下一把鱼食，鱼群会游过去抢食。</summary>
        private void DropFishFood()
        {
            if (_foodLayer == null) return;
            if (TideRoomState.TankCount <= 0)
            {
                ShowToast(Loc.T("room.feed.empty"));
                return;
            }
            if (_food.Count >= 28) return; // 防止连点无限刷屏
            _foodLayer.SetAsLastSibling();

            bool anyHungry = false;
            for (int i = 0; i < _fishViews.Count; i++)
            {
                FishView fv = _fishViews[i];
                if (fv != null && fv.Entry != null && TideRoomState.FeedsLeftToday(fv.Entry) > 0) { anyHungry = true; break; }
            }

            int n = Mathf.Clamp(8 + _fishViews.Count / 2, 8, 14);
            float halfW = _waterW * 0.5f, halfH = _waterH * 0.5f;
            int kinds = _spFishFoods != null ? _spFishFoods.Length : 0;
            // v3.11.42：四种鱼食各自的基础显示尺寸（设计像素）——薄片稍大、圆粒稍小，混在一起像撒了一把真鱼食
            float[] kindSize = { 18.0f, 14.5f, 17.0f, 15.5f };
            int kindOffset = UnityEngine.Random.Range(0, kinds > 0 ? kinds : 1);
            for (int i = 0; i < n; i++)
            {
                int kind = kinds > 0 ? (i + kindOffset + UnityEngine.Random.Range(0, 2)) % kinds : -1;
                Sprite fs = kind >= 0 ? _spFishFoods[kind] : _spFishFood;
                if (fs == null) continue;
                int sizeKind = kind >= 0 ? kind : 0;
                float size = kindSize[sizeKind] + UnityEngine.Random.Range(-1.2f, 1.2f);
                GameObject go = new GameObject("Food_" + (_foodUid++), typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
                RectTransform rt = go.GetComponent<RectTransform>();
                rt.SetParent(_foodLayer, false);
                rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
                rt.pivot = new Vector2(0.5f, 0.5f);
                rt.sizeDelta = new Vector2(size, size);
                Image img = go.GetComponent<Image>();
                img.sprite = fs;
                img.preserveAspect = true;
                img.raycastTarget = false;
                // 只做很轻微的明暗变化，保留每种鱼食本来的手绘配色（不再整粒染橙）
                img.color = Color.Lerp(Color.white, new Color(1f, 0.95f, 0.90f, 1f), UnityEngine.Random.value * 0.5f);

                FoodBit b = new FoodBit();
                b.Rt = rt; b.Img = img; b.Size = size;
                b.Tilt = UnityEngine.Random.Range(-70f, 70f);
                rt.localRotation = Quaternion.Euler(0f, 0f, b.Tilt);
                float spread = UnityEngine.Random.Range(-1f, 1f);
                b.X = _waterW * (0.5f + spread * 0.27f);          // 集中在缸口中间，向两侧散开
                b.Y = _waterH - 2f - UnityEngine.Random.Range(0f, 12f); // 从水面处落下
                b.VX = spread * UnityEngine.Random.Range(4f, 12f);
                b.FallSpeed = UnityEngine.Random.Range(24f, 42f);
                b.WobbleAmp = UnityEngine.Random.Range(3f, 8f);
                b.Phase = UnityEngine.Random.Range(0f, 6.283f);
                b.RestY = UnityEngine.Random.Range(32f, 48f);     // 缸底沙石上方
                b.RestMax = UnityEngine.Random.Range(12f, 18f);   // 沉底后 12~18 秒慢慢消失
                b.BaseAlpha = 1f;
                rt.anchoredPosition = new Vector2(b.X - halfW, b.Y - halfH);
                _food.Add(b);
            }

            if (!anyHungry) ShowToast(Loc.T("room.feed.full"));
            else ShowToast(Loc.T("room.feed.done"));
        }

        private void RemoveFood(FoodBit b)
        {
            if (b == null) return;
            b.Gone = true;
            if (b.Rt != null) Destroy(b.Rt.gameObject);
            b.Rt = null; b.Img = null;
        }

        /// <summary>每帧驱动鱼食：水面下落（轻摆）→ 沉底 → 慢慢淡出消失。</summary>
        private void UpdateFishFood(float dt, float now)
        {
            if (_food.Count == 0) return;
            float step = Mathf.Clamp(dt, 0f, 0.1f);
            if (step <= 0f) return;
            float halfW = _waterW * 0.5f, halfH = _waterH * 0.5f;
            for (int i = _food.Count - 1; i >= 0; i--)
            {
                FoodBit b = _food[i];
                if (b == null || b.Gone || b.Rt == null)
                {
                    if (b != null && b.Rt != null) Destroy(b.Rt.gameObject);
                    _food.RemoveAt(i);
                    continue;
                }
                float alpha = 1f;
                if (b.RestT < 0f)
                {
                    b.Y -= b.FallSpeed * step;
                    b.X = Mathf.Clamp(b.X + b.VX * step, b.Size * 0.5f + 4f, _waterW - b.Size * 0.5f - 4f);
                    float sway = Mathf.Sin(now * 2.3f + b.Phase) * b.WobbleAmp;
                    if (b.Y <= b.RestY)
                    {
                        b.Y = b.RestY;
                        b.RestT = 0f;
                        b.VX = 0f;
                    }
                    b.Rt.anchoredPosition = new Vector2(b.X + sway * 0.35f - halfW, b.Y - halfH);
                    b.Rt.localRotation = Quaternion.Euler(0f, 0f, b.Tilt + Mathf.Sin(now * 1.9f + b.Phase) * 28f);
                }
                else
                {
                    b.RestT += step;
                    if (b.RestT >= b.RestMax)
                    {
                        RemoveFood(b);
                        _food.RemoveAt(i);
                        continue;
                    }
                    alpha = Mathf.Clamp01((b.RestMax - b.RestT) / 5f); // 最后 5 秒逐渐淡出
                    b.Rt.anchoredPosition = new Vector2(b.X - halfW, b.Y - halfH);
                    b.Rt.localRotation = Quaternion.Euler(0f, 0f, b.Tilt);
                }
                if (b.Img != null)
                {
                    Color c = b.Img.color;
                    c.a = b.BaseAlpha * alpha;
                    b.Img.color = c;
                }
            }
        }

        /// <summary>鱼追食：找最近一粒鱼食加速游过去，贴近后吃掉并长大一点点；吃满 2 次的鱼不再参与。</summary>
        private bool UpdateFishFeeding(FishView f, float step, float waterW, float waterH, float now)
        {
            if (f == null || f.Entry == null || f.Motion == null || _food.Count == 0) return false;
            if (f.EatPause > 0f) return false;
            if (TideRoomState.FeedsLeftToday(f.Entry) <= 0) return false;

            float fx = (float)f.Motion.X, fy = (float)f.Motion.Y;
            int best = -1;
            float bestD2 = float.MaxValue;
            for (int i = 0; i < _food.Count; i++)
            {
                FoodBit b = _food[i];
                if (b == null || b.Gone || b.Rt == null) continue;
                float dx = b.X - fx, dy = b.Y - fy;
                float d2 = dx * dx + dy * dy;
                if (b.RestT >= 0f) d2 *= 1.12f; // 正在下落的优先抢，沉底的稍后再吃
                if (d2 < bestD2) { bestD2 = d2; best = i; }
            }
            if (best < 0) return false;
            FoodBit t = _food[best];

            float tdx = t.X - fx, tdy = t.Y - fy;
            float dist = Mathf.Sqrt(tdx * tdx + tdy * tdy);
            float maxSp = f.Eel ? 38f : 52f; // 抢食时明显加速
            float tvx = dist > 0.01f ? tdx / dist * maxSp : 0f;
            float tvy = dist > 0.01f ? tdy / dist * maxSp : 0f;
            float k = 1f - Mathf.Exp(-5.5f * step);
            f.Motion.VX += (tvx - f.Motion.VX) * k;
            f.Motion.VY += (tvy - f.Motion.VY) * k;
            float mX = Mathf.Min(waterW * 0.5f, f.BodyW * 0.35f + 8f);
            float mY = Mathf.Min(waterH * 0.5f, f.BodyH * 0.35f + 8f);
            f.Motion.X = Math.Max(mX, Math.Min(waterW - mX, fx + f.Motion.VX * step));
            f.Motion.Y = Math.Max(mY, Math.Min(waterH - mY, fy + f.Motion.VY * step));

            float eatR = 12f + f.BodyW * 0.24f;
            float ndx = t.X - (float)f.Motion.X, ndy = t.Y - (float)f.Motion.Y;
            if (ndx * ndx + ndy * ndy <= eatR * eatR)
            {
                float grew;
                if (TideRoomState.TryFeedFish(f.Entry, out grew))
                {
                    float ex = t.X, ey = t.Y;
                    RemoveFood(t);
                    _food.Remove(t);
                    int sd = StableSeed(f.Entry.uid, _foodUid + 7);
                    f.EatPause = 1.05f + (sd % 1000) / 1000f * 0.65f; // 吃完停顿片刻，给别的鱼抢食机会
                    // v3.11.42：吃到鱼食后体型目标变大，并在游动中平滑鼓起一点（视觉上真的被养大了）
                    float gs = TideRoomState.VisualGrow(f.Entry);
                    if (gs > f.GrowTarget + 0.0005f)
                    {
                        f.GrowTarget = gs;
                        f.GrowBounce = 1f;
                    }
                    if (grew > 0.02f) SpawnGrowFloat(ex, ey + 6f, grew);
                }
            }
            return true;
        }

        /// <summary>吃到鱼食后在鱼旁边飘出「+0.8 cm」小字，直观看到长大了一点点。</summary>
        private void SpawnGrowFloat(float x, float y, float cm)
        {
            if (_foodLayer == null || cm <= 0.01f) return;
            _foodLayer.SetAsLastSibling();
            string txt = "+" + cm.ToString("0.0", System.Globalization.CultureInfo.InvariantCulture) + " cm";
            Text t = MakeText(_foodLayer, "GrowFloat", txt, DesignW * 0.5f, DesignH * 0.5f, 140f, 26f, 17,
                new Color(0.72f, 1f, 0.78f, 1f), TextAnchor.MiddleCenter, true);
            RectTransform rt = t.rectTransform;
            rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = new Vector2(x - _waterW * 0.5f, y - _waterH * 0.5f);
            AddShadow(t, new Color(0f, 0f, 0f, 0.65f), new Vector2(1.5f, -1.5f));
            GrowFloat g = new GrowFloat();
            g.Rt = rt; g.Txt = t; g.X = x; g.Y = y; g.Age = 0f; g.Life = 1.4f;
            _growFloats.Add(g);
        }

        private void UpdateGrowFloats(float dt)
        {
            if (_growFloats.Count == 0) return;
            float step = Mathf.Clamp(dt, 0f, 0.1f);
            float halfW = _waterW * 0.5f, halfH = _waterH * 0.5f;
            for (int i = _growFloats.Count - 1; i >= 0; i--)
            {
                GrowFloat g = _growFloats[i];
                if (g == null) { _growFloats.RemoveAt(i); continue; }
                g.Age += step;
                if (g.Age >= g.Life || g.Rt == null)
                {
                    if (g.Rt != null) Destroy(g.Rt.gameObject);
                    _growFloats.RemoveAt(i);
                    continue;
                }
                float k = g.Age / g.Life;
                g.Rt.anchoredPosition = new Vector2(g.X - halfW, g.Y - halfH + k * 22f);
                if (g.Txt != null)
                {
                    Color c = g.Txt.color;
                    c.a = 1f - Mathf.Clamp01((k - 0.55f) / 0.45f);
                    g.Txt.color = c;
                }
                float s = 1f + 0.12f * Mathf.Sin(k * Mathf.PI);
                g.Rt.localScale = new Vector3(s, s, 1f);
            }
        }

        // ------------------------------------------------------------------ state refresh

        private void RefreshRelicViews()
        {
            for (int i = 0; i < _slots.Count; i++)
            {
                SlotView v = _slots[i];
                string kind = v.Spec.Kind;
                bool on = TideRoomState.IsPlaced(kind);
                if (on)
                {
                    float x, y, scale; bool flip;
                    if (TideRoomState.TryGetRelicLayout(kind, out x, out y, out scale, out flip))
                    {
                        v.Cx = x; v.Cy = y; v.Scale = scale; v.Flip = flip;
                    }
                    else
                    {
                        v.Cx = v.Spec.Cx; v.Cy = v.Spec.Cy; v.Scale = 1f; v.Flip = false;
                    }
                    ClampRelicCenter(v);
                    ApplyRelicSlotLayout(v);
                }
                else
                {
                    v.Cx = v.Spec.Cx; v.Cy = v.Spec.Cy; v.Scale = 1f; v.Flip = false;
                    ApplyRelicSlotLayout(v);
                }
                if (v.Img != null) v.Img.gameObject.SetActive(on);
                if (v.Shadow != null) v.Shadow.gameObject.SetActive(on);
                if (v.Hit != null) v.Hit.gameObject.SetActive(on);
            }
            UpdateRelicFrameGeometry();
        }

        private void RefreshStatus()
        {
            if (_statusText != null)
            {
                string s = Loc.T("room.status", TideRoomState.PlacedCount, TideRoomState.TankCount, TideRoomState.TankCapacity);
                if (SpiritFish.IsBuffActive)
                    s += "    " + Loc.T("spirit.status", SpiritFish.BuffDaysLeft);
                if (_statusText.text != s) _statusText.text = s;
            }
        }

        private static int StableSeed(string uid, int salt)
        {
            unchecked
            {
                int h = (int)2166136261u ^ (salt * 16777619);
                if (!string.IsNullOrEmpty(uid))
                    for (int i = 0; i < uid.Length; i++) h = (h ^ uid[i]) * 16777619;
                h ^= h >> 13; h *= 1274126177; h ^= h >> 16;
                return h & 0x7fffffff;
            }
        }

        private void RefreshFishViews()
        {
            _fishDirty = false;
            if (_fishLayer == null) return;
            for (int i = 0; i < _fishViews.Count; i++)
            {
                if (_fishViews[i].Rt != null) Destroy(_fishViews[i].Rt.gameObject);
                if (_fishViews[i].Glow != null) Destroy(_fishViews[i].Glow.gameObject);
            }
            _fishViews.Clear();

            IReadOnlyList<TankFishEntry> list = TideRoomState.TankFish;
            float waterW = WaterX1 - WaterX0, waterH = WaterY1 - WaterY0;
            int placedOrdinal = 0;
            int totalFish = Mathf.Min(list.Count, 16);
            // 初始位置按「竖长网格」错开铺满鱼缸上半区，避免多条鱼同一帧生成在同一个小区域里。
            int gridCols = Mathf.Clamp(Mathf.RoundToInt(Mathf.Sqrt(Mathf.Max(1, totalFish) * (waterW / Mathf.Max(1f, waterH)) * 1.2f)), 2, 4);
            int gridRows = Mathf.Max(1, Mathf.CeilToInt(totalFish / (float)gridCols));

            for (int i = 0; i < list.Count && i < 16; i++)
            {
                TankFishEntry e = list[i];
                if (e == null) continue;
                // 弯曲 / L 形鱼（鳟鱼、红点鲑、黑嘴三文鱼、蜥蜴鱼等）改用已拉直的水平游动贴图，其余鱼裁掉透明留白。
                Sprite sp = TideRoomState.ResolveTankDisplaySprite(e);
                if (sp == null) continue;

                // v3.11.18：按鱼种查姿态配置——长条鳗形/龙鱼/帆蜥鱼走蛇形全身波动；头朝向按源图配置，
                // 不再一律当成头朝左，避免尖牙鱼、缥缈蛟鱼等倒着游。TankFish/ 专用拉直图统一头朝左。
                FishRecord fishRec = DredgeFishingMod.FindFishRecord(e.id);
                string fishKey = fishRec != null
                    ? fishRec.Sprite
                    : (!string.IsNullOrEmpty(e.spritePath) && e.spritePath != "unknown" ? e.spritePath : e.id);
                bool snakeFish = TankFishProfiles.IsSnake(fishKey);
                bool sourceHeadRight = !TankFishProfiles.HasTankOverride(fishKey) && TankFishProfiles.SourceFacesRight(fishKey);

                float aspect = sp.rect.height > 0.1f ? sp.rect.width / sp.rect.height : 2.2f;
                float h = 35f + (i % 4) * 3.0f;        // 35~44 设计像素：16 条鱼同缸时也有足够游动空间
                float w = h * aspect;
                if (aspect > 2.6f)
                {
                    // v3.11.42：梭子鱼、雀鳝、鳗等细长梭形鱼不再被 96 宽度上限压成小细条，
                    // 按长宽比把宽度放宽到 102~132 设计像素（梭子鱼约 126×30，长鳍鳗 132×20），
                    // 让它们在鱼缸里和其他鱼有相近的视觉份量；细长鱼越高（aspect 越大）越宽一点。
                    float t = Mathf.InverseLerp(2.6f, 4.6f, aspect);
                    w = Mathf.Lerp(102f, 132f, t) + ((i % 3) - 1) * 2.5f;
                    h = w / Mathf.Max(0.2f, aspect);
                }
                else
                {
                    if (w > 96f) { w = 96f; h = w / Mathf.Max(0.2f, aspect); }
                    if (w < 24f) { w = 24f; h = Mathf.Min(62f, w / Mathf.Max(0.2f, aspect)); }
                }
                // v3.11.42：喂食养大的视觉体型（基准尺寸保持 1.0，显示时用 localScale 乘 Grow，方便做平滑长大动画）
                float baseW = w, baseH = h;
                float grow0 = TideRoomState.VisualGrow(e);
                float drawnW = baseW * grow0, drawnH = baseH * grow0;

                // 灵鱼附魔微光：被附魔的鱼常驻柔光（品质金 / 体重橙 / 体长青 / 价值紫）
                Image glow = null;
                Color glowColor = Color.white;
                if (e.enchant > 0 && _spSpiritGlow != null)
                {
                    RectTransform grt = Node(_fishLayer, "FishGlow_" + i, 1024f, 576f, baseW * 2.15f, baseH * 2.6f);
                    glow = grt.gameObject.AddComponent<Image>();
                    glow.sprite = _spSpiritGlow;
                    glow.raycastTarget = false;
                    glow.preserveAspect = false;
                    switch (e.enchant)
                    {
                        case 1: glowColor = new Color(1f, 0.84f, 0.42f, 0.85f); break;
                        case 2: glowColor = new Color(1f, 0.58f, 0.34f, 0.80f); break;
                        case 3: glowColor = new Color(0.42f, 0.96f, 0.86f, 0.80f); break;
                        default: glowColor = new Color(0.86f, 0.62f, 1f, 0.85f); break;
                    }
                    glow.color = glowColor;
                }

                // 用和科技鱼箱同一套游动图形（FishGraphic + BodyWave）：身体/尾巴实时波动，不再是静态死鱼贴图。
                GameObject fgo = new GameObject("Fish_" + i, typeof(RectTransform), typeof(CanvasRenderer), typeof(FishGraphic));
                RectTransform rt = fgo.GetComponent<RectTransform>();
                rt.SetParent(_fishLayer, false);
                rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
                rt.pivot = new Vector2(0.5f, 0.5f);
                rt.sizeDelta = new Vector2(baseW, baseH);
                FishGraphic fg = fgo.GetComponent<FishGraphic>();
                fg.Source = sp;
                fg.SourceHeadFacesRight = sourceHeadRight;
                fg.Swimming = true;
                fg.Family = 0;
                fg.ElongatedEel = snakeFish;
                fg.raycastTarget = false;
                fg.color = new Color(0.98f, 1f, 1f, 0.98f);

                int slot = i;
                int seed = StableSeed(e.uid, slot + 1);
                float r1 = (seed % 1000) / 1000f;
                float r2 = ((seed / 1000) % 1000) / 1000f;
                // 分层网格 + 小幅抖动：同时入缸的多条鱼从第一帧起就分散在不同高度/水平位置。
                int gcol = placedOrdinal % gridCols;
                int grow = placedOrdinal / gridCols;
                placedOrdinal++;
                float cu = Mathf.Clamp01((gcol + 0.5f + (r1 - 0.5f) * 0.80f) / gridCols);
                float cv = Mathf.Clamp01((grow + 0.5f + (r2 - 0.5f) * 0.74f) / gridRows);
                float marginX = Mathf.Min(waterW * 0.24f, drawnW * 0.56f + 8f);
                float marginY = Mathf.Min(waterH * 0.13f, drawnH * 0.56f + 8f);
                // 垂直方向只落在鱼缸上半区（离缸底 26%~88%），给底部水草/珊瑚/小宝箱留出空间。
                float initX = Mathf.Clamp(Mathf.Lerp(marginX, waterW - marginX, cu), marginX, waterW - marginX);
                float initY = Mathf.Clamp(Mathf.Lerp(waterH * 0.26f, waterH * 0.88f, cv),
                    Mathf.Max(marginY, waterH * 0.24f), waterH - marginY);
                Swimmer motion = new Swimmer(seed, initX, initY);
                float speed = 17f + (slot % 5) * 2.6f;   // 17~27 设计像素/秒，接近科技鱼箱的活跃巡游速度
                if (snakeFish) speed *= 0.78f;            // 长条蛇形鱼慢一点
                else if (aspect < 1.1f) speed *= 0.84f;   // 圆身/水母略慢
                motion.Speed = speed;
                // 让速度立即生效，而不是从构造函数默认的 12 慢慢加速（否则刚打开鱼缸像没睡醒）。
                float dir0 = motion.VX < 0.0 ? -1f : 1f;
                motion.VX = dir0 * speed * 0.55;

                FishView fv = new FishView();
                fv.Entry = e;
                fv.Graphic = fg;
                fv.Glow = glow;
                fv.GlowColor = glowColor;
                fv.Rt = rt;
                fv.Motion = motion;
                fv.BodyW = drawnW;
                fv.BodyH = drawnH;
                fv.BaseW = baseW;
                fv.BaseH = baseH;
                fv.Grow = grow0;
                fv.GrowTarget = grow0;
                fv.Eel = snakeFish;
                fv.Phase = (slot * 0.6180339f % 1f) * 6.283f;
                fv.Seed = (slot * 0.381966f % 1f) * 6.283f;
                fv.SchoolKey = NormalizeSpeciesKey(e.id);
                fv.Facing = motion.VX < 0.0 ? -1f : 1f;
                _fishViews.Add(fv);
                UpdateFish(fv, 0f, Time.unscaledTime, true);
            }
            // v3.11.49 领地鱼群：按鱼种划分领地并分配同种鱼群里的位置。
            RebuildTerritories();
            // 入缸第一帧前先做多轮柔性松弛，把初始网格里仍互相贴近的鱼推开并同步到画面，
            // 避免刚打开鱼缸时先挤成一团再慢慢散开。
            RelaxFishLayout();
        }

        private static string NormalizeSpeciesKey(string id)
        {
            if (string.IsNullOrEmpty(id)) return "";
            int ab = id.LastIndexOf("_ab_", StringComparison.Ordinal);
            if (ab > 0 && ab + 4 < id.Length)
            {
                bool digits = true;
                for (int i = ab + 4; i < id.Length; i++)
                {
                    if (id[i] < '0' || id[i] > '9') { digits = false; break; }
                }
                if (digits) return id.Substring(0, ab);
            }
            return id;
        }

        private static int StableTerritoryHash(string value)
        {
            unchecked
            {
                int h = 17;
                if (!string.IsNullOrEmpty(value))
                {
                    for (int i = 0; i < value.Length; i++) h = h * 31 + value[i];
                }
                return h & 0x7fffffff;
            }
        }

        // 同种鱼共用一个缓慢巡游的鱼群锚点并围着锚点成群；不同鱼种各占一块互不重叠的领地。
        private void RebuildTerritories()
        {
            float waterW = WaterX1 - WaterX0, waterH = WaterY1 - WaterY0;
            if (_fishViews.Count == 0 || waterW <= 1f || waterH <= 1f)
            {
                _territories.Clear();
                return;
            }
            Dictionary<string, List<FishView>> bySpecies = new Dictionary<string, List<FishView>>(StringComparer.Ordinal);
            for (int i = 0; i < _fishViews.Count; i++)
            {
                FishView f = _fishViews[i];
                if (f == null) continue;
                string key = string.IsNullOrEmpty(f.SchoolKey) ? "?" : f.SchoolKey;
                if (!bySpecies.TryGetValue(key, out List<FishView> list))
                {
                    list = new List<FishView>();
                    bySpecies[key] = list;
                }
                list.Add(f);
            }
            if (bySpecies.Count == 0)
            {
                _territories.Clear();
                return;
            }
            List<string> keys = new List<string>(bySpecies.Keys);
            keys.Sort(StringComparer.Ordinal);
            TerritoryLayout.Compute(keys.Count, 2.0, 3.0, waterW - 2.0, waterH - 3.0, _territoryZones);
            Dictionary<string, SchoolTerritory> next = new Dictionary<string, SchoolTerritory>(StringComparer.Ordinal);
            for (int i = 0; i < keys.Count; i++)
            {
                string key = keys[i];
                double[] z = _territoryZones[i];
                _territories.TryGetValue(key, out SchoolTerritory t);
                if (t == null || !t.SameRect(z[0], z[1], z[2], z[3]))
                {
                    if (t == null) t = new SchoolTerritory();
                    t.Configure(key, z[0], z[1], z[2], z[3], StableTerritoryHash(key));
                }
                next[key] = t;
            }
            _territories.Clear();
            foreach (KeyValuePair<string, SchoolTerritory> kv in next) _territories[kv.Key] = kv.Value;
            for (int i = 0; i < keys.Count; i++)
            {
                string key = keys[i];
                List<FishView> list = bySpecies[key];
                list.Sort((a, b) => a.Seed.CompareTo(b.Seed));
                SchoolTerritory territory = _territories[key];
                for (int slot = 0; slot < list.Count; slot++)
                {
                    list[slot].Territory = territory;
                    list[slot].SchoolSlot = slot;
                    list[slot].SchoolCount = list.Count;
                }
            }
        }

        private void TickTerritories(float dt)
        {
            if (dt <= 0f || _territories.Count == 0) return;
            foreach (SchoolTerritory t in _territories.Values)
            {
                t.Tick(dt, Math.Max(3.0, t.Width * 0.035));
            }
        }

        /// <summary>
        /// 鱼与鱼之间的柔性避让：把每条鱼视作水平椭圆，重叠时沿椭圆法线平稳推开并限位在缸内。
        /// 只修正位置（不累加速度），不会抖动；半径按精灵包围盒的 0.34/0.36 取值，允许尾鳍轻微交叠但身体保持舒适间距。
        /// </summary>
        private void SeparateFish(float dt)
        {
            float step = Mathf.Clamp(dt, 0f, 0.05f);
            if (step <= 0f) return;
            ResolveFishOverlaps(step);
            ClampFishToTank();
        }

        // 初始布局松弛：入缸前连续迭代几十次，把重叠的初始位置摊开。
        private void RelaxFishLayout()
        {
            if (_fishViews.Count < 2) { ClampFishToTank(); return; }
            for (int it = 0; it < 36; it++) ResolveFishOverlaps(0.016f);
            ClampFishToTank();
            if (_foodLayer != null) _foodLayer.SetAsLastSibling();
        }

        private void ResolveFishOverlaps(float step)
        {
            int n = _fishViews.Count;
            for (int i = 0; i < n; i++)
            {
                FishView a = _fishViews[i];
                if (a == null || a.Motion == null) continue;
                for (int j = i + 1; j < n; j++)
                {
                    FishView b = _fishViews[j];
                    if (b == null || b.Motion == null) continue;
                    float dx = (float)(b.Motion.X - a.Motion.X);
                    float dy = (float)(b.Motion.Y - a.Motion.Y);
                    float rx = (a.BodyW + b.BodyW) * 0.34f + 2f;
                    float ry = (a.BodyH + b.BodyH) * 0.36f + 2f;
                    float nx = dx / rx, ny = dy / ry;
                    float d2 = nx * nx + ny * ny;
                    if (d2 >= 1f) continue;
                    float d = Mathf.Sqrt(d2);
                    float overlap = 1f - d;
                    float gx, gy;
                    if (d < 0.001f)
                    {
                        gx = ((i + j) % 2 == 0) ? 1f : -1f;
                        gy = ((i + j) % 3 == 0) ? 0.35f : -0.35f;
                    }
                    else
                    {
                        gx = nx / rx;
                        gy = ny / ry;
                    }
                    float gl = Mathf.Sqrt(gx * gx + gy * gy);
                    if (gl < 1e-5f) { gx = 1f; gy = 0f; gl = 1f; }
                    gx /= gl; gy /= gl;
                    // 分离速度约 26px/s * overlap，单帧最多 1.8px；平滑不过冲。
                    float push = Mathf.Min(1.8f, overlap * (26f * step + 0.05f));
                    a.Motion.X -= gx * push;
                    a.Motion.Y -= gy * push;
                    b.Motion.X += gx * push;
                    b.Motion.Y += gy * push;
                }
            }
        }

        // v3.13.2：计算本种鱼领地内的安全活动矩形（留出鱼半身 + 6px，和在领地内的步进边界一致）。
        private static void TerritoryBounds(FishView f, float waterW, float waterH,
            out double left, out double right, out double bottom, out double top)
        {
            double halfW = Math.Min(waterW * 0.5, f.BodyW * 0.5 + 6.0);
            double halfH = Math.Min(waterH * 0.5, f.BodyH * 0.5 + 6.0);
            left = f.Territory.X0 + halfW;
            right = f.Territory.X1 - halfW;
            if (right < left) { double c = (f.Territory.X0 + f.Territory.X1) * 0.5; left = right = c; }
            double tankMinX = Math.Min(waterW * 0.5, halfW);
            left = Math.Max(left, tankMinX);
            right = Math.Min(right, waterW - tankMinX);
            if (right < left) { double c = (left + right) * 0.5; left = right = c; }

            bottom = f.Territory.Y0 + halfH;
            top = f.Territory.Y1 - halfH;
            if (top < bottom) { double c = (f.Territory.Y0 + f.Territory.Y1) * 0.5; bottom = top = c; }
            double tankMinY = Math.Min(waterH * 0.5, halfH);
            bottom = Math.Max(bottom, tankMinY);
            top = Math.Min(top, waterH - tankMinY);
            if (top < bottom) { double c = (bottom + top) * 0.5; bottom = top = c; }
        }

        private static bool IsOutsideTerritory(FishView f, float waterW, float waterH)
        {
            if (f == null || f.Territory == null || f.Motion == null) return false;
            TerritoryBounds(f, waterW, waterH, out double left, out double right, out double bottom, out double top);
            const double tol = 0.75;
            return f.Motion.X < left - tol || f.Motion.X > right + tol
                || f.Motion.Y < bottom - tol || f.Motion.Y > top + tol;
        }

        private void ClampFishToTank()
        {
            float waterW = WaterX1 - WaterX0, waterH = WaterY1 - WaterY0;
            for (int i = 0; i < _fishViews.Count; i++)
            {
                FishView f = _fishViews[i];
                if (f == null || f.Motion == null || f.Rt == null) continue;
                // 留 2px 玻璃边距，和 Swimmer.Step 的边界保持一致。
                // v3.13.2：这里不再把鱼硬钳回领地矩形（之前会在吃完鱼食、Chasing 变 false 的瞬间
                // 把还在领地外的鱼直接瞬移回原位）；领地返回统一由 UpdateFish 的平滑返航处理。
                float mX = Mathf.Min(waterW * 0.5f, f.BodyW * 0.5f + 8f);
                float mY = Mathf.Min(waterH * 0.5f, f.BodyH * 0.5f + 8f);
                f.Motion.X = Math.Max((double)mX, Math.Min((double)(waterW - mX), f.Motion.X));
                f.Motion.Y = Math.Max((double)mY, Math.Min((double)(waterH - mY), f.Motion.Y));
                Vector2 pos = new Vector2((float)f.Motion.X - waterW * 0.5f, (float)f.Motion.Y - waterH * 0.5f);
                f.Rt.anchoredPosition = pos;
                if (f.Glow != null) f.Glow.rectTransform.anchoredPosition = pos;
            }
        }

        private void UpdateFish(FishView f, float dt, float now, bool initial = false)
        {
            if (f == null || f.Rt == null || f.Motion == null) return;
            float step = Mathf.Clamp(dt, 0f, 0.1f);
            float waterW = WaterX1 - WaterX0, waterH = WaterY1 - WaterY0;
            float halfW = waterW * 0.5f, halfH = waterH * 0.5f;
            if (!initial && step > 0f)
            {
                f.EatPause = Mathf.Max(0f, f.EatPause - step);
                // v3.11.40：有鱼食且今天还没吃满 2 次时，自行加速抢食（覆盖平时的随机巡游）
                bool chasing = UpdateFishFeeding(f, step, waterW, waterH, now);
                f.Chasing = chasing;
                if (!chasing)
                {
                    if (f.Territory != null)
                    {
                        // v3.13.2：吃完鱼食 / 追食结束若已游出本种领地，先平滑游回去，
                        // 不再立刻 StepTerritory 硬钳位或让 ClampFishToTank 拽回原位。
                        if (IsOutsideTerritory(f, waterW, waterH))
                        {
                            f.Returning = true;
                            TerritoryBounds(f, waterW, waterH, out double left, out double right, out double bottom, out double top);
                            double hx = Math.Max(left, Math.Min(right, f.Motion.X));
                            double hy = Math.Max(bottom, Math.Min(top, f.Motion.Y));
                            f.Motion.StepToward(step, waterW, waterH, f.BodyW + 12f, f.BodyH + 12f, hx, hy, 0.9);
                        }
                        else
                        {
                            f.Returning = false;
                            // v3.11.49 领地鱼群：平时只在自己的领地内跟着同种鱼群游动。
                            f.Territory.TargetFor(f.SchoolSlot, f.SchoolCount, out double tx, out double ty);
                            f.Motion.StepTerritory(step, waterW, waterH, f.BodyW + 12f, f.BodyH + 12f,
                                f.Territory.X0, f.Territory.Y0, f.Territory.X1, f.Territory.Y1,
                                tx, ty, f.Territory.AnchorVX, f.Territory.AnchorVY);
                        }
                    }
                    else
                    {
                        f.Returning = false;
                        f.Motion.Step(step, waterW, waterH, f.BodyW + 12f, f.BodyH + 12f);
                    }
                }
            }

            float x = (float)f.Motion.X - halfW;
            float y = (float)f.Motion.Y - halfH;
            f.Rt.anchoredPosition = new Vector2(x, y);

            float vx = (float)f.Motion.VX;
            float vy = (float)f.Motion.VY;
            float dir = vx < -0.08f ? -1f : (vx > 0.08f ? 1f : f.Facing);
            if (dir != f.Facing) { f.Facing = dir; f.Turn = 1f; }
            f.Turn = Mathf.Max(0f, f.Turn - step * 1.6f);

            // v3.11.42：喂食后的视觉成长——平滑逼近目标倍率（约半秒长到新尺寸），并带一次轻微「鼓一下」的弹性
            if (f.GrowTarget < 1f) f.GrowTarget = 1f;
            if (f.Grow < 1f) f.Grow = f.GrowTarget;
            if (step > 0f && f.Grow < f.GrowTarget)
            {
                f.Grow = Mathf.Lerp(f.Grow, f.GrowTarget, 1f - Mathf.Exp(-4.6f * step));
                if (f.GrowTarget - f.Grow < 0.0015f) f.Grow = f.GrowTarget;
                f.BodyW = f.BaseW * f.Grow;
                f.BodyH = f.BaseH * f.Grow;
            }
            f.GrowBounce = Mathf.Max(0f, f.GrowBounce - step * 1.75f);
            float visScale = f.Grow * (1f + 0.055f * Mathf.Sin(f.GrowBounce * Mathf.PI));

            float tilt = Mathf.Clamp(vy * 0.55f, -4.5f, 4.5f) * f.Facing;
            f.Rt.localScale = new Vector3(f.Facing * visScale, visScale, 1f);
            f.Rt.localRotation = Quaternion.Euler(0f, 0f, tilt);

            float act = 0.68f + 0.32f * Mathf.Clamp01(Mathf.Abs(vx) / 16f);
            float rate = (f.Eel ? 4.6f : 6.6f) + 1.5f * act + f.Turn * 3.5f;
            f.Phase += step * rate;
            if (f.Phase > 628.3185f) f.Phase -= 628.3185f;

            if (f.Graphic != null)
            {
                f.Graphic.Swimming = true;
                f.Graphic.Activity = act;
                f.Graphic.Turn = f.Turn;
                f.Graphic.Phase = f.Phase + f.Seed;
                f.Graphic.color = new Color(0.98f, 1f, 1f, 0.98f);
                f.Graphic.SetVerticesDirty();
            }

            if (f.Glow != null)
            {
                RectTransform grt = f.Glow.rectTransform;
                grt.anchoredPosition = f.Rt.anchoredPosition;
                float pulse = 0.62f + 0.26f * Mathf.Sin(now * 2.2f + f.Seed);
                Color gc = f.GlowColor;
                gc.a = pulse;
                f.Glow.color = gc;
                float gs = 0.94f + 0.10f * Mathf.Sin(now * 1.7f + f.Seed * 1.7f);
                grt.localScale = new Vector3(gs * visScale, gs * visScale, 1f);
            }
        }

        // ------------------------------------------------------------------ update loop

        private void Update()
        {
            try
            {
                float dt = Time.unscaledDeltaTime;
                float now = Time.unscaledTime;

                // 鱼缸水体：焦散流光 / 水面波光 / 气泡 全部逐帧平滑驱动
                UpdateTankWater(dt, now);

                UpdateSpiritState();
                if (_fishDirty) RefreshFishViews();
                UpdateFishFood(dt, now);
                if (_fishViews.Count > 0) TickTerritories(dt);
                for (int i = 0; i < _fishViews.Count; i++) UpdateFish(_fishViews[i], dt, now);
                if (_fishViews.Count > 1) SeparateFish(dt);
                UpdateGrowFloats(dt);
                UpdateSpiritVisuals(now);

                // Toast
                if (_toastGroup != null)
                {
                    float left = _toastUntil - now;
                    if (left <= 0f)
                    {
                        if (_toastGroup.alpha != 0f) _toastGroup.alpha = 0f;
                    }
                    else _toastGroup.alpha = Mathf.Clamp01(left / 0.35f);
                }

                Vector2 mouse = Input.mousePosition;
                bool down = Input.GetMouseButtonDown(0);
                bool downR = Input.GetMouseButtonDown(1);
                bool held = Input.GetMouseButton(0);
                bool up = Input.GetMouseButtonUp(0);

                if (Input.GetKeyDown(KeyCode.Escape))
                {
                    if (_confirmRoot != null) CloseRetrieveConfirm();
                    else if (_modalOpen)
                    {
                        if (_relicChestOpen) CloseRelicChestModal();
                        else CloseFishModal();
                    }
                    else if (!string.IsNullOrEmpty(_selectedRelicKind)) ClearRelicSelection();
                    else { Close(); return; }
                    return;
                }

                if (_confirmRoot != null)
                {
                    UpdateRetrieveConfirm(mouse, down);
                    return;
                }

                if (_modalOpen)
                {
                    if (_relicChestOpen) UpdateRelicChestModal(mouse, down);
                    else UpdateModal(mouse, down);
                    return;
                }

                // 顶部返回按钮悬停
                bool backHover = _backRect != null && RectTransformUtility.RectangleContainsScreenPoint(_backRect, mouse, null);
                if (backHover != _backHover && _backBg != null)
                {
                    _backHover = backHover;
                    _backBg.sprite = _backHover ? _spBtnHover : _spBtn;
                }

                // 顶部「放入遗物」按钮悬停
                UpdatePutRelicHover(mouse);

                // 鱼缸顶部「喂食」按钮悬停
                bool feedHover = _feedBtnRect != null && RectTransformUtility.RectangleContainsScreenPoint(_feedBtnRect, mouse, null);
                if (feedHover != _feedBtnHover && _feedBtnBg != null)
                {
                    _feedBtnHover = feedHover;
                    _feedBtnBg.sprite = feedHover ? _spBtnHover : _spBtn;
                }

                // 正在长按拖动 / 拖角缩放：先处理它并拦截本帧的其它输入
                if (HandleRelicDragOrResize(mouse, held, up, now)) return;

                // 已摆放遗物 / 鱼缸悬停检测（重叠时优先最上层的遗物）
                SlotView hoverRelic = FindPlacedRelicAt(mouse);
                int hoverSlot = -1;
                if (hoverRelic != null) hoverSlot = _slots.IndexOf(hoverRelic);
                bool tankHover = _tankHit != null && RectTransformUtility.RectangleContainsScreenPoint(_tankHit, mouse, null);
                bool spiritHover = _spiritFishRt != null && _spiritFishRt.gameObject.activeSelf
                    && RectTransformUtility.ScreenPointToLocalPointInRectangle(_fishLayer, mouse, null, out Vector2 localMouse)
                    && Mathf.Abs(localMouse.x - _spiritFishRt.anchoredPosition.x) <= 57f
                    && Mathf.Abs(localMouse.y - _spiritFishRt.anchoredPosition.y) <= 41f;

                int handleHover;
                bool flipHover;
                bool overRelicControl = UpdateRelicFrameHover(mouse, out handleHover, out flipHover);
                if (!overRelicControl) UpdateRoomHover(hoverSlot, tankHover && hoverSlot < 0, mouse, now);
                else UpdateRoomHoverClear();

                if (down)
                {
                    if (spiritHover)
                    {
                        PlayClick();
                        if (SpiritFish.Collect())
                        {
                            _spiritFishRt.gameObject.SetActive(false);
                            _spiritHint.gameObject.SetActive(false);
                            try { SpiritNotice.Show(_spSpiritFish); }
                            catch { ShowToast(Loc.T("spirit.collected")); }
                            _fishDirty = true;
                            _lastSpiritState = "";
                            RefreshStatus();
                        }
                        return;
                    }
                    if (backHover)
                    {
                        ClearRelicSelection();
                        PlayClick();
                        Close();
                        return;
                    }
                    if (_putRelicHover)
                    {
                        PlayClick();
                        OpenRelicChest();
                        return;
                    }
                    if (feedHover)
                    {
                        PlayClick();
                        DropFishFood();
                        return;
                    }
                    if (flipHover)
                    {
                        FlipSelectedRelic();
                        return;
                    }
                    if (handleHover >= 0)
                    {
                        BeginRelicResize(handleHover, mouse);
                        return;
                    }
                    if (hoverRelic != null)
                    {
                        BeginRelicPress(hoverRelic, mouse, now);
                        return;
                    }
                    if (tankHover)
                    {
                        ClearRelicSelection();
                        PlayClick();
                        OpenFishModal(0);
                        return;
                    }
                    ClearRelicSelection();
                    return;
                }

                if (downR && hoverRelic != null && !overRelicControl)
                {
                    PlayClick();
                    OpenRetrieveConfirm(hoverRelic.Spec.Kind);
                    return;
                }
            }
            catch (Exception e)
            {
                Debug.LogWarning("[DredgeFishing] tide room update failed: " + e.Message);
            }
        }

        private void UpdateSpiritState()
        {
            try
            {
                // 拉帘后若提灯已入位：掷当天 35% 的灵鱼出现概率（每天只掷一次）。
                SpiritFish.EnsureRolled();
                TankFishEntry target; int boost;
                if (SpiritFish.ProcessExpiry(out target, out boost) && target != null)
                {
                    _fishDirty = true;
                    string nm = TideRoomState.FishDisplayName(target);
                    string msg = Loc.T("spirit.enchantDone", nm, SpiritFish.BoostName(boost));
                    ShowToast(msg);
                    try { StoreUIManager.Instance.Notify(msg); } catch { }
                }
                string key = (SpiritFish.HasPresentToday ? "p" : "") + (SpiritFish.IsBuffActive ? ("b" + SpiritFish.BuffDaysLeft) : "");
                if (key != _lastSpiritState)
                {
                    _lastSpiritState = key;
                    RefreshStatus();
                }
                bool buff = SpiritFish.IsBuffActive;
                if (_tankAura != null && _tankAura.gameObject.activeSelf != buff) _tankAura.gameObject.SetActive(buff);
                bool present = SpiritFish.HasPresentToday;
                if (_spiritFishRt != null && _spiritFishRt.gameObject.activeSelf != present) _spiritFishRt.gameObject.SetActive(present);
                if (_spiritHint != null && _spiritHint.gameObject.activeSelf != present) _spiritHint.gameObject.SetActive(present);
                for (int i = 0; i < _sparkles.Count; i++)
                {
                    if (_sparkles[i] != null && _sparkles[i].gameObject.activeSelf != buff)
                        _sparkles[i].gameObject.SetActive(buff);
                }
            }
            catch (Exception e)
            {
                Debug.LogWarning("[DredgeFishing] spirit state update failed: " + e.Message);
            }
        }

        private void UpdateSpiritVisuals(float now)
        {
            // 鱼缸灵光呼吸 + 微粒漂浮
            if (_tankAura != null && _tankAura.gameObject.activeSelf)
            {
                float a = 0.34f + 0.14f * Mathf.Sin(now * 1.5f);
                _tankAura.color = new Color(0.55f, 0.95f, 1f, a);
                float s = 0.98f + 0.03f * Mathf.Sin(now * 1.1f);
                _tankAura.rectTransform.localScale = new Vector3(s, s, 1f);
            }
            for (int i = 0; i < _sparkles.Count; i++)
            {
                Image sp = _sparkles[i];
                if (sp == null || !sp.gameObject.activeSelf) continue;
                float t = now * (0.55f + i * 0.11f) + i * 1.9f;
                float cx = 1022f + Mathf.Sin(t * 0.9f) * 190f;
                float cy = 540f + Mathf.Sin(t * 0.63f + i) * 300f;
                sp.rectTransform.anchoredPosition = new Vector2(cx - DesignW * 0.5f, DesignH * 0.5f - cy);
                float a = 0.35f + 0.55f * (0.5f + 0.5f * Mathf.Sin(t * 2.3f));
                sp.color = new Color(0.82f, 1f, 0.98f, a);
                float sz = 18f + 12f * (0.5f + 0.5f * Mathf.Sin(t * 1.7f));
                sp.rectTransform.sizeDelta = new Vector2(sz, sz);
            }

            // 灵鱼在鱼缸里悠闲游动
            if (_spiritFishRt != null && _spiritFishRt.gameObject.activeSelf)
            {
                // Stay inside the glass, above the bottom rocks. Slow down and turn edge-on near each end.
                float phase = now * .52f;
                float vx = Mathf.Cos(phase);
                float safeX = Mathf.Max(0f, _waterW * .5f - _spiritFishRt.rect.width * .5f - 22f);
                float safeY = Mathf.Max(0f, _waterH * .5f - _spiritFishRt.rect.height * .5f - 90f);
                float sx = Mathf.Sin(phase) * safeX;
                float sy = 17f + safeY * (.81f * Mathf.Sin(now * .32f + .8f) + .14f * Mathf.Sin(phase * 2f));
                _spiritFishRt.anchoredPosition = new Vector2(sx, sy);
                _spiritFishRt.SetAsLastSibling();
                float turn = Mathf.Clamp(vx * 4f, -1f, 1f);
                float fx = -turn * (1.5f - .5f * turn * turn);
                _spiritFishRt.localScale = new Vector3(fx, 1f, 1f);
                _spiritFishRt.localRotation = Quaternion.Euler(0f, 0f, -fx * 10f * Mathf.Cos(now * .32f + .8f));
                if (_spiritFishImg != null)
                {
                    float a = 0.80f + 0.20f * Mathf.Sin(now * 2.6f);
                    _spiritFishImg.color = new Color(1f, 1f, 1f, a);
                }
                if (_spiritHint != null)
                {
                    float wx = (WaterX0 + WaterX1) * 0.5f + Mathf.Clamp(sx, -55f, 55f);
                    float wy = (WaterY0 + WaterY1) * 0.5f - sy - 58f;
                    _spiritHint.rectTransform.anchoredPosition = new Vector2(wx - DesignW * 0.5f, DesignH * 0.5f - wy);
                    float ha = 0.72f + 0.28f * Mathf.Sin(now * 2.2f);
                    _spiritHint.color = new Color(0.76f, 1f, 0.96f, ha);
                }
            }
        }

        private void UpdateRoomHover(int hoverSlot, bool tankHover, Vector2 mouse, float now)
        {
            bool showTip = false;
            bool tipFish = false;
            string tipTitle = "", tipDesc = "";
            _hoverFishView = null;

            if (hoverSlot >= 0)
            {
                SlotView v = _slots[hoverSlot];
                bool placed = TideRoomState.IsPlaced(v.Spec.Kind);
                if (placed)
                {
                    showTip = true;
                    tipTitle = v.Def != null ? v.Def.Name : v.Spec.Kind;
                    string effect = Loc.T("room.effect." + v.Spec.Kind);
                    string hint = Loc.T("room.relicHint");
                    tipDesc = effect + "\n\n" + hint;

                    if (_slotHl != null)
                    {
                        if (_selectedRelicKind == v.Spec.Kind)
                        {
                            if (_slotHl.gameObject.activeSelf) _slotHl.gameObject.SetActive(false);
                        }
                        else
                        {
                            float w = v.Spec.W * v.Scale, h = v.Spec.H * v.Scale;
                            _slotHl.sizeDelta = new Vector2(w + 18f, h + 18f);
                            _slotHl.anchoredPosition = new Vector2(v.Cx - DesignW * 0.5f, DesignH * 0.5f - v.Cy);
                            if (!_slotHl.gameObject.activeSelf) _slotHl.gameObject.SetActive(true);
                        }
                    }
                }
                else if (_slotHl != null && _slotHl.gameObject.activeSelf)
                {
                    _slotHl.gameObject.SetActive(false);
                }
            }
            else if (_slotHl != null && _slotHl.gameObject.activeSelf)
            {
                _slotHl.gameObject.SetActive(false);
            }

            if (showTip && _slotHl != null && hoverSlot >= 0)
            {
                // 柜内格子大，高亮框不宜盖住玻璃门把手；保持在展位附近即可
            }

            if (tankHover && hoverSlot < 0)
            {
                // v3.11.29：鼠标移到鱼缸里的鱼身上 → 显示这条鱼的详细属性；空白水域保持鱼缸通用提示
                FishView hitFish = FindFishUnderMouse(mouse);
                if (hitFish != null && hitFish.Entry != null)
                {
                    _hoverFishView = hitFish;
                    showTip = true;
                    tipFish = true;
                    tipTitle = TideRoomState.FishDisplayName(hitFish.Entry);
                    tipDesc = FishHoverInfo.FromTankEntry(hitFish.Entry);
                }
                else
                {
                    showTip = true;
                    tipTitle = Loc.T("room.tankName");
                    tipDesc = Loc.T("room.tankHint", TideRoomState.TankCount, TideRoomState.TankCapacity);
                }
            }

            if (showTip && _tooltipRoot != null)
            {
                if (!_tooltipRoot.gameObject.activeSelf) _tooltipRoot.gameObject.SetActive(true);
                LayoutTooltip(tipTitle, tipDesc, tipFish);
                PositionTooltip(mouse, now);
            }
            else if (_tooltipRoot != null && _tooltipRoot.gameObject.activeSelf)
            {
                _tooltipRoot.gameObject.SetActive(false);
            }
        }

        private void PositionTooltip(Vector2 mouse, float now)
        {
            Vector2 lp;
            if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(_roomRoot, mouse, null, out lp)) return;
            float dx = lp.x + DesignW * 0.5f;
            float dy = DesignH * 0.5f - lp.y;
            float tw = _tooltipRoot.sizeDelta.x, th = _tooltipRoot.sizeDelta.y;
            float left = dx + 24f;
            if (left + tw > DesignW - 18f) left = dx - 24f - tw;
            left = Mathf.Clamp(left, 18f, Mathf.Max(18f, DesignW - tw - 18f));
            float top = dy - 24f;
            top = Mathf.Clamp(top, 112f, Mathf.Max(112f, DesignH - th - 16f));
            _tooltipRoot.anchoredPosition = new Vector2(left - DesignW * 0.5f, DesignH * 0.5f - top);
        }

        private void OnSlotClicked(SlotView v)
        {
            if (v == null || v.Def == null) return;
            string kind = v.Spec.Kind;
            string name = v.Def.Name;
            string reason;
            if (TideRoomState.IsPlaced(kind))
            {
                if (TideRoomState.TryRetrieveTreasure(kind, out reason))
                {
                    PlayClick();
                    RefreshRelicViews();
                    RefreshStatus();
                    ShowToast(Loc.T("room.toast.retrieved", name));
                }
                else if (reason == "bagFull")
                {
                    ShowToast(Loc.T("room.toast.bagFull"));
                }
            }
            else if (TideRoomState.OwnsTreasure(kind))
            {
                if (TideRoomState.TryPlaceTreasure(kind, out reason))
                {
                    PlayClick();
                    RefreshRelicViews();
                    RefreshStatus();
                    ShowToast(Loc.T("room.toast.placed", name, Loc.T("room.effect." + kind)));
                }
            }
        }

        private void Close()
        {
            CloseIfAny();
        }

        private void ShowToast(string message)
        {
            if (_toastText == null || _toastGroup == null) return;
            _toastText.text = message ?? "";
            _toastUntil = Time.unscaledTime + 2.2f;
            _toastGroup.alpha = 1f;
        }

        private static void PlayClick()
        {
            try { if (AudioManager.Instance != null) AudioManager.Instance.Play2("click_vintage"); } catch { }
        }

        // v3.11.56：放鱼/取鱼成功后立即请求一次原版自动存档，避免玩家没等自动存档就直接退出导致鱼"消失"。
        private static void RequestRoomAutosave()
        {
            try { AutosaveHelper.BeginSave(); } catch { }
        }

        // ------------------------------------------------------------------ 鱼缸管理弹窗

        private void OpenFishModal(int tab)
        {
            _modalOpen = true;
            _fishTab = tab;
            _fishPage = 0;
            _ownedFish = TideRoomState.CollectOwnedFish();
            // 打开弹窗前收起房间悬停提示与高亮框，避免残留在遮罩下方。
            if (_tooltipRoot != null) _tooltipRoot.gameObject.SetActive(false);
            if (_slotHl != null) _slotHl.gameObject.SetActive(false);
            BuildFishModal();
        }

        private void CloseFishModal()
        {
            _modalOpen = false;
            _modalButtons.Clear();
            if (_modalRoot != null)
            {
                try { Destroy(_modalRoot.gameObject); } catch { }
            }
            _modalRoot = null;
            _modalPanel = null;
            _fishDirty = true;
            RefreshStatus();
        }

        private void BuildFishModal()
        {
            if (_modalRoot != null) { try { Destroy(_modalRoot.gameObject); } catch { } }
            _modalButtons.Clear();

            _modalRoot = Node(_roomRoot, "FishModal", 1024f, 576f, DesignW, DesignH);

            // 暗幕（点空白关闭）
            Image dim = MakeImage(_modalRoot, "Dim", 1024f, 576f, DesignW, DesignH, null, new Color(0f, 0f, 0f, 0.62f));
            dim.raycastTarget = true;

            _modalPanel = Node(_modalRoot, "Panel", 1024f, 576f, 980f, 860f);
            Image pbg = _modalPanel.gameObject.AddComponent<Image>();
            pbg.sprite = _spPanel; pbg.type = Image.Type.Sliced; pbg.raycastTarget = false;

            // 标题
            Text title = MakeText(_modalPanel, "Title", Loc.T("room.tankTitle", TideRoomState.TankCount, TideRoomState.TankCapacity),
                1024f, 205f, 760f, 48f, 36, new Color(1f, 0.92f, 0.74f, 1f), TextAnchor.MiddleCenter, true);
            AddShadow(title, new Color(0f, 0f, 0f, 0.8f), new Vector2(2f, -2f));

            // 关闭 X
            RectTransform closeRt = Node(_modalPanel, "Close", 1464f, 205f, 56f, 56f);
            Image closeBg = closeRt.gameObject.AddComponent<Image>();
            closeBg.sprite = _spBtn; closeBg.type = Image.Type.Sliced; closeBg.raycastTarget = false;
            Text closeT = MakeText(closeRt, "X", "×", 0f, 1f, 52f, 48f, 36, new Color(1f, 0.94f, 0.82f, 1f), TextAnchor.MiddleCenter, true, true);
            AddHitButton(closeRt, closeBg, _spBtn, _spBtnHover, closeT, () => { PlayClick(); CloseFishModal(); });

            // 页签
            int ownCount = _ownedFish != null ? _ownedFish.Count : 0;
            RectTransform tab0 = Node(_modalPanel, "TabAdd", 842f, 279f, 320f, 52f);
            Image tab0Bg = tab0.gameObject.AddComponent<Image>();
            tab0Bg.sprite = _fishTab == 0 ? _spTabActive : _spTab; tab0Bg.type = Image.Type.Sliced; tab0Bg.raycastTarget = false;
            Text tab0T = MakeText(tab0, "T", Loc.T("room.tabAdd", ownCount), 0f, 0f, 310f, 40f, 25,
                _fishTab == 0 ? new Color(1f, 0.94f, 0.78f, 1f) : new Color(0.82f, 0.88f, 0.94f, 1f), TextAnchor.MiddleCenter, _fishTab == 0, true);
            MakeBestFit(tab0T, 16, 25);
            AddHitButton(tab0, tab0Bg, _spTab, _spTabActive, tab0T, () =>
            {
                PlayClick();
                _fishTab = 0; _fishPage = 0; _ownedFish = TideRoomState.CollectOwnedFish(); BuildFishModal();
            });

            RectTransform tab1 = Node(_modalPanel, "TabTank", 1182f, 279f, 340f, 52f);
            Image tab1Bg = tab1.gameObject.AddComponent<Image>();
            tab1Bg.sprite = _fishTab == 1 ? _spTabActive : _spTab; tab1Bg.type = Image.Type.Sliced; tab1Bg.raycastTarget = false;
            Text tab1T = MakeText(tab1, "T", Loc.T("room.tabTank", TideRoomState.TankCount, TideRoomState.TankCapacity), 0f, 0f, 330f, 40f, 25,
                _fishTab == 1 ? new Color(1f, 0.94f, 0.78f, 1f) : new Color(0.82f, 0.88f, 0.94f, 1f), TextAnchor.MiddleCenter, _fishTab == 1, true);
            MakeBestFit(tab1T, 16, 25);
            AddHitButton(tab1, tab1Bg, _spTab, _spTabActive, tab1T, () =>
            {
                PlayClick();
                _fishTab = 1; _fishPage = 0; BuildFishModal();
            });

            // 列表区
            int total = _fishTab == 0 ? ownCount : TideRoomState.TankCount;
            int pages = Mathf.Max(1, (total + RowsPerPage - 1) / RowsPerPage);
            _fishPage = Mathf.Clamp(_fishPage, 0, pages - 1);

            float[] rowYs = { 388f, 500f, 612f, 724f, 836f };
            if (total == 0)
            {
                string hint = _fishTab == 0 ? Loc.T("room.noBagFish") : Loc.T("room.noTankFish");
                Text empty = MakeText(_modalPanel, "Empty", hint, 1024f, 600f, 760f, 50f, 27, new Color(0.72f, 0.79f, 0.86f, 1f), TextAnchor.MiddleCenter, false);
            }
            else
            {
                for (int i = 0; i < RowsPerPage; i++)
                {
                    int idx = _fishPage * RowsPerPage + i;
                    if (idx >= total) break;
                    float cy = rowYs[i];
                    BuildFishRow(cy, idx);
                }
            }

            // 翻页
            if (pages > 1)
            {
                RectTransform prev = Node(_modalPanel, "Prev", 800f, 954f, 170f, 50f);
                Image prevBg = prev.gameObject.AddComponent<Image>();
                prevBg.sprite = _fishPage > 0 ? _spBtn : _spBtnDisabled; prevBg.type = Image.Type.Sliced; prevBg.raycastTarget = false;
                Text prevT = MakeText(prev, "T", Loc.T("room.prevPage"), 0f, 0f, 160f, 38f, 24,
                    _fishPage > 0 ? new Color(1f, 0.94f, 0.82f, 1f) : new Color(0.52f, 0.56f, 0.62f, 1f), TextAnchor.MiddleCenter, false, true);
                HitButton pb = AddHitButton(prev, prevBg, _spBtn, _spBtnHover, prevT, () =>
                {
                    if (_fishPage > 0) { PlayClick(); _fishPage--; BuildFishModal(); }
                });
                pb.Enabled = _fishPage > 0;
                if (!pb.Enabled) prevBg.sprite = _spBtnDisabled;

                RectTransform next = Node(_modalPanel, "Next", 1248f, 954f, 170f, 50f);
                Image nextBg = next.gameObject.AddComponent<Image>();
                nextBg.sprite = _fishPage < pages - 1 ? _spBtn : _spBtnDisabled; nextBg.type = Image.Type.Sliced; nextBg.raycastTarget = false;
                Text nextT = MakeText(next, "T", Loc.T("room.nextPage"), 0f, 0f, 160f, 38f, 24,
                    _fishPage < pages - 1 ? new Color(1f, 0.94f, 0.82f, 1f) : new Color(0.52f, 0.56f, 0.62f, 1f), TextAnchor.MiddleCenter, false, true);
                HitButton nb = AddHitButton(next, nextBg, _spBtn, _spBtnHover, nextT, () =>
                {
                    if (_fishPage < pages - 1) { PlayClick(); _fishPage++; BuildFishModal(); }
                });
                nb.Enabled = _fishPage < pages - 1;
                if (!nb.Enabled) nextBg.sprite = _spBtnDisabled;

                Text pageT = MakeText(_modalPanel, "Page", Loc.T("room.page", _fishPage + 1, pages), 1024f, 954f, 180f, 40f, 24,
                    new Color(0.88f, 0.92f, 0.97f, 1f), TextAnchor.MiddleCenter, false);
            }
        }

        private void BuildFishRow(float cy, int idx)
        {
            // 行底板
            Image rowBg = MakeImage(_modalPanel, "Row" + idx, 1024f, cy, 880f, 100f, _spRow, Color.white);
            rowBg.type = Image.Type.Sliced;

            string name = "";
            string meta = "";
            Sprite icon = null;
            bool canAct = true;
            string actionText;
            Action action;

            if (_fishTab == 0)
            {
                GameItem it = (idx >= 0 && idx < _ownedFish.Count) ? _ownedFish[idx] : null;
                if (it == null) return;
                name = FishItemName(it);
                meta = FishItemMeta(it, out int grade, out float cm, out long val);
                icon = TideRoomState.ResolveItemIcon(it);
                actionText = Loc.T("room.btnAdd");
                GameItem target = it;
                action = () =>
                {
                    string reason;
                    if (TideRoomState.TryAddFish(target, out reason))
                    {
                        PlayClick();
                        _ownedFish = TideRoomState.CollectOwnedFish();
                        _fishDirty = true;
                        RefreshStatus();
                        BuildFishModal();
                        ShowToast(Loc.T("room.toast.fishAdded", name) + " · " + Loc.T("room.toast.saved"));
                        RequestRoomAutosave();
                    }
                    else if (reason == "full")
                    {
                        ShowToast(Loc.T("room.toast.tankFull", TideRoomState.TankCapacity));
                    }
                };
            }
            else
            {
                if (idx < 0 || idx >= TideRoomState.TankCount) return;
                TankFishEntry e = TideRoomState.TankFish[idx];
                name = TideRoomState.FishDisplayName(e);
                meta = TankMeta(e);
                icon = TideRoomState.ResolveTankDisplaySprite(e);
                actionText = Loc.T("room.btnTake");
                string uid = e.uid;
                action = () =>
                {
                    string reason;
                    if (TideRoomState.TryRemoveFish(uid, out reason))
                    {
                        PlayClick();
                        _fishDirty = true;
                        _ownedFish = TideRoomState.CollectOwnedFish();
                        RefreshStatus();
                        BuildFishModal();
                        ShowToast(Loc.T("room.toast.fishTaken", name) + " · " + Loc.T("room.toast.saved"));
                        RequestRoomAutosave();
                    }
                    else if (reason == "bagFull")
                    {
                        ShowToast(Loc.T("room.toast.bagFull"));
                    }
                };
            }

            // 图标
            if (icon != null)
            {
                float aspect = icon.rect.height > 0.1f ? icon.rect.width / icon.rect.height : 1.6f;
                float ih = 64f, iw = ih * aspect;
                if (iw > 100f) { iw = 100f; ih = iw / Mathf.Max(0.2f, aspect); }
                Image ic = MakeImage(_modalPanel, "Icon" + idx, 678f, cy, iw, ih, icon, Color.white);
                ic.preserveAspect = true;
            }

            // 名称 / 信息
            Text nm = MakeText(_modalPanel, "Name" + idx, name, 738f, cy - 20f, 540f, 36f, 25,
                new Color(0.97f, 0.95f, 0.90f, 1f), TextAnchor.MiddleLeft, true);
            nm.rectTransform.pivot = new Vector2(0f, 0.5f);
            nm.rectTransform.anchoredPosition = new Vector2(738f - DesignW * 0.5f, DesignH * 0.5f - (cy - 20f));

            Text mt = MakeText(_modalPanel, "Meta" + idx, meta, 738f, cy + 20f, 520f, 30f, 19,
                new Color(0.68f, 0.78f, 0.86f, 1f), TextAnchor.MiddleLeft, false);
            mt.rectTransform.pivot = new Vector2(0f, 0.5f);
            mt.rectTransform.anchoredPosition = new Vector2(738f - DesignW * 0.5f, DesignH * 0.5f - (cy + 20f));

            // 操作按钮
            RectTransform btn = Node(_modalPanel, "Act" + idx, 1374f, cy, 136f, 54f);
            Image btnBg = btn.gameObject.AddComponent<Image>();
            btnBg.sprite = canAct ? _spBtn : _spBtnDisabled; btnBg.type = Image.Type.Sliced; btnBg.raycastTarget = false;
            Text btnT = MakeText(btn, "T", actionText, 0f, 0f, 128f, 40f, 24, new Color(1f, 0.94f, 0.82f, 1f), TextAnchor.MiddleCenter, true, true);
            MakeBestFit(btnT, 14, 24);
            HitButton hb = AddHitButton(btn, btnBg, _spBtn, _spBtnHover, btnT, action);
            hb.Enabled = canAct;
        }

        private HitButton AddHitButton(RectTransform rt, Image bg, Sprite normal, Sprite hover, Text label, Action click)
        {
            HitButton b = new HitButton();
            b.Rect = rt;
            b.Bg = bg;
            b.NormalSprite = normal;
            b.HoverSprite = hover;
            b.Label = label;
            if (label != null) b.LabelNormal = label.color;
            b.Click = click;
            _modalButtons.Add(b);
            return b;
        }

        private void UpdateModal(Vector2 mouse, bool down)
        {
            bool anyHover = false;
            for (int i = 0; i < _modalButtons.Count; i++)
            {
                HitButton b = _modalButtons[i];
                bool hover = b.Enabled && b.Rect != null && RectTransformUtility.RectangleContainsScreenPoint(b.Rect, mouse, null);
                if (hover != b.Hover)
                {
                    b.Hover = hover;
                    if (b.Bg != null)
                    {
                        if (!b.Enabled) b.Bg.sprite = _spBtnDisabled;
                        else b.Bg.sprite = hover ? b.HoverSprite : b.NormalSprite;
                    }
                    if (b.Label != null)
                    {
                        if (!b.Enabled) b.Label.color = new Color(0.52f, 0.56f, 0.62f, 1f);
                        else b.Label.color = hover ? b.LabelHover : b.LabelNormal;
                    }
                }
                if (hover) anyHover = true;
            }

            if (down)
            {
                for (int i = 0; i < _modalButtons.Count; i++)
                {
                    HitButton b = _modalButtons[i];
                    if (b.Enabled && b.Hover && b.Click != null)
                    {
                        b.Click();
                        return;
                    }
                }
                if (!anyHover && _modalPanel != null && !RectTransformUtility.RectangleContainsScreenPoint(_modalPanel, mouse, null))
                {
                    PlayClick();
                    CloseFishModal();
                }
            }
        }

        private static string FishItemName(GameItem it)
        {
            if (it == null) return "";
            try
            {
                FishRecord rec = DredgeFishingMod.FindFishRecord(it.identifier);
                if (rec != null)
                {
                    string n = Loc.FishName(rec);
                    if (!string.IsNullOrEmpty(n)) return n;
                }
                return it.GetDisplayName(true);
            }
            catch { return ""; }
        }

        private static string FishItemMeta(GameItem it, out int grade, out float cm, out long value)
        {
            grade = -1; cm = 0f; value = 0L;
            if (it == null) return "";
            FishRecord rec = DredgeFishingMod.FindFishRecord(it.identifier);
            try
            {
                if (it.IsTag(DredgeFishingMod.GradeTag)) grade = it.GetTagReadonly(DredgeFishingMod.GradeTag).GetInt();
                else if (rec != null && rec.Aberration) grade = 7;
            }
            catch { grade = -1; }
            try
            {
                if (it.IsTag("DREDGE_CM_TAG")) cm = it.GetTagReadonly("DREDGE_CM_TAG").GetFloat();
            }
            catch { cm = 0f; }
            try { value = Math.Max(0L, it.unitValue); } catch { value = 0L; }
            grade = FishHoverInfo.ResolveGrade(grade, rec, value);
            return BuildFishMeta(grade, cm, value);
        }

        private static string TankMeta(TankFishEntry e)
        {
            if (e == null) return "";
            int g = FishHoverInfo.ResolveGrade(e.grade, DredgeFishingMod.FindFishRecord(e.id), e.value);
            string meta = BuildFishMeta(g, e.cm, e.value);
            if (e.enchant > 0)
            {
                string boost = SpiritFish.BoostName(e.enchant);
                meta = string.IsNullOrEmpty(meta) ? (Loc.T("spirit.enchantTag") + "·" + boost) : (meta + " · " + Loc.T("spirit.enchantTag") + "·" + boost);
            }
            return meta;
        }

        private static string BuildFishMeta(int grade, float cm, long value)
        {
            List<string> parts = new List<string>();
            if (grade >= 0 && grade < Loc.GradeCount) parts.Add(Loc.GradeName(grade));
            if (cm > 0f) parts.Add(cm.ToString("0.0", System.Globalization.CultureInfo.InvariantCulture) + "cm");
            if (value > 0L) parts.Add(Loc.T("room.valueShort", value));
            return string.Join(" · ", parts.ToArray());
        }
    }
}