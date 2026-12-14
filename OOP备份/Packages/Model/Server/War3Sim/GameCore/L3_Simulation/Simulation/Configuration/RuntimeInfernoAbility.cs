﻿using System;
using System.Linq;
namespace ET.OpenWC3.Game;

/// <summary>CAbilityInferno（ANin）：延迟落点伤害、范围眩晕及 UnitID 落地单位。</summary>


public sealed class RuntimeInfernoAbility(War3ObjectData objects) : Ability
{
    public override AbilityTargetMode TargetMode=>AbilityTargetMode.Point;
    public float ImpactDamage=>Math.Max(0,GetLevelFloat("DataA",0,0));
    public float SummonedUnitDuration=>Math.Max(0,GetLevelFloat("DataB",0,0));
    public float ImpactDelay=>Math.Max(0,GetLevelFloat("DataC",0,0));
    public float NormalStunDuration=>Math.Max(0,GetLevelFloat("Dur",0,0));
    public float HeroStunDuration=>Math.Max(0,GetLevelFloat("HeroDur",0,NormalStunDuration));
    public string SummonedUnitRawcode
    {
        get
        {
            string rawcode=GetLevelString("UnitID",0);
            return rawcode.Length>4?rawcode[..4]:rawcode;
        }
    }
    // 62f1e0 queries CBuffPause (511f10 = BPSE). BNin describes
    // the infernal's own progress/lifetime buff, not the victim's stun.
    public string StunBuffRawcode=>"BPSE";
    public string SummonBuffRawcode=>GetLevelString("BuffID",0)
        .SplitConfig(',',StringSplitOptions.TrimEntries).FirstOrDefault()??"";
    public War3ObjectData Objects=>objects;
    public TargetFlags AllowedTargets
    {
        get
        {
            TargetFlags targets=GetLevelTargets();
            if(targets==TargetFlags.None)
                targets=TargetFlags.Ground|TargetFlags.Enemy
                    |TargetFlags.Alive|TargetFlags.Vulnerable;
            return targets;
        }
    }
    public UnitLegacy LastCreatedUnit { get; internal set; }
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
