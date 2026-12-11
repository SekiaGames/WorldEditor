﻿using System;
using System.Linq;
namespace ET.OpenWC3.Game;

/// <summary>
/// 地精工兵卡布恩（Asds, CAbilitySelfDestruct）与工兵死亡伤害（Adda）：以施法者为中心的
/// 两圈范围伤害 + 自毁。
///
/// ★ 原版取值（Game.dll 0x6f4ee100 = CAbilitySelfDestruct 的 +0x418 释放函数）：
///   两圈 (半径, 伤害) 由 4 个 level-data 字段按顺序组装：
///     0x6f3f7410 读 +0x20 = DataA → 内圈半径
///     0x6f3f7470 读 +0x24 = DataB → 内圈伤害
///     0x6f3f74d0 读 +0x28 = DataC → 外圈半径
///     0x6f3f7530 读 +0x2c = DataD → 外圈伤害
///   随后按 +0x4c 的目标掩码派发两趟：
///     · 普通趟  掩码 = mask &amp; ~0x1008                      （0x6f4ee2b7 上下）
///     · 建筑趟  掩码 = (mask &amp; 0x1f000) | 8（structure）
///       且两圈伤害各 **乘以 DataE**（0x6f3f7590 读 +0x30，随后两处 0x6f0527e0 软件浮点乘法，
///       0x6f4ee238 / 0x6f4ee25a）。
///   实物编 Asds：DataA=100 / DataB=250 / DataC=250 / DataD=100 / DataE=3，
///   即"100 内 250 伤害、250 内 100 伤害，建筑物 ×3"。
///   这正好解释物编 Ubertip "对一定区域造成&lt;Asds,DataB1&gt;点伤害。对付建筑物和数目特别地有效"
///   —— DataB 是主伤害，DataE 是建筑倍率。
///
/// ★ 旧实现把四个字段错位读成 FullDamage=DataA(100)、FullRadius=DataB(250)、
///   PartialDamage=DataC(250)、PartialRadius=DataD(100)，并且完全没有建筑倍率：
///   结果是半径内所有目标只吃 100 点、建筑物也一样 —— 即玩家报告的"地精爆破伤害对建筑低了"。
/// </summary>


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
    /// <summary>建筑伤害倍率（DataE；原版 Asds=3）。</summary>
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
