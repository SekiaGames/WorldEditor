﻿using System.Linq;
namespace ET.OpenWC3.Game;


public sealed partial class JassGameNatives
{
    PermanentItemEffectResult ApplyItemWorldEffect(string code,
        in PermanentItemEffectContext context)
    {
        var unit = context.unit;
        var target = context.target;
        var point = context.point;
        var data = context.data;
        var a = context.a;
        switch (code)
        {
            case "AIMO":
            {
                string lureId = RuntimeAbilityNumbers.ReadString(data, "UnitID", 1);
                if (lureId.Length > 4) lureId = lureId[..4];
                if (unit?.World == null || lureId.Length != 4)
                    return PermanentItemEffectResult.Handled;
                Vec2 lurePos = target?.Pos ?? (point.X == 0 && point.Y == 0 ? unit.Pos : point);
                var lure = UnitFactory.Create(Objects, lureId, unit.Team, lurePos, unit.Facing, bind: World.BindCreatedUnit);
                if (lure == null) return PermanentItemEffectResult.Handled;
                lure.PlayerId = unit.PlayerId;
                RuntimeAbilityFactory.ApplyTimedLife(Objects, lure, "BTLF",
                    RuntimeAbilityNumbers.ReadFloat(data, "Dur", 1, 0));
                lure.AddAbility(new RuntimeMonsterLureAbility(a,
                    RuntimeAbilityNumbers.ReadFloat(data, "DataB", 1, 0),
                    RuntimeAbilityNumbers.ReadFloat(data, "DataC", 1, 0),
                    RuntimeAbilityNumbers.ReadFloat(data, "Area", 1, 0)));
                unit.World.Spawn(lure);
                return PermanentItemEffectResult.Handled;
            }
            case "AILP":
            {
                if (target == null) return PermanentItemEffectResult.Handled;
                foreach (Buff buff in target.Abilities.Snapshot().OfType<Buff>()
                            .Where(b => b.AutoDispel && b.Magic).ToArray())
                    target.RemoveAbility(buff);
                return PermanentItemEffectResult.Handled;
            }
            case "AISP":
            {
                UnitLegacy recipient = target ?? unit;
                if (recipient == null) return PermanentItemEffectResult.Handled;
                string buffId = RuntimeAbilityNumbers.ReadString(data, "BuffID", 1);
                if (buffId.Length > 4) buffId = buffId[..4];
                foreach (var old in recipient.Abilities.OfType<RuntimeItemAreaBuff>()
                    .Where(buff => buff.Kind == RuntimeItemAreaBuffKind.MoveSpeed).ToArray())
                    recipient.RemoveAbility(old);
                var speedBuff = new RuntimeItemAreaBuff(RuntimeItemAreaBuffKind.MoveSpeed,
                    RuntimeAbilityNumbers.ReadFloat(data, "DataA", 1, 0));
                if (Objects?.GetBuff(buffId) is BuffTypeData buffData)
                    speedBuff.BindBuffObjectData(buffId, buffData, 1, unit);
                speedBuff.Caster = unit;
                speedBuff.Duration = RuntimeAbilityNumbers.ReadFloat(data,
                    recipient.IsHero ? "HeroDur" : "Dur", 1,
                    RuntimeAbilityNumbers.ReadFloat(data, "Dur", 1, 0));
                speedBuff.Permanent = speedBuff.Duration <= 0;
                recipient.AddAbility(speedBuff);
                return PermanentItemEffectResult.Handled;
            }
            default:
                return PermanentItemEffectResult.Unmatched;
        }
    }
}