﻿using System;
namespace ET.OpenWC3.Game;

/// <summary>
/// Defense Bonus（AIde）：范围内的友军单位获得固定护甲增量。
/// 原实现只加光环拥有者自己(Owner.ArmorBonus += ...)，无范围效果。
/// </summary>


public sealed class RuntimeDefenseBonusAbility : AuraAbility
{
    TargetFlags _allowedTargets;
    public float ArmorBonus { get; private set; }
    public override bool CheckCanUse(UnitLegacy target,Vec2 point)=>false;

    // 与另两个英雄光环保持一致的公开刷新入口(RuntimeAbilityFactory 调用)。
    public void RefreshDefenseBonus()
    {
        int level=Math.Max(1,Level);
        ArmorBonus=RuntimeAbilityNumbers.ReadFloat(ObjectData,"DataA",level,0);
        Radius=Math.Max(0,RuntimeAbilityNumbers.ReadFloat(
            ObjectData,"Area",level,ConfiguredAreaOfEffect));
        _allowedTargets=RuntimeConfigCache.ReadTargets(
            RuntimeAbilityNumbers.ReadTargetRules(ObjectData,level));
        if(_allowedTargets==TargetFlags.None)
            _allowedTargets=TargetFlags.Ground|TargetFlags.Air|TargetFlags.Ally|TargetFlags.Player|TargetFlags.Self
                |TargetFlags.Alive|TargetFlags.Vulnerable;
    }

    protected override bool CanAffect(UnitLegacy target)
        =>!IsDisabled&&target!=null&&target.CanBeTargetedBy(Owner,_allowedTargets,useHeroSpellRules:true)
            &&CanAffectExotic(target,Owner.World);

    protected override AuraBuff CreateBuff(UnitLegacy source,UnitLegacy target,int level)=>
        new RuntimeDefenseBonusAuraBuff(ArmorBonus){Source=source};

    public override void OnAdd()=>RefreshDefenseBonus();
    public override void OnSpawn()=>RefreshDefenseBonus();
    public override void OnLevelUp()=>RefreshDefenseBonus();
    public override void OnLevelDown()=>RefreshDefenseBonus();
}

/// <summary>AIde 的光环 Buff：按等级增量加护甲。</summary>


public sealed class RuntimeDefenseBonusAuraBuff : AuraBuff
{
    readonly float _value;
    float _applied;
    public RuntimeDefenseBonusAuraBuff(float value)=>_value=value;
    public override string Name=>ObjectData?.GetString("Bufftip","Defense Bonus")??"Defense Bonus";

    protected override void OnBuffAdd(){ _applied=_value; Owner.ArmorBonus+=_applied; }
    protected override void OnBuffRemove(){ Owner.ArmorBonus-=_applied; _applied=0; }
}
