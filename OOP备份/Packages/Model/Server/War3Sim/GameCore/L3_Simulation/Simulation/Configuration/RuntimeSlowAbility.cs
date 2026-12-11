﻿using System;
using System.Collections.Generic;
using System.Linq;
namespace ET.OpenWC3.Game;

/// <summary>Slow（Aslo）：单位目标法术，DataA/DataB 分别降低移动/攻击速度。</summary>


public sealed class RuntimeSlowAbility(War3ObjectData objects) : Ability
{
    TargetFlags _allowedTargets;
    IReadOnlyList<string> _runtimePreloadArts=Array.Empty<string>();

    public override string Name=>ObjectData?.GetString("Name",Rawcode)??Rawcode;
    public override AbilityTargetMode TargetMode=>AbilityTargetMode.Unit;
    public override bool SupportsAutoCast=>true;
    public override IReadOnlyList<string> RuntimePreloadArts=>_runtimePreloadArts;
    public float MoveSpeedReduction { get; private set; }
    public float AttackSpeedReduction { get; private set; }
    public bool AlwaysAutoCast { get; private set; }
    public float NormalDuration { get; private set; }
    public float HeroDuration { get; private set; }
    public string SlowBuffRawcode { get; private set; }="";
    public TargetFlags AllowedTargets=>_allowedTargets;

    public void RefreshSlowData()
    {
        int level=Math.Max(1,Level);
        MoveSpeedReduction=Math.Max(0,
            RuntimeAbilityNumbers.ReadFloat(ObjectData,"DataA",level,0));
        AttackSpeedReduction=Math.Max(0,
            RuntimeAbilityNumbers.ReadFloat(ObjectData,"DataB",level,0));
        AlwaysAutoCast=RuntimeAbilityNumbers.ReadFloat(ObjectData,"DataC",level,0)!=0;
        NormalDuration=Math.Max(0,
            RuntimeAbilityNumbers.ReadFloat(ObjectData,"Dur",level,0));
        HeroDuration=Math.Max(0,
            RuntimeAbilityNumbers.ReadFloat(ObjectData,"HeroDur",level,
                NormalDuration));
        _allowedTargets=RuntimeConfigCache.ReadTargets(
            RuntimeAbilityNumbers.ReadTargetRules(ObjectData,level));
        if(_allowedTargets==TargetFlags.None)
            _allowedTargets=TargetFlags.Ground|TargetFlags.Air
                |TargetFlags.Enemy|TargetFlags.Alive|TargetFlags.Vulnerable;
        SlowBuffRawcode=RuntimeAbilityNumbers.ReadString(
            ObjectData,"BuffID",level);
        if(SlowBuffRawcode.Length>4)SlowBuffRawcode=SlowBuffRawcode[..4];
        string art=objects?.GetBuff(SlowBuffRawcode)?.GetString("TargetArt","");
        _runtimePreloadArts=string.IsNullOrWhiteSpace(art)
            ?Array.Empty<string>():new[]{art.SplitConfig(',', StringSplitOptions.TrimEntries)[0]};
    }

    public override void OnLevelUp()=>RefreshSlowData();
    public override void OnLevelDown()=>RefreshSlowData();
    public override bool CheckCanTarget(UnitLegacy target,Vec2 point)=>
        target?.Alive==true&&NativeSpellTargetRules.Matches(this,target)&&target.CanBeTargetedBy(Owner,_allowedTargets,useHeroSpellRules:true);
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
