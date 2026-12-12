﻿using System;
using System.Linq;
namespace ET.OpenWC3.Game;

/// <summary>
/// CAbilityNeutralRegen（ANre）：为范围内非机械单位挂载 ANrl/ANrm。
/// 两者都按目标最大生命/法力计算，而不是普通法术书或固定值光环。
/// </summary>


public sealed class RuntimeNeutralRegenAbility : AuraAbility

{
    internal War3ObjectData Objects;
    public RuntimeNeutralRegenAbility(War3ObjectData objects) { Objects = objects; _isPassiveOverride = true; }
    internal TargetFlags AllowedTargets;
    public override bool CheckCanTarget(UnitLegacy target,Vec2 point)=>false;
    public float LifeRegenerationFactor { get; internal set; }
    public float ManaRegenerationFactor { get; internal set; }

    public override void OnLevelUp()=>this.RefreshNeutralRegenData();
    public override void OnLevelDown()=>this.RefreshNeutralRegenData();

    protected override bool CanAffect(UnitLegacy target)=>!IsDisabled
        &&target.CanBeTargetedBy(Owner,AllowedTargets,useHeroSpellRules:true);

    protected override AuraBuff FindExistingBuff(UnitLegacy target)=>
        target.Abilities.Items.OfType<RuntimeNeutralRegenBuff>().FirstOrDefault();

    protected override bool RefreshExistingBuff(AuraBuff buff,int level)
    {
        ((RuntimeNeutralRegenBuff)buff).RefreshFrom(this,level);
        return true;
    }

}

/// <summary>ANrl 与 ANrm 的成对实现；离开来源后由 AuraBuff 负责移除。</summary>

public sealed class RuntimeNeutralRegenBuff(
    float lifeRegenerationFactor,float manaRegenerationFactor) : AuraBuff
{
    float _lifeFactor=lifeRegenerationFactor;
    float _manaFactor=manaRegenerationFactor;
    float _appliedLife;
    float _appliedMana;

    public override string Name=>ObjectData?.GetString("Name","Neutral Regeneration")
        ??"Neutral Regeneration";
    /// <summary>实际挂载的 buff 物编(ANrl/ANrm); 表现层按它的 Targetart 生成回复特效。</summary>
    public string BuffRawcode { get; set; } = "";

    protected override void OnBuffAdd()=>RefreshRegeneration();

    void RefreshRegeneration()
    {
        // Game.dll 53fe90 sets the percentage flag for both attached abilities.
        float life=Owner.MaxLife*_lifeFactor;
        float mana=Owner.MaxMana*_manaFactor;
        Owner.AlwaysLifeRegenBonus+=life-_appliedLife;
        Owner.ManaRegen+=mana-_appliedMana;
        _appliedLife=life;_appliedMana=mana;
    }

    public void RefreshFrom(RuntimeNeutralRegenAbility aura,int level)
    {
        _lifeFactor=aura.LifeRegenerationFactor;
        _manaFactor=aura.ManaRegenerationFactor;
        Source=aura.Owner;Caster=aura.Owner;SourceAura=aura;SourceAbility=aura;
        AuraLevel=level;
        Refresh();
        RefreshRegeneration();
    }

    public override void OnTick(float dt)
    {
        // Native maximum-life/mana notifications rebuild the modifier. Polling
        // also covers changes from hero stats, items and upgrades.
        RefreshRegeneration();
        base.OnTick(dt);
    }

    protected override void OnBuffRemove()
    {
        Owner.AlwaysLifeRegenBonus-=_appliedLife;
        Owner.ManaRegen-=_appliedMana;
        _appliedLife=0;_appliedMana=0;
    }
}
