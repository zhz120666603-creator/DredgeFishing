using System;
using System.Collections.Generic;

namespace DredgeFishing.Tank.Core;

/// <summary>
/// v3.11.49 领地鱼群：每种鱼在鱼缸里分到一块领地，同种鱼共享一个缓慢巡游的
/// “鱼群锚点”，围绕锚点错落成群；不同物种的锚点各守一块互不重叠的分区。
/// </summary>
public sealed class SchoolTerritory
{
    public string Key = "";
    public double X0, Y0, X1, Y1;
    public double AnchorX, AnchorY, AnchorVX, AnchorVY;
    public double Phase;

    private double dir = 1.0;

    public double Width => Math.Max(1.0, X1 - X0);
    public double Height => Math.Max(1.0, Y1 - Y0);

    public void Configure(string key, double x0, double y0, double x1, double y1, int seed)
    {
        Key = key ?? "";
        X0 = x0;
        Y0 = y0;
        X1 = x1;
        Y1 = y1;
        Phase = (Math.Abs(seed) % 628) * 0.01;
        dir = (seed & 1) == 0 ? 1.0 : -1.0;
        AnchorX = (x0 + x1) * 0.5 + dir * Width * 0.08;
        AnchorY = (y0 + y1) * 0.5 + Math.Sin(Phase) * Height * 0.07;
        AnchorVX = dir;
        AnchorVY = 0.0;
    }

    public bool SameRect(double x0, double y0, double x1, double y1)
    {
        return Math.Abs(X0 - x0) < 0.75 && Math.Abs(Y0 - y0) < 0.75
            && Math.Abs(X1 - x1) < 0.75 && Math.Abs(Y1 - y1) < 0.75;
    }

    /// <summary>每帧推进鱼群锚点：在领地内左右缓慢巡游，并带一点上下起伏。</summary>
    public void Tick(double dt, double speed)
    {
        if (dt <= 0.0 || speed <= 0.0) return;
        double step = Math.Min(dt, 0.1);
        double marginX = Math.Max(2.0, Width * 0.26);
        double marginY = Math.Max(2.0, Height * 0.20);
        double left = X0 + marginX;
        double right = X1 - marginX;
        if (right < left)
        {
            left = right = (X0 + X1) * 0.5;
        }
        AnchorX += dir * speed * step;
        if (AnchorX >= right)
        {
            AnchorX = right;
            dir = -1.0;
        }
        else if (AnchorX <= left)
        {
            AnchorX = left;
            dir = 1.0;
        }

        Phase += step * 0.72;
        double midY = (Y0 + Y1) * 0.5;
        double ampY = Math.Max(0.0, (Y1 - Y0) * 0.5 - marginY);
        double newY = midY + Math.Sin(Phase) * ampY * 0.75;
        AnchorVX = dir * speed;
        AnchorVY = (newY - AnchorY) / step;
        AnchorY = newY;
    }

    /// <summary>每条鱼在鱼群里的目标位置：绕锚点做缓慢旋转的菱形/环状错落，避免挤成一点。</summary>
    public void TargetFor(int slot, int count, out double tx, out double ty)
    {
        if (count <= 1)
        {
            tx = AnchorX;
            ty = AnchorY;
            return;
        }
        double spreadX = Math.Min(Width * 0.25, 12.0 + count * 6.0);
        double spreadY = Math.Min(Height * 0.24, 8.0 + count * 3.0);
        double angle = slot * 2.39996323 + Phase * 0.55;
        double ring = 0.48 + 0.52 * (((slot * 37) % 100) / 100.0);
        tx = AnchorX + Math.Cos(angle) * spreadX * ring;
        ty = AnchorY + Math.Sin(angle) * spreadY * ring;
    }
}

/// <summary>按物种数量把鱼缸水体划分为互不重叠的领地矩形（x0,y0,x1,y1）。</summary>
public static class TerritoryLayout
{
    public static void Compute(int count, double x0, double y0, double x1, double y1, List<double[]> zones)
    {
        zones.Clear();
        if (count <= 0) return;
        int cols, rows;
        double w = Math.Max(1.0, x1 - x0);
        double h = Math.Max(1.0, y1 - y0);
        bool portrait = h > w * 1.15;
        if (portrait)
        {
            // 竖长鱼缸（潮汐收藏室观景缸 320×498）：尽量少分列、多分层，
            // 让细长鱼在领地里仍有足够的横向游动空间（2 种鱼 = 上下两层，3~4 种 = 2×2）。
            if (count == 1) { cols = 1; rows = 1; }
            else if (count == 2) { cols = 1; rows = 2; }
            else { cols = 2; rows = (count + 1) / 2; }
        }
        else if (count == 1)
        {
            cols = 1;
            rows = 1;
        }
        else if (count == 2)
        {
            cols = 2;
            rows = 1;
        }
        else if (count <= 4)
        {
            cols = 2;
            rows = 2;
        }
        else if (count <= 6)
        {
            cols = 2;
            rows = 3;
        }
        else if (count <= 9)
        {
            cols = 3;
            rows = 3;
        }
        else
        {
            cols = 3;
            rows = (count + 2) / 3;
        }

        double cellW = w / cols;
        double cellH = h / rows;
        double gapX = Math.Min(9.0, cellW * 0.05);
        double gapY = Math.Min(7.0, cellH * 0.05);

        for (int i = 0; i < count; i++)
        {
            int row = i / cols;
            int col = i % cols;
            int rowStart = row * cols;
            int rowCount = Math.Min(cols, count - rowStart);
            double rowOffset = rowCount < cols ? (w - rowCount * cellW) * 0.5 : 0.0;
            double cx0 = x0 + rowOffset + col * cellW;
            double cx1 = cx0 + cellW;
            double cy0 = y0 + row * cellH;
            double cy1 = cy0 + cellH;
            zones.Add(new[]
            {
                cx0 + gapX,
                cy0 + gapY,
                cx1 - gapX,
                cy1 - gapY
            });
        }
    }
}