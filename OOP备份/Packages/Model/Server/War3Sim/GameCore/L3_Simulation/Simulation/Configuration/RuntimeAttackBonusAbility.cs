﻿using System;
namespace ET.OpenWC3.Game;

/// <summary>
/// Attack Bonus（AIat）：范围内的友军单位获得固定攻击力增量。
/// 原实现只给光环拥有者自己加(Owner.DamageBonus += ...)，完全没有范围效果，
/// 导致"英雄攻击光环对周围部队完全无效"。这里改为真正的光环：
/// 数值/半径/作用目标全部取自物编，作用关系走 CanBeTargetedBy 的同源判定。
/// </summary>


public sealed class RuntimeAttackBonusAbility : AuraAbility
{
    internal TargetFlags AllowedTargets;
    internal float DamageBonusValue;
    public float DamageBonus =>
        War3UnitBridge.ReadAbilityNumber(Owner, Rawcode, Level, "DataA") ?? DamageBonusValue;
    public override bool CheckCanUse(UnitLegacy target,Vec2 point)=>false;

    protected override bool CanAffect(UnitLegacy target)
        =>!IsDisabled&&target!=null&&target.CanBeTargetedBy(Owner,AllowedTargets,useHeroSpellRules:true)
            &&CanAffectExotic(target,Owner.World);

    public override void OnAdd()=>this.RefreshAttackBonus();
    public override void OnSpawn()=>this.RefreshAttackBonus();
    public override void OnLevelUp()=>this.RefreshAttackBonus();
    public override void OnLevelDown()=>this.RefreshAttackBonus();
}

/// <summary>AIat 的光环 Buff：挂到受影响单位身上，按等级增量加攻。</summary>


public sealed class RuntimeAttackBonusAuraBuff : AuraBuff
{
    readonly float _value;
    float _applied;
    public RuntimeAttackBonusAuraBuff(float value)=>_value=value;
    public override string Name=>ObjectData?.GetString("Bufftip","Attack Bonus")??"Attack Bonus";
    public float AttackBonus=>_value;

    protected override void OnBuffAdd(){ _applied=_value; Owner.DamageBonus+=_applied; }
    protected override void OnBuffRemove(){ Owner.DamageBonus-=_applied; _applied=0; }
}
