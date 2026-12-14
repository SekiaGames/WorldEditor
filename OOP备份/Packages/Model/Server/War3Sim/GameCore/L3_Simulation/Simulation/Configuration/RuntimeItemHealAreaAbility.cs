using System;
using System.Linq;
namespace ET.OpenWC3.Game;

/// <summary>CAbilityItemHealAoe（AIha）：按目标规则治疗施法者周围单位。</summary>


public sealed class RuntimeItemHealAreaAbility : Ability
{
    public override AbilityTargetMode TargetMode=>AbilityTargetMode.None;
    protected override bool SpawnTargetArtsOnCast=>false;
    public float HitPointsGained=>Math.Max(0,GetLevelFloat("DataA",0,0));
    public TargetFlags AllowedTargets { get {
        TargetFlags targets=GetLevelTargets();
        if((targets&TargetRules.Relations)==0)targets|=TargetFlags.Player|TargetFlags.Ally|TargetFlags.Self;
        if((targets&TargetRules.Shapes)==0)targets|=TargetFlags.Ground|TargetFlags.Air;
        return targets|TargetFlags.Alive|TargetFlags.Vulnerable; } }
    public override bool CheckCanTarget(UnitLegacy target,Vec2 point)=>target==null;
    internal void SpawnItemHealAreaArt(string art,UnitLegacy unit)=>SpawnAttachedArt(art,unit,TargetAttachments,ObjectDataArtLifeSpan);
    public override void OnEffect(UnitLegacy target,Vec2 point)=>ItemHealAreaAbilitySystem.OnEffect(this,target,point);

}
