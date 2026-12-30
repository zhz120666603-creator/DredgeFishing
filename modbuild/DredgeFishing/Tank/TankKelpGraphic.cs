using UnityEngine;
using UnityEngine.UI;

namespace DredgeFishing.Tank;

/// <summary>
/// 潮汐收藏室鱼缸里的摇曳水草：程序化网格（无需贴图），每丛由多片宽叶带状海草组成，
/// 叶片带 S 形弯曲、顶部收尖、波浪状叶缘与五列体积着色（暗边/中亮/次高光），
/// 逐段加入低对比色彩斑驳，整体使用与鱼缸背景水草一致的低饱和暗青/橄榄色，逐帧由 TideRoomUI 传入时间驱动。
/// 节点 pivot 在底部中心，rect 高度即水草总高。
/// </summary>
public sealed class TankKelpGraphic : MaskableGraphic
{
    public float Phase;
    public int BladeCount = 4;
    public float MinHeight = 0.58f;
    public float MaxHeight = 1f;
    public float BaseWidth = 10f;
    public float SwayAmp = 9f;
    public Color BaseColor = new Color(0.06f, 0.21f, 0.19f, 1f);
    public Color TipColor = new Color(0.34f, 0.45f, 0.26f, 1f);
    public float TimeValue;

    public void SetTime(float now)
    {
        TimeValue = now;
        SetVerticesDirty();
    }

    private static float Hash(float x)
    {
        float v = Mathf.Sin(x * 127.1f + 311.7f) * 43758.5453f;
        return v - Mathf.Floor(v);
    }

    protected override void OnPopulateMesh(VertexHelper vh)
    {
        vh.Clear();
        Rect r = rectTransform.rect;
        float w = r.width, h = r.height;
        int blades = Mathf.Max(1, BladeCount);
        const int Segs = 14;

        for (int b = 0; b < blades; b++)
        {
            float seed = Phase * 0.73f + b * 2.17f;
            float bh = h * Mathf.Lerp(MinHeight, MaxHeight, Hash(seed + 0.31f));
            float cx = w * Mathf.Lerp(0.26f, 0.74f, blades <= 1 ? 0.5f : b / (float)(blades - 1)) + (Hash(seed + 1.7f) - 0.5f) * w * 0.10f;
            float bladePhase = Phase + b * 1.61f + Hash(seed + 3.3f) * 1.2f;
            // 向外侧展开的 S 形弯：中段先外倾，末段回弯，像背景里自然生长的海草叶
            float fanDir = blades <= 1 ? 1f : ((b % 2 == 0) ? 1f : -1f);
            float tilt = fanDir * w * Mathf.Lerp(0.10f, 0.24f, Hash(seed + 5.1f)) * (0.55f + 0.45f * (b / (float)Mathf.Max(1, blades - 1)));
            float bend = (Hash(seed + 9.3f) - 0.5f) * w * 0.16f;
            float baseW = BaseWidth * Mathf.Lerp(0.82f, 1.16f, Hash(seed + 7.9f));
            float mottle = Hash(seed + 13.7f);

            int startVert = vh.currentVertCount;
            for (int j = 0; j <= Segs; j++)
            {
                float tt = j / (float)Segs;
                float sway = Mathf.Sin(TimeValue * 1.12f + bladePhase + tt * 2.4f) * SwayAmp * Mathf.Pow(tt, 1.55f)
                           + Mathf.Sin(TimeValue * 2.35f + bladePhase * 1.7f + tt * 5.3f) * SwayAmp * 0.20f * tt;
                float x = cx + tilt * tt * tt + bend * Mathf.Sin(tt * Mathf.PI) + sway;
                float y = bh * tt;

                // 叶宽：基部稍窄，中下段最宽，顶端收尖
                float shape = tt < 0.34f
                    ? Mathf.Lerp(0.62f, 1f, tt / 0.34f)
                    : Mathf.Pow(Mathf.Max(0f, 1f - (tt - 0.34f) / 0.66f), 0.80f);
                float lobe = 0.86f + 0.14f * Mathf.Sin(tt * 13.5f + seed * 3.7f);
                float half = Mathf.Max(0.55f, baseW * 0.5f * shape * lobe);

                // 低对比颜色斑驳（模拟背景手绘的色调起伏）
                float mott = 0.93f + 0.14f * Hash(mottle + j * 1.37f);
                Color cMid = Color.Lerp(BaseColor, TipColor, Mathf.Pow(tt, 0.95f)) * mott;
                Color cHigh = Color.Lerp(cMid, TipColor, 0.35f) * 1.06f;
                Color cEdge = cMid * 0.72f;
                cMid.a = 0.93f; cHigh.a = 0.93f; cEdge.a = 0.88f;

                // 五列顶点：左暗边 / 左中 / 偏右高光 / 右中 / 右暗边
                vh.AddVert(new Vector2(x - half, y), cEdge, new Vector2(0f, tt));
                vh.AddVert(new Vector2(x - half * 0.48f, y), cMid, new Vector2(0.25f, tt));
                vh.AddVert(new Vector2(x + half * 0.10f, y), cHigh, new Vector2(0.5f, tt));
                vh.AddVert(new Vector2(x + half * 0.58f, y), cMid, new Vector2(0.75f, tt));
                vh.AddVert(new Vector2(x + half, y), cEdge, new Vector2(1f, tt));
            }

            for (int j = 0; j < Segs; j++)
            {
                int a = startVert + j * 5;
                int d = a + 5;
                for (int c = 0; c < 4; c++)
                {
                    vh.AddTriangle(a + c, d + c, d + c + 1);
                    vh.AddTriangle(a + c, d + c + 1, a + c + 1);
                }
            }
        }
    }
}