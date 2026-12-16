﻿using System;
using ET.OpenWC3.Pathing;
using ET.StandalonePathing.Unit;

namespace ET.OpenWC3;

[EnableClass]
public partial class COrder
{
    internal COrderState _state = new() { TargetAllowChase = true, TargetData = new COrderTargetData() };
    public COrder() { }
    public COrder(int command, int source = 0) =>
        ET.StandalonePathing.Orders.NativeOrderConstruction.Configure(this, command, source);
    public override string ToString() => COrderDataSystem.FormatOrder(this);
}

public partial class COrderPoint : COrder
{
    public COrderPoint() { }

    public COrderPoint(Vec2 point, int orderId, int source = 0)
    {
        ET.StandalonePathing.Orders.NativePointOrderConstruction.Configure(
            this, orderId, source, point.X, point.Y);
    }

    public COrderPoint(Vec2 first, Vec2 second, int orderId, int source = 0)
        : this(first, orderId, source) => this.PointB = second;
}

public partial class COrderTarget : COrder
{
    public COrderTarget()
    {
        this.PointData.PointHost = this;
    }

    public COrderTarget(Vec2 point, int orderId, int source = 0) : base(orderId, source)
    {
        this.PointData = new COrderPoint(point, orderId, source);
        this.PointData.PointHost = this;
    }

    public COrderTarget(UnitLegacy t, MovementGroup? movementGroup = null, bool autoRetarget = false, bool allowChase = true)
        : this(t?.Pos ?? default, 851983)
    {
        this.Target = t;
        this.CommandIdentity = movementGroup?.GroupId ?? 0;
        this.ConfigureTargetRequest(autoRetarget, allowChase);
    }
}
