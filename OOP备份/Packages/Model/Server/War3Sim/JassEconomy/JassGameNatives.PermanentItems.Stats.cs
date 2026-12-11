using System;
namespace ET.OpenWC3.Game;


public sealed partial class JassGameNatives
{
    PermanentItemEffectResult ApplyItemStatEffect(string code,
        in PermanentItemEffectContext context)
    {
        var unit = context.unit;
        var a = context.a;
        switch (code)
        {
            case "AIAA":
                if (unit?.Stats == null) return PermanentItemEffectResult.Handled;
                unit.Stats.DamageBonus += Math.Max(0, a);
                return PermanentItemEffectResult.Handled;
            case "AIMI":
                if (unit == null) return PermanentItemEffectResult.Handled;
                unit.Stats.MaxLifeBonus += Math.Max(0, a);
                unit.Life = Math.Min(unit.MaxLife, unit.Life + Math.Max(0, a));
                return PermanentItemEffectResult.Handled;
            case "AISI":
                if (unit?.Stats == null) return PermanentItemEffectResult.Handled;
                unit.Stats.SightRadius += Math.Max(0, a);
                unit.Stats.SightRadiusNight += Math.Max(0, a);
                return PermanentItemEffectResult.Handled;
            default:
                return PermanentItemEffectResult.Unmatched;
        }
    }
}