using System;
using System.Collections.Generic;
namespace ET.OpenWC3.Game;

/// <summary>CAbilityManaBurn（AEmb）：燃烧目标法力，并造成等同于实际燃烧量的伤害。</summary>


public sealed class RuntimeManaBurnAbility : Ability
{
    public override AbilityTargetMode TargetMode=>AbilityTargetMode.Unit;
    public float MaximumManaDrained=>Math.Max(0,GetLevelFloat("DataA",0,0));
    // WE 字段名: DataB=射箭延迟(0.25s), DataC=箭矢生命周期(1s) — 不是伤害比率。
    public float LaunchDelay=>Math.Max(0,GetLevelFloat("DataB",0,0));
    public float ArrowLifetime=>Math.Max(0,GetLevelFloat("DataC",0,0));
    public TargetFlags AllowedTargets
    {
        get
        {
            TargetFlags targets=GetLevelTargets();
            if((targets&TargetRules.Shapes)==0)
                targets|=TargetFlags.Ground|TargetFlags.Air;
            if((targets&TargetRules.Relations)==0)
                targets|=TargetFlags.Enemy;
            targets|=TargetFlags.Alive|TargetFlags.Vulnerable;
            return targets;
        }
    }
    public override bool CheckCanTarget(UnitLegacy target,Vec2 point)=>
        target?.Alive==true&&target.CanBeTargetedBy(Owner,AllowedTargets,useHeroSpellRules:true);

    public override void OnEffect(UnitLegacy target,Vec2 point)=>ManaBurnAbilitySystem.OnEffect(this,target,point);

}

/// <summary>CAbilityForceOfNature（AEfn）：清除目标区域的树，在施法点召唤至多 DataA 个树人。</summary>

public sealed class RuntimeForceOfNatureAbility(War3ObjectData objects) : Ability
{
    internal War3ObjectData Objects=>objects;
    public override AbilityTargetMode TargetMode=>AbilityTargetMode.Point;
    public int MaximumTrees=>Math.Max(0,GetLevelInt("DataA",0,0));
    public float SummonedDuration=>Math.Max(0,GetLevelFloat("Dur",0,GetLevelFloat("HeroDur",0,0)));
    public string SummonedUnitRawcode
    {
        get
        {
            string rawcode=GetLevelString("UnitID",0);
            return string.IsNullOrWhiteSpace(rawcode)||rawcode=="-"
                ?"":rawcode.Length>4?rawcode[..4]:rawcode;
        }
    }
    public string SummonedBuffRawcode
    {
        get
        {
            string buff=GetLevelString("BuffID",0);
            return string.IsNullOrWhiteSpace(buff)||buff=="-"
                ?"BEfn":buff.Length>4?buff[..4]:buff;
        }
    }
    public override bool CheckCanTarget(UnitLegacy target,Vec2 point)=>target==null
        &&MaximumTrees>0
        &&SummonedUnitRawcode.Length==4;

    public override void OnEffect(UnitLegacy target,Vec2 point)=>ForceOfNatureAbilitySystem.OnEffect(this,target,point);

}
