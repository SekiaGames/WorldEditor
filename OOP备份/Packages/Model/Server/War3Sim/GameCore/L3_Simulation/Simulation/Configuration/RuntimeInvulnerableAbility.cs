namespace ET.OpenWC3.Game;

public sealed class RuntimeInvulnerableAbility : Ability
{
    internal void ApplyOnAdd()
    {
        this.Refresh();
    }




    public override bool CheckCanUse(UnitLegacy target,Vec2 point)=>false;
}
