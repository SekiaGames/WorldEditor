using System;
namespace ET.OpenWC3.Game;

/// <summary>
/// CAbilityThornyShield（AUts）：DataA 返还近战Normal伤害，DataB 修改承伤，
/// DataC 提供常驻护甲。
/// </summary>


public sealed class RuntimeSpikedCarapaceAbility : Ability
{
    public override AbilityTargetMode TargetMode=>AbilityTargetMode.None;
    public float ReturnedDamageFactor { get; private set; }
    public float ReceivedDamageFactor { get; private set; }
    public float DefenseBonus { get; private set; }

    public void RefreshSpikedCarapaceData()
    {
        int level=Math.Max(1,Level);
        ReturnedDamageFactor=RuntimeAbilityNumbers.ReadFloat(
            ObjectData,"DataA",level,0);
        ReceivedDamageFactor=RuntimeAbilityNumbers.ReadFloat(
            ObjectData,"DataB",level,1);
        DefenseBonus=RuntimeAbilityNumbers.ReadFloat(
            ObjectData,"DataC",level,0);
        ApplyArmor();
    }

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
