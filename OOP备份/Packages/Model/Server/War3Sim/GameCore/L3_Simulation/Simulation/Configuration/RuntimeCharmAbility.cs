using System;
namespace ET.OpenWC3.Game;

/// <summary>Charm（ANch）：校验 DataA 单位等级上限并永久转移所有权。</summary>


public sealed class RuntimeCharmAbility : Ability
{
    public override AbilityTargetMode TargetMode=>AbilityTargetMode.Unit;
    public int MaximumCreepLevel=>Math.Max(0,GetLevelInt("DataA",0,0));
    public TargetFlags AllowedTargets { get {
        TargetFlags targets=GetLevelTargets();
        if(targets==TargetFlags.None)
            return TargetFlags.Ground|TargetFlags.Air|TargetFlags.Enemy|TargetFlags.NonHero|TargetFlags.Organic|TargetFlags.Alive|TargetFlags.Vulnerable;
        if((targets&(TargetFlags.Alive|TargetFlags.Dead))==0)targets|=TargetFlags.Alive;
        if((targets&(TargetFlags.Vulnerable|TargetFlags.Invulnerable))==0)targets|=TargetFlags.Vulnerable;
        return targets; } }


    public override bool CheckCanTarget(UnitLegacy target,Vec2 point)=>
        target?.Alive==true
        &&target.TypeLevel<=MaximumCreepLevel
        &&target.CanBeTargetedBy(Owner,AllowedTargets,useHeroSpellRules:true);

    public override void OnEffect(UnitLegacy target,Vec2 point)=>CharmAbilitySystem.OnEffect(this,target,point);

}
