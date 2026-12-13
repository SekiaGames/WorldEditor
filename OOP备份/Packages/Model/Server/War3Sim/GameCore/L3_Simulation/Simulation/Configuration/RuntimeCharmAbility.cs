using System;
namespace ET.OpenWC3.Game;

/// <summary>Charm（ANch）：校验 DataA 单位等级上限并永久转移所有权。</summary>


public sealed class RuntimeCharmAbility : Ability
{
    TargetFlags _allowedTargets;
    public override AbilityTargetMode TargetMode=>AbilityTargetMode.Unit;
    public int MaximumCreepLevel { get; private set; }
    public TargetFlags AllowedTargets=>_allowedTargets;

    public void RefreshCharmData()
    {
        int level=Math.Max(1,Level);
        MaximumCreepLevel=Math.Max(0,RuntimeAbilityNumbers.ReadInt(
            ObjectData,"DataA",level,0));
        _allowedTargets=RuntimeConfigCache.ReadTargets(
            RuntimeAbilityNumbers.ReadTargetRules(ObjectData,level));
        if(_allowedTargets==TargetFlags.None)
            _allowedTargets=TargetFlags.Ground|TargetFlags.Air
                |TargetFlags.Enemy|TargetFlags.NonHero
                |TargetFlags.Organic|TargetFlags.Alive|TargetFlags.Vulnerable;
        else
        {
            if((_allowedTargets&(TargetFlags.Alive|TargetFlags.Dead))==0)
                _allowedTargets|=TargetFlags.Alive;
            if((_allowedTargets&(TargetFlags.Vulnerable
                    |TargetFlags.Invulnerable))==0)
                _allowedTargets|=TargetFlags.Vulnerable;
        }
    }

    public override void OnLevelUp()=>RefreshCharmData();
    public override void OnLevelDown()=>RefreshCharmData();

    public override bool CheckCanTarget(UnitLegacy target,Vec2 point)=>
        target?.Alive==true
        &&target.TypeLevel<=MaximumCreepLevel
        &&target.CanBeTargetedBy(Owner,_allowedTargets,useHeroSpellRules:true);

    public override void OnEffect(UnitLegacy target,Vec2 point)=>CharmAbilitySystem.OnEffect(this,target,point);

}
