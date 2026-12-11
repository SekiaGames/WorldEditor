﻿using System;
using System.Collections.Generic;
namespace ET.OpenWC3;



public sealed partial class World
{
    // Conservative candidates, not the native registration chain. Life, speed,
    // pathing and building eligibility remain live at each movement event.
    readonly List<UnitLegacy> _repulseCandidates=new();
    readonly HashSet<UnitLegacy> _repulseCandidateMembership=new();
    bool _repulseCandidateOrderDirty;
    Comparison<UnitLegacy> _repulseCandidateComparison;

    internal void OnRepulseCandidateAdded(UnitLegacy unit)
    {
        RefreshRepulseCandidate(unit);
    }
    internal void OnRepulseCandidateRemoved(UnitLegacy unit)
    {
        RemoveRepulseCandidate(unit);
    }

    internal void OnRepulseCandidateStatsChanged(UnitLegacy unit)=>RefreshRepulseCandidate(unit);
    void RefreshRepulseCandidate(UnitLegacy unit)
    {
        if(unit.RepulseEnabled&&Units.Contains(unit))
        {
            if(_repulseCandidateMembership.Add(unit))
            {_repulseCandidates.Add(unit);_repulseCandidateOrderDirty=true;}
        }
        else RemoveRepulseCandidate(unit);
    }
    internal void RemoveRepulseCandidate(UnitLegacy unit)
    {
        if(_repulseCandidateMembership.Remove(unit))_repulseCandidates.Remove(unit);
    }
    internal List<UnitLegacy> RepulseRegistrationCandidates()
    {
        if(_repulseCandidateOrderDirty)
        {
            _repulseCandidateComparison??=(a,b)=>Units.IndexOf(a).CompareTo(Units.IndexOf(b));
            _repulseCandidates.Sort(_repulseCandidateComparison);
            _repulseCandidateOrderDirty=false;
        }
        return _repulseCandidates;
    }
}
