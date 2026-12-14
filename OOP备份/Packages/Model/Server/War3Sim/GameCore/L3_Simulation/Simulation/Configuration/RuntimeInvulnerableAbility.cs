namespace ET.OpenWC3.Game;

public sealed class RuntimeInvulnerableAbility : Ability
{





    public override bool CheckCanUse(UnitLegacy target,Vec2 point)=>false;
}
