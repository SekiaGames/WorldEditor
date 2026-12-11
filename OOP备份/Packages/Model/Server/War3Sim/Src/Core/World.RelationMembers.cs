﻿using System;
using System.Collections.Generic;
namespace ET.OpenWC3;



public sealed partial class World
{
    internal War3RelationIndexState RelationIndex =>
        WorldEntityState?.GetComponent<War3RelationIndexState>()
        ?? WorldEntityState?.AddComponent<War3RelationIndexState>();
    internal int RelationIndexRebuildCount
    {
        get => RelationIndex?.RelationIndexRebuildCount ?? 0;
        private set { if (RelationIndex is { } state) state.RelationIndexRebuildCount = value; }
    }

    void EnsureRelationMembers()
    {
        if(RelationIndex.RelationCollectionVersion==UnitCollectionVersion&&RelationIndex.RelationUnitCount==Units.Count)return;
        RelationIndexRebuildCount++;
        RelationIndex.RelationWorldOrder.Clear();RelationIndex.ObservedTargets.Clear();RelationIndex.CurrentTargeters.Clear();
        foreach(var bucket in RelationIndex.AbilityMemberBuckets.Values){bucket.Units.Clear();bucket.Counts.Clear();}
        for(int i=0;i<Units.Count;i++)
        {
            UnitLegacy unit=Units[i];RelationIndex.RelationWorldOrder[unit]=i;
            UnitLegacy target=unit.CurrentTarget();
            if(target!=null)
            {
                if(!RelationIndex.CurrentTargeters.TryGetValue(target,out var list))RelationIndex.CurrentTargeters.Add(target,list=new());
                list.Add(unit);RelationIndex.ObservedTargets[unit]=target;
            }
            var abilities=unit.Abilities.Items;
            for(int index=0;index<abilities.Count;index++)
            {
                Ability ability=abilities[index];
                if(ability.MembershipFamily is {} family)AddAbilityMember(unit,family,ability.Rawcode);
            }
        }
        RelationIndex.RelationCollectionVersion=UnitCollectionVersion;RelationIndex.RelationUnitCount=Units.Count;
    }
    bool CanUpdateRelationMember(UnitLegacy unit)=>RelationIndex.RelationCollectionVersion==UnitCollectionVersion
        &&RelationIndex.RelationUnitCount==Units.Count&&RelationIndex.RelationWorldOrder.ContainsKey(unit);
    void AddAbilityMember(UnitLegacy unit,Type family,string rawcode)
    {
        var key=(family,rawcode);
        if(!RelationIndex.AbilityMemberBuckets.TryGetValue(key,out var bucket))RelationIndex.AbilityMemberBuckets.Add(key,bucket=new());
        if(bucket.Counts.TryGetValue(unit,out int count)){bucket.Counts[unit]=count+1;return;}
        bucket.Counts.Add(unit,1);InsertInWorldOrder(bucket.Units,unit,RelationIndex.RelationWorldOrder);
    }
    void RemoveAbilityMember(UnitLegacy unit,Type family,string rawcode)
    {
        if(!RelationIndex.AbilityMemberBuckets.TryGetValue((family,rawcode),out var bucket)||!bucket.Counts.TryGetValue(unit,out int count))return;
        if(count>1)bucket.Counts[unit]=count-1;
        else {bucket.Counts.Remove(unit);bucket.Units.Remove(unit);}
    }
    // Publish after the lifecycle callback, for every container mutation path.

    internal void OnAbilityMembershipKeyChanged(Ability ability,string previousKey)
    {
        if(ability.MembershipFamily is not {} family||ability.Owner==null)return;
        int occurrences=0;
        foreach(Ability member in ability.Owner.Abilities.Items)if(ReferenceEquals(member,ability))occurrences++;
        if(occurrences==0)return;
        RelationIndex.AbilityMemberVersion++;
        if(!CanUpdateRelationMember(ability.Owner))return;
        for(int i=0;i<occurrences;i++)
        {RemoveAbilityMember(ability.Owner,family,previousKey);AddAbilityMember(ability.Owner,family,ability.Rawcode);}
    }
    // CurrentTarget's existing attack/cast definition, not a new mapping of
    // attack-move internal behavior targets or the native AI request queue.
    public RelationMemberCursor CurrentTargeters(UnitLegacy target)
    {EnsureRelationMembers();return new RelationMemberCursor(this,target,null,null,EnsureRelationMembers);}
    public RelationMemberCursor AbilityMembers(Type family,string rawcode)
    {EnsureRelationMembers();return new RelationMemberCursor(this,null,family,rawcode,EnsureRelationMembers);}
    public bool AnyCurrentTargeter(UnitLegacy target,Func<UnitLegacy,bool> predicate)
    {
        foreach(UnitLegacy unit in CurrentTargeters(target))if(predicate(unit))return true;
        return false;
    }
    public struct RelationMemberCursor
    {
        readonly World _world;
        readonly Action _ensureMembers;
        readonly UnitLegacy _target;
        readonly Type _family;
        readonly string _rawcode;
        long _collectionVersion,_memberVersion;
        int _unitCount,_index,_worldIndex;
        public UnitLegacy Current { get; private set; }
        long Version=>_family==null?_world.RelationIndex.TargetMemberVersion:_world.RelationIndex.AbilityMemberVersion;
        List<UnitLegacy> Members=>_family==null
            ?(_target!=null&&_world.RelationIndex.CurrentTargeters.TryGetValue(_target,out var targets)?targets:War3RelationIndexState.EmptyRelationMembers)
            :(_world.RelationIndex.AbilityMemberBuckets.TryGetValue((_family,_rawcode),out var bucket)?bucket.Units:War3RelationIndexState.EmptyRelationMembers);
        internal RelationMemberCursor(World world,UnitLegacy target,Type family,string rawcode,Action ensureMembers)
        {
            _world=world;_ensureMembers=ensureMembers;_target=target;_family=family;_rawcode=rawcode;
            _collectionVersion=world.UnitCollectionVersion;_memberVersion=family==null?world.RelationIndex.TargetMemberVersion:world.RelationIndex.AbilityMemberVersion;
            _unitCount=world.Units.Count;_index=-1;_worldIndex=-1;Current=null;
        }
        public RelationMemberCursor GetEnumerator()=>this;
        public bool MoveNext()
        {
            bool changed=_collectionVersion!=_world.UnitCollectionVersion||_memberVersion!=Version||_unitCount!=_world.Units.Count;
            if(changed)_ensureMembers();
            var members=Members;
            if(changed)
            {
                _collectionVersion=_world.UnitCollectionVersion;_memberVersion=Version;_unitCount=_world.Units.Count;
                int lo=0,hi=members.Count;
                while(lo<hi){int mid=(lo+hi)/2;if(_world.RelationIndex.RelationWorldOrder[members[mid]]<=_worldIndex)lo=mid+1;else hi=mid;}
                _index=lo-1;
            }
            if(++_index>=members.Count)return false;
            Current=members[_index];_worldIndex=_world.RelationIndex.RelationWorldOrder[Current];return true;
        }
    }
}
