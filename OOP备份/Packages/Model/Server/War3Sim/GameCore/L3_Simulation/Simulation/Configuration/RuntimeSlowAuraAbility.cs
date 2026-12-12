﻿using System;
namespace ET.OpenWC3.Game;

/// <summary>
/// Slow Aura（Aasl）：DataA/DataB 是带符号的移动/攻击速度倍率增量。
/// DotA 也大量用零数值、自身目标版本仅承载 Buff 图标。
/// </summary>


public sealed class RuntimeSlowAuraAbility : AuraAbility
{
    internal War3ObjectData Objects;
    public float MoveSpeedFactor { get; internal set; }
    public float AttackSpeedFactor { get; internal set; }
    public string AuraBuffRawcode { get; internal set; }="";
    public TargetFlags AllowedTargets { get; internal set; }

    public RuntimeSlowAuraAbility(War3ObjectData objects) { Objects = objects; }

    public override void OnLevelUp()=>this.RefreshSlowAuraData();
    public override void OnLevelDown()=>this.RefreshSlowAuraData();

    protected override bool CanAffect(UnitLegacy target)
    {
        return target.CanBeTargetedBy(Owner,AllowedTargets,useHeroSpellRules:true);
    }
}


public sealed class RuntimeSlowAuraBuff(
    float moveSpeedFactor,float attackSpeedFactor) : AuraBuff
{
    float _appliedMove;
    float _appliedAttack;

    public override bool Positive=>moveSpeedFactor>=0&&attackSpeedFactor>=0;
    public override string Name=>ObjectData?.GetString("Bufftip","Slow Aura")
        ??"Slow Aura";
    public float MoveSpeedFactor=>moveSpeedFactor;
    public float AttackSpeedFactor=>attackSpeedFactor;

    protected override void OnBuffAdd()
    {
        _appliedMove=Owner.MoveSpeedBase*moveSpeedFactor;
        _appliedAttack=attackSpeedFactor;
        Owner.SpeedBonus+=_appliedMove;
        Owner.AttackSpeedBonusPct+=_appliedAttack;
    }

    protected override void OnBuffRemove()
    {
        Owner.SpeedBonus-=_appliedMove;
        Owner.AttackSpeedBonusPct-=_appliedAttack;
        _appliedMove=0;
        _appliedAttack=0;
    }
}
