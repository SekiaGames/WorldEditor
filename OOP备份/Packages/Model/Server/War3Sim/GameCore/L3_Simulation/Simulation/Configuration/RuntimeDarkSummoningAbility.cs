﻿using System;
using System.Collections.Generic;
using System.Linq;
namespace ET.OpenWC3.Game;

/// <summary>
/// 黑暗召唤（AUds）：把指定点周围最多 DataA(12) 个单位拉到施法者身边。
/// Area=700(选取半径), Rng=99999(全图选点), Cool=30, Cost=100。
///
/// 原版视觉是"单位先变成光球飞向召唤者，光球抵达后单位在召唤者附近出现"，
/// 不是回城卷轴那种原地消失+原地出现。因此这里：
///   * 光球飞行复用投射物 AbilityMissileEffect + 物编 MissileArt
///     (原版 Abilities\Spells\Undead\DarkSummoning\DarkSummonMissile.mdx)；
///   * 落点与瞬移复用群体传送 RuntimeMassTeleportAbility 的既有实现，不另造一份。
/// </summary>


public sealed class RuntimeDarkSummoningAbility : Ability
{
    readonly List<EntityRef<War3DarkSummoningTransit>> _transfers=[];
    public int MaxUnits { get; private set; } = 12;
    public override AbilityTargetMode TargetMode=>AbilityTargetMode.Point;

    // 原版 MissileArt 未填时回落到标准黑暗召唤光球。
    public string MissileArtPath=>string.IsNullOrWhiteSpace(MissileArt)
        ?@"Abilities\Spells\Undead\DarkSummoning\DarkSummonMissile.mdx":MissileArt;

    public void RefreshDarkSummoningData()
    {
        int level=Math.Max(1,Level);
        // 3ea688 converts to int and clamps unsigned to the 20-slot carrier.
        int requested=(int)RuntimeAbilityNumbers.ReadFloat(ObjectData,"DataA",level,0);
        MaxUnits=(int)Math.Min(20u,unchecked((uint)requested));
    }

    public override void OnLevelUp()=>RefreshDarkSummoningData();
    public override void OnLevelDown()=>RefreshDarkSummoningData();

    public override void OnEffect(UnitLegacy target,Vec2 point)
    {
        World world=Owner?.World;
        if(world==null)return;
        CancelTransfers();
        RefreshDarkSummoningData();
        if(MaxUnits==0)return;
        float radius=Math.Max(0,ConfiguredAreaOfEffect);

        UnitLegacy[] pulled=RuntimeSpatialUnitQuery.Around(world,point,radius)
            .Where(unit=>unit.Alive&&!unit.Removed
                &&!ReferenceEquals(unit,Owner)&&!unit.IsBuilding
                &&Vec2.Dist(unit.Pos,point)<=radius
                &&IsPullable(unit))
            .OrderBy(unit=>Vec2.Dist(unit.Pos,point))
            .ThenBy(unit=>unit.SimulationId)
            .Take(MaxUnits).ToArray();
        if(pulled.Length==0)return;
        float speed=MissileSpeed>0?MissileSpeed:900f;
        Vec2 destination=Owner.Pos;
        foreach(UnitLegacy unit in pulled)
        {
            var transfer=War3DarkSummoningTransitOps.Create(world,unit,Owner,MissileArtPath,
                speed,MissileArc,destination,(impactWorld,completed)=>
                {
                    _transfers.RemoveAll(existing=>existing.Entity?.Id==completed.Id);
                    LandNearCaster(impactWorld,completed.Passenger,destination);
                });
            _transfers.Add(transfer);
        }
    }

    bool IsPullable(UnitLegacy unit)
    {
        // 物编给了目标规则就严格按规则; 否则默认是"召唤者自己的部队"。
        if(HasConfiguredTargets)
            return unit.CanBeTargetedBy(Owner,ConfiguredTargets,useHeroSpellRules:true);
        return unit.PlayerId==Owner.PlayerId;
    }

    void LandNearCaster(World world,UnitLegacy unit,Vec2 destination)
    {
        if(world==null||unit==null||unit.Removed||unit.Alive!=true)return;
        if(Owner==null||Owner.Removed||Owner.Alive!=true)return;
        unit.CancelOrders();
        Vec2 landing=RuntimeMassTeleportAbility.FindClearLanding(world,unit,destination);
        RuntimeMassTeleportAbility.Teleport(unit,landing);
    }
    void CancelTransfers()
    {
        foreach(var transfer in _transfers.ToArray())
            War3DarkSummoningTransitOps.Cancel(Owner?.World,transfer.Entity);
        _transfers.Clear();
    }
    public override void OnDeath(){CancelTransfers();base.OnDeath();}
    public override void OnRemove()
    {if(IsCasting)CancelCast();CancelTransfers();base.OnRemove();}
}
