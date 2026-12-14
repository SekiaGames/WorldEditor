using System;
using System.Linq;
namespace ET.OpenWC3.Game;



public sealed class RuntimeKaboomAbility : Ability
{
    public override AbilityTargetMode TargetMode=>AbilityTargetMode.None;
    /// <summary>内圈伤害（DataB）。</summary>
    public float FullDamage=>Math.Max(0,GetLevelFloat("DataB",0,0));
    /// <summary>内圈半径（DataA）。</summary>
    public float FullDamageRadius { get {
        float outer=Math.Max(0,GetLevelFloat("DataC",0,0));
        float inner=Math.Max(0,GetLevelFloat("DataA",0,0));
        return Math.Min(inner,outer); } }
    /// <summary>外圈伤害（DataD）。</summary>
    public float PartialDamage=>Math.Max(0,GetLevelFloat("DataD",0,0));
    /// <summary>外圈半径（DataC）。</summary>
    public float PartialDamageRadius { get {
        float outer=Math.Max(0,GetLevelFloat("DataC",0,0));
        float inner=Math.Max(0,GetLevelFloat("DataA",0,0));
        return Math.Max(inner,outer); } }
    public float StructureDamageMultiplier { get {
        float multiplier=GetLevelFloat("DataE",0,0);
        return multiplier>0?multiplier:1f; } }
    public TargetFlags AllowedTargets { get {
        TargetFlags targets=GetLevelTargets();
        return targets!=TargetFlags.None?targets
            :TargetFlags.Enemy|TargetFlags.Alive|TargetFlags.Ground|TargetFlags.Structure|TargetFlags.Air|TargetFlags.Vulnerable; } }


    /// <summary>某个目标在当前两圈配置下应吃的伤害（建筑再乘 DataE）。</summary>
    public float DamageFor(UnitLegacy unit,float distance)
    {
        if(unit==null)return 0;
        float damage=distance<=FullDamageRadius?FullDamage:PartialDamage;
        return unit.IsBuilding?damage*StructureDamageMultiplier:damage;
    }

    public override void OnEffect(UnitLegacy target,Vec2 point)=>KaboomAbilitySystem.OnEffect(this,target,point);

}
