﻿using System;
using System.Collections.Generic;
using System.Linq;

namespace ET.OpenWC3.Game;


public sealed partial class JassGameNatives
{
    public static bool CanAwakenHeroes(UnitLegacy tavern, int playerId)
    {
        if (tavern?.Alive != true || tavern.Removed || tavern.World == null
            || tavern.GetAbility<ConstructionProgress>() != null) return false;
        bool allowed = tavern.PlayerId == playerId || tavern.PlayerId is >= 12 and <= 15
            || tavern.World.PlayerAllianceQuery(playerId, tavern.PlayerId)
                && tavern.World.PlayerAllianceQuery(tavern.PlayerId, playerId);
        return allowed && tavern.Abilities.Items.Any(ability => !ability.IsDisabled
            && !ability.IsTechTreeLocked
            && RuntimeAbilityNumbers.ResolveBaseCode(ability.ObjectData)
                .Equals("Aawa", StringComparison.OrdinalIgnoreCase));
    }

    public bool IssuePlayerAwakenHero(int playerId, UnitLegacy tavern, int heroSimulationId,
        out string error)
    {
        error = null;
        if (!CanAwakenHeroes(tavern, playerId) || !CanTradeWith(tavern, playerId))
        {
            error = "无法在此酒馆复活英雄。";
            return false;
        }
        UnitLegacy deadHero = null;
        foreach (UnitLegacy unit in World.Units)
        {
            if (unit != null && unit.SimulationId == heroSimulationId)
            {
                deadHero = unit;
                break;
            }
        }
        Hero hero = deadHero?.GetAbility<Hero>();
        if (deadHero == null || deadHero.Removed || deadHero.Alive || deadHero.IsIllusion
            || deadHero.PlayerId != playerId || hero?.AwaitingRevive != true || hero.Reviving)
        {
            error = "该英雄当前不能复活。";
            return false;
        }
        UnitTypeData data = Objects?.Get(deadHero.TypeId);
        int gold = GameplayConstants.HeroAwakenGoldCost(
            Math.Max(0, data?.GetInt("goldcost", 0, 0, 0) ?? 0), hero.HeroLevel,
            World?.GameplayConfig);
        int lumber = GameplayConstants.HeroAwakenLumberCost(
            Math.Max(0, data?.GetInt("lumbercost", 0, 0, 0) ?? 0), hero.HeroLevel,
            World?.GameplayConfig);
        if (!TrySpendResources(playerId, gold, lumber))
        {
            error = Player(playerId).States.GetValueOrDefault(1) < gold
                ? "金币不足。" : "木材不足。";
            return false;
        }
        if (hero.StartRevive(tavern) && hero.CompleteRevive(awaken: true)) return true;
        RefundResources(playerId, gold, lumber);
        error = "该英雄当前不能复活。";
        return false;
    }
}