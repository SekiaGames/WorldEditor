﻿﻿﻿﻿using System;
namespace ET.OpenWC3;

using ET.StandalonePathing.Unit;
using ET.StandalonePathing.Orders;
using ET.OpenWC3.Pathing;



public partial class COrderPoint : COrder
{
    public COrderPoint() { }

    public COrderPoint(Vec2 point, int orderId, int source = 0)
    {
        ET.StandalonePathing.Orders.NativePointOrderConstruction.Configure(
            this, orderId, source, point.X, point.Y);
    }

    public COrderPoint(Vec2 first, Vec2 second, int orderId, int source = 0)
        : this(first, orderId, source) => PointB = second;

    public Vec2 Point { get => new(X48, Y50); set { X48 = value.X; Y50 = value.Y; } }

    public bool IsRallyMove { get; set; }

    public float X48;
    public float Y50;
    public OrderPointData? Point54;

    public bool HasPoint => Point54 != null;        // 槽 31 镜像

    public Vec2 PointA { get => Point; set => Point = value; }
    public FloatMini X2 = new();
    public FloatMini Y2 = new();
    public bool HasSecondPoint { get; private set; }
    public Vec2 PointB
    {
        get => new(X2.Value, Y2.Value);
        set { X2.Value = value.X; Y2.Value = value.Y; HasSecondPoint = true; }
    }
}



public partial class COrderTarget : COrder
{
    public bool IsFollowCommand => false;

    public COrderTarget()
    {
        PointData.PointHost = this;
    }

    public COrderTarget(Vec2 point, int orderId, int source = 0) : base(orderId, source)
    {
        PointData = new COrderPoint(point, orderId, source);
        PointData.PointHost = this;
    }

    public UnitLegacy Target
    {
        get => Target64 as UnitLegacy;
        set
        {
            if (ReferenceEquals(Target64, value)) return;
            Target64 = value;
            NotifyTargetChanged();
        }
    }

    public COrderTarget(UnitLegacy t, MovementGroup? movementGroup = null, bool autoRetarget = false, bool allowChase = true)
        : this(t?.Pos ?? default, 851983)
    {
        Target = t;
        CommandIdentity = movementGroup?.GroupId ?? 0;
        this.ConfigureTargetRequest(autoRetarget, allowChase);
    }

    internal COrderPoint PointData = new();
    public bool IsRallyMove { get; set; }
    public float X48 { get => PointData.X48; set => PointData.X48 = value; }
    public float Y50 { get => PointData.Y50; set => PointData.Y50 = value; }
    public OrderPointData? Point54 { get => PointData.Point54; set => PointData.Point54 = value; }
    public bool HasPoint => PointData.HasPoint;
    public Vec2 Point { get => PointData.Point; set => PointData.Point = value; }
    public Vec2 PointA { get => PointData.PointA; set => PointData.PointA = value; }
    public Vec2 PointB { get => PointData.PointB; set => PointData.PointB = value; }
    public bool HasSecondPoint => PointData.HasSecondPoint;

    public COrderPoint PointOrder()
    {
        PointData.FieldC = this.FieldC;
        PointData.Field10 = this.Field10;
        PointData.ReferenceCount4 = this.ReferenceCount4;
        PointData.RefCount = this.RefCount;
        PointData.Field20 = this.Field20;
        PointData.Field24 = this.Field24;
        PointData.Field28 = this.Field28;
        PointData.NextOrder2c = this.NextOrder2c;
        PointData.List38 = this.List38;
        PointData.EventTargetKind = EventTargetKind;
        PointData.OrderTargetItem = OrderTargetItem;
        PointData.CommandIdentity = CommandIdentity;
        PointData.IsRallyMove = IsRallyMove;
        return PointData;
    }

    internal COrderTargetData TargetData = new();
    public NativeListHead TargetIds => TargetData.TargetIds;
    public object? Target64 { get => TargetData.Target64; set => TargetData.Target64 = value; }

    public bool HasTarget => HasPoint && TargetData.Target64 != null;    // 槽 31 镜像

    protected static object? ResolveTarget(NativeListHead identity,
        Func<NativeListHead, object?>? resolveTarget)
    {
        if ((identity.First & identity.Last) == -1) return null;
        ArgumentNullException.ThrowIfNull(resolveTarget);
        return resolveTarget(identity);
    }
}


