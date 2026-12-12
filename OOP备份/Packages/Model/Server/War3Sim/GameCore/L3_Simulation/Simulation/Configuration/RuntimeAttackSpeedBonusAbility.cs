﻿using System;
namespace ET.OpenWC3.Game;

/// <summary>Attack Speed Bonus（AIas）：范围内的友军获得攻击速度倍率增量。
/// 原实现只加光环拥有者自己，无范围效果。</summary>


public sealed class RuntimeAttackSpeedBonusAbility : AuraAbility
{
    internal TargetFlags AllowedTargets;
    public float AttackSpeedFactor { get; internal set; }
    public override bool CheckCanUse(UnitLegacy target,Vec2 point)=>false;

    protected override bool CanAffect(UnitLegacy target)
        =>!IsDisabled&&target!=null&&target.CanBeTargetedBy(Owner,AllowedTargets,useHeroSpellRules:true)
            &&CanAffectExotic(target,Owner.World);

    public override void OnAdd()=>this.RefreshAttackSpeedBonus();
    public override void OnSpawn()=>this.RefreshAttackSpeedBonus();
    public override void OnLevelUp()=>this.RefreshAttackSpeedBonus();
    public override void OnLevelDown()=>this.RefreshAttackSpeedBonus();
}

/// <summary>AIas 的光环 Buff：按等级增量加攻击速度倍率。</summary>


public sealed class RuntimeAttackSpeedBonusAuraBuff : AuraBuff
{
    readonly float _value;
    float _applied;
    public RuntimeAttackSpeedBonusAuraBuff(float value)=>_value=value;
    public override string Name=>ObjectData?.GetString("Bufftip","Attack Speed Bonus")
        ??"Attack Speed Bonus";
    protected override void OnBuffAdd(){ _applied=_value; Owner.AttackSpeedBonusPct+=_applied; }
    protected override void OnBuffRemove(){ Owner.AttackSpeedBonusPct-=_applied; _applied=0; }
}
