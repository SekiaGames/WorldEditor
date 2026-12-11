﻿namespace ET.OpenWC3.Game;


public sealed partial class JassGameNatives
{
    public bool CanPayUnitMorph(UnitLegacy unit, int gold, int lumber, int food)
    {
        if (unit?.Alive != true || unit.Removed) return false;
        int playerId = unit.PlayerId;
        if (food > 0 && CurrentFoodUsed(playerId) + food > CurrentFoodCap(playerId)) return false;
        PlayerState player = Player(playerId);
        return player.Gold >= gold && player.Lumber >= lumber;
    }

    public bool TryPayUnitMorph(UnitLegacy unit, int gold, int lumber, int food)
    {
        if (!CanPayUnitMorph(unit, gold, lumber, food)) return false;
        if (!TrySpendResources(unit.PlayerId, gold, lumber)) return false;
        if (gold != 0) FirePlayerStateEvents(unit.PlayerId, 1);
        if (lumber != 0) FirePlayerStateEvents(unit.PlayerId, 2);
        return true;
    }
}