﻿using System;
using System.Linq;
namespace ET.OpenWC3.Game;

/// <summary>CAbilityAuraRegenMana (Aarm), distinct from AHab and ANre.</summary>


public sealed class RuntimeManaRegenerationAuraAbility(War3ObjectData objects) : AuraAbility
{
    TargetFlags _allowedTargets;
    public override bool CheckCanTarget(UnitLegacy target,Vec2 point)=>false;
    public float ManaRegeneration { get; private set; }
    public bool PercentOfMaximumMana { get; private set; }
    public string AuraBuffRawcode { get; private set; }="Barm";

    public void RefreshManaRegenerationAuraData()
    {
        int level=Math.Max(1,Level);
        ManaRegeneration=RuntimeAbilityNumbers.ReadFloat(ObjectData,"DataA",level,0);
        // 3d97b0 reads DataB as a REAL and passes (DataB == 0) to 3fef70.
        // That sets Barm's FIXED-value bit, not its percentage bit.
        PercentOfMaximumMana=RuntimeAbilityNumbers.ReadFloat(ObjectData,"DataB",level,0)!=0;
        Radius=Math.Max(0,RuntimeAbilityNumbers.ReadFloat(
            ObjectData,"Area",level,ConfiguredAreaOfEffect));
        _allowedTargets=RuntimeConfigCache.ReadTargets(
            RuntimeAbilityNumbers.ReadTargetRules(ObjectData,level));
        if(_allowedTargets==TargetFlags.None)
            _allowedTargets=TargetFlags.Ground|TargetFlags.Air|TargetFlags.Player
                |TargetFlags.Ally|TargetFlags.Self|TargetFlags.Alive|TargetFlags.Vulnerable;
        string buff=RuntimeAbilityNumbers.ReadString(ObjectData,"BuffID",level);
        AuraBuffRawcode=string.IsNullOrWhiteSpace(buff)||buff=="-"?"Barm"
            :buff.Length>4?buff[..4]:buff;
    }

    public override void OnLevelUp()=>RefreshManaRegenerationAuraData();
    public override void OnLevelDown()=>RefreshManaRegenerationAuraData();

    protected override bool CanAffect(UnitLegacy target)
    {
        // 3e17a0: general mask, current < maximum, intrinsic mana regen >= 0.
        // The last query uses the unit type, not the sum of existing modifiers.
        if(IsDisabled||target==null||!target.Alive||target.Mana>=target.MaxMana)return false;
        if(objects?.Get(target.TypeId)?.GetFloat("regenMana",0)<0)return false;
        return target.CanBeTargetedBy(Owner,_allowedTargets,useHeroSpellRules:true)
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

    protected override AuraBuff CreateBuff(UnitLegacy source,UnitLegacy target,int level)
    {
        var buff=new RuntimeManaRegenerationAuraBuff(ManaRegeneration,PercentOfMaximumMana)
        { Source=source,Duration=4 };
        BuffTypeData data=objects?.GetBuff(AuraBuffRawcode);
        if(data!=null)buff.BindBuffObjectData(AuraBuffRawcode,data,level,source,this);
        else buff.BindObjectData(AuraBuffRawcode,ObjectData,level);
        buff.Duration=4;
        return buff;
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
