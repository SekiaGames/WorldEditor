﻿using System.Linq;
namespace ET.OpenWC3.Game;


public sealed partial class JassGameNatives
{
    public int LookupUnitTypeRace(UnitLegacy unit)
    {
        var data = unit == null ? null : Objects?.Get(unit.TypeId);
        return data == null ? 0 : NativeUnitRace.Parse(data.GetString("race", null));
    }

    public bool NativeCreepsOnMap() => World != null && World.Units.Any(unit =>
        !unit.Removed && LookupUnitTypeRace(unit) == 8);
}