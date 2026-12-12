﻿using System;
using System.Collections.Generic;
namespace ET.OpenWC3.Game;

/// <summary>Unholy Aura（AUau）：范围内提高移动速度与生命回复。</summary>

public sealed class RuntimeUnholyAuraAbility
    : AuraAbility
{
    internal War3ObjectData Objects;
    public RuntimeUnholyAuraAbility(War3ObjectData objects) { Objects = objects; }
    internal TargetFlags AllowedTargets;
    public float MoveSpeedFactor { get; internal set; }
    public float LifeRegeneration { get; internal set; }
    public bool PercentLifeRegeneration { get; internal set; }
    public string AuraBuffRawcode { get; internal set; }="";

    public override void OnLevelUp()=>this.RefreshUnholyAuraData();
    public override void OnLevelDown()=>this.RefreshUnholyAuraData();
    public override bool CanRetainBuff(AuraBuff buff)=>buff?.Owner!=null&&CanAffect(buff.Owner);
    protected override AuraBuff FindExistingBuff(UnitLegacy target)
    {
        // 3d99a0 -> 46f440 reuses the matching BuffID, independently of source.
        // Preserve first-match order without allocating OfType/enumerator state.
        IReadOnlyList<Ability> abilities = target.Abilities.Items;
        for (int i = 0; i < abilities.Count; i++)
            if (abilities[i] is RuntimeUnholyAuraBuff buff && buff.Rawcode == AuraBuffRawcode)
                return buff;
        return null;
    }
    protected override bool RefreshExistingBuff(AuraBuff buff,int level)
    {
        ((RuntimeUnholyAuraBuff)buff).RefreshFrom(this,level);
        return true;
    }

    protected override bool CanAffect(UnitLegacy target)
    {
        if(IsDisabled)return false;
        return target.CanBeTargetedBy(Owner,AllowedTargets,useHeroSpellRules:true);
    }

}


public sealed class RuntimeUnholyAuraBuff(float moveSpeedFactor,
    float lifeRegeneration,bool percentLifeRegeneration) : AuraBuff
{
    float _appliedMove;
    float _appliedLifeRegen;
    float _moveSpeedFactor=moveSpeedFactor;
    float _lifeRegeneration=lifeRegeneration;
    float _remaining=4;
    public override string Name=>ObjectData?.GetString(
        "Bufftip","Unholy Aura")??"Unholy Aura";
    public float MoveSpeedFactor=>_moveSpeedFactor;
    public float LifeRegeneration=>_lifeRegeneration;

    protected override void OnBuffAdd()
    {
        RefreshModifiers();
    }
    void RefreshModifiers()
    {
        float move=ET.StandalonePathing.Sim.CantPathSearchPoint.NativeMultiply(Owner.MoveSpeedBase,_moveSpeedFactor);
        float regeneration=percentLifeRegeneration
            ?ET.StandalonePathing.Sim.CantPathSearchPoint.NativeMultiply(Owner.MaxLife,_lifeRegeneration):_lifeRegeneration;
        Owner.SpeedBonus+=move-_appliedMove;
        Owner.AlwaysLifeRegenBonus+=regeneration-_appliedLifeRegen;
        _appliedMove=move;_appliedLifeRegen=regeneration;
    }
    public override void OnTick(float dt)
    {
        RefreshModifiers();
        _remaining-=dt;
        if(_remaining<=0)Owner.RemoveAbility(this);
    }
    public bool RefreshFrom(RuntimeUnholyAuraAbility aura,int level)
    {
        const float epsilon=.001f;
        float move=aura.MoveSpeedFactor,regeneration=aura.LifeRegeneration;
        // 4c9d50 rejects only when BOTH components are meaningfully weaker.
        if(move<_moveSpeedFactor&&Math.Abs(move-_moveSpeedFactor)>=epsilon
            &&regeneration<_lifeRegeneration&&Math.Abs(regeneration-_lifeRegeneration)>=epsilon)return false;
        _remaining=4;Source=aura.Owner;SourceAura=aura;AuraLevel=level;
        if(move>_moveSpeedFactor&&Math.Abs(move-_moveSpeedFactor)>=epsilon)_moveSpeedFactor=move;
        if(regeneration>_lifeRegeneration&&Math.Abs(regeneration-_lifeRegeneration)>=epsilon)_lifeRegeneration=regeneration;
        RefreshModifiers();return true;
    }
    protected override void OnBuffRemove()
    {
        Owner.SpeedBonus-=_appliedMove;
        Owner.AlwaysLifeRegenBonus-=_appliedLifeRegen;
        _appliedMove=0;
        _appliedLifeRegen=0;
    }
}
