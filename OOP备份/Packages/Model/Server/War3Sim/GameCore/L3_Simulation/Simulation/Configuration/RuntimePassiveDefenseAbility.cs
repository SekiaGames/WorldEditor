﻿using System;
namespace ET.OpenWC3.Game;



public sealed class RuntimePassiveDefenseAbility : Ability
{
    public RuntimePassiveDefenseAbility() { _incomingDamagePriority = 6;  }
    public float PiercingDamageFactor { get; private set; }
    public float SpellDamageFactor { get; private set; }

    public void RefreshPassiveDefenseData()
    {
        int level=Math.Max(1,Level);
        PiercingDamageFactor=Math.Max(0,RuntimeAbilityNumbers.ReadFloat(
            ObjectData,"DataA",level,1));
        SpellDamageFactor=Math.Max(0,RuntimeAbilityNumbers.ReadFloat(
            ObjectData,"DataE",level,1));
    }

    public override void OnLevelUp()=>RefreshPassiveDefenseData();
    public override void OnLevelDown()=>RefreshPassiveDefenseData();

    public override void ModifyIncomingDamage(ref DamageData d)
    {
        d.DamageMultiplier*=d.AttackType switch
        {
            AttackType.Pierce=>PiercingDamageFactor,
            AttackType.Spells or AttackType.Magic=>SpellDamageFactor,
            _=>1f,
        };
    }

}
