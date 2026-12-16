﻿using System;
using ET.OpenWC3.Pathing;
using ET.StandalonePathing.Unit;

namespace ET.OpenWC3;

public enum COrderShape : byte
{
    Plain,
    Point,
    Target,
}

[EnableClass]
public partial class COrder
{
    internal COrderState _state = new() { TargetAllowChase = true, TargetData = new COrderTargetData() };
    public COrder() { }
    public COrder(int command, int source = 0) =>
        ET.StandalonePathing.Orders.NativeOrderConstruction.Configure(this, command, source);
    internal COrder(Vec2 point, int orderId, int source, COrderShape shape)
    {
        this._state.Shape = shape;
        ET.StandalonePathing.Orders.NativePointOrderConstruction.Configure(
            this, orderId, source, point.X, point.Y);
    }
    public COrder(Vec2 point, int orderId, int source = 0)
        : this(point, orderId, source, COrderShape.Target)
    {
        this._state.PointHost = this;
    }
    public COrder(Vec2 first, Vec2 second, int orderId, int source, COrderShape shape)
        : this(first, orderId, source, shape) => this.PointB = second;
    public COrder(Vec2 t) : this(t, t, null, null) { }
    public COrder(Vec2 target, Vec2 moveTarget, MovementGroup? movementGroup)
        : this(target, moveTarget, movementGroup, null) { }
    internal COrder(Vec2 target, Vec2 moveTarget, MovementGroup? movementGroup, UnitLegacy strategicTarget)
        : this(target, 851983)
    {
        this.CommandIdentity = movementGroup?.GroupId ?? 0;
        PointRequestRegistry.Configure(this, moveTarget, movementGroup, strategicTarget);
    }
    public COrder(UnitLegacy t, MovementGroup? movementGroup = null, bool autoRetarget = false, bool allowChase = true)
        : this(t?.Pos ?? default, 851983)
    {
        this.Target = t;
        this.CommandIdentity = movementGroup?.GroupId ?? 0;
        this.ConfigureTargetRequest(autoRetarget, allowChase);
    }
    public override string ToString() => COrderDataSystem.FormatOrder(this);
}
