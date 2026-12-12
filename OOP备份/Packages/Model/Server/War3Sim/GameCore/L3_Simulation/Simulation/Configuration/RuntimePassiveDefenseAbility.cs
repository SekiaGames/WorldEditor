using System;

namespace ET.OpenWC3.Game;

public sealed class RuntimePassiveDefenseAbility : Ability
{
    public RuntimePassiveDefenseAbility() { _incomingDamagePriority = 6; }

    public override void ModifyIncomingDamage(ref DamageData d)
    {
        float piercing = Math.Max(0, GetLevelFloat("DataA", 0, 1));
        float spell = Math.Max(0, GetLevelFloat("DataE", 0, 1));
        d.DamageMultiplier *= d.AttackType switch
        {
            AttackType.Pierce => piercing,
            AttackType.Spells or AttackType.Magic => spell,
            _ => 1f,
        };
    }
}
