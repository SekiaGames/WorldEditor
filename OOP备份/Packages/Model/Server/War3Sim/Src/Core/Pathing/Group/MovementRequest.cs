using System;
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
        => this.ResetForReuse(groupId, requestId, tick);

    internal struct RouteState
    {
        public bool HasRouteCapableMember;
        public int Tier;
        public uint FineStamp;
        public bool HasObjectAnchor;
        public int LastBatchTick;
        public int LastRouteTick;
        public List<Vec2> Waypoints;
        public IReadOnlyList<PathSpecialEdge> SpecialEdges;
        public int WaypointCursor;
        public List<Vec2> FineWaypoints;
        public int FineCursor;
        public NativeFineSlotCursor? NativeFineCursor;
        public bool ReachedCommandTarget;
        public Vec2 ActiveCommandTarget;
        public int LastCommandTargetUpdateTick;
        public CProximityMap ActiveMapForPublish;
    }
    internal RouteState _route = new()
    {
        Tier = 3,
        LastBatchTick = int.MinValue,
        LastRouteTick = int.MinValue,
        WaypointCursor = -1,
        FineCursor = -1,
        LastCommandTargetUpdateTick = int.MinValue,
    };
    internal bool HasObjectAnchor => _route.HasObjectAnchor;



    // Native code propagates one Movement pointer. A stable reference models
    // that identity without conflating it with any member CLrPath.
    internal object Identity { get; set; }
    internal int _groupId, _requestId, _createdTick;


    // 诊断: 配额门 owner 身份的溯源标签, 不参与任何判定 (等价于匿名 object 键)。

    internal bool RouteCapable => _route.HasRouteCapableMember;
    internal int Tier => _route.Tier;
    internal CPathingFootprint TargetRecord { get; set; }
    // 03d3e0 -> 11a240: object-specific request payload, separate from
    // the independently selected 117710 record supplied to fine search.
    internal CPathingFootprint ObjectRequestRecord { get; set; }
    internal void SetObjectRequestRecord(CPathingFootprint record) => ObjectRequestRecord=record;
    internal uint Age { get; set; }
    internal bool Protected { get; set; }
    internal int Generation { get; set; }
    internal bool HasTarget { get; set; }
    internal Vec2 CurrentTarget { get; set; }
    internal bool IsFinalTarget { get; set; }
    internal bool CurrentTargetIsConnector { get; set; }
    internal bool LastBudgetExhausted { get; set; }
    internal float LastCoarseCollisionSize { get; set; }
    internal bool LastRefreshFailed { get; set; }
    internal bool LastUpdateReusedRoute { get; set; }
    internal bool LastRefreshEligible { get; set; }
    // 119560's second output is set only when 114590 allows the refresh and
    // the consumed request fine cursor is zero. Connector routes still use
    // the managed typed-edge path until native landing is wired through.
    internal bool LastNotifyEndpoint => LastRefreshEligible
        && (_route.NativeFineCursor?.Cursor == 0 ||
            (_route.NativeFineCursor == null && IsFinalTarget));
    internal int NativeFineCursorIndex => _route.NativeFineCursor?.Cursor ?? -1;
    internal int NativeFineSlotCount => _route.NativeFineCursor?.Slots.Count ?? 0;
    internal bool HasInteriorNativeFineCursor => _route.NativeFineCursor is { } nativeFineCursor
        && nativeFineCursor.Cursor > 0
        && nativeFineCursor.Cursor < nativeFineCursor.Slots.Count;
    internal Vec2 ActiveCommandTarget => _route.ActiveCommandTarget;
    internal string DebugState => $"capable={RouteCapable} age={Age} protected={Protected} "
        + $"generation={Generation} target={(HasTarget ? CurrentTarget : null)} "
        + $"final={IsFinalTarget} coarse={_route.WaypointCursor}/{_route.Waypoints?.Count ?? _route.NativeFineCursor?.Slots.Count ?? 0} "
        + $"fine={_route.FineCursor}/{_route.FineWaypoints?.Count ?? 0} "
        + $"nativeFine={_route.NativeFineCursor?.Cursor ?? -1}/{_route.NativeFineCursor?.Slots.Count ?? 0} "
        + $"lastRouteTick={_route.LastRouteTick}";

    internal string DebugNativeFineWindow
    {
        get
        {
            if (_route.NativeFineCursor is not { } nativeFineCursor) return "<none>";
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


    internal void SetTargetRecord(CPathingFootprint record) => TargetRecord = record;




    internal bool PrepareCommandTarget(World world, Vec2 commandTarget, int tick)
    {
        bool commandChanged = _route.ActiveMapForPublish != null
            && !SameNativeTargetCoordinate(world.PathingMap,
                commandTarget, _route.ActiveCommandTarget);
        LastRefreshEligible = !commandChanged;
        if (commandChanged)
        {
            if (tick - _route.LastCommandTargetUpdateTick <= 9)
                return !LastRefreshFailed;
            LastRefreshEligible = true;
            _route.Waypoints = null;
            _route.SpecialEdges = null;
            _route.WaypointCursor = -1;
            _route.FineWaypoints = null;
            _route.FineCursor = -1;
            _route.NativeFineCursor = null;
            _route.ReachedCommandTarget = false;
            HasTarget = false;
            IsFinalTarget = false;
            CurrentTargetIsConnector = false;
            LastRefreshFailed = false;
            Protected = false;
        }
        if (commandChanged || _route.ActiveMapForPublish == null)
            _route.ActiveCommandTarget = commandTarget;
        if (commandChanged || _route.ActiveMapForPublish == null)
            _route.LastCommandTargetUpdateTick = tick;
        _route.ActiveMapForPublish = world.PathingMap;
        return !LastRefreshFailed;
    }

    // 原生请求搜索失败不保存跨帧失败位: 本帧成员可以停让, 下一帧
    // 6f119560 仍会重试。细槽的 10-tick 节拍由搜索入口自身维护。

    // 118c40 -> 115ef0(1,1): after the request's member slots have been
    // reset, rewind the live request fine cursor and publish its new point.
    // This is the pending-point tail, distinct from a fresh A* search.

    // The published point is the remote half of the typed sentinel. Request
    // entry completion consumes that point; the request's newly selected
    // physical anchor is already on the remote side and must not be required
    // to stand in the source connector cell a second time.
    internal bool TryAdvancePublishedTarget(World world, UnitLegacy anchor, Vec2 commandTarget,
        IReadOnlyList<UnitLegacy> members)
    {
        if (_route.NativeFineCursor != null)
        {
            if (_route.NativeFineCursor is { } nativeFineCursor) nativeFineCursor.ResetFrontier();
            return PublishNativeFineTarget(world, commandTarget, protect: false);
        }
        if (CurrentTargetIsConnector
            && ConnectorEndingAt(_route.WaypointCursor) != null)
        {
            _route.WaypointCursor++;
            CurrentTargetIsConnector = false;
            _route.FineWaypoints = null;
            _route.FineCursor = -1;
        }
        if (TryPublishFine(anchor.Pos, commandTarget, protect: false)) return true;
        return TryRefineAndPublish(world, anchor, commandTarget, members,
            protect: false);
    }

    // A closest local partial can repeatedly lead back to the same cliff.
    internal PathResult? RunCoarseSearch(World world, UnitLegacy anchor,
        Vec2 commandTarget, float collisionSize, int tick)
    {
        if (!War3PathingWorkSystem.TryEnterSearchSlot(ref _route.FineStamp,
                unchecked((uint)tick)))
            return null;
        if (!world.PathingWork.TryAcquire(this.EnsureIdentity(world), RequestFineBudget,
                PathingWorkKind.Fine, anchor.PlayerId & 0xf,
                hasObjectAnchor: _route.HasObjectAnchor)
            && (!anchor.IsHero || !world.PathingWork.TryAcquire(this.EnsureIdentity(world), RequestFineBudget,
                PathingWorkKind.Fine, anchor.PlayerId & 0xf,
                quotaGated: false, hasObjectAnchor: _route.HasObjectAnchor)))
        {
            _route.FineStamp = 0;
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
        if (result.ExpandedNodes < 0x20) _route.FineStamp = 0;
        LastBudgetExhausted |= result.BudgetExhausted;
        return result;
    }

    internal bool InstallRouteAndPublish(World world, UnitLegacy anchor, Vec2 commandTarget,
        IReadOnlyList<UnitLegacy> members, PathResult result)
    {
        _route.Waypoints = result.Points;

        _route.SpecialEdges = result.SpecialEdges;
        _route.ReachedCommandTarget = result.ReachedGoal;
        // Native 113380 installs the goal->start table via 114fc0. The first
        // 115ef0 rewinds it through 112580, then 1144c0 selects the point.
        // Keep typed connector routes on the existing landing path for now.
        if (result.NativeFineSlots is { Count: > 0 }
            && result.SpecialEdges is not { Count: > 0 })
        {
            _route.WaypointCursor = 0;
            NativeFineSlotCursor cursor = new(result.NativeFineSlots);
            cursor.InstallSearchResult();
            cursor.ResetFrontier();
            _route.NativeFineCursor = cursor;
            // This cursor owns all subsequent reads. The ordinary point list is
            // not consumed by this branch; needsRoute also accepts the cursor.
            _route.Waypoints = null;
            return PublishNativeFineTarget(world, commandTarget, protect: true);
        }
        _route.NativeFineCursor = null;
        int first = 0;
        while (first < _route.Waypoints.Count
            && (Vec2.Dist(anchor.Pos, _route.Waypoints[first]) <= CLrPath.GoalTolerance
                || SamePathingCell(world.PathingMap, anchor.Pos, _route.Waypoints[first])))
            first++;
        if (first >= _route.Waypoints.Count)
        {
            _route.WaypointCursor = _route.Waypoints.Count;
            return Publish(result.ReachedGoal ? commandTarget : _route.Waypoints[^1],
                result.ReachedGoal, protect: true);
        }

        _route.WaypointCursor = first;
        _route.FineWaypoints = null;
        _route.FineCursor = -1;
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
        if (_route.Waypoints == null || _route.WaypointCursor < 0) return false;
        // The request publisher is consumed by CAbilityMove's native 0.8-cell
        // movement-arrival radius, not by CLrPath's internal 0.49-cell node
        // tolerance. Once a published coarse frontier is inside that request
        // radius it must not be refined and published again.
        while (_route.WaypointCursor < _route.Waypoints.Count
            && (Vec2.Dist(anchor.Pos, _route.Waypoints[_route.WaypointCursor])
                    <= MovementExecution.NativeMovementArrivalRadius
                || SamePathingCell(world.PathingMap, anchor.Pos,
                    _route.Waypoints[_route.WaypointCursor])))
            _route.WaypointCursor++;
        if (_route.WaypointCursor >= _route.Waypoints.Count)
        {
            if (!_route.ReachedCommandTarget) return false;
            return Publish(commandTarget, finalTarget: true, protect);
        }

        PathSpecialEdge? connector = ConnectorEndingAt(_route.WaypointCursor);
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
            return Publish(_route.Waypoints[_route.WaypointCursor], finalTarget: false,
                protect: protect, connectorTarget: true);
        }

        int segmentCursor = CLrPathSystem.SelectArcLengthWaypoint(
            _route.Waypoints, _route.WaypointCursor, anchor.Pos);

        segmentCursor = ClampBeforeConnector(_route.WaypointCursor, segmentCursor);
        Vec2 segmentGoal = _route.Waypoints[segmentCursor];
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
            _route.FineWaypoints = null;
            _route.FineCursor = -1;
            return Publish(commandTarget, finalTarget: true, protect);
        }

        _route.FineWaypoints = fine.Points;
        _route.FineCursor = 0;
        while (_route.FineCursor < _route.FineWaypoints.Count
            && (Vec2.Dist(anchor.Pos, _route.FineWaypoints[_route.FineCursor])
                    <= CLrPath.GoalTolerance
                || SamePathingCell(world.PathingMap, anchor.Pos,
                    _route.FineWaypoints[_route.FineCursor])))
            _route.FineCursor++;

        if (fine.ReachedGoal) _route.WaypointCursor = segmentCursor + 1;
        return TryPublishFine(anchor.Pos, commandTarget, protect);
    }

    internal bool PublishNativeFineTarget(World world, Vec2 commandTarget, bool protect)
    {
        if (_route.NativeFineCursor is not { } nativeFineCursor) return false;
        Vec2 target = nativeFineCursor.SelectWorldTarget(commandTarget,
            new Vec2(world.Terrain.OriginX, world.Terrain.OriginY), 64f);
        return Publish(target, finalTarget: nativeFineCursor.Cursor == 0,
            protect: protect);
    }

    PathSpecialEdge? ConnectorEndingAt(int pointIndex)
    {
        if (_route.SpecialEdges == null) return null;
        foreach (PathSpecialEdge edge in _route.SpecialEdges)
            if (edge.DestinationPointIndex == pointIndex)
                return edge;
        return null;
    }

    int ClampBeforeConnector(int firstPointIndex, int selectedPointIndex)
    {
        if (_route.SpecialEdges == null) return selectedPointIndex;
        int clamped = selectedPointIndex;
        foreach (PathSpecialEdge edge in _route.SpecialEdges)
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
        while (_route.FineWaypoints != null && _route.FineCursor < _route.FineWaypoints.Count
            && Vec2.Dist(anchorPos, _route.FineWaypoints[_route.FineCursor])
                <= MovementExecution.NativeMovementArrivalRadius)
            _route.FineCursor++;
        if (_route.FineWaypoints == null || _route.FineCursor >= _route.FineWaypoints.Count)
        {
            _route.FineWaypoints = null;
            _route.FineCursor = -1;
            return false;
        }

        _route.FineCursor = CLrPathSystem.SelectArcLengthWaypoint(_route.FineWaypoints, _route.FineCursor);
        Vec2 target = _route.FineWaypoints[_route.FineCursor];
        bool final = _route.ReachedCommandTarget
            && _route.WaypointCursor >= (_route.Waypoints?.Count ?? 0)
            && _route.FineCursor == _route.FineWaypoints.Count - 1;
        if (!Publish(final ? commandTarget : target, final, protect))
            return false;
        _route.FineCursor++;
        return true;
    }

    internal static float MaxCollisionSize(UnitLegacy anchor, IReadOnlyList<UnitLegacy> members)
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

    internal void ResetFailedRefresh(World world, UnitLegacy anchor, Vec2 commandTarget,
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
        _route.Waypoints = null;
        _route.SpecialEdges = null;
        _route.WaypointCursor = -1;
        _route.FineWaypoints = null;
        _route.FineCursor = -1;
        _route.NativeFineCursor = null;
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