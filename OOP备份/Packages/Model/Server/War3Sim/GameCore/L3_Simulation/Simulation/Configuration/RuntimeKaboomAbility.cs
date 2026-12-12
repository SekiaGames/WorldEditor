﻿using System;
using System.Linq;
namespace ET.OpenWC3.Game;



public sealed class RuntimeKaboomAbility : Ability
{
    TargetFlags _allowedTargets;
    public override AbilityTargetMode TargetMode=>AbilityTargetMode.None;
    /// <summary>内圈伤害（DataB）。</summary>
    public float FullDamage { get; private set; }
    /// <summary>内圈半径（DataA）。</summary>
    public float FullDamageRadius { get; private set; }
    /// <summary>外圈伤害（DataD）。</summary>
    public float PartialDamage { get; private set; }
    /// <summary>外圈半径（DataC）。</summary>
    public float PartialDamageRadius { get; private set; }
    public float StructureDamageMultiplier { get; private set; }=1f;

    public void RefreshKaboomData()
    {
        int level=Math.Max(1,Level);
        FullDamageRadius=Math.Max(0,RuntimeAbilityNumbers.ReadFloat(ObjectData,"DataA",level,0));
        FullDamage=Math.Max(0,RuntimeAbilityNumbers.ReadFloat(ObjectData,"DataB",level,0));
        PartialDamageRadius=Math.Max(0,RuntimeAbilityNumbers.ReadFloat(ObjectData,"DataC",level,0));
        PartialDamage=Math.Max(0,RuntimeAbilityNumbers.ReadFloat(ObjectData,"DataD",level,0));
        // DataE 是建筑趟的伤害倍率；缺列(空/"-")按 1 处理而不是 0，否则建筑会免疫。
        float multiplier=RuntimeAbilityNumbers.ReadFloat(ObjectData,"DataE",level,0);
        StructureDamageMultiplier=multiplier>0?multiplier:1f;
        // 半径必须递增：内圈半径 > 外圈时按外圈半径当内圈，避免出现"永远取不到外圈伤害"。
        if(PartialDamageRadius<FullDamageRadius)
            (FullDamageRadius,PartialDamageRadius)=(PartialDamageRadius,FullDamageRadius);
        _allowedTargets=RuntimeConfigCache.ReadTargets(
            RuntimeAbilityNumbers.ReadTargetRules(ObjectData,level));
        if(_allowedTargets==TargetFlags.None)
            _allowedTargets=TargetFlags.Enemy|TargetFlags.Alive|TargetFlags.Ground
                |TargetFlags.Structure|TargetFlags.Air|TargetFlags.Vulnerable;
    }

    public override void OnLevelUp()=>RefreshKaboomData();
    public override void OnLevelDown()=>RefreshKaboomData();

    /// <summary>某个目标在当前两圈配置下应吃的伤害（建筑再乘 DataE）。</summary>
    public float DamageFor(UnitLegacy unit,float distance)
    {
        if(unit==null)return 0;
        float damage=distance<=FullDamageRadius?FullDamage:PartialDamage;
        return unit.IsBuilding?damage*StructureDamageMultiplier:damage;
    }

    public override void OnEffect(UnitLegacy target,Vec2 point)
    {
        World world=Owner?.World;
        if(world==null||Owner?.Alive!=true)return;
        Vec2 center=Owner.Pos;
        foreach(UnitLegacy unit in RuntimeSpatialUnitQuery.Around(world,center,PartialDamageRadius).Where(unit=>unit!=Owner&&unit.Alive&&!unit.Removed
            &&Vec2.Dist(unit.Pos,center)<=PartialDamageRadius
            &&unit.CanBeTargetedBy(Owner,_allowedTargets,useHeroSpellRules:true)).ToArray())
        {
            float damage=DamageFor(unit,Vec2.Dist(unit.Pos,center));
            if(damage>0)unit.TakeDamage(new DamageData
            {
                Source=Owner,Amount=damage,AttackType=AttackType.Spells,
                DamageType=DamageType.Universal,
            });
        }
        // 可破坏物(树木/木箱)同样按两圈结算：外圈先给一份，内圈补差。
        // 建筑倍率只作用于 structure，不做树木放大。
        if(PartialDamage>0)
            world.Publish(new War3DamageDestructablesInRange { Center = center, Radius = PartialDamageRadius, Damage = PartialDamage });
        if(FullDamage>PartialDamage)
            world.Publish(new War3DamageDestructablesInRange { Center = center, Radius = FullDamageRadius,
                Damage = FullDamage - PartialDamage });
        Owner.Death.Explodes=true;
        Owner.Death.Die(Owner);
    }
}
