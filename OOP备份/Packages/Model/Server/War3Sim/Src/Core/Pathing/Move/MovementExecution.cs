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
    internal EntityRef<MovementExecutionStorage> Storage;
    private DetachedState _detached = DetachedState.Create();
    private MovementExecutionStorage Store => Storage.Entity;

    private struct DetachedState
    {
        public COrderPoint Order;
        public Vec2 Target;
        public MovementGroup? Group;
        public HashSet<UnitLegacy> IgnoredUnits;
        public float CompletionRadius;
        public UnitLegacy ContactTarget;
        public CPathingFootprint PathingTarget;
        public CPathingFootprint RequestPathingRecord;
        public CLrPath Cursor;
        public bool Initialized;
        public UnitLegacy MoveReqOwner;
        public bool FinishAfterCommit;
        public bool NativeSpecialTerminal;
        public bool MemberFineHasConnectors;
        public bool NativeMoverDa;
        public float SearchGoalRadius;
        public bool IsActive;
        public bool BehaviorSuspended;
        public uint IntentVersion;
        public int LastExecuteTick;
        public int LastCommitTick;
        public bool LastPlanSuppressed;
        public int LastEnqueueTick;
        public int LastStartTick;
        public int LastEndTick;
        public bool AbandonedByFriendlyBlock;
        public bool AbandonedByUnitBlock;
        public UnitLegacy BlockingUnit;
        public string TerminalCursorDebug;
        public string TerminalSharedMovementDebug;
        public CursorState LastCursorState;
        public bool HasSustainedNoProgress;
        public bool TerrainGiveUp;
        public bool RetriedInitialStaticRoute;
        public int InitialCoarseBudgetUsed;
        public UnitLegacy RequestTargetObject;
        public bool CursorFailureObserved;

        public static DetachedState Create() => new()
        {
            Order = new COrderPoint(),
            IsActive = true,
            LastExecuteTick = -1,
            LastCommitTick = -1,
            LastEnqueueTick = -1,
            LastStartTick = -1,
            LastEndTick = -1,
            TerminalCursorDebug = "<not-ended>",
            TerminalSharedMovementDebug = "<not-ended>",
            InitialCoarseBudgetUsed = CLrPathingSys.DefaultBudget,
        };

        public void CopyTo(MovementExecutionStorage storage)
        {
            storage.Order = Order;
            storage.Target = Target;
            storage.Group = Group;
            storage.IgnoredUnits = IgnoredUnits;
            storage.CompletionRadius = CompletionRadius;
            storage.ContactTarget = ContactTarget;
            storage.PathingTarget = PathingTarget;
            storage.RequestPathingRecord = RequestPathingRecord;
            storage.Cursor = Cursor;
            storage.Initialized = Initialized;
            storage.MoveReqOwner = MoveReqOwner;
            storage.FinishAfterCommit = FinishAfterCommit;
            storage.NativeSpecialTerminal = NativeSpecialTerminal;
            storage.MemberFineHasConnectors = MemberFineHasConnectors;
            storage.NativeMoverDa = NativeMoverDa;
            storage.SearchGoalRadius = SearchGoalRadius;
            storage.IsActive = IsActive;
            storage.BehaviorSuspended = BehaviorSuspended;
            storage.IntentVersion = IntentVersion;
            storage.LastExecuteTick = LastExecuteTick;
            storage.LastCommitTick = LastCommitTick;
            storage.LastPlanSuppressed = LastPlanSuppressed;
            storage.LastEnqueueTick = LastEnqueueTick;
            storage.LastStartTick = LastStartTick;
            storage.LastEndTick = LastEndTick;
            storage.AbandonedByFriendlyBlock = AbandonedByFriendlyBlock;
            storage.AbandonedByUnitBlock = AbandonedByUnitBlock;
            storage.BlockingUnit = BlockingUnit;
            storage.TerminalCursorDebug = TerminalCursorDebug;
            storage.TerminalSharedMovementDebug = TerminalSharedMovementDebug;
            storage.LastCursorState = LastCursorState;
            storage.HasSustainedNoProgress = HasSustainedNoProgress;
            storage.TerrainGiveUp = TerrainGiveUp;
            storage.RetriedInitialStaticRoute = RetriedInitialStaticRoute;
            storage.InitialCoarseBudgetUsed = InitialCoarseBudgetUsed;
            storage.RequestTargetObject = RequestTargetObject;
            storage.CursorFailureObserved = CursorFailureObserved;
        }

        public void CopyFrom(MovementExecutionStorage storage)
        {
            Order = storage.Order;
            Target = storage.Target;
            Group = storage.Group;
            IgnoredUnits = storage.IgnoredUnits;
            CompletionRadius = storage.CompletionRadius;
            ContactTarget = storage.ContactTarget;
            PathingTarget = storage.PathingTarget;
            RequestPathingRecord = storage.RequestPathingRecord;
            Cursor = storage.Cursor;
            Initialized = storage.Initialized;
            MoveReqOwner = storage.MoveReqOwner;
            FinishAfterCommit = storage.FinishAfterCommit;
            NativeSpecialTerminal = storage.NativeSpecialTerminal;
            MemberFineHasConnectors = storage.MemberFineHasConnectors;
            NativeMoverDa = storage.NativeMoverDa;
            SearchGoalRadius = storage.SearchGoalRadius;
            IsActive = storage.IsActive;
            BehaviorSuspended = storage.BehaviorSuspended;
            IntentVersion = storage.IntentVersion;
            LastExecuteTick = storage.LastExecuteTick;
            LastCommitTick = storage.LastCommitTick;
            LastPlanSuppressed = storage.LastPlanSuppressed;
            LastEnqueueTick = storage.LastEnqueueTick;
            LastStartTick = storage.LastStartTick;
            LastEndTick = storage.LastEndTick;
            AbandonedByFriendlyBlock = storage.AbandonedByFriendlyBlock;
            AbandonedByUnitBlock = storage.AbandonedByUnitBlock;
            BlockingUnit = storage.BlockingUnit;
            TerminalCursorDebug = storage.TerminalCursorDebug;
            TerminalSharedMovementDebug = storage.TerminalSharedMovementDebug;
            LastCursorState = storage.LastCursorState;
            HasSustainedNoProgress = storage.HasSustainedNoProgress;
            TerrainGiveUp = storage.TerrainGiveUp;
            RetriedInitialStaticRoute = storage.RetriedInitialStaticRoute;
            InitialCoarseBudgetUsed = storage.InitialCoarseBudgetUsed;
            RequestTargetObject = storage.RequestTargetObject;
            CursorFailureObserved = storage.CursorFailureObserved;
        }
    }

    internal void AttachState(World world)
    {
        if (Storage.Entity != null) return;
        Scene scene = world?.Scene;
        if (scene == null) return;
        MovementExecutionStorage storage = scene.AddChild<MovementExecutionStorage>();
        _detached.CopyTo(storage);
        Storage = storage;
    }

    internal void DetachState()
    {
        MovementExecutionStorage storage = Storage.Entity;
        if (storage == null) return;
        _detached.CopyFrom(storage);
        Storage = default;
        storage.Dispose();
    }
    internal COrderPoint Order
    {
        get => Store is { } s ? s.Order : _detached.Order;
        set { if (Store is { } s) s.Order = value; else _detached.Order = value; }
    }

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
    internal Vec2 _target
    {
        get => Store is { } s ? s.Target : _detached.Target;
        set { if (Store is { } s) s.Target = value; else _detached.Target = value; }
    }

    internal MovementGroup? _group
    {
        get => Store is { } s ? s.Group : _detached.Group;
        set { if (Store is { } s) s.Group = value; else _detached.Group = value; }
    }

    internal HashSet<UnitLegacy> _ignoredUnits
    {
        get => Store is { } s ? s.IgnoredUnits : _detached.IgnoredUnits;
        set { if (Store is { } s) s.IgnoredUnits = value; else _detached.IgnoredUnits = value; }
    }

    internal float _completionRadius
    {
        get => Store is { } s ? s.CompletionRadius : _detached.CompletionRadius;
        set { if (Store is { } s) s.CompletionRadius = value; else _detached.CompletionRadius = value; }
    }

    internal UnitLegacy _contactTarget
    {
        get => Store is { } s ? s.ContactTarget : _detached.ContactTarget;
        set { if (Store is { } s) s.ContactTarget = value; else _detached.ContactTarget = value; }
    }

    internal CPathingFootprint _pathingTarget
    {
        get => Store is { } s ? s.PathingTarget : _detached.PathingTarget;
        set { if (Store is { } s) s.PathingTarget = value; else _detached.PathingTarget = value; }
    }

    internal CPathingFootprint _requestPathingRecord
    {
        get => Store is { } s ? s.RequestPathingRecord : _detached.RequestPathingRecord;
        set { if (Store is { } s) s.RequestPathingRecord = value; else _detached.RequestPathingRecord = value; }
    }

    internal CLrPath _cursor
    {
        get => Store is { } s ? s.Cursor : _detached.Cursor;
        set { if (Store is { } s) s.Cursor = value; else _detached.Cursor = value; }
    }

    internal bool _initialized
    {
        get => Store is { } s ? s.Initialized : _detached.Initialized;
        set { if (Store is { } s) s.Initialized = value; else _detached.Initialized = value; }
    }

    internal static War3PathVisitStamps VisitStamps(World world)
    {
        Scene scene = world?.Scene;
        if (scene == null) return null;
        War3PathVisitStamps state = scene.GetComponent<War3PathVisitStamps>();
        if (state == null) state = scene.AddComponent<War3PathVisitStamps>();
        return state;
    }
    internal UnitLegacy _moveReqOwner
    {
        get => Store is { } s ? s.MoveReqOwner : _detached.MoveReqOwner;
        set { if (Store is { } s) s.MoveReqOwner = value; else _detached.MoveReqOwner = value; }
    }

    internal bool _finishAfterCommit
    {
        get => Store is { } s ? s.FinishAfterCommit : _detached.FinishAfterCommit;
        set { if (Store is { } s) s.FinishAfterCommit = value; else _detached.FinishAfterCommit = value; }
    }

    internal bool NativeSpecialTerminal
    {
        get => Store is { } s ? s.NativeSpecialTerminal : _detached.NativeSpecialTerminal;
        set { if (Store is { } s) s.NativeSpecialTerminal = value; else _detached.NativeSpecialTerminal = value; }
    }

    // Member bit19 is sampled from Route bit24 at the end of 116ee0.
    internal bool _memberFineHasConnectors
    {
        get => Store is { } s ? s.MemberFineHasConnectors : _detached.MemberFineHasConnectors;
        set { if (Store is { } s) s.MemberFineHasConnectors = value; else _detached.MemberFineHasConnectors = value; }
    }

    // 116250 rejects member bits17/18/19 and route bits28/29; bit18 is
    // represented separately by MovementGroup's adjusted-target gate.
    internal bool BlocksGroupSuppression => NativeSpecialTerminal
        ||_memberFineHasConnectors
        ||(_cursor != null && _cursor.FineResultPartial)
        ||(_cursor != null && _cursor.CoarseResultPartial);
    internal bool SuppressionSpecialTerminal => NativeSpecialTerminal;
    internal bool SuppressionFinePartial => _cursor != null && _cursor.FineResultPartial;
    internal bool SuppressionFineHasConnectors => _memberFineHasConnectors;
    internal bool _nativeMoverDa
    {
        get => Store is { } s ? s.NativeMoverDa : _detached.NativeMoverDa;
        set { if (Store is { } s) s.NativeMoverDa = value; else _detached.NativeMoverDa = value; }
    }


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
        _detached = DetachedState.Create();
        MovementTargetSystem.ResetForReuse(this, target, group, ignoredUnits, completionRadius,
            contactTarget, pathingTarget, requestTargetObject, searchGoalRadius, requestPathingRecord);
    }

    public Vec2 FinalTarget => Point;
    internal float _searchGoalRadius
    {
        get => Store is { } s ? s.SearchGoalRadius : _detached.SearchGoalRadius;
        set { if (Store is { } s) s.SearchGoalRadius = value; else _detached.SearchGoalRadius = value; }
    }

    public Vec2 MovementTarget => _target;
    public MovementGroup? Group => _group;
    // 11a240 writes request+f4; 117710 selects member+a4 independently
    // from request+78 or target-mover+98. These roles must not be aliased.
    internal CPathingFootprint PathingTargetRecord => _pathingTarget;
    internal CPathingFootprint RequestPathingRecord => _requestPathingRecord;
    internal UnitLegacy RequestTargetObject
    {
        get => Store is { } s ? s.RequestTargetObject : _detached.RequestTargetObject;
        set { if (Store is { } s) s.RequestTargetObject = value; else _detached.RequestTargetObject = value; }
    }






    internal Vec2 ResolveMovementTarget(UnitLegacy unit, Vec2 sharedTarget) =>
        MovementTargetSystem.ResolveMovementTarget(this, unit, sharedTarget);

    internal bool PathTexContactPressed(UnitLegacy u) =>
        MovementTargetSystem.PathTexContactPressed(this, u);

    // 被同组移动请求选中: 只重算该候选自己的路径，不推开单位，也不让整组同时重寻。
    internal bool RequestMoveReqReroute() => MovementPathingWorkSystem.RequestMoveReqReroute(this);
    public bool IsActive
    {
        get => Store is { } s ? s.IsActive : _detached.IsActive;
        internal set { if (Store is { } s) s.IsActive = value; else _detached.IsActive = value; }
    }

    internal bool _behaviorSuspended
    {
        get => Store is { } s ? s.BehaviorSuspended : _detached.BehaviorSuspended;
        set { if (Store is { } s) s.BehaviorSuspended = value; else _detached.BehaviorSuspended = value; }
    }

    internal bool BehaviorSuspended => _behaviorSuspended;
    internal uint IntentVersion
    {
        get => Store is { } s ? s.IntentVersion : _detached.IntentVersion;
        set { if (Store is { } s) s.IntentVersion = value; else _detached.IntentVersion = value; }
    }

    internal void SuspendBehavior(UnitLegacy unit) => MovementPathingWorkSystem.SuspendBehavior(this, unit);
    internal void ResumeBehavior() => MovementPathingWorkSystem.ResumeBehavior(this);
    public int LastExecuteTick
    {
        get => Store is { } s ? s.LastExecuteTick : _detached.LastExecuteTick;
        internal set { if (Store is { } s) s.LastExecuteTick = value; else _detached.LastExecuteTick = value; }
    }

    public int LastCommitTick
    {
        get => Store is { } s ? s.LastCommitTick : _detached.LastCommitTick;
        internal set { if (Store is { } s) s.LastCommitTick = value; else _detached.LastCommitTick = value; }
    }

    // EP-W2 诊断: 本拍求值是否落在成员抑制支 (0x42 冷却, 轻量消费对位)。
    public bool LastPlanSuppressed
    {
        get => Store is { } s ? s.LastPlanSuppressed : _detached.LastPlanSuppressed;
        internal set { if (Store is { } s) s.LastPlanSuppressed = value; else _detached.LastPlanSuppressed = value; }
    }

    public int LastEnqueueTick
    {
        get => Store is { } s ? s.LastEnqueueTick : _detached.LastEnqueueTick;
        internal set { if (Store is { } s) s.LastEnqueueTick = value; else _detached.LastEnqueueTick = value; }
    }

    public int LastStartTick
    {
        get => Store is { } s ? s.LastStartTick : _detached.LastStartTick;
        internal set { if (Store is { } s) s.LastStartTick = value; else _detached.LastStartTick = value; }
    }

    public int LastEndTick
    {
        get => Store is { } s ? s.LastEndTick : _detached.LastEndTick;
        internal set { if (Store is { } s) s.LastEndTick = value; else _detached.LastEndTick = value; }
    }

    public bool AbandonedByFriendlyBlock
    {
        get => Store is { } s ? s.AbandonedByFriendlyBlock : _detached.AbandonedByFriendlyBlock;
        internal set { if (Store is { } s) s.AbandonedByFriendlyBlock = value; else _detached.AbandonedByFriendlyBlock = value; }
    }

    public bool AbandonedByUnitBlock
    {
        get => Store is { } s ? s.AbandonedByUnitBlock : _detached.AbandonedByUnitBlock;
        internal set { if (Store is { } s) s.AbandonedByUnitBlock = value; else _detached.AbandonedByUnitBlock = value; }
    }

    public UnitLegacy BlockingUnit
    {
        get => Store is { } s ? s.BlockingUnit : _detached.BlockingUnit;
        internal set { if (Store is { } s) s.BlockingUnit = value; else _detached.BlockingUnit = value; }
    }

    /// <summary>诊断: 转发给 CLrPath 的配额门 owner 身份。</summary>
    public object WorkOwner => _cursor == null ? null : _cursor.WorkOwner;
    public string DescribeOwner()=> $"move:u={_moveReqOwner?.SimulationId}/{_moveReqOwner?.TypeId} "
        +$"active={IsActive} finish={_finishAfterCommit} order={_moveReqOwner?.Current?.GetType().Name} "
        +$"execute={LastExecuteTick} target={_target} state={LastCursorState}";
    public Vec2 CursorGoalDebug => _cursor == null ? _target : _cursor.Goal;
    public string RequestHostDebug => _moveReqOwner?.World is World world
        ? this.SoloRequestHosts(world)?.SharedPointDebug(_moveReqOwner) ?? "<none>"
        : "<none>";
    public string SharedMovementDebug =>
        (_group != null ? _group.Value.SharedMovementDebug(_moveReqOwner) : null) ?? "<none>";
    
    public string RecoveryDebug =>
        $"initial={InitialCoarseReachedGoal}/{InitialCoarseBudgetExhausted} "
        +$"active={IsActive} owner={_moveReqOwner?.SimulationId} "
        +$"attempts={InitialBuildAttempts} refused={InitialBuildRefusals}";
    public string TerminalCursorDebug
    {
        get => Store is { } s ? s.TerminalCursorDebug : _detached.TerminalCursorDebug;
        internal set { if (Store is { } s) s.TerminalCursorDebug = value; else _detached.TerminalCursorDebug = value; }
    }

    public string TerminalSharedMovementDebug
    {
        get => Store is { } s ? s.TerminalSharedMovementDebug : _detached.TerminalSharedMovementDebug;
        internal set { if (Store is { } s) s.TerminalSharedMovementDebug = value; else _detached.TerminalSharedMovementDebug = value; }
    }

    internal int RouteGeneration => _cursor == null ? -1 : _cursor.RouteGeneration;
    internal CLrPath? DebugCursor => _cursor == null ? null : _cursor;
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
        _moveReqOwner?.BoundPathState?.SharedMovementBudgetExhausted == true
            || (_group?.SharedMovementBudgetExhausted(_moveReqOwner) ?? false);
    internal UnitPathState PathState => _moveReqOwner?.BoundPathState;
    public Vec2 LastWaypoint => PathState?.LastWaypoint ?? default;
    public MovementResult LastMovementResult => PathState?.LastMovementResult ?? MovementResult.NoOp;
    public CursorState LastCursorState
    {
        get => Store is { } s ? s.LastCursorState : _detached.LastCursorState;
        internal set { if (Store is { } s) s.LastCursorState = value; else _detached.LastCursorState = value; }
    }

    public bool InitialCoarseReachedGoal => PathState?.InitialCoarseReachedGoal == true;
    public bool InitialCoarseBudgetExhausted => PathState?.InitialCoarseBudgetExhausted == true;
    public Vec2 InitialCoarseEndpoint => PathState?.InitialCoarseEndpoint ?? default;
    public int InitialCoarsePointCount => PathState?.InitialCoarsePointCount ?? 0;
    public int TerrainBlockedCount => PathState?.TerrainBlockedCount ?? 0;
    public bool HasSustainedNoProgress
    {
        get => Store is { } s ? s.HasSustainedNoProgress : _detached.HasSustainedNoProgress;
        internal set { if (Store is { } s) s.HasSustainedNoProgress = value; else _detached.HasSustainedNoProgress = value; }
    }

    public bool TerrainGiveUp
    {
        get => Store is { } s ? s.TerrainGiveUp : _detached.TerrainGiveUp;
        internal set { if (Store is { } s) s.TerrainGiveUp = value; else _detached.TerrainGiveUp = value; }
    }

    public Vec2 LastTerrainBlockedPosition => PathState?.LastTerrainBlockedPosition ?? default;
    public Vec2 LastTerrainBlockedWaypoint => PathState?.LastTerrainBlockedWaypoint ?? default;
    public bool RetriedInitialStaticRoute
    {
        get => Store is { } s ? s.RetriedInitialStaticRoute : _detached.RetriedInitialStaticRoute;
        internal set { if (Store is { } s) s.RetriedInitialStaticRoute = value; else _detached.RetriedInitialStaticRoute = value; }
    }

    public bool HasRemainingPath => _cursor != null && _cursor.HasPath;
    internal bool WaitingForPath => _cursor == null;

    public List<Vec2> RemainingCoarsePath() => new List<Vec2>();
    public List<Vec2> RemainingFinePath() => new List<Vec2>();

    public int InitialCoarseBudgetUsed
    {
        get => Store is { } s ? s.InitialCoarseBudgetUsed : _detached.InitialCoarseBudgetUsed;
        internal set { if (Store is { } s) s.InitialCoarseBudgetUsed = value; else _detached.InitialCoarseBudgetUsed = value; }
    }

    public int InitialCoarseContinuationCount => PathState?.InitialCoarseContinuationCount ?? 0;
    // 诊断: 初建路径的尝试/配额门拒签次数 (判"游标永远拿不到"是饿死还是搜不出)
    public int InitialBuildAttempts => PathState?.InitialBuildAttempts ?? 0;
    public int InitialBuildRefusals => PathState?.InitialBuildRefusals ?? 0;




    internal void ReleasePathingWorkReservation(UnitLegacy u) => MovementPathingWorkSystem.ReleasePathingWorkReservation(this, u);
    public void OnPathingWorkSeatReleased() => MovementPathingWorkSystem.OnPathingWorkSeatReleased(this);
    internal void ResetForRebuild() => MovementTargetSystem.ResetForRebuild(this);

    // Native 03f230 can install a new task scalar on the same unit mover.
    // Caller rebuilds the cursor when changing between task phases.
    internal void InstallTaskCompletionRadius(float radius) => MovementPathingWorkSystem.InstallTaskCompletionRadius(this, radius);

    public void UpdateTarget(Vec2 target, float repathThreshold = 64f, float completionRadius = 0f) =>
        MovementTargetSystem.UpdateTarget(this, target, repathThreshold, completionRadius);

    internal void ExecuteRegisteredMovementEvent(UnitLegacy u) =>
        MovementExecuteSystem.ExecuteRegisteredMovementEvent(this, u);

    internal COrder ExecuteCore(UnitLegacy u, float dt) =>
        MovementExecuteSystem.ExecuteCore(this, u, dt);

    internal bool ShouldHoldForRequestRouteFailure(UnitLegacy u) =>
        MovementExecuteSystem.ShouldHoldForRequestRouteFailure(this, u);

    internal COrder EvaluateCursor(UnitLegacy u, World world, float dt) =>
        MovementDriveSystem.EvaluateCursor(this, u, world, dt);

    internal bool CursorFailureObserved
    {
        get => Store is { } s ? s.CursorFailureObserved : _detached.CursorFailureObserved;
        set { if (Store is { } s) s.CursorFailureObserved = value; else _detached.CursorFailureObserved = value; }
    }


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

    internal void RefreshSharedMovementState(UnitLegacy u, World world) =>
        MovementDriveSystem.RefreshSharedMovementState(this, u, world);

    internal void ApplySharedRequestTarget(UnitLegacy u, World world, Vec2 requestTarget) =>
        MovementDriveSystem.ApplySharedRequestTarget(this, u, world, requestTarget);

    internal delegate bool SoloTryGetSharedPoint(CPrCluster host, UnitLegacy unit, out Vec2 point);











    // 0x6f116ee0 acks the entry completion only from 11c320's completion
    // output. CLrPath terminal 4 alone does not set that output (EP163).





    internal bool TryFinishPathTexContact(UnitLegacy u, World world) =>
        MovementArrivalSystem.TryFinishPathTexContact(this, u, world);

    internal bool MarkVisitedProgressCell(UnitLegacy u, World world, int cellX, int cellY) =>
        MovementArrivalSystem.MarkVisitedProgressCell(this, u, world, cellX, cellY);

    internal void EnsureInitialized(UnitLegacy u, World world) =>
        MovementArrivalSystem.EnsureInitialized(this, u, world);

    internal bool TryFinishArrival(UnitLegacy u, World world, float dt, out COrder result) =>
        MovementArrivalSystem.TryFinishArrival(this, u, world, dt, out result);

    internal void LogStallDiagnostic(UnitLegacy u, World world, CursorState st, int stationaryTicks) =>
        MovementArrivalSystem.LogStallDiagnostic(this, u, world, st, stationaryTicks);

    internal COrder HandleCursorState(UnitLegacy u, World world, float dt, CursorState st,
        Vec2 next, int stationaryTicks, bool specialTerminal) =>
        MovementCursorStateSystem.HandleCursorState(this, u, world, dt, st, next, stationaryTicks, specialTerminal);

    internal COrder HandleArrivedState(UnitLegacy u, World world, int stationaryTicks) =>
        MovementCursorStateSystem.HandleArrivedState(this, u, world, stationaryTicks);

    internal COrder HandleGivenUpState(UnitLegacy u, World world, int stationaryTicks, bool specialTerminal) =>
        MovementCursorStateSystem.HandleGivenUpState(this, u, world, stationaryTicks, specialTerminal);

    internal void CommitMovement(UnitLegacy u, Vec2 moveTarget, MovementResult result, int tick,
        UnitLegacy reportedBlockingUnit = null) =>
        MovementCommitSystem.CommitMovement(this, u, moveTarget, result, tick, reportedBlockingUnit);

    internal bool TryBuildInitialPath(World world, UnitLegacy unit) =>
        MovementInitialPathSystem.TryBuildInitialPath(this, world, unit);

    internal PathResult BuildInitialPathImmediately(World world, UnitLegacy unit,
        out bool nativeFineBuffer) =>
        MovementInitialPathSystem.BuildInitialPathImmediately(this, world, unit, out nativeFineBuffer);

    internal CLrPath AcquireInitialCursor(World world, UnitLegacy unit) =>
        MovementInitialPathSystem.AcquireInitialCursor(this, world, unit);

    internal void InstallInitialPath(World world, UnitLegacy unit, PathResult route,
        bool nativeFineBuffer) =>
        MovementInitialPathSystem.InstallInitialPath(this, world, unit, route, nativeFineBuffer);

    internal IReadOnlySet<UnitLegacy> InitialPathIgnore(UnitLegacy unit) =>
        MovementInitialPathSystem.InitialPathIgnore(this, unit);

    internal void ResetInitialPathBuild(UnitLegacy unit) =>
        MovementInitialPathSystem.ResetInitialPathBuild(this, unit);

}
