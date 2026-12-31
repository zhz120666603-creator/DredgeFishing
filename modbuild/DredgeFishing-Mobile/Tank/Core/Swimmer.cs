using System;

namespace DredgeFishing.Tank.Core;

public sealed class Swimmer
{
    public double X;
    public double Y;
    public double VX;
    public double VY;
    public double Speed = 12.0;

    private uint random;
    private double remainder;
    private double choiceTime;
    private double targetSpeed;
    private double vertical;
    private double heading;

    public Swimmer(int seed, double x, double y)
    {
        X = x;
        Y = y;
        random = (uint)(seed + -1640531527);
        if (random == 0)
        {
            random = 1u;
        }
        heading = ((!(Next() < 0.5)) ? 1 : (-1));
        VX = heading * Speed * 0.4;
    }

    private double Next()
    {
        random ^= random << 13;
        random ^= random >> 17;
        random ^= random << 5;
        return (double)random / 4294967296.0;
    }

    // 环形队列专用速度跟踪：切线前馈 + 位置误差校正，不沿用水平巡游的纵向限速。
    public void StepPlay(double dt, double targetX, double targetY, double targetVX, double targetVY, double limit)
    {
        dt = Math.Max(0.0, Math.Min(0.05, dt));
        double vx = targetVX + (targetX-X)*3.0, vy = targetVY + (targetY-Y)*3.0;
        double mag = Math.Sqrt(vx*vx+vy*vy);
        if (mag > limit) { vx *= limit/mag; vy *= limit/mag; }
        double k = 1.0-Math.Exp(-8.0*dt);
        VX += (vx-VX)*k; VY += (vy-VY)*k;
        X += VX*dt; Y += VY*dt;
    }

    public void Step(double dt, double width, double depth, double bodyWidth, double bodyHeight)
    {
        width = Math.Max(0.0, width);
        depth = Math.Max(0.0, depth);
        double num = Math.Min(width / 2.0, Math.Max(0.0, bodyWidth / 2.0));
        double num2 = Math.Min(depth / 2.0, Math.Max(0.0, bodyHeight / 2.0));
        X = Math.Max(num, Math.Min(width - num, X));
        Y = Math.Max(num2, Math.Min(depth - num2, Y));
        remainder += Math.Max(0.0, Math.Min(0.25, dt));
        while (remainder + 1E-10 >= 1.0 / 60.0)
        {
            remainder -= 1.0 / 60.0;
            choiceTime -= 1.0 / 60.0;
            if (choiceTime <= 0.0)
            {
                choiceTime = 0.8 + Next() * 3.6;
                if (Next() < 0.16)
                {
                    heading = 0.0 - heading;
                }
                targetSpeed = ((Next() < 0.14) ? 0.05 : (0.35 + Next() * 0.85));
                vertical = (Next() * 2.0 - 1.0) * 0.33;
            }
            double num3 = Math.Max(5.0, Math.Min(width * 0.22, bodyWidth * 0.7 + 8.0));
            double num4 = Math.Max(0.0, 1.0 - (X - num) / num3);
            double num5 = Math.Max(0.0, 1.0 - (width - num - X) / num3);
            if (num4 > 0.4)
            {
                heading = 1.0;
            }
            if (num5 > 0.4)
            {
                heading = -1.0;
            }
            double num6 = heading * Speed * targetSpeed + (num4 * num4 - num5 * num5) * Speed * 1.8;
            double num7 = Math.Max(3.0, Math.Min(depth * 0.22, bodyHeight + 4.0));
            double num8 = Math.Max(0.0, 1.0 - (Y - num2) / num7);
            double num9 = Math.Max(0.0, 1.0 - (depth - num2 - Y) / num7);
            double num10 = vertical * Speed + (num8 * num8 - num9 * num9) * Speed * 0.6;
            VX += (num6 - VX) * (1.0 / 60.0) * 1.15;
            VY += (num10 - VY) * (1.0 / 60.0) * 0.8;
            X = Math.Max(num, Math.Min(width - num, X + VX * (1.0 / 60.0)));
            Y = Math.Max(num2, Math.Min(depth - num2, Y + VY * (1.0 / 60.0)));
            if (width <= bodyWidth)
            {
                VX = 0.0;
            }
            if (depth <= bodyHeight)
            {
                VY = 0.0;
            }
        }
    }

    /// <summary>
    /// v3.13.2：自由平滑游向指定点（不限制在领地内，只碰缸壁）。
    /// 追食 / 啃草后离开领地的鱼用这个慢慢游回自己的领地，不再瞬间钳位。
    /// </summary>
    public void StepToward(double dt, double width, double depth, double bodyWidth, double bodyHeight,
        double targetX, double targetY, double speedMul)
    {
        if (dt <= 0.0) return;
        dt = Math.Min(0.1, dt);
        width = Math.Max(0.0, width);
        depth = Math.Max(0.0, depth);
        double halfW = Math.Min(width * 0.5, Math.Max(0.0, bodyWidth * 0.5));
        double halfH = Math.Min(depth * 0.5, Math.Max(0.0, bodyHeight * 0.5));
        double minX = halfW, maxX = Math.Max(minX, width - halfW);
        double minY = halfH, maxY = Math.Max(minY, depth - halfH);

        targetX = Math.Max(minX, Math.Min(maxX, targetX));
        targetY = Math.Max(minY, Math.Min(maxY, targetY));
        double dx = targetX - X;
        double dy = targetY - Y;
        double dist = Math.Sqrt(dx * dx + dy * dy);
        double sp = Math.Max(1.0, Speed) * Math.Max(0.15, speedMul);
        double wantVX = dist > 0.5 ? dx / dist * sp : 0.0;
        double wantVY = dist > 0.5 ? dy / dist * sp : 0.0;
        double k = 1.0 - Math.Exp(-3.2 * dt);
        VX += (wantVX - VX) * k;
        VY += (wantVY - VY) * k;
        X += VX * dt;
        Y += VY * dt;
        if (X < minX) { X = minX; if (VX < 0.0) VX = 0.0; }
        else if (X > maxX) { X = maxX; if (VX > 0.0) VX = 0.0; }
        if (Y < minY) { Y = minY; if (VY < 0.0) VY = 0.0; }
        else if (Y > maxY) { Y = maxY; if (VY > 0.0) VY = 0.0; }
    }

    /// <summary>
    /// v3.11.49 领地鱼群游动：只在 zone 矩形（领地）内活动，朝同种鱼群给出的目标点靠拢，
    /// 并顺着鱼群锚点的速度同向游动；靠近领地边界时提前折返，不会越界到别的鱼种领地。
    /// </summary>
    public void StepTerritory(double dt, double width, double depth, double bodyWidth, double bodyHeight,
        double zoneX0, double zoneY0, double zoneX1, double zoneY1,
        double targetX, double targetY, double alignVX, double alignVY)
    {
        width = Math.Max(0.0, width);
        depth = Math.Max(0.0, depth);
        double halfW = Math.Max(0.0, bodyWidth * 0.5);
        double halfH = Math.Max(0.0, bodyHeight * 0.5);

        double left = zoneX0 + halfW;
        double right = zoneX1 - halfW;
        if (right < left)
        {
            double c = (zoneX0 + zoneX1) * 0.5;
            left = right = c;
        }
        double tankMinX = Math.Min(width * 0.5, halfW);
        left = Math.Max(left, tankMinX);
        right = Math.Min(right, width - tankMinX);
        if (right < left)
        {
            double c = (left + right) * 0.5;
            left = right = c;
        }

        double bottom = zoneY0 + halfH;
        double top = zoneY1 - halfH;
        if (top < bottom)
        {
            double c = (zoneY0 + zoneY1) * 0.5;
            bottom = top = c;
        }
        double tankMinY = Math.Min(depth * 0.5, halfH);
        bottom = Math.Max(bottom, tankMinY);
        top = Math.Min(top, depth - tankMinY);
        if (top < bottom)
        {
            double c = (bottom + top) * 0.5;
            bottom = top = c;
        }

        X = Math.Max(left, Math.Min(right, X));
        Y = Math.Max(bottom, Math.Min(top, Y));
        remainder += Math.Max(0.0, Math.Min(0.25, dt));
        double maxVX = Math.Max(1.2, Speed * 0.85);
        double maxVY = Math.Max(0.8, Speed * 0.34);
        while (remainder + 1E-10 >= 1.0 / 60.0)
        {
            remainder -= 1.0 / 60.0;
            double tx = Math.Max(left, Math.Min(right, targetX));
            double ty = Math.Max(bottom, Math.Min(top, targetY));
            double dx = tx - X;
            double dy = ty - Y;

            double wantVX = alignVX * 0.9 + dx * 1.05;
            double wantVY = alignVY * 0.65 + dy * 0.85;

            double edgeW = Math.Min(28.0, Math.Max(4.0, (right - left) * 0.30));
            if (right - left > 0.5)
            {
                if (X - left < edgeW)
                {
                    wantVX += maxVX * 1.35 * (1.0 - (X - left) / edgeW);
                }
                else if (right - X < edgeW)
                {
                    wantVX -= maxVX * 1.35 * (1.0 - (right - X) / edgeW);
                }
            }
            double edgeH = Math.Min(18.0, Math.Max(3.0, (top - bottom) * 0.32));
            if (top - bottom > 0.5)
            {
                if (Y - bottom < edgeH)
                {
                    wantVY += maxVY * 1.1 * (1.0 - (Y - bottom) / edgeH);
                }
                else if (top - Y < edgeH)
                {
                    wantVY -= maxVY * 1.1 * (1.0 - (top - Y) / edgeH);
                }
            }

            wantVX = Math.Max(-maxVX, Math.Min(maxVX, wantVX));
            wantVY = Math.Max(-maxVY, Math.Min(maxVY, wantVY));
            VX += (wantVX - VX) * (1.0 / 60.0) * 2.3;
            VY += (wantVY - VY) * (1.0 / 60.0) * 1.7;
            X += VX * (1.0 / 60.0);
            Y += VY * (1.0 / 60.0);
            if (X < left)
            {
                X = left;
                if (VX < 0.0) VX *= 0.15;
            }
            else if (X > right)
            {
                X = right;
                if (VX > 0.0) VX *= 0.15;
            }
            if (Y < bottom)
            {
                Y = bottom;
                if (VY < 0.0) VY *= 0.15;
            }
            else if (Y > top)
            {
                Y = top;
                if (VY > 0.0) VY *= 0.15;
            }
        }
    }
}
