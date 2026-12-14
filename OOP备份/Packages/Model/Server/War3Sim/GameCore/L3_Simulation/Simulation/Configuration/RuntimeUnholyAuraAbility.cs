﻿using System;
using System.Collections.Generic;
namespace ET.OpenWC3.Game;

/// <summary>Unholy Aura（AUau）：范围内提高移动速度与生命回复。</summary>

public sealed class RuntimeUnholyAuraAbility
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
    public RuntimeUnholyAuraAbility(War3ObjectData objects) { Objects = objects; }
    public float MoveSpeedFactor => GetLevelFloat("DataA", 0, 0f);
    public float LifeRegeneration => GetLevelFloat("DataB", 0, 0f);
    public bool PercentLifeRegeneration => GetLevelInt("DataC", 0, 0) != 0;



}


public sealed class RuntimeUnholyAuraBuff(float moveSpeedFactor,
    float lifeRegeneration,bool percentLifeRegeneration) : AuraBuff
{
    internal float InitialMoveSpeedFactor=>moveSpeedFactor;
    internal float InitialLifeRegeneration=>lifeRegeneration;
    internal bool PercentLifeRegeneration=>percentLifeRegeneration;
    internal float Remaining
    {
        get => UnholyAuraSystem.Remaining(this);
        set => UnholyAuraSystem.SetRemaining(this,value);
    }
    public override string Name=>ObjectData?.GetString(
        "Bufftip","Unholy Aura")??"Unholy Aura";
    public float MoveSpeedFactor=>UnholyAuraSystem.MoveSpeedFactor(this);
    public float LifeRegeneration=>UnholyAuraSystem.LifeRegeneration(this);

    protected override void OnBuffAdd()=>UnholyAuraSystem.OnBuffAdd(this);

    internal void RefreshModifiers()=>UnholyAuraSystem.RefreshModifiers(this);

    public bool RefreshFrom(RuntimeUnholyAuraAbility aura,int level)=>
        UnholyAuraSystem.RefreshFrom(this,aura,level);

    protected override void OnBuffRemove()=>UnholyAuraSystem.OnBuffRemove(this);
}
