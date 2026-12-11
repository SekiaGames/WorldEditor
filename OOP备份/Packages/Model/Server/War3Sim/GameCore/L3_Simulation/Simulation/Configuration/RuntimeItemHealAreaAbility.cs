﻿using System;
using System.Linq;
namespace ET.OpenWC3.Game;

/// <summary>CAbilityItemHealAoe（AIha）：按目标规则治疗施法者周围单位。</summary>


public sealed class RuntimeItemHealAreaAbility : Ability
{
    TargetFlags _allowedTargets;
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
    public override void OnEffect(UnitLegacy target,Vec2 point)
    {
        if(Owner?.World==null||HitPointsGained<=0)return;
        float radius=Math.Max(0,ConfiguredAreaOfEffect);
        foreach(UnitLegacy unit in RuntimeSpatialUnitQuery.Around(Owner.World,Owner.Pos,radius).Where(unit=>unit.Alive&&!unit.Removed
                    &&Vec2.Dist(Owner.Pos,unit.Pos)<=radius
                    &&unit.CanBeTargetedBy(Owner,_allowedTargets,useHeroSpellRules:true))
                .OrderBy(unit=>unit.SimulationId).ToArray())
        {
            foreach(string art in TargetArts)
                SpawnAttachedArt(art,unit,TargetAttachments,ObjectDataArtLifeSpan);
            unit.Heal(HitPointsGained);
        }
    }
}
