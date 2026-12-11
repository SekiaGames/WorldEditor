using System;

namespace ET.OpenWC3;

public sealed partial class World
{
    internal void FlushSpatialPositions()
    {
        for (int i = 0; i < Units.Count; i++)
        {
            UnitLegacy unit = Units[i];
            if (unit.Transform.PositionCommitPending)
            {
                unit.Transform.PositionCommitPending = false;
                OnUnitPositionCommitted(unit, unit.Transform.PositionCommitPrevious);
            }
            if (!unit.Transform.SpatialDirty) continue;
            unit.Transform.SpatialDirty = false;
            OnSpatialPositionChanged(unit, unit.Pos);
        }
    }
}
