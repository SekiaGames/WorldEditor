using System;

namespace ET.OpenWC3.Game;

public sealed class RuntimeDefenseBonusAbility : AuraAbility
{
    public float ArmorBonus => GetLevelFloat("DataA", 0, 0f);
    public override bool CheckCanUse(UnitLegacy target, Vec2 point) => false;
}

public sealed class RuntimeDefenseBonusAuraBuff : AuraBuff
{
    readonly float _value;
    public RuntimeDefenseBonusAuraBuff(float value) => _value = value;
    public override string Name => ObjectData?.GetString("Bufftip", "Defense Bonus") ?? "Defense Bonus";

    public float ArmorBonus=>_value;
    protected override void OnBuffAdd()=>AuraFlatBonusSystem.OnBuffAdd(this);
    protected override void OnBuffRemove()=>AuraFlatBonusSystem.OnBuffRemove(this);
}
