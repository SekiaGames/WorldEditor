namespace ET.OpenWC3.Game;

/// <summary>Agho: native CAbilityGhost inherits permanent invisibility, unlike Aeth.</summary>


public sealed class RuntimeInvisibleGhostAbility : RuntimePermanentInvisibilityAbility
{
    public override AbilityTargetMode TargetMode=>AbilityTargetMode.None;
}
