using System;
using System.Collections.Generic;
using ET.OpenWC3.Pathing;

namespace ET.OpenWC3;



public partial class COrder
{

    struct OwnerLink
    {
        public UnitLegacy QueueUnit;
    }
    OwnerLink _ownerLink;
    internal void ClearTargetChanged()=>_ownerLink.QueueUnit=null;
    internal void BindOwnerQueue(UnitLegacy unit)=>_ownerLink.QueueUnit=unit;
    internal void NotifyTargetChanged()
    {
        if(_ownerLink.QueueUnit!=null&&_ownerLink.QueueUnit.HasOrders)
            _ownerLink.QueueUnit.Orders.OnOrderTargetChanged();
    }
    // JASS 下令时保留原始 Warcraft order id，供 GetUnitCurrentOrder/GetIssuedOrderId 使用。
    public int JassOrderId { get => Field24; set => Field24 = value; }
    public EventTargetKind EventTargetKind;
    // Item widgets live in the simulation layer; retain their identity without
    // making the core order queue depend on the JASS item implementation.
    public object OrderTargetItem;
    // 69bc60/6a0740: identity of the command context, null = (-1,-1).
    // Shared by one dispatch, independently of spatial MovementRequest IDs.
    public int CommandIdentity { get; set; }
    internal bool GroupRetained;
    internal EntityRef<Scene> GroupRetainScene;
    internal UnitLegacy QueueOwner => _ownerLink.QueueUnit;




    // Optional non-combat work animation selected while the order is stationary.
    public virtual void OnStart(UnitLegacy u)=>COrderBehaviorSystem.OnStart(this,u);
    public virtual void OnEnd(UnitLegacy u, bool interrupted)=>COrderBehaviorSystem.OnEnd(this,u,interrupted);
    public virtual COrder Execute(UnitLegacy u, float dt)=>COrderBehaviorSystem.Execute(this,u,dt);
    public virtual string WorkAnimation => null;
    // A work cycle can restart while retaining the same animation tag (harvest).
    public virtual int WorkAnimationRestartVersion => 0;
    // A single work stroke may queue an idle clip until the next simulation cycle.
    public virtual string WorkAnimationFollowup => null;
    // Widget attacks share the unit attack presentation without masquerading as
    // looping work (which cannot align a swing to its damage point).
    public virtual IReadOnlyCollection<string> WorkAnimationSecondaryTags =>
        Array.Empty<string>();
    public virtual bool Interruptable => true;
    public override string ToString()
    {
        COrderPoint pointOrder = this.AsPointOrder();
        return Field24 switch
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
            _ => base.ToString()
        };
    }
}
