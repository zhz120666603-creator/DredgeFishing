namespace DredgeFishing.Tank;

public sealed class TankModeState
{
    public bool Viewing { get; private set; }

    public TankModeState()
    {
        // 鱼箱默认进入观赏模式；放入鱼后直接游动，取放鱼再切管理。
        Viewing = true;
    }

    public void Open()
    {
        Viewing = true;
    }

    public bool SelectManagement(bool management, bool dragging)
    {
        if (dragging || Viewing == !management)
        {
            return false;
        }
        Viewing = !management;
        return true;
    }
}
