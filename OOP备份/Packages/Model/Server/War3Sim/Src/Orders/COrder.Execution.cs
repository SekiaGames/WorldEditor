using System;
using System.Collections.Generic;
using ET.OpenWC3.Pathing;

namespace ET.OpenWC3;

// COrder 的模拟执行适配。Game.dll COrder 数据与能力执行仍需逐条拆分；
// 这些生命周期入口不是原版 COrder 虚表槽。Execute 返回:
//   null  = 订单完成, 取队列下一个(对标 Game.dll 订单完成取链上下一个)
//   非 null = 自决切换为该订单(如攻击完续攻), 下次 Execute 起生效


public partial class COrder
{

    internal void ClearTargetChanged()=>_ownerQueueUnit=null;
    UnitLegacy _ownerQueueUnit;
    internal void BindOwnerQueue(UnitLegacy unit)=>_ownerQueueUnit=unit;
    internal void NotifyTargetChanged()
    {
        if(_ownerQueueUnit!=null&&_ownerQueueUnit.HasOrders)_ownerQueueUnit.Orders.OnOrderTargetChanged();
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
        if(this is COrderTarget {IsPointAttackCommand:true} pointAttack && GetType()==typeof(COrderTarget))
        {
            var dispatchOwner=u.Current;var ability=u.EnsureMovementAbility();
            if(ability!=null&&ReferenceEquals(u.Current,dispatchOwner)&&ReferenceEquals(u.Abilities.Move,ability))
                ability.BeginPointAttack(pointAttack);
            return;
        }
        if (this is COrderTarget { IsAttackCommand:true } attack && GetType()==typeof(COrderTarget))
        {
            u.Attack?.BeginTargetOrder(attack);
            return;
        }
        bool pointMove = Field24 is (851986 or 851971) && GetType() == typeof(COrderTarget);
        bool patrolEntry = Field24 == 851990 && GetType() == typeof(COrderTarget);
        bool patrol = Field24 == 851991 && GetType() == typeof(COrderPoint2);
        if (Field24 != 851993 && !pointMove && !patrol && !patrolEntry) return;
        var movement = u.EnsureMovementAbility();
        if (movement == null || !ReferenceEquals(u.Abilities.Move, movement)) return;
        // Explicit ability attachment can synchronously invoke host listeners that
        // replace this command or remove the new ability.
        if (Field24 == 851993 && ReferenceEquals(u.Current, this))
            u.Abilities.Move?.BeginHold(this);
        else if (pointMove && Field24 is (851986 or 851971) && ReferenceEquals(u.Current, this))
            u.Abilities.Move?.BeginMove((COrderPoint)this);
        else if (patrolEntry && Field24 == 851990 && ReferenceEquals(u.Current, this))
            u.Abilities.Move?.BeginInitialPatrol((COrderPoint)this);
        else if (patrol && Field24 == 851991 && ReferenceEquals(u.Current, this))
            u.Abilities.Move?.BeginPatrol((COrderPoint2)this);
    }
    // 行为结束/被替换通知（对标 CBehavior.end(interrupted)）。攻击前摇等临时状态必须在这里清理。
    public virtual void OnEnd(UnitLegacy u, bool interrupted)
    {
        if(this is COrderTarget follow)CAbilityMove.FollowAbility(follow)?.EndFollow(follow, interrupted);
        if(this is COrderTarget target&&target.BoundAttack is CAbilityAttack attackHost) attackHost.EndTargetOrder(target,interrupted);
        if(this is COrderTarget point&&PointRequestRegistry.AbilityOf(point) is CAbilityMove pointAbility
            &&pointAbility.Owner?.World!=null)
            ET.EventSystem.Instance.Publish(pointAbility.Owner.World.SceneRef.Entity,
                new ET.OpenWC3.Pathing.War3PointAttackEnded
                {
                    Ability = pointAbility, Point = point, Interrupted = interrupted,
                });
        u.Abilities.Move?.EndHold(this, interrupted);
        u.Abilities.Move?.EndMove(this, interrupted);
        u.Abilities.Move?.EndPatrol(this, interrupted);
    }
    public virtual COrder Execute(UnitLegacy u, float dt) => Field24==0xd0013
        ? ExecuteGuardContinuation(u)
        : this is COrderTarget {IsFollowCommand:true} follow
        &&GetType()==typeof(COrderTarget)?CAbilityMove.FollowAbility(follow)?.ExecuteFollow(follow,dt)
        : this is COrderTarget {IsPointAttackCommand:true} pointAttack
        &&GetType()==typeof(COrderTarget)?(PointRequestRegistry.AbilityOf(pointAttack) as CAbilityMove)?.ExecutePointAttack(pointAttack,dt)
        : this is COrderTarget {IsAttackCommand:true} attack
        && GetType()==typeof(COrderTarget) ? u.Attack?.ExecuteTargetOrder(attack,dt)
        : Field24 == 851993
        ? u.Abilities.Move?.ExecuteHold(this, dt)
        : Field24 is (851986 or 851971) && GetType() == typeof(COrderTarget)
            ? u.Abilities.Move?.ExecuteMove((COrderPoint)this, dt)
            : Field24 == 851990 && GetType() == typeof(COrderTarget)
                ? u.Abilities.Move?.ExecuteInitialPatrol((COrderPoint)this)
            : Field24 == 851991 && GetType() == typeof(COrderPoint2)
                ? u.Abilities.Move?.ExecutePatrol((COrderPoint2)this, dt) : null;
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
    // 是否可被打断 (对标 Game.dll 订单相位): 前摇/移动可打断, 后摇不可
    public virtual bool Interruptable => true;
    public override string ToString() => Field24 switch
    { 851980 when this is COrderPoint rally => $"设置集结点->{rally.Point}",
      851972 => "停止", 851993 => "保持原位",
      851983 when this is COrderTarget {IsPointAttackCommand:true} march => $"A移动->{march.Point}",
      851983 when this is COrderTarget {Target:not null} attack => $"攻击 {attack.Target.Name}",
      851971 when this is COrderTarget {IsAttackCommand:true} attack => $"智能攻击 {attack.Target.Name}",
      851971 when this is COrderTarget {IsFollowCommand:true} follow => $"智能目标 {follow.Target?.SimulationId}/{follow.Target?.Name}",
      851986 when this is COrderPoint point => $"移动→{point.Point}",
      851971 when this is COrderPoint point => $"智能移动→{point.Point}",
      851990 when this is COrderPoint point => $"巡逻→{point.Point}",
      851991 when this is COrderPoint2 patrol => $"巡逻 {patrol.PointB} ↔ {patrol.PointA}", _ => base.ToString() };
}
