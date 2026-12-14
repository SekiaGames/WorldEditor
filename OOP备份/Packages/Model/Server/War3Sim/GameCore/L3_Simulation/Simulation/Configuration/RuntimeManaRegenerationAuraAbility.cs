﻿using System;
using System.Linq;
namespace ET.OpenWC3.Game;

/// <summary>CAbilityAuraRegenMana (Aarm), distinct from AHab and ANre.</summary>


public sealed class RuntimeManaRegenerationAuraAbility : AuraAbility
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
    public RuntimeManaRegenerationAuraAbility(War3ObjectData objects) { Objects = objects; }

    public float ManaRegeneration => GetLevelFloat("DataA", 0, 0f);
    public bool PercentOfMaximumMana => GetLevelFloat("DataB", 0, 0f) != 0;





}

/// <summary>CBuffAuraRegenMana (Barm): fixed or maximum-mana regeneration.</summary>

public sealed class RuntimeManaRegenerationAuraBuff : AuraBuff
{
    readonly float manaRegeneration;
    readonly bool percentOfMaximumMana;
    public RuntimeManaRegenerationAuraBuff(float manaRegeneration,bool percentOfMaximumMana)
    {
        this.manaRegeneration=manaRegeneration;
        this.percentOfMaximumMana=percentOfMaximumMana;
        _visualWhileAirborne=true;
    }
    internal float InitialManaRegeneration=>manaRegeneration;
    public bool PercentOfMaximumMana=>percentOfMaximumMana;
    internal float Remaining
    {
        get => ManaRegenerationAuraSystem.Remaining(this);
        set => ManaRegenerationAuraSystem.SetRemaining(this,value);
    }

    public float ManaRegeneration=>ManaRegenerationAuraSystem.ManaRegeneration(this);
    public override string Name=>ObjectData?.GetString("Bufftip","Mana Regeneration Aura")
        ??"Mana Regeneration Aura";

    protected override void OnBuffAdd()=>ManaRegenerationAuraSystem.OnBuffAdd(this);

    internal void RefreshRegeneration()=>ManaRegenerationAuraSystem.RefreshRegeneration(this);

    public bool RefreshFrom(RuntimeManaRegenerationAuraAbility aura,int level)=>
        ManaRegenerationAuraSystem.RefreshFrom(this,aura,level);

    protected override void OnBuffRemove()=>ManaRegenerationAuraSystem.OnBuffRemove(this);
}
