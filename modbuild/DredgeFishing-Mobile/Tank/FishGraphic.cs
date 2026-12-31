using DredgeFishing.Tank.Core;
using UnityEngine;
using UnityEngine.UI;

namespace DredgeFishing.Tank;

public sealed class FishGraphic : MaskableGraphic
{
    private Sprite source;

    internal int Family;
    internal bool Swimming;
    internal bool RigidBody;
    internal bool SourceHeadFacesRight;
    internal bool ElongatedEel;
    internal float Phase;
    internal float Seed;
    internal float Activity;
    internal float Turn;

    private Sprite prepared;
    private Vector2 uvOrigin;
    private Vector2 uvX;
    private Vector2 uvY;
    private float minU;
    private float maxU;
    private float minV;
    private float maxV;

    internal Sprite Source
    {
        get => source;
        set
        {
            if (source != value)
            {
                source = value;
                SetAllDirty();
            }
        }
    }

    public override Texture mainTexture => source != null ? source.texture : Texture2D.whiteTexture;

    private void PrepareSprite()
    {
        if (prepared == source || source == null)
        {
            return;
        }
        Vector2[] vertices = source.vertices;
        Vector2[] uv = source.uv;
        Vector2[] array = new Vector2[vertices.Length];
        minU = (minV = 1f);
        maxU = (maxV = 0f);
        for (int i = 0; i < vertices.Length; i++)
        {
            float u = vertices[i].x * source.pixelsPerUnit + source.pivot.x;
            Rect rect = source.rect;
            float uu = u / rect.width;
            float vv = vertices[i].y * source.pixelsPerUnit + source.pivot.y;
            array[i] = new Vector2(uu, vv / rect.height);
            minU = Mathf.Min(minU, array[i].x);
            maxU = Mathf.Max(maxU, array[i].x);
            minV = Mathf.Min(minV, array[i].y);
            maxV = Mathf.Max(maxV, array[i].y);
        }
        for (int j = 1; j < array.Length; j++)
        {
            for (int k = j + 1; k < array.Length; k++)
            {
                Vector2 val = array[j] - array[0];
                Vector2 val2 = array[k] - array[0];
                float num5 = val.x * val2.y - val2.x * val.y;
                if (Mathf.Abs(num5) < 1E-05f) continue;
                Vector2 val3 = uv[j] - uv[0];
                Vector2 val4 = uv[k] - uv[0];
                uvX = (val3 * val2.y - val4 * val.y) / num5;
                uvY = (val4 * val.x - val3 * val2.x) / num5;
                uvOrigin = uv[0] - uvX * array[0].x - uvY * array[0].y;
                prepared = source;
                return;
            }
        }
    }

    private Vector2 Deform(float u, float v)
    {
        Rect rect = rectTransform.rect;
        double x = 0.0;
        double y = 0.0;
        if (Swimming && !RigidBody)
        {
            if (ElongatedEel)
            {
                EelBodyWave.Offset(u, v, rect.width, rect.height, Phase + Seed, Activity, false, Turn, out x, out y);
            }
            else
            {
                BodyWave.Offset(Family, u, v, rect.width, rect.height, Phase + Seed, Activity, false, Turn, out x, out y);
            }
        }
        return new Vector2(rect.xMin + u * rect.width + (float)x, rect.yMin + v * rect.height + (float)y);
    }

    private Vector2 UV(float u, float v)
    {
        return uvOrigin + uvX * (float)VisualRules.SourceU(Family, u, SourceHeadFacesRight) + uvY * v;
    }

    protected override void OnPopulateMesh(VertexHelper vh)
    {
        vh.Clear();
        Rect rect = rectTransform.rect;
        if (source == null) return;
        PrepareSprite();
        float num = (float)VisualRules.SourceU(Family, minU, SourceHeadFacesRight);
        float num2 = (float)VisualRules.SourceU(Family, maxU, SourceHeadFacesRight);
        float num3 = Mathf.Min(num, num2);
        float num4 = Mathf.Max(num, num2);
        int num5 = Mathf.Max(12, Mathf.CeilToInt(rect.width));
        int num6 = (Family != 1) ? 1 : Mathf.Max(4, Mathf.CeilToInt(rect.height / 2f));
        for (int i = 0; i < num5; i++)
        {
            float u = Mathf.Lerp(num3, num4, (float)i / num5);
            float u2 = Mathf.Lerp(num3, num4, (float)(i + 1) / num5);
            for (int j = 0; j < num6; j++)
            {
                float v = Mathf.Lerp(minV, maxV, (float)j / num6);
                float v2 = Mathf.Lerp(minV, maxV, (float)(j + 1) / num6);
                Quad(vh, Deform(u, v), Deform(u, v2), Deform(u2, v2), Deform(u2, v),
                    UV(u, v), UV(u, v2), UV(u2, v2), UV(u2, v), color);
            }
        }
    }

    internal static void Quad(VertexHelper vh, Vector2 a, Vector2 b, Vector2 c, Vector2 d,
        Vector2 ua, Vector2 ub, Vector2 uc, Vector2 ud, Color tint)
    {
        int currentVertCount = vh.currentVertCount;
        vh.AddVert(a, tint, ua);
        vh.AddVert(b, tint, ub);
        vh.AddVert(c, tint, uc);
        vh.AddVert(d, tint, ud);
        vh.AddTriangle(currentVertCount, currentVertCount + 1, currentVertCount + 2);
        vh.AddTriangle(currentVertCount, currentVertCount + 2, currentVertCount + 3);
    }
}
