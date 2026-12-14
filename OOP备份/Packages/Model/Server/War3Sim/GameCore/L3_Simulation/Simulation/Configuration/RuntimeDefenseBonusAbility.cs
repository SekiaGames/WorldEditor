using System;

namespace ET.OpenWC3.Game;

public sealed class RuntimeDefenseBonusAbility : AuraAbility
{
    public override float Radius=>Math.Max(0,GetLevelFloat("Area",0,ConfiguredAreaOfEffect));
    internal override TargetFlags AllowedTargets
    {
        get
        {
            TargetFlags targets=GetLevelTargets();
            return targets==TargetFlags.None
                ?TargetFlags.Ground|TargetFlags.Air|TargetFlags.Ally|TargetFlags.Player|TargetFlags.Self|TargetFlags.Alive|TargetFlags.Vulnerable
                :targets;
        }
    }
    public float ArmorBonus => GetLevelFloat("DataA", 0, 0f);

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
