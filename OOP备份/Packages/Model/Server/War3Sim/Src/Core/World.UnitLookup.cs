﻿using System;
using System.Collections.Generic;
namespace ET.OpenWC3;



public sealed partial class World
{
    readonly Dictionary<string,List<UnitLegacy>> _unitsByType=new(StringComparer.OrdinalIgnoreCase);
    readonly Dictionary<string,List<UnitLegacy>> _unitsByName=new(StringComparer.OrdinalIgnoreCase);
    readonly Dictionary<UnitLegacy,int> _unitLookupOrder=new();
    long _unitLookupVersion=-1;
    long _unitLookupCollectionVersion=-1;
    internal int UnitLookupIndexRebuildCount { get; private set; }
    int _unitLookupCount=-1;
    void EnsureUnitLookupIndex()
    {
        if(_unitLookupVersion==UnitTypeNameVersion&&_unitLookupCollectionVersion==UnitCollectionVersion&&_unitLookupCount==Units.Count)return;
        UnitLookupIndexRebuildCount++;
        foreach(var list in _unitsByType.Values)list.Clear();
        foreach(var list in _unitsByName.Values)list.Clear();
        _unitLookupOrder.Clear();
        for(int i=0;i<Units.Count;i++)
        {
            UnitLegacy unit=Units[i];_unitLookupOrder[unit]=i;
            Add(_unitsByType,unit.TypeId,unit);Add(_unitsByName,unit.Name,unit);
        }
        _unitLookupVersion=UnitTypeNameVersion;_unitLookupCollectionVersion=UnitCollectionVersion;_unitLookupCount=Units.Count;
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
        return rawcode!=null&&_unitsByType.TryGetValue(rawcode,out var bucket)?bucket:Array.Empty<UnitLegacy>();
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
        _unitsByType.TryGetValue(name,out var byType);_unitsByName.TryGetValue(name,out var byName);
        int t=0,n=0;
        while(t<(byType?.Count??0)||n<(byName?.Count??0))
        {
            UnitLegacy left=t<(byType?.Count??0)?byType[t]:null;
            UnitLegacy right=n<(byName?.Count??0)?byName[n]:null;
            if(left==right){results.Add(left);t++;n++;}
            else if(right==null||left!=null&&_unitLookupOrder[left]<_unitLookupOrder[right]){results.Add(left);t++;}
            else {results.Add(right);n++;}
        }
    }
}
