using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace DredgeFishing.Tank;

// 自研「深空科技鱼箱」动态水体的【动态层】（TankSceneGraphic 的第二个子节点，每帧由 TankSceneGraphic.Tick 触发重绘）。
// 只画随时间变化的部分（以及最上层的玻璃边框），设计坐标与静态层同为 160×160：
//   斜射光柱 → 焦散碎光 → 鱼影 → 气泡柱 → 浮游微粒 → 水面波光 → 玻璃边框与斜向反光。
// 缸底水草/珊瑚的摆动由内景层 TankSceneryGraphic 负责，这里不再重复画程序化植物。
public sealed class TankDynamicGraphic : MaskableGraphic
{
    internal float Phase;
    internal List<Vector3> Shadows;

    private const float DW = TankSceneGraphic.DW;
    private const float DH = TankSceneGraphic.DH;

    protected override void OnPopulateMesh(VertexHelper vh)
    {
        vh.Clear();
        Rect rect = rectTransform.rect;
        float w = rect.width;
        float h = rect.height;
        if (w < 4f || h < 4f) return;

        TankSceneGraphic.Painter p = new TankSceneGraphic.Painter(vh, rect.xMin, rect.yMin, w / DW, h / DH);
        float t = Phase;

        DrawShafts(p, t);
        DrawCaustics(p, t);
        DrawShadows(p);
        DrawBubbles(p, t);
        DrawMotes(p, t);
        DrawSurface(p, t);
        DrawDepthGrade(p);
        DrawGlass(p);
    }

    // v3.11.55：手绘底图自带明暗，这里只补一层很淡的四周压暗与底边沉色，让画面更聚焦、与外部暗色工业边框融合。
    private static void DrawDepthGrade(TankSceneGraphic.Painter p)
    {
        for (int i = 0; i < 8; i++)
        {
            float f = i / 8f;
            float a = 0.16f * Mathf.Pow(1f - f, 1.6f);
            p.Box(i * 1.8f, 0f, 1.8f, DH, TankSceneGraphic.C(0.004f, 0.014f, 0.030f, a));
            p.Box(DW - (i + 1) * 1.8f, 0f, 1.8f, DH, TankSceneGraphic.C(0.004f, 0.014f, 0.030f, a));
        }
        for (int i = 0; i < 7; i++)
        {
            float f = i / 7f;
            float a = 0.22f * Mathf.Pow(1f - f, 1.5f);
            p.Box(0f, i * 2.2f, DW, 2.2f, TankSceneGraphic.C(0.004f, 0.014f, 0.030f, a));
        }
    }

    // ---------- 斜射光柱（外晕 + 亮芯）----------
    private static void DrawShafts(TankSceneGraphic.Painter p, float t)
    {
        for (int s = 0; s < 3; s++)
        {
            float phase = s * 1.9f + 0.6f;
            float topX = s == 0 ? 34f : s == 1 ? 82f : 122f;
            float topW = s == 0 ? 12f : s == 1 ? 8f : 10f;
            float botX = s == 0 ? 58f : s == 1 ? 98f : 132f;
            float botW = s == 0 ? 30f : s == 1 ? 20f : 26f;
            float botY = s == 0 ? 62f : s == 1 ? 56f : 66f;
            float sway = Mathf.Sin(t * 0.21f + phase) * 2.8f;
            float pulse = 0.5f + 0.5f * Mathf.Sin(t * 0.36f + phase * 1.7f);

            float a = 0.014f + 0.022f * pulse;
            Shaft(p, topX + sway, topW, botX + sway * 1.6f, botW, botY, TankSceneGraphic.C(0.68f, 0.97f, 0.95f, a));
            Shaft(p, topX + sway, topW * 0.42f, botX + sway * 1.6f, botW * 0.40f, botY + 12f, TankSceneGraphic.C(0.82f, 0.99f, 0.97f, a * 0.9f));
        }
    }

    private static void Shaft(TankSceneGraphic.Painter p, float topX, float topW, float botX, float botW, float botY, Color c)
    {
        // 分 3 段向下渐隐，避免光柱底端出现生硬的横切边。
        float y1 = DH - (DH - botY) * 0.46f;
        float y2 = DH - (DH - botY) * 0.78f;
        float f1 = (DH - y1) / (DH - botY);
        float f2 = (DH - y2) / (DH - botY);
        float x1 = topX + (botX - topX) * f1;
        float w1 = topW + (botW - topW) * f1;
        float x2 = topX + (botX - topX) * f2;
        float w2 = topW + (botW - topW) * f2;
        ShaftSeg(p, topX, topW, x1, w1, DH, y1, c);
        ShaftSeg(p, x1, w1, x2, w2, y1, y2, new Color(c.r, c.g, c.b, c.a * 0.62f));
        ShaftSeg(p, x2, w2, botX, botW, y2, botY, new Color(c.r, c.g, c.b, c.a * 0.30f));
    }

    private static void ShaftSeg(TankSceneGraphic.Painter p, float topX, float topW, float botX, float botW, float topY, float bottomY, Color c)
    {
        Vector2 bl = new Vector2(Mathf.Clamp(botX - botW * 0.5f, 0f, DW), Mathf.Clamp(bottomY, 0f, DH));
        Vector2 br = new Vector2(Mathf.Clamp(botX + botW * 0.5f, 0f, DW), Mathf.Clamp(bottomY, 0f, DH));
        Vector2 tr = new Vector2(Mathf.Clamp(topX + topW * 0.5f, 0f, DW), Mathf.Clamp(topY, 0f, DH));
        Vector2 tl = new Vector2(Mathf.Clamp(topX - topW * 0.5f, 0f, DW), Mathf.Clamp(topY, 0f, DH));
        p.Quad(bl, br, tr, tl, c);
    }

    // ---------- 水中焦散碎光 ----------
    private static void DrawCaustics(TankSceneGraphic.Painter p, float t)
    {
        for (int r = 0; r < 3; r++)
        {
            float y = 143f - r * 14f;
            float speed = (r % 2 == 0) ? 7.0f : -5.0f;
            float alpha = 0.045f + 0.020f * Mathf.Sin(t * 0.8f + r);
            for (int k = 0; k < 9; k++)
            {
                float x = Mathf.Repeat(k * 21.7f + r * 9.3f + t * speed, DW + 24f) - 12f;
                float len = 4f + ((k + r) % 3) * 2.2f;
                float yy = y + Mathf.Sin(t * 1.1f + k * 1.7f + r * 0.6f) * 1.4f;
                p.Box(x, yy, len, 1f, TankSceneGraphic.C(0.62f, 0.94f, 0.95f, alpha));
            }
        }
    }

    // ---------- 鱼影（落在内景沙面上）----------
    private void DrawShadows(TankSceneGraphic.Painter p)
    {
        if (Shadows == null) return;
        for (int i = 0; i < Shadows.Count; i++)
        {
            Vector3 s = Shadows[i];
            float sx = s.x * DW;
            float sy = s.y * DH;
            float half = Mathf.Max(2.6f, s.z * DW);
            float ground = TankSceneGraphic.GroundY + 0.8f;
            float near = Mathf.Clamp01(1f - (sy - ground) / 128f);
            float a = 0.05f + 0.15f * near;
            p.Box(sx - half * 1.15f, ground, half * 2.3f, 1.1f, TankSceneGraphic.C(0.02f, 0.05f, 0.09f, a * 0.55f));
            p.Box(sx - half * 0.85f, ground + 0.5f, half * 1.7f, 1.2f, TankSceneGraphic.C(0.02f, 0.05f, 0.09f, a * 0.8f));
            p.Box(sx - half * 0.45f, ground + 1.2f, half * 0.9f, 1.0f, TankSceneGraphic.C(0.02f, 0.05f, 0.09f, a));
        }
    }

    // ---------- 气泡柱 ----------
    private static void DrawBubbles(TankSceneGraphic.Painter p, float t)
    {
        BubbleColumn(p, 15f, 8.2f, t, 6, 6.4f, 0.0f);
        BubbleColumn(p, 70f, 8.2f, t, 4, 7.6f, 2.3f);
        BubbleColumn(p, 151f, 8.2f, t, 6, 5.9f, 4.1f);
    }

    private static void BubbleColumn(TankSceneGraphic.Painter p, float x, float sandY, float t, int count, float period, float seed)
    {
        float topY = DH - 7f;
        for (int k = 0; k < count; k++)
        {
            float u = Mathf.Repeat((t + k * period / count + seed) / period, 1f);
            float y = sandY + 1.5f + u * (topY - sandY - 2f);
            float r = 1.15f + (k % 3) * 0.55f;
            float dx = Mathf.Sin(t * 1.4f + k * 2.3f + seed * 3f) * 2.1f * u + Mathf.Sin(u * 9f + k) * 0.8f;
            float a = Mathf.Min(0.70f, (1f - u) * 2.4f) * Mathf.Clamp01(u / 0.05f + 0.15f);
            Color cc = TankSceneGraphic.C(0.72f, 0.96f, 0.98f, a);
            float cx = x + dx;
            p.Box(cx - r + 0.4f, y + r - 0.55f, 2f * r - 0.8f, 0.55f, cc);
            p.Box(cx - r + 0.4f, y - r, 2f * r - 0.8f, 0.55f, cc);
            p.Box(cx - r, y - r + 0.75f, 0.55f, 2f * r - 1.5f, cc);
            p.Box(cx + r - 0.55f, y - r + 0.75f, 0.55f, 2f * r - 1.5f, cc);
            p.Box(cx - r + 0.5f, y + r - 1.15f, 0.8f, 0.6f, TankSceneGraphic.C(1f, 1f, 1f, a));
        }
    }

    // ---------- 浮游微粒 ----------
    private static void DrawMotes(TankSceneGraphic.Painter p, float t)
    {
        for (int i = 0; i < 14; i++)
        {
            float speed = 1.2f + (i % 4) * 0.55f;
            float x = Mathf.Repeat(i * 53.3f + t * speed * 0.8f + Mathf.Sin(t * 0.5f + i) * 4f, DW);
            float y = 16f + Mathf.Repeat(i * 31.7f + t * speed, 134f);
            float a = 0.16f + 0.30f * Mathf.Abs(Mathf.Sin(t * 1.5f + i * 1.3f));
            float s = (i % 3 == 0) ? 1.5f : 1f;
            p.Box(x, y, s, s, TankSceneGraphic.C(0.80f, 0.98f, 0.95f, a));
        }
    }

    // ---------- 水面波光（柔和小光斑，叠在底图的水面高光上，不再画贯穿整条边的硬白线）----------
    private static void DrawSurface(TankSceneGraphic.Painter p, float t)
    {
        for (int i = 0; i < 7; i++)
        {
            float gx = Mathf.Repeat(i * 24.7f + t * 4.2f + Mathf.Sin(t * 0.7f + i * 1.3f) * 3f, DW + 8f) - 4f;
            float gy = DH - 5.5f - (i % 3) * 1.8f + Mathf.Sin(t * 1.1f + i * 1.8f) * 0.8f;
            float ga = 0.10f + 0.24f * Mathf.Abs(Mathf.Sin(t * 0.9f + i * 1.7f));
            p.Box(gx, gy, 4.5f + (i % 2) * 2f, 0.8f, TankSceneGraphic.C(0.88f, 1f, 0.98f, ga));
        }
    }

    // ---------- 玻璃边框 + 斜向反光（画在最上层，压住内景贴图的边缘）----------
    private static void DrawGlass(TankSceneGraphic.Painter p)
    {
        p.Box(0f, 0f, 1.3f, DH, TankSceneGraphic.C(1f, 1f, 1f, 0.20f));
        p.Box(1.3f, 0f, 1.1f, DH, TankSceneGraphic.C(1f, 1f, 1f, 0.08f));
        p.Box(DW - 2.2f, 0f, 2.2f, DH, TankSceneGraphic.C(0.02f, 0.05f, 0.10f, 0.32f));
        p.Box(DW - 1.0f, 0f, 1.0f, DH, TankSceneGraphic.C(0.02f, 0.05f, 0.10f, 0.30f));
        p.Box(0f, 0f, DW, 1.3f, TankSceneGraphic.C(0.02f, 0.05f, 0.10f, 0.42f));
        p.Box(0f, DH - 1.1f, DW, 1.1f, TankSceneGraphic.C(1f, 1f, 1f, 0.10f));

        // 左上斜向玻璃反光条（三道宽窄不同的斜带）
        p.Quad(new Vector2(7.5f, DH - 11.0f), new Vector2(11.5f, DH - 11.0f), new Vector2(15.0f, DH - 27.0f), new Vector2(12.6f, DH - 27.0f), TankSceneGraphic.C(1f, 1f, 1f, 0.075f));
        p.Quad(new Vector2(13.2f, DH - 11.0f), new Vector2(15.0f, DH - 11.0f), new Vector2(18.2f, DH - 24.0f), new Vector2(17.0f, DH - 24.0f), TankSceneGraphic.C(1f, 1f, 1f, 0.050f));
        p.Quad(new Vector2(18.0f, DH - 11.0f), new Vector2(19.2f, DH - 11.0f), new Vector2(21.6f, DH - 21.0f), new Vector2(20.8f, DH - 21.0f), TankSceneGraphic.C(1f, 1f, 1f, 0.035f));
    }
}