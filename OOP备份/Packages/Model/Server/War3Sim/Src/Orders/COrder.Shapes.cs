﻿using System;
namespace ET.OpenWC3;

using ET.StandalonePathing.Unit;
using ET.StandalonePathing.Orders;



public partial class COrderPoint : COrder
{
    public override uint VtableVa => 0x6fa4b0c0;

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
    public override uint VtableVa => 0x6fa4b1e8;   // 槽 31=0x6f66e570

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
        PointData.FieldC = FieldC;
        PointData.Field10 = Field10;
        PointData.ReferenceCount4 = ReferenceCount4;
        PointData.RefCount = RefCount;
        PointData.Field20 = Field20;
        PointData.Field24 = Field24;
        PointData.Field28 = Field28;
        PointData.NextOrder2c = NextOrder2c;
        PointData.List38 = List38;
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



public class COrderTarget2 : COrderTarget
{
    public override uint VtableVa => 0x6fa4b27c;

    public NativeListHead TargetIds2 = NativeListHead.Empty;
}
