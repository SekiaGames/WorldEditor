namespace ET.OpenWC3;



public sealed partial class CAbilityAttack
{
    internal static void ConfigureTargetRequest(COrderTarget command, bool automatic, bool allowChase)
        => command.ConfigureTargetRequest(automatic, allowChase);
    internal static bool IsAutomaticTargetRequest(COrderTarget command) => command.TargetAutomatic;
    internal static bool AllowsTargetChase(COrderTarget command) => command.AllowsChase();
    internal void BindTargetRequest(COrderTarget command) => command.BindTargetRequest(this);
    internal void UnbindTargetRequest(COrderTarget command) => command.UnbindTargetRequest(this);
}
