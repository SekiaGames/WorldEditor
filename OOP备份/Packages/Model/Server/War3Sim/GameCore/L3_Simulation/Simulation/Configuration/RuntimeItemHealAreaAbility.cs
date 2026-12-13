using System;
using System.Linq;
namespace ET.OpenWC3.Game;

/// <summary>CAbilityItemHealAoe（AIha）：按目标规则治疗施法者周围单位。</summary>


public sealed class RuntimeItemHealAreaAbility : Ability
{
    internal TargetFlags _allowedTargets;
    public override AbilityTargetMode TargetMode=>AbilityTargetMode.None;
    protected override bool SpawnTargetArtsOnCast=>false;
    public float HitPointsGained { get; private set; }
    public TargetFlags AllowedTargets=>_allowedTargets;
    public void RefreshHealAreaData()
    {
        int level=Math.Max(1,Level);
        HitPointsGained=Math.Max(0,RuntimeAbilityNumbers.ReadFloat(ObjectData,"DataA",level,0));
        _allowedTargets=RuntimeConfigCache.ReadTargets(
            RuntimeAbilityNumbers.ReadTargetRules(ObjectData,level));
        if((_allowedTargets&TargetRules.Relations)==0)
            _allowedTargets|=TargetFlags.Player|TargetFlags.Ally|TargetFlags.Self;
        if((_allowedTargets&TargetRules.Shapes)==0)
            _allowedTargets|=TargetFlags.Ground|TargetFlags.Air;
        _allowedTargets|=TargetFlags.Alive|TargetFlags.Vulnerable;
    }
    public override void OnLevelUp()=>RefreshHealAreaData();
    public override void OnLevelDown()=>RefreshHealAreaData();
    public override bool CheckCanTarget(UnitLegacy target,Vec2 point)=>target==null;
    internal void SpawnItemHealAreaArt(string art,UnitLegacy unit)=>SpawnAttachedArt(art,unit,TargetAttachments,ObjectDataArtLifeSpan);
    public override void OnEffect(UnitLegacy target,Vec2 point)=>ItemHealAreaAbilitySystem.OnEffect(this,target,point);

}
