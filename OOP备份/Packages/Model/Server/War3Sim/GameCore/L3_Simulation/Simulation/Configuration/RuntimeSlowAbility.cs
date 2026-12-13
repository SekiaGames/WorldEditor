using ET.OpenWC3.Pathing;
﻿using System;
using System.Collections.Generic;
using System.Linq;
namespace ET.OpenWC3.Game;

/// <summary>Slow（Aslo）：单位目标法术，DataA/DataB 分别降低移动/攻击速度。</summary>


public sealed class RuntimeSlowAbility(War3ObjectData objects) : Ability
{
    public override string Name=>ObjectData?.GetString("Name",Rawcode)??Rawcode;
    public override AbilityTargetMode TargetMode=>AbilityTargetMode.Unit;
    public override bool SupportsAutoCast=>true;
    public override IReadOnlyList<string> RuntimePreloadArts=>SlowAbilitySystem.PreloadArts(this,objects);
    public float MoveSpeedReduction=>SlowAbilitySystem.MoveSpeedReduction(this);
    public float AttackSpeedReduction=>SlowAbilitySystem.AttackSpeedReduction(this);
    public bool AlwaysAutoCast=>SlowAbilitySystem.AlwaysAutoCast(this);
    public float NormalDuration=>SlowAbilitySystem.NormalDuration(this);
    public float HeroDuration=>SlowAbilitySystem.HeroDuration(this);
    public string SlowBuffRawcode=>SlowAbilitySystem.BuffRawcode(this);
    public TargetFlags AllowedTargets=>SlowAbilitySystem.AllowedTargets(this);

    public override bool CheckCanTarget(UnitLegacy target,Vec2 point)=>
        target?.Alive==true&&NativeSpellTargetRules.Matches(this,target)&&target.CanBeTargetedBy(Owner,AllowedTargets,useHeroSpellRules:true);
    public override bool CheckBeforeQueue(UnitLegacy target,Vec2 point)=>CheckTarget(target,point);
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
            // 4fba60: a player-mode cast requires a movable recipient; AI
            // bypasses that gate, but does not automatically slow neutral slots.
            if(!CheckTarget(candidate,candidate.Pos)||Owner.DistanceTo(candidate)>range
                ||!ai&&(!candidate.CanMove||candidate.Snared||candidate.Stunned)
                ||ai&&candidate.PlayerId>=12
                ||Owner.World.AreAllied(Owner,candidate)&&!Owner.World.SharedSpellsQuery(Owner,candidate)
                ||IsSlowed(candidate))continue;
            // DataC is a bool: when set, no attack target/HELP_RESPONSE is needed.
            if(!AlwaysAutoCast&&(candidate.Disarmed||!candidate.WeaponList.Any(w=>w.Enabled)
                ||candidate.CurrentTarget() is not { Alive:true,Removed:false } protectedUnit
                ||!Owner.World.HelpResponseQuery(Owner,protectedUnit)))continue;
            Vec2 candidatePoint=Owner.World.MovementBatch.PredictedObjectPoint(candidate);
            float distance=ET.StandalonePathing.Combat.NativeAutoCastPosition.SquaredDistance(
                new(center.X,center.Y),new(candidatePoint.X,candidatePoint.Y));
            // Slow +45c=0: 409ff0 returns one; equal distances retain the
            // already selected candidate in the original enumeration order.
            if(target!=null&&distance>=bestDistance)continue;
            target=candidate;bestDistance=distance;
        }
        point=target?.Pos??default;
        return target!=null&&CheckCanUse(target,point);
    }

    public override void OnEffect(UnitLegacy target,Vec2 point)
    {
        if(!CheckTarget(target,point))return;
        float duration=target.IsHero?HeroDuration:NormalDuration;
        War3UnitBridge.ApplyStatBuff(target,SlowBuffRawcode,-target.MoveSpeedBase*MoveSpeedReduction,
            -AttackSpeedReduction,1f,1f,1f,duration,true);
        var display=new AbilityDisplayBuff(false);
        BuffTypeData data=objects?.GetBuff(SlowBuffRawcode);
        if(data!=null)display.BindBuffObjectData(SlowBuffRawcode,data,
            Math.Max(1,Level),Owner,this);
        else display.BindObjectData(SlowBuffRawcode,ObjectData,
            Math.Max(1,Level));
        display.Duration=duration;
        display.Permanent=duration<=0;
        target.AddAbility(display);
    }

    bool IsSlowed(UnitLegacy candidate)
    {
        if(War3UnitBridge.FindStatBuffEntry(candidate,SlowBuffRawcode)!=null)return true;
        return !string.IsNullOrEmpty(SlowBuffRawcode)&&candidate.Abilities
            .OfType<Buff>().Any(buff=>buff.Rawcode==SlowBuffRawcode);
    }
}
