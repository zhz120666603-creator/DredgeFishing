namespace DredgeFishing.Tank.Core;

public sealed class BodyPose
{
    public double RollDegrees;

    // 本模组鱼箱不接入死亡翻肚，dead 恒为 false。
    public void Step(double dt, bool dead)
    {
        RollDegrees = 0.0;
    }
}
