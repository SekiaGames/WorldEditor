using System;
using System.Collections.Generic;
using System.Linq;
namespace ET.OpenWC3.Game;

/// <summary>CAbilityForkedLightning（ANfl）：以主目标方向的扇形选择 DataB 个目标。</summary>


public sealed class RuntimeForkedLightningAbility : Ability
{
    protected override bool SpawnTargetArtsOnCast=>false;
    internal TargetFlags _allowedTargets;
    public override AbilityTargetMode TargetMode=>AbilityTargetMode.Unit;
    public float Damage { get; private set; }
    public int TargetCount { get; private set; }
    public float MaximumDistance { get; private set; }
    public float FinalArea { get; private set; }

    public void RefreshForkedLightningData()
    {
        int level=Math.Max(1,Level);
        Damage=Math.Max(0,GetLevelFloat("DataA",0,0));
        TargetCount=(int)GetLevelFloat("DataB",0,1);
        MaximumDistance=Math.Max(0,GetLevelFloat("DataC",0,CastRange));
        FinalArea=Math.Max(0,GetLevelFloat("DataD",0,ConfiguredAreaOfEffect));
        _allowedTargets=RuntimeConfigCache.ReadTargets(
            RuntimeAbilityNumbers.ReadTargetRules(ObjectData,level));
        if(_allowedTargets==TargetFlags.None)
            _allowedTargets=TargetFlags.Ground|TargetFlags.Air
                |TargetFlags.Enemy|TargetFlags.Alive|TargetFlags.Vulnerable;
    }
    public override void OnLevelUp()=>RefreshForkedLightningData();
    public override void OnLevelDown()=>RefreshForkedLightningData();
    public override bool CheckCanTarget(UnitLegacy target,Vec2 point)=>
        target?.Alive==true&&target.CanBeTargetedBy(Owner,_allowedTargets,useHeroSpellRules:true);
    public override void OnEffect(UnitLegacy target,Vec2 point)=>ForkedLightningAbilitySystem.OnEffect(this,target,point);

}
