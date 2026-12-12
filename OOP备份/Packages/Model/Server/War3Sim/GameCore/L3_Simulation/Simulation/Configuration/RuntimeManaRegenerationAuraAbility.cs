﻿using System;
using System.Linq;
namespace ET.OpenWC3.Game;

/// <summary>CAbilityAuraRegenMana (Aarm), distinct from AHab and ANre.</summary>


public sealed class RuntimeManaRegenerationAuraAbility : AuraAbility
{
    internal War3ObjectData Objects;
    public RuntimeManaRegenerationAuraAbility(War3ObjectData objects) { Objects = objects; }
    internal TargetFlags AllowedTargets;
    public override bool CheckCanTarget(UnitLegacy target,Vec2 point)=>false;
    public float ManaRegeneration { get; internal set; }
    public bool PercentOfMaximumMana { get; internal set; }
    public string AuraBuffRawcode { get; internal set; }="Barm";

    public override void OnLevelUp()=>this.RefreshManaRegenerationAuraData();
    public override void OnLevelDown()=>this.RefreshManaRegenerationAuraData();

    protected override bool CanAffect(UnitLegacy target)
    {
        // 3e17a0: general mask, current < maximum, intrinsic mana regen >= 0.
        // The last query uses the unit type, not the sum of existing modifiers.
        if(IsDisabled||target==null||!target.Alive||target.Mana>=target.MaxMana)return false;
        if(Objects?.Get(target.TypeId)?.GetFloat("regenMana",0)<0)return false;
        return target.CanBeTargetedBy(Owner,AllowedTargets,useHeroSpellRules:true)
            &&CanAffectExotic(target,Owner.World);
    }

    protected override AuraBuff FindExistingBuff(UnitLegacy target)=>target.Abilities.Items
        .OfType<RuntimeManaRegenerationAuraBuff>()
        .FirstOrDefault(buff=>buff.Rawcode==AuraBuffRawcode);

    protected override bool RefreshExistingBuff(AuraBuff buff,int level)
    {
        ((RuntimeManaRegenerationAuraBuff)buff).RefreshFrom(this,level);
        // Weaker sources must not replace the stronger timed aura buff.
        return true;
    }

}

/// <summary>CBuffAuraRegenMana (Barm): fixed or maximum-mana regeneration.</summary>

public sealed class RuntimeManaRegenerationAuraBuff(float manaRegeneration,
    bool percentOfMaximumMana) : AuraBuff
{
    float _regeneration=manaRegeneration;
    float _applied;
    float _remaining=4;

    public float ManaRegeneration=>_regeneration;
    public bool PercentOfMaximumMana=>percentOfMaximumMana;
    public override bool VisualAllowedWhileAirborne=>true;
    public override string Name=>ObjectData?.GetString("Bufftip","Mana Regeneration Aura")
        ??"Mana Regeneration Aura";

    protected override void OnBuffAdd()=>RefreshRegeneration();

    void RefreshRegeneration()
    {
        // 3d9fd0 -> 03ae60/0527e0: scale by maximum mana, not base regen.
        var config=Owner.World?.GameplayConfig??War3GameplayConfig.Default;
        float amount=Owner.IsIllusion&&!config.IllusionsCanRestoreMana?0
            :percentOfMaximumMana?Owner.MaxMana*_regeneration:_regeneration;
        Owner.ManaRegen+=amount-_applied;
        _applied=amount;
    }

    public bool RefreshFrom(RuntimeManaRegenerationAuraAbility aura,int level)
    {
        const float epsilon=.001f; // 514410 / DAT_6fb59398.
        float incoming=aura.ManaRegeneration;
        if(incoming<_regeneration&&MathF.Abs(incoming-_regeneration)>=epsilon)return false;
        _remaining=4;
        Source=aura.Owner;Caster=aura.Owner;SourceAura=aura;SourceAbility=aura;AuraLevel=level;
        // As in 41db40, retain the original fixed/percentage mode on refresh.
        if(incoming>_regeneration&&MathF.Abs(incoming-_regeneration)>=epsilon)
        {_regeneration=incoming;RefreshRegeneration();}
        return true;
    }

    public override void OnTick(float dt)
    {
        // Rebuild after max-mana/item/hero changes without leaving stale deltas.
        RefreshRegeneration();
        _remaining-=dt;
        if(_remaining<=0)Owner.RemoveAbility(this);
    }

    protected override void OnBuffRemove()
    {
        Owner.ManaRegen-=_applied;
        _applied=0;
    }
}
