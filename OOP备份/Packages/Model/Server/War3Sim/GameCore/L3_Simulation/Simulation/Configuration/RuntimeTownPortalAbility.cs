﻿using System;
using System.Linq;
namespace ET.OpenWC3.Game;

/// <summary>回城卷轴（AItp）：引导后把英雄及附近友军传送到己方建筑附近。</summary>

public sealed class RuntimeTownPortalAbility(
    Func<UnitLegacy,Vec2,Vec2?> landingResolver,Action<bool> completed) : Ability
{
    UnitLegacy _destination;
    float _remaining;
    bool _casterInvulnerable;
    public override AbilityTargetMode TargetMode=>AbilityTargetMode.Unit;
    public override float ExpectedChannelDuration=>CastingDelay;
    public int NumberOfUnitsTeleported { get; private set; }
    public float CastingDelay { get; private set; }
    public bool UseTeleportClustering { get; private set; }

    public void RefreshTownPortalData()
    {
        int level=Math.Max(1,Level);
        NumberOfUnitsTeleported=Math.Max(0,RuntimeAbilityNumbers.ReadInt(
            ObjectData,"DataA",level,0));
        CastingDelay=Math.Max(0,RuntimeAbilityNumbers.ReadFloat(
            ObjectData,"Cast",level,0));
        UseTeleportClustering=RuntimeAbilityNumbers.ReadInt(
            ObjectData,"DataB",level,0)!=0;
    }

    public override void OnLevelUp()=>RefreshTownPortalData();
    public override void OnLevelDown()=>RefreshTownPortalData();
    public override bool CheckCanTarget(UnitLegacy target,Vec2 point)
        =>target?.Alive==true&&!target.Removed&&target.IsBuilding
            &&target.PlayerId==Owner.PlayerId
            &&target.Abilities.Get<ConstructionProgress>()==null;

    public override void OnEffect(UnitLegacy target,Vec2 point)
    {
        if(!CheckTarget(target,point))return;
        _destination=target;
        _remaining=CastingDelay;
        Owner.AddState(StateModType.Invulnerable);
        _casterInvulnerable=true;
        Owner.Flags|=UnitFlags.Channeling;
        if(_remaining<=0)CompleteTeleport();
    }

    public override void OnTick(float dt)
    {
        base.OnTick(dt);
        if(!IsChanneling)return;
        if(!CheckTarget(_destination,_destination?.Pos??default))
        {
            FinishChannel(true);
            return;
        }
        _remaining-=Math.Max(0,dt);
        if(_remaining<=0)CompleteTeleport();
    }

    void CompleteTeleport()
    {
        World world=Owner?.World;
        if(world==null||_destination?.Alive!=true)
        {
            FinishChannel(true);
            return;
        }
        Vec2 source=Owner.Pos;
        // Native 3eb250 reserves one DataA slot for the caster before capping passengers.
        // Zero/nonpositive values produce an unsigned unbounded passenger limit.
        int count=NumberOfUnitsTeleported<=0?int.MaxValue:NumberOfUnitsTeleported-1;
        UnitLegacy[] passengers=RuntimeSpatialUnitQuery.Around(world,source,ConfiguredAreaOfEffect).Where(unit=>unit!=Owner&&unit.Alive&&!unit.Removed
                &&unit.PlayerId==Owner.PlayerId&&!unit.IsBuilding
                &&Vec2.Dist(unit.Pos,source)<=ConfiguredAreaOfEffect)
            .OrderBy(unit=>unit.SimulationId).Take(count).ToArray();
        Vec2 destination=_destination.Pos;
        // ★ D-09: 原版把范围内友军传送到目标点附近的**小范围群聚落点**
        //   (War3GameplayConfig.TownPortalCluster, 原版实测 ~4 步内), 而不是
        //   全部精确叠在同一个点。旧实现每个单位都传同一个 destination, 整队
        //   叠在一个像素上, 且 TownPortalCluster 这个常量全引擎无消费方。
        //   现在按 cluster 半径散布(确定性黄金角排布, 可复现不抖动)。
        float cluster=Math.Max(0,
            Owner.World?.GameplayConfigOrNull?.TownPortalCluster??0f);
        bool successful=TeleportNear(Owner,destination,0,cluster,cancelOrders:false);
        for(int index=0;index<passengers.Length;index++)
            successful=TeleportNear(passengers[index],destination,index+1,cluster,
                cancelOrders:true)&&successful;
        // 3eb250 accumulates failed 3ed730/41bd50 submissions before setting
        // its success bit. Failed units keep their position; completed moves
        // remain committed, but any failure prevents scroll consumption.
        FinishChannel(!successful);
    }

    /// <summary>
    /// 把单位落到 destination 附近的群聚落点。slot=0 落在正中(施法者/建筑本体)，
    /// 其余按黄金角在 cluster 半径内散开。cluster<=0 时退化为全部落在同一点。
    /// </summary>
    bool TeleportNear(UnitLegacy unit,Vec2 destination,int slot,float cluster,
        bool cancelOrders)
    {
        Vec2 landing=destination;
        if(slot>0&&cluster>0)
        {
            // 黄金角散布: 相邻 slot 夹角恒定, 分布均匀且可复现。
            float angle=slot*2.3999632f;
            float radius=cluster*MathF.Sqrt((slot+.5f)/8f);
            landing+=new Vec2(MathF.Cos(angle),MathF.Sin(angle))
                *Math.Min(radius,cluster);
            // 落点必须可通行, 否则回退到 destination(原版允许贴边落点)。
            if(Owner.World?.Terrain?.IsPathable(landing.X,landing.Y,
                    unit.MovementType,unit.CollisionSize)!=true)
                landing=destination;
        }
        // 优先用调用方注入的落点解析器(寻空地), 它拿到的是 cluster 散布后的点。
        Vec2? resolved=landingResolver!=null?landingResolver(unit,landing):landing;
        // 3dc4d0 retries a distinct fallback reference before reporting failure.
        if(!resolved.HasValue&&landingResolver!=null&&!landing.Equals(destination))
            resolved=landingResolver(unit,destination);
        if(!resolved.HasValue)return false;
        if(cancelOrders)unit.CancelOrders();
        unit.Pos=resolved.Value;
        unit.TeleportVersion++;
        return true;
    }

    protected override void OnCastFinished(bool interrupted,bool successful)
    {
        if(_casterInvulnerable)Owner?.RemoveState(StateModType.Invulnerable);
        _casterInvulnerable=false;
        _destination=null;
        _remaining=0;
        completed?.Invoke(successful&&!interrupted);
        Owner?.RemoveAbility(this);
    }
}
