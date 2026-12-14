using System;
namespace ET.OpenWC3.Game;

/// <summary>
/// CAbilityThornyShield（AUts）：DataA 返还近战Normal伤害，DataB 修改承伤，
/// DataC 提供常驻护甲。
/// </summary>


public sealed class RuntimeSpikedCarapaceAbility : Ability
{
    public override AbilityTargetMode TargetMode=>AbilityTargetMode.None;
    public float ReturnedDamageFactor=>GetLevelFloat("DataA",0,0);
    public float ReceivedDamageFactor=>GetLevelFloat("DataB",0,1);
    public float DefenseBonus=>GetLevelFloat("DataC",0,0);

    public override void OnAdd()=>ApplyArmor();
    public override void OnRemove()=>SpikedCarapaceSystem.Clear(this);
    public override void OnLevelUp()=>ApplyArmor();
    public override void OnLevelDown()=>ApplyArmor();

    void ApplyArmor()=>SpikedCarapaceSystem.ApplyArmor(this);

}
