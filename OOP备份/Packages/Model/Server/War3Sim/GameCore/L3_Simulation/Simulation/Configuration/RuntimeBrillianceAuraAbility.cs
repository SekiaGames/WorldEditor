﻿using System;
using System.Collections.Generic;
namespace ET.OpenWC3.Game;

/// <summary>Brilliance Aura（AHab）：范围内提高法力回复。</summary>

public sealed class RuntimeBrillianceAuraAbility
    : AuraAbility
{
    internal War3ObjectData Objects;
    public RuntimeBrillianceAuraAbility(War3ObjectData objects) { Objects = objects; }
    internal TargetFlags AllowedTargets;
    public float ManaRegeneration { get; internal set; }
    public bool PercentBonus { get; internal set; }
    public string AuraBuffRawcode { get; internal set; }="";

    public override void OnLevelUp()=>this.RefreshBrillianceAuraData();
    public override void OnLevelDown()=>this.RefreshBrillianceAuraData();

    protected override bool CanAffect(UnitLegacy target)
    {
        // Native +340=4A19B0 rejects a zero mana-property maximum.
        if(target==null||target.MaxMana<=0)return false;
        // 3D99A0 skips illusion/invisible source gates for self recipients.
        if(!ReferenceEquals(target,Owner))
        {
            var config=Owner.World?.GameplayConfig??War3GameplayConfig.Default;
            if(Owner.IsIllusion&&!config.IllusionsBestowAuras)return false;
            if(Owner.Invisible&&!config.InvisibleUnitsBestowAuras)return false;
        }
        return target.CanBeTargetedBy(Owner,AllowedTargets,useHeroSpellRules:true);
    }

}


public sealed class RuntimeBrillianceAuraBuff(
    float manaRegeneration,bool percentBonus) : AuraBuff
{
    float _appliedManaRegen;
    float _remaining=4;
    public override string Name=>ObjectData?.GetString(
        "Bufftip","Brilliance Aura")??"Brilliance Aura";
    public float ManaRegeneration=>manaRegeneration;
    public bool PercentBonus=>percentBonus;

    protected override void OnBuffAdd()
    {
        _appliedManaRegen=ComputeContribution();
        Owner.ManaRegen+=_appliedManaRegen;
    }
    float ComputeContribution()
    {
        // 49DD90 -> 4BC210: the buff can exist on an illusion without
        // applying a mana modifier when IllusionsCanRestoreMana is disabled.
        var config=Owner.World?.GameplayConfig??War3GameplayConfig.Default;
        if(Owner.IsIllusion&&!config.IllusionsCanRestoreMana)return 0;
        // 49DD90 -> 03AE60 samples the mana property's maximum.
        return percentBonus?Owner.MaxMana*manaRegeneration:manaRegeneration;
    }

    protected override void OnBuffRemove()
    {
        Owner.ManaRegen-=_appliedManaRegen;
        _appliedManaRegen=0;
    }

    public void RefreshParameters(float amount)
    {
        Owner.ManaRegen-=_appliedManaRegen;
        manaRegeneration=amount;
        _appliedManaRegen=ComputeContribution();
        Owner.ManaRegen+=_appliedManaRegen;
    }

    public bool RefreshFrom(RuntimeBrillianceAuraAbility aura,int level)
    {
        const float epsilon=.001f; // DAT_6FB59398, native 514410.
        float incoming=aura.ManaRegeneration;
        if(incoming<manaRegeneration&&MathF.Abs(incoming-manaRegeneration)>=epsilon)return false;
        _remaining=4;
        Source=aura.Owner;Caster=aura.Owner;SourceAura=aura;SourceAbility=aura;AuraLevel=level;
        // Equal and nearly equal values only refresh duration. The original
        // fixed/percentage bit belongs to the buff and is not replaced here.
        if(incoming>manaRegeneration&&MathF.Abs(incoming-manaRegeneration)>=epsilon)
            RefreshParameters(incoming);
        return true;
    }

    public override void OnTick(float dt)
    {
        _remaining-=dt;
        if(_remaining<=0)Owner.RemoveAbility(this);
    }
}
