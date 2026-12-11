namespace ET.OpenWC3;



public sealed class RootAngleOrder : COrder
{
    internal readonly float Angle;

    public RootAngleOrder(float angle, int source) : base(0xd0176, source)
    {
        Angle = angle;
    }
}
