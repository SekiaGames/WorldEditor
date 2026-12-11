﻿namespace ET.OpenWC3.Game;

/// <summary>AIxm / CAbilityAttributeMod: permanent self-attributes, distinct from Aamk's removable bonuses.</summary>


public sealed class RuntimePermanentAttributeAbility : Ability
{
    public override AbilityTargetMode TargetMode=>AbilityTargetMode.None;
    public override bool CheckCanTarget(UnitLegacy target,Vec2 point)
        =>Owner?.IsHero==true&&Owner.GetAbility<Hero>()!=null
            &&(target==null||ReferenceEquals(target,Owner));
    public override bool CheckCanUse(UnitLegacy target,Vec2 point)
        =>Owner?.Alive==true&&base.CheckCanUse(target,point);
    public override void OnEffect(UnitLegacy target,Vec2 point)
    {
        if(Owner?.Alive!=true||!Owner.IsHero||Owner.GetAbility<Hero>() is not {} hero)return;
        // 53f710 truncates FloatMini values to signed integers. 52fe30 uses
        // the caster's Hero cache (+1f0), then 509f90/50a010/50a080 add to
        // agility/intelligence/strength. Negative deltas are not clamped.
        hero.Agi.Base=unchecked(hero.Agi.Base+(int)GetLevelFloat("DataA"));
        hero.Int.Base=unchecked(hero.Int.Base+(int)GetLevelFloat("DataB"));
        hero.Str.Base=unchecked(hero.Str.Base+(int)GetLevelFloat("DataC"));
        hero.Recalculate();
    }
}
