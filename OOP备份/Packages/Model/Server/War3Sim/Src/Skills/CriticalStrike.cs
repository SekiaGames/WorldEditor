namespace ET.OpenWC3;

public sealed class CriticalStrike : Ability
{
    public int AttackEffectPriority => 0xb;
    public bool StopsAttackEffectSelection => false;


    public CriticalStrike()
    {
        OrderId = "criticalstrike";
        Learnable = true;
        MaxLevel = 3;
        Level = 0;
    }
}
