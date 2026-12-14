namespace ET.OpenWC3;



public sealed class RuntimeStaticNameAbility(string name, AbilityTargetMode mode) : Ability
{
    public AbilityTargetMode ResolveTargetMode => mode;
    internal string StaticName => name;
}
