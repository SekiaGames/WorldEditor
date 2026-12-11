﻿using System;
using System.Linq;
namespace ET.OpenWC3.Game;

/// <summary>CAbilityInferno（ANin）：延迟落点伤害、范围眩晕及 UnitID 落地单位。</summary>


public sealed class RuntimeInfernoAbility(War3ObjectData objects) : Ability
{
    TargetFlags _allowedTargets;
    public override AbilityTargetMode TargetMode=>AbilityTargetMode.Point;
    public float ImpactDamage { get; private set; }
    public float SummonedUnitDuration { get; private set; }
    public float ImpactDelay { get; private set; }
    public float NormalStunDuration { get; private set; }
    public float HeroStunDuration { get; private set; }
    public string SummonedUnitRawcode { get; private set; }="";
    public string StunBuffRawcode { get; private set; }="";
    public string SummonBuffRawcode { get; private set; }="";
    public War3ObjectData Objects=>objects;
    public TargetFlags AllowedTargets=>_allowedTargets;
    public UnitLegacy LastCreatedUnit { get; internal set; }

    public void RefreshInfernoData()
    {
        int level=Math.Max(1,Level);
        ImpactDamage=Math.Max(0,RuntimeAbilityNumbers.ReadFloat(
            ObjectData,"DataA",level,0));
        SummonedUnitDuration=Math.Max(0,RuntimeAbilityNumbers.ReadFloat(
            ObjectData,"DataB",level,0));
        ImpactDelay=Math.Max(0,RuntimeAbilityNumbers.ReadFloat(
            ObjectData,"DataC",level,0));
        NormalStunDuration=Math.Max(0,RuntimeAbilityNumbers.ReadFloat(
            ObjectData,"Dur",level,0));
        HeroStunDuration=Math.Max(0,RuntimeAbilityNumbers.ReadFloat(
            ObjectData,"HeroDur",level,NormalStunDuration));
        SummonedUnitRawcode=RuntimeAbilityNumbers.ReadString(
            ObjectData,"UnitID",level);
        if(SummonedUnitRawcode.Length>4)SummonedUnitRawcode=SummonedUnitRawcode[..4];
        // 62f1e0 queries CBuffPause (511f10 = BPSE). BNin describes
        // the infernal's own progress/lifetime buff, not the victim's stun.
        StunBuffRawcode="BPSE";
        SummonBuffRawcode=RuntimeAbilityNumbers.ReadString(ObjectData,"BuffID",level)
            .SplitConfig(',',StringSplitOptions.TrimEntries).FirstOrDefault()??"";
        _allowedTargets=RuntimeConfigCache.ReadTargets(
            RuntimeAbilityNumbers.ReadTargetRules(ObjectData,level));
        if(_allowedTargets==TargetFlags.None)
            _allowedTargets=TargetFlags.Ground|TargetFlags.Enemy
                |TargetFlags.Alive|TargetFlags.Vulnerable;
    }

    public override void OnLevelUp()=>RefreshInfernoData();
    public override void OnLevelDown()=>RefreshInfernoData();
    public override bool CheckCanTarget(UnitLegacy target,Vec2 point)=>target==null;
    public override void OnEffect(UnitLegacy target,Vec2 point)
        =>QueueImpact(Owner,point);

    internal void QueueImpact(UnitLegacy source,Vec2 point)
    {
        if(source?.World==null)return;
        LastCreatedUnit=null;
        if(objects?.Get(SummonedUnitRawcode)==null)return;
        War3InfernoImpact effect=War3InfernoImpactOps.Begin(source.World,this,point);
        RuntimeAbilityFactory.SpawnSummoned(objects,source,SummonedUnitRawcode,
            point,SummonedUnitDuration,SummonBuffRawcode,null,unit=>
            {
                LastCreatedUnit=unit;
                War3InfernoImpactOps.Prepare(effect,unit);
            },true,false,null,null,null);
    }
}
