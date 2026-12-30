using System;
using UnityEngine;
using UnityEngine.UI;

namespace DredgeFishing
{
    /// <summary>
    /// v3.11.37 潮汐收藏室观景窗动态星空（回退版）：
    /// ① 观景窗星空恢复为「转起来之前」的原始效果：直接使用原画 space_bg.png（原版星球/边缘/月亮），整幅星野缓慢左右摇摆
    ///    （±1.15° 主摆 + 0.32° 次摆，周期约 150s，叠加轻微缩放与位置微移），不旋转画布、不做圆周公转；
    /// ② 两层可平铺星尘贴图（远/近，透明度 0.55/0.82）随星野左右轻摆、远近不同步 → 视差；星尘区域仍由 space_dust_area.png 遮罩（玻璃∧挖掉行星/月亮）；
    /// ③ 31 颗亮星闪烁；4 种外形的飞船（舰首朝右、尾焰在船体下方不穿模、远近有别）、流星；
    /// ④ 彩蛋：科幻飞碟（低频率、快速掠过）、巨型战舰（极稀有）、穿宇航服的倒霉蛋越飘越远越来越小。
    /// 注：v3.11.35/36 的 360° 旋转星空实验已放弃，源码留档在 modbuild\_backup_sky\。
    /// </summary>
    public sealed class TideSpaceWindow : MonoBehaviour
    {
        // 玻璃内区（设计坐标：左上原点 y 向下），按 room_bg.png 实测：x 1482..2048, y 171..560
        private const float WinX0 = 1482f, WinY0 = 171f, WinW = 566f, WinH = 389f;
        // 底部星野贴图原始尺寸（space_bg.png）
        private const float BgW = 566f, BgH = 389f;
        // 星野世界相对窗口的放大倍数（四周留出摇摆/微移余量，确保摇摆时不会露出底图边缘）
        private const float WorldScale = 1.30f;

        // ===== v3.11.38：原画星野「明显看得见的缓慢左右摇摆」（不旋转画布、不转圈、星球边缘仍是原画）=====
        // v3.11.37 沿用 v3.11.30 旧参数（±1.15°/150s、4.5px）实测太微弱，玩家感觉"没动"；本版把幅度与速度放大到肉眼可辨又不晕：
        // 主摆 ±1.35°（约 30s 来回）+ 0.40° 次摆（约 86s）+ 1.0% 呼吸缩放 + 水平 ±14px（另加 4.5px 慢漂）+ 垂直 ±4px
        // 已数值校核：WorldScale=1.30 时底图四周始终留 ≥49px（左右）/ ≥24px（上下）余量，不会露边
        private const float SwayRotA = 1.35f, SwayRotOmegaA = 0.21f;
        private const float SwayRotB = 0.40f, SwayRotOmegaB = 0.073f, SwayRotPhB = 1.3f;
        private const float SwayScaleAmp = 0.010f, SwayScaleOmega = 0.13f, SwayScalePh = 0.7f;
        private const float SwayPosXAmp = 14.0f, SwayPosXOmega = 0.21f;
        private const float SwayPosXB = 4.5f, SwayPosXOmegaB = 0.061f, SwayPosXPhB = 1.3f;
        private const float SwayPosYAmp = 4.0f, SwayPosYOmega = 0.105f, SwayPosYPh = 1.1f;

        // 视差星尘：两层可平铺贴图（远 0.55 / 近 0.82 透明度）随星野左右轻摆（远慢小、近快大，相位错开 → 视差），不再旋转
        private const float DustSwayFarX = 12.0f, DustSwayNearX = 24.0f;
        private const float DustSwayFarY = 3.0f, DustSwayNearY = 5.0f;
        private const float DustPlaneSize = 1680f;

        private RawImage _dustFar, _dustNear;
        private RectTransform _dustFarRt, _dustNearRt;
        private float _dustFarPh0, _dustNearPh0;

        private sealed class TwinkleStar
        {
            public Image Img;
            public float X, Y, Size, Speed, Phase, Sharp;
            public Color Tint;
        }

        // 由 room_bg 亮星检测得到的坐标（space_bg.png 像素坐标，y 向下）
        private static readonly float[] StarData =
        {
            425f,19f,255, 78f,22f,255, 50f,44f,255, 172f,50f,255, 364f,57f,255, 505f,58f,255, 222f,63f,255, 409f,75f,255,
            93f,78f,255, 54f,89f,255, 497f,93f,255, 58f,123f,255, 177f,124f,255, 328f,181f,255, 366f,217f,255, 219f,228f,255,
            48f,255f,255, 58f,275f,255, 237f,286f,255, 40f,288f,255, 139f,306f,255, 84f,344f,255, 68f,321f,254, 35f,318f,253,
            313f,266f,251, 297f,34f,247, 535f,38f,247, 411f,168f,245, 389f,85f,243, 263f,131f,240, 283f,175f,234,
        };

        private RectTransform _world;     // 世界：绕行星缓慢转动/缩放
        private Image _bg;

        // 行星圆心（相对窗口中心，x 右 y 上）
        private const float PlanetX = 370f, PlanetY = -285f;

        private readonly System.Collections.Generic.List<TwinkleStar> _twinkles = new System.Collections.Generic.List<TwinkleStar>();

        // 飞船外形（舰首一律朝右）
        private sealed class ShipVariant
        {
            public Sprite Sprite;
            public float Aspect;    // 贴图高/宽
            public float[] Flames;  // 每组三元组: nx(0..1 自左), ny(0..1 自上), thickK(焰高/舰宽，焰长 = 4×焰高)
        }

        private RectTransform _shipRoot;
        private Image _shipImg;
        private Image _shipNavA, _shipNavB;
        private Sprite _flameSp;
        private ShipVariant[] _shipVariants;
        private int _lastShipVariant = -1;
        private readonly System.Collections.Generic.List<Image> _shipFlames = new System.Collections.Generic.List<Image>();
        private bool _shipActive;
        private float _shipT0, _shipDur, _shipY0, _shipSlope, _shipW, _shipDepth;
        private float _shipFromX, _shipToX;
        private float _nextShip;

        // 彩蛋：巨型战舰
        private RectTransform _bigRt;
        private Image _bigImg;
        private readonly System.Collections.Generic.List<Image> _bigFlames = new System.Collections.Generic.List<Image>();
        private bool _bigActive;
        private float _bigT0, _bigDur, _bigSX, _bigSY, _bigDX, _bigDY, _bigW;
        private float _nextBig;
        private const float BigAspect = 321f / 1000f;
        // 巨型战舰尾部 4 个喷口（nx, ny, thickK）
        // v3.11.37 实测喷口内孔中心（0.01 网格量图）：左缘小喷口 / 主喷口 / 左下小喷口 / 右下小喷口
        private static readonly float[] BigFlameDefs = { 0.032f, 0.630f, 0.035f, 0.076f, 0.672f, 0.050f, 0.054f, 0.772f, 0.024f, 0.064f, 0.778f, 0.024f };

        // 彩蛋：UFO
        private RectTransform _ufoRt;
        private Image _ufoImg;
        private bool _ufoActive;
        private float _ufoT0, _ufoDur, _ufoSX, _ufoSY, _ufoDX, _ufoDY, _ufoW, _ufoBobPh;
        private int _ufoDir = 1;
        private float _nextUfo;

        // 流星
        private RectTransform _meteorRt;
        private Image _meteorImg;
        private bool _meteorActive;
        private float _meteorT0, _meteorDur, _meteorSX, _meteorSY, _meteorDX, _meteorDY;
        private float _nextMeteor;

        // 宇航员彩蛋
        private RectTransform _astroRt;
        private Image _astroImg;
        private bool _astroActive;
        private float _astroT0, _astroDur, _astroSX, _astroSY, _astroDX, _astroDY, _astroSize0, _astroRot0, _astroRotSpeed;
        private float _nextAstro;

        private System.Random _rng;
        private float _t0;

        public static TideSpaceWindow Create(RectTransform roomRoot)
        {
            try
            {
                GameObject go = new GameObject("SpaceWindow", typeof(RectTransform), typeof(TideSpaceWindow));
                RectTransform rt = go.GetComponent<RectTransform>();
                rt.SetParent(roomRoot, false);
                rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
                rt.pivot = new Vector2(0.5f, 0.5f);
                float cx = WinX0 + WinW * 0.5f, cy = WinY0 + WinH * 0.5f;
                rt.anchoredPosition = new Vector2(cx - 1024f, 576f - cy);
                rt.sizeDelta = new Vector2(WinW, WinH);
                TideSpaceWindow w = go.GetComponent<TideSpaceWindow>();
                w.Build(rt);
                return w;
            }
            catch (Exception e)
            {
                Debug.LogWarning("[DredgeFishing] space window create failed: " + e.Message);
                return null;
            }
        }

        private static Sprite Load(string name)
        {
            try { return DredgeFishingMod.LoadUiSprite(name); } catch { return null; }
        }

        private static RectTransform Child(Transform parent, string name, float x, float y, float w, float h)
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

        private static Image AddImage(RectTransform rt, Sprite sp, Color color, bool preserveAspect = false)
        {
            Image img = rt.gameObject.AddComponent<Image>();
            img.sprite = sp;
            img.color = color;
            img.raycastTarget = false;
            img.preserveAspect = preserveAspect;
            return img;
        }

        private void Build(RectTransform root)
        {
            _rng = new System.Random(unchecked((int)(DateTime.Now.Ticks * 31 + 7717)));
            Sprite maskSp = Load("space_win_mask.png");
            Sprite bgSp = Load("space_bg.png");
            if (maskSp == null || bgSp == null)
            {
                Debug.LogWarning("[DredgeFishing] space window sprites missing");
                gameObject.SetActive(false);
                return;
            }
            Sprite starSp = Load("space_star.png");
            Sprite flareSp = Load("space_flare.png");
            Sprite meteorSp = Load("space_meteor.png");
            Sprite shipSp = Load("space_ship.png");
            Sprite astroSp = Load("space_astronaut.png");

            Image maskImg = AddImage(root, maskSp, Color.white);
            Mask mask = root.gameObject.AddComponent<Mask>();
            mask.showMaskGraphic = false;

            // ---- v3.11.37：观景窗星空 = 原画 space_bg.png（原版星球边缘/月亮）+ 缓慢左右摇摆 + 两层星尘 ----
            float ww = WinW * WorldScale, wh = WinH * WorldScale;
            _world = Child(root, "World", PlanetX, PlanetY, ww, wh);
            float pvx = 0.5f + PlanetX / ww;
            float pvy = 0.5f + PlanetY / wh;
            _world.pivot = new Vector2(pvx, pvy);
            _world.anchoredPosition = new Vector2(PlanetX, PlanetY);

            RectTransform bgRt = Child(_world, "SpaceBg", 0f, 0f, ww, wh);
            _bg = AddImage(bgRt, bgSp, Color.white);
            BuildTwinkles(_world, starSp, flareSp, false);
            BuildDust(root);

            // ---- 飞船（平时隐藏，定时驶过；4 种外形 + 尾焰 + 远近深度）----
            _flameSp = Load("space_flame.png");
            _shipRoot = Child(root, "Ship", 0f, 0f, 96f, 40f);
            _shipRoot.gameObject.SetActive(false);
            // ★ v3.11.37：尾焰改为"先建 Hull、后建 Flame"（UGUI 后创建 → 画在船体上层），
            // 配合新 space_flame.png（亮核在 0.85、焰根右缘柔化）与实测喷口内孔坐标：亮芯正压在喷口洞中央，尾流向左拖出 → 像从洞里喷出来的。
            // 4 种船体外形（舰首一律朝右）：原货运舰 / 流线穿梭艇 / 箱式货运驳船 / 楔形护卫舰
            // Flames 三元组：nx, ny = 喷口内孔中心（自左/自上 0..1，0.01 网格实测）；thickK = 焰高/舰宽（亮核直径≈0.59×焰高 ≈ 喷口孔径）
            var variants = new System.Collections.Generic.List<ShipVariant>();
            if (shipSp != null)
                variants.Add(new ShipVariant { Sprite = shipSp, Aspect = 178f / 512f, Flames = new[] { 0.033f, 0.510f, 0.080f, 0.094f, 0.655f, 0.102f } });
            Sprite s2Sp = Load("space_ship2.png");
            if (s2Sp != null)
                variants.Add(new ShipVariant { Sprite = s2Sp, Aspect = 138f / 512f, Flames = new[] { 0.055f, 0.485f, 0.095f } });
            Sprite s3Sp = Load("space_ship3.png");
            if (s3Sp != null)
                variants.Add(new ShipVariant { Sprite = s3Sp, Aspect = 138f / 512f, Flames = new[] { 0.034f, 0.532f, 0.078f, 0.100f, 0.527f, 0.078f } });
            Sprite s4Sp = Load("space_ship4.png");
            if (s4Sp != null)
                variants.Add(new ShipVariant { Sprite = s4Sp, Aspect = 202f / 512f, Flames = new[] { 0.104f, 0.585f, 0.082f, 0.200f, 0.600f, 0.086f } });
            _shipVariants = variants.ToArray();
            // 船体 Hull 先创建（绘制在最底层）
            if (shipSp != null)
            {
                RectTransform sr = Child(_shipRoot, "Hull", 0f, 0f, 90f, 90f * 178f / 512f);
                _shipImg = AddImage(sr, shipSp, new Color(0.84f, 0.9f, 1f, 0.94f), true);
            }
            // 尾焰图片池（在 Hull 之后创建 → 画在船体上层；pivot 对准贴图亮核 0.85 处）
            if (_flameSp != null)
            {
                for (int i = 0; i < 4; i++)
                {
                    RectTransform fr = Child(_shipRoot, "Flame" + i, 0f, 0f, 32f, 8f);
                    fr.pivot = new Vector2(0.85f, 0.5f);
                    Image fi = AddImage(fr, _flameSp, Color.white);
                    fi.gameObject.SetActive(false);
                    _shipFlames.Add(fi);
                }
            }
            if (starSp != null)
            {
                _shipNavA = AddImage(Child(_shipRoot, "NavA", 8f, 9f, 7f, 7f), starSp, new Color(1f, 0.72f, 0.42f, 0.9f));
                _shipNavB = AddImage(Child(_shipRoot, "NavB", 22f, -5f, 6f, 6f), starSp, new Color(0.55f, 0.95f, 1f, 0.9f));
            }

            // ---- 彩蛋：巨型主力战舰（极稀有，超缓慢地横穿整窗，压迫感拉满）----
            Sprite bigSp = Load("space_bigship.png");
            _bigRt = Child(root, "BigShip", 0f, 0f, 800f, 257f);
            _bigRt.gameObject.SetActive(false);
            if (bigSp != null)
            {
                // 先建 Hull，再建 4 束尾焰 → 火焰绘制在舰体上层（v3.11.37，亮芯压在喷口内孔中心）
                _bigImg = AddImage(Child(_bigRt, "Hull", 0f, 0f, 800f, 800f * 321f / 1000f), bigSp, Color.white, true);
                if (_flameSp != null)
                {
                    for (int i = 0; i < 4; i++)
                    {
                        RectTransform fr = Child(_bigRt, "Flame" + i, 0f, 0f, 32f, 8f);
                        fr.pivot = new Vector2(0.85f, 0.5f);
                        Image fi = AddImage(fr, _flameSp, Color.white);
                        fi.gameObject.SetActive(false);
                        _bigFlames.Add(fi);
                    }
                }
            }

            // ---- 彩蛋：UFO 飞碟（摇摇晃晃飘过）----
            Sprite ufoSp = Load("space_ufo.png");
            _ufoRt = Child(root, "Ufo", 0f, 0f, 96f, 71f);
            _ufoRt.gameObject.SetActive(false);
            if (ufoSp != null)
                _ufoImg = AddImage(_ufoRt, ufoSp, Color.white, true);

            // ---- 流星 ----
            _meteorRt = Child(root, "Meteor", 0f, 0f, 180f, 34f);
            _meteorRt.gameObject.SetActive(false);
            if (meteorSp != null)
                _meteorImg = AddImage(_meteorRt, meteorSp, Color.white);

            // ---- 宇航员彩蛋 ----
            _astroRt = Child(root, "Astronaut", 0f, 0f, 46f, 42f);
            _astroRt.gameObject.SetActive(false);
            if (astroSp != null)
                _astroImg = AddImage(_astroRt, astroSp, new Color(0.92f, 0.95f, 1f, 0.96f), true);

            _t0 = Time.unscaledTime;
            // 注意：Update 里的 t 是相对开窗时刻的秒数，这里的首次等待也必须用相对值
            _nextShip = Rand(5f, 9f);
            _nextMeteor = Rand(2.2f, 4.4f);
            _nextAstro = Rand(12f, 22f);
            _nextUfo = Rand(22f, 50f);      // 彩蛋 UFO：首次 22~50s 出现，之后 200~480s 才再来一次（低频率）
            _nextBig = Rand(42f, 78f);      // 彩蛋 巨型战舰：首次 1 分钟左右，之后 4~8 分钟才出现一次
        }

        // 亮星闪烁层：按原画亮星坐标挂在 _world 上（随星野一起左右摇摆）；v3.11.37 起删除了旋转星空用的随机星层
        private void BuildTwinkles(Transform parent, Sprite starSp, Sprite flareSp, bool spinCoords)
        {
            Color[] tints =
            {
                new Color(0.86f, 0.92f, 1f), new Color(1f, 0.95f, 0.84f),
                new Color(0.72f, 0.86f, 1f), new Color(0.96f, 0.96f, 1f),
            };
            int starCount = StarData.Length / 3;
            for (int i = 0; i < starCount; i++)
            {
                float sx = StarData[i * 3], sy = StarData[i * 3 + 1], lum = StarData[i * 3 + 2];
                if (starSp == null) break;
                bool flare = lum >= 250f && i < 10;
                float qx = (sx + 0.5f - BgW * 0.5f) * WorldScale;
                float qy = (BgH * 0.5f - (sy + 0.5f)) * WorldScale;
                float size = flare ? 22f + (i % 3) * 4f : 9f + (i % 4) * 2.4f;
                TwinkleStar ts = new TwinkleStar();
                ts.Img = AddImage(Child(parent, "Twinkle_" + i, qx, qy, size, size), flare && flareSp != null ? flareSp : starSp,
                    new Color(1f, 1f, 1f, 0f));
                ts.X = qx; ts.Y = qy; ts.Size = size;
                ts.Speed = 0.55f + (float)_rng.NextDouble() * 0.95f;
                ts.Phase = (float)_rng.NextDouble() * 6.283f;
                ts.Sharp = flare ? 2.2f : 3.2f;
                ts.Tint = tints[i % tints.Length];
                _twinkles.Add(ts);
            }
        }

        // v3.11.37 星尘：恢复为「随星野左右轻摆」的两层视差星尘（不再旋转）。
        // 贴图 512×512 无缝平铺 → 用 1680×1680 的 RawImage 铺满（左右轻摆 ±11px 也始终盖住整窗），uvRect 固定，
        // 靠 RectTransform.anchoredPosition 随星野左右摆（远慢/近快、相位错开）；用 space_dust_area.png（玻璃圆角 + 挖掉行星/月亮）做子遮罩。
        private void BuildDust(RectTransform root)
        {
            Texture2D farTex = null, nearTex = null;
            try { farTex = DredgeFishingMod.LoadUiTexture("space_dust_far.png", true); } catch { }
            try { nearTex = DredgeFishingMod.LoadUiTexture("space_dust_near.png", true); } catch { }
            if (farTex == null && nearTex == null) return;
            Sprite areaSp = Load("space_dust_area.png");
            RectTransform layer = root;
            if (areaSp != null)
            {
                layer = Child(root, "DustArea", 0f, 0f, WinW, WinH);
                AddImage(layer, areaSp, Color.white);
                Mask areaMask = layer.gameObject.AddComponent<Mask>();
                areaMask.showMaskGraphic = false;
            }
            _dustFarPh0 = (float)_rng.NextDouble() * 6.283f;
            _dustNearPh0 = (float)_rng.NextDouble() * 6.283f;
            _dustFarRt = MakeDustPlane(layer, "DustFar", farTex, 0.55f, out _dustFar);
            _dustNearRt = MakeDustPlane(layer, "DustNear", nearTex, 0.82f, out _dustNear);
        }

        private RectTransform MakeDustPlane(RectTransform parent, string name, Texture2D tex, float alpha, out RawImage ri)
        {
            ri = null;
            if (tex == null) return null;
            // 以行星中心（窗口坐标 PlanetX, PlanetY）为基准摆放，pivot 居中；运行时只做 anchoredPosition 左右轻摆
            RectTransform rt = Child(parent, name, PlanetX, PlanetY, DustPlaneSize, DustPlaneSize);
            ri = rt.gameObject.AddComponent<RawImage>();
            ri.texture = tex;
            ri.color = new Color(1f, 1f, 1f, alpha);
            ri.raycastTarget = false;
            ri.uvRect = new Rect(0f, 0f, DustPlaneSize / tex.width, DustPlaneSize / tex.height);
            return rt;
        }

        private void UpdateDust(float t)
        {
            // v3.11.37：星尘不再旋转，随星野一起左右轻摆（远层慢/幅度小，近层快/幅度大 → 视差；不再转圈）
            if (_dustFarRt != null)
            {
                _dustFarRt.localRotation = Quaternion.identity;
                _dustFarRt.anchoredPosition = new Vector2(
                    PlanetX + DustSwayFarX * Mathf.Sin(SwayRotOmegaA * t + _dustFarPh0),
                    PlanetY + DustSwayFarY * Mathf.Sin(SwayRotOmegaB * t + _dustFarPh0 * 1.7f));
            }
            if (_dustNearRt != null)
            {
                _dustNearRt.localRotation = Quaternion.identity;
                float ph = _dustNearPh0;
                _dustNearRt.anchoredPosition = new Vector2(
                    PlanetX + DustSwayNearX * Mathf.Sin(SwayRotOmegaA * 1.15f * t + ph),
                    PlanetY + DustSwayNearY * Mathf.Sin(SwayRotOmegaB * 1.35f * t + ph * 1.9f));
            }
        }

        private float Rand(float a, float b) { return a + (float)_rng.NextDouble() * (b - a); }

        private void Update()
        {
            try
            {
                float now = Time.unscaledTime;
                float t = now - _t0;
                UpdateWorld(t);
                UpdateDust(t);
                UpdateTwinkles(t);
                UpdateShip(t);
                UpdateBigShip(t);
                UpdateUfo(t);
                UpdateMeteor(t);
                UpdateAstronaut(t);
            }
            catch (Exception e)
            {
                enabled = false;
                Debug.LogWarning("[DredgeFishing] space window update failed: " + e.Message);
            }
        }

        private void UpdateWorld(float t)
        {
            if (_world == null) return;
            // v3.11.38：原画星野缓慢左右摇摆（不转圈、不公转，星球边缘为原画本身）：
            // 主摆 ±1.35°（约 30s 来回）+ 0.40° 次摆（约 86s）+ 1.0% 轻缩放 + 水平 ±14px 主移（另加 4.5px 慢漂）+ 垂直 ±4px
            float ang = SwayRotA * Mathf.Sin(t * SwayRotOmegaA) + SwayRotB * Mathf.Sin(t * SwayRotOmegaB + SwayRotPhB);
            float sc = 1f + SwayScaleAmp * Mathf.Sin(t * SwayScaleOmega + SwayScalePh);
            _world.localRotation = Quaternion.Euler(0f, 0f, ang);
            _world.localScale = new Vector3(sc, sc, 1f);
            _world.anchoredPosition = new Vector2(
                PlanetX + SwayPosXAmp * Mathf.Sin(t * SwayPosXOmega) + SwayPosXB * Mathf.Sin(t * SwayPosXOmegaB + SwayPosXPhB),
                PlanetY + SwayPosYAmp * Mathf.Sin(t * SwayPosYOmega + SwayPosYPh));
        }

        private void UpdateTwinkles(float t)
        {
            for (int i = 0; i < _twinkles.Count; i++)
            {
                TwinkleStar s = _twinkles[i];
                if (s.Img == null) continue;
                float v = 0.5f + 0.5f * Mathf.Sin(t * s.Speed + s.Phase);
                // v3.11.36：加一层倍频微闪，让每颗星都在「眨」而不是缓慢呼吸
                float v2 = 0.5f + 0.5f * Mathf.Sin(t * s.Speed * 2.37f + s.Phase * 1.7f);
                float a = 0.07f + 0.60f * Mathf.Pow(v, s.Sharp) + 0.22f * v * v2;
                // 偶发一记明显闪亮
                float spark = Mathf.Pow(Mathf.Max(0f, Mathf.Sin(t * (0.21f + 0.13f * (i % 5)) + s.Phase * 2.7f)), 20f);
                a = Mathf.Clamp01(a + spark * 0.55f);
                s.Img.color = new Color(s.Tint.r, s.Tint.g, s.Tint.b, a);
                float k = 0.76f + 0.44f * v + spark * 0.38f;
                s.Img.rectTransform.localScale = new Vector3(k, k, 1f);
            }
        }

        private void UpdateShip(float t)
        {
            if (_shipRoot == null || _shipImg == null) return;
            if (!_shipActive)
            {
                if (t < _nextShip) return;
                if (_shipVariants == null || _shipVariants.Length == 0) return;
                // 随机挑一种外形，尽量不和上一艘重复
                int vi = _rng.Next(_shipVariants.Length);
                if (_shipVariants.Length > 1 && vi == _lastShipVariant)
                    vi = (vi + 1 + _rng.Next(_shipVariants.Length - 1)) % _shipVariants.Length;
                _lastShipVariant = vi;
                ShipVariant sv = _shipVariants[vi];
                _shipActive = true;
                _shipT0 = t;
                // v3.11.32：深度系数 0.55(远：小、慢、淡、偏蓝) ~ 1.45(近：大、快、亮)
                _shipDepth = Rand(0.55f, 1.45f);
                _shipW = Rand(54f, 72f) * _shipDepth;
                float speed = Rand(30f, 38f) * Mathf.Pow(_shipDepth, 0.85f);
                float margin = _shipW + 26f;
                // 舰首一律朝右：永远从左向右飞，不再翻面/掉头
                _shipFromX = -WinW * 0.5f - margin;
                _shipToX = WinW * 0.5f + margin;
                _shipDur = (_shipToX - _shipFromX) / speed;
                _shipY0 = Rand(-30f, 56f);
                _shipSlope = Rand(-18f, 18f);
                _shipRoot.gameObject.SetActive(true);
                float shipH = _shipW * sv.Aspect;
                _shipRoot.sizeDelta = new Vector2(_shipW, shipH);
                _shipImg.sprite = sv.Sprite;
                _shipImg.rectTransform.sizeDelta = new Vector2(_shipW, shipH);
                SetupFlames(_shipFlames, sv.Flames, _shipW, shipH);
                if (_shipNavA != null) _shipNavA.rectTransform.anchoredPosition = new Vector2(0.38f * _shipW, 0.01f * _shipW);
                if (_shipNavB != null) _shipNavB.rectTransform.anchoredPosition = new Vector2(-0.33f * _shipW, 0.10f * _shipW);
            }
            float p = (t - _shipT0) / _shipDur;
            if (p >= 1f)
            {
                _shipActive = false;
                _shipRoot.gameObject.SetActive(false);
                _nextShip = t + Rand(18f, 36f);
                return;
            }
            float x = Mathf.Lerp(_shipFromX, _shipToX, p);
            float haze = Mathf.InverseLerp(0.55f, 1.45f, _shipDepth);
            float bob = Mathf.Sin((t - _shipT0) * 0.55f) * (1.0f + 1.6f * haze);
            float y = _shipY0 + _shipSlope * (p - 0.5f) + bob;
            _shipRoot.anchoredPosition = new Vector2(x, y);
            // 机头朝右：爬升(slope>0)时抬头 → 正角度（逆时针）
            _shipRoot.localRotation = Quaternion.Euler(0f, 0f, _shipSlope * 0.06f);
            _shipRoot.localScale = Vector3.one;
            float a = Mathf.Clamp01(p / 0.08f) * Mathf.Clamp01((1f - p) / 0.10f);
            // 远处船体偏蓝偏淡（大气透视），近处饱满明亮
            Color tint = Color.Lerp(new Color(0.62f, 0.70f, 0.86f), Color.white, haze);
            _shipImg.color = new Color(tint.r, tint.g, tint.b, (0.66f + 0.32f * haze) * a);
            UpdateFlames(_shipFlames, t, _shipT0, a * (0.55f + 0.45f * haze));
            if (_shipNavA != null)
            {
                float bl = (Mathf.Sin(t * 2.4f) > 0.35f) ? 0.95f : 0.10f;
                _shipNavA.color = new Color(1f, 0.72f, 0.42f, bl * a * 0.85f);
            }
            if (_shipNavB != null)
            {
                float bl = (Mathf.Sin(t * 1.9f + 2.1f) > 0.45f) ? 0.95f : 0.08f;
                _shipNavB.color = new Color(0.55f, 0.95f, 1f, bl * a * 0.8f);
            }
        }

        // 按外形定义摆放尾焰（喷口内孔中心 → 船体局部坐标；pivot 在贴图亮核 0.85 处 → 亮芯正对喷口洞）
        private void SetupFlames(System.Collections.Generic.List<Image> pool, float[] defs, float W, float H)
        {
            int n = defs != null ? defs.Length / 3 : 0;
            for (int i = 0; i < pool.Count; i++)
            {
                Image f = pool[i];
                if (f == null) continue;
                bool on = i < n && _flameSp != null;
                f.gameObject.SetActive(on);
                if (!on) continue;
                float nx = defs[i * 3], ny = defs[i * 3 + 1], thickK = defs[i * 3 + 2];
                float fx = (nx - 0.5f) * W;                  // 亮核直接落在喷口内孔中心
                float fy = (0.5f - ny) * H;
                float fh = thickK * W;
                float fw = fh * 3.4f;                        // 贴图 4:1，尾流略收短一点
                f.rectTransform.anchoredPosition = new Vector2(fx, fy);
                f.rectTransform.sizeDelta = new Vector2(fw, fh);
                f.rectTransform.localScale = Vector3.one;
            }
        }

        // 尾焰跳动：长度拉伸 + 亮度闪烁（每束相位略错开）
        private void UpdateFlames(System.Collections.Generic.List<Image> pool, float t, float seed, float alpha)
        {
            for (int i = 0; i < pool.Count; i++)
            {
                Image f = pool[i];
                if (f == null || !f.gameObject.activeSelf) continue;
                float ph = i * 1.9f + seed * 3.1f;
                float flick = 0.84f + 0.15f * Mathf.Sin(t * 26f + ph) + 0.10f * Mathf.Sin(t * 43f + ph * 2.3f);
                f.rectTransform.localScale = new Vector3(flick, 0.92f + 0.10f * Mathf.Sin(t * 31f + ph * 1.4f), 1f);
                float fa = alpha * (0.80f + 0.25f * (flick - 0.84f) / 0.25f);
                f.color = new Color(0.92f, 0.97f, 1f, Mathf.Clamp01(fa));
            }
        }

        // 彩蛋：巨型主力战舰，极稀有，超缓慢横穿整窗
        private void UpdateBigShip(float t)
        {
            if (_bigRt == null || _bigImg == null) return;
            if (!_bigActive)
            {
                if (t < _nextBig) return;
                _bigActive = true;
                _bigT0 = t;
                _bigW = Rand(760f, 880f);
                float margin = _bigW * 0.5f + 30f;
                _bigSX = -WinW * 0.5f - margin;
                _bigDX = WinW + _bigW + 60f;
                float speed = Rand(21f, 27f);
                _bigDur = _bigDX / speed;
                _bigSY = Rand(-54f, -10f);
                _bigDY = Rand(-24f, 20f);
                _bigRt.gameObject.SetActive(true);
                float H = _bigW * BigAspect;
                _bigRt.sizeDelta = new Vector2(_bigW, H);
                _bigImg.rectTransform.sizeDelta = new Vector2(_bigW, H);
                SetupFlames(_bigFlames, BigFlameDefs, _bigW, H);
            }
            float p = (t - _bigT0) / _bigDur;
            if (p >= 1f)
            {
                _bigActive = false;
                _bigRt.gameObject.SetActive(false);
                _nextBig = t + Rand(240f, 480f);
                return;
            }
            float x = _bigSX + _bigDX * p;
            float y = _bigSY + _bigDY * (p - 0.5f) + Mathf.Sin((t - _bigT0) * 0.33f) * 2.4f;
            _bigRt.anchoredPosition = new Vector2(x, y);
            _bigRt.localRotation = Quaternion.Euler(0f, 0f, _bigDY * 0.012f);
            _bigRt.localScale = Vector3.one;
            float a = Mathf.Clamp01(p / 0.10f) * Mathf.Clamp01((1f - p) / 0.10f);
            _bigImg.color = new Color(0.96f, 0.98f, 1f, 0.97f * a);
            UpdateFlames(_bigFlames, t, _bigT0 * 0.37f, a * 0.95f);
        }

        // 彩蛋：科幻飞碟（v3.11.34 换成冷青色灯带金属飞碟贴图、无尾焰，划窗速度很快）
        private void UpdateUfo(float t)
        {
            if (_ufoRt == null || _ufoImg == null) return;
            if (!_ufoActive)
            {
                if (t < _nextUfo) return;
                _ufoActive = true;
                _ufoT0 = t;
                _ufoDur = Rand(3.4f, 5.2f);     // 快速掠过（约 140~210 px/s），不再慢吞吞地飘
                _ufoW = Rand(86f, 112f);
                bool l2r = _rng.NextDouble() < 0.5;
                float margin = _ufoW * 0.6f + 18f;
                _ufoDir = l2r ? 1 : -1;
                _ufoSX = l2r ? -WinW * 0.5f - margin : WinW * 0.5f + margin;
                // v3.11.33：修正方向符号（此前写反，UFO 一出场就往窗外飞，永远看不见）
                _ufoDX = _ufoDir * (WinW + 2f * margin);
                _ufoSY = Rand(-30f, 52f);
                _ufoDY = Rand(-42f, 46f);
                _ufoBobPh = Rand(0f, 6.28f);
                _ufoRt.gameObject.SetActive(true);
            }
            float p = (t - _ufoT0) / _ufoDur;
            if (p >= 1f)
            {
                _ufoActive = false;
                _ufoRt.gameObject.SetActive(false);
                // v3.11.35：降低 UFO 出现频率（约 3.5~8 分钟才来一次）
                _nextUfo = t + Rand(200f, 480f);
                return;
            }
            float et = t - _ufoT0;
            float x = _ufoSX + _ufoDX * p;
            float y = _ufoSY + _ufoDY * p + Mathf.Sin(et * 1.9f + _ufoBobPh) * 5f;
            _ufoRt.anchoredPosition = new Vector2(x, y);
            float h = _ufoW * 150f / 343f;     // 新科幻飞碟贴图 343×150
            _ufoRt.sizeDelta = new Vector2(_ufoW, h);
            _ufoRt.localRotation = Quaternion.Euler(0f, 0f, Mathf.Sin(et * 1.3f + _ufoBobPh) * 7f);
            _ufoRt.localScale = new Vector3(_ufoDir < 0 ? -1f : 1f, 1f, 1f);
            float pulse = 0.84f + 0.16f * Mathf.Sin(t * 5.2f);
            float a = Mathf.Clamp01(p / 0.06f) * Mathf.Clamp01((1f - p) / 0.08f);
            _ufoImg.color = new Color(0.95f, 0.98f, 1f, a * pulse);
        }

        private void UpdateMeteor(float t)
        {
            if (_meteorRt == null || _meteorImg == null) return;
            if (!_meteorActive)
            {
                if (t < _nextMeteor) return;
                _meteorActive = true;
                _meteorT0 = t;
                _meteorDur = Rand(0.75f, 1.15f);
                // 起点在上半区随机，斜向划过 40%~72% 窗宽
                bool leftToRight = _rng.NextDouble() < 0.5;
                float sx = leftToRight ? Rand(-WinW * 0.42f, -WinW * 0.05f) : Rand(WinW * 0.05f, WinW * 0.42f);
                float sy = Rand(20f, WinH * 0.30f);
                float dx = (leftToRight ? 1f : -1f) * Rand(WinW * 0.42f, WinW * 0.74f);
                float dy = -Rand(WinH * 0.28f, WinH * 0.55f);
                _meteorSX = sx; _meteorSY = sy; _meteorDX = dx; _meteorDY = dy;
                float len = Mathf.Sqrt(dx * dx + dy * dy);
                float sz = Rand(120f, 200f);
                _meteorRt.sizeDelta = new Vector2(sz, sz * 48f / 256f);
                _meteorRt.localRotation = Quaternion.Euler(0f, 0f, Mathf.Atan2(dy, dx) * Mathf.Rad2Deg);
                _meteorRt.gameObject.SetActive(true);
            }
            float p = (t - _meteorT0) / _meteorDur;
            if (p >= 1f)
            {
                _meteorActive = false;
                _meteorRt.gameObject.SetActive(false);
                _nextMeteor = t + Rand(6.5f, 15f);
                return;
            }
            _meteorRt.anchoredPosition = new Vector2(_meteorSX + _meteorDX * p, _meteorSY + _meteorDY * p);
            float a = Mathf.Pow(Mathf.Sin(Mathf.Clamp01(p) * Mathf.PI), 0.6f);
            _meteorImg.color = new Color(1f, 1f, 1f, a);
        }

        private void UpdateAstronaut(float t)
        {
            if (_astroRt == null || _astroImg == null) return;
            if (!_astroActive)
            {
                if (t < _nextAstro) return;
                _astroActive = true;
                _astroT0 = t;
                _astroDur = Rand(34f, 48f);
                _astroSize0 = Rand(40f, 54f);
                _astroSX = Rand(-WinW * 0.30f, WinW * 0.22f);
                _astroSY = Rand(-WinH * 0.16f, WinH * 0.16f);
                float dir = _rng.NextDouble() < 0.5 ? -1f : 1f;
                _astroDX = dir * Rand(WinW * 0.22f, WinW * 0.48f);
                _astroDY = Rand(WinH * 0.22f, WinH * 0.50f);
                _astroRot0 = Rand(0f, 360f);
                _astroRotSpeed = Rand(5f, 13f) * (dir < 0f ? 1f : -1f);
                _astroRt.gameObject.SetActive(true);
            }
            float p = (t - _astroT0) / _astroDur;
            if (p >= 1f)
            {
                _astroActive = false;
                _astroRt.gameObject.SetActive(false);
                _nextAstro = t + Rand(70f, 125f);
                return;
            }
            // 越飘越远：指数缩小（越来越小），带一点点惯性减速
            float ease = 1f - Mathf.Pow(1f - p, 1.35f);
            float x = _astroSX + _astroDX * ease;
            float y = _astroSY + _astroDY * ease;
            _astroRt.anchoredPosition = new Vector2(x, y);
            float sc = Mathf.Pow(0.16f, p);
            float size = _astroSize0 * sc;
            _astroRt.sizeDelta = new Vector2(size, size * 236f / 256f);
            _astroRt.localRotation = Quaternion.Euler(0f, 0f, _astroRot0 + _astroRotSpeed * (t - _astroT0));
            float a = Mathf.Clamp01(p / 0.05f) * Mathf.Clamp01((1f - p) / 0.22f);
            _astroImg.color = new Color(0.92f, 0.95f, 1f, 0.96f * a);
        }
    }
}