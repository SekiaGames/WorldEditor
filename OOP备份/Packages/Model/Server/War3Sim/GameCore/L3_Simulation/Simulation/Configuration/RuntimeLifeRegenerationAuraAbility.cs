﻿using System;
using System.Linq;
namespace ET.OpenWC3.Game;

/// <summary>CAbilityAuraRegenLife（Aoar）：固定值或按目标最大生命计算的生命回复光环。</summary>


public sealed class RuntimeLifeRegenerationAuraAbility : AuraAbility
{
    internal War3ObjectData Objects;
    public RuntimeLifeRegenerationAuraAbility(War3ObjectData objects) { Objects = objects; }
    internal TargetFlags AllowedTargets;
    public override bool CheckCanTarget(UnitLegacy target,Vec2 point)=>false;
    public float LifeRegeneration { get; internal set; }
    public bool PercentOfMaximumLife { get; internal set; }
    public string AuraBuffRawcode { get; internal set; }="";

    public override void OnLevelUp()=>this.RefreshLifeRegenerationAuraData();
    public override void OnLevelDown()=>this.RefreshLifeRegenerationAuraData();
    public override bool CanRetainBuff(AuraBuff buff)=>buff?.Owner!=null&&CanAffect(buff.Owner);
    protected override AuraBuff FindExistingBuff(UnitLegacy target)=>target.Abilities.Items
        .OfType<RuntimeLifeRegenerationAuraBuff>().FirstOrDefault(buff=>buff.Rawcode==AuraBuffRawcode);
    protected override bool RefreshExistingBuff(AuraBuff buff,int level)
    {
        ((RuntimeLifeRegenerationAuraBuff)buff).RefreshFrom(this,level);
        return true;
    }

    protected override bool CanAffect(UnitLegacy target)
    {
        if(IsDisabled)return false;
        return target.CanBeTargetedBy(Owner,AllowedTargets,useHeroSpellRules:true);
    }

}


public sealed class RuntimeLifeRegenerationAuraBuff(
    float lifeRegeneration,bool percentOfMaximumLife) : AuraBuff
{
    float _applied;
    float _regeneration=lifeRegeneration;
    float _remaining=4;

    public override string Name=>ObjectData?.GetString(
        "Bufftip","Life Regeneration Aura")??"Life Regeneration Aura";
    public float LifeRegeneration=>_regeneration;
    public bool PercentOfMaximumLife=>percentOfMaximumLife;
    public override bool VisualAllowedWhileAirborne=>true;

    protected override void OnBuffAdd()
    {
        RefreshRegeneration();
    }

    void RefreshRegeneration()
    {
        float amount=percentOfMaximumLife
            ?Owner.MaxLife*_regeneration:_regeneration;
        Owner.AlwaysLifeRegenBonus+=amount-_applied;
        _applied=amount;
    }

    public override void OnTick(float dt)
    {
        // Original d02a8 maximum-life notification rebuilds the modifier.
        // Polling here also covers max-life changes from upgrades and items.
        RefreshRegeneration();
        _remaining-=dt;
        if(_remaining<=0)Owner.RemoveAbility(this);
    }

    public bool RefreshFrom(RuntimeLifeRegenerationAuraAbility aura,int level)
    {
        const float epsilon=.001f; // Original DAT_6fb59398.
        float incoming=aura.LifeRegeneration;
        if(incoming<_regeneration&&Math.Abs(incoming-_regeneration)>=epsilon)return false;
        _remaining=4;
        Source=aura.Owner;SourceAura=aura;AuraLevel=level;
        // Original 41db10 updates the value, retaining the existing fixed/% bit.
        if(incoming>_regeneration&&Math.Abs(incoming-_regeneration)>=epsilon)
        {_regeneration=incoming;RefreshRegeneration();}
        return true;
    }

    protected override void OnBuffRemove()
    {
        Owner.AlwaysLifeRegenBonus-=_applied;
        _applied=0;
    }
}
