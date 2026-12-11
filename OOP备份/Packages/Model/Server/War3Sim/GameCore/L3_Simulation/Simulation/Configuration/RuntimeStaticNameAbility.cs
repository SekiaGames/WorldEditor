namespace ET.OpenWC3;



public sealed class RuntimeStaticNameAbility(string name, AbilityTargetMode mode) : Ability
{
    public override string Name => name;
    public override AbilityTargetMode TargetMode => mode;
}
