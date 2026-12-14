﻿using System;
using System.Linq;
namespace ET.OpenWC3.Game;

/// <summary>CAbilityAuraRegenLife（Aoar）：固定值或按目标最大生命计算的生命回复光环。</summary>


public sealed class RuntimeLifeRegenerationAuraAbility : AuraAbility
{
    public override float Radius=>Math.Max(0,GetLevelFloat("Area",0,ConfiguredAreaOfEffect));
    internal override TargetFlags AllowedTargets
    {
        get
        {
            TargetFlags targets=GetLevelTargets();
            if((targets&(TargetFlags.Hero|TargetFlags.NonHero))==(TargetFlags.Hero|TargetFlags.NonHero))
                targets&=~(TargetFlags.Hero|TargetFlags.NonHero);
            return targets==TargetFlags.None
                ?TargetFlags.Ground|TargetFlags.Air|TargetFlags.Ally|TargetFlags.Self|TargetFlags.Alive|TargetFlags.Vulnerable
                :targets;
        }
    }
    internal War3ObjectData Objects;
    public RuntimeLifeRegenerationAuraAbility(War3ObjectData objects) { Objects = objects; }

    public float LifeRegeneration => GetLevelFloat("DataA", 0, 0f);
    public bool PercentOfMaximumLife => GetLevelInt("DataB", 0, 0) != 0;



}


public sealed class RuntimeLifeRegenerationAuraBuff : AuraBuff
{
    readonly float lifeRegeneration;
    readonly bool percentOfMaximumLife;
    public RuntimeLifeRegenerationAuraBuff(float lifeRegeneration,bool percentOfMaximumLife)
    {
        this.lifeRegeneration=lifeRegeneration;
        this.percentOfMaximumLife=percentOfMaximumLife;
        _visualWhileAirborne=true;
    }
    internal float InitialLifeRegeneration=>lifeRegeneration;
    public bool PercentOfMaximumLife=>percentOfMaximumLife;
    internal float Remaining
    {
        get => LifeRegenerationAuraSystem.Remaining(this);
        set => LifeRegenerationAuraSystem.SetRemaining(this,value);
    }

    public override string Name=>ObjectData?.GetString(
        "Bufftip","Life Regeneration Aura")??"Life Regeneration Aura";
    public float LifeRegeneration=>LifeRegenerationAuraSystem.LifeRegeneration(this);

    protected override void OnBuffAdd()=>LifeRegenerationAuraSystem.OnBuffAdd(this);

    internal void RefreshRegeneration()=>LifeRegenerationAuraSystem.RefreshRegeneration(this);

    public bool RefreshFrom(RuntimeLifeRegenerationAuraAbility aura,int level)=>
        LifeRegenerationAuraSystem.RefreshFrom(this,aura,level);

    protected override void OnBuffRemove()=>LifeRegenerationAuraSystem.OnBuffRemove(this);
}
