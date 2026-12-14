using System;
namespace ET.OpenWC3.Game;

/// <summary>Afra/Afrb: frost applied by ordinary weapon hits, not ACbf's spell cone.</summary>


public sealed class RuntimeFrostAttackAbility(War3ObjectData objects) : Ability
{
    public int AttackEffectPriority=>0x19;
    public override string Name=>ObjectData?.GetString("Name",Rawcode)??Rawcode;
    public override bool IsPassive=>true;
    public override AbilityTargetMode TargetMode=>AbilityTargetMode.None;
    public float NormalDuration=>FrostAttackSystem.NormalDuration(this);
    public float HeroDuration=>FrostAttackSystem.HeroDuration(this);
    public string FrostBuffRawcode=>FrostAttackSystem.BuffRawcode(this);

    public void PrepareAttack(UnitLegacy target)=>
        FrostAttackSystem.PrepareAttack(this,target,objects);
}
