using System;
using System.Collections.Generic;
using System.Linq;
namespace ET.OpenWC3.Game;

/// <summary>Howl of Terror（ANht）：范围内降低攻击伤害与护甲。</summary>


public sealed class RuntimeHowlOfTerrorAbility(War3ObjectData objects) : Ability
{
    internal War3ObjectData Objects=>objects;

    public override string Name=>ObjectData?.GetString("Name",Rawcode)??Rawcode;
    public override AbilityTargetMode TargetMode=>AbilityTargetMode.None;
    public float DamageReductionFactor=>Math.Max(0,GetLevelFloat("DataA",0,0));
    public float ArmorReduction=>Math.Max(0,GetLevelFloat("DataB",0,0));
    public float NormalDuration=>Math.Max(0,GetLevelFloat("Dur",0,0));
    public float HeroDuration=>Math.Max(0,GetLevelFloat("HeroDur",0,NormalDuration));
    public string HowlBuffRawcode { get { string value=GetLevelString("BuffID",0);
        return value.Length>4?value[..4]:value; } }
    public TargetFlags AllowedTargets { get {
        TargetFlags targets=GetLevelTargets();
        if(targets==TargetFlags.None)return TargetFlags.Ground|TargetFlags.Air|TargetFlags.Enemy|TargetFlags.Alive|TargetFlags.Vulnerable;
        if((targets&TargetRules.Relations)==0)targets|=TargetFlags.Enemy;
        return targets; } }

    public override bool CheckCanTarget(UnitLegacy target,Vec2 point)=>target==null;

    public override void OnEffect(UnitLegacy target,Vec2 point)=>HowlOfTerrorAbilitySystem.OnEffect(this,target,point);

}
