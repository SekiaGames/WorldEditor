using System;
using System.Collections.Generic;
using System.Linq;
using ET.OpenWC3.Game;
namespace ET.OpenWC3.Pathing;

// Simulation movement execution adapter: consumes CLrPath and path-work events.
//   持有 CLrPath, 每帧推进并走向下一航点; UnitBlocked 时触发 CMoveReq 让路。
//   攻击接口: completionRadius(射程环)/UpdateTarget(追击目标移动)/ignoredUnits(目标从占用忽略)/AbandonedByFriendlyBlock。
// This is not the native CAbilityMove ability. Its remaining COrderPoint
// inheritance and directly issued instances are legacy execution adapters to
// migrate into point tasks; do not infer native class identity from this helper.


[EnableClass]
public sealed class MovementExecution
{
    internal readonly COrderPoint Order = new();
    public int FieldC { get => Order.FieldC; set => Order.FieldC = value; }
    public int Field10 { get => Order.Field10; set => Order.Field10 = value; }
    public int ReferenceCount4 { get => Order.ReferenceCount4; set => Order.ReferenceCount4 = value; }
    public int RefCount { get => Order.RefCount; set => Order.RefCount = value; }
    public int Field20 { get => Order.Field20; set => Order.Field20 = value; }
    public int Field24 { get => Order.Field24; set => Order.Field24 = value; }
    public int Field28 { get => Order.Field28; set => Order.Field28 = value; }
    public ET.StandalonePathing.Unit.NativeListHead NextOrder2c { get => Order.NextOrder2c; set => Order.NextOrder2c = value; }
    public ET.StandalonePathing.Unit.NativeListHead List38 { get => Order.List38; set => Order.List38 = value; }
    public EventTargetKind EventTargetKind { get => Order.EventTargetKind; set => Order.EventTargetKind = value; }
    public object OrderTargetItem { get => Order.OrderTargetItem; set => Order.OrderTargetItem = value; }
    public int CommandIdentity { get => Order.CommandIdentity; set => Order.CommandIdentity = value; }
    public float X48 { get => Order.X48; set => Order.X48 = value; }
    public float Y50 { get => Order.Y50; set => Order.Y50 = value; }
    public ET.StandalonePathing.Orders.OrderPointData? Point54 { get => Order.Point54; set => Order.Point54 = value; }
    public bool HasPoint => Order.HasPoint;
    public Vec2 Point { get => Order.Point; set => Order.Point = value; }
    public static implicit operator COrderPoint(MovementExecution self) => self?.Order;
    internal Vec2 _target;
    internal MovementGroup? _group;
    internal HashSet<UnitLegacy> _ignoredUnits;
    internal float _completionRadius;
    internal UnitLegacy _contactTarget;   // 环扫触及即算抵达 (攻击目标)
    internal CPathingFootprint _pathingTarget; // 建筑/树木 PathTex 接触
    internal CPathingFootprint _requestPathingRecord;
    internal CLrPath _cursor;
    internal CLrPath _recycledCursor;
    internal bool _initialized;
    internal int _lastPhysicalRepathTick = -1; // 局部物理逃逸的确定性节流时刻
    internal Vec2 _lastProgressPos;
    static War3PathVisitStamps VisitStamps(World world)
    {
        Scene scene = world?.Scene;
        if (scene == null) return null;
        War3PathVisitStamps state = scene.GetComponent<War3PathVisitStamps>();
        if (state == null) state = scene.AddComponent<War3PathVisitStamps>();
        return state;
    }
    internal int _visitedId;
    internal HashSet<(int X, int Y)> _offMapVisitedCells;
    internal float _bestGoalDistance;
    internal int _lastProgressTick;
    internal int _lastGoalImprovementTick;
    internal int _blockedFrames;
    internal int _lastBlockerId = -1;
    internal int _sameBlockerCollisionTicks;
    internal int _sameBlockerRepaths;
    internal int _lastStallDiagnosticTick;
    internal int _consecutiveNoOpFrames;
    internal bool _initialBaseSearched;
    internal uint _initialFineStamp;
    internal uint _initialCoarseStamp;
    internal UnitLegacy _moveReqOwner;
    internal bool _finishAfterCommit;
    internal bool _sharedMovementBudgetExhausted;
    internal Vec2 _lastSharedRequestTarget;
    internal bool _hasSharedRequestTarget;
    internal bool NativeSpecialTerminal;
    // Member bit19 is sampled from Route bit24 at the end of 116ee0.
    internal bool _memberFineHasConnectors;
    // 116250 rejects member bits17/18/19 and route bits28/29; bit18 is
    // represented separately by MovementGroup's adjusted-target gate.
    internal bool BlocksGroupSuppression => NativeSpecialTerminal
        ||_memberFineHasConnectors ||_cursor?.FineResultPartial==true
        ||_cursor?.CoarseResultPartial==true;
    internal bool SuppressionSpecialTerminal => NativeSpecialTerminal;
    internal bool SuppressionFinePartial => _cursor?.FineResultPartial==true;
    internal bool SuppressionFineHasConnectors => _memberFineHasConnectors;
    internal bool _nativeMoverDa;

    internal bool NativeRouteCapable => true;
    internal int NativeRouteTier => 0;

    internal const float ProgressDistance = 32f;          // 走出 1 格即视为有进展
    public const float NativeMovementArrivalRadius = 0.8f * 32f;
    public const float NativeMovementArrivalTightRadius = 0.49f * 32f;
    public const float NativeMovementArrivalAngle = 0.2f;
    internal const int ContactBlockWindowTicks = 20;

    public MovementExecution(Vec2 target, MovementGroup? group = null, IReadOnlySet<UnitLegacy> ignoredUnits = null,
        float completionRadius = 0f,
        UnitLegacy contactTarget = null,CPathingFootprint pathingTarget=null, UnitLegacy requestTargetObject=null,
        float searchGoalRadius = 0f,CPathingFootprint requestPathingRecord=null)
    {
        Field24 = 851986;
        Field28 = 0;
        X48 = target.X;
        Y50 = target.Y;
        Point54 = null;
        _contactTarget = contactTarget;
        RequestTargetObject = requestTargetObject ?? contactTarget ?? group?.TargetObject;
        _pathingTarget=pathingTarget;
        _requestPathingRecord=requestPathingRecord;
        _target = target;
        _group = group;
        // Game.dll 的群组成员进入 MovementRequest/CMoveReq 枚举，但没有证据表明
        // 它们因此从 Dynamic Presence 消失。这里只忽略调用方明确指定的对象
        // （例如追击目标），不能把整组或同目标单位从 A* 障碍中删除。
        _ignoredUnits = ignoredUnits?.ToHashSet();
        _completionRadius = MathF.Max(0f, completionRadius);
        _searchGoalRadius = MathF.Max(0f, searchGoalRadius);
    }

    // Reinitialize a retired harvest executor to the same state as a fresh
    // constructor. The caller must have detached all live requests and member
    // records before invoking this method; SetRecycledCursor is applied later.
    internal void ResetForReuse(Vec2 target, MovementGroup? group = null,
        IReadOnlySet<UnitLegacy> ignoredUnits = null, float completionRadius = 0f,
        UnitLegacy contactTarget = null, CPathingFootprint pathingTarget = null,
        UnitLegacy requestTargetObject = null, float searchGoalRadius = 0f,
        CPathingFootprint requestPathingRecord = null)
    {
        FieldC = -1;
        Field10 = -1;
        ReferenceCount4 = 0;
        RefCount = 1;
        Field20 = 0;
        NextOrder2c = ET.StandalonePathing.Unit.NativeListHead.Empty;
        EventTargetKind = EventTargetKind.None;
        OrderTargetItem = null;
        CommandIdentity = 0;
        Field24 = 851986;
        Field28 = 0;
        X48 = target.X;
        Y50 = target.Y;
        Point54 = null;
        List38 = ET.StandalonePathing.Unit.NativeListHead.Empty;

        _target = target;
        _group = group;
        _ignoredUnits = ignoredUnits?.ToHashSet();
        _completionRadius = MathF.Max(0f, completionRadius);
        _contactTarget = contactTarget;
        _pathingTarget = pathingTarget;
        _requestPathingRecord = requestPathingRecord;
        _searchGoalRadius = MathF.Max(0f, searchGoalRadius);
        RequestTargetObject = requestTargetObject ?? contactTarget ?? group?.TargetObject;
        _cursor = null;
        _recycledCursor = null;
        _initialized = false;
        _lastPhysicalRepathTick = -1;
        _lastProgressPos = default;
        _visitedId = 0;
        _offMapVisitedCells = null;
        _bestGoalDistance = 0;
        _lastProgressTick = 0;
        _lastGoalImprovementTick = 0;
        _blockedFrames = 0;
        _lastBlockerId = -1;
        _sameBlockerCollisionTicks = 0;
        _sameBlockerRepaths = 0;
        _lastStallDiagnosticTick = 0;
        _consecutiveNoOpFrames = 0;
        _initialBaseSearched = false;
        _initialFineStamp = 0;
        _initialCoarseStamp = 0;
        _moveReqOwner = null;
        _finishAfterCommit = false;
        _sharedMovementBudgetExhausted = false;
        _lastSharedRequestTarget = default;
        _hasSharedRequestTarget = false;
        NativeSpecialTerminal = false;
        _memberFineHasConnectors = false;
        _nativeMoverDa = false;
        IsActive = true;
        _behaviorSuspended = false;
        IntentVersion = 0;
        LastExecuteTick = -1;
        LastCommitTick = -1;
        LastPlanSuppressed = false;
        LastEnqueueTick = -1;
        LastStartTick = -1;
        LastEndTick = -1;
        AbandonedByFriendlyBlock = false;
        AbandonedByUnitBlock = false;
        BlockingUnit = null;
        TerminalCursorDebug = "<not-ended>";
        TerminalSharedMovementDebug = "<not-ended>";
        LastWaypoint = default;
        LastMovementResult = MovementResult.NoOp;
        LastCursorState = default;
        InitialCoarseReachedGoal = false;
        InitialCoarseBudgetExhausted = false;
        InitialCoarseEndpoint = default;
        InitialCoarsePointCount = 0;
        TerrainBlockedCount = 0;
        HasSustainedNoProgress = false;
        TerrainGiveUp = false;
        LastTerrainBlockedPosition = default;
        LastTerrainBlockedWaypoint = default;
        RetriedInitialStaticRoute = false;
        InitialCoarseBudgetUsed = CLrPathingSys.DefaultBudget;
        InitialCoarseContinuationCount = 0;
        InitialBuildAttempts = 0;
        InitialBuildRefusals = 0;
        CursorFailureObserved = false;
    }

    public Vec2 FinalTarget => Point;
    internal float _searchGoalRadius;
    public Vec2 MovementTarget => _target;
    public MovementGroup? Group => _group;
    // 11a240 writes request+f4; 117710 selects member+a4 independently
    // from request+78 or target-mover+98. These roles must not be aliased.
    internal CPathingFootprint PathingTargetRecord => _pathingTarget;
    internal CPathingFootprint RequestPathingRecord => _requestPathingRecord;
    internal UnitLegacy RequestTargetObject { get; private set; }





    internal Vec2 ResolveMovementTarget(UnitLegacy unit, Vec2 sharedTarget) =>
        _group != null && _contactTarget == null && _pathingTarget == null
            && _completionRadius <= 0f
                ? _group.Value.MemberTarget(unit, sharedTarget) : sharedTarget;

    // PathTex 容差完成的"压实"门: 只有单位朝目标再迈一步就会被静态地形
    // 挡住(已压在障碍边缘)时, 才允许用 0.49 格容差提前判定接触完成;
    // 否则单位还有净空, 应继续走到路线终点/接触格 —— 否则会在距接触边界
    // 一整格处提前结束订单 (PathTex 接触边界 fixture: 408 vs 432)。
    internal bool PathTexContactPressed(UnitLegacy u)
    {
        var map = u.World?.PathingMap;
        if (map == null) return true;
        Vec2 toward = _target - u.Pos;
        float length = toward.Length;
        if (length <= 0.001f) return true;
        Vec2 step = toward * (MathF.Min(16f, length) / length);
        return map.IsStaticBlockedAlong(u.Pos, u.Pos + step,
            u.MovementType, u.CollisionSize);
    }
    // 被同组移动请求选中: 只重算该候选自己的路径，不推开单位，也不让整组同时重寻。
    internal bool RequestMoveReqReroute()
    {
        if (_cursor == null) return false;
        return true;
    }
    public bool IsActive { get; internal set; } = true;
    internal bool _behaviorSuspended;
    internal bool BehaviorSuspended => _behaviorSuspended;
    internal uint IntentVersion;
    internal void SuspendBehavior(UnitLegacy unit)
    {
        _behaviorSuspended = true;
        unit.World?.MovementBatch.Cancel(unit, this);
        ReleasePathingWorkReservation(unit);
    }
    internal void ResumeBehavior() => _behaviorSuspended = false;
    public int LastExecuteTick { get; internal set; } = -1;
    public int LastCommitTick { get; private set; } = -1;
    // EP-W2 诊断: 本拍求值是否落在成员抑制支 (0x42 冷却, 轻量消费对位)。
    public bool LastPlanSuppressed { get; internal set; }
    public int LastEnqueueTick { get; internal set; } = -1;
    public int LastStartTick { get; internal set; } = -1;
    public int LastEndTick { get; internal set; } = -1;
    public bool AbandonedByFriendlyBlock { get; private set; }
    public bool AbandonedByUnitBlock { get; private set; }
    public UnitLegacy BlockingUnit { get; private set; }
    /// <summary>诊断: 转发给 CLrPath 的配额门 owner 身份。</summary>
    public object WorkOwner => _cursor?.WorkOwner;
    public string DescribeOwner()=> $"move:u={_moveReqOwner?.SimulationId}/{_moveReqOwner?.TypeId} "
        +$"active={IsActive} finish={_finishAfterCommit} order={_moveReqOwner?.Current?.GetType().Name} "
        +$"execute={LastExecuteTick} target={_target} state={LastCursorState}";
    public Vec2 CursorGoalDebug => _cursor?.Goal ?? _target;
    public string RequestHostDebug => _moveReqOwner?.World is World world
        ? this.SoloRequestHosts(world)?.SharedPointDebug(_moveReqOwner) ?? "<none>"
        : "<none>";
    public string SharedMovementDebug =>
        (_group != null ? _group.Value.SharedMovementDebug(_moveReqOwner) : null) ?? "<none>";
    
    public string RecoveryDebug =>
        $"initial={InitialCoarseReachedGoal}/{InitialCoarseBudgetExhausted} "
        +$"active={IsActive} owner={_moveReqOwner?.SimulationId} "
        +$"attempts={InitialBuildAttempts} refused={InitialBuildRefusals}";
    public string TerminalCursorDebug { get; private set; } = "<not-ended>";
    public string TerminalSharedMovementDebug { get; private set; } = "<not-ended>";
    public int SameBlockerCollisionTicks => _sameBlockerCollisionTicks;
    public int SameBlockerRepaths => _sameBlockerRepaths;
    internal int RouteGeneration => _cursor?.RouteGeneration ?? -1;
    internal CLrPath DebugCursor => _cursor;
    internal object CursorIdentity => _cursor;
    internal object SharedMovementIdentity =>
        _group != null ? _group.Value.SharedMovementIdentity(_moveReqOwner) : null;
    internal int SharedMovementTier =>
        _group?.SharedMovementTier(_moveReqOwner) ?? 3;
    internal uint SharedMovementAge =>
        _group?.SharedMovementAge(_moveReqOwner) ?? 0;
    internal bool SharedMovementProtected =>
        _group?.SharedMovementProtected(_moveReqOwner) ?? false;
    internal int SharedMovementGeneration =>
        _group?.SharedMovementGeneration(_moveReqOwner) ?? 0;
    internal Vec2? SharedMovementTarget =>
        _group?.SharedMovementTarget(_moveReqOwner);
    internal bool SharedMovementBudgetExhausted =>
        _sharedMovementBudgetExhausted
            || (_group?.SharedMovementBudgetExhausted(_moveReqOwner) ?? false);
    public Vec2 LastWaypoint { get; private set; }
    public MovementResult LastMovementResult { get; private set; } = MovementResult.NoOp;
    public CursorState LastCursorState { get; private set; }
    public bool InitialCoarseReachedGoal { get; private set; }
    public bool InitialCoarseBudgetExhausted { get; private set; }
    public Vec2 InitialCoarseEndpoint { get; private set; }
    public int InitialCoarsePointCount { get; private set; }
    public int TerrainBlockedCount { get; private set; }
    public bool HasSustainedNoProgress { get; private set; }
    public bool TerrainGiveUp { get; private set; }
    public Vec2 LastTerrainBlockedPosition { get; private set; }
    public Vec2 LastTerrainBlockedWaypoint { get; private set; }
    public bool RetriedInitialStaticRoute { get; private set; }
    public bool HasRemainingPath => _cursor != null && _cursor.HasPath;
    internal bool WaitingForPath => _cursor == null;

    public List<Vec2> RemainingCoarsePath() => new List<Vec2>();
    public List<Vec2> RemainingFinePath() => new List<Vec2>();

    public int InitialCoarseBudgetUsed { get; private set; } = CLrPathingSys.DefaultBudget;
    public int InitialCoarseContinuationCount { get; private set; }
    // 诊断: 初建路径的尝试/配额门拒签次数 (判"游标永远拿不到"是饿死还是搜不出)
    public int InitialBuildAttempts { get; private set; }
    public int InitialBuildRefusals { get; private set; }




    internal void ReleasePathingWorkReservation(UnitLegacy u)
    {
        u?.World?.PathingWork.Cancel(this);
    }
    public void OnPathingWorkSeatReleased() => _cursor?.OnPathingWorkSeatReleased();
    internal void ResetForRebuild()
    {
        _cursor = null;
        _finishAfterCommit = false;
        ResetInitialPathBuild();
    }

    // Native 03f230 can install a new task scalar on the same unit mover.
    // Caller rebuilds the cursor when changing between task phases.
    internal void InstallTaskCompletionRadius(float radius)=>_completionRadius=MathF.Max(0f,radius);

    public void UpdateTarget(Vec2 target, float repathThreshold = 64f, float completionRadius = 0f)
    {
        bool unchangedSharedTarget = Vec2.Dist(target, Point) <= 0.001f;
        Point = target;
        target = unchangedSharedTarget && _moveReqOwner != null
            ? _target : ResolveMovementTarget(_moveReqOwner, target);
        Vec2 previousTarget = _target;
        if (_cursor == null && Vec2.Dist(target, previousTarget) > repathThreshold)
        {
            ResetInitialPathBuild();
        }
        _target = target;
        CProximityMap map = _moveReqOwner?.World?.PathingMap;
        if (map != null)
        {
            _moveReqOwner.MoveReqCellX = map.CellX(target.X);
            _moveReqOwner.MoveReqCellY = map.CellY(target.Y);
        }
        if (_group == null && _moveReqOwner != null)
            _moveReqOwner.World?.MovementBatch.UpdateSoloOrderTarget(
                _moveReqOwner, this, Point);
    }




    internal void ExecuteRegisteredMovementEvent(UnitLegacy u)
    {
        // An attack-move retains its travel request during combat. Its
        // registration is not permission to drive that suspended behavior:
        // re-entering here can requeue a released path behind the chase,
        // leaving a silent FIFO head when the chase owns later events.
        if (IsActive && !_behaviorSuspended && MovementExecutionSystem.Execute(this, u, u.World.MovementEventDelta) == null)
            _finishAfterCommit = true; // The outer order consumes completion on its next tick.
    }

    internal COrder ExecuteCore(UnitLegacy u, float dt)
    {
        if (_behaviorSuspended || u.Abilities.Move?.IsDisabled == true) return this;
        if (u.ExternalMovement) return this;
        var world = u.World;
        if (_finishAfterCommit) return null;
        RefreshSharedMovementState(u, world);
        _group?.PreparePresencePlanning(u, world.MovementTick, world.MovementBatch);
        if (TryFinishPathTexContact(u, world)) return null;
        if (_group == null && CLrPath.NativeContactEnabled
            && world.MovementBatch is CPrCluster consumeHost && consumeHost.ConsumeGatedVelocity
            && _contactTarget == null && _pathingTarget == null
            && _completionRadius <= 0f
            && this.SoloRequestHosts(world) is CPrCluster failedHost && failedHost.SoloRequestConsumeFailed(u))
        {
            LastWaypoint = _target;
            world.MovementBatch.Enqueue(u, this, LastWaypoint, dt,
                stopTranslation: true);
            return this;
        }
        EnsureInitialized(u, world);
        if (TryFinishArrival(u, world, dt, out COrder arrivalResult))
            return arrivalResult;
        if (_cursor == null && !TryBuildInitialPath(world, u)) return this;
        if (ShouldHoldForRequestRouteFailure(u))
        {
            LastWaypoint = _group?.MemberTarget(u, _target) ?? _target;
            _group?.CompletePresencePlanning(u, 0f);
            world.MovementBatch.Enqueue(u, this, LastWaypoint, dt, stopTranslation: true);
            return this;
        }

        return EvaluateCursor(u, world, dt);
    }

    internal bool ShouldHoldForRequestRouteFailure(UnitLegacy u)
    {
        if (_group == null || u == null) return false;
        if (_contactTarget != null || _pathingTarget != null
            || _completionRadius > 0f)
        {
            if (_group.Value.SharedMovementRefreshFailed(u)) return false;
            return false;
        }
        if (_group.Value.IsSharedMovementFinal(u)) return false;
        if (!_group.Value.SharedMovementRefreshFailed(u)) return false;
        return true;
    }

    internal COrder EvaluateCursor(UnitLegacy u, World world, float dt)
    {
        // EP76: 11c320 retains 114590 output across 112230. Search may
        // change timestamps, so the terminal branch must consume this snapshot.
        bool terminalEligible = false;
        // Controlled timing experiment: 116ee0 -> 03ebf0 evaluates an
        // extrapolated position without materializing it. Fixed-step dt here
        // is provisional until native clock/Presence timing is fully traced.
        Vec2 evaluationPosition = u.Pos;
        if (ExtrapolateCursorPosition)
            evaluationPosition = NativeMemberVelocityCommit.Settle(u.Pos,
                world.MovementBatch.InstalledMovementVelocity(u),
                u.Transform.NativeMemberReadout(u.Transform.NativeMemberPredictionInterval(dt)));
        if (_cursor.NativeNormalContactDispatch
            && _cursor.NativeMemberRouteSlotResetDue(_target, world.MovementTick))
            _cursor.ResetRouteSlotsForMemberTick(_target);
        CursorState st = _cursor.Update(evaluationPosition, world.MovementTick, out Vec2 next);
        next = NativeMemberWaypointAfterCursor(_cursor, _target, st, next,
            evaluationPosition);
        // Predicted arrival must not end the order before the interval that
        // reaches it is settled. Submit a zero new velocity, retain the order,
        // then confirm arrival from its materialized position next update.
        if (ExtrapolateCursorPosition && st == CursorState.Arrived
            && Vec2.Dist(evaluationPosition,u.Pos) > 1e-6f)
            st = CursorState.Suspended;
        // E2: native record bit17 is latched once per evaluation ("cursor returned 4"
        // AND "114590 out non-zero"), not re-derived by the consumer.
        NativeSpecialTerminal = st == CursorState.GivenUp && terminalEligible;
        if (terminalEligible && st is (CursorState.GivenUp or CursorState.Rerouted))
            _nativeMoverDa = true;
        LastCursorState = st;
        // Registered movement events can run again before the owning behavior
        // polls this order. Preserve a code-4 notification across those events;
        // LastCursorState alone is only the latest cursor sample.
        if (st == CursorState.GivenUp) CursorFailureObserved = true;
        int stationaryTicks = Math.Max(0, world.Tick - u.Transform.LastMovedTick);
        LogStallDiagnostic(u, world, st, stationaryTicks);
        return HandleCursorState(u, world, dt, st, next, stationaryTicks, NativeSpecialTerminal);
    }

    internal bool CursorFailureObserved { get; private set; }

    internal static Vec2 NativeMemberWaypointAfterCursor(CLrPath cursor,
        Vec2 target, CursorState state, Vec2 next, Vec2 evaluationPosition)
    {
        // 11c320@c434..c455 initializes the mutable 112230 operand with
        // the command target. Its entry-level closed/suspend returns do not
        // write it, even when the cursor holds a different pending fine point.
        if (cursor.NativeNormalContactDispatch
            && Transform.NativeMemberExecutionEnabled
            && (cursor.LastNativeEarlyReturnWithoutWaypointWrite
                || (state is (CursorState.Refining or CursorState.Suspended
                    or CursorState.SoftBlocked or CursorState.Rerouted)
                    && Vec2.Dist(next, evaluationPosition) <= 1e-6f)))
            return target;
        return next;
    }

    [StaticField]
    internal static bool ExtrapolateCursorPosition =>
        Transform.NativeMemberExecutionEnabled
        || Environment.GetEnvironmentVariable("OPENWC3_EXTRAPOLATE_CURSOR_POSITION") == "1";

    // Independent orders previously lost the request-entry 0x100000 latch
    // every frame. Zero desired speed does not clear it in 1189a0.

    internal void RefreshSharedMovementState(UnitLegacy u, World world)
    {
        if (_group == null)
        {
            if (_contactTarget != null || _pathingTarget != null
                || _completionRadius > 0f) return;
            CPrCluster? hosts = this.SoloRequestHosts(world);
            hosts?.DriveHost(u, world.MovementTick);
            if (hosts is not { } soloHosts || !soloHosts.TryGetSharedPoint(u, out Vec2 soloTarget))
                return;
            // The member cursor is installed after this request pass. Its
            // first search consumes this published point through 112230.
            if (_cursor == null) return;
            ApplySharedRequestTarget(u, world, soloTarget);
            return;
        }
        _group.Value.UpdateSharedMovement(u, world.MovementTick);
        if (!_group.Value.SharedMovementRefreshFailed(u)
            && _group.Value.SharedMovementNotifyEndpoint(u))
            _group.Value.AdvancePostProcess(u, world.MovementTick);
        _cursor?.SetRequestTerminalFailure(
            _group.Value.SharedMovementRefreshFailed(u));
        _sharedMovementBudgetExhausted |=
            _group.Value.SharedMovementBudgetExhausted(u);
        if (_contactTarget != null || _pathingTarget != null
            || _completionRadius > 0f) return;
        ApplySharedRequestTarget(u, world, _group.Value.MemberTarget(u, Point));
    }

    // 共享请求点的消费体 (成员 CLrPath 目标 + 求值基准): 两条分支共用同一条。
    // 编队分支传 MemberTarget(成员槽位), 独立点订单分支传宿主发布点
    // (0x6f11a0e0 把请求发布点写进成员 CLrPath 的端口对位物)。
    internal void ApplySharedRequestTarget(UnitLegacy u, World world, Vec2 requestTarget)
    {
        // 0x6f114590 re-evaluates every member tick and 0x6f1152d0's write is
        // self-disarming (same point -> sameBlock -> refuse, angr slice B-D).
        // Re-evaluate the cursor gate even when the published point is unchanged;
        // the memo below skips only order bookkeeping. Blocking that retry
        // stranded a member on a consumed published point (S1 stall).
        bool unchanged = _hasSharedRequestTarget
            && Vec2.Dist(requestTarget, _lastSharedRequestTarget) <= 0.001f;
        // EP522/523: after 115ef0(1,1), 114590 first returns (1, out=0),
        // then (1, out=1) when both stamps exceed nine ticks. The same-block
        // (0, out=1) branch does not reinstall. At expiry, 1152d0 writes the
        // target and clears both route slots; the order records the published
        // point independently below.
        bool memberRefreshAccepted = _group != null && _cursor != null
            && _cursor.NativeMemberRouteSlotResetDue(requestTarget, world.MovementTick);
        if (_group == null)
            _cursor?.UpdateTarget(requestTarget, 0.001f);
        else if (memberRefreshAccepted)
            _cursor.ResetRouteSlotsForMemberTick(requestTarget);
        if (unchanged) return;
        _lastSharedRequestTarget = requestTarget;
        _hasSharedRequestTarget = true;
        _target = requestTarget;
        _bestGoalDistance = Vec2.Dist(u.Pos, _target);
        _lastGoalImprovementTick = world.Tick;
    }

    internal delegate bool SoloTryGetSharedPoint(CPrCluster host, UnitLegacy unit, out Vec2 point);











    // 0x6f116ee0 acks the entry completion only from 11c320's completion
    // output. CLrPath terminal 4 alone does not set that output (EP163).





    internal bool TryFinishPathTexContact(UnitLegacy u, World world)
    {
        if (_pathingTarget?.CanReach(u.Pos) != true
            && !(_pathingTarget?.CanReach(u.Pos, CLrPath.GoalTolerance) == true
                && PathTexContactPressed(u)))
            return false;
        {}
        return true;
    }

    // 返回 true=首次进入该格。越界坐标走备用 HashSet, 语义与原 (x,y) 集合一致
    internal bool MarkVisitedProgressCell(World world, int cellX, int cellY)
    {
        var map = world.PathingMap;
        War3PathVisitStamps stamps = VisitStamps(world);
        if (stamps == null) return (_offMapVisitedCells ??= new()).Add((cellX, cellY));
        if (stamps.Cells == null || stamps.Width < map.Width
            || stamps.Height < map.Height)
        {
            stamps.Width = map.Width; stamps.Height = map.Height;
            stamps.Cells = new int[stamps.Width * stamps.Height];
        }
        if ((uint)cellX >= (uint)stamps.Width
            || (uint)cellY >= (uint)stamps.Height)
            return (_offMapVisitedCells ??= new()).Add((cellX, cellY));
        int index = cellY * stamps.Width + cellX;
        if (stamps.Cells[index] == _visitedId) return false;
        stamps.Cells[index] = _visitedId;
        return true;
    }

    internal void EnsureInitialized(UnitLegacy u, World world)
    {
        if (_initialized) return;
        _initialized = true;
        _lastProgressPos = u.Pos;
        _visitedId = ++VisitStamps(world).NextId;
        _offMapVisitedCells?.Clear();
        MarkVisitedProgressCell(world, world.PathingMap.CellX(u.Pos.X),
            world.PathingMap.CellY(u.Pos.Y));
        _bestGoalDistance = Vec2.Dist(u.Pos, _target);
        _lastProgressTick = world.Tick;
        _lastGoalImprovementTick = world.Tick;
        u.Transform.EnsureMovementBaseline(world.Tick);
        _blockedFrames = 0;
        _lastBlockerId = -1;
        _sameBlockerCollisionTicks = 0;
        _sameBlockerRepaths = 0;
        _lastStallDiagnosticTick = world.Tick;
        _consecutiveNoOpFrames = 0;
        HasSustainedNoProgress = false;
    }

    internal bool TryFinishArrival(UnitLegacy u, World world, float dt, out COrder result)
    {
        result = this;
        if (_contactTarget != null || _pathingTarget != null || _completionRadius > 0f)
            return false;
        // 116ee0 passes the request-published member point into 11b060.
        // Its direction is read at 03ebf0's predicted position and its
        // heading comes from the prior installed velocity (or +8c at zero).
        Vec2 memberTarget=_group?.MemberTarget(u,_target) ?? _target;
        if (_group==null
            &&this.SoloRequestHosts(world) is CPrCluster sharedHost && sharedHost.TryGetSharedPoint(u, out Vec2 sharedPoint))
            memberTarget=sharedPoint;
        Vec2 oldVelocity=world.MovementBatch.InstalledMovementVelocity(u);
        Vec2 predicted=NativeMemberVelocityCommit.Settle(u.Pos,oldVelocity,
            u.Transform.NativeMemberReadout(u.Transform.NativeMemberPredictionInterval(MathF.Min(dt,World.TickSeconds))));
        Vec2 delta=NativeMemberWaypointDelta.FromWorldPoints(memberTarget,predicted);
        var completion=ET.StandalonePathing.Execution.NativeMemberCompletion.Evaluate(
            oldVelocity.X/32f,oldVelocity.Y/32f,
            u.Transform.NativeFacing8c,delta.X,delta.Y,
            this.MemberArrivalRadius(u,world)/32f,_nativeMoverDa);
        if (!completion.InRange) return false;
        if (!completion.Complete)
        {
            world.MovementBatch.Enqueue(u,this,memberTarget,dt,
                stopTranslation:true);
            result = this;
            return true;
        }
        bool forcedByMoverDa = _nativeMoverDa;
        _nativeMoverDa = false; // 11c320 -> 11bcb0
        if (!this.IsSharedPointFinal(u, world))
        {
            this.AcknowledgeSharedPointTerminal(u, world, nativeCompletion: true);
            if (this.SharedPointRefreshFailed(u, world)
                && this.SharedPointPostProcessCount(u, world) >= 0x14)
            {
                LastCursorState = CursorState.GivenUp;
                {}
                result = null;
                return true;
            }
            // EP74: test the incoming heading, then turn once with zero speed.
            world.MovementBatch.Enqueue(u,this,memberTarget,dt,
                stopTranslation:true);
            result = this;
            return true;
        }
        if (_group != null || forcedByMoverDa)
            this.AcknowledgeSharedPointTerminal(u, world, nativeCompletion: true);
        LastCursorState = CursorState.Arrived;
        {}
        // 116ee0 completes at the predicted member position, but 117d10
        // still submits 11c570 -> 10bf30 to settle the previously installed
        // velocity. Ending the order here cancels that outstanding interval.
        world.MovementBatch.Enqueue(u, this, memberTarget, dt, stopTranslation: true);
        _finishAfterCommit = true;
        result = this;
        return true;
    }

    // 诊断必须覆盖 Suspended/Refining：只在 Stepping 输出的旧日志会让
    // “游标仍活着但单位完全不动”的群组卡住在日志里成为空白。
    internal void LogStallDiagnostic(UnitLegacy u, World world, CursorState st, int stationaryTicks)
    {
        if (st == CursorState.Arrived || st == CursorState.GivenUp
            || stationaryTicks < ContactBlockWindowTicks
            || world.Tick - _lastStallDiagnosticTick < ContactBlockWindowTicks) return;
        _lastStallDiagnosticTick = world.Tick;
        {}
    }

    // EP71: native 11c320 passes (cursorResult != 0) to 11cfd0.
    // That gate zeros translation while retaining heading evaluation.
    // C# Stepping is an adapter state, corresponding to native result 0.
    internal COrder HandleCursorState(UnitLegacy u, World world, float dt, CursorState st,
        Vec2 next, int stationaryTicks, bool specialTerminal)
    {
        switch (st)
        {
            case CursorState.Arrived:
                return HandleArrivedState(u, world, stationaryTicks);
            case CursorState.GivenUp:
                return HandleGivenUpState(u, world, stationaryTicks, specialTerminal);
            case CursorState.Refining:
            case CursorState.Suspended:
            case CursorState.SoftBlocked:
            case CursorState.Rerouted:
                LastWaypoint = next;
                _group?.CompletePresencePlanning(u, 0f);
                if (world.MovementBatch is CPrCluster enqueueHost) enqueueHost.Enqueue(u, this, next, dt, true);
                break;
            case CursorState.Stepping:
                Vec2 moveTarget = next;
                LastWaypoint = moveTarget;
                _group?.CompletePresencePlanning(u, u.MoveSpeed);
                if (world.MovementBatch is CPrCluster stepHost) stepHost.Enqueue(u, this, moveTarget, dt, false);
                break;
            case CursorState.Waygate:
                LastMovementResult=MovementResult.Moved;
                u.Transform.EnsureMovementBaseline(world.Tick);
                {}
                break;
        }
        return this;
    }

    internal COrder HandleArrivedState(UnitLegacy u, World world, int stationaryTicks)
    {
        // The request Movement's shared cursor only sequences ordinary
        // point movement. Contact/range orders have already satisfied
        // their member-local completion predicate here; holding them
        // for the request cursor leaves COrderTarget permanently just
        // outside the target footprint instead of handing control back
        // to the weapon behavior.
        if (_contactTarget == null && _pathingTarget == null
            && _completionRadius <= 0f
            && !this.IsSharedPointFinal(u, world))
        {
            if (this.MemberAtSharedPoint(u, world))
                this.AcknowledgeSharedPointTerminal(u, world);
            if (this.SharedPointRefreshFailed(u, world)
                && this.SharedPointPostProcessCount(u, world) >= 0x14)
            {
                LastCursorState = CursorState.GivenUp;
                {}
                return null;
            }
            return this;
        }
        // The completion bit (0x6f11b060) is distance-gated: a member whose
        // cursor reports Arrived on a consumed frontier while the request has
        // already published the final point is NOT at the record point yet.
        // Native keeps such a member closed (bit20) until the next accepted
        // 0x6f1152d0 rewrite reopens it; ending the order here stranded it
        // mid-route (S11 u=3 / S9 u=1,3,5).
        if (_cursor.NativeNormalContactDispatch
            && _contactTarget == null && _pathingTarget == null
            && _completionRadius <= 0f
            && Vec2.Dist(u.Pos, _target) > this.MemberArrivalRadius(u, world))
        {
            _cursor.CloseForMovementRequestTerminal();
            return this;
        }
        if (_group != null && _contactTarget == null && _pathingTarget == null
            && _completionRadius <= 0f && this.MemberAtSharedPoint(u, world))
            this.AcknowledgeSharedPointTerminal(u, world);
        {}
        return null;
    }

    internal COrder HandleGivenUpState(UnitLegacy u, World world, int stationaryTicks, bool specialTerminal)
    {
        // Combat contact pursuit consumes its own target/cursor, not the
        // numeric waypoint published by the solo request host. Applying that
        // waypoint's keep gate here resurrects an exhausted contact cursor
        // every frame at the same partial endpoint (retry=1 forever).
        if (_contactTarget == null && this.MemberAtSharedPoint(u, world))
        {
            if (this.AcknowledgeSharedPointTerminal(u, world))
                {}
            // A repeated terminal at the same intermediate published point
            // still belongs to the live request generation. The completion
            // bit is already recorded; only the request can publish its next
            // point or final target.
            if (!this.IsSharedPointFinal(u, world)) return this;
        }
        // 118ae0 skips every request entry without bit 0x10000 before it
        // inspects the special terminal bit or calls 119c30. Cursor code 4
        // at a distant final point cannot tear down that member either.
        if (_group != null && !_group.Value.IsSharedPointComplete(u)) return this;
        if (_group == null && _contactTarget == null
            && this.SoloRequestHosts(world) is CPrCluster liveHost && liveHost.TryGetSharedPoint(u, out Vec2 livePoint)
            && Vec2.Dist(u.Pos,livePoint) > this.MemberArrivalRadius(u,world))
            return this;
        // EP539: the object-order constructor subscribes only to d0198.
        // 11d510 is reachable from this member/request chain only through
        // 119c30, whose 118ae0 caller requires the numeric completion bit.
        // A PathTex cursor can exhaust at a diagonal record stop while the
        // member is still far from its published numeric point (EP535/536).
        // Retain that live object order; its contact predicate is checked at
        // the start of every Execute. PathTex request rewrites still need a
        // separate source-side connection to the independent request host.
        if (_pathingTarget != null) return this;
        if (_contactTarget == null && !this.IsSharedPointFinal(u, world)
            && !this.SharedPointRefreshFailed(u, world)
            && this.SharedPointPostProcessCount(u, world) < 0x14)
        {
            // 118ae0 skips members without the separate completion bit.
            // Cursor code 4 by itself neither resets nor closes their path;
            // retain the terminal state until a request-point rewrite.
            return this;
        }
        bool awayFromTarget = Vec2.Dist(u.Pos, _target) > 0f;
        if (_group?.CanResetSpecialTerminal(u, world.MovementTick,
                specialTerminal, awayFromTarget) == true)
        {
            _cursor.ResetForMovementRequestTerminal();
            {}
            return this;
        }
        AbandonedByFriendlyBlock = BlockingUnit?.Team == u.Team;
        if (_group == null)
            if (this.SoloRequestHosts(world) is CPrCluster resetHost) resetHost.ResetSharedPostProcessCount(u);
        {}
        if (_cursor.NativeNormalContactDispatch)
            _cursor.CloseForMovementRequestTerminal();
        {}
        return null;
    }

    internal void CommitMovement(UnitLegacy u, Vec2 moveTarget, MovementResult result, int tick,
        UnitLegacy reportedBlockingUnit = null)
    {
        LastCommitTick = tick;
        if (!IsActive || _cursor == null || u?.World == null) return;
        World world = u.World;
        LastMovementResult = result;
        if (result is MovementResult.Suppressed or MovementResult.CursorWaiting
            or MovementResult.CursorHeld)
        {
            BlockingUnit = null;
            return;
        }
        float goalDistance = Vec2.Dist(u.Pos, _target);
        bool goalImproved = goalDistance <= _bestGoalDistance - ProgressDistance;
        // Revisiting an old cell cannot refill retries. New terrain cells still
        // count while a legitimate detour initially leads away from the goal.
        bool plainPointMove = _group == null && _contactTarget == null
            && _pathingTarget == null && _completionRadius <= 0f;
        bool newProgressCell = !plainPointMove || MarkVisitedProgressCell(world,
            world.PathingMap.CellX(u.Pos.X), world.PathingMap.CellY(u.Pos.Y));
        bool madeProgress = _group != null
            ? goalImproved
            : newProgressCell && Vec2.Dist(u.Pos, _lastProgressPos) >= ProgressDistance;
        if (madeProgress)
        {
            _lastProgressPos = u.Pos;
            _lastProgressTick = tick;
            HasSustainedNoProgress = false;
        }
        // 兜圈子探测用: 只有朝目标净推进一格才计时重置, 原地打转/绕大圈
        // 不算 (独立订单的 madeProgress 只看位移量, 会被打转喂饱)。
        if (goalImproved || _lastGoalImprovementTick == 0)
        {
            _bestGoalDistance = goalDistance;
            _lastGoalImprovementTick = tick;
        }
        if (result == MovementResult.Moved)
        {
            if (madeProgress) _cursor.NotifyMovementProgress();
            _consecutiveNoOpFrames = 0;
            _blockedFrames = 0;
            _lastBlockerId = -1;
            _sameBlockerCollisionTicks = 0;
            _sameBlockerRepaths = 0;
            BlockingUnit = null;
            return;
        }
        if (result == MovementResult.UnitBlocked)
        {
            // 使用方向评估/速度结算实际命中的实体 (从当前位置扫到远方
            // waypoint 会越过近处友军, 把追击目标误报为 blocker 并把
            // friendly contact 错分类为 enemy-block)。
            UnitLegacy blocker = reportedBlockingUnit;
            BlockingUnit = blocker;
            bool blockerCanTranslate = blocker != null && !blocker.IsBuilding
                && !blocker.Snared && blocker.MoveSpeed > 0f;
            bool movingBlocker = blockerCanTranslate
                && blocker.MovingPresenceFilteredForPlanning;
            int blockerId = blocker?.SimulationId ?? -1;
            if (blocker != null) _ignoredUnits?.Remove(blocker);
            if (blockerId == _lastBlockerId) _sameBlockerCollisionTicks++;
            else
            {
                _lastBlockerId = blockerId;
                _sameBlockerCollisionTicks = 1;
                _sameBlockerRepaths = 0;
            }
            if (movingBlocker)
            {
                // 对方实际位移中: 每帧重试等待。LastMovedTick 判"真移动"——
                // moving 位为真但 5 tick 无位移 = 假移动(攻击/施法/采集的位
                // 残留或蠕动闪烁), 按静止 blocker 立即绕行, 不吃等待窗口。
                int blockerLastMove = blocker?.Transform.LastMovedTick ?? -1;
                bool blockerActuallyMoving = blockerLastMove >= 0
                    && tick - blockerLastMove <= 5;
                if (blockerActuallyMoving
                    && ++_blockedFrames < ContactBlockWindowTicks) return;
                _blockedFrames = 0;
            }
            if (blocker != null)
            {
                // 静止 blocker 是执行层对当前边的反例。每次接触都立即把
                // 它并入 level-0 强制占用；昂贵的细路径失效最多每 9 tick
                // 一次。这个节流是按 mover 的确定性时间门，不用 RNG，
                // 也不会吞掉上次重算后新遇到的 blocker：它会累积到
                // _contactBlocker，在下一次允许的细化中一并消费。
                _cursor.NotifyFineEscape(blocker);
                bool physicalRepathReady = _lastPhysicalRepathTick < 0
                    || tick - _lastPhysicalRepathTick >= CLrPath.RecomputeIntervalTicks;
                if (physicalRepathReady)
                {
                    _lastPhysicalRepathTick = tick;
                    _sameBlockerRepaths++;
                    _cursor.NotifyPhysicalBlocked(blocker);
                }
                // 挂起闸只作用于远目标的持续堵死 (决战风暴主力): 40+ 帧无净
                // 位移才挂 (短暂排队 40 帧内必有进展); 近目标 (<6 格, 同点
                // 挤入) 永不挂 —— 挂起会把每格挤入从 ~12 帧拖到 ~30 帧。
                if (physicalRepathReady && _sameBlockerRepaths > 1
                    && tick - _lastProgressTick > 40
                    && Vec2.Dist(u.Pos, _target) > 6f * 32f)
                    _cursor.RaiseSuspendNative();
            }
            else _cursor.NotifyBlocked();
            // A completed member remains in MovementGroup's stable command
            // array for formation bookkeeping, but OnEnd clears its active
            // request identity. Native CMoveReq arbitration only applies while
            // both entries still reference the same live request.
            bool blockedByOwnGroup = blocker != null && u.MoveReqId >= 0
                && blocker.MoveReqId == u.MoveReqId;
            if (blockedByOwnGroup)
            {
                _group.Value.RefreshContactTargets(u,tick);
                {}
            }
            return;
        }
        if (result == MovementResult.NoOp
            && world.MovementBatch is CPrCluster speedHost && speedHost.InstalledMovementVelocity(u).LengthSquared > 0.0001f
            && !u.Snared && u.CanMove)
        {
            _consecutiveNoOpFrames++;
            if (_consecutiveNoOpFrames >= 2)
            {
                HasSustainedNoProgress = true;
            }
            return;
        }
        if (result != MovementResult.TerrainBlocked) return;
        TerrainBlockedCount++;
        LastTerrainBlockedPosition = u.Pos;
        LastTerrainBlockedWaypoint = moveTarget;
        int stationaryTicks = Math.Max(0, tick - u.Transform.LastMovedTick);
        if (_cursor.NotifyTerrainBlocked(u.Pos) != CursorState.GivenUp) return;
        TerrainGiveUp = true;
        LastCursorState = CursorState.GivenUp;
        _finishAfterCommit = true;
    }

    internal bool TryBuildInitialPath(World world, UnitLegacy unit)
    {
        if (!_initialBaseSearched && _searchGoalRadius > 0f)
        {
            if (!world.PathingWork.TryAcquire(this, CLrPathingSys.DefaultBudget,
                    PathingWorkKind.Coarse, unit.PlayerId & 0xf))
            {
                return false;
            }
            InitialBuildAttempts++;
            var route = world.CLrPathingSys.FindPath(unit.Pos, _target,
                unit.MovementType, unit.CollisionSize, unit, world.PathingWork.CurrentSearchBudget,
                _ignoredUnits, physicalContactEdge: true, goalRadius: _searchGoalRadius);
            world.PathingWork.CompleteSearch(route.ExpandedNodes);
            _initialBaseSearched = true;
            InstallInitialPath(world, unit, route, nativeFineBuffer: false);
            return true;
        }
        // 112230 evaluates 1122b0 (Acc) before 1123b0 (Sys). Installing
        // a distant Sys route first leaves it paired with an unrelated Acc
        // waypoint and makes the next local rebuild turn back (S7).
        // 1127b0 sets bit21 before 1153d0 installs +a0/+a4 records;
        // 1122b0 has no PathTex exception to this fine-first entry.
        if (!_initialBaseSearched && CLrPath.NativeContactEnabled
            && _group == null && _contactTarget == null && _pathingTarget == null
            && _completionRadius <= 0f
            && this.SoloRequestHosts(world) is CPrCluster tailHost && tailHost.TryGetSharedPoint(unit,
                out Vec2 initialMemberPoint) == true)
        {
            // 11a5a0 -> 1152d0 publishes the request point; the member then
            // builds its own CLrPath to that point through 1122b0.
            _target = initialMemberPoint;
            _lastSharedRequestTarget = initialMemberPoint;
            _hasSharedRequestTarget = true;
        }
        if (!_initialBaseSearched && CLrPath.NativeContactEnabled)
        {
            if (!War3PathingWorkSystem.TryEnterSearchSlot(ref _initialFineStamp,
                    unchecked((uint)world.MovementTick)))
            {
                return false;
            }
            InitialBuildAttempts++;
            if (!world.PathingWork.TryAcquire(this, CLrPathingAcc.DefaultBudget,
                    PathingWorkKind.Fine, unit.PlayerId & 0xf))
            {
                _initialFineStamp = 0;
                InitialBuildRefusals++;
                return false;
            }
            int budget = world.PathingWork.CurrentSearchBudget;
            PathResult route = world.CLrPathingAcc.FindMovementPath(unit.Pos, _target,
                unit.MovementType, unit.CollisionSize, unit, PathingTargetRecord, budget,
                InitialPathIgnore(unit), physicalContactEdge: true,
                nativeWorldPointsOnly: true);
            world.PathingWork.CompleteSearch(route.ExpandedNodes);
            if (route.ExpandedNodes < 0x20) _initialFineStamp = 0;
            _initialBaseSearched = true;
            InitialCoarseBudgetUsed = budget;
            InitialCoarseContinuationCount = 1;
            InstallInitialPath(world, unit, route, nativeFineBuffer: true);
            return true;
        }

        if (!_initialBaseSearched && !world.PathingWork.Active
            && !(CLrPath.NativeContactEnabled && _pathingTarget != null))
        {
            PathResult immediate = BuildInitialPathImmediately(world, unit,
                out bool nativeFineBuffer);
            InstallInitialPath(world, unit, immediate, nativeFineBuffer);
            return true;
        }

        if (!_initialBaseSearched)
        {
            // 1135e0 gates slot 0 even with a PathTex target in Route+a4.
            if (CLrPath.NativeContactEnabled
                && !War3PathingWorkSystem.TryEnterSearchSlot(ref _initialCoarseStamp,
                    unchecked((uint)world.MovementTick))) return false;
            InitialBuildAttempts++;
            if (!world.PathingWork.TryAcquire(this,
                    CLrPathingSys.DefaultBudget,
                    PathingWorkKind.Coarse,
                    unit.PlayerId & 0xf))
            {
                _initialCoarseStamp = 0;
                InitialBuildRefusals++;
                return false;
            }
            int firstBudget = world.PathingWork.CurrentSearchBudget;
            _initialBaseSearched = true;
            PathResult initial = world.CLrPathingSys.FindPath(unit.Pos, _target,
                unit.MovementType, unit.CollisionSize, unit, firstBudget,
                _ignoredUnits, _contactTarget, pathingTarget: _pathingTarget,
                physicalContactEdge: true);
            world.PathingWork.CompleteSearch(initial.ExpandedNodes);
            // Native feedback uses the pool's cumulative charge, not merely
            // this route's expansion count. Capture before any fine fallback.
            if (CLrPath.NativeContactEnabled)
                _initialCoarseStamp = (world.PathingWork.Active
                    ? world.PathingWork.CompletedSearchQuotaUsed : initial.ExpandedNodes) < 0x40
                    ? 0u : unchecked((uint)world.MovementTick);
            if (!initial.ReachedGoal && world.PathingMap.HasActiveConnectors
                && world.PathingWork.TryAcquire(this, CLrPathingAcc.DefaultBudget,
                    PathingWorkKind.Fine, unit.PlayerId & 0xf))
            {
                PathResult connectorRoute = world.CLrPathingAcc.FindPath(unit.Pos,
                    _target, unit.MovementType, unit.CollisionSize, unit,
                    world.PathingWork.CurrentSearchBudget, InitialPathIgnore(unit),
                    physicalContactEdge: true, includeNativeFineSlots: false);
                world.PathingWork.CompleteSearch(connectorRoute.ExpandedNodes);
                if (connectorRoute.ReachedGoal
                    && connectorRoute.Points is { Count: > 0 })
                    initial = connectorRoute;
            }
            InitialCoarseContinuationCount = 1;
            InstallInitialPath(world, unit, initial, nativeFineBuffer: false);
            return true;
        }
        return _cursor != null;
    }

    internal PathResult BuildInitialPathImmediately(World world, UnitLegacy unit,
        out bool nativeFineBuffer)
    {
        if (_pathingTarget != null)
        {
            PathResult contactRoute = world.CLrPathingSys.FindPath(unit.Pos,
                _target, unit.MovementType, unit.CollisionSize, unit,
                CLrPathingSys.DefaultBudget, _ignoredUnits, _contactTarget,
                pathingTarget: _pathingTarget, physicalContactEdge: true);
            InitialCoarseContinuationCount = 1;
            InitialCoarseBudgetUsed = CLrPathingSys.DefaultBudget;
            RetriedInitialStaticRoute = false;
            nativeFineBuffer = false;
            return contactRoute;
        }
        PathResult result = world.CLrPathingAcc.FindPath(unit.Pos, _target,
            unit.MovementType, unit.CollisionSize, unit,
            CLrPathingAcc.DefaultBudget,
            InitialPathIgnore(unit), physicalContactEdge: true,
            nativeWorldPointsOnly: true);
        nativeFineBuffer = true;
        if (result.BudgetExhausted && !result.ReachedGoal)
        {
            PathResult hierarchical = world.CLrPathingSys.FindPath(unit.Pos,
                _target, unit.MovementType, unit.CollisionSize, unit,
                CLrPathingSys.DefaultBudget, _ignoredUnits, _contactTarget,
                pathingTarget: _pathingTarget, physicalContactEdge: true);
            if (hierarchical.ReachedGoal)
            {
                result = hierarchical;
                nativeFineBuffer = false;
            }
        }
        InitialCoarseContinuationCount = 1;
        InitialCoarseBudgetUsed = CLrPathingAcc.DefaultBudget;
        RetriedInitialStaticRoute = false;
        return result;
    }

    internal void SetRecycledCursor(CLrPath cursor) => _recycledCursor = cursor;

    internal CLrPath AcquireInitialCursor(World world)
    {
        if (_recycledCursor != null)
        {
            CLrPath cursor = _recycledCursor;
            _recycledCursor = null;
            cursor.ResetForReuse(this);
            return cursor;
        }
        return new CLrPath(world.CLrPathingSys, world.CLrPathingAcc, this);
    }

    internal void InstallInitialPath(World world, UnitLegacy unit, PathResult route,
        bool nativeFineBuffer)
    {
        if (nativeFineBuffer && CLrPath.NativeContactEnabled)
            route = new PathResult(CLrPathSystem.NativeFineWorldPointsInPlace(route, world.PathingMap),
                route.ReachedGoal, route.ExpandedNodes, route.BudgetExhausted,
                route.SpecialEdges, route.NativeFineSlots);
        
        InitialCoarseReachedGoal = route.ReachedGoal;
        InitialCoarseBudgetExhausted = route.BudgetExhausted;
        InitialCoarsePointCount = route.Points?.Count ?? 0;
        InitialCoarseEndpoint = InitialCoarsePointCount > 0 ? route.Points[^1] : unit.Pos;
        {}
        _cursor = AcquireInitialCursor(world);
        _cursor.SetPath(route.Points, _target, unit.MovementType, unit.CollisionSize,
            unit, _completionRadius, _ignoredUnits, _contactTarget, route.ReachedGoal,
            physicalContactEdge: true,
            pathingTarget: PathingTargetRecord,
            hierarchicalIgnore: _group?.HierarchicalPathingIgnore(unit),
            specialEdges: route.SpecialEdges,
            nativeFineBuffer: nativeFineBuffer,
            // 113380 clears slot 1 when fewer than 32 nodes were expanded.
            initialFineSearchFrame: nativeFineBuffer && route.ExpandedNodes >= 0x20
                ? world.MovementTick : null,
            initialCoarseSearchStamp: _initialCoarseStamp,
            searchGoalRadius: _searchGoalRadius);
    }

    internal IReadOnlySet<UnitLegacy> InitialPathIgnore(UnitLegacy unit)
    {
        IReadOnlySet<UnitLegacy> requestIgnore = _group?.HierarchicalPathingIgnore(unit);
        if (_ignoredUnits == null || _ignoredUnits.Count == 0) return requestIgnore;
        if (requestIgnore == null || requestIgnore.Count == 0) return _ignoredUnits;
        var merged = new HashSet<UnitLegacy>(_ignoredUnits);
        merged.UnionWith(requestIgnore);
        return merged;
    }

    internal void ResetInitialPathBuild()
    {
        _initialBaseSearched = false;
        _initialFineStamp = 0;
        _initialCoarseStamp = 0;
        InitialCoarseContinuationCount = 0;
    }

}
