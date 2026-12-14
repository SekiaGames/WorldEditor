namespace ET.OpenWC3.Game;

public sealed class RuntimeMaxManaBonusAbility : Ability
{
    public override void OnAdd()=>this.Refresh();
    public override void OnLevelUp()=>this.Refresh();
    public override void OnLevelDown()=>this.Refresh();
    public override bool CheckCanUse(UnitLegacy target,Vec2 point)=>false;
}
