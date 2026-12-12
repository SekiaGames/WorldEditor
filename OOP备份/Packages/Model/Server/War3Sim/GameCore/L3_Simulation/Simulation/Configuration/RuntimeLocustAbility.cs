namespace ET.OpenWC3.Game;

/// <summary>Locust（Aloc）：从选择、目标与碰撞/寻路系统移除单位。</summary>


public sealed class RuntimeLocustAbility : Ability
{
    public override string Name=>ObjectData?.GetString("Name","Locust")??"Locust";
    public override bool CheckCanUse(UnitLegacy target,Vec2 point)=>false;
}
