namespace ET.OpenWC3.Game;

/// <summary>Ghost（Aeth）：按 DataA/DataB 忽略单位和建筑碰撞。</summary>


public sealed class RuntimeGhostAbility : Ability
{
    public override void OnAdd()=>this.RefreshGhostData();
    public override void OnLevelUp()=>this.RefreshGhostData();
    public override void OnLevelDown()=>this.RefreshGhostData();
    public override AbilityTargetMode TargetMode=>AbilityTargetMode.None;
}
