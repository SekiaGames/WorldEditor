using System;
namespace ET.OpenWC3.Game;

/// <summary>
/// CAbilityThornyShield（AUts）：DataA 返还近战Normal伤害，DataB 修改承伤，
/// DataC 提供常驻护甲。
/// </summary>


public sealed class RuntimeSpikedCarapaceAbility : Ability
{
    internal void ApplyOnRemove()
    {
        SpikedCarapaceSystem.Clear(this);
    }

    internal void ApplyOnAdd()
    {
        ApplyArmor();
    }

    public override AbilityTargetMode TargetMode=>AbilityTargetMode.None;
    public float ReturnedDamageFactor=>GetLevelFloat("DataA",0,0);
    public float ReceivedDamageFactor=>GetLevelFloat("DataB",0,1);
    public float DefenseBonus=>GetLevelFloat("DataC",0,0);





    internal void ApplyArmor()=>SpikedCarapaceSystem.ApplyArmor(this);

}
