using System;
using System.Linq;
namespace ET.OpenWC3.Game;


public sealed partial class JassGameNatives
{
    PermanentItemEffectResult ApplyItemProgressEffect(string code,
        in PermanentItemEffectContext context)
    {
        var unit = context.unit;
        var hero = context.hero;
        var a = context.a;
        switch (code)
        {
            case "AIEM":
                if (hero == null) return PermanentItemEffectResult.Rejected;
                hero.AddXp(Math.Max(0, a));
                return PermanentItemEffectResult.Handled;
            case "ARET":
                if (hero == null) return PermanentItemEffectResult.Rejected;
                int refunded = 0;
                foreach (Ability learned in unit.Abilities
                    .Where(ability => ability.Learnable && ability.Level > 0).ToArray())
                {
                    refunded += learned.Level;
                    learned.SetLevel(0, learned.MaxLevel);
                }
                hero.SkillPoints += refunded;
                return PermanentItemEffectResult.Handled;
            case "AILM":
                if (hero == null) return PermanentItemEffectResult.Rejected;
                int before = hero.HeroLevel;
                int next = Math.Clamp(before + Math.Max(0, a), 1, hero.MaximumLevel);
                if (next != before)
                {
                    hero.Xp = (World?.GameplayConfig ?? War3GameplayConfig.Default)
                        .XpToReach(next);
                    SetScriptHeroLevel(hero, next);
                    FireHeroLevel(hero, before, false);
                }
                return PermanentItemEffectResult.Handled;
            default:
                return PermanentItemEffectResult.Unmatched;
        }
    }
}