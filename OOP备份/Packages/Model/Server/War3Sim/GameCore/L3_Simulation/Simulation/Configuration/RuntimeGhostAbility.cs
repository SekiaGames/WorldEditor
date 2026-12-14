namespace ET.OpenWC3.Game;

/// <summary>Ghost（Aeth）：按 DataA/DataB 忽略单位和建筑碰撞。</summary>


public sealed class RuntimeGhostAbility : Ability
{
    internal void ApplyOnAdd()
    {
        this.RefreshGhostData();
    }




    public override AbilityTargetMode TargetMode=>AbilityTargetMode.None;
}
