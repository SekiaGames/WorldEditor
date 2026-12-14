using System;
using System.Collections.Generic;
using System.Linq;
namespace ET.OpenWC3.Game;

/// <summary>CAbilityForkedLightning（ANfl）：以主目标方向的扇形选择 DataB 个目标。</summary>


public sealed class RuntimeForkedLightningAbility : Ability
{
    protected override bool SpawnTargetArtsOnCast=>false;
    internal TargetFlags AllowedTargets { get {
        TargetFlags targets=GetLevelTargets();
        return targets!=TargetFlags.None?targets:TargetFlags.Ground|TargetFlags.Air|TargetFlags.Enemy|TargetFlags.Alive|TargetFlags.Vulnerable; } }
    public override AbilityTargetMode TargetMode=>AbilityTargetMode.Unit;
    public float Damage=>Math.Max(0,GetLevelFloat("DataA",0,0));
    public int TargetCount=>(int)GetLevelFloat("DataB",0,1);
    public float MaximumDistance=>Math.Max(0,GetLevelFloat("DataC",0,CastRange));
    public float FinalArea=>Math.Max(0,GetLevelFloat("DataD",0,ConfiguredAreaOfEffect));
    public override bool CheckCanTarget(UnitLegacy target,Vec2 point)=>
        target?.Alive==true&&target.CanBeTargetedBy(Owner,AllowedTargets,useHeroSpellRules:true);
    public override void OnEffect(UnitLegacy target,Vec2 point)=>ForkedLightningAbilitySystem.OnEffect(this,target,point);

}
