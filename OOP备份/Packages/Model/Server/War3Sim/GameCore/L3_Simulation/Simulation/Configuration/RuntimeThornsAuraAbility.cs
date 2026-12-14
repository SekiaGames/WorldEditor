﻿using System;
namespace ET.OpenWC3.Game;

/// <summary>CAbilityAuraThorns（AEah）：范围内友军受到近战普通类型伤害时反弹伤害。</summary>

public sealed class RuntimeThornsAuraAbility : AuraAbility
{
    public override float Radius=>Math.Max(0,GetLevelFloat("Area",0,ConfiguredAreaOfEffect));
    internal override TargetFlags AllowedTargets
    {
        get
        {
            TargetFlags targets=GetLevelTargets();
            return targets==TargetFlags.None
                ?TargetFlags.Ground|TargetFlags.Air|TargetFlags.Player|TargetFlags.Ally|TargetFlags.Self|TargetFlags.Alive|TargetFlags.Vulnerable
                :targets;
        }
    }
    internal War3ObjectData Objects;
    public float ReturnedDamage => Math.Max(0, GetLevelFloat("DataA", 0, 0f));
    public bool Percentage => GetLevelInt("DataB", 0, 1) != 0;

    public RuntimeThornsAuraAbility(War3ObjectData objects) { Objects = objects; }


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
