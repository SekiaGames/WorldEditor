﻿using System;
using System.Linq;
namespace ET.OpenWC3.Game;

/// <summary>
/// CAbilityNeutralRegen（ANre）：为范围内非机械单位挂载 ANrl/ANrm。
/// 两者都按目标最大生命/法力计算，而不是普通法术书或固定值光环。
/// </summary>


public sealed class RuntimeNeutralRegenAbility : AuraAbility

{
    public override float Radius=>Math.Max(0,GetLevelFloat("Area",0,ConfiguredAreaOfEffect));
    internal override TargetFlags AllowedTargets
    {
        get
        {
            TargetFlags targets=GetLevelTargets();
            return targets==TargetFlags.None
                ?TargetFlags.Ground|TargetFlags.Air|TargetFlags.Organic|TargetFlags.Vulnerable|TargetFlags.Invulnerable
                :targets;
        }
    }
    internal War3ObjectData Objects;
    public RuntimeNeutralRegenAbility(War3ObjectData objects) { Objects = objects; _isPassiveOverride = true; }
    public override bool CheckCanTarget(UnitLegacy target,Vec2 point)=>false;
    public float LifeRegenerationFactor => GetLevelFloat("DataA", 0, 0f);
    public float ManaRegenerationFactor => GetLevelFloat("DataB", 0, 0f);





}

/// <summary>ANrl 与 ANrm 的成对实现；离开来源后由 AuraBuff 负责移除。</summary>

public sealed class RuntimeNeutralRegenBuff(
    float lifeRegenerationFactor,float manaRegenerationFactor) : AuraBuff
{
    internal float InitialLifeFactor=>lifeRegenerationFactor;
    internal float InitialManaFactor=>manaRegenerationFactor;

    public override string Name=>ObjectData?.GetString("Name","Neutral Regeneration")
        ??"Neutral Regeneration";
    public string BuffRawcode
    {
        get => NeutralRegenSystem.BuffRawcode(this);
        set => NeutralRegenSystem.SetBuffRawcode(this,value);
    }

    protected override void OnBuffAdd()=>NeutralRegenSystem.OnBuffAdd(this);

    internal void RefreshRegeneration()=>NeutralRegenSystem.RefreshRegeneration(this);

    public void RefreshFrom(RuntimeNeutralRegenAbility aura,int level)=>
        NeutralRegenSystem.RefreshFrom(this,aura,level);

    protected override void OnBuffRemove()=>NeutralRegenSystem.OnBuffRemove(this);
}
