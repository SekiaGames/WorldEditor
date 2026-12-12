namespace ET.OpenWC3;


[EnableClass]
public partial class COrderPoint
{
    public COrderPoint() { }
    public COrderPoint(Vec2 point, int orderId, int source = 0)
    {
        ET.StandalonePathing.Orders.NativePointOrderConstruction.Configure(
            this, orderId, source, point.X, point.Y);
    }
    public COrderPoint(Vec2 first, Vec2 second, int orderId, int source = 0)
        : this(first, orderId, source) => PointB = second;
    // 订单点位 (move/attack-move 0xd000f 等点型订单的目标坐标)。
    public Vec2 Point { get => new(X48, Y50); set { X48 = value.X; Y50 = value.Y; } }
    // Simulation dispatch provenance for rally AI admission, not a native field.
    public bool IsRallyMove { get; set; }
    internal COrder PointHost;
    public COrder HostOrder => PointHost ?? this;
}


public static class COrderPointOrderQueries
{
    public static COrderPoint AsPointOrder(this COrder order) => order switch
    {
        COrderPoint point => point,
        COrderTarget target => target.PointOrder(),
        _ => null,
    };
    public static bool IsPointOrder(this COrder order) => order is COrderPoint or COrderTarget;
}


public partial class COrderTarget
{
    // Simulation dispatch data; not an added native field or virtual slot.
    public bool IsFollowCommand => false;
    public COrderTarget() => PointData.PointHost = this;
    // 1e94b0 descriptor bit4 selects 67e640 even for an empty widget target.
    public COrderTarget(Vec2 point, int orderId, int source = 0) : base(orderId,source)
    {
        PointData = new COrderPoint(point, orderId, source) { PointHost = this };
    }
    // 目标型订单 (attack 851983/smart 等携带对象目标)。
    public UnitLegacy Target
    {
        get=>Target64 as UnitLegacy;
        set {if(ReferenceEquals(Target64,value))return;Target64=value;NotifyTargetChanged();}
    }
}
