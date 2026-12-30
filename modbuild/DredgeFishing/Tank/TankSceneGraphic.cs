using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace DredgeFishing.Tank;

// 自研「深空科技鱼箱」动态水体的【静态层】：全部运行时程序化生成（无静态底图）。
// 设计坐标固定 160×160，按实际 rect 等比映射到控件的像素尺寸。
// 本图形只画不随时间变化的水体底色（只在尺寸变化时重建一次）：
//   深度渐变水体(6 色标) → 顶部透光光团 → 四周暗角 → 水面柔光带。
// 两个子节点依次叠在本层之上：
//   TankSceneryGraphic —— 缸底内景贴图（固定景物 + 随风摆动的水草）；
//   TankDynamicGraphic —— 斜射光柱、焦散、鱼影、气泡柱、浮游微粒、水面波光、玻璃边框（每帧重建）。
public sealed class TankSceneGraphic : MaskableGraphic
{
    internal float Phase;

    // 每条鱼在本帧的落影：x=鱼中心横向比例(0..1)，y=鱼中心纵向比例(0..1)，z=鱼身半宽比例(0..1)。
    // 由 TankView 每帧写入（动态层持有同一 List 引用）。
    internal readonly List<Vector3> Shadows = new List<Vector3>(8);

    internal const float DW = 160f;
    internal const float DH = 160f;

    // 内景贴图的沙面高度（设计坐标）：美术沙层约 10 像素（×0.8333 ≈ 8.3），鱼影与气泡柱从这里起算。
    internal const float GroundY = 11.5f;

    private TankBackdropGraphic backdropLayer;
    private TankSceneryGraphic sceneryLayer;
    private TankDynamicGraphic dynamicLayer;

    internal struct Painter
    {
        private readonly VertexHelper vh;
        private readonly float ox;
        private readonly float oy;
        private readonly float ux;
        private readonly float uy;

        internal Painter(VertexHelper vh, float ox, float oy, float ux, float uy)
        {
            this.vh = vh;
            this.ox = ox;
            this.oy = oy;
            this.ux = ux;
            this.uy = uy;
        }

        // 设计坐标轴对齐矩形，自动裁剪到 160×160 设计画面内（Graphic 不会自动裁剪，越界会画到别的面板上）。
        internal void Box(float x, float y, float w, float h, Color c)
        {
            float x0 = Mathf.Max(0f, x);
            float y0 = Mathf.Max(0f, y);
            float x1 = Mathf.Min(DW, x + w);
            float y1 = Mathf.Min(DH, y + h);
            if (x1 - x0 <= 0.001f || y1 - y0 <= 0.001f || c.a <= 0.001f) return;

            float ax = ox + x0 * ux;
            float ay = oy + y0 * uy;
            float bx = ox + x1 * ux;
            float by = oy + y1 * uy;
            int i = vh.currentVertCount;
            Color32 cc = c;
            vh.AddVert(new Vector3(ax, ay), cc, Vector4.zero);
            vh.AddVert(new Vector3(ax, by), cc, Vector4.zero);
            vh.AddVert(new Vector3(bx, by), cc, Vector4.zero);
            vh.AddVert(new Vector3(bx, ay), cc, Vector4.zero);
            vh.AddTriangle(i, i + 1, i + 2);
            vh.AddTriangle(i, i + 2, i + 3);
        }

        // 任意四边形：bl→br→tr→tl。用于斜射光柱、玻璃斜向反光条。
        internal void Quad(Vector2 bl, Vector2 br, Vector2 tr, Vector2 tl, Color c)
        {
            if (c.a <= 0.001f) return;
            int i = vh.currentVertCount;
            Color32 cc = c;
            vh.AddVert(new Vector3(ox + bl.x * ux, oy + bl.y * uy), cc, Vector4.zero);
            vh.AddVert(new Vector3(ox + br.x * ux, oy + br.y * uy), cc, Vector4.zero);
            vh.AddVert(new Vector3(ox + tr.x * ux, oy + tr.y * uy), cc, Vector4.zero);
            vh.AddVert(new Vector3(ox + tl.x * ux, oy + tl.y * uy), cc, Vector4.zero);
            vh.AddTriangle(i, i + 1, i + 2);
            vh.AddTriangle(i, i + 2, i + 3);
        }
    }

    internal static Color C(float r, float g, float b, float a = 1f)
    {
        return new Color(r, g, b, a);
    }

    // 深空水体 6 段渐变色标：k=0 箱底深靛 → k=1 水面浅碧。
    private static readonly float[] StopK = { 0f, 0.20f, 0.42f, 0.64f, 0.82f, 1f };
    private static readonly Color[] StopC =
    {
        new Color(0.010f, 0.040f, 0.095f),
        new Color(0.022f, 0.085f, 0.175f),
        new Color(0.038f, 0.150f, 0.265f),
        new Color(0.056f, 0.228f, 0.355f),
        new Color(0.088f, 0.330f, 0.430f),
        new Color(0.190f, 0.540f, 0.560f),
    };

    private static Color Water(float k)
    {
        for (int i = 0; i < StopK.Length - 1; i++)
        {
            if (k <= StopK[i + 1])
            {
                float f = Mathf.Clamp01((k - StopK[i]) / (StopK[i + 1] - StopK[i]));
                return Color.Lerp(StopC[i], StopC[i + 1], f);
            }
        }
        return StopC[StopC.Length - 1];
    }

    protected override void OnEnable()
    {
        base.OnEnable();
        EnsureLayers();
    }

    // 子层顺序：TankSceneGraphic（旧版渐变底色，仅兜底）→ Tank backdrop（v3.11.55 手绘内景底图）→ Tank dynamic（动态光效/气泡/鱼影/玻璃）；
    // 新底图加载成功时不再叠加旧的像素珊瑚内景贴图，只有底图缺失才回落到旧版「渐变 + scene_*.png」方案。
    private void EnsureLayers()
    {
        Transform parent = transform;
        if (parent == null) return;

        Texture2D backdrop = TankBackdropArtwork.Get();
        bool useBackdrop = backdrop != null;

        if (backdropLayer == null)
        {
            Transform existing = parent.Find("Tank backdrop");
            if (existing != null) backdropLayer = existing.GetComponent<TankBackdropGraphic>();
        }
        if (backdropLayer == null && useBackdrop)
        {
            GameObject go = new GameObject("Tank backdrop", typeof(RectTransform), typeof(CanvasRenderer), typeof(TankBackdropGraphic));
            go.transform.SetParent(parent, false);
            backdropLayer = go.GetComponent<TankBackdropGraphic>();
        }
        if (backdropLayer != null)
        {
            Stretch(backdropLayer.rectTransform);
            backdropLayer.raycastTarget = false;
            backdropLayer.Backdrop = backdrop;
            backdropLayer.color = Color.white;
            backdropLayer.gameObject.SetActive(useBackdrop);
            if (useBackdrop)
            {
                backdropLayer.SetVerticesDirty();
                backdropLayer.transform.SetSiblingIndex(0);
            }
        }

        if (!useBackdrop)
        {
            if (sceneryLayer == null)
            {
                Transform existing = parent.Find("Tank scenery");
                if (existing != null) sceneryLayer = existing.GetComponent<TankSceneryGraphic>();
            }
            if (sceneryLayer == null)
            {
                GameObject go = new GameObject("Tank scenery", typeof(RectTransform), typeof(CanvasRenderer), typeof(TankSceneryGraphic));
                go.transform.SetParent(parent, false);
                sceneryLayer = go.GetComponent<TankSceneryGraphic>();
            }
            Stretch(sceneryLayer.rectTransform);
            sceneryLayer.raycastTarget = false;
            sceneryLayer.EnsureArtwork();
            sceneryLayer.gameObject.SetActive(true);
            sceneryLayer.SetVerticesDirty();
            sceneryLayer.transform.SetSiblingIndex(0);
        }
        else if (sceneryLayer != null)
        {
            sceneryLayer.gameObject.SetActive(false);
        }

        if (dynamicLayer == null)
        {
            Transform existing = parent.Find("Tank dynamic");
            if (existing != null) dynamicLayer = existing.GetComponent<TankDynamicGraphic>();
        }
        if (dynamicLayer == null)
        {
            GameObject go = new GameObject("Tank dynamic", typeof(RectTransform), typeof(CanvasRenderer), typeof(TankDynamicGraphic));
            go.transform.SetParent(parent, false);
            dynamicLayer = go.GetComponent<TankDynamicGraphic>();
        }
        Stretch(dynamicLayer.rectTransform);
        dynamicLayer.raycastTarget = false;
        dynamicLayer.Shadows = Shadows;
        dynamicLayer.transform.SetAsLastSibling();
    }

    private static void Stretch(RectTransform rt)
    {
        if (rt == null) return;
        rt.anchorMin = Vector2.zero;
        rt.anchorMax = Vector2.one;
        rt.offsetMin = Vector2.zero;
        rt.offsetMax = Vector2.zero;
    }

    // TankView 每帧调用：只让内景层（水草摆动）与动态层重绘，静态水体保持不动。
    internal void Tick()
    {
        if (dynamicLayer == null) EnsureLayers();
        if (dynamicLayer == null) return;
        dynamicLayer.Phase = Phase;
        dynamicLayer.SetVerticesDirty();
        if (sceneryLayer != null && sceneryLayer.gameObject.activeSelf)
        {
            sceneryLayer.Phase = Phase;
            sceneryLayer.SetVerticesDirty();
        }
    }

    protected override void OnPopulateMesh(VertexHelper vh)
    {
        vh.Clear();
        if (TankBackdropArtwork.Get() != null) return; // 新手绘底图由 Tank backdrop 子层负责；本层只在缺底图时画旧版渐变兜底

        Rect rect = rectTransform.rect;
        float w = rect.width;
        float h = rect.height;
        if (w < 4f || h < 4f) return;

        Painter p = new Painter(vh, rect.xMin, rect.yMin, w / DW, h / DH);

        DrawWater(p);
        DrawVignette(p);
        DrawSurfaceBase(p);
    }

    // ---------- 水体渐变 + 顶部透光光团 ----------
    private static void DrawWater(Painter p)
    {
        const int bands = 48;
        float bh = DH / bands;
        for (int i = 0; i < bands; i++)
        {
            float k = (i + 0.5f) / bands;
            p.Box(0f, i * bh - 0.02f, DW, bh + 0.04f, Water(k));
        }

        // 顶部透光光团
        EllipseGlow(p, 80f, DH - 4f, 80f, 30f, C(0.55f, 0.95f, 0.92f, 0.045f), 3, 16);
        EllipseGlow(p, 26f, DH - 8f, 46f, 22f, C(0.60f, 0.98f, 0.95f, 0.040f), 2, 14);
        EllipseGlow(p, 134f, DH - 8f, 46f, 22f, C(0.60f, 0.98f, 0.95f, 0.040f), 2, 14);
    }

    private static void EllipseGlow(Painter p, float cx, float cy, float rx, float ry, Color c, int layers, int rows)
    {
        for (int l = 0; l < layers; l++)
        {
            float f = 1f - l * 0.28f;
            float stepY = 2f * ry / rows;
            for (int j = 0; j < rows; j++)
            {
                float kc = -1f + (j + 0.5f) * 2f / rows;
                float prof = Mathf.Sqrt(Mathf.Max(0f, 1f - kc * kc));
                float hw = rx * f * prof;
                if (hw < 1f) continue;
                p.Box(cx - hw, cy + kc * ry * f - stepY * 0.5f, hw * 2f, stepY, c);
            }
        }
    }

    // ---------- 四周暗角 ----------
    private static void DrawVignette(Painter p)
    {
        for (int i = 0; i < 10; i++)
        {
            float f = i / 10f;
            float a = 0.30f * Mathf.Pow(1f - f, 1.7f);
            p.Box(i * 1.5f, 0f, 1.5f, DH, C(0.004f, 0.015f, 0.035f, a));
            p.Box(DW - (i + 1) * 1.5f, 0f, 1.5f, DH, C(0.004f, 0.015f, 0.035f, a));
        }
        for (int i = 0; i < 10; i++)
        {
            float f = i / 10f;
            float a = 0.38f * Mathf.Pow(1f - f, 1.5f);
            p.Box(0f, i * 2.4f, DW, 2.4f, C(0.004f, 0.015f, 0.035f, a));
        }
    }

    // ---------- 水面柔光带（静态底；波光在动态层）----------
    private static void DrawSurfaceBase(Painter p)
    {
        p.Box(0f, DH - 18f, DW, 18f, C(0.55f, 0.95f, 0.90f, 0.026f));
        p.Box(0f, DH - 11f, DW, 11f, C(0.60f, 0.97f, 0.93f, 0.038f));
        p.Box(0f, DH - 5.5f, DW, 5.5f, C(0.70f, 1.0f, 0.96f, 0.055f));
    }
}

// v3.11.55：科技鱼箱的高清手绘内景底图（Textures/UI/tank_interior_bg.png，800×800 等比铺满 10×10 水体区域）。
// 一张 1:1 底图同时承载水面透光、深海渐变、焦散光束、礁石珊瑚海床与沉船，替代旧版「40 段纯色渐变 + 像素珊瑚抠图」；
// 动态层（TankDynamicGraphic）继续叠加流动光柱、浮游微粒、气泡、鱼影与玻璃反光，保证水是活的。
public sealed class TankBackdropGraphic : MaskableGraphic
{
    internal Texture2D Backdrop;

    public override Texture mainTexture
    {
        get { return Backdrop != null ? (Texture)Backdrop : Texture2D.whiteTexture; }
    }

    protected override void OnPopulateMesh(VertexHelper vh)
    {
        vh.Clear();
        if (Backdrop == null) return;
        Rect rect = rectTransform.rect;
        float w = rect.width;
        float h = rect.height;
        if (w < 4f || h < 4f) return;

        Color32 cc = color;
        int i = vh.currentVertCount;
        vh.AddVert(new Vector3(rect.xMin, rect.yMin), cc, new Vector4(0f, 0f, 0f, 0f));
        vh.AddVert(new Vector3(rect.xMin, rect.yMax), cc, new Vector4(0f, 1f, 0f, 0f));
        vh.AddVert(new Vector3(rect.xMax, rect.yMax), cc, new Vector4(1f, 1f, 0f, 0f));
        vh.AddVert(new Vector3(rect.xMax, rect.yMin), cc, new Vector4(1f, 0f, 0f, 0f));
        vh.AddTriangle(i, i + 1, i + 2);
        vh.AddTriangle(i, i + 2, i + 3);
    }
}

internal static class TankBackdropArtwork
{
    private static Texture2D cached;
    private static bool tried;

    internal static Texture2D Get()
    {
        if (tried) return cached;
        tried = true;
        try { cached = DredgeFishingMod.LoadUiTexture("tank_interior_bg.png", false); }
        catch { cached = null; }
        return cached;
    }
}