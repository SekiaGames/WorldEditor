﻿﻿﻿﻿﻿﻿﻿using System;
using System.Collections.Generic;
using ET.OpenWC3.Pathing;
using ET.StandalonePathing.Unit;

namespace ET.OpenWC3;



[EnableClass]
public partial class COrder
{

    internal void ClearTargetChanged()=>_state.QueueOwner=null;
    internal void BindOwnerQueue(UnitLegacy unit)=>_state.QueueOwner=unit;
    internal void NotifyTargetChanged()
    {
        if(_state.QueueOwner!=null&&_state.QueueOwner.HasOrders)
            _state.QueueOwner.Orders.OnOrderTargetChanged();
    }
    // JASS 下令时保留原始 Warcraft order id，供 GetUnitCurrentOrder/GetIssuedOrderId 使用。
    public int JassOrderId { get => this.Field24; set => this.Field24 = value; }
    public EventTargetKind EventTargetKind { get => _state.EventTargetKind; set => _state.EventTargetKind = value; }
    // Item widgets live in the simulation layer; retain their identity without
    // making the core order queue depend on the JASS item implementation.
    public object OrderTargetItem { get => _state.OrderTargetItem; set => _state.OrderTargetItem = value; }
    // 69bc60/6a0740: identity of the command context, null = (-1,-1).
    // Shared by one dispatch, independently of spatial MovementRequest IDs.
    public int CommandIdentity { get => _state.CommandIdentity; set => _state.CommandIdentity = value; }
    internal bool GroupRetained { get => _state.GroupRetained; set => _state.GroupRetained = value; }
    internal EntityRef<Scene> GroupRetainScene { get => _state.GroupRetainScene; set => _state.GroupRetainScene = value; }
    internal UnitLegacy QueueOwner => _state.QueueOwner;




    // Optional non-combat work animation selected while the order is stationary.
    public void OnStart(UnitLegacy u)=>COrderBehaviorSystem.OnStart(this,u);
    public void OnEnd(UnitLegacy u, bool interrupted)=>COrderBehaviorSystem.OnEnd(this,u,interrupted);
    public COrder Execute(UnitLegacy u, float dt)=>COrderBehaviorSystem.Execute(this,u,dt);
    public override string ToString()
    {
        COrderPoint pointOrder = this.AsPointOrder();
        return this.Field24 switch
        {
            851980 when pointOrder != null => $"设置集结点->{pointOrder.Point}",
            851972 => "停止", 851993 => "保持原位",
            851983 when this is COrderTarget march && march.IsPointAttackCommand() => $"A移动->{march.Point}",
            851983 when this is COrderTarget {Target:not null} attack => $"攻击 {attack.Target.Name}",
            851971 when this is COrderTarget attack && attack.IsAttackCommand() => $"智能攻击 {attack.Target.Name}",
            851971 when this is COrderTarget {IsFollowCommand:true} follow => $"智能目标 {follow.Target?.SimulationId}/{follow.Target?.Name}",
            851986 when pointOrder != null => $"移动→{pointOrder.Point}",
            851971 when pointOrder != null => $"智能移动→{pointOrder.Point}",
            851990 when pointOrder != null => $"巡逻→{pointOrder.Point}",
            851991 when pointOrder != null => $"巡逻 {pointOrder.PointB} ↔ {pointOrder.PointA}",
            _ when this.SpecialKind == COrderSpecialKind.InjuryFlee => $"受伤撤离->{this.InjuryDestination}",
            _ when this.SpecialKind == COrderSpecialKind.Build => $"建造->{this.ConstructionPoint}",
            _ when this.SpecialKind == COrderSpecialKind.ResumeConstruction => "继续建造",
            _ when this.SpecialKind == COrderSpecialKind.Cast => $"施放 {this.CastAbility?.Name}" + (this.CastTarget != null ? $"→{this.CastTarget.Name}" : ""),
            _ when this.SpecialKind == COrderSpecialKind.Repair => "修理",
            _ => base.ToString()
        };
    }
    internal COrderState _state = new() { TargetAllowChase = true };
    public COrder() { }
    public COrder(int command, int source = 0) =>
        ET.StandalonePathing.Orders.NativeOrderConstruction.Configure(this, command, source);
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
    public bool IsFollowCommand => false;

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
        Target = t;
        CommandIdentity = movementGroup?.GroupId ?? 0;
        this.ConfigureTargetRequest(autoRetarget, allowChase);
    }

    public bool IsRallyMove { get; set; }

    internal COrderTargetData TargetData = new();

    public NativeListHead TargetIds => TargetData.TargetIds;

    public object? Target64 { get => TargetData.Target64; set => TargetData.Target64 = value; }

    public bool HasTarget => this.HasPoint && TargetData.Target64 != null;

    protected static object? ResolveTarget(NativeListHead identity,
        Func<NativeListHead, object?>? resolveTarget)
    {
        if ((identity.First & identity.Last) == -1) return null;
        ArgumentNullException.ThrowIfNull(resolveTarget);
        return resolveTarget(identity);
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
}
