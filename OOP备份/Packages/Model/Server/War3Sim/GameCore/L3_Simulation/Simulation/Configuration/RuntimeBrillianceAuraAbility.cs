﻿using System;
using System.Collections.Generic;
namespace ET.OpenWC3.Game;

/// <summary>Brilliance Aura（AHab）：范围内提高法力回复。</summary>

public sealed class RuntimeBrillianceAuraAbility
    : AuraAbility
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
    public RuntimeBrillianceAuraAbility(War3ObjectData objects) { Objects = objects; }
    public float ManaRegeneration => GetLevelFloat("DataA", 0, 0f);
    public bool PercentBonus => GetLevelInt("DataB", 0, 0) != 0;



}


public sealed class RuntimeBrillianceAuraBuff(
    float manaRegeneration,bool percentBonus) : AuraBuff
{
    internal float InitialManaRegeneration=>manaRegeneration;
    public bool PercentBonus=>percentBonus;
    internal float Remaining
    {
        get => BrillianceAuraSystem.Remaining(this);
        set => BrillianceAuraSystem.SetRemaining(this,value);
    }
    public override string Name=>ObjectData?.GetString(
        "Bufftip","Brilliance Aura")??"Brilliance Aura";
    public float ManaRegeneration=>BrillianceAuraSystem.ManaRegeneration(this);

    protected override void OnBuffAdd()=>BrillianceAuraSystem.OnBuffAdd(this);

    protected override void OnBuffRemove()=>BrillianceAuraSystem.OnBuffRemove(this);

    public void RefreshParameters(float amount)=>BrillianceAuraSystem.RefreshParameters(this,amount);

    public bool RefreshFrom(RuntimeBrillianceAuraAbility aura,int level)=>
        BrillianceAuraSystem.RefreshFrom(this,aura,level);
}
