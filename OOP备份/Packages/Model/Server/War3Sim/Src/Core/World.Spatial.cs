using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using ET.StandalonePathing.Core;
using ET.StandalonePathing.Sim;

namespace ET.OpenWC3;

// CPoPosCl+94 record grid. Membership changes reconcile incrementally;
// normal movement updates rectangle differences without a per-tick rebuild.


public sealed partial class World
{


    internal sealed class SpatialUnitRecord : CellRecordTable.Record
    {
        public UnitLegacy UnitLegacy;
        public int Order;
    }
    War3SpatialMirrorState SpatialMirror => WorldEntityState?.GetComponent<War3SpatialMirrorState>();
    readonly List<UnitLegacy> _fallbackSpatialMissing = new();
    readonly HashSet<UnitLegacy> _fallbackSpatialMembership = new();
    readonly Dictionary<int,List<UnitLegacy>> _fallbackPlayerUnits = new();
    readonly Dictionary<int,List<int>> _fallbackPlayerUnitOrdinals = new();
    List<UnitLegacy> SpatialMissing => Spatial?.Missing ?? _fallbackSpatialMissing;
    HashSet<UnitLegacy> SpatialMembership => Spatial?.Membership ?? _fallbackSpatialMembership;
    Dictionary<int,List<UnitLegacy>> PlayerUnits => Spatial?.PlayerUnits ?? _fallbackPlayerUnits;
    Dictionary<int,List<int>> PlayerUnitOrdinals => Spatial?.PlayerUnitOrdinals ?? _fallbackPlayerUnitOrdinals;
    internal int PlayerIndexRebuildCount { get; private set; }
    internal int SpatialIndexRebuildCount { get; private set; }
    War3SpatialState Spatial => WorldEntityState?.GetComponent<War3SpatialState>();
    long _pendingPlayerUnitVersion = -1;
    long _pendingPlayerCollectionVersion = -1;
    int _pendingPlayerUnitCount = -1;
    int _pendingSpatialUnitCount = -1;
    long _pendingSpatialVersion = -1;
    float _pendingSpatialMaxCollisionSize;
    bool _pendingSpatialMaxDirty;
    Comparison<UnitLegacy> _spatialOrderComparison;
    Comparison<UnitLegacy> _simulationOrderComparison;
    long PlayerUnitVersion { get => Spatial?.PlayerUnitVersion ?? _pendingPlayerUnitVersion; set { if (Spatial is { } state) state.PlayerUnitVersion = value; else _pendingPlayerUnitVersion = value; } }
    long PlayerCollectionVersion { get => Spatial?.PlayerCollectionVersion ?? _pendingPlayerCollectionVersion; set { if (Spatial is { } state) state.PlayerCollectionVersion = value; else _pendingPlayerCollectionVersion = value; } }
    int PlayerUnitCount { get => Spatial?.PlayerUnitCount ?? _pendingPlayerUnitCount; set { if (Spatial is { } state) state.PlayerUnitCount = value; else _pendingPlayerUnitCount = value; } }
    int SpatialUnitCount { get => Spatial?.UnitCount ?? _pendingSpatialUnitCount; set { if (Spatial is { } state) state.UnitCount = value; else _pendingSpatialUnitCount = value; } }
    long SpatialVersion { get => Spatial?.Version ?? _pendingSpatialVersion; set { if (Spatial is { } state) state.Version = value; else _pendingSpatialVersion = value; } }
    float SpatialMaxCollisionSize { get => Spatial?.MaxCollisionSize ?? _pendingSpatialMaxCollisionSize; set { if (Spatial is { } state) state.MaxCollisionSize = value; else _pendingSpatialMaxCollisionSize = value; } }
    bool SpatialMaxDirty { get => Spatial?.MaxDirty ?? _pendingSpatialMaxDirty; set { if (Spatial is { } state) state.MaxDirty = value; else _pendingSpatialMaxDirty = value; } }


    public float MaximumCollisionRadiusForQuery => MaximumSpatialCollisionSize;
    internal float MaximumSpatialCollisionSize
    {
        get
        {
            EnsureSpatialIndex();
            if(SpatialMaxDirty)
            {
                SpatialMaxCollisionSize=0;
                foreach(var unit in Units)SpatialMaxCollisionSize=MathF.Max(SpatialMaxCollisionSize,unit.CollisionSize);
                SpatialMaxDirty=false;
            }
            return SpatialMaxCollisionSize;
        }
    }

    WorldPt SpatialPosition(Vec2 position)=>NativeUnitSpatialRegistration.ToPath(
        new WorldPt(position.X,position.Y),new WorldPt(Terrain.OriginX,Terrain.OriginY));

    void EnsureSpatialIndex()
    {
        if(SpatialMirror.NativeSpatial==null||!ReferenceEquals(SpatialMirror.SpatialTerrain,Terrain))
        {
            SpatialMirror.SpatialTerrain=Terrain;
            int width=NativeUnitSpatialRegistration.GridExtent(Terrain.Width);
            int height=NativeUnitSpatialRegistration.GridExtent(Terrain.Height);
            var grid=new Pyramid{BaseWidth=width,BaseHeight=height,
                BaseCells=new uint[checked(width*height)],BaseDirtyWords=new uint[(width*height>>5)+1]};
            Array.Fill(grid.BaseCells,0xffffffu);
            SpatialMirror.NativeSpatial=new NativeAgentSpatialQuery(grid);
            SpatialMirror.SpatialEntries.Clear();SpatialMirror.SpatialOverflow.Clear();
            SpatialUnitCount=-1;SpatialVersion=-1;
        }
        if(SpatialVersion==UnitCollectionVersion&&SpatialUnitCount==Units.Count)return;
        SpatialIndexRebuildCount++;
        SpatialMissing.Clear();SpatialMembership.Clear();
        foreach(var unit in Units)SpatialMembership.Add(unit);
        foreach(var entry in SpatialMirror.SpatialEntries)
            if(entry.Key.FullyRemoved||entry.Key.Removed||!SpatialMembership.Contains(entry.Key))SpatialMissing.Add(entry.Key);
        foreach(var unit in SpatialMissing)
        {
            var record=SpatialMirror.SpatialEntries[unit];
            NativeUnitSpatialRegistration.Invalidate(SpatialMirror.NativeSpatial,record);
            SpatialMirror.SpatialOverflow.Remove(record);SpatialMirror.SpatialEntries.Remove(unit);
        }
        SpatialMissing.Clear();SpatialMaxCollisionSize=0;
        for(int i=0;i<Units.Count;i++)
        {
            UnitLegacy unit=Units[i];
            SpatialMaxCollisionSize=MathF.Max(SpatialMaxCollisionSize,unit.CollisionSize);
            if(unit.Removed||unit.FullyRemoved)continue;
            if(!SpatialMirror.SpatialEntries.TryGetValue(unit,out var record))
            {
                record=new SpatialUnitRecord{UnitLegacy=unit,Owner=unit};
                SpatialMirror.SpatialEntries.Add(unit,record);
                UpdateSpatialRecord(record,unit.Pos);
            }
            record.Order=i;
            NativeUnitSpatialRegistration.SetUnitMetadata(record,unit.PlayerId,!unit.Alive);
        }
        SpatialMaxDirty=false;SpatialUnitCount=Units.Count;SpatialVersion=UnitCollectionVersion;
    }

    void UpdateSpatialRecord(SpatialUnitRecord record,Vec2 position)
    {
        var bounds=NativeUnitSpatialRegistration.Bounds(SpatialPosition(position),
            NativeUnitSpatialRegistration.ToPathScalar(MathF.Max(1f,record.UnitLegacy.CollisionSize)));
        SpatialMirror.NativeSpatial.Relocate(record,bounds);
        var grid=SpatialMirror.NativeSpatial.Grid;
        // Managed callers can place units outside the native map. Preserve the
        // existing broad-query contract explicitly, without inventing clipped native registration.
        bool outside=bounds.MinX<0||bounds.MinY<0||bounds.MaxX>grid.BaseWidth||bounds.MaxY>grid.BaseHeight;
        bool listed=SpatialMirror.SpatialOverflow.Contains(record);
        if(outside&&!listed)SpatialMirror.SpatialOverflow.Add(record);
        else if(!outside&&listed)SpatialMirror.SpatialOverflow.Remove(record);
    }

    internal void OnSpatialUnitAdded(UnitLegacy unit)
    {
        if(SpatialMirror.NativeSpatial==null||!ReferenceEquals(SpatialMirror.SpatialTerrain,Terrain)||unit.Removed)return;
        if(!SpatialMirror.SpatialEntries.TryGetValue(unit,out var record))
        {
            record=new SpatialUnitRecord{UnitLegacy=unit,Owner=unit};
            SpatialMirror.SpatialEntries.Add(unit,record);
            UpdateSpatialRecord(record,unit.Pos);
        }
        NativeUnitSpatialRegistration.SetUnitMetadata(record,unit.PlayerId,!unit.Alive);
        SpatialMaxDirty=true;
    }

    internal void OnSpatialUnitRemoved(UnitLegacy unit)
    {
        if(SpatialMirror.NativeSpatial==null||!SpatialMirror.SpatialEntries.Remove(unit,out var record))return;
        NativeUnitSpatialRegistration.Invalidate(SpatialMirror.NativeSpatial,record);
        SpatialMirror.SpatialOverflow.Remove(record);
        SpatialMaxDirty=true;
    }

    // Transform has committed the coordinate and broad-query record already.
    // Incremental Collision/Presence migration belongs to the world, while
    // detached placement paths rebuild those registrations when reattaching.
    internal void OnUnitPositionCommitted(UnitLegacy unit, Vec2 previous)
    {
        CollisionSystem.CollisionState(this).OnUnitMoved(unit, previous);
        PathingMap?.OnUnitMoved(unit);
    }

    internal void OnSpatialPositionChanged(UnitLegacy unit,Vec2 position)
    {
        if (unit?.CargoHold.Entity != null && SceneRef.Entity is { } cargoScene)
            ET.EventSystem.Instance.Publish(cargoScene, new War3CargoFollowCarrier { Cargo = unit.CargoHold.Entity });
        if(SpatialMirror.NativeSpatial!=null&&ReferenceEquals(SpatialMirror.SpatialTerrain,Terrain)
            &&SpatialMirror.SpatialEntries.TryGetValue(unit,out var record))UpdateSpatialRecord(record,position);
    }


    public void OnUnitLifeStateChanged(UnitLegacy unit)
    { BumpUnitVersion();UpdateSpatialUnitMetadata(unit); }
    void UpdateSpatialUnitMetadata(UnitLegacy unit)
    {
        if(SpatialMirror.SpatialEntries.TryGetValue(unit,out var record))
            NativeUnitSpatialRegistration.SetUnitMetadata(record,unit.PlayerId,!unit.Alive);
    }
    public void OnUnitRemovalStateChanged(UnitLegacy unit)
    {
        BumpUnitVersion();SpatialVersion=-1;
        if(unit.Removed)OnSpatialUnitRemoved(unit);
    }

    // Broad phase only. Zero reject mask deliberately retains live units,
    // corpses, hidden units and non-pathing units for callers' existing predicates.
    public void CollectNearbyUnits(Vec2 center,float radius,List<UnitLegacy> results)
        =>CollectNearbyUnits(center,radius,results,0);

    void CollectNearbyUnits(Vec2 center,float radius,List<UnitLegacy> results,uint rejectMask)
    {
        if(radius<0||float.IsNaN(radius))return;
        EnsureSpatialIndex();
        if(float.IsPositiveInfinity(radius)||radius>256f*(int.MaxValue-1024f))
        {
            foreach(var unit in Units)if(SpatialMirror.SpatialEntries.ContainsKey(unit))results.Add(unit);
            return;
        }
        var position=SpatialPosition(center);
        var bounds=NativeUnitSpatialRegistration.Bounds(position,NativeUnitSpatialRegistration.ToPathScalar(radius));
        // Flush native lazy exits and recycle their slots before collecting snapshots.
        SpatialMirror.NativeSpatial.Grid.FlushAllBaseDirtyWords();
        using var query=SpatialMirror.NativeSpatial.Collect(bounds,rejectMask);
        var entries=query.Entries;
        for(int i=0;i<entries.Count;i++)results.Add(((SpatialUnitRecord)entries[i].Record).UnitLegacy);
        var grid=SpatialMirror.NativeSpatial.Grid;
        foreach(var record in SpatialMirror.SpatialOverflow)
        {
            if(rejectMask!=0&&((NativeAgentSpatialQuery.QueryMask(record)&rejectMask)!=0
                ||(record.State40&0x10000000u)!=0))continue;
            var b=record.Bounds1c;
            if(b.MinX>=bounds.MaxX||bounds.MinX>=b.MaxX||b.MinY>=bounds.MaxY||bounds.MinY>=b.MaxY)continue;
            // Intersections inside the map were already returned by the native query.
            if(Math.Max(0,Math.Max(b.MinX,bounds.MinX))<Math.Min(grid.BaseWidth,Math.Min(b.MaxX,bounds.MaxX))
                &&Math.Max(0,Math.Max(b.MinY,bounds.MinY))<Math.Min(grid.BaseHeight,Math.Min(b.MaxY,bounds.MaxY)))continue;
            results.Add(record.UnitLegacy);
        }
    }

    // 5dd230: op08(radius,unit+164), op18(owner), op1f. Keep native
    // spatial order; footprint/grid broad phase is not a center-distance circle.

    // Native rectangular broad phase: world coordinates are projected using
    // 040d20/03f020, then clipped/walked by 041e30. No enclosing-circle guess.
    internal void CollectRangeListenerUnits(Vec2 center,float radius,List<UnitLegacy> results)
    {
        if(radius==0||!float.IsFinite(radius))return;
        EnsureSpatialIndex();
        var position=SpatialPosition(center);
        float nativeRadius=NativeUnitSpatialRegistration.ToPathScalar(radius);
        var bounds=NativeUnitSpatialRegistration.Bounds(position,nativeRadius);
        SpatialMirror.NativeSpatial.Grid.FlushAllBaseDirtyWords();
        bool Accept(CellRecordTable.Record entry)
        {
            var unit=((SpatialUnitRecord)entry).UnitLegacy;
            return (entry.Mask34&0xff000000u)==0&&!unit.Removed
                &&RangeListenerIntersects(position,SpatialPosition(unit.Pos),nativeRadius,
                    NativeUnitSpatialRegistration.ToPathScalar(MathF.Max(1f,unit.CollisionSize)));
        }
        using var query=SpatialMirror.NativeSpatial.CollectInterference(bounds,Accept);
        foreach(var entry in query.Entries)results.Add(((SpatialUnitRecord)entry.Record).UnitLegacy);
        // Preserve the managed world contract for units placed beyond map bounds.
        foreach(var record in SpatialMirror.SpatialOverflow)
        {
            var b=record.Bounds1c;var grid=SpatialMirror.NativeSpatial.Grid;
            if(b.MinX>=bounds.MaxX||bounds.MinX>=b.MaxX||b.MinY>=bounds.MaxY||bounds.MinY>=b.MaxY)continue;
            if(Math.Max(0,Math.Max(b.MinX,bounds.MinX))<Math.Min(grid.BaseWidth,Math.Min(b.MaxX,bounds.MaxX))
                &&Math.Max(0,Math.Max(b.MinY,bounds.MinY))<Math.Min(grid.BaseHeight,Math.Min(b.MaxY,bounds.MaxY)))continue;
            if(Accept(record))results.Add(record.UnitLegacy);
        }
    }

    // 10b210: positive target volume; equal boundary and NaN reject.
    // Coordinates/radii are in the original 1/32 position domain.
    internal static bool RangeListenerIntersects(WorldPt center,WorldPt target,float radius,float volume)
    {
        if(!(volume>0))return false;
        float combined=CantPathSearchPoint.NativeAdd(radius,volume);
        return CantPathSearchPoint.NativeMultiply(combined,combined)
            >NativeAgentSpatialQuery.DistanceSquared(center,target);
    }

    // Native rectangular broad phase: world coordinates are projected using
    // 040d20/03f020, then clipped/walked by 041e30. No enclosing-circle guess.


    void RefreshSpatialWorldOrder()=>EnsureSpatialIndex();

    public void CollectNearbyUnitsInWorldOrder(Vec2 center,float radius,List<UnitLegacy> results)
    {
        int start=results.Count;
        CollectNearbyUnits(center,radius,results);
        RefreshSpatialWorldOrder();
        _spatialOrderComparison??=(a,b)=>SpatialMirror.SpatialEntries[a].Order.CompareTo(SpatialMirror.SpatialEntries[b].Order);
        CollectionsMarshal.AsSpan(results).Slice(start).Sort(_spatialOrderComparison);
    }

    public void SortUnitsBySimulationId(List<UnitLegacy> units)
    {
        RefreshSpatialWorldOrder();
        _simulationOrderComparison??=(a,b)=>
        {
            int comparison=a.SimulationId.CompareTo(b.SimulationId);
            return comparison!=0?comparison:SpatialMirror.SpatialEntries[a].Order.CompareTo(SpatialMirror.SpatialEntries[b].Order);
        };
        CollectionsMarshal.AsSpan(units).Sort(_simulationOrderComparison);
    }

    // Shared ownership index; collection edits reconcile, owner edits update
    // warm buckets locally. Unrelated UnitVersion changes do not invalidate it.
    // Alive/removed filters remain live in the callers.
    public List<UnitLegacy> UnitsForPlayer(int playerId)
    {
        if(PlayerUnitVersion!=UnitOwnershipVersion || PlayerCollectionVersion!=UnitCollectionVersion || PlayerUnitCount!=Units.Count)
        {
            PlayerIndexRebuildCount++;
            foreach(var bucket in PlayerUnits.Values)bucket.Clear();
            foreach(var ordinals in PlayerUnitOrdinals.Values)ordinals.Clear();
            for(int i=0;i<Units.Count;i++)
            {
                UnitLegacy unit=Units[i];
                if(!PlayerUnits.TryGetValue(unit.PlayerId,out var bucket))
                    PlayerUnits.Add(unit.PlayerId,bucket=new List<UnitLegacy>());
                bucket.Add(unit);
                if(!PlayerUnitOrdinals.TryGetValue(unit.PlayerId,out var ordinals))
                    PlayerUnitOrdinals.Add(unit.PlayerId,ordinals=new List<int>());
                ordinals.Add(i);
            }
            PlayerUnitVersion=UnitOwnershipVersion;PlayerCollectionVersion=UnitCollectionVersion;PlayerUnitCount=Units.Count;
        }
        if(!PlayerUnits.TryGetValue(playerId,out var result))
            PlayerUnits.Add(playerId,result=new List<UnitLegacy>());
        return result;
    }

    void UpdatePlayerIndexOwner(UnitLegacy unit,int previousPlayer)
    {
        if(PlayerCollectionVersion!=UnitCollectionVersion||PlayerUnitCount!=Units.Count
            ||PlayerUnitVersion!=UnitOwnershipVersion-1
            ||!PlayerUnits.TryGetValue(previousPlayer,out var oldBucket))return;
        int index=oldBucket.IndexOf(unit);
        if(index<0)return;
        var oldOrdinals=PlayerUnitOrdinals[previousPlayer];int ordinal=oldOrdinals[index];
        oldBucket.RemoveAt(index);oldOrdinals.RemoveAt(index);
        if(!PlayerUnits.TryGetValue(unit.PlayerId,out var bucket))PlayerUnits.Add(unit.PlayerId,bucket=new());
        if(!PlayerUnitOrdinals.TryGetValue(unit.PlayerId,out var ordinals))PlayerUnitOrdinals.Add(unit.PlayerId,ordinals=new());
        int lo=0,hi=ordinals.Count;
        while(lo<hi){int mid=(lo+hi)/2;if(ordinals[mid]<ordinal)lo=mid+1;else hi=mid;}
        bucket.Insert(lo,unit);ordinals.Insert(lo,ordinal);PlayerUnitVersion=UnitOwnershipVersion;
    }

    // Matches the live indexed world loop when a callback mutates membership,
    // ownership or order. The common path visits only the player's bucket.
    public PlayerUnitCursor UnitsForPlayerInWorldOrder(int playerId)
    {
        var units=UnitsForPlayer(playerId);
        PlayerUnitOrdinals.TryGetValue(playerId,out var ordinals);
        return new PlayerUnitCursor(this,playerId,units,ordinals);
    }

    public struct PlayerUnitCursor
    {
        readonly World _world;
        readonly int _playerId;
        readonly List<UnitLegacy> _units;
        readonly List<int> _ordinals;
        readonly long _version;
        readonly int _count;
        int _index, _worldIndex;
        bool _fallback;
        public UnitLegacy Current { get; private set; }
        internal PlayerUnitCursor(World world,int playerId,List<UnitLegacy> units,List<int> ordinals)
        {
            _world=world;_playerId=playerId;_units=units;_ordinals=ordinals;
            _version=world.UnitVersion;_count=world.Units.Count;
            _index=-1;_worldIndex=-1;_fallback=false;Current=null;
        }
        public PlayerUnitCursor GetEnumerator()=>this;
        public bool MoveNext()
        {
            _fallback|=_version!=_world.UnitVersion||_count!=_world.Units.Count;
            if(_fallback)
            {
                while(++_worldIndex<_world.Units.Count)
                {
                    UnitLegacy unit=_world.Units[_worldIndex];
                    if(unit.PlayerId!=_playerId)continue;
                    Current=unit;return true;
                }
                return false;
            }
            if(++_index>=_units.Count)return false;
            _worldIndex=_ordinals[_index];Current=_units[_index];return true;
        }
    }

    // 池化临时列表(支持嵌套查询); 用完必须 ReturnUnitList 归还。

    internal List<UnitLegacy> RentUnitList() => War3UnitListPool.Rent() ?? new List<UnitLegacy>(64);

    internal void ReturnUnitList(List<UnitLegacy> list) => War3UnitListPool.Return(list);

    // ★ 报告 W11: 光环扫描(每 2s/每光环)借用的候选列表。
    //   与 RentUnitList 共用同一个池 —— 池本身已支持嵌套查询, 光环在遍历中
    //   触发别的空间查询(如 CreateBuff/AddAbility 内部)不会互相干扰。
    //   公开这两个包装是为了让 AuraAbility 不必依赖 internal 可见性。
    public List<UnitLegacy> RentUnitListForAura() => RentUnitList();
    public void ReturnUnitListForAura(List<UnitLegacy> list) => ReturnUnitList(list);
}
