using System;
﻿using System.Collections.Generic;
namespace ET.OpenWC3;



public sealed partial class World
{
    internal War3MechanismIndexState MechanismIndex =>
        WorldEntityState?.GetComponent<War3MechanismIndexState>()
        ?? WorldEntityState?.AddComponent<War3MechanismIndexState>();
    internal int MechanismIndexRebuildCount
    {
        get => MechanismIndex?.MechanismIndexRebuildCount ?? 0;
        private set { if (MechanismIndex is { } state) state.MechanismIndexRebuildCount = value; }
    }

    void EnsureMechanismMembers()
    {
        if(MechanismIndex.MechanismCollectionVersion==UnitCollectionVersion&&MechanismIndex.MechanismUnitCount==Units.Count)return;
        MechanismIndexRebuildCount++;
        MechanismIndex.MechanismWorldOrder.Clear();MechanismIndex.RescueUnits.Clear();
        foreach(var bucket in MechanismIndex.BuildingUnitsByPlayer.Values)bucket.Clear();
        for(int i=0;i<Units.Count;i++)
        {
            UnitLegacy unit=Units[i];MechanismIndex.MechanismWorldOrder[unit]=i;
            if(unit.IsBuilding)BuildingBucket(unit.PlayerId).Add(unit);
            if(unit.RescueConfigured)MechanismIndex.RescueUnits.Add(unit);
        }
        MechanismIndex.MechanismCollectionVersion=UnitCollectionVersion;MechanismIndex.MechanismUnitCount=Units.Count;
    }
    List<UnitLegacy> BuildingBucket(int playerId)
    {
        if(!MechanismIndex.BuildingUnitsByPlayer.TryGetValue(playerId,out var bucket))
            MechanismIndex.BuildingUnitsByPlayer.Add(playerId,bucket=new());
        return bucket;
    }
    bool CanUpdateMechanismMember(UnitLegacy unit)=>MechanismIndex.MechanismCollectionVersion==UnitCollectionVersion
        &&MechanismIndex.MechanismUnitCount==Units.Count&&MechanismIndex.MechanismWorldOrder.ContainsKey(unit);

    internal static void InsertInWorldOrder(List<UnitLegacy> bucket,UnitLegacy unit,Dictionary<UnitLegacy,int> order)
    {
        int ordinal=order[unit],lo=0,hi=bucket.Count;
        while(lo<hi)
        {int mid=(lo+hi)/2;if(order[bucket[mid]]<ordinal)lo=mid+1;else hi=mid;}
        bucket.Insert(lo,unit);
    }
    internal void OnMembershipAdded(UnitLegacy unit)
    {
        OnBuildingMembershipChanged(unit);OnRescueMembershipChanged(unit);
    }
    internal void OnMembershipRemoved(UnitLegacy unit)
    {
        OnBuildingMembershipChanged(unit);OnRescueMembershipChanged(unit);
    }
    internal void OnBuildingMembershipChanged(UnitLegacy unit)
    {
        BuildingMembershipVersion++;BumpUnitVersion();
        if(!CanUpdateMechanismMember(unit))return;
        var bucket=BuildingBucket(unit.PlayerId);
        if(unit.IsBuilding)InsertInWorldOrder(bucket,unit,MechanismIndex.MechanismWorldOrder);
        else bucket.Remove(unit);
    }
    internal void OnRescueMembershipChanged(UnitLegacy unit)
    {
        RescueMembershipVersion++;BumpUnitVersion();
        if(!CanUpdateMechanismMember(unit))return;
        if(unit.RescueConfigured)InsertInWorldOrder(MechanismIndex.RescueUnits,unit,MechanismIndex.MechanismWorldOrder);
        else MechanismIndex.RescueUnits.Remove(unit);
    }
    // Conservative return-building members. Resource ability data, construction,
    // life and removal eligibility are deliberately evaluated live by JASS.
    public IReadOnlyList<UnitLegacy> BuildingUnitsForPlayer(int playerId)
    {
        EnsureMechanismMembers();return BuildingBucket(playerId);
    }

    // Preserve the original fixed initial count and live world cursor across
    // callbacks. Refreshing members cannot bring newly appended units into this poll.
    public struct RescueUnitCursor
    {
        readonly World _world;
        readonly Action _ensureMembers;
        readonly int _initialCount;
        long _collectionVersion,_rescueVersion;
        int _index,_worldIndex;
        public UnitLegacy Current { get; private set; }
        internal RescueUnitCursor(World world,Action ensureMembers)
        {
            _world=world;_ensureMembers=ensureMembers;_initialCount=world.Units.Count;
            _collectionVersion=world.UnitCollectionVersion;_rescueVersion=world.RescueMembershipVersion;
            _index=-1;_worldIndex=-1;Current=null;
        }
        public RescueUnitCursor GetEnumerator()=>this;
        public bool MoveNext()
        {
            if(_collectionVersion!=_world.UnitCollectionVersion||_rescueVersion!=_world.RescueMembershipVersion)
            {
                _ensureMembers();
                _collectionVersion=_world.UnitCollectionVersion;_rescueVersion=_world.RescueMembershipVersion;
                int lo=0,hi=_world.MechanismIndex.RescueUnits.Count;
                while(lo<hi)
                {int mid=(lo+hi)/2;if(_world.MechanismIndex.MechanismWorldOrder[_world.MechanismIndex.RescueUnits[mid]]<=_worldIndex)lo=mid+1;else hi=mid;}
                _index=lo-1;
            }
            if(++_index>=_world.MechanismIndex.RescueUnits.Count)return false;
            UnitLegacy unit=_world.MechanismIndex.RescueUnits[_index];
            int ordinal=_world.MechanismIndex.MechanismWorldOrder[unit];
            if(ordinal>=_initialCount)return false;
            _worldIndex=ordinal;Current=unit;return true;
        }
    }
}
