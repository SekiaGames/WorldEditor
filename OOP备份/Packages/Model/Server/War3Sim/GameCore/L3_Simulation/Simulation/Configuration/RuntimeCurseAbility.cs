﻿using System;
using System.Linq;
namespace ET.OpenWC3.Game;

/// <summary>CAbilityCurse（Acrs）：目标单位在持续时间内按 DataA 概率丢失普攻。</summary>


public sealed class RuntimeCurseAbility(War3ObjectData objects) : Ability
{
    TargetFlags _allowedTargets;
    public override AbilityTargetMode TargetMode=>AbilityTargetMode.Unit;
    public override bool SupportsAutoCast=>true;
    public float MissChance { get; private set; }
    public float NormalDuration { get; private set; }
    public float HeroDuration { get; private set; }
    public string CurseBuffRawcode { get; private set; }="";

    public void RefreshCurseData()
    {
        int level=Math.Max(1,Level);
        MissChance=Math.Clamp(RuntimeAbilityNumbers.ReadFloat(
            ObjectData,"DataA",level,0),0,1);
        NormalDuration=Math.Max(0,RuntimeAbilityNumbers.ReadFloat(
            ObjectData,"Dur",level,0));
        HeroDuration=Math.Max(0,RuntimeAbilityNumbers.ReadFloat(
            ObjectData,"HeroDur",level,NormalDuration));
        CurseBuffRawcode=RuntimeAbilityNumbers.ReadString(
            ObjectData,"BuffID",level);
        if(CurseBuffRawcode.Length>4)CurseBuffRawcode=CurseBuffRawcode[..4];
        _allowedTargets=RuntimeConfigCache.ReadTargets(
            RuntimeAbilityNumbers.ReadTargetRules(ObjectData,level));
        if((_allowedTargets&TargetRules.Relations)==0)
            _allowedTargets|=TargetFlags.Enemy;
        if((_allowedTargets&TargetRules.Shapes)==0)
            _allowedTargets|=TargetFlags.Ground|TargetFlags.Air;
        _allowedTargets|=TargetFlags.Alive|TargetFlags.Vulnerable;
    }

    public override void OnLevelUp()=>RefreshCurseData();
    public override void OnLevelDown()=>RefreshCurseData();
    public override bool CheckCanTarget(UnitLegacy target,Vec2 point)
        =>target?.Alive==true&&target.CanBeTargetedBy(Owner,_allowedTargets,useHeroSpellRules:true);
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

    public override void OnEffect(UnitLegacy target,Vec2 point)
    {
        if(target?.Alive!=true)return;
        float duration=target.IsHero?HeroDuration:NormalDuration;
        War3UnitBridge.ApplyStatBuff(target,CurseBuffRawcode,0f,0f,1f,1f,1f,
            duration,true,MissChance);
        var display=new AbilityDisplayBuff(false);
        BuffTypeData data=objects?.GetBuff(CurseBuffRawcode);
        if(data!=null)display.BindBuffObjectData(
            CurseBuffRawcode,data,Math.Max(1,Level),Owner,this);
        else display.BindObjectData(
            CurseBuffRawcode,ObjectData,Math.Max(1,Level));
        display.Duration=duration;
        display.Permanent=duration<=0;
        target.AddAbility(display);
    }

    bool IsCursed(UnitLegacy candidate)
    {
        if(War3UnitBridge.FindStatBuffEntry(candidate,CurseBuffRawcode)!=null)return true;
        return !string.IsNullOrEmpty(CurseBuffRawcode)
            &&candidate.Abilities.OfType<Buff>().Any(buff=>buff.Rawcode==CurseBuffRawcode);
    }
}
