﻿using System;
namespace ET.OpenWC3.Game;

/// <summary>
/// Attack Bonus（AIat）：范围内的友军单位获得固定攻击力增量。
/// 原实现只给光环拥有者自己加(Owner.DamageBonus += ...)，完全没有范围效果，
/// 导致"英雄攻击光环对周围部队完全无效"。这里改为真正的光环：
/// 数值/半径/作用目标全部取自物编，作用关系走 CanBeTargetedBy 的同源判定。
/// </summary>


public sealed class RuntimeAttackBonusAbility : AuraAbility
{
    TargetFlags _allowedTargets;
    float _damageBonus;
    public float DamageBonus =>
        War3UnitBridge.ReadAbilityNumber(Owner, Rawcode, Level, "DataA") ?? _damageBonus;
    public override bool CheckCanUse(UnitLegacy target,Vec2 point)=>false;

    // 由 RuntimeAbilityFactory 在构造后统一初始化数值/半径/作用目标。
    public void RefreshAttackBonus()
    {
        int level=Math.Max(1,Level);
        _damageBonus=RuntimeAbilityNumbers.ReadFloat(ObjectData,"DataA",level,0);
        War3UnitBridge.WriteAbilityNumber(Owner, Rawcode, level, "DataA", _damageBonus);
        War3UnitBridge.WriteAbilityNumber(Owner, Rawcode, level, "Area",
            RuntimeAbilityNumbers.ReadFloat(ObjectData,"Area",level,ConfiguredAreaOfEffect));
        Radius=Math.Max(0,RuntimeAbilityNumbers.ReadFloat(
            ObjectData,"Area",level,ConfiguredAreaOfEffect));
        _allowedTargets=RuntimeConfigCache.ReadTargets(
            RuntimeAbilityNumbers.ReadTargetRules(ObjectData,level));
        // 物编未声明作用目标时按原版取"有生命的地/空友军"，绝不含敌人。
        if(_allowedTargets==TargetFlags.None)
            _allowedTargets=TargetFlags.Ground|TargetFlags.Air|TargetFlags.Ally|TargetFlags.Player|TargetFlags.Self
                |TargetFlags.Alive|TargetFlags.Vulnerable;
    }

    // 英雄三项光环物编通常不写作用关系(只有 Area/DataA)，此时按"只对友军"处理；
    // 若物编显式声明了 Enemy 关系(例如被复用的减速类光环)，则尊重物编。
    protected override bool CanAffect(UnitLegacy target)
        =>!IsDisabled&&target!=null&&target.CanBeTargetedBy(Owner,_allowedTargets,useHeroSpellRules:true)
            &&CanAffectExotic(target,Owner.World);

    protected override AuraBuff CreateBuff(UnitLegacy source,UnitLegacy target,int level)=>
        new RuntimeAttackBonusAuraBuff(DamageBonus){Source=source};

    public override void OnAdd()=>RefreshAttackBonus();
    public override void OnSpawn()=>RefreshAttackBonus();
    public override void OnLevelUp()=>RefreshAttackBonus();
    public override void OnLevelDown()=>RefreshAttackBonus();
}

/// <summary>AIat 的光环 Buff：挂到受影响单位身上，按等级增量加攻。</summary>


public sealed class RuntimeAttackBonusAuraBuff : AuraBuff
{
    readonly float _value;
    float _applied;
    public RuntimeAttackBonusAuraBuff(float value)=>_value=value;
    public override string Name=>ObjectData?.GetString("Bufftip","Attack Bonus")??"Attack Bonus";
    public float AttackBonus=>_value;

    protected override void OnBuffAdd(){ _applied=_value; Owner.DamageBonus+=_applied; }
    protected override void OnBuffRemove(){ Owner.DamageBonus-=_applied; _applied=0; }
}
