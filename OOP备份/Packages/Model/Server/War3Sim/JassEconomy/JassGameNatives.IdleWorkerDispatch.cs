﻿using System;
using System.Collections.Generic;

namespace ET.OpenWC3.Game;


public sealed partial class JassGameNatives
{
    public const int IdleWorkerMineTarget = 5;
    public const int IdleWorkerMaxMines = 4;
    public const float IdleWorkerMineScanRange = 1000f;
    public const float IdleWorkerTreeScanRange = 800f;

    public int DispatchIdleWorkers(int playerId)
    {
        if (World == null) return 0;

        var halls = new List<UnitLegacy>();
        foreach (UnitLegacy building in World.BuildingUnitsForPlayer(playerId))
        {
            if (building == null || !building.Alive || building.Removed) continue;
            if (!AcceptsHarvestReturn(building, true)) continue;
            halls.Add(building);
        }

        var mines = new List<UnitLegacy>();
        if (halls.Count > 0)
        {
            foreach (UnitLegacy unit in World.Units)
            {
                if (unit == null || !IsGoldMineUnit(unit) || !IsAvailableGoldMine(unit)) continue;
                if (IndexOfRef(mines, unit) >= 0) continue;
                for (int i = 0; i < halls.Count; i++)
                {
                    if (Vec2.Dist(unit.Pos, halls[i].Pos) > IdleWorkerMineScanRange) continue;
                    mines.Add(unit);
                    break;
                }
            }
        }

        var assigned = new int[mines.Count];
        if (mines.Count > 0)
        {
            foreach (UnitLegacy unit in World.Units)
            {
                if (unit?.Current is not PlayerHarvestOrder order) continue;
                UnitLegacy mine = order.Mine;
                if (mine == null) continue;
                int index = IndexOfRef(mines, mine);
                if (index >= 0) assigned[index]++;
            }
        }

        var open = new List<int>();
        var anchorDistance = new float[mines.Count];
        for (int i = 0; i < mines.Count; i++)
        {
            if (assigned[i] >= IdleWorkerMineTarget) continue;
            float nearest = float.PositiveInfinity;
            for (int h = 0; h < halls.Count; h++)
                nearest = Math.Min(nearest, Vec2.Dist(mines[i].Pos, halls[h].Pos));
            anchorDistance[i] = nearest;
            open.Add(i);
        }
        open.Sort((a, b) => anchorDistance[a].CompareTo(anchorDistance[b]));
        if (open.Count > IdleWorkerMaxMines)
            open.RemoveRange(IdleWorkerMaxMines, open.Count - IdleWorkerMaxMines);

        var idle = new List<UnitLegacy>();
        int returned = 0;
        foreach (UnitLegacy unit in World.UnitsForPlayerInWorldOrder(playerId))
        {
            if (!IsDispatchCandidate(unit, playerId)) continue;
            if (!HasNoActiveOrder(unit)) continue;
            if (unit.HarvestCargo > 0)
            {
                if (IssuePlayerReturnResources(unit)) returned++;
                continue;
            }
            idle.Add(unit);
        }
        if (idle.Count == 0 && returned == 0) return 0;

        int dispatched = 0;
        foreach (UnitLegacy worker in idle)
        {
            int best = -1;
            float bestDistance = float.PositiveInfinity;
            for (int i = 0; i < open.Count; i++)
            {
                int index = open[i];
                if (assigned[index] >= IdleWorkerMineTarget) continue;
                if (!CanHarvestGold(worker, mines[index])) continue;
                float distance = Vec2.Dist(worker.Pos, mines[index].Pos);
                if (distance >= bestDistance) continue;
                best = index;
                bestDistance = distance;
            }
            if (best >= 0 && IssuePlayerHarvest(worker, mines[best], mines[best].Pos))
            {
                assigned[best]++;
                dispatched++;
                continue;
            }
            int tree = FindHarvestTree(worker.Pos, IdleWorkerTreeScanRange);
            if (tree < 0) continue;
            if (IssuePlayerHarvest(worker, tree)) dispatched++;
        }
        return dispatched + returned;
    }

    bool IsGoldMineUnit(UnitLegacy unit) => unit != null && unit.TypeId != null
        && (unit.TypeId.StartsWith("ngol", StringComparison.OrdinalIgnoreCase)
            || unit.TypeId.StartsWith("egol", StringComparison.OrdinalIgnoreCase)
            || unit.TypeId.StartsWith("ugol", StringComparison.OrdinalIgnoreCase));

    bool IsAvailableGoldMine(UnitLegacy mine) => mine?.Alive == true && !mine.Removed
        && !mine.Hidden && mine.ResourceAmount > 0
        && mine.GetAbility<ConstructionProgress>() == null;

    static bool IsDispatchCandidate(UnitLegacy unit, int playerId) =>
        unit != null && unit.Alive && !unit.Removed && !unit.Hidden
        && unit.PlayerId == playerId
        && unit.Is(Classification.Peon);

    static bool HasNoActiveOrder(UnitLegacy unit) =>
        unit.Current == null || unit.Current.JassOrderId == 851972;

    static int IndexOfRef(List<UnitLegacy> list, UnitLegacy unit)
    {
        for (int i = 0; i < list.Count; i++)
            if (ReferenceEquals(list[i], unit)) return i;
        return -1;
    }
}