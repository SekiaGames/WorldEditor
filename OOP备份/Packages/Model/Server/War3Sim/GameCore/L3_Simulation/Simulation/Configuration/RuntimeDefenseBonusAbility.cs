using System;

namespace ET.OpenWC3.Game;

public sealed class RuntimeDefenseBonusAbility : AuraAbility
{
    internal TargetFlags AllowedTargets
    {
        get => (TargetFlags)(Member.Entity is { } member ? member.AuraTargets : _allowedTargetsFallback);
        set { if (Member.Entity is { } member) member.AuraTargets = (int)value; else _allowedTargetsFallback = (int)value; }
    }
    int _allowedTargetsFallback;
    public float ArmorBonus => GetLevelFloat("DataA", 0, 0f);
    public override bool CheckCanUse(UnitLegacy target, Vec2 point) => false;
}

public sealed class RuntimeDefenseBonusAuraBuff : AuraBuff
{
    readonly float _value;
    float _applied;
    public RuntimeDefenseBonusAuraBuff(float value) => _value = value;
    public override string Name => ObjectData?.GetString("Bufftip", "Defense Bonus") ?? "Defense Bonus";

    protected override void OnBuffAdd() { _applied = _value; Owner.ArmorBonus += _applied; }
    protected override void OnBuffRemove() { Owner.ArmorBonus -= _applied; _applied = 0; }
}
