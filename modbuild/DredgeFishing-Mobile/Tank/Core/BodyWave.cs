using System;

namespace DredgeFishing.Tank.Core;

public static class BodyWave
{
    // v3.11.29：鱼尾改为左右（沿身体轴横向）摆动——不再上下扑腾像脚蹼。
    // 头在 u≈1 固定不动，尾在 u≈0 摆幅最大；位移只作用在 x 方向，靠网格横向伸缩/弯曲表现鱼游动时尾部左右甩。
    public static void Offset(int family, double u, double v, double width, double height, double phase, double activity, bool flop, double turn, out double x, out double y)
    {
        x = (y = 0.0);
        double uu = Math.Max(0.0, Math.Min(1.0, u));
        double t = 1.0 - uu;                                    // 0 = 头，1 = 尾
        double act = 0.5 + 0.5 * Math.Max(0.0, Math.Min(1.0, activity));
        if (family == 1)
        {
            // 鳗形（科技鱼箱 FishActor family==1）：从头到尾逐渐放大的横向行波
            double env = 0.10 + 0.90 * Math.Pow(t, 0.85);
            double amp = Math.Min(height * 0.50, width * 0.055);
            if (amp < 2.4) amp = 2.4;
            if (amp > 5.8) amp = 5.8;
            double angle = phase * 1.15 - t * 7.4;
            x = Math.Sin(angle) * env * amp * act;
            x += Math.Sin(angle * 2.0 + 0.9) * env * amp * 0.18 * act;
        }
        else
        {
            // 普通鱼：包络从身体后半段开始、尾端最大；中段叠加很轻的二次谐波避免像僵硬木板
            double tail = Math.Max(0.0, Math.Min(1.0, (0.56 - uu) / 0.56));
            double env = Math.Pow(tail, 1.25);
            double amp = Math.Min(width * 0.062, 6.2);
            if (amp < 2.4) amp = 2.4;
            x = Math.Sin(phase - uu * 5.8) * env * amp * act;
            x += Math.Sin(phase * 0.5 - uu * 3.0) * tail * (1.0 - tail) * 0.9 * act;
        }
        if (flop) x *= 1.7;
        // 转向时尾端顺着甩一下（同样在横向）
        x += turn * t * t * Math.Min(3.2, height * 0.12);
    }
}