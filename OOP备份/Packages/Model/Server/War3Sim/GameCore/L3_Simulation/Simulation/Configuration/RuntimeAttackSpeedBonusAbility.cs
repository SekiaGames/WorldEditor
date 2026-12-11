﻿using System;
namespace ET.OpenWC3.Game;

/// <summary>Attack Speed Bonus（AIas）：范围内的友军获得攻击速度倍率增量。
/// 原实现只加光环拥有者自己，无范围效果。</summary>


public sealed class RuntimeAttackSpeedBonusAbility : AuraAbility
{
    TargetFlags _allowedTargets;
    public float AttackSpeedFactor { get; private set; }
    public override bool CheckCanUse(UnitLegacy target,Vec2 point)=>false;

    // 由 RuntimeAbilityFactory 在构造后统一初始化数值/半径/作用目标。
    public void RefreshAttackSpeedBonus()
    {
        int level=Math.Max(1,Level);
        AttackSpeedFactor=RuntimeAbilityNumbers.ReadFloat(ObjectData,"DataA",level,0);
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
        new RuntimeAttackSpeedBonusAuraBuff(AttackSpeedFactor){Source=source};

    public override void OnAdd()=>RefreshAttackSpeedBonus();
    public override void OnSpawn()=>RefreshAttackSpeedBonus();
    public override void OnLevelUp()=>RefreshAttackSpeedBonus();
    public override void OnLevelDown()=>RefreshAttackSpeedBonus();
}

/// <summary>AIas 的光环 Buff：按等级增量加攻击速度倍率。</summary>


public sealed class RuntimeAttackSpeedBonusAuraBuff : AuraBuff
{
    readonly float _value;
    float _applied;
    public RuntimeAttackSpeedBonusAuraBuff(float value)=>_value=value;
    public override string Name=>ObjectData?.GetString("Bufftip","Attack Speed Bonus")
        ??"Attack Speed Bonus";
    protected override void OnBuffAdd(){ _applied=_value; Owner.AttackSpeedBonusPct+=_applied; }
    protected override void OnBuffRemove(){ Owner.AttackSpeedBonusPct-=_applied; _applied=0; }
}
