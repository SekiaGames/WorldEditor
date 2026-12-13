using System;
namespace ET.OpenWC3.Game;

/// <summary>
/// CAbilityThornyShield（AUts）：DataA 返还近战Normal伤害，DataB 修改承伤，
/// DataC 提供常驻护甲。
/// </summary>


public sealed class RuntimeSpikedCarapaceAbility : Ability
{
    public override AbilityTargetMode TargetMode=>AbilityTargetMode.None;
    public float ReturnedDamageFactor { get; internal set; }
    public float ReceivedDamageFactor { get; internal set; }
    public float DefenseBonus { get; internal set; }

    public void RefreshSpikedCarapaceData()=>SpikedCarapaceSystem.RefreshData(this);


    public override void OnAdd()
    {
        RefreshSpikedCarapaceData();
        ApplyArmor();
    }
    public override void OnRemove()=>SpikedCarapaceSystem.Clear(this);
    public override void OnLevelUp()=>RefreshSpikedCarapaceData();
    public override void OnLevelDown()=>RefreshSpikedCarapaceData();

    void ApplyArmor()=>SpikedCarapaceSystem.ApplyArmor(this);

}
