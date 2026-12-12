namespace ET.OpenWC3;

public sealed class CriticalStrike : Ability
{
    public int AttackEffectPriority => 0xb;
    public bool StopsAttackEffectSelection => false;

    public override bool IsPassive => true;

    public override string Name => "致命一击";

    public CriticalStrike()
    {
        OrderId = "criticalstrike";
        Learnable = true;
        MaxLevel = 3;
        Level = 0;
    }
}
