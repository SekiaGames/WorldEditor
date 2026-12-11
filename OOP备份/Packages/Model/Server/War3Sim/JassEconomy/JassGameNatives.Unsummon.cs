﻿using System;
using System.Collections.Generic;
namespace ET.OpenWC3.Game;


public sealed partial class JassGameNatives
{
    internal static (UnitLegacy Caster, Ability Ability) SelectUnsummonCaster(
        IEnumerable<UnitLegacy> actors, Func<UnitLegacy, Ability> lookup)
    {
        foreach (UnitLegacy actor in actors)
        {
            if (!actor.Alive || actor.Retired) continue;
            Ability ability = lookup(actor);
            if (ability != null && actor.RepulseGroup is 0 or 3 or 5 or 6)
                return (actor, ability);
        }
        return (default, default);
    }

    public void StartUnitUnsummon(UnitLegacy target)
    {
        if (target?.Alive != true || target.Removed
            || RuntimeUnsummonAbility.NativeTargetError(
                target.GetAbility<ConstructionProgress>() != null, false,
                () => target.GetAbility<RuntimeGoldMineDepletion>() != null,
                () => target.RaceId) != 0) return;
        foreach (UnitLegacy worker in World.Units.ToArray())
            if (worker.Current is PlayerHarvestOrder order
                && ReferenceEquals(order.Mine, target) && !order.IsReturning)
                worker.CancelOrders();
        target.AddAbility(new RuntimeGoldMineDepletion(Objects, target,
            (gold, lumber) => RefundResources(target.PlayerId, gold, lumber)));
    }
}