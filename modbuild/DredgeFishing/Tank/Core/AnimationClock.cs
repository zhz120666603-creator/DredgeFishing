using System;

namespace DredgeFishing.Tank.Core;

public sealed class AnimationClock
{
    public double Phase;

    public void Advance(double dt, double frequency)
    {
        Phase += Math.Max(0.0, Math.Min(0.25, dt)) * frequency;
    }
}
