using System;

namespace ET.OpenWC3.Game;

public sealed class RuntimeAttackSpeedBonusAbility : AuraAbility
{
    internal TargetFlags AllowedTargets
    {
        get => (TargetFlags)(Member.Entity is { } member ? member.AuraTargets : _allowedTargetsFallback);
        set { if (Member.Entity is { } member) member.AuraTargets = (int)value; else _allowedTargetsFallback = (int)value; }
    }
    int _allowedTargetsFallback;
    public float AttackSpeedFactor => GetLevelFloat("DataA", 0, 0f);
    public override bool CheckCanUse(UnitLegacy target, Vec2 point) => false;
}

public sealed class RuntimeAttackSpeedBonusAuraBuff : AuraBuff
{
    readonly float _value;
    float _applied;
    public RuntimeAttackSpeedBonusAuraBuff(float value) => _value = value;
    public override string Name => ObjectData?.GetString("Bufftip", "Attack Speed Bonus") ?? "Attack Speed Bonus";
    protected override void OnBuffAdd() { _applied = _value; Owner.AttackSpeedBonusPct += _applied; }
    protected override void OnBuffRemove() { Owner.AttackSpeedBonusPct -= _applied; _applied = 0; }
}
