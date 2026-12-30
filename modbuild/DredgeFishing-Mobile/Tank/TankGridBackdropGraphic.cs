using UnityEngine;
using UnityEngine.UI;

namespace DredgeFishing.Tank;

// v3.11.61：科技鱼箱「管理」界面网格区底图 —— 直接复用 v3.11.55 观赏模式的深海全景底图（UI/tank_interior_bg.png，800×800），
// 只在上面叠一层上浅下深的轻度压暗 + 四周很轻的暗角，保证物品图标与类别彩框清晰可读；
// v3.11.63：彻底去掉网格线，管理界面也像一整张连续的水箱内景（无格线、无外框、无内圈方框、无逐格黑底）。
// 类别彩色圆角框与底部图例由 TankDecor 叠在上层。贴图缺失时回落旧版程序化深海青渐变（采样自玩法介绍图《养殖.png》，含柔光柱与小气泡）。
public sealed class TankGridBackdropGraphic : MaskableGraphic
{
    private const float DW = 160f;
    private const float DH = 160f;

    // 管理界面用的深海全景底图（由 TankView 绑定 TankBackdropArtwork.Get()，与观赏模式共用同一张缓存贴图）。
    internal Texture2D Backdrop;

    public override Texture mainTexture
    {
        get { return Backdrop != null ? (Texture)Backdrop : Texture2D.whiteTexture; }
    }

    // ---------- 兜底渐变（仅当底图缺失时使用）----------
    // 渐变（k=0 箱底 → k=1 箱顶），取自介绍图空单元格采样：
    // #062033 → #0A374F → #0C405A → #0E4B62 → #11566C
    private static readonly float[] StopK = { 0f, 0.24f, 0.48f, 0.72f, 1f };
    private static readonly Color[] StopC =
    {
        new Color32(6, 32, 51, 255),
        new Color32(10, 55, 79, 255),
        new Color32(12, 64, 90, 255),
        new Color32(14, 75, 98, 255),
        new Color32(17, 86, 108, 255),
    };

    private static readonly Color BeamColor = new Color(0.50f, 0.88f, 0.93f, 1f);
    private static readonly Color BubbleColor = new Color(0.66f, 0.93f, 0.98f, 0.22f);
    // 管理底图压暗色（藏青黑）：让全景底图稍稍退后，物品与彩框更突出。
    private static readonly Color DimColor = new Color32(4, 16, 28, 255);

    // 气泡圆环（设计坐标，y 自底向上）：cx, cy, 半径（兜底渐变时使用）。
    private static readonly float[] Bubbles =
    {
        24f, 118f, 1.4f,
        140f, 104f, 1.1f,
        66f, 70f, 1.3f,
        124f, 40f, 1.1f,
        38f, 26f, 1.0f,
        104f, 136f, 1.0f,
        148f, 22f, 0.9f,
        12f, 58f, 0.9f,
    };

    private static Color Gradient(float k)
    {
        k = Mathf.Clamp01(k);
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

    private struct Painter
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

        internal void Box(float x, float y, float w, float h, Color c)
        {
            if (w <= 0f || h <= 0f || c.a <= 0.001f) return;
            Quad(new Vector2(x, y), new Vector2(x + w, y), new Vector2(x + w, y + h), new Vector2(x, y + h), c);
        }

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

        // 空心圆环（小气泡）：内半径 r - t/2，外半径 r + t/2。
        internal void Ring(float cx, float cy, float radius, float thickness, Color c, int segments = 12)
        {
            if (c.a <= 0.001f || radius <= 0f || thickness <= 0f) return;
            float rOut = radius + thickness * 0.5f;
            float rIn = Mathf.Max(0.01f, radius - thickness * 0.5f);
            for (int s = 0; s < segments; s++)
            {
                float a0 = (s / (float)segments) * Mathf.PI * 2f;
                float a1 = ((s + 1) / (float)segments) * Mathf.PI * 2f;
                float c0 = Mathf.Cos(a0), s0 = Mathf.Sin(a0), c1 = Mathf.Cos(a1), s1 = Mathf.Sin(a1);
                Vector2 i0 = new Vector2(cx + c0 * rIn, cy + s0 * rIn);
                Vector2 o0 = new Vector2(cx + c0 * rOut, cy + s0 * rOut);
                Vector2 o1 = new Vector2(cx + c1 * rOut, cy + s1 * rOut);
                Vector2 i1 = new Vector2(cx + c1 * rIn, cy + s1 * rIn);
                Quad(i0, o0, o1, i1, c);
            }
        }
    }

    protected override void OnPopulateMesh(VertexHelper vh)
    {
        vh.Clear();
        Rect r = rectTransform.rect;
        if (r.width <= 0.01f || r.height <= 0.01f) return;
        Painter p = new Painter(vh, r.xMin, r.yMin, r.width / DW, r.height / DH);

        if (Backdrop != null)
        {
            // —— 主路径：与观赏模式同一张深海全景底图 ——
            // 1) 整幅 1:1 铺满 160×160 设计区（800×800 贴图；扩容后随画布等比铺满新尺寸，无拉伸变形）。
            DrawBackdrop(vh, r);
            // 2) 上浅下深的轻度压暗（顶部 0.20 → 底部 0.34），让物品图标与彩框不被高饱和画面吃掉。
            DrawManageDim(p);
            // 3) 四周很轻的暗角，让水体与凹槽面板自然衔接。
            DrawManageVignette(p);
            // v3.11.63：不画任何网格线 —— 管理界面也呈一整片连续的水箱内景。
            return;
        }

        // —— 兜底：底图缺失时回落到旧版程序化深海青渐变 ——
        // 1) 垂直深海青渐变（48 段，每段色差 < 2，看不出色带）。
        const int bands = 48;
        float bandH = DH / bands;
        for (int i = 0; i < bands; i++)
        {
            float k = (i + 0.5f) / bands;
            p.Box(0f, i * bandH, DW, bandH + 0.03f, Gradient(k));
        }

        // 2) 箱顶水面透光（贴顶最亮，向下两格内渐隐）。
        for (int i = 0; i < 6; i++)
        {
            float a = 0.013f * (6 - i);
            p.Box(0f, DH - (i + 1) * 2f, DW, 2.03f, new Color(0.45f, 0.86f, 0.90f, a));
        }

        // 3) 宽幅斜射柔光柱（多层同向叠加出软边）。
        Beam(p, 92f, 26f, 34f, 34f, 0.019f);
        Beam(p, 146f, 14f, 104f, 22f, 0.015f);
        Beam(p, 52f, 10f, 16f, 12f, 0.013f);

        // 4) 四周很轻的暗角（箱底最深，两侧略收），让玻璃水体有纵深。
        const int vignette = 12;
        for (int i = 0; i < vignette; i++)
        {
            float t = 1f - i / (float)vignette;
            float a = 0.014f * t;
            p.Box(0f, i * 2f, DW, 2.03f, new Color(0f, 0f, 0f, a));
        }
        p.Box(0f, 0f, 4f, DH, new Color(0f, 0f, 0f, 0.045f));
        p.Box(DW - 4f, 0f, 4f, DH, new Color(0f, 0f, 0f, 0.045f));

        // 5) 少量空心小气泡（v3.11.63 起不再画网格线）。
        for (int i = 0; i + 2 < Bubbles.Length; i += 3)
        {
            p.Ring(Bubbles[i], Bubbles[i + 1], Bubbles[i + 2], 0.55f, BubbleColor);
        }
    }

    // 贴图整幅铺满（UV 0..1）。注意：用独立的四顶点带 UV，不能走 Painter.Quad（那套 UV 为 0）。
    private void DrawBackdrop(VertexHelper vh, Rect r)
    {
        Color32 cc = color;
        int i = vh.currentVertCount;
        vh.AddVert(new Vector3(r.xMin, r.yMin), cc, new Vector4(0f, 0f, 0f, 0f));
        vh.AddVert(new Vector3(r.xMin, r.yMax), cc, new Vector4(0f, 1f, 0f, 0f));
        vh.AddVert(new Vector3(r.xMax, r.yMax), cc, new Vector4(1f, 1f, 0f, 0f));
        vh.AddVert(new Vector3(r.xMax, r.yMin), cc, new Vector4(1f, 0f, 0f, 0f));
        vh.AddTriangle(i, i + 1, i + 2);
        vh.AddTriangle(i, i + 2, i + 3);
    }

    // 压暗：24 段垂直渐变，箱底 0.34 → 箱顶 0.20（保留水面透光感）。
    private static void DrawManageDim(Painter p)
    {
        const int bands = 24;
        float bh = DH / bands;
        for (int i = 0; i < bands; i++)
        {
            float k = (i + 0.5f) / bands;
            float a = Mathf.Lerp(0.34f, 0.20f, k);
            p.Box(0f, i * bh, DW, bh + 0.03f, new Color(DimColor.r, DimColor.g, DimColor.b, a));
        }
    }

    // 四周 4 逻辑像素宽的轻暗角，8 步渐隐；只压暗不描边（不产生任何可见外框）。
    private static void DrawManageVignette(Painter p)
    {
        const int steps = 8;
        const float width = 4f;
        float sw = width / steps;
        for (int i = 0; i < steps; i++)
        {
            float f = 1f - (i + 0.5f) / steps;
            float a = 0.30f * Mathf.Pow(f, 1.6f);
            Color c = new Color(DimColor.r, DimColor.g, DimColor.b, a);
            p.Box(i * sw, 0f, sw, DH, c);
            p.Box(DW - (i + 1) * sw, 0f, sw, DH, c);
            p.Box(0f, i * sw, DW, sw, c);
            p.Box(0f, DH - (i + 1) * sw, DW, sw, c);
        }
    }

    // 从箱顶 (cxTop ± halfTop) 斜到箱底 (cxBot ± halfBot) 的柔光带：5 层由宽到窄同向叠加，中心最亮、边缘渐隐。
    private static void Beam(Painter p, float cxTop, float halfTop, float cxBot, float halfBot, float alpha)
    {
        float[] scales = { 1f, 0.80f, 0.60f, 0.40f, 0.20f };
        for (int i = 0; i < scales.Length; i++)
        {
            float f = scales[i];
            Vector2 bl = new Vector2(cxBot - halfBot * f, 0f);
            Vector2 br = new Vector2(cxBot + halfBot * f, 0f);
            Vector2 tr = new Vector2(cxTop + halfTop * f, DH);
            Vector2 tl = new Vector2(cxTop - halfTop * f, DH);
            p.Quad(bl, br, tr, tl, new Color(BeamColor.r, BeamColor.g, BeamColor.b, alpha));
        }
    }
}