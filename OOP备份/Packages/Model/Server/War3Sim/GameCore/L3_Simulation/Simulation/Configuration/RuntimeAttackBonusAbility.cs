using System;

namespace ET.OpenWC3.Game;

public sealed class RuntimeAttackBonusAbility : AuraAbility
{
    public override void OnAdd()=>this.SyncAbilityNumbers();
    public override void OnLevelUp()=>this.SyncAbilityNumbers();
    public override void OnLevelDown()=>this.SyncAbilityNumbers();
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
    public float DamageBonus => GetLevelFloat("DataA", 0, 0f);
    public override bool CheckCanUse(UnitLegacy target, Vec2 point) => false;
}

public sealed class RuntimeAttackBonusAuraBuff : AuraBuff
{
    readonly float _value;
    public RuntimeAttackBonusAuraBuff(float value) => _value = value;
    public override string Name => ObjectData?.GetString("Bufftip", "Attack Bonus") ?? "Attack Bonus";
    public float AttackBonus => _value;

    protected override void OnBuffAdd()=>AuraFlatBonusSystem.OnBuffAdd(this);
    protected override void OnBuffRemove()=>AuraFlatBonusSystem.OnBuffRemove(this);
}
