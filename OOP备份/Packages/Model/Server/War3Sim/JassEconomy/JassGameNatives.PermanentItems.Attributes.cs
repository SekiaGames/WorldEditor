using System;
namespace ET.OpenWC3.Game;


public sealed partial class JassGameNatives
{
    PermanentItemEffectResult ApplyItemAttributeEffect(string code,
        in PermanentItemEffectContext context)
    {
        var hero = context.hero;
        var a = context.a;
        var b = context.b;
        var c = context.c;
        switch (code)
        {
            case "AIAB":
                if (hero == null) return PermanentItemEffectResult.Rejected;
                hero.Agi.Base += Math.Max(0, a);
                return PermanentItemEffectResult.Handled;
            case "AISM":
                if (hero == null) return PermanentItemEffectResult.Rejected;
                hero.Str.Base += Math.Max(0, c != 0 ? c : a);
                return PermanentItemEffectResult.Handled;
            case "AIIM":
                if (hero == null) return PermanentItemEffectResult.Rejected;
                hero.Int.Base += Math.Max(0, b != 0 ? b : a);
                return PermanentItemEffectResult.Handled;
            case "AIXM":
                if (hero == null) return PermanentItemEffectResult.Rejected;
                hero.Agi.Base = unchecked(hero.Agi.Base + a);
                hero.Int.Base = unchecked(hero.Int.Base + b);
                hero.Str.Base = unchecked(hero.Str.Base + c);
                return PermanentItemEffectResult.Handled;
            case "AISR":
                if (hero == null) return PermanentItemEffectResult.Rejected;
                hero.Agi.Base += Math.Max(0, a);
                hero.Int.Base += Math.Max(0, b);
                hero.Str.Base += Math.Max(0, c);
                return PermanentItemEffectResult.Handled;
            case "AIXS":
                if (hero == null) return PermanentItemEffectResult.Rejected;
                hero.Agi.Base += a;
                hero.Int.Base += b;
                hero.Str.Base += a;
                return PermanentItemEffectResult.Handled;
            case "AIIM2":
                if (hero == null) return PermanentItemEffectResult.Rejected;
                hero.Int.Base += a;
                return PermanentItemEffectResult.Handled;
            case "AISM2":
                if (hero == null) return PermanentItemEffectResult.Rejected;
                hero.Str.Base += a;
                return PermanentItemEffectResult.Handled;
            case "AIAM":
                if (hero == null) return PermanentItemEffectResult.Rejected;
                hero.Agi.Base += Math.Max(0, a);
                return PermanentItemEffectResult.Handled;
            case "AISB":
                if (hero == null) return PermanentItemEffectResult.Rejected;
                hero.Agi.Base += a;
                return PermanentItemEffectResult.Handled;
            case "AIMS":
                if (hero == null) return PermanentItemEffectResult.Rejected;
                hero.Agi.Base += c != 0 ? c : a;
                return PermanentItemEffectResult.Handled;
            case "AIMM":
            case "AIMR":
                if (hero == null) return PermanentItemEffectResult.Rejected;
                hero.Agi.Base += a;
                return PermanentItemEffectResult.Handled;
            default:
                return PermanentItemEffectResult.Unmatched;
        }
    }
}