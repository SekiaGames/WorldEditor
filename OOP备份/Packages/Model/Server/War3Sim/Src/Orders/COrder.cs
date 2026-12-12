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
    // 订单点位 (move/attack-move 0xd000f 等点型订单的目标坐标)。
    public Vec2 Point { get => new(X48, Y50); set { X48 = value.X; Y50 = value.Y; } }
    // Simulation dispatch provenance for rally AI admission, not a native field.
    public bool IsRallyMove { get; init; }
}


[EnableClass]
public partial class COrderPoint2
{
    public COrderPoint2() { }
    public COrderPoint2(Vec2 first, Vec2 second, int orderId, int source = 0)
        : base(first, orderId, source) => PointB = second;
    // 双点订单 (patrol 往返两点)。
    public Vec2 PointA { get => Point; set => Point = value; }
    public Vec2 PointB { get => new(X2.Value, Y2.Value); set { X2.Value = value.X; Y2.Value = value.Y; } }
}



public partial class COrderTarget
{
    // Simulation dispatch query; not an added native field or virtual slot.
    public bool IsFollowCommand => false;
    public bool IsAttackCommand => !IsFollowCommand && (TargetConfigured
        || GetType()==typeof(COrderTarget) && Field24 is (851983 or 851971) && Target!=null);
    public COrderTarget() { }
    // 1e94b0 descriptor bit4 selects 67e640 even for an empty widget target.
    public COrderTarget(Vec2 point, int orderId, int source = 0) : base(point,orderId,source) { }
    // 目标型订单 (attack 851983/smart 等携带对象目标)。
    public UnitLegacy Target
    {
        get=>Target64 as UnitLegacy;
        set {if(ReferenceEquals(Target64,value))return;Target64=value;NotifyTargetChanged();}
    }
}
