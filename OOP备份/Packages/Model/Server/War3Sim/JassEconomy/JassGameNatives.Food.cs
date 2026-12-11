﻿using System;
using System.Collections.Generic;

namespace ET.OpenWC3.Game;


public sealed partial class JassGameNatives
{
    readonly Dictionary<int, int> _observedFoodSupplyByPlayer = new();
    readonly Dictionary<int, int> _scriptFoodUsedOffsets = new();

    public void EnsureInitialFoodCaps()
    {
        var players = new HashSet<int>();
        foreach (UnitLegacy unit in World.Units)
            if (unit != null && unit.PlayerId >= 0) players.Add(unit.PlayerId);
        foreach (int playerId in players) CurrentFoodCap(playerId);
    }

    public int CurrentFoodCap(int playerId)
    {
        long supplied = 0;
        foreach (UnitLegacy unit in World.UnitsForPlayerInWorldOrder(playerId))
        {
            if (unit == null || !unit.Alive || unit.IsIllusion || unit.PlayerId != playerId) continue;
            if (unit.GetAbility<ConstructionProgress>() != null) continue;
            supplied += UnitFoodMade(unit.TypeId);
            if (supplied >= int.MaxValue)
            {
                supplied = int.MaxValue;
                break;
            }
        }

        int currentSupply = (int)supplied;
        PlayerState player = Player(playerId);
        if (!_observedFoodSupplyByPlayer.TryGetValue(playerId, out int previousSupply))
        {
            _observedFoodSupplyByPlayer[playerId] = currentSupply;
            player.States[4] = Math.Max(player.States.GetValueOrDefault(4), currentSupply);
            return Math.Min(player.States[4], FoodCapCeiling(playerId));
        }
        if (previousSupply == currentSupply)
            return Math.Min(player.States.GetValueOrDefault(4), FoodCapCeiling(playerId));
        player.States[4] = Math.Max(0, player.States.GetValueOrDefault(4) + (currentSupply - previousSupply));
        _observedFoodSupplyByPlayer[playerId] = currentSupply;
        return Math.Min(player.States[4], FoodCapCeiling(playerId));
    }

    int FoodCapCeiling(int playerId) =>
        Math.Max(0, Player(playerId).States.GetValueOrDefault(6, FoodCeilingDefault));

    public int CurrentFoodUsed(int playerId) =>
        CurrentUnitFoodUsed(playerId) + _scriptFoodUsedOffsets.GetValueOrDefault(playerId);

    int CurrentUnitFoodUsed(int playerId)
    {
        long used = 0;
        foreach (UnitLegacy unit in World.UnitsForPlayerInWorldOrder(playerId))
        {
            if (unit == null || !unit.Alive || unit.PlayerId != playerId) continue;
            if (unit.UsesFood) used += UnitFoodUsed(unit.TypeId);
            if (unit.GetAbility<RuntimeProductionQueueAbility>() is { } queue
                && queue.Jobs.Count > 0 && queue.Jobs[0].HasStarted)
                used += queue.Jobs[0].ReservedFood;
            if (used >= int.MaxValue) return int.MaxValue;
        }
        return (int)used;
    }

    int FoodCeilingDefault => Math.Max(0, World?.GameplayConfigOrNull?.FoodCeiling ?? 500);
}
