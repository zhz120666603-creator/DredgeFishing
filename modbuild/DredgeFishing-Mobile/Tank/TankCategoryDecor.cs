using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace DredgeFishing.Tank;

// 科技鱼箱管理界面的类别装饰层（纯运行时叠加，不参与存档/存储树）：
// 1) 给 10×10 网格里每个物品按类别套一个彩色圆角描边框；
// 2) 在网格下方（面板底部）显示一条四色图例：肉食/杂食、草食、鱼卵/鱼苗、海草/鱼食。
internal enum TankCategory
{
    Meat = 0,
    Herbivore = 1,
    Roe = 2,
    Food = 3,
}

internal static class TankCategoryStyle
{
    public static readonly Color MeatColor = new Color32(238, 118, 102, 255);
    public static readonly Color HerbColor = new Color32(108, 222, 146, 255);
    public static readonly Color RoeColor = new Color32(94, 190, 246, 255);
    public static readonly Color FoodColor = new Color32(240, 194, 86, 255);
    public static readonly Color LegendTextColor = new Color32(200, 213, 222, 255);

    private static Sprite frameSprite;
    private static Texture2D frameTexture;
    private static Sprite hiddenSprite;
    private static Texture2D hiddenTexture;

    // 1×1 全透明 sprite：替换原版 GameGridInventory 的 machinery「黑色格子+内框」背景贴图，
    // 这样即使原版 Validate() 把 background.image 重新 enabled/改回不透明，也画不出任何东西。
    public static Sprite HiddenSprite
    {
        get
        {
            if (hiddenSprite != null) return hiddenSprite;
            hiddenTexture = new Texture2D(1, 1, TextureFormat.RGBA32, false);
            hiddenTexture.name = "TankHiddenSprite";
            hiddenTexture.wrapMode = TextureWrapMode.Clamp;
            hiddenTexture.filterMode = FilterMode.Point;
            hiddenTexture.hideFlags = HideFlags.HideAndDontSave;
            hiddenTexture.SetPixel(0, 0, new Color(0f, 0f, 0f, 0f));
            hiddenTexture.Apply(false, false);
            hiddenSprite = Sprite.Create(hiddenTexture, new Rect(0f, 0f, 1f, 1f), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect);
            hiddenSprite.name = "TankHiddenSprite";
            hiddenSprite.hideFlags = HideFlags.HideAndDontSave;
            return hiddenSprite;
        }
    }

    public static Color ColorOf(TankCategory category)
    {
        switch (category)
        {
            case TankCategory.Herbivore: return HerbColor;
            case TankCategory.Roe: return RoeColor;
            case TankCategory.Food: return FoodColor;
            default: return MeatColor;
        }
    }

    public static TankCategory Classify(GameItem item)
    {
        if (item == null) return TankCategory.Food;
        try
        {
            // 鱼卵/鱼苗必须先判：未受精鱼卵同时带食物/卡路里标签，否则会被误染成金色。
            if (item.IsTag("DREDGE_ROE_TAG") || item.IsTag("FISH_ROE_TAG") || item.IsTag("FISH_FRY_TAG"))
            {
                return TankCategory.Roe;
            }
            bool isFish = item.IsTag("FISH_ITEM_TAG") || item.IsTag("DREDGE_FISH_TAG") || item.IsTag("FISH_GROUP_TAG");
            if (!isFish) return TankCategory.Food;
            FishSpecies species = AquacultureHelper.GetSpecies(item);
            if (species != null && species.diet == FishDiet.Herbivore) return TankCategory.Herbivore;
            return TankCategory.Meat;
        }
        catch
        {
            return TankCategory.Meat;
        }
    }

    // 运行时生成 24×24 九宫格圆角描边图：外描边为实色（由 Image.color 着色），内部带极淡同色填充。
    // border=7：单格 16px 的框四角正好 7+7=14，纯色边不会拉糊；大框拉伸中段、描边保持细线。
    public static Sprite FrameSprite
    {
        get
        {
            if (frameSprite != null) return frameSprite;
            const int size = 24;
            const int border = 7;
            const float pad = 0.5f;
            const float radius = 2.8f;
            const float stroke = 1.2f;
            const float fillAlpha = 0.075f;
            const int ss = 4;
            frameTexture = new Texture2D(size, size, TextureFormat.RGBA32, false);
            frameTexture.name = "TankFrameSprite";
            frameTexture.wrapMode = TextureWrapMode.Clamp;
            frameTexture.filterMode = FilterMode.Bilinear;
            frameTexture.hideFlags = HideFlags.HideAndDontSave;
            Color[] pixels = new Color[size * size];
            float half = size * 0.5f - pad;
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float accum = 0f;
                    for (int sy = 0; sy < ss; sy++)
                    {
                        for (int sx = 0; sx < ss; sx++)
                        {
                            float px = x + (sx + 0.5f) / ss - size * 0.5f;
                            float py = y + (sy + 0.5f) / ss - size * 0.5f;
                            float qx = Mathf.Abs(px) - (half - radius);
                            float qy = Mathf.Abs(py) - (half - radius);
                            float ox = Mathf.Max(qx, 0f);
                            float oy = Mathf.Max(qy, 0f);
                            float d = Mathf.Sqrt(ox * ox + oy * oy) + Mathf.Min(Mathf.Max(qx, qy), 0f) - radius;
                            float a = Mathf.Abs(d) <= stroke * 0.5f ? 1f : (d < 0f ? fillAlpha : 0f);
                            accum += a;
                        }
                    }
                    pixels[y * size + x] = new Color(1f, 1f, 1f, accum / (ss * ss));
                }
            }
            frameTexture.SetPixels(pixels);
            frameTexture.Apply(false, false);
            frameSprite = Sprite.Create(frameTexture, new Rect(0f, 0f, size, size), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect,
                new Vector4(border, border, border, border));
            frameSprite.name = "TankFrameSprite";
            frameSprite.hideFlags = HideFlags.HideAndDontSave;
            return frameSprite;
        }
    }
}

internal sealed class TankDecor
{
    private const int ExtraPanelHeight = 28;   // 给面板底部图例留出的高度（content 下方，网格与图例留 4px 间距）
    private const int LegendHeight = 10;
    private const int LegendBottomMargin = 1;
    private const int LegendPadX = 1;

    private readonly GameGridInventory grid;
    private MachineryPanel panel;
    private MachineryPanelRow row;

    private RectTransform frameHost;
    private readonly List<Image> framePool = new List<Image>();
    private readonly List<GameItem> snapshot = new List<GameItem>();
    private bool framesVisible;

    private RectTransform legendRoot;
    private readonly List<Image> legendSwatches = new List<Image>();
    private readonly List<TextMeshProUGUI> legendTexts = new List<TextMeshProUGUI>();
    private int legendInnerW = -1;
    private int legendInnerH = -1;
    private int legendRows = 1;
    private bool disposed;

    public TankDecor(GameGridInventory grid)
    {
        this.grid = grid;
        try { panel = grid != null && grid.handler != null ? grid.handler.FindParentElement<MachineryPanel>() : null; } catch { panel = null; }
        try { row = grid != null && grid.handler != null ? grid.handler.FindParentElement<MachineryPanelRow>() : null; } catch { row = null; }
    }

    public void EnsureBuilt(TextMeshProUGUI templateText)
    {
        if (disposed || grid == null || grid.inner == null) return;
        EnsurePanelHeight();
        EnsureFrameHost();
        EnsureLegend(templateText);
        LayoutLegend(false);
    }

    private bool EnsurePanelHeight()
    {
        if (panel == null) return false;
        int need = 22 + grid.heightPixels + ExtraHeight;
        // 只增不减：Row 会把同排最高的面板高度回填给每块面板（右侧清单可能更高），比较必须用 >=，否则每帧都会重排。
        if (panel.heightPixels >= need) return false;
        try
        {
            panel.ResizePixels(panel.widthPixels, need);
            row?.Validate();
            panel.handler?.FindParentWindow()?.Validate();
            return true;
        }
        catch (Exception e)
        {
            Debug.LogWarning("[DredgeFishing] tank panel resize failed: " + e.Message);
            return false;
        }
    }

    // v3.11.62：鱼箱升级扩容后，面板高度、底部图例与类别框都要按新网格尺寸重排。
    public void OnGridResized()
    {
        if (disposed || grid == null) return;
        legendInnerW = -1;
        legendInnerH = -1;
        EnsurePanelHeight();
        if (frameHost != null)
        {
            try { frameHost.sizeDelta = new Vector2(grid.widthPixels, grid.heightPixels); } catch { }
        }
        LayoutLegend(true);
    }

    private void EnsureFrameHost()
    {
        if (frameHost != null) return;
        try
        {
            GameObject go = new GameObject("Tank category frames", typeof(RectTransform));
            frameHost = (RectTransform)go.transform;
            frameHost.SetParent(grid.inner.transform, false);
            frameHost.anchorMin = frameHost.anchorMax = new Vector2(0f, 1f);
            frameHost.pivot = new Vector2(0f, 1f);
            frameHost.anchoredPosition = Vector2.zero;
            frameHost.sizeDelta = new Vector2(grid.widthPixels, grid.heightPixels);
            frameHost.SetAsLastSibling();
            go.SetActive(false);
        }
        catch (Exception e)
        {
            frameHost = null;
            Debug.LogWarning("[DredgeFishing] tank frame host failed: " + e.Message);
        }
    }

    private void EnsureLegend(TextMeshProUGUI templateText)
    {
        if (legendRoot != null || panel == null || panel.inner == null) return;
        try
        {
            GameObject go = new GameObject("Tank legend", typeof(RectTransform));
            legendRoot = (RectTransform)go.transform;
            legendRoot.SetParent(panel.inner.rectTransform, false);
            legendRoot.anchorMin = legendRoot.anchorMax = new Vector2(0f, 1f);
            legendRoot.pivot = new Vector2(0f, 1f);
            legendRoot.localScale = Vector3.one;
            legendRoot.localRotation = Quaternion.identity;
            legendRoot.sizeDelta = new Vector2(Mathf.Max(1, panel.inner.rectTransform.sizeDelta.x), LegendHeight);

            AddLegendItem(0, Loc.T("tank.cat.meat"), TankCategoryStyle.MeatColor, templateText);
            AddLegendItem(1, Loc.T("tank.cat.herb"), TankCategoryStyle.HerbColor, templateText);
            AddLegendItem(2, Loc.T("tank.cat.roe"), TankCategoryStyle.RoeColor, templateText);
            AddLegendItem(3, Loc.T("tank.cat.food"), TankCategoryStyle.FoodColor, templateText);

            legendInnerW = -1;
            legendInnerH = -1;
            LayoutLegend(true);
        }
        catch (Exception e)
        {
            if (legendRoot != null) DestroyObject(legendRoot.gameObject);
            legendRoot = null;
            legendSwatches.Clear();
            legendTexts.Clear();
            Debug.LogWarning("[DredgeFishing] tank legend build failed: " + e.Message);
        }
    }

    private void AddLegendItem(int index, string label, Color color, TextMeshProUGUI template)
    {
        GameObject swatchGo = new GameObject("LegendSwatch" + index, typeof(RectTransform), typeof(Image));
        RectTransform swatchRect = (RectTransform)swatchGo.transform;
        swatchRect.SetParent(legendRoot, false);
        swatchRect.anchorMin = swatchRect.anchorMax = new Vector2(0f, 1f);
        swatchRect.pivot = new Vector2(0f, 1f);
        Image swatch = swatchGo.GetComponent<Image>();
        swatch.sprite = TankCategoryStyle.FrameSprite;
        swatch.type = Image.Type.Sliced;
        swatch.fillCenter = true;
        swatch.color = color;
        swatch.raycastTarget = false;
        legendSwatches.Add(swatch);

        GameObject textGo = new GameObject("LegendText" + index, typeof(RectTransform));
        RectTransform textRect = (RectTransform)textGo.transform;
        textRect.SetParent(legendRoot, false);
        textRect.anchorMin = textRect.anchorMax = new Vector2(0f, 1f);
        textRect.pivot = new Vector2(0f, 1f);
        TextMeshProUGUI text = textGo.AddComponent<TextMeshProUGUI>();
        if (template != null)
        {
            if (template.font != null) text.font = template.font;
            if (template.fontSharedMaterial != null) text.fontSharedMaterial = template.fontSharedMaterial;
        }
        else if (TMP_Settings.defaultFontAsset != null)
        {
            text.font = TMP_Settings.defaultFontAsset;
        }
        text.fontSize = 6f;
        text.color = TankCategoryStyle.LegendTextColor;
        text.fontStyle = FontStyles.Normal;
        text.horizontalAlignment = HorizontalAlignmentOptions.Left;
        text.verticalAlignment = VerticalAlignmentOptions.Middle;
        text.enableWordWrapping = false;
        text.overflowMode = TextOverflowModes.Overflow;
        text.enableAutoSizing = false;
        text.richText = false;
        text.raycastTarget = false;
        text.text = label ?? string.Empty;
        legendTexts.Add(text);
    }

    public void SyncFrames(bool management)
    {
        if (disposed) return;
        // 图例只在管理界面（网格模式）显示，观赏模式完全不出现。
        if (legendRoot != null && legendRoot.gameObject.activeSelf != management)
        {
            legendRoot.gameObject.SetActive(management);
        }
        if (frameHost == null) return;
        if (!management)
        {
            if (framesVisible)
            {
                framesVisible = false;
                frameHost.gameObject.SetActive(false);
            }
            return;
        }
        if (!framesVisible)
        {
            framesVisible = true;
            frameHost.gameObject.SetActive(true);
        }
        try
        {
            if (frameHost.parent != grid.inner.transform) frameHost.SetParent(grid.inner.transform, false);
            frameHost.SetAsLastSibling();
            frameHost.anchorMin = frameHost.anchorMax = new Vector2(0f, 1f);
            frameHost.pivot = new Vector2(0f, 1f);
            frameHost.anchoredPosition = Vector2.zero;
            frameHost.sizeDelta = new Vector2(grid.widthPixels, grid.heightPixels);

            int used = 0;
            snapshot.Clear();
            snapshot.AddRange(grid.childItems);
            for (int i = 0; i < snapshot.Count; i++)
            {
                GameItem child = snapshot[i];
                GameItemElement element = child as GameItemElement;
                if (child == null || element == null || element.IsDestroyed()) continue;
                if (element.handler == null || !element.handler.gameObject.activeSelf) continue;
                RectTransform middle = element.middle != null ? element.middle.rectTransform : null;
                if (middle == null) continue;
                float w = element.widthPixels;
                float h = element.heightPixels;
                if (w <= 0f || h <= 0f) continue;
                float x = middle.anchoredPosition.x;
                float y = -middle.anchoredPosition.y;

                Image frame = GetFrame(used++);
                frame.gameObject.SetActive(true);
                frame.color = TankCategoryStyle.ColorOf(TankCategoryStyle.Classify(child));
                RectTransform rt = (RectTransform)frame.transform;
                rt.anchorMin = rt.anchorMax = new Vector2(0f, 1f);
                rt.pivot = new Vector2(0f, 1f);
                rt.anchoredPosition = new Vector2(x, -y);
                rt.sizeDelta = new Vector2(w, h);
                if (rt.GetSiblingIndex() != frameHost.childCount - 1) rt.SetAsLastSibling();
            }
            for (int i = used; i < framePool.Count; i++)
            {
                Image unused = framePool[i];
                if (unused != null && unused.gameObject.activeSelf) unused.gameObject.SetActive(false);
            }
        }
        catch (Exception e)
        {
            Debug.LogWarning("[DredgeFishing] tank frames sync failed: " + e.Message);
        }
    }

    private Image GetFrame(int index)
    {
        while (framePool.Count <= index)
        {
            GameObject go = new GameObject("CatFrame" + framePool.Count, typeof(RectTransform), typeof(Image));
            RectTransform rt = (RectTransform)go.transform;
            rt.SetParent(frameHost, false);
            rt.anchorMin = rt.anchorMax = new Vector2(0f, 1f);
            rt.pivot = new Vector2(0f, 1f);
            Image img = go.GetComponent<Image>();
            img.sprite = TankCategoryStyle.FrameSprite;
            img.type = Image.Type.Sliced;
            img.fillCenter = true;
            img.raycastTarget = false;
            framePool.Add(img);
        }
        return framePool[index];
    }

    // 面板高度会随右侧「缸内鱼类」文字行数变高，图例始终贴在面板内区最底部。
    public void LayoutLegend(bool force)
    {
        if (disposed || legendRoot == null || panel == null || panel.inner == null) return;
        try
        {
            // 鱼箱扩容后网格变高 → 面板也要跟着变高（扩容即在 LayoutLegend 里自动补齐，无需外部再触发）。
            bool resized = EnsurePanelHeight();
            RectTransform inner = panel.inner.rectTransform;
            int w = Mathf.RoundToInt(inner.sizeDelta.x);
            int h = Mathf.RoundToInt(inner.sizeDelta.y);
            if (w <= 0 || h <= 0) return;
            if (!force && !resized && w == legendInnerW && h == legendInnerH) return;
            int oldW = legendInnerW;
            legendInnerW = w;
            legendInnerH = h;
            bool reflow = force || oldW != w;
            if (reflow)
            {
                bool rowsChanged = ArrangeLegendItems(w);
                if (rowsChanged && EnsurePanelHeight())
                {
                    // 行数变化会让面板高度跟着变，重新取一次内区高度再摆图例。
                    h = Mathf.RoundToInt(inner.sizeDelta.y);
                    legendInnerH = h;
                }
            }
            PlaceLegendRoot(w, h);
        }
        catch { }
    }

    private int LegendBlockHeight
    {
        get { return legendRows * LegendHeight + (legendRows - 1) * 1; }
    }

    // 单行需 28；两行（长外文词条）需 50，保证图例整块落在网格下方、不压网格。
    private int ExtraHeight
    {
        get { return legendRows <= 1 ? ExtraPanelHeight : 50; }
    }

    private void PlaceLegendRoot(int w, int h)
    {
        legendRoot.anchorMin = legendRoot.anchorMax = new Vector2(0f, 1f);
        legendRoot.pivot = new Vector2(0f, 1f);
        legendRoot.anchoredPosition = new Vector2(0f, -(h - LegendBlockHeight - LegendBottomMargin));
        legendRoot.sizeDelta = new Vector2(w, LegendBlockHeight);
    }

    // 确定性字宽估算：TMP 动态 CJK 字体下 preferredWidth 常测得接近 0，导致色块与文字挤在左侧互相重叠。
    // 按字符类别估算宽度（单位 em）：汉字/全角≈1，空格≈0.30，'/' 等窄符号≈0.42，ASCII≈0.60，再留 3.5%+0.6px 余量。
    private static float EstimateLabelWidth(string s, float fontSize)
    {
        if (string.IsNullOrEmpty(s)) return 0f;
        float em = 0f;
        for (int i = 0; i < s.Length; i++)
        {
            char ch = s[i];
            if (ch == ' ') em += 0.30f;
            else if (ch == '/' || ch == '|' || ch == '\\' || ch == '.' || ch == ',' || ch == ':' || ch == ';' || ch == '\'' || ch == '-') em += 0.42f;
            else if (ch < 0x80) em += 0.60f;
            else em += 1.0f;
        }
        return em * fontSize * 1.035f + 0.6f;
    }

    private struct LegendPlan
    {
        public int Rows;
        public float FontSize;
        public float Swatch;
        public int Gap;
        public float[] TextWidths;
        public float[] RowWidths;
        public float[] RowStarts;
    }

    private LegendPlan BuildLegendPlan(int availWidth, int count)
    {
        float usable = Mathf.Max(40f, availWidth - LegendPadX * 2);
        float[] sizeSteps = { 6.4f, 6.0f, 5.6f, 5.2f, 4.8f, 4.4f };

        // 1) 优先单行（与介绍图一致）。
        for (int s = 0; s < sizeSteps.Length; s++)
        {
            float fs = sizeSteps[s];
            float sw = Mathf.Clamp(Mathf.Round(fs + 0.8f), 5f, 7f);
            int gap = fs >= 5.8f ? 4 : 3;
            float[] widths = new float[count];
            float total = 0f;
            for (int i = 0; i < count; i++)
            {
                TextMeshProUGUI text = legendTexts[i];
                widths[i] = EstimateLabelWidth(text != null ? text.text : string.Empty, fs);
                if (i > 0) total += gap;
                total += sw + 2f + widths[i];
            }
            if (total <= usable)
            {
                return new LegendPlan
                {
                    Rows = 1, FontSize = fs, Swatch = sw, Gap = gap, TextWidths = widths,
                    RowWidths = new[] { total }, RowStarts = new[] { Mathf.Floor((availWidth - total) * 0.5f) },
                };
            }
        }

        // 2) 外文词条较长：分两行（每行 2 项），各自居中。
        int half = (count + 1) / 2;
        for (int s = 0; s < sizeSteps.Length; s++)
        {
            float fs = sizeSteps[s];
            float sw = Mathf.Clamp(Mathf.Round(fs + 0.8f), 5f, 7f);
            int gap = 4;
            float[] widths = new float[count];
            for (int i = 0; i < count; i++)
            {
                TextMeshProUGUI text = legendTexts[i];
                widths[i] = EstimateLabelWidth(text != null ? text.text : string.Empty, fs);
            }
            float row0 = 0f, row1 = 0f;
            for (int i = 0; i < count; i++)
            {
                float itemW = sw + 2f + widths[i];
                if (i < half) row0 += (i > 0 ? gap : 0) + itemW;
                else row1 += (i > half ? gap : 0) + itemW;
            }
            if (row0 <= usable && row1 <= usable)
            {
                return new LegendPlan
                {
                    Rows = 2, FontSize = fs, Swatch = sw, Gap = gap, TextWidths = widths,
                    RowWidths = new[] { row0, row1 },
                    RowStarts = new[] { Mathf.Floor((availWidth - row0) * 0.5f), Mathf.Floor((availWidth - row1) * 0.5f) },
                };
            }
        }

        // 3) 最极端情况：仍用最小字号两行、紧贴排列（确定性步进，绝不重叠）。
        {
            float fs = sizeSteps[sizeSteps.Length - 1];
            float sw = 5f;
            int gap = 2;
            float[] widths = new float[count];
            for (int i = 0; i < count; i++)
            {
                TextMeshProUGUI text = legendTexts[i];
                widths[i] = EstimateLabelWidth(text != null ? text.text : string.Empty, fs);
            }
            float row0 = 0f, row1 = 0f;
            for (int i = 0; i < count; i++)
            {
                float itemW = sw + 2f + widths[i];
                if (i < half) row0 += (i > 0 ? gap : 0) + itemW;
                else row1 += (i > half ? gap : 0) + itemW;
            }
            return new LegendPlan
            {
                Rows = 2, FontSize = fs, Swatch = sw, Gap = gap, TextWidths = widths,
                RowWidths = new[] { row0, row1 }, RowStarts = new[] { 0f, 0f },
            };
        }
    }

    // 按估算宽度确定性排布（不再依赖 preferredWidth），返回行数是否变化（行数变化需把面板撑高）。
    private bool ArrangeLegendItems(int availWidth)
    {
        if (legendTexts.Count == 0 || legendSwatches.Count != legendTexts.Count) return false;
        int count = legendTexts.Count;
        LegendPlan plan = BuildLegendPlan(availWidth, count);
        bool rowsChanged = plan.Rows != legendRows;
        legendRows = plan.Rows;
        int swatchSize = Mathf.RoundToInt(plan.Swatch);
        int perRow = plan.Rows <= 1 ? count : (count + 1) / 2;
        for (int i = 0; i < count; i++)
        {
            int rowIndex = i / perRow;
            int colIndex = i % perRow;
            Image swatch = legendSwatches[i];
            TextMeshProUGUI text = legendTexts[i];
            if (swatch == null && text == null) continue;

            // 先按列累加本行起点 x。
            float x = plan.RowStarts[Mathf.Min(rowIndex, plan.RowStarts.Length - 1)];
            int firstInRow = rowIndex * perRow;
            for (int k = firstInRow; k < i; k++)
            {
                x += plan.Swatch + 2f + plan.TextWidths[k] + plan.Gap;
            }
            float rowTop = -rowIndex * (LegendHeight + 1);
            if (swatch != null)
            {
                RectTransform rt = (RectTransform)swatch.transform;
                rt.anchorMin = rt.anchorMax = new Vector2(0f, 1f);
                rt.pivot = new Vector2(0f, 1f);
                rt.anchoredPosition = new Vector2(Mathf.Round(x), rowTop - Mathf.Floor((LegendHeight - swatchSize) * 0.5f));
                rt.sizeDelta = new Vector2(swatchSize, swatchSize);
            }
            float tx = Mathf.Round(x + plan.Swatch + 2f);
            if (text != null)
            {
                text.color = TankCategoryStyle.LegendTextColor;
                text.fontSize = plan.FontSize;
                text.horizontalAlignment = HorizontalAlignmentOptions.Left;
                text.verticalAlignment = VerticalAlignmentOptions.Middle;
                RectTransform rt = (RectTransform)text.transform;
                rt.anchorMin = rt.anchorMax = new Vector2(0f, 1f);
                rt.pivot = new Vector2(0f, 1f);
                rt.anchoredPosition = new Vector2(tx, rowTop);
                rt.sizeDelta = new Vector2(plan.TextWidths[i] + 3f, LegendHeight);
            }
        }
        return rowsChanged;
    }

    public void Dispose()
    {
        if (disposed) return;
        disposed = true;
        if (legendRoot != null)
        {
            DestroyObject(legendRoot.gameObject);
            legendRoot = null;
        }
        legendSwatches.Clear();
        legendTexts.Clear();
        if (frameHost != null)
        {
            DestroyObject(frameHost.gameObject);
            frameHost = null;
        }
        framePool.Clear();
        snapshot.Clear();
        framesVisible = false;
        panel = null;
        row = null;
    }

    private static void DestroyObject(GameObject go)
    {
        if (go == null) return;
        try { UnityEngine.Object.Destroy(go); } catch { }
    }
}