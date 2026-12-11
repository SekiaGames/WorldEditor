﻿using System;
using System.Collections.Generic;
namespace ET.OpenWC3.Game;

/// <summary>CAbilityRevenge (Arng): explode the caster, then apply two damage rings.</summary>


public sealed class RuntimeRevengeAbility : Ability
{
    public override AbilityTargetMode TargetMode=>AbilityTargetMode.None;

    // 4e6350: normal spell admission, then owner +5c bit100 rejection.
    public override bool CheckCanTarget(UnitLegacy target,Vec2 point)=>target==null
        &&Owner!=null&&!Owner.NativeDeadOrRemoved100;

    public override void OnEffect(UnitLegacy target,Vec2 point)
    {
        if(Owner?.World==null||Owner.NativeDeadOrRemoved100)return;
        UnitLegacy caster=Owner;
        World world=caster.World;
        Vec2 center=caster.Pos;
        // 4ef7a0 -> 631950: set +5c bit2000 BEFORE the +124 zero-life
        // setter. Self death is not damage; the area packet follows its death
        // observers. Retain the pre-death center even if a callback moves it.
        caster.Death.Explodes=true;
        caster.Life=0;
        caster.Death.ResolveLifeDepleted(null);

        // 631b56: fixed rings (100,500)/(200,100), mask 15a, Enhanced,
        // spell attack type. No alliance restriction: friendly ground units
        // are candidates too. Native ring containment includes collision size.
        TargetFlags targets=NativeTargetMask.Decode(0x15a)|TargetFlags.Alive;
        List<UnitLegacy> outer=world.RentSpellTargetsInRange(caster,center,200,targets,ignoreVisibility:true);
        try
        {
            List<UnitLegacy> inner=world.RentSpellTargetsInRange(caster,center,100,targets,ignoreVisibility:true);
            try
            {
                var fullDamage=new HashSet<UnitLegacy>(inner);
                Action damageDestructables=world.SceneJass?.PrepareDestructableDamageRings(center,100,500,200,100,targets);
                foreach(UnitLegacy victim in outer)
                {
                    if(!victim.Alive||victim.Removed)continue;
                    victim.TakeDamage(new DamageData
                    {
                        Source=caster,Amount=fullDamage.Contains(victim)?500:100,
                        AttackType=AttackType.Spells,DamageType=DamageType.Enhanced,
                        SuppressAttackReaction=true,SuppressHelpReaction=true,
                    });
                }
                damageDestructables?.Invoke();
            }
            finally {world.ReturnUnitList(inner);}
        }
        finally {world.ReturnUnitList(outer);}
    }
}
