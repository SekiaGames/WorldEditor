﻿using System.Collections.Generic;
namespace ET.OpenWC3;



public sealed partial class World
{
    readonly Dictionary<int,int> _heroAcquisitionCounts=new();

    // Game.dll 50b930/50c440: hero acquisition increments the owner's counter,
    // including ownership transfers. Removal does not renumber earlier heroes.
    internal void RecordHeroAcquisition(UnitLegacy unit)
    {
        if(!unit.IsHero||unit.IsIllusion)return;
        int next=_heroAcquisitionCounts.GetValueOrDefault(unit.PlayerId)+1;
        _heroAcquisitionCounts[unit.PlayerId]=next;
        unit.HeroAcquisitionOrdinal=next;
    }

    public int HeroSelectionAge(UnitLegacy unit)=>unit.HeroAcquisitionOrdinal==0?0:
        _heroAcquisitionCounts.GetValueOrDefault(unit.PlayerId)-unit.HeroAcquisitionOrdinal;
}
