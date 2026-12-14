using System;
namespace ET.OpenWC3.Game;

/// <summary>ANtm: kill an eligible unit and convert its gold and lumber costs separately.</summary>


public sealed class RuntimeTransmuteAbility(War3ObjectData objects) : Ability
{
    public override AbilityTargetMode TargetMode=>AbilityTargetMode.Unit;
    public float GoldCostFactor=>Math.Max(0,GetLevelFloat("DataA",0,0));
    public float LumberCostFactor=>Math.Max(0,GetLevelFloat("DataB",0,0));
    public int MaximumCreepLevel=>Math.Max(0,GetLevelInt("DataC",0,0));
    public bool AllowBounty=>GetLevelInt("DataD",0,0)!=0;
    public TargetFlags AllowedTargets=>GetLevelTargets()|TargetFlags.Alive|TargetFlags.Vulnerable|TargetFlags.NonHero;
    public override bool CheckCanTarget(UnitLegacy target,Vec2 point)
        =>Owner?.World!=null&&target?.Alive==true&&!target.IsHero&&!target.IsBuilding
            &&!target.Invulnerable&&target.CanBeTargetedBy(Owner,AllowedTargets,useHeroSpellRules:true)
            &&(target.PlayerId!=12||target.TypeLevel<=MaximumCreepLevel);
    public int ConversionGold(UnitLegacy target)
    {
        var data=objects?.Get(target.TypeId);
        float amount=Math.Max(0,data?.GetInt("goldcost",0)??0)*GoldCostFactor;
        // Match integer resource accounting, avoiding overflow on custom object data.
        return (int)Math.Clamp(Math.Floor(amount+.5f),0,int.MaxValue);
    }
    public int ConversionLumber(UnitLegacy target)
        =>(int)Math.Clamp(Math.Floor(Math.Max(0,objects?.Get(target.TypeId)?.GetInt("lumbercost",0)??0)
            *LumberCostFactor+.5f),0,int.MaxValue);
    public override void OnEffect(UnitLegacy target,Vec2 point)=>TransmuteAbilitySystem.OnEffect(this,target,point);

}
