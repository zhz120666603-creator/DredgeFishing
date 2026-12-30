using System;

namespace DredgeFishing.Tank.Core;

public static class BodySizing
{
    private static bool PositiveFinite(double value)
    {
        if (value > 0.0 && !double.IsNaN(value))
        {
            return !double.IsInfinity(value);
        }
        return false;
    }

    public static BodyDimensions Calculate(double sourceWidth, double sourceHeight, double footprintWidth, double footprintHeight, double width, double height)
    {
        if (!PositiveFinite(sourceWidth) || !PositiveFinite(sourceHeight) || !PositiveFinite(footprintWidth) || !PositiveFinite(footprintHeight) || !PositiveFinite(width) || !PositiveFinite(height) || width <= 8.0 || height <= 8.0)
        {
            return new BodyDimensions(0.0, 0.0);
        }
        double num = Math.Max(footprintWidth, footprintHeight);
        double num2 = Math.Min(footprintWidth, footprintHeight);
        double num3 = ((sourceWidth >= sourceHeight) ? num : num2);
        double num4 = ((sourceWidth >= sourceHeight) ? num2 : num);
        double val = Math.Min(num3 / sourceWidth, num4 / sourceHeight);
        val = Math.Min(val, Math.Min((width - 8.0) / sourceWidth, (height - 8.0) / sourceHeight));
        return new BodyDimensions(sourceWidth * val, sourceHeight * val);
    }
}
