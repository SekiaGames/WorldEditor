﻿using System;
using System.Collections.Generic;
using System.Linq;
namespace ET.OpenWC3.Pathing;

// Request-owned route/quota identity. Each member still owns and advances an
// independent CLrPath. Native 117710 selects the member's +a4 record from
// request+78 or target-mover+98; request+f4 is a distinct object payload.
// The request route owns separate coarse/fine buffers and its own lifecycle.

[ET.EnableClass]
internal sealed class MovementRequest
    {
    const int RequestFineBudget = 5000;
    internal MovementRequest(int groupId = 0, int requestId = 0, int tick = 0)
        => ResetForReuse(groupId, requestId, tick);

    bool _hasRouteCapableMember;
    int _tier = 3;
    uint _fineStamp;
    bool _hasObjectAnchor;
    internal bool HasObjectAnchor => _hasObjectAnchor;
    int _lastBatchTick = int.MinValue;
    int _lastRouteTick = int.MinValue;
    List<Vec2> _waypoints;
    IReadOnlyList<PathSpecialEdge> _specialEdges;
    int _waypointCursor = -1;
    List<Vec2> _fineWaypoints;
    int _fineCursor = -1;
    NativeFineSlotCursor? _nativeFineCursor;
    bool _reachedCommandTarget;
    Vec2 _activeCommandTarget;
    int _lastCommandTargetUpdateTick = int.MinValue;
    CProximityMap _activeMapForPublish;

    internal void ReleaseRetainedReferences()
    {
        _waypoints = null;
        _specialEdges = null;
        _fineWaypoints = null;
        _nativeFineCursor = null;
        _activeMapForPublish = null;
        TargetRecord = null;
        ObjectRequestRecord = null;
    }

    internal void ResetForReuse(int groupId = 0, int requestId = 0, int tick = 0)
    {
        ReleaseRetainedReferences();
        _hasRouteCapableMember = false;
        _tier = 3;
        _fineStamp = 0;
        _hasObjectAnchor = false;
        _lastBatchTick = int.MinValue;
        _lastRouteTick = int.MinValue;
        _waypointCursor = -1;
        _fineCursor = -1;
        _reachedCommandTarget = false;
        _activeCommandTarget = default;
        _lastCommandTargetUpdateTick = int.MinValue;
        Age = 0;
        Protected = false;
        Generation = 0;
        HasTarget = false;
        CurrentTarget = default;
        IsFinalTarget = false;
        CurrentTargetIsConnector = false;
        LastBudgetExhausted = false;
        LastCoarseCollisionSize = 0;
        LastRefreshFailed = false;
        LastUpdateReusedRoute = false;
        LastRefreshEligible = false;
        (Identity as War3MovementReservation)?.Dispose();
        Identity = null;
        _groupId = groupId;
        _requestId = requestId;
        _createdTick = tick;
    }

    // Native code propagates one Movement pointer. A stable reference models
    // that identity without conflating it with any member CLrPath.
    internal object Identity { get; private set; }
    int _groupId, _requestId, _createdTick;

    internal War3MovementReservation EnsureIdentity(World world)
    {
        if (Identity is War3MovementReservation existing) return existing;
        if (world == null) return null;
        War3MovementReservation created = world.Scene.AddChild<War3MovementReservation>();
        created.GroupId = _groupId;
        created.RequestId = _requestId;
        created.CreatedTick = _createdTick;
        Identity = created;
        return created;
    }

    // 诊断: 配额门 owner 身份的溯源标签, 不参与任何判定 (等价于匿名 object 键)。

    internal bool RouteCapable => _hasRouteCapableMember;
    internal int Tier => _tier;
    internal CPathingFootprint TargetRecord { get; private set; }
    // 03d3e0 -> 11a240: object-specific request payload, separate from
    // the independently selected 117710 record supplied to fine search.
    internal CPathingFootprint ObjectRequestRecord { get; private set; }
    internal void SetObjectRequestRecord(CPathingFootprint record) => ObjectRequestRecord=record;
    internal uint Age { get; private set; }
    internal bool Protected { get; private set; }
    internal int Generation { get; private set; }
    internal bool HasTarget { get; private set; }
    internal Vec2 CurrentTarget { get; private set; }
    internal bool IsFinalTarget { get; private set; }
    internal bool CurrentTargetIsConnector { get; private set; }
    internal bool LastBudgetExhausted { get; private set; }
    internal float LastCoarseCollisionSize { get; private set; }
    internal bool LastRefreshFailed { get; private set; }
    internal bool LastUpdateReusedRoute { get; private set; }
    internal bool LastRefreshEligible { get; private set; }
    // 119560's second output is set only when 114590 allows the refresh and
    // the consumed request fine cursor is zero. Connector routes still use
    // the managed typed-edge path until native landing is wired through.
    internal bool LastNotifyEndpoint => LastRefreshEligible
        && (_nativeFineCursor?.Cursor == 0 ||
            (_nativeFineCursor == null && IsFinalTarget));
    internal int NativeFineCursorIndex => _nativeFineCursor?.Cursor ?? -1;
    internal int NativeFineSlotCount => _nativeFineCursor?.Slots.Count ?? 0;
    internal bool HasInteriorNativeFineCursor => _nativeFineCursor is { } nativeFineCursor
        && nativeFineCursor.Cursor > 0
        && nativeFineCursor.Cursor < nativeFineCursor.Slots.Count;
    internal Vec2 ActiveCommandTarget => _activeCommandTarget;
    internal string DebugState => $"capable={RouteCapable} age={Age} protected={Protected} "
        + $"generation={Generation} target={(HasTarget ? CurrentTarget : null)} "
        + $"final={IsFinalTarget} coarse={_waypointCursor}/{_waypoints?.Count ?? _nativeFineCursor?.Slots.Count ?? 0} "
        + $"fine={_fineCursor}/{_fineWaypoints?.Count ?? 0} "
        + $"nativeFine={_nativeFineCursor?.Cursor ?? -1}/{_nativeFineCursor?.Slots.Count ?? 0} "
        + $"lastRouteTick={_lastRouteTick}";

    internal string DebugNativeFineWindow
    {
        get
        {
            if (_nativeFineCursor is not { } nativeFineCursor) return "<none>";
            int cursor = nativeFineCursor.Cursor;
            int first = Math.Max(0, cursor - 2);
            int last = Math.Min(nativeFineCursor.Slots.Count - 1, cursor + 2);
            return string.Join(';', Enumerable.Range(first, last - first + 1).Select(i =>
            {
                Vec2 slot = nativeFineCursor.Slots[i];
                return $"{i}:({slot.X:R},{slot.Y:R})";
            }));
        }
    }

    internal void Register(bool routeCapable, int tier)
    {
        if (!routeCapable) return;
        _hasRouteCapableMember = true;
        tier = Math.Clamp(tier, 0, 3);
        if (tier < _tier) _tier = tier;
    }

    internal void SetTargetRecord(CPathingFootprint record) => TargetRecord = record;

    internal void BeginBatch(int tick)
    {
        if (_lastBatchTick == tick) return;
        _lastBatchTick = tick;
        Age = unchecked(Age + 1u);
    }

    internal void InstallSuccessfulRefresh()
    {
        Age = 0;
        Protected = true;
        Generation++;
    }

    internal bool Update(World world, UnitLegacy anchor, Vec2 commandTarget,
        IReadOnlyList<UnitLegacy> members, bool advanceTarget, int tick,
        float groupCollisionSize = 0f, UnitLegacy targetObject = null)
    {
        LastUpdateReusedRoute = false;
        if (_lastRouteTick == tick || !_hasRouteCapableMember
            || world == null || anchor == null) return false;
        _lastRouteTick = tick;
        // 119560 -> 1185b0 -> 115200 runs even when the fine buffer is reused.
        // Managed references are not recycled handles; Removed invalidates the
        // object. Death/IsBuilding and PathTex are separate from handle validity.
        bool hasObjectAnchor = targetObject != null && !targetObject.Removed
            && !targetObject.FullyRemoved;
        if (_hasObjectAnchor != hasObjectAnchor)
        {
            if (Identity != null) world.PathingWork.Release(Identity);
            _hasObjectAnchor = hasObjectAnchor;
            // 115200 preserves Route+80; changing pools cannot bypass its slot.
        }
        if (!PrepareCommandTarget(world, commandTarget, tick)) return false;
        commandTarget = _activeCommandTarget;

        bool needsRoute = _waypointCursor < 0
            || (_waypoints == null && _nativeFineCursor == null);
        War3MovementReservation identity = EnsureIdentity(world);
        identity.NeedsRoute = needsRoute;
        identity.LastDriveTick = tick;
        if (!LastRefreshEligible && !needsRoute)
        {
            LastUpdateReusedRoute = HasTarget;
            return false;
        }
        if (!needsRoute && advanceTarget)
        {
            if (IsFinalTarget) return false;
            if (TryAdvancePublishedTarget(world, anchor, commandTarget, members))
                return true;
            // The fine buffer could not advance this coarse frontier. Native
            // CLrPath escalates back to coarse reroute; leaving the request
            // attached to the failed segment would make it wait forever.
            needsRoute = true;
        }
        if (!needsRoute)
        {
            LastUpdateReusedRoute = HasTarget;
            return false;
        }

        float collisionSize = groupCollisionSize > 0f
            ? groupCollisionSize : MaxCollisionSize(anchor, members);
        LastCoarseCollisionSize = collisionSize;
        PathResult? result = RunCoarseSearch(world, anchor, commandTarget,
            collisionSize, tick);
        if (result == null)
        {
            // 0x6f119560 returning 0: hold this frame, keep the publication.
            // Latch for the member terminal window; RearmFailedRefresh re-arms.
            LastRefreshFailed = true;
            return false;
        }
        PathResult route = result.Value;
        if (route.Points is not { Count: > 0 }
            && route.NativeFineSlots is not { Count: > 0 })
        {
            ResetFailedRefresh(world, anchor, commandTarget,
                "request-search-no-points", route);
            return false;
        }
        return InstallRouteAndPublish(world, anchor, commandTarget, members, route);
    }

    bool PrepareCommandTarget(World world, Vec2 commandTarget, int tick)
    {
        bool commandChanged = _activeMapForPublish != null
            && !SameNativeTargetCoordinate(world.PathingMap,
                commandTarget, _activeCommandTarget);
        LastRefreshEligible = !commandChanged;
        if (commandChanged)
        {
            if (tick - _lastCommandTargetUpdateTick <= 9)
                return !LastRefreshFailed;
            LastRefreshEligible = true;
            _waypoints = null;
            _specialEdges = null;
            _waypointCursor = -1;
            _fineWaypoints = null;
            _fineCursor = -1;
            _nativeFineCursor = null;
            _reachedCommandTarget = false;
            HasTarget = false;
            IsFinalTarget = false;
            CurrentTargetIsConnector = false;
            LastRefreshFailed = false;
            Protected = false;
        }
        if (commandChanged || _activeMapForPublish == null)
            _activeCommandTarget = commandTarget;
        if (commandChanged || _activeMapForPublish == null)
            _lastCommandTargetUpdateTick = tick;
        _activeMapForPublish = world.PathingMap;
        return !LastRefreshFailed;
    }

    // 原生请求搜索失败不保存跨帧失败位: 本帧成员可以停让, 下一帧
    // 6f119560 仍会重试。细槽的 10-tick 节拍由搜索入口自身维护。
    internal void RearmFailedRefresh()
    {
        if (!LastRefreshFailed) return;
        LastRefreshFailed = false;
    }

    // 118c40 -> 115ef0(1,1): after the request's member slots have been
    // reset, rewind the live request fine cursor and publish its new point.
    // This is the pending-point tail, distinct from a fresh A* search.
    internal bool RearmPendingFrontier(World world)
    {
        if (!HasInteriorNativeFineCursor || world == null) return false;
        if (_nativeFineCursor is { } nativeFineCursor) nativeFineCursor.ResetFrontier();
        return PublishNativeFineTarget(world, _activeCommandTarget,
            protect: false);
    }

    // The published point is the remote half of the typed sentinel. Request
    // entry completion consumes that point; the request's newly selected
    // physical anchor is already on the remote side and must not be required
    // to stand in the source connector cell a second time.
    bool TryAdvancePublishedTarget(World world, UnitLegacy anchor, Vec2 commandTarget,
        IReadOnlyList<UnitLegacy> members)
    {
        if (_nativeFineCursor != null)
        {
            if (_nativeFineCursor is { } nativeFineCursor) nativeFineCursor.ResetFrontier();
            return PublishNativeFineTarget(world, commandTarget, protect: false);
        }
        if (CurrentTargetIsConnector
            && ConnectorEndingAt(_waypointCursor) != null)
        {
            _waypointCursor++;
            CurrentTargetIsConnector = false;
            _fineWaypoints = null;
            _fineCursor = -1;
        }
        if (TryPublishFine(anchor.Pos, commandTarget, protect: false)) return true;
        return TryRefineAndPublish(world, anchor, commandTarget, members,
            protect: false);
    }

    // A closest local partial can repeatedly lead back to the same cliff.
    PathResult? RunCoarseSearch(World world, UnitLegacy anchor,
        Vec2 commandTarget, float collisionSize, int tick)
    {
        if (!War3PathingWorkSystem.TryEnterSearchSlot(ref _fineStamp,
                unchecked((uint)tick)))
            return null;
        if (!world.PathingWork.TryAcquire(EnsureIdentity(world), RequestFineBudget,
                PathingWorkKind.Fine, anchor.PlayerId & 0xf,
                hasObjectAnchor: _hasObjectAnchor)
            && (!anchor.IsHero || !world.PathingWork.TryAcquire(EnsureIdentity(world), RequestFineBudget,
                PathingWorkKind.Fine, anchor.PlayerId & 0xf,
                quotaGated: false, hasObjectAnchor: _hasObjectAnchor)))
        {
            _fineStamp = 0;
            return null;
        }
        int grantedBudget = world.PathingWork.CurrentSearchBudget;
        PathResult result;
        long reqStart = System.Diagnostics.Stopwatch.GetTimestamp();
        try
        {
            result = world.CLrPathingAcc.FindMovementPath(anchor.Pos,
                commandTarget, anchor.MovementType, collisionSize, anchor, TargetRecord,
                grantedBudget, physicalContactEdge: true, nativeFineSlotsOnly: true);
        }
        finally
        {
            world.CLrPathingAcc.MovementRequestTicks +=
                System.Diagnostics.Stopwatch.GetTimestamp()-reqStart;
        }
        var acc = world.CLrPathingAcc;
        acc.MovementSearches++;
        if (result.ReachedGoal) acc.MovementReached++;
        if (result.BudgetExhausted) acc.MovementExhausted++;
        if (grantedBudget >= 4096)
        {
            acc.MovementBigSearches++;
            if (result.ReachedGoal) acc.MovementBigReached++;
            acc.MovementBigExpanded += result.ExpandedNodes;
        }
        world.PathingWork.CompleteSearch(result.ExpandedNodes);
        if (result.ExpandedNodes < 0x20) _fineStamp = 0;
        LastBudgetExhausted |= result.BudgetExhausted;
        return result;
    }

    bool InstallRouteAndPublish(World world, UnitLegacy anchor, Vec2 commandTarget,
        IReadOnlyList<UnitLegacy> members, PathResult result)
    {
        _waypoints = result.Points;

        _specialEdges = result.SpecialEdges;
        _reachedCommandTarget = result.ReachedGoal;
        // Native 113380 installs the goal->start table via 114fc0. The first
        // 115ef0 rewinds it through 112580, then 1144c0 selects the point.
        // Keep typed connector routes on the existing landing path for now.
        if (result.NativeFineSlots is { Count: > 0 }
            && result.SpecialEdges is not { Count: > 0 })
        {
            _waypointCursor = 0;
            NativeFineSlotCursor cursor = new(result.NativeFineSlots);
            cursor.InstallSearchResult();
            cursor.ResetFrontier();
            _nativeFineCursor = cursor;
            // This cursor owns all subsequent reads. The ordinary point list is
            // not consumed by this branch; needsRoute also accepts the cursor.
            _waypoints = null;
            return PublishNativeFineTarget(world, commandTarget, protect: true);
        }
        _nativeFineCursor = null;
        int first = 0;
        while (first < _waypoints.Count
            && (Vec2.Dist(anchor.Pos, _waypoints[first]) <= CLrPath.GoalTolerance
                || SamePathingCell(world.PathingMap, anchor.Pos, _waypoints[first])))
            first++;
        if (first >= _waypoints.Count)
        {
            _waypointCursor = _waypoints.Count;
            return Publish(result.ReachedGoal ? commandTarget : _waypoints[^1],
                result.ReachedGoal, protect: true);
        }

        _waypointCursor = first;
        _fineWaypoints = null;
        _fineCursor = -1;
        if (TryRefineAndPublish(world, anchor, commandTarget, members,
                protect: true)) return true;
        ResetFailedRefresh(world, anchor, commandTarget,
            "route-no-publishable-frontier", result,
            preservePublishedTarget: true);
        return false;
    }

    bool TryRefineAndPublish(World world, UnitLegacy anchor, Vec2 commandTarget,
        IReadOnlyList<UnitLegacy> members, bool protect)
    {
        if (_waypoints == null || _waypointCursor < 0) return false;
        // The request publisher is consumed by CAbilityMove's native 0.8-cell
        // movement-arrival radius, not by CLrPath's internal 0.49-cell node
        // tolerance. Once a published coarse frontier is inside that request
        // radius it must not be refined and published again.
        while (_waypointCursor < _waypoints.Count
            && (Vec2.Dist(anchor.Pos, _waypoints[_waypointCursor])
                    <= MovementExecution.NativeMovementArrivalRadius
                || SamePathingCell(world.PathingMap, anchor.Pos,
                    _waypoints[_waypointCursor])))
            _waypointCursor++;
        if (_waypointCursor >= _waypoints.Count)
        {
            if (!_reachedCommandTarget) return false;
            return Publish(commandTarget, finalTarget: true, protect);
        }

        PathSpecialEdge? connector = ConnectorEndingAt(_waypointCursor);
        if (connector is PathSpecialEdge special)
        {
            if (!world.PathingMap.TryGetActiveConnector(
                    special.ConnectorId, out UnitLegacy gate)
                || !ReferenceEquals(gate, special.Gate)
                || world.PathingMap.ConnectorIdAt(
                    world.PathingMap.CellX(anchor.Pos.X),
                    world.PathingMap.CellY(anchor.Pos.Y)) != special.ConnectorId)
            {
                ResetFailedRefresh(world, anchor, commandTarget,
                    "connector-no-longer-active", PathResult.Empty);
                return false;
            }
            return Publish(_waypoints[_waypointCursor], finalTarget: false,
                protect: protect, connectorTarget: true);
        }

        int segmentCursor = CLrPathSystem.SelectArcLengthWaypoint(
            _waypoints, _waypointCursor, anchor.Pos);

        segmentCursor = ClampBeforeConnector(_waypointCursor, segmentCursor);
        Vec2 segmentGoal = _waypoints[segmentCursor];
        var fine = new PathResult(new List<Vec2> { segmentGoal }, true, 0, false);

        LastBudgetExhausted |= fine.BudgetExhausted;
        if (fine.Points == null || fine.Points.Count == 0)
        {
            ResetFailedRefresh(world, anchor, commandTarget,
                "segment-fine-no-progress", fine);
            return false;
        }

        if (!fine.ReachedGoal
            && (Vec2.Dist(anchor.Pos, fine.Points[^1])
                    <= MovementExecution.NativeMovementArrivalRadius
                || SamePathingCell(world.PathingMap, anchor.Pos,
                    fine.Points[^1])))
        {
            _fineWaypoints = null;
            _fineCursor = -1;
            return Publish(commandTarget, finalTarget: true, protect);
        }

        _fineWaypoints = fine.Points;
        _fineCursor = 0;
        while (_fineCursor < _fineWaypoints.Count
            && (Vec2.Dist(anchor.Pos, _fineWaypoints[_fineCursor])
                    <= CLrPath.GoalTolerance
                || SamePathingCell(world.PathingMap, anchor.Pos,
                    _fineWaypoints[_fineCursor])))
            _fineCursor++;

        if (fine.ReachedGoal) _waypointCursor = segmentCursor + 1;
        return TryPublishFine(anchor.Pos, commandTarget, protect);
    }

    bool PublishNativeFineTarget(World world, Vec2 commandTarget, bool protect)
    {
        if (_nativeFineCursor is not { } nativeFineCursor) return false;
        Vec2 target = nativeFineCursor.SelectWorldTarget(commandTarget,
            new Vec2(world.Terrain.OriginX, world.Terrain.OriginY), 64f);
        return Publish(target, finalTarget: nativeFineCursor.Cursor == 0,
            protect: protect);
    }

    PathSpecialEdge? ConnectorEndingAt(int pointIndex)
    {
        if (_specialEdges == null) return null;
        foreach (PathSpecialEdge edge in _specialEdges)
            if (edge.DestinationPointIndex == pointIndex)
                return edge;
        return null;
    }

    int ClampBeforeConnector(int firstPointIndex, int selectedPointIndex)
    {
        if (_specialEdges == null) return selectedPointIndex;
        int clamped = selectedPointIndex;
        foreach (PathSpecialEdge edge in _specialEdges)
        {
            if (edge.SourcePointIndex >= firstPointIndex
                && edge.SourcePointIndex < clamped
                && edge.DestinationPointIndex <= selectedPointIndex)
                clamped = edge.SourcePointIndex;
        }
        return clamped;
    }

    bool TryPublishFine(Vec2 anchorPos, Vec2 commandTarget, bool protect)
    {
        while (_fineWaypoints != null && _fineCursor < _fineWaypoints.Count
            && Vec2.Dist(anchorPos, _fineWaypoints[_fineCursor])
                <= MovementExecution.NativeMovementArrivalRadius)
            _fineCursor++;
        if (_fineWaypoints == null || _fineCursor >= _fineWaypoints.Count)
        {
            _fineWaypoints = null;
            _fineCursor = -1;
            return false;
        }

        _fineCursor = CLrPathSystem.SelectArcLengthWaypoint(_fineWaypoints, _fineCursor);
        Vec2 target = _fineWaypoints[_fineCursor];
        bool final = _reachedCommandTarget
            && _waypointCursor >= (_waypoints?.Count ?? 0)
            && _fineCursor == _fineWaypoints.Count - 1;
        if (!Publish(final ? commandTarget : target, final, protect))
            return false;
        _fineCursor++;
        return true;
    }

    static float MaxCollisionSize(UnitLegacy anchor, IReadOnlyList<UnitLegacy> members)
    {
        float collisionSize = anchor.CollisionSize;
        if (members != null)
            for (int i = 0; i < members.Count; i++)
            {
                UnitLegacy member = members[i];
                if (member != null && member.CollisionSize > collisionSize)
                    collisionSize = member.CollisionSize;
            }
        return collisionSize;
    }

    void ResetFailedRefresh(World world, UnitLegacy anchor, Vec2 commandTarget,
        string reason, PathResult result, bool preservePublishedTarget = false)
    {
        LastRefreshFailed = true;
        Vec2? endpoint = result.Points is { Count: > 0 }
            ? result.Points[^1]
            : result.NativeFineSlots is { Count: > 0 }
            ? result.NativeFineSlots[0] : null;
        string previousText = HasTarget ? CurrentTarget.ToString() : "<none>";
        string endpointText = endpoint.HasValue ? endpoint.Value.ToString() : "<none>";
        {}
        _waypoints = null;
        _specialEdges = null;
        _waypointCursor = -1;
        _fineWaypoints = null;
        _fineCursor = -1;
        _nativeFineCursor = null;
        if (!preservePublishedTarget)
        {
            HasTarget = false;
            IsFinalTarget = false;
            CurrentTargetIsConnector = false;
        }
        Protected = false;
    }

    bool Publish(Vec2 target, bool finalTarget, bool protect,
        bool connectorTarget = false)
    {
        LastRefreshFailed = false;
        CurrentTarget = target;
        HasTarget = true;
        IsFinalTarget = finalTarget;
        CurrentTargetIsConnector = connectorTarget;
        Age = 0;
        Protected = protect;
        Generation++;
        return true;
    }

    static bool SamePathingCell(CProximityMap map, Vec2 a, Vec2 b) =>
        map != null && map.CellX(a.X) == map.CellX(b.X)
            && map.CellY(a.Y) == map.CellY(b.Y);

    internal static bool SameNativeTargetCoordinate(CProximityMap map,
        Vec2 a, Vec2 b) => map != null
        && (map.CellX(a.X) >> 1) == (map.CellX(b.X) >> 1)
        && (map.CellY(a.Y) >> 1) == (map.CellY(b.Y) >> 1);

    internal static (bool RouteCapable, int Tier) SelectCategory(
        IEnumerable<(bool RouteCapable, int Tier)> members)
    {
        var route = new MovementRequest();
        if (members != null)
            foreach ((bool routeCapable, int tier) in members)
                route.Register(routeCapable, tier);
        return (route.RouteCapable, route.Tier);
    }
}
