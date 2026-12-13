using ET.OpenWC3.Pathing;
﻿using System;
using System.Linq;
namespace ET.OpenWC3.Game;

/// <summary>CAbilityCurse（Acrs）：目标单位在持续时间内按 DataA 概率丢失普攻。</summary>


public sealed class RuntimeCurseAbility(War3ObjectData objects) : Ability
{
    public override AbilityTargetMode TargetMode=>AbilityTargetMode.Unit;
    public override bool SupportsAutoCast=>true;
    public float MissChance=>CurseAbilitySystem.MissChance(this);
    public float NormalDuration=>CurseAbilitySystem.NormalDuration(this);
    public float HeroDuration=>CurseAbilitySystem.HeroDuration(this);
    public string CurseBuffRawcode=>CurseAbilitySystem.BuffRawcode(this);

    public override bool CheckCanTarget(UnitLegacy target,Vec2 point)
        =>CurseAbilitySystem.CheckCanTarget(this,target,point);
    public override bool TryAcquireAutoCastTarget(out UnitLegacy target,out Vec2 point)
    {
        target=null;point=default;
        if(Owner?.World==null||IsDisabled||CdRemaining>0||Owner.Mana<ManaCost)return false;
        bool ai=Owner.World.ComputerSpellAi(Owner.PlayerId);
        float range=ET.StandalonePathing.Combat.NativeAutoCastScanRadius.Read(Owner.DefaultAcquisitionRange,
            CastRange,ai,Owner.CanMove&&!Owner.Snared&&!Owner.Stunned);
        Vec2 center=Owner.World.MovementBatch.PredictedObjectPoint(Owner);
        float bestDistance=float.PositiveInfinity;
        foreach(UnitLegacy candidate in RuntimeSpatialUnitQuery.InCastRange(Owner,range))
        {
            // 5cc0a0 uses an attack target protected by the caster's directional
            // HELP_RESPONSE relation. It does not check weapon-enabled counters.
            if(!candidate.CanAttack||!CheckTarget(candidate,candidate.Pos)||Owner.DistanceTo(candidate)>range
                ||candidate.CurrentTarget() is not { Removed:false } protectedUnit
                ||!Owner.World.HelpResponseQuery(Owner,protectedUnit)
                ||Owner.World.AreAllied(Owner,candidate)&&!Owner.World.SharedSpellsQuery(Owner,candidate)
                ||IsCursed(candidate))continue;
            Vec2 candidatePoint=Owner.World.MovementBatch.PredictedObjectPoint(candidate);
            float distance=ET.StandalonePathing.Combat.NativeAutoCastPosition.SquaredDistance(
                new(center.X,center.Y),new(candidatePoint.X,candidatePoint.Y));
            // +45c=0 selects the nearest comparator; no hero preference.
            if(target!=null&&distance>=bestDistance)continue;
            target=candidate;bestDistance=distance;
        }
        point=target?.Pos??default;
        return target!=null&&CheckCanUse(target,point);
    }

    public override void OnEffect(UnitLegacy target,Vec2 point)=>
        CurseAbilitySystem.Apply(this,target,point,objects);

    bool IsCursed(UnitLegacy candidate)
    {
        if(War3UnitBridge.FindStatBuffEntry(candidate,CurseBuffRawcode)!=null)return true;
        return !string.IsNullOrEmpty(CurseBuffRawcode)
            &&candidate.Abilities.OfType<Buff>().Any(buff=>buff.Rawcode==CurseBuffRawcode);
    }
}
