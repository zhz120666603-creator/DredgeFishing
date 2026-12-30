using System;
using System.Collections.Generic;
using HarmonyLib;
using UnityEngine;
using UnityEngine.UI;

namespace DredgeFishing
{
    /// <summary>
    /// 鱼物品品质发光。
    /// 给每个「鱼物品」的 GameItemElement 在 background 之前（渲染在鱼贴图下方）插入一张按贴图 alpha 轮廓生成的
    /// 外发光贴图（内圈亮晕 + 外圈稀疏光芒射线）+ 至多 3 颗星芒；用品质色染色并做呼吸/彩光流转/闪烁动画。
    /// 所有光效都画在鱼贴图下层，不会盖住鱼身任何像素；拖拽鬼影（fakeBackground）同步带上同样光效。
    /// v3.19.0：撤销 v3.17.1 错误的纵向翻转（未翻转的 SetPixels32 行序才与 Texture2D.GetPixels32 / Sprite.rect 一致，
    /// 全鱼种统一修正）；整体提亮，并在轮廓光外侧加入一圈由轮廓向外放射的细光芒射线。
    /// </summary>
    internal static class FishItemGlow
    {
        public const int MaxSparks = 3;
        private const int MaxGlowDim = 160;
        // 光晕 + 射线占贴图短边比例（v3.19.0 由 0.085 扩到 0.20，给外圈射线留出空间）
        private const float PadFraction = 0.20f;
        private const int RayBins = 72;
        private const float RayThreshold = 0.42f;

        // 0..7：普通、良好、精良、稀有、史诗、棱彩、传说、畸变（v3.19.0 整体提亮）
        private static readonly float[] TierAlpha = { 0.42f, 0.50f, 0.58f, 0.66f, 0.74f, 0.80f, 0.88f, 0.86f };
        private static readonly float[] TierSpeed = { 1.10f, 1.25f, 1.40f, 1.55f, 1.70f, 1.85f, 1.95f, 1.35f };
        private static readonly int[] TierSparks = { 0, 0, 0, 1, 2, 3, 3, 3 };

        private static Color[] _tierColors;
        private static Color[] _sparkColors;
        private static Sprite _starSprite;
        private static bool _starFailed;

        private static readonly Dictionary<string, GlowMask> _maskCache = new Dictionary<string, GlowMask>();
        private static readonly HashSet<string> _maskFailed = new HashSet<string>();

        internal sealed class GlowMask
        {
            public Sprite Sprite;
            public int PadPx;
            public int GlowW;
            public int GlowH;
        }

        public static void TryAttach(GameItemElement el)
        {
            try
            {
                if (el == null) return;
                if (DredgeFishingMod.FindFishRecord(el.identifier) == null) return;
                if (el.handler == null || el.handler.gameObject == null) return;
                if (el.handler.gameObject.GetComponent<FishItemGlowRunner>() != null) return;
                FishItemGlowRunner runner = el.handler.gameObject.AddComponent<FishItemGlowRunner>();
                runner.Init(el);
            }
            catch (Exception e)
            {
                Debug.LogWarning("[DredgeFishing] FishItemGlow attach failed: " + e.Message);
            }
        }

        // ───────────────────────── 品质 → 配色 / 参数 ─────────────────────────

        private static void EnsureColors()
        {
            if (_tierColors != null) return;
            Color[] arr = new Color[8];
            for (int i = 0; i < 8; i++)
            {
                string hex = (DredgeFishingMod.GradeHex != null && i < DredgeFishingMod.GradeHex.Length)
                    ? DredgeFishingMod.GradeHex[i] : "#FFFFFF";
                if (!ColorUtility.TryParseHtmlString(hex, out Color c)) c = Color.white;
                c.a = 1f;
                arr[i] = c;
            }
            _tierColors = arr;
            _sparkColors = new[]
            {
                Color.white,
                Color.white,
                Color.white,
                Color.Lerp(arr[3], Color.white, 0.55f),
                new Color(1f, 214f / 255f, 236f / 255f, 1f),
                new Color(235f / 255f, 246f / 255f, 1f, 1f),
                new Color(1f, 240f / 255f, 185f / 255f, 1f),
                new Color(216f / 255f, 190f / 255f, 1f, 1f),
            };
        }

        public static float AlphaFor(int grade) { return TierAlpha[Mathf.Clamp(grade, 0, 7)]; }
        public static float SpeedFor(int grade) { return TierSpeed[Mathf.Clamp(grade, 0, 7)]; }
        public static int SparksFor(int grade) { return TierSparks[Mathf.Clamp(grade, 0, 7)]; }

        public static Color SparkColorFor(int grade)
        {
            EnsureColors();
            return _sparkColors[Mathf.Clamp(grade, 0, 7)];
        }

        /// <summary>按品质取光晕颜色；棱彩缓慢彩光流转、传说金辉呼吸。</summary>
        public static Color TierColorFor(int grade, float t)
        {
            EnsureColors();
            int g = Mathf.Clamp(grade, 0, 7);
            if (g == 5)
            {
                float h = 0.48f + 0.45f * (0.5f + 0.5f * Mathf.Sin(t * (2f * Mathf.PI / 6.5f)));
                Color c = Color.HSVToRGB(Mathf.Repeat(h, 1f), 0.46f, 1f);
                c.a = 1f;
                return c;
            }
            if (g == 6)
            {
                float k = 0.5f + 0.5f * Mathf.Sin(t * (2f * Mathf.PI / 3.4f));
                return new Color(1f, (210f + 38f * k) / 255f, (77f + 90f * k) / 255f, 1f);
            }
            return _tierColors[g];
        }

        // ───────────────────────── 光晕贴图生成 ─────────────────────────

        private static int CacheKey(Texture2D tex, Rect r)
        {
            return (tex.GetInstanceID() * 397) ^ (Mathf.RoundToInt(r.x) * 31 + Mathf.RoundToInt(r.y) * 17 +
                                                  Mathf.RoundToInt(r.width) * 7 + Mathf.RoundToInt(r.height));
        }

        private static string CacheKeyStr(Texture2D tex, Rect r)
        {
            return CacheKey(tex, r).ToString();
        }

        public static GlowMask GetMask(Sprite sprite)
        {
            if (sprite == null) return null;
            Texture2D tex = sprite.texture;
            if (tex == null) return null;
            Rect r = sprite.rect;
            string key = CacheKeyStr(tex, r);
            if (_maskCache.TryGetValue(key, out GlowMask cached)) return cached;
            if (_maskFailed.Contains(key)) return null;
            try
            {
                GlowMask mask = BuildMask(tex, r, sprite.name);
                if (mask == null)
                {
                    _maskFailed.Add(key);
                    return null;
                }
                _maskCache[key] = mask;
                return mask;
            }
            catch (Exception e)
            {
                _maskFailed.Add(key);
                Debug.LogWarning("[DredgeFishing] FishItemGlow mask build failed (" + sprite.name + "): " + e.Message);
                return null;
            }
        }

        /// <summary>确定性整数哈希 → [0,1]，用于每条光芒射线的状态（避免每次启动光效跳变）。</summary>
        private static float RayHash(int k)
        {
            unchecked
            {
                uint h = (uint)(k * 374761393 + 668265263);
                h = (h ^ (h >> 13)) * 1274126177u;
                h ^= h >> 16;
                return (h & 0xFFFFFFu) / 16777215f;
            }
        }

        private static GlowMask BuildMask(Texture2D tex, Rect r, string spriteName)
        {
            if (!tex.isReadable) return null;
            int tw = tex.width, th = tex.height;
            int rx = Mathf.Clamp(Mathf.RoundToInt(r.x), 0, tw - 1);
            int ry = Mathf.Clamp(Mathf.RoundToInt(r.y), 0, th - 1);
            int rw = Mathf.Clamp(Mathf.RoundToInt(r.width), 1, tw - rx);
            int rh = Mathf.Clamp(Mathf.RoundToInt(r.height), 1, th - ry);
            Color32[] px = tex.GetPixels32();
            if (px == null || px.Length < tw * th) return null;

            float s = Mathf.Min(1f, MaxGlowDim / (float)Mathf.Max(rw, rh));
            int gw = Mathf.Max(2, Mathf.RoundToInt(rw * s));
            int gh = Mathf.Max(2, Mathf.RoundToInt(rh * s));
            int pad = Mathf.Max(7, Mathf.RoundToInt(Mathf.Min(gw, gh) * PadFraction));
            int pw = gw + 2 * pad;
            int ph = gh + 2 * pad;

            bool[] solid = new bool[pw * ph];
            for (int gy = 0; gy < gh; gy++)
            {
                int sy0 = ry + Mathf.Min(rh - 1, (int)((long)gy * rh / gh));
                int sy1 = ry + Mathf.Min(rh - 1, (int)((long)(gy + 1) * rh / gh));
                if (sy1 < sy0) sy1 = sy0;
                for (int gx = 0; gx < gw; gx++)
                {
                    int sx0 = rx + Mathf.Min(rw - 1, (int)((long)gx * rw / gw));
                    int sx1 = rx + Mathf.Min(rw - 1, (int)((long)(gx + 1) * rw / gw));
                    if (sx1 < sx0) sx1 = sx0;
                    // 取源区域四角最大 alpha，细鳍、触须在降采样时不会丢
                    byte a = (byte)Mathf.Max(
                        Mathf.Max(px[sy0 * tw + sx0].a, px[sy0 * tw + sx1].a),
                        Mathf.Max(px[sy1 * tw + sx0].a, px[sy1 * tw + sx1].a));
                    if (a > 26) solid[(gy + pad) * pw + (gx + pad)] = true;
                }
            }

            // 两遍 Chamfer 距离变换：每个像素到最近实心像素的距离（贴图像素）
            const float INF = 1e9f;
            float[] dist = new float[pw * ph];
            for (int i = 0; i < dist.Length; i++) dist[i] = solid[i] ? 0f : INF;
            const float A = 1f;
            const float B = 1.41421356f;
            for (int y = 0; y < ph; y++)
            {
                int row = y * pw;
                for (int x = 0; x < pw; x++)
                {
                    int i = row + x;
                    float v = dist[i];
                    if (v <= 0f) continue;
                    if (x > 0) v = Mathf.Min(v, dist[i - 1] + A);
                    if (y > 0)
                    {
                        v = Mathf.Min(v, dist[i - pw] + A);
                        if (x > 0) v = Mathf.Min(v, dist[i - pw - 1] + B);
                        if (x + 1 < pw) v = Mathf.Min(v, dist[i - pw + 1] + B);
                    }
                    dist[i] = v;
                }
            }
            for (int y = ph - 1; y >= 0; y--)
            {
                int row = y * pw;
                for (int x = pw - 1; x >= 0; x--)
                {
                    int i = row + x;
                    float v = dist[i];
                    if (v <= 0f) continue;
                    if (x + 1 < pw) v = Mathf.Min(v, dist[i + 1] + A);
                    if (y + 1 < ph)
                    {
                        v = Mathf.Min(v, dist[i + pw] + A);
                        if (x + 1 < pw) v = Mathf.Min(v, dist[i + pw + 1] + B);
                        if (x > 0) v = Mathf.Min(v, dist[i + pw - 1] + B);
                    }
                    dist[i] = v;
                }
            }

            Color32[] outPx = new Color32[pw * ph];

            // v3.19.0 外圈光芒射线：以轮廓质心为中心把一圈均匀分成 RayBins 个角度扇区，
            // 每个扇区用确定性哈希决定「这一束」是否点亮、强度与长度；射线从轮廓外沿（d>0.8）向外衰减，
            // 与内圈亮晕叠加；solid 像素 alpha 恒为 0，所以鱼身贴图始终完整可见。
            int solidCount = 0;
            float sumSx = 0f, sumSy = 0f;
            for (int y = 0; y < ph; y++)
            {
                int row = y * pw;
                for (int x = 0; x < pw; x++)
                {
                    if (solid[row + x]) { solidCount++; sumSx += x; sumSy += y; }
                }
            }
            if (solidCount == 0) return null;
            float[] rayS = new float[RayBins];
            float[] rayL = new float[RayBins];
            for (int k = 0; k < RayBins; k++)
            {
                float h1 = RayHash(k * 7 + 13);
                float h2 = RayHash(k * 13 + 101);
                rayS[k] = h1 < RayThreshold ? 0f : (0.50f + 0.50f * (h1 - RayThreshold) / (1f - RayThreshold));
                rayL[k] = 0.72f + 0.28f * h2;
            }
            float cx = sumSx / solidCount + 0.5f;
            float cy = sumSy / solidCount + 0.5f;
            float invHx = 1f / Mathf.Max(1f, gw * 0.5f);
            float invHy = 1f / Mathf.Max(1f, gh * 0.5f);
            float baseDen = pad * 0.74f + 0.5f;
            float rayScale = RayBins / (2f * Mathf.PI);
            const float rayMul = 0.82f;

            for (int i = 0; i < outPx.Length; i++)
            {
                int y = i / pw;
                int x = i - y * pw;
                if (solid[i])
                {
                    outPx[i] = new Color32(255, 255, 255, 0);
                    continue;
                }
                float d = dist[i];
                // 内圈亮晕：紧贴轮廓最亮，向外平滑衰减
                float t = Mathf.Clamp01(1f - (d - 0.5f) / baseDen);
                float alpha = 0.96f * Mathf.Pow(t, 1.75f);
                float kk = (d - 1.25f) / 1.9f;
                alpha += 0.55f * Mathf.Exp(-(kk * kk));
                // 外圈光芒射线
                if (d > 0.8f)
                {
                    float ang = Mathf.Atan2((y + 0.5f - cy) * invHy, (x + 0.5f - cx) * invHx);
                    float u = (ang + Mathf.PI) * rayScale;
                    int bi = (int)u;
                    if (bi < 0) bi = 0; else if (bi >= RayBins) bi = RayBins - 1;
                    float bf = Mathf.Clamp01(u - bi);
                    int k1 = bi + 1; if (k1 >= RayBins) k1 = 0;
                    float sm = bf * bf * (3f - 2f * bf);
                    float st = rayS[bi] + (rayS[k1] - rayS[bi]) * sm;
                    float w = 1f - Mathf.Abs(bf - 0.5f) * 2f;
                    if (w > 0f && st > 0.0001f)
                    {
                        float beam = st * Mathf.Pow(w, 2.6f);
                        if (beam > 0.001f)
                        {
                            float rlen = Mathf.Max(1.5f, pad * rayL[bi]);
                            float rf = Mathf.Clamp01(1f - (d - 0.8f) / rlen);
                            alpha += rayMul * beam * Mathf.Pow(rf, 1.35f);
                        }
                    }
                }
                byte ab = (byte)Mathf.RoundToInt(Mathf.Clamp01(alpha) * 255f);
                // 纹理是白色，最终颜色由 Image.color 按品质染色
                // v3.19.0：不再翻转行序——y=0 对应源贴图最底一行（GetPixels32 / SetPixels32 同为自下而上），
                // 与 background 的显示朝向逐像素对齐（旧版 di=(ph-1-y)*pw+x 会把光晕上下镜像）。
                outPx[i] = new Color32(255, 255, 255, ab);
            }

            Texture2D glowTex = new Texture2D(pw, ph, TextureFormat.RGBA32, false);
            glowTex.name = "dredge_fish_glow_" + spriteName;
            glowTex.filterMode = FilterMode.Bilinear;
            glowTex.wrapMode = TextureWrapMode.Clamp;
            glowTex.hideFlags = HideFlags.HideAndDontSave;
            glowTex.SetPixels32(outPx);
            glowTex.Apply(false, false);

            Sprite sp = Sprite.Create(glowTex, new Rect(0f, 0f, pw, ph), new Vector2(0.5f, 0.5f), 100f, 0,
                SpriteMeshType.FullRect);
            sp.name = "dredge_fish_glow_" + spriteName;
            sp.hideFlags = HideFlags.HideAndDontSave;

            return new GlowMask { Sprite = sp, PadPx = pad, GlowW = gw, GlowH = gh };
        }

        public static Sprite GetStarSprite()
        {
            if (_starSprite != null) return _starSprite;
            if (_starFailed) return null;
            try
            {
                const int size = 48;
                Color32[] px = new Color32[size * size];
                float half = (size - 1) * 0.5f;
                for (int y = 0; y < size; y++)
                {
                    float yy = y - half;
                    for (int x = 0; x < size; x++)
                    {
                        float xx = x - half;
                        float rr = Mathf.Sqrt(xx * xx + yy * yy);
                        float core = Mathf.Exp(-((rr / (size * 0.075f)) * (rr / (size * 0.075f))));
                        float rayH = Mathf.Exp(-((yy / (size * 0.050f)) * (yy / (size * 0.050f)))) *
                                     Mathf.Exp(-((xx / (size * 0.30f)) * (xx / (size * 0.30f))));
                        float rayV = Mathf.Exp(-((xx / (size * 0.050f)) * (xx / (size * 0.050f)))) *
                                     Mathf.Exp(-((yy / (size * 0.30f)) * (yy / (size * 0.30f))));
                        float halo = 0.30f * Mathf.Exp(-((rr / (size * 0.17f)) * (rr / (size * 0.17f))));
                        float a = Mathf.Clamp01(core * 0.95f + 0.85f * Mathf.Max(rayH, rayV) + halo);
                        px[y * size + x] = new Color32(255, 255, 255, (byte)Mathf.RoundToInt(a * 255f));
                    }
                }
                Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
                tex.name = "dredge_fish_glow_star";
                tex.filterMode = FilterMode.Bilinear;
                tex.wrapMode = TextureWrapMode.Clamp;
                tex.hideFlags = HideFlags.HideAndDontSave;
                tex.SetPixels32(px);
                tex.Apply(false, false);
                _starSprite = Sprite.Create(tex, new Rect(0f, 0f, size, size), new Vector2(0.5f, 0.5f), 100f, 0,
                    SpriteMeshType.FullRect);
                _starSprite.name = "dredge_fish_glow_star";
                _starSprite.hideFlags = HideFlags.HideAndDontSave;
                return _starSprite;
            }
            catch (Exception e)
            {
                _starFailed = true;
                Debug.LogWarning("[DredgeFishing] FishItemGlow star sprite failed: " + e.Message);
                return null;
            }
        }
    }

    /// <summary>挂在每个鱼物品 handler 上的发光驱动：同步几何、颜色、呼吸与星芒动画。</summary>
    public sealed class FishItemGlowRunner : MonoBehaviour
    {
        private sealed class Layer
        {
            public RectTransform Rot;
            public RectTransform Bg;
            public Image BgImg;
            public Image Glow;
            public Image[] Sparks;
            public Sprite LastSprite;
            public FishItemGlow.GlowMask Mask;
            public bool Visible;
            public int SparkCount = -1;
            public Vector2 LastSize;
            public Vector2 LastBgPos;
            public Quaternion LastBgRot = Quaternion.identity;
            public Vector3 LastBgScale = Vector3.one;
            public Vector2 LastRotCenter;
            public bool GeoDirty = true;
        }

        private GameItemElement _el;
        private Layer _real;
        private Layer _fake;
        private int _grade = -1;
        private float _phase;
        private float _nextGradePoll;
        private float _nextAnim;
        private bool _needAnim = true;
        private bool _broken;

        public void Init(GameItemElement el)
        {
            _el = el;
            _phase = ((GetInstanceID() & 1023) / 1024f) * Mathf.PI * 2f;
            _nextGradePoll = Time.unscaledTime + 0.15f + (_phase / (Mathf.PI * 2f)) * 0.35f;
            _real = MakeLayer(el.rotator != null ? el.rotator.rectTransform : null,
                el.background != null ? el.background.rectTransform : null,
                el.background != null ? el.background.image : null);
            if (_real.Rot != null && _real.Bg != null && _real.BgImg != null)
                CreateLayerChildren(_real, "FishItemGlow");
            // 拖拽鬼影的光效按需创建（第一次拖起这条鱼时才建节点），平时不占节点
            _fake = MakeLayer(el.fakeRotator != null ? el.fakeRotator.rectTransform : null,
                el.fakeBackground != null ? el.fakeBackground.rectTransform : null,
                el.fakeBackground != null ? el.fakeBackground.image : null);
            if (_real.Rot == null || _real.Bg == null || _real.BgImg == null) _broken = true;
            try { _grade = Mathf.Clamp(DredgeFishingMod.GradeForItem(el), 0, 7); }
            catch { _grade = 0; }
        }

        private static Layer MakeLayer(RectTransform rot, RectTransform bg, Image bgImg)
        {
            return new Layer { Rot = rot, Bg = bg, BgImg = bgImg, Sparks = new Image[FishItemGlow.MaxSparks] };
        }

        private static void CreateLayerChildren(Layer layer, string name)
        {
            if (layer == null || layer.Rot == null || layer.Bg == null || layer.Glow != null) return;
            layer.Glow = CreateChildImage(layer.Rot, layer.Bg, name);
            Sprite star = FishItemGlow.GetStarSprite();
            for (int i = 0; i < layer.Sparks.Length; i++)
            {
                Image sp = CreateChildImage(layer.Rot, layer.Bg, name + "Spark" + i);
                if (star != null && sp != null) sp.sprite = star;
                layer.Sparks[i] = sp;
            }
        }

        private static Image CreateChildImage(RectTransform parent, RectTransform bg, string name)
        {
            GameObject go = new GameObject(name, typeof(RectTransform));
            RectTransform rt = go.GetComponent<RectTransform>();
            rt.SetParent(parent, false);
            rt.anchorMin = new Vector2(0.5f, 0.5f);
            rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = Vector2.zero;
            rt.sizeDelta = new Vector2(8f, 8f);
            rt.localRotation = Quaternion.identity;
            rt.localScale = Vector3.one;
            Image img = go.AddComponent<Image>();
            img.raycastTarget = false;
            img.maskable = true;
            img.type = Image.Type.Simple;
            img.preserveAspect = false;
            img.color = new Color(1f, 1f, 1f, 0f);
            img.enabled = false;
            // 插到 background 之前：在鱼贴图下层渲染（即使星芒落在鱼身上也会被鱼体自然挡住）
            rt.SetSiblingIndex(bg.GetSiblingIndex());
            go.SetActive(false);
            return img;
        }

        private void OnDestroy()
        {
            // 生成的贴图/精灵由 FishItemGlow 静态缓存持有（HideAndDontSave），这里不销毁共享资源。
            _el = null;
        }

        private void LateUpdate()
        {
            if (_broken || _el == null) return;
            float now = Time.unscaledTime;

            if (now >= _nextGradePoll)
            {
                _nextGradePoll = now + 0.4f;
                if (DredgeFishingMod.FindFishRecord(_el.identifier) == null)
                {
                    // 元素被复用于非鱼物品时不再发光
                    _broken = true;
                    if (_real != null && _real.Visible) { _real.Visible = false; SetLayerActive(_real, false); }
                    if (_fake != null && _fake.Visible) { _fake.Visible = false; SetLayerActive(_fake, false); }
                    return;
                }
                int g;
                try { g = DredgeFishingMod.GradeForItem(_el); }
                catch { g = _grade < 0 ? 0 : _grade; }
                g = Mathf.Clamp(g, 0, 7);
                if (g != _grade)
                {
                    _grade = g;
                    _needAnim = true;
                    if (_real != null) _real.GeoDirty = true;
                    if (_fake != null) _fake.GeoDirty = true;
                }
            }
            if (_grade < 0) return;

            bool animTick = now >= _nextAnim || _needAnim;
            if (animTick)
            {
                _nextAnim = now + 0.05f;
                _needAnim = false;
            }

            UpdateLayer(_real, now, animTick);
            bool fakeAnim = animTick;
            if (_fake != null && _fake.Glow == null && _fake.Rot != null && _fake.Rot.gameObject.activeInHierarchy)
            {
                // 第一次拖起这条鱼：给拖拽鬼影补上同品质光效
                CreateLayerChildren(_fake, "FishItemGlowFake");
                _fake.GeoDirty = true;
                _fake.SparkCount = -1;
                fakeAnim = true;
            }
            UpdateLayer(_fake, now, fakeAnim);
        }

        private void UpdateLayer(Layer layer, float now, bool animTick)
        {
            if (layer == null || layer.Rot == null || layer.Bg == null || layer.BgImg == null) return;
            if (layer.Glow == null) return;

            Image bgImg = layer.BgImg;
            Sprite sprite = bgImg.sprite;
            bool visible = bgImg.enabled && layer.Bg.gameObject.activeInHierarchy &&
                           bgImg.color.a > 0.02f && sprite != null && layer.Rot.gameObject.activeInHierarchy;

            if (!visible)
            {
                if (layer.Visible)
                {
                    layer.Visible = false;
                    SetLayerActive(layer, false);
                }
                layer.LastSprite = null;
                return;
            }

            if (sprite != layer.LastSprite)
            {
                layer.LastSprite = sprite;
                layer.Mask = FishItemGlow.GetMask(sprite);
                layer.GeoDirty = true;
                if (layer.Mask == null)
                {
                    if (layer.Visible)
                    {
                        layer.Visible = false;
                        SetLayerActive(layer, false);
                    }
                    return;
                }
                layer.Glow.sprite = layer.Mask.Sprite;
            }
            if (layer.Mask == null) return;

            Rect br = layer.Bg.rect;
            Vector3 localCenter3 = layer.Rot.InverseTransformPoint(layer.Bg.TransformPoint(br.center));
            Vector2 bgCenter = new Vector2(localCenter3.x, localCenter3.y);
            Vector2 rotCenter = layer.Rot.rect.center;
            Vector2 bgPos = layer.Bg.anchoredPosition;
            Quaternion bgRot = layer.Bg.localRotation;
            Vector3 bgScale = layer.Bg.localScale;

            bool geoChanged = layer.GeoDirty ||
                              layer.LastSize != br.size ||
                              layer.LastBgPos != bgPos ||
                              layer.LastBgRot != bgRot ||
                              layer.LastBgScale != bgScale ||
                              layer.LastRotCenter != rotCenter;
            if (geoChanged)
            {
                layer.GeoDirty = false;
                layer.LastSize = br.size;
                layer.LastBgPos = bgPos;
                layer.LastBgRot = bgRot;
                layer.LastBgScale = bgScale;
                layer.LastRotCenter = rotCenter;
                ApplyGeometry(layer, bgCenter - rotCenter, br.size);
            }

            if (!layer.Visible)
            {
                layer.Visible = true;
                SetLayerActive(layer, true);
                animTick = true;
            }

            if (animTick || geoChanged)
            {
                ApplyAnimation(layer, bgCenter - rotCenter, br.size, bgImg.color, now);
            }
        }

        private void SetLayerActive(Layer layer, bool active)
        {
            if (layer.Glow != null)
            {
                layer.Glow.enabled = active;
                if (layer.Glow.gameObject.activeSelf != active) layer.Glow.gameObject.SetActive(active);
            }
            int want = active ? FishItemGlow.SparksFor(_grade) : 0;
            if (layer.SparkCount != want)
            {
                layer.SparkCount = want;
                for (int i = 0; i < layer.Sparks.Length; i++)
                {
                    Image sp = layer.Sparks[i];
                    if (sp == null) continue;
                    bool on = i < want && sp.sprite != null;
                    sp.enabled = on;
                    if (sp.gameObject.activeSelf != on) sp.gameObject.SetActive(on);
                }
            }
        }

        private void ApplyGeometry(Layer layer, Vector2 offset, Vector2 bgSize)
        {
            FishItemGlow.GlowMask m = layer.Mask;
            if (m == null) return;
            float extX = bgSize.x * m.PadPx / Mathf.Max(1, m.GlowW);
            float extY = bgSize.y * m.PadPx / Mathf.Max(1, m.GlowH);
            RectTransform grt = layer.Glow.rectTransform;
            grt.anchoredPosition = offset;
            grt.sizeDelta = new Vector2(bgSize.x + 2f * extX, bgSize.y + 2f * extY);
            grt.localRotation = layer.Bg.localRotation;
            grt.localScale = layer.Bg.localScale;
        }

        private void ApplyAnimation(Layer layer, Vector2 offset, Vector2 bgSize, Color bgColor, float now)
        {
            int grade = _grade;
            float t = now + _phase;
            float speed = FishItemGlow.SpeedFor(grade);
            float breath = Pulse(grade, t);
            // 背景被置灰/半透明（商店买不起、拖拽鬼影、隐藏中）时，光效同比变暗
            float lum = Mathf.Clamp01(Mathf.Max(bgColor.r, Mathf.Max(bgColor.g, bgColor.b)));
            float visMul = Mathf.Clamp01(bgColor.a * lum);

            Color baseCol = FishItemGlow.TierColorFor(grade, t);
            float alpha = FishItemGlow.AlphaFor(grade) * breath * visMul;
            layer.Glow.color = new Color(baseCol.r, baseCol.g, baseCol.b, Mathf.Clamp01(alpha));

            // 呼吸时轮廓光会极轻微地“吸一口气”
            float scale = 1f + 0.040f * Mathf.Sin(t * speed - 0.6f);
            layer.Glow.rectTransform.localScale = layer.Bg.localScale * scale;

            int n = FishItemGlow.SparksFor(grade);
            if (layer.SparkCount != (layer.Visible ? n : 0))
            {
                // 品质刚变化时同步星芒个数
                int want = layer.Visible ? n : 0;
                layer.SparkCount = want;
                for (int i = 0; i < layer.Sparks.Length; i++)
                {
                    Image sp = layer.Sparks[i];
                    if (sp == null) continue;
                    bool on = i < want && sp.sprite != null;
                    sp.enabled = on;
                    if (sp.gameObject.activeSelf != on) sp.gameObject.SetActive(on);
                }
            }
            if (n <= 0) return;

            float cell = 64f;
            try { if (UISettings.current != null) cell = Mathf.Max(16f, UISettings.current.gridSize); } catch { }
            float baseSize = Mathf.Clamp(cell * 0.20f, 4f, 30f);
            Color sparkCol = FishItemGlow.SparkColorFor(grade);
            float sparkAlphaMul = visMul * (grade >= 5 ? 0.9f : 0.8f);
            for (int i = 0; i < n && i < layer.Sparks.Length; i++)
            {
                Image sp = layer.Sparks[i];
                if (sp == null || sp.sprite == null) continue;
                Vector2 anchor = FishItemGlowAnchor(i);
                float ph = 1.7f + i * 1.9f;
                float tw = 0.5f + 0.5f * Mathf.Sin(t * 1.55f + ph);
                float sc = 0.50f + 0.55f * tw;
                float alpha2 = (0.35f + 0.65f * tw) * sparkAlphaMul;
                float size = baseSize * sc * 2f;
                RectTransform srt = sp.rectTransform;
                Vector2 drift = new Vector2(Mathf.Sin(t * 0.7f + ph) * baseSize * 0.11f,
                    Mathf.Cos(t * 0.6f + ph * 1.3f) * baseSize * 0.11f);
                srt.anchoredPosition = offset + new Vector2(bgSize.x * anchor.x, bgSize.y * anchor.y) + drift;
                srt.sizeDelta = new Vector2(size, size);
                sp.color = new Color(sparkCol.r, sparkCol.g, sparkCol.b, Mathf.Clamp01(alpha2));
            }
        }

        private static Vector2 FishItemGlowAnchor(int i)
        {
            switch (i)
            {
                case 0: return new Vector2(-0.36f, -0.30f);
                case 1: return new Vector2(0.35f, 0.28f);
                default: return new Vector2(0.40f, -0.33f);
            }
        }

        private static float Pulse(int grade, float now)
        {
            float speed = FishItemGlow.SpeedFor(grade);
            float v = 0.90f + 0.10f * Mathf.Sin(now * speed);
            if (grade >= 3) v += 0.035f * Mathf.Sin(now * speed * 2.3f + 1.7f);
            return Mathf.Clamp(v, 0.66f, 1f);
        }
    }

    [HarmonyPatch(typeof(GameItemElement), MethodType.Constructor,
        new Type[] { typeof(string), typeof(string), typeof(string), typeof(PixelWindow) })]
    internal static class FishItemGlowCtorPatch
    {
        private static void Postfix(GameItemElement __instance)
        {
            FishItemGlow.TryAttach(__instance);
        }
    }
}