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
    public object CommandIdentity { get; set; }
    public virtual void OnStart(UnitLegacy u)
    {
        if(this is COrderTarget {IsFollowCommand:true} follow && GetType()==typeof(COrderTarget))
        {
            if(!ReferenceEquals(u.Current,this))return;
            var ability=u.EnsureMovementAbility();
            if(ability!=null&&ReferenceEquals(u.Current,this)&&ReferenceEquals(u.Abilities.Move,ability))
                ability.BeginFollow(follow);
            return;
        }
        if(this is COrderTarget pointAttack && pointAttack.IsPointAttackCommand() && GetType()==typeof(COrderTarget))
        {
            var dispatchOwner=u.Current;var ability=u.EnsureMovementAbility();
            if(ability!=null&&ReferenceEquals(u.Current,dispatchOwner)&&ReferenceEquals(u.Abilities.Move,ability))
                ability.BeginPointAttack(pointAttack);
            return;
        }
        if (this is COrderTarget attack && attack.IsAttackCommand() && GetType()==typeof(COrderTarget))
        {
            u.Attack?.BeginTargetOrder(attack);
            return;
        }
        COrderPoint pointOrder = this.AsPointOrder();
        bool pointMove = Field24 is (851986 or 851971) && pointOrder != null && GetType() == typeof(COrderTarget);
        bool patrolEntry = Field24 == 851990 && pointOrder != null && GetType() == typeof(COrderTarget);
        bool patrol = Field24 == 851991 && pointOrder is { HasSecondPoint: true };
        if (Field24 != 851993 && !pointMove && !patrol && !patrolEntry) return;
        var movement = u.EnsureMovementAbility();
        if (movement == null || !ReferenceEquals(u.Abilities.Move, movement)) return;
        // Explicit ability attachment can synchronously invoke host listeners that
        // replace this command or remove the new ability.
        if (Field24 == 851993 && ReferenceEquals(u.Current, this))
            u.Abilities.Move?.BeginHold(this);
        else if (pointMove && Field24 is (851986 or 851971) && ReferenceEquals(u.Current, this))
            u.Abilities.Move?.BeginMove(pointOrder);
        else if (patrolEntry && Field24 == 851990 && ReferenceEquals(u.Current, this))
            u.Abilities.Move?.BeginInitialPatrol(pointOrder);
        else if (patrol && Field24 == 851991 && ReferenceEquals(u.Current, this))
            u.Abilities.Move?.BeginPatrol(pointOrder);
    }
    public virtual void OnEnd(UnitLegacy u, bool interrupted)
    {
        if(this is COrderTarget follow)CAbilityMove.FollowAbility(follow)?.EndFollow(follow, interrupted);
        if(this is COrderTarget target&&target.BoundAttack() is CAbilityAttack attackHost) attackHost.EndTargetOrder(target,interrupted);
        if(this is COrderTarget point&&PointRequestRegistry.AbilityOf(point) is CAbilityMove pointAbility
            &&pointAbility.Owner?.World!=null)
            ET.EventSystem.Instance.Publish(pointAbility.Owner.World.SceneRef.Entity,
                new ET.OpenWC3.Pathing.War3PointAttackEnded
                {
                    Ability = pointAbility, Point = point, Interrupted = interrupted,
                });
        COrder pointCommand = this.AsPointOrder() ?? this;
        u.Abilities.Move?.EndHold(this, interrupted);
        u.Abilities.Move?.EndMove(pointCommand, interrupted);
        u.Abilities.Move?.EndPatrol(pointCommand, interrupted);
    }
    public virtual COrder Execute(UnitLegacy u, float dt)
    {
        if (Field24 == 0xd0013) return ExecuteGuardContinuation(u);
        if (this is COrderTarget {IsFollowCommand:true} follow && GetType()==typeof(COrderTarget))
            return CAbilityMove.FollowAbility(follow)?.ExecuteFollow(follow,dt);
        if (this is COrderTarget pointAttack && pointAttack.IsPointAttackCommand() && GetType()==typeof(COrderTarget))
            return (PointRequestRegistry.AbilityOf(pointAttack) as CAbilityMove)?.ExecutePointAttack(pointAttack,dt);
        if (this is COrderTarget attack && attack.IsAttackCommand() && GetType()==typeof(COrderTarget))
            return u.Attack?.ExecuteTargetOrder(attack,dt);
        COrderPoint pointOrder = this.AsPointOrder();
        if (Field24 == 851993) return u.Abilities.Move?.ExecuteHold(this, dt);
        if (Field24 is (851986 or 851971) && GetType() == typeof(COrderTarget))
            return u.Abilities.Move?.ExecuteMove(pointOrder, dt);
        if (Field24 == 851990 && GetType() == typeof(COrderTarget))
            return u.Abilities.Move?.ExecuteInitialPatrol(pointOrder);
        if (Field24 == 851991 && pointOrder is { HasSecondPoint: true })
            return u.Abilities.Move?.ExecutePatrol(pointOrder, dt);
        return null;
    }
    static COrder ExecuteGuardContinuation(UnitLegacy unit)
    {
        // 47b8c0 resumes intrinsic sleep through the unit's Asla-family slot.
        unit.GetAbility<CAbilitySleepAlways>()?.TryStartSleeping();
        return null;
    }
    // Optional non-combat work animation selected while the order is stationary.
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
