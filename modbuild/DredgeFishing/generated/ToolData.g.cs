// Auto-generated tool art masks. Do not edit by hand.
namespace DredgeFishing
{
    public static class ToolData
    {
        public sealed class ToolDef
        {
            public string Id; public string Name; public string Sprite;
            public int W; public int H; public string Mask; public long Price;
            public string MaterialId; public int MaxLevel;
        }
        public static readonly ToolDef Rod = new ToolDef {
            Id="dredge_rod", Name="钓鱼竿", Sprite="dredge_rod", W=4,H=1,
            Mask="1111", Price=120, MaterialId="scrap_metal", MaxLevel=5
        };
        public static readonly ToolDef Basket = new ToolDef {
            Id="dredge_basket", Name="科技鱼箱", Sprite="dredge_basket", W=2,H=3,
            Mask="111111", Price=800, MaterialId="metal_ingot", MaxLevel=5
        };
        public static readonly ToolDef Kit = new ToolDef {
            Id="dredge_angler_kit", Name="钓鱼佬套装", Sprite="dredge_angler_kit", W=4,H=4,
            Mask="1111111111111111", Price=350, MaterialId="", MaxLevel=0
        };
    }
}
