using System;

namespace DredgeFishing.Tank.Core;

public static class EelBodyWave
{
    // v3.11.29：长条鳗形 / 龙鱼 / 帆蜥鱼改为「横向」S 形波动：只沿身体轴（x）左右甩尾，头稳尾大，
    // 不再向屏幕上下起伏。
    public static void Offset(double u, double v, double width, double height, double phase, double activity, bool flop, double turn, out double x, out double y)
    {
        x = (y = 0.0);
        double uu = Math.Max(0.0, Math.Min(1.0, u));
        double t = 1.0 - uu;                                        // 0 = 头，1 = 尾
        double act = 0.55 + 0.45 * Math.Max(0.0, Math.Min(1.0, activity));
        double amp = Math.Min(width * 0.055, height * 0.50);
        if (amp < 2.6) amp = 2.6;
        if (amp > 6.0) amp = 6.0;
        double env = 0.10 + 0.90 * Math.Pow(t, 0.8);
        double angle = phase * 1.15 - t * 7.4;
        x = Math.Sin(angle) * env * amp * act;
        x += Math.Sin(angle * 2.0 + 0.9) * env * amp * 0.18 * act;
        if (flop) x *= 1.6;
        double t2 = Math.Max(0.0, Math.Min(1.0, turn));
        x += t2 * t * t * Math.Min(3.4, height * 0.12);
    }
}