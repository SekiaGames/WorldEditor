﻿using System;
using System.Collections.Generic;
using System.Linq;
namespace ET.OpenWC3.Game;

/// <summary>Howl of Terror（ANht）：范围内降低攻击伤害与护甲。</summary>


public sealed class RuntimeHowlOfTerrorAbility(War3ObjectData objects) : Ability
{
    TargetFlags _allowedTargets;

    public override string Name=>ObjectData?.GetString("Name",Rawcode)??Rawcode;
    public override AbilityTargetMode TargetMode=>AbilityTargetMode.None;
    public float DamageReductionFactor { get; private set; }
    public float ArmorReduction { get; private set; }
    public float NormalDuration { get; private set; }
    public float HeroDuration { get; private set; }
    public string HowlBuffRawcode { get; private set; }="";

    public void RefreshHowlData()
    {
        int level=Math.Max(1,Level);
        DamageReductionFactor=Math.Max(0,RuntimeAbilityNumbers.ReadFloat(
            ObjectData,"DataA",level,0));
        ArmorReduction=Math.Max(0,RuntimeAbilityNumbers.ReadFloat(
            ObjectData,"DataB",level,0));
        NormalDuration=Math.Max(0,RuntimeAbilityNumbers.ReadFloat(
            ObjectData,"Dur",level,0));
        HeroDuration=Math.Max(0,RuntimeAbilityNumbers.ReadFloat(
            ObjectData,"HeroDur",level,NormalDuration));
        HowlBuffRawcode=RuntimeAbilityNumbers.ReadString(
            ObjectData,"BuffID",level);
        if(HowlBuffRawcode.Length>4)HowlBuffRawcode=HowlBuffRawcode[..4];
        _allowedTargets=RuntimeConfigCache.ReadTargets(
            RuntimeAbilityNumbers.ReadTargetRules(ObjectData,level));
        if(_allowedTargets==TargetFlags.None)
            _allowedTargets=TargetFlags.Ground|TargetFlags.Air
                |TargetFlags.Enemy|TargetFlags.Alive|TargetFlags.Vulnerable;
        else if((_allowedTargets&TargetRules.Relations)==0)
            _allowedTargets|=TargetFlags.Enemy;
    }

    public override void OnLevelUp()=>RefreshHowlData();
    public override void OnLevelDown()=>RefreshHowlData();
    public override bool CheckCanTarget(UnitLegacy target,Vec2 point)=>target==null;

    public override void OnEffect(UnitLegacy target,Vec2 point)
    {
        World world=Owner?.World;
        if(world==null)return;
        foreach(UnitLegacy candidate in RuntimeSpatialUnitQuery.Around(world,Owner.Pos,ConfiguredAreaOfEffect).Where(unit=>unit.Alive
                    &&!unit.Removed&&unit.CanBeTargetedBy(Owner,_allowedTargets,useHeroSpellRules:true)
                    &&Vec2.Dist(Owner.Pos,unit.Pos)<=ConfiguredAreaOfEffect)
                    .OrderBy(unit=>unit.SimulationId).ToArray())
        {
            float duration=candidate.IsHero?HeroDuration:NormalDuration;
            War3UnitBridge.ApplyHowl(candidate,HowlBuffRawcode,
                DamageReductionFactor,ArmorReduction,duration);
            var display=new AbilityDisplayBuff(false);
            BuffTypeData data=objects?.GetBuff(HowlBuffRawcode);
            if(data!=null)display.BindBuffObjectData(HowlBuffRawcode,data,
                Math.Max(1,Level),Owner,this);
            else display.BindObjectData(HowlBuffRawcode,ObjectData,
                Math.Max(1,Level));
            display.Duration=duration;
            display.Permanent=duration<=0;
            candidate.AddAbility(display);
        }
    }
}
