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


}


public sealed class RuntimeLifeRegenerationAuraBuff(
    float lifeRegeneration,bool percentOfMaximumLife) : AuraBuff
{
    float _applied;
    float _regeneration=lifeRegeneration;
    float _remaining=4;
    internal float Remaining { get => _remaining; set => _remaining = value; }

    public override string Name=>ObjectData?.GetString(
        "Bufftip","Life Regeneration Aura")??"Life Regeneration Aura";
    public float LifeRegeneration=>_regeneration;
    public bool PercentOfMaximumLife=>percentOfMaximumLife;
    public override bool VisualAllowedWhileAirborne=>true;

    protected override void OnBuffAdd()
    {
        RefreshRegeneration();
    }

    internal void RefreshRegeneration()
    {
        float amount=percentOfMaximumLife
            ?Owner.MaxLife*_regeneration:_regeneration;
        Owner.AlwaysLifeRegenBonus+=amount-_applied;
        _applied=amount;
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
