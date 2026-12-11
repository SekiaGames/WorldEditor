using System;
using ET.OpenWC3.Pathing;
using ET.StandalonePathing.Core;

namespace ET.OpenWC3.Game;


public sealed partial class JassGameNatives
{
    internal static float RepairInteractionRange(UnitLegacy worker, UnitLegacy target, RuntimeRepairAbility repair)
    {
        float range = repair?.CastRange ?? 0f;
        if (RepairTargetTerrainBlocked(worker, target))
            range += RuntimeAbilityNumbers.ReadFloat(repair?.ObjectData, "DataE",
                Math.Max(1, repair?.Level ?? 1), 0f);
        return range;
    }

    internal static bool ObjectInteractionRangeReached(UnitLegacy worker, UnitLegacy target, float range)
        => ObjectInteractionRange.Reached(worker, target, range);

    internal static bool InteractionTargetRecordReached(UnitLegacy worker, CPathingFootprint footprint,
        UnitLegacy target)
    {
        CProximityMap map = worker.World?.PathingMap;
        if (map == null || (footprint == null && target == null)) return false;
        (int ring, int span) = Footprint.FpLevel(worker.CollisionSize) switch
        {
            0 => (1, 3),
            1 => (2, 4),
            2 => (2, 5),
            _ => (3, 6),
        };
        return map.HarvestTargetRecordInRing(map.CellX(worker.Pos.X), map.CellY(worker.Pos.Y),
            ring, span, footprint, target);
    }

    static bool RepairTargetTerrainBlocked(UnitLegacy worker, UnitLegacy target)
    {
        TerrainGrid terrain = worker.World?.Terrain;
        if (terrain == null) return false;
        int x = terrain.CellX(target.Pos.X), y = terrain.CellY(target.Pos.Y);
        if ((uint)x >= (uint)terrain.Width || (uint)y >= (uint)terrain.Height) return true;
        uint mask = worker.PathingQueryMask & 0xff;
        if (terrain.TryGetAuthoredWpmCell(x, y, out byte wpm))
            return (NativeWpmGrid.ToNativeHighByte(wpm) & mask) != 0;
        return (mask & 2) != 0 && !terrain.IsBasePathable(x, y, MovementType.Foot)
            || (mask & 4) != 0 && !terrain.IsBasePathable(x, y, MovementType.Fly)
            || (mask & 0x40) != 0 && !terrain.IsBasePathable(x, y, MovementType.Float)
            || (mask & 0x80) != 0 && !terrain.IsBasePathable(x, y, MovementType.Amphibious);
    }
}