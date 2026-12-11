using System.Collections.Generic;

namespace ET.OpenWC3.Game;


public sealed partial class JassGameNatives
{
    public List<UnitLegacy> RentUnitsInRange(Vec2 center, float radius)
    {
        List<UnitLegacy> candidates = World.RentUnitList();
        World.CollectNearbyUnits(center, radius, candidates);
        int write = 0;
        for (int i = 0; i < candidates.Count; i++)
        {
            UnitLegacy unit = candidates[i];
            if (unit != null && !unit.Removed && Vec2.Dist(unit.Pos, center) <= radius)
                candidates[write++] = unit;
        }
        if (write < candidates.Count) candidates.RemoveRange(write, candidates.Count - write);
        return candidates;
    }



    public List<UnitLegacy> RentUnitsOfTypeName(string name)
    {
        List<UnitLegacy> candidates = World.RentUnitList();
        try
        {
            string rawcode = Objects?.ResolveUnitScriptName(name);
            if (rawcode != null)
            {
                foreach (UnitLegacy unit in World.UnitsOfType(rawcode))
                    if (unit != null && !unit.Removed) candidates.Add(unit);
            }
            else World.CollectUnitsByTypeOrName(name, candidates);
            return candidates;
        }
        catch
        {
            World.ReturnUnitList(candidates);
            throw;
        }
    }

    public List<UnitLegacy> RentUnitsOfPlayer(int playerId)
    {
        List<UnitLegacy> candidates = World.RentUnitList();
        foreach (UnitLegacy unit in World.UnitsForPlayerInWorldOrder(playerId))
            if (unit != null && !unit.Removed && unit.PlayerId == playerId)
                candidates.Add(unit);
        return candidates;
    }

    public void ReleaseUnits(List<UnitLegacy> units)
    {
        if (units != null) World.ReturnUnitList(units);
    }

    public List<UnitLegacy> RentUnitEnumeration()
    {
        List<UnitLegacy> list = World.RentUnitList();
        foreach (UnitLegacy unit in World.Units)
            if (unit != null && !unit.Removed) list.Add(unit);
        return list;
    }

    public void ReleaseUnitEnumeration(List<UnitLegacy> snapshot) => ReleaseUnits(snapshot);
}