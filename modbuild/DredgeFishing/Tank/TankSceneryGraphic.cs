using UnityEngine;
using UnityEngine.UI;

namespace DredgeFishing.Tank;

// 自研「深空科技鱼箱」的【缸底内景层】（TankSceneGraphic 的第一个子节点，叠在水体渐变之上、动态层之下）。
// 美术表现复刻「分层像素手绘内景」的思路（仅使用随 Mod 分发的 Textures/Scene 贴图，不依赖、不检测任何其它 Mod）：
//   贴图 192×256 RGBA 分上下两半——
//     上半（UV v∈[0.5,1]）= 固定景物层：沙床 / 沉木·礁石 / 珊瑚 / 贝壳等；
//     下半（UV v∈[0,0.5]）= 摆动层：水草 / 小珊瑚丛等，逐顶点做横向风摆偏移，水草整体随波摇曳。
//   美术像素 → 设计坐标：192 像素等比铺满 160 设计宽（1 美术像素 = 0.8333 设计单位，对应 640 像素的格子约 2.5 倍放大）。
// 每帧只重建顶点（固定层 1 个四边形 + 摆动层 24×14 网格 ≈ 1356 顶点），不重新读贴图。
public sealed class TankSceneryGraphic : MaskableGraphic
{
    internal float Phase;
    internal Texture2D Artwork;

    internal const float ArtW = 192f;
    internal const float ArtH = 128f;
    internal const float ArtScale = TankSceneGraphic.DW / ArtW; // 0.83333 设计单位 / 美术像素

    // 摆动层内容最高只到美术 y≈54（水草/小珊瑚），网格覆盖到 56 即可，省去空白顶点。
    private const float FlexTopArt = 56f;
    private const float SwayAmp = 2.2f; // 摆动最大横向偏移（设计单位）

    public override Texture mainTexture
    {
        get
        {
            if (Artwork != null) return Artwork;
            return Texture2D.whiteTexture;
        }
    }

    protected override void OnEnable()
    {
        base.OnEnable();
        if (Artwork == null) Artwork = TankSceneArtwork.Get();
    }

    // 重开面板时若上一次没读到贴图（例如文件被占用），再试一次。
    internal void EnsureArtwork()
    {
        if (Artwork == null) Artwork = TankSceneArtwork.Get();
    }

    protected override void OnPopulateMesh(VertexHelper vh)
    {
        vh.Clear();
        if (Artwork == null) return;
        Rect rect = rectTransform.rect;
        float w = rect.width;
        float h = rect.height;
        if (w < 4f || h < 4f) return;

        float ox = rect.xMin;
        float oy = rect.yMin;
        float ux = w / TankSceneGraphic.DW;
        float uy = h / TankSceneGraphic.DH;
        float t = Phase;
        Color32 cc = color;

        // 固定层：整幅上半贴图 1 个四边形（无变形，顶点数最省）。
        AddQuad(vh, ox, oy, ux, uy, 0f, 0f, ArtW, ArtH, rigid: true, t, cc);

        // 摆动层：下半贴图覆盖 [0,192]×[0,56]，8×4 美术像素一格，共 24×14 格。
        const int cols = 24;
        const int rows = 14;
        float cw = ArtW / cols;
        float ch = FlexTopArt / rows;
        for (int j = 0; j < rows; j++)
        {
            float y0 = j * ch;
            float y1 = y0 + ch;
            for (int i = 0; i < cols; i++)
            {
                float x0 = i * cw;
                AddQuad(vh, ox, oy, ux, uy, x0, y0, x0 + cw, y1, rigid: false, t, cc);
            }
        }
    }

    private static void AddQuad(VertexHelper vh, float ox, float oy, float ux, float uy, float x0, float y0, float x1, float y1,
        bool rigid, float t, Color32 cc)
    {
        int b = vh.currentVertCount;
        AddVert(vh, ox, oy, ux, uy, x0, y0, rigid, t, cc);
        AddVert(vh, ox, oy, ux, uy, x1, y0, rigid, t, cc);
        AddVert(vh, ox, oy, ux, uy, x1, y1, rigid, t, cc);
        AddVert(vh, ox, oy, ux, uy, x0, y1, rigid, t, cc);
        vh.AddTriangle(b, b + 1, b + 2);
        vh.AddTriangle(b, b + 2, b + 3);
    }

    private static void AddVert(VertexHelper vh, float ox, float oy, float ux, float uy, float artX, float artY,
        bool rigid, float t, Color32 cc)
    {
        // 半像素内缩，避免点采样在贴图边缘取到相邻层的像素。
        const float du = 0.5f / ArtW;
        const float dv = 0.5f / 256f;
        float u = du + artX / ArtW * (1f - 2f * du);
        float v = (rigid ? 0.5f : 0f) + dv + artY / ArtH * (0.5f - 2f * dv);
        float dx = rigid ? 0f : SwayOffset(artX, artY, t);
        float px = ox + (artX * ArtScale + dx) * ux;
        float py = oy + artY * ArtScale * uy;
        vh.AddVert(new Vector3(px, py), cc, new Vector4(u, v, 0f, 0f));
    }

    // 风摆：贴近根部（v≤0.08）不动，向上 0.28 高度内二次增长到最大摆幅；横向是沿整幅内景铺开的行波，
    // 左右贴边处淡出为 0，防止边缘顶点被推出缸壁。
    private static float SwayOffset(float artX, float artY, float t)
    {
        float v = artY / ArtH;
        if (v <= 0.08f) return 0f;
        float ramp = Mathf.Clamp01((v - 0.08f) / 0.28f);
        float u = artX / ArtW;
        float ph = u * 11.7f;
        float wave = Mathf.Sin(t * 0.5f + ph) * 0.72f + Mathf.Sin(t + ph * 0.7f) * 0.28f;
        float edge = Mathf.Clamp01(Mathf.Min(u, 1f - u) / 0.025f);
        return SwayAmp * ramp * ramp * wave * edge;
    }
}

// 内景贴图的主题选择与缓存：读 fishing_config.json 的 tankScene（coral / creek / grotto / relics），
// 缺省或未知值都回落到 coral；贴图只在首次打开鱼箱时读一次，之后复用。
internal static class TankSceneArtwork
{
    private static Texture2D cached;
    private static string cachedKey;

    internal static Texture2D Get()
    {
        string key = ResolveKey();
        if (cached != null && cachedKey == key) return cached;
        Texture2D tex = DredgeFishingMod.LoadSceneTexture(key);
        if (tex == null && key != "scene_coral.png") tex = DredgeFishingMod.LoadSceneTexture("scene_coral.png");
        cached = tex;
        cachedKey = key;
        return cached;
    }

    private static string ResolveKey()
    {
        string v = null;
        try
        {
            if (DredgeFishingMod.Config != null) v = DredgeFishingMod.Config.tankScene;
        }
        catch { }
        v = (v ?? string.Empty).Trim().ToLowerInvariant();
        switch (v)
        {
            case "creek": return "scene_creek.png";
            case "grotto": return "scene_grotto.png";
            case "relics": return "scene_relics.png";
            default: return "scene_coral.png";
        }
    }
}