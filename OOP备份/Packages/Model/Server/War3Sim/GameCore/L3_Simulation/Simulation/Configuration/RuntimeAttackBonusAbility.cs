using System;

namespace ET.OpenWC3.Game;

public sealed class RuntimeAttackBonusAbility : AuraAbility
{
    public float DamageBonus => GetLevelFloat("DataA", 0, 0f);
    public override bool CheckCanUse(UnitLegacy target, Vec2 point) => false;
}

public sealed class RuntimeAttackBonusAuraBuff : AuraBuff
{
    readonly float _value;
    float _applied;
    public RuntimeAttackBonusAuraBuff(float value) => _value = value;
    public override string Name => ObjectData?.GetString("Bufftip", "Attack Bonus") ?? "Attack Bonus";
    public float AttackBonus => _value;

    protected override void OnBuffAdd() { _applied = _value; Owner.DamageBonus += _applied; }
    protected override void OnBuffRemove() { Owner.DamageBonus -= _applied; _applied = 0; }
}
