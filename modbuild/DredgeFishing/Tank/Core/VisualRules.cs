using System;

namespace DredgeFishing.Tank.Core;

public static class VisualRules
{
    public static double SourceU(int family, double u, bool headFacesRight)
    {
        if (!headFacesRight)
        {
            return 1.0 - u;
        }
        return u;
    }

    public static double FitAngle(double width, double height, double bodyWidth, double bodyHeight, double degrees, double padding)
    {
        double num = 0.0;
        double num2 = Math.Abs(degrees);
        for (int i = 0; i < 18; i++)
        {
            double num3 = (num + num2) * 0.5;
            double num4 = num3 * Math.PI / 180.0;
            double num5 = Math.Abs(Math.Cos(num4)) * bodyWidth + Math.Abs(Math.Sin(num4)) * bodyHeight + padding * 2.0;
            double num6 = Math.Abs(Math.Sin(num4)) * bodyWidth + Math.Abs(Math.Cos(num4)) * bodyHeight + padding * 2.0;
            if (num5 <= width && num6 <= height)
            {
                num = num3;
            }
            else
            {
                num2 = num3;
            }
        }
        return Math.Sign(degrees) * num;
    }
}
