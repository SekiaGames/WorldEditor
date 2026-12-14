namespace ET.OpenWC3.Game;

public sealed class RuntimeMaxLifeBonusAbility : Ability
{
    internal void ApplyOnAdd()
    {
        this.Refresh();
    }




    public override bool CheckCanUse(UnitLegacy target,Vec2 point)=>false;
}
