namespace ET.OpenWC3;

public sealed class Evasion : Ability
{
    public override string Name => "闪避";

    public Evasion()
    {
        OrderId = "evasion";
        Learnable = true;
        MaxLevel = 3;
        Level = 0;
        _isPassiveOverride = true;
    }
}
