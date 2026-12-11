﻿using System;
using System.Collections.Generic;
namespace ET.OpenWC3;



public sealed partial class World
{
    internal War3UnitLookupState UnitLookupState =>
        WorldEntityState?.GetComponent<War3UnitLookupState>()
        ?? WorldEntityState?.AddComponent<War3UnitLookupState>();
    internal int UnitLookupIndexRebuildCount { get => UnitLookupState?.UnitLookupIndexRebuildCount ?? 0; private set { if (UnitLookupState is { } state) state.UnitLookupIndexRebuildCount = value; } }
    void EnsureUnitLookupIndex()
    {
        if(UnitLookupState.UnitLookupVersion==UnitTypeNameVersion&&UnitLookupState.UnitLookupCollectionVersion==UnitCollectionVersion&&UnitLookupState.UnitLookupCount==Units.Count)return;
        UnitLookupIndexRebuildCount++;
        foreach(var list in UnitLookupState.UnitsByType.Values)list.Clear();
        foreach(var list in UnitLookupState.UnitsByName.Values)list.Clear();
        UnitLookupState.UnitLookupOrder.Clear();
        for(int i=0;i<Units.Count;i++)
        {
            UnitLegacy unit=Units[i];UnitLookupState.UnitLookupOrder[unit]=i;
            Add(UnitLookupState.UnitsByType,unit.TypeId,unit);Add(UnitLookupState.UnitsByName,unit.Name,unit);
        }
        UnitLookupState.UnitLookupVersion=UnitTypeNameVersion;UnitLookupState.UnitLookupCollectionVersion=UnitCollectionVersion;UnitLookupState.UnitLookupCount=Units.Count;
        static void Add(Dictionary<string,List<UnitLegacy>> index,string key,UnitLegacy unit)
        {
            if(string.IsNullOrEmpty(key))return;
            if(!index.TryGetValue(key,out var list))index.Add(key,list=new());
            list.Add(unit);
        }
    }
    // Rawcode membership only; name aliases remain confined to the compatibility
    // enum API below. Neither API invents the original string-to-FourCC table.
    public IReadOnlyList<UnitLegacy> UnitsOfType(string rawcode)
    {
        EnsureUnitLookupIndex();
        return rawcode!=null&&UnitLookupState.UnitsByType.TryGetValue(rawcode,out var bucket)?bucket:Array.Empty<UnitLegacy>();
    }
    // Compatibility name contract supplied by JASS, not a claim that the native
    // string-to-FourCC table resolves display names or these aliases the same way.
    public void CollectUnitsByTypeOrName(string name,List<UnitLegacy> results)
    {
        if(string.IsNullOrWhiteSpace(name))return;
        EnsureUnitLookupIndex();
        if(name.Equals("goldmine",StringComparison.OrdinalIgnoreCase))
        {
            // Ability membership can change without a type/name index rebuild.
            foreach(UnitLegacy unit in Units)
                if(GoldMineIdentity.IsMine(unit))results.Add(unit);
            return;
        }
        UnitLookupState.UnitsByType.TryGetValue(name,out var byType);UnitLookupState.UnitsByName.TryGetValue(name,out var byName);
        int t=0,n=0;
        while(t<(byType?.Count??0)||n<(byName?.Count??0))
        {
            UnitLegacy left=t<(byType?.Count??0)?byType[t]:null;
            UnitLegacy right=n<(byName?.Count??0)?byName[n]:null;
            if(left==right){results.Add(left);t++;n++;}
            else if(right==null||left!=null&&UnitLookupState.UnitLookupOrder[left]<UnitLookupState.UnitLookupOrder[right]){results.Add(left);t++;}
            else {results.Add(right);n++;}
        }
    }
}
