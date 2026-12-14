namespace ET.OpenWC3;

public sealed class Evasion : Ability
{

    public Evasion()
    {
        OrderId = "evasion";
        Learnable = true;
        MaxLevel = 3;
        Level = 0;
        _isPassiveOverride = true;
    }
}
