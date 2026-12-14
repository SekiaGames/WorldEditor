namespace ET.OpenWC3.Game;

/// <summary>AIxm / CAbilityAttributeMod: permanent self-attributes, distinct from Aamk's removable bonuses.</summary>


public sealed class RuntimePermanentAttributeAbility : Ability
{
    public override AbilityTargetMode TargetMode=>AbilityTargetMode.None;

    public override bool CheckCanUse(UnitLegacy target,Vec2 point)
        =>Owner?.Alive==true&&base.CheckCanUse(target,point);


}
