﻿using System;
namespace ET.OpenWC3.Game;

/// <summary>CAbilityAuraThorns（AEah）：范围内友军受到近战普通类型伤害时反弹伤害。</summary>

public sealed class RuntimeThornsAuraAbility : AuraAbility
{
    internal War3ObjectData Objects;
    internal TargetFlags AllowedTargets;
    public float ReturnedDamage { get; internal set; }
    public bool Percentage { get; internal set; }
    public string AuraBuffRawcode { get; internal set; } = "";

    public RuntimeThornsAuraAbility(War3ObjectData objects) { Objects = objects; }

    public override void OnLevelUp()=>this.RefreshThornsAuraData();
    public override void OnLevelDown()=>this.RefreshThornsAuraData();

    protected override bool CanAffect(UnitLegacy target)
    {
        return target.CanBeTargetedBy(Owner,AllowedTargets,useHeroSpellRules:true);
    }
}


public sealed class RuntimeThornsAuraBuff(
    float returnedDamage,bool percentage) : AuraBuff
{
    public override string Name=>ObjectData?.GetString(
        "Bufftip","Thorns Aura")??"Thorns Aura";
    public float ReturnedDamage=>returnedDamage;
    public bool Percentage=>percentage;
    protected override void OnBuffAdd() { }
    protected override void OnBuffRemove() { }
}
