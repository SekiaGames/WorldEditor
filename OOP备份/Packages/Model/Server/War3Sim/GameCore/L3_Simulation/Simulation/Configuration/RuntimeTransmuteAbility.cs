using System;
namespace ET.OpenWC3.Game;

/// <summary>ANtm: kill an eligible unit and convert its gold and lumber costs separately.</summary>


public sealed class RuntimeTransmuteAbility(War3ObjectData objects) : Ability
{
    TargetFlags _allowedTargets;
    public override AbilityTargetMode TargetMode=>AbilityTargetMode.Unit;
    public float GoldCostFactor { get; private set; }
    public float LumberCostFactor { get; private set; }
    public int MaximumCreepLevel { get; private set; }
    public bool AllowBounty { get; private set; }
    public void RefreshTransmuteData()
    {
        int level=Math.Max(1,Level);
        GoldCostFactor=Math.Max(0,RuntimeAbilityNumbers.ReadFloat(ObjectData,"DataA",level,0));
        LumberCostFactor=Math.Max(0,RuntimeAbilityNumbers.ReadFloat(ObjectData,"DataB",level,0));
        MaximumCreepLevel=Math.Max(0,RuntimeAbilityNumbers.ReadInt(ObjectData,"DataC",level,0));
        AllowBounty=RuntimeAbilityNumbers.ReadInt(ObjectData,"DataD",level,0)!=0;
        _allowedTargets=RuntimeConfigCache.ReadTargets(RuntimeAbilityNumbers.ReadTargetRules(ObjectData,level));
        _allowedTargets|=TargetFlags.Alive|TargetFlags.Vulnerable|TargetFlags.NonHero;
    }
    public override void OnLevelUp()=>RefreshTransmuteData();
    public override void OnLevelDown()=>RefreshTransmuteData();
    public override bool CheckCanTarget(UnitLegacy target,Vec2 point)
        =>Owner?.World!=null&&target?.Alive==true&&!target.IsHero&&!target.IsBuilding
            &&!target.Invulnerable&&target.CanBeTargetedBy(Owner,_allowedTargets,useHeroSpellRules:true)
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
