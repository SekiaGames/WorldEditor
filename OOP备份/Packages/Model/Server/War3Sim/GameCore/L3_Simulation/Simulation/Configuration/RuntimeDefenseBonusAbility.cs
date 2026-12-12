﻿using System;
namespace ET.OpenWC3.Game;

/// <summary>
/// Defense Bonus（AIde）：范围内的友军单位获得固定护甲增量。
/// 原实现只加光环拥有者自己(Owner.ArmorBonus += ...)，无范围效果。
/// </summary>


public sealed class RuntimeDefenseBonusAbility : AuraAbility
{
    internal TargetFlags AllowedTargets;
    public float ArmorBonus { get; internal set; }
    public override bool CheckCanUse(UnitLegacy target,Vec2 point)=>false;

    protected override bool CanAffect(UnitLegacy target)
        =>!IsDisabled&&target!=null&&target.CanBeTargetedBy(Owner,AllowedTargets,useHeroSpellRules:true)
            &&CanAffectExotic(target,Owner.World);

    public override void OnAdd()=>this.RefreshDefenseBonus();
    public override void OnSpawn()=>this.RefreshDefenseBonus();
    public override void OnLevelUp()=>this.RefreshDefenseBonus();
    public override void OnLevelDown()=>this.RefreshDefenseBonus();
}

/// <summary>AIde 的光环 Buff：按等级增量加护甲。</summary>


public sealed class RuntimeDefenseBonusAuraBuff : AuraBuff
{
    readonly float _value;
    float _applied;
    public RuntimeDefenseBonusAuraBuff(float value)=>_value=value;
    public override string Name=>ObjectData?.GetString("Bufftip","Defense Bonus")??"Defense Bonus";

    protected override void OnBuffAdd(){ _applied=_value; Owner.ArmorBonus+=_applied; }
    protected override void OnBuffRemove(){ Owner.ArmorBonus-=_applied; _applied=0; }
}
