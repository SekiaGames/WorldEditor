using System;
using System.Collections.Generic;
namespace ET.OpenWC3.Pathing;

// Adapter states, not raw Game.dll return codes. Native 0 means a movement
// operand is available; this layer uses Stepping (and some Rerouted paths).
public enum CursorState
{
    Arrived = 0,         // 到达目标
    Suspended = 1,       // 挂起退避中 (下帧再来)
    Refining = 2,        // 段细化进行中
    Rerouted = 3,        // 原版 1139e0→112a60 的 PathTex 接触出口；旧适配器另有用途
    GivenUp = 4,         // 重试用尽, 放弃
    Stepping = 5,        // 正常步进到 nextWaypoint
    SoftBlocked = 0x100000,  // 软阻塞, 调用方视为继续/让路
    Waygate = 0x200000,      // consumed a typed connector edge this tick
}

// 段细化结果: 必须区分"节流等待"(短暂, 自解) 与"真失败"(需升级到重寻),
// 混为一谈会让正常推进被 20 帧挂起惩罚, 或让真失败永远等不到升级。
enum RefineResult { Ok, Throttled, Deferred, Failed }

// 双游标编排器 (对标 NIpse::CLrPath):
//   update FUN_6f112230 (advanceFine 优先, 返回 0 才 advanceCoarse),
//   三级触发 (refineSegment -> recompute -> requestReroute),
//   粗层视线拉绳 FUN_6f114340+FUN_6f115480, 挂起退避 20 帧, 9 帧节流。
//   粗路径由 CLrPathingSys 生成, 每段由 CLrPathingAcc 细化。

[EnableClass]
public sealed class CLrPath
{
    readonly CLrPathingSys _createdCoarse;
    readonly CLrPathingAcc _createdFine;
    readonly object _createdWorkOwner;
    internal CLrPathingSys Coarse { get => Cursor.Coarse; set => Cursor.Coarse = value; }
    CLrPathingAcc Fine { get => Cursor.Fine; set => Cursor.Fine = value; }
    CProximityMap MapRef { get => Cursor.Map; set => Cursor.Map = value; }
    internal object PathingWorkOwner { get => Cursor.PathingWorkOwner; set => Cursor.PathingWorkOwner = value; }

    internal IReadOnlyList<Vec2> CoarseWaypoints { get => Cursor.CoarseWaypoints; set => Cursor.CoarseWaypoints = value; }
    // Search into the inactive private buffer: a rejected reroute must not
    // overwrite the installed route. Never reuse a caller's SetPath list.
    List<Vec2> CoarseSearchBufferA { get => Cursor.CoarseSearchBufferA; set => Cursor.CoarseSearchBufferA = value; }
    List<Vec2> CoarseSearchBufferB { get => Cursor.CoarseSearchBufferB; set => Cursor.CoarseSearchBufferB = value; }
    const int MaxRetainedCoarseSearchPoints=512;
    IReadOnlyList<PathSpecialEdge> CoarseSpecialEdges { get => Cursor.CoarseSpecialEdges; set => Cursor.CoarseSpecialEdges = value; }
    IReadOnlyList<PathSpecialEdge> FineSpecialEdges { get => Cursor.FineSpecialEdges; set => Cursor.FineSpecialEdges = value; }
    List<Vec2> FineSpecialEdgePoints { get => Cursor.FineSpecialEdgePoints; set => Cursor.FineSpecialEdgePoints = value; }
    public bool HasConnectorRoute => CoarseSpecialEdges?.Count > 0
        || ReferenceEquals(FineWaypoints,FineSpecialEdgePoints)&&FineSpecialEdges?.Count>0;
    PathCursorState _stagingCursor;
    EntityRef<UnitPathState> _pathStateBound;
    internal UnitPathState PathState
    {
        get => _pathStateBound.Entity;
        set => _pathStateBound = value;
    }
    internal void BindPathState(UnitPathState state)
    {
        PathState = state;
        if (state == null) return;
        state.Cursor = _stagingCursor;
    }

    internal ref PathCursorState Cursor
    {
        get
        {
            if (PathState != null) return ref PathState.Cursor;
            return ref _stagingCursor;
        }
    }

    internal int CoarseCursor { get => Cursor.CoarseCursor; set => Cursor.CoarseCursor = value; }
    bool CoarseReachedGoal { get => Cursor.CoarseReachedGoal; set => Cursor.CoarseReachedGoal = value; }
    // Installed coarse-buffer outcome. Raw bit28 is CoarseResultPartial below;
    // negating this value is insufficient after a buffer reset.

    internal List<Vec2> FineWaypoints { get => Cursor.FineWaypoints; set => Cursor.FineWaypoints = value; }
    internal int FineCursor { get => Cursor.FineCursor; set => Cursor.FineCursor = value; }

    internal Vec2 GoalPoint { get => Cursor.Goal; set => Cursor.Goal = value; }
    internal Vec2 AdaptiveGoal { get => Cursor.AdaptiveGoal; set => Cursor.AdaptiveGoal = value; } // Native +24/+28; GoalPoint is +1c/+20.
    internal bool FineResultPartial { get => Cursor.FineResultPartial; set => Cursor.FineResultPartial = value; }
    // Raw bit28 differs from !CoarseReachedGoal after a slot reset: both
    // partial-result bits are cleared before any replacement search runs.
    internal bool CoarseResultPartial { get => Cursor.CoarseResultPartial; set => Cursor.CoarseResultPartial = value; }
    // Route+0x88 bit24 comes from Acc+0xa0 after fine reconstruction.
    // Keep the last search result across slot consumption/reset until the next fine search.
    internal bool FinePathHasConnectors { get; private set; }

    // Native 113543 compares the installed endpoint, not a search status enum.
    // Managed buffers run start->goal and already contain world coordinates.
    internal void RecordFineEndpoint(Vec2 requested, Vec2 endpoint)
    {
        FineResultPartial = endpoint.X != requested.X || endpoint.Y != requested.Y;
        if (FineResultPartial) AdaptiveGoal = endpoint;
    }
    internal MovementType MoveType { get => Cursor.MoveType; set => Cursor.MoveType = value; }
    internal float CollisionSize { get => Cursor.CollisionSize; set => Cursor.CollisionSize = value; }
    internal UnitLegacy Self
    {
        get => Cursor.Owner;
        set => Cursor.Owner = value;
    }
    float CompletionRadius { get => Cursor.CompletionRadius; set => Cursor.CompletionRadius = value; }
    float SearchGoalRadius { get => Cursor.SearchGoalRadius; set => Cursor.SearchGoalRadius = value; }
    internal IReadOnlySet<UnitLegacy> Ignore { get => Cursor.Ignore; set => Cursor.Ignore = value; }
    IReadOnlySet<UnitLegacy> HierarchicalIgnore { get => Cursor.HierarchicalIgnore; set => Cursor.HierarchicalIgnore = value; }
    internal UnitLegacy ContactTarget { get => Cursor.ContactTarget; set => Cursor.ContactTarget = value; } // 环扫触及即算抵达 (攻击目标)
    internal CPathingFootprint PathingTarget { get => Cursor.PathingTarget; set => Cursor.PathingTarget = value; }
    internal bool PhysicalContactEdge { get => Cursor.PhysicalContactEdge; set => Cursor.PhysicalContactEdge = value; }
    internal bool NeedsRepath { get => Cursor.NeedsRepath; set => Cursor.NeedsRepath = value; }
    // Native CLrPath+0x88 bit20 (0x100000): the finalization tail ORs it in
    // (0x6f11db72) and 0x6f112230 tests it on entry, returning 0x100000 instead
    // of searching again. That is the difference between "close the path" and the
    // port's previous "reschedule a search next tick".
    bool Closed { get => Cursor.Closed; set => Cursor.Closed = value; }
    internal bool PathClosed => Closed;
    // E-A (CLrPath+0x88 bit25 = 0x2000000): 0x6f11362c 在 Sys 入口过完节流、问门之前置位;
    // 0x6f1133ad 在 Acc 入口过完节流、问门之前检查它, 置位时调 0x6f114f50 把本 CLrPath
    // 从 Sys 槽 (+0x54) 摘出并清位 (c3 执行: 队列 1→0、两链接归 0、bit25 清 0)。
    internal bool CoarseSlotHeld { get => Cursor.CoarseSlotHeld; set => Cursor.CoarseSlotHeld = value; }
    // 0x6f11c3de `CMP EAX,[ECX+0xa4]` + 0x6f11c3ea `CMOVNZ EBX,EDX`: 成员目标身份变化是
    // 逐帧逐成员路线槽重置 (0x6f11c400 支) 的第二条析取项。端口无 +0xa4, 用
    // "移动目标被替换"事件 (UpdateTarget) 代替, 在下一次成员 tick 消费时清零。
    bool MemberTargetChanged { get => Cursor.MemberTargetChanged; set => Cursor.MemberTargetChanged = value; }
    // F1: "上次重置记录点" = 原生 CLrPath+0x1c/+0x20。0x6f1152d0 在重置时把传入点写进该字段
    // (0x6f1152ec-0x6f11530a, 切片 A 逐位执行), 而 0x6f114590 恰恰拿它当同块比较的操作数
    // (0x6f1145a1/0x6f1145b0, 切片 B-D 执行) => 重置自我解除武装: 同一个点再问返回
    // (ret=0,out=1), 两条戳全 0 也不触发; 只有点离开 2 世界单位的块且两戳都 >=10 tick
    // 陈旧才恢复触发 (切片 C/D)。落地 E1 比的是 GoalPoint, 故锚点永不复位。
    Vec2 MemberResetAnchor { get => Cursor.MemberResetAnchor; set => Cursor.MemberResetAnchor = value; }

    internal int SuspendCount { get => Cursor.SuspendCount; set => Cursor.SuspendCount = value; }
    internal int RetryCount { get => Cursor.RetryCount; set => Cursor.RetryCount = value; } // FUN_6f1139e0: remaining reroute attempts
    internal ref uint CoarseStamp => ref Cursor.CoarseStamp;
    internal ref uint FineStamp => ref Cursor.FineStamp; // Native +7c/+80: shared by slot gates and route age.
    internal int FrameCounter { get => Cursor.FrameCounter; set => Cursor.FrameCounter = value; }
    internal HashSet<(int X, int Y)> PartialEndpoints { get => Cursor.PartialEndpoints; set => Cursor.PartialEndpoints = value; }
    internal int RouteGenerationState { get => Cursor.RouteGeneration; set => Cursor.RouteGeneration = value; }
    internal bool UnitBlockedReroute { get => Cursor.UnitBlockedReroute; set => Cursor.UnitBlockedReroute = value; }
    internal bool PhysicalContactRefine { get => Cursor.PhysicalContactRefine; set => Cursor.PhysicalContactRefine = value; }
    internal HashSet<UnitLegacy> ContactBlocker { get => Cursor.ContactBlocker; set => Cursor.ContactBlocker = value; } // 物理 AABB 接触者, 下次细化强制占用
    internal bool RequestTerminalFailure { get => Cursor.RequestTerminalFailure; set => Cursor.RequestTerminalFailure = value; }
    Vec2 RouteOrigin { get => Cursor.RouteOrigin; set => Cursor.RouteOrigin = value; }
    internal UnitLegacy LocalCollisionBlocker { get; set; }
    // The original 112230/1123b0 member cursor is the production path.
    // "0" remains available for controlled A/B replays of the old dispatcher.
    [StaticField]
    internal static bool NativeContactEnabled =>
        ReleaseNativeContactEnabled;
    // Release configuration is chosen at startup. Diagnostic replays retain
    // their in-process flag overrides without querying the OS in every move.
    [StaticField]
    static readonly bool ReleaseNativeContactEnabled =
        Environment.GetEnvironmentVariable("OPENWC3_NATIVE_CONTACT_DISPATCH") != "0";
    [StaticField]
    static readonly bool PartialNativeHandoffEnabled =
        Environment.GetEnvironmentVariable("OPENWC3_PARTIAL_NATIVE_HANDOFF") != "0";
    internal bool NativeNormalContactDispatch
    {
        get => Cursor.NativeNormalContactDispatch;
        set
        {
            Cursor.NativeNormalContactDispatch = value;
            Cursor.NativeDispatchExplicit = true;
        }
    }
    bool NativeDispatchExplicit
    {
        get => Cursor.NativeDispatchExplicit;
        set => Cursor.NativeDispatchExplicit = value;
    }
    // 112230's closed and suspend entry arms return without touching the
    // caller's waypoint operand, which 11c320 initialized to its target.
    internal bool LastNativeEarlyReturnWithoutWaypointWrite { get; private set; }
    internal const int SuspendFrames = 20;      // 0x14
    const int RerouteRetryBase = 7;    // FUN_6f115120: syncRandom(2) + 7
    // FUN_6f115120 短档: COMISS d² vs [0x6fbc66f8] (初值桩 0x6f00383a 写 144 ⇒ 12 基础寻路格),
    // SETA 得 BL = (d² > 阈值)。BL≠0 或 [拥有者+0x38] > 1 都跳长档, 故短档 = 近且落单。
    const int ShortWindowRetries = 2;
    const float ShortWindowDistSq = 144f;
    // DAT_6f9612ec = {10,10,64,32}; 槽 0 (粗搜/重寻) 的周期与槽 1 同为 10 (EP87 D4a)。
    const int RecomputeInterval = 10;
    internal const int RecomputeIntervalTicks = RecomputeInterval;
    // FUN_6f115060 槽 1 周期 (DAT_6f9612ec[1] = 10): 每条 CLrPath 的段细化间隔。
    internal const int NativeRefineInterval = 10;
    // Historical diagnostic observation window, NOT a proven native upper bound.
    // EP72: 1139e0 does not install 20 ticks; that wait belongs to 112660.
    // Keep the existing test window unchanged; expiry alone cannot prove deadlock.
    internal const int NativeRetryWaitUpperBound = 8 * SuspendFrames
        + 2 * RecomputeInterval;
    // EP-Y10 字节验证：native {[Route+0x84]=700 粗, [+0x86]=400 细}（ctor 0x19002bc 小端）——
    // 本处 粗=700/细=400 与 native 一致，无需调整。
    const int FineBudget = CLrPathingAcc.DefaultBudget;
    internal const int CoarseBudget = CLrPathingSys.DefaultBudget;
    // EP104/EP363: the native fine table uses 64-world-unit cells. 114230's
    // DAT_6fbc66fc=10.0 therefore means 640 world units, not base-WPM 320.
    internal const float FineLookaheadDistance = 640f;
    // Game.dll 每次粗搜固定最多展开 700 节点；耗尽后消费 closest partial，
    // 而不是把下一次搜索扩大为 1400/2800 或全图穷举。
    // 航点推进阈值 = 0.49 cell = 15.68 世界单位。原生 DAT_6fb593e8 静态初始化为 0.49
    // (raw 0x3efae148), FUN_6f112660 @0x6f112685-0x6f1126a4 的用法是: distSq = 平方距离,
    // 再 sf_mul(0.49,0.49) 得 0.49², COMISS 0.49² vs distSq, JC 则不推进。
    // FUN_6f1137c0 (是否走到粗航点) 用同一常量。旧值 4.0 紧了约 4 倍。
    // 最终目标也使用同一阈值：FUN_6f1137c0 在细/粗路径都耗尽时仍以
    // DAT_6fb593e8(0.49 cell) 判断完成，命中后直接返回终态。
    public const float GoalTolerance = 15.68f;
    // FUN_6f053660 returns squared cell-space distance. FUN_6f112660 and
    // FUN_6f1137c0 square DAT_6fb593e8 (0.49) via FUN_6f0527e0 before
    // comparing it with that distance: the linear radius is 0.49 cell.
    const float ArrivalThreshold = GoalTolerance;
    public const float NativeArrivalThreshold = GoalTolerance;
    // 112660 compares in the fine-table domain (64 world units per cell),
    // while 1137c0's coarse near gate uses the base 32-unit cell domain.
    public const float NativeFineArrivalThreshold = 0.49f * 64f;

    public CLrPath(CLrPathingSys coarse, CLrPathingAcc fine,
        object pathingWorkOwner = null)
    {
        _createdCoarse = coarse;
        _createdFine = fine;
        _createdWorkOwner = pathingWorkOwner ?? this;
        _stagingCursor = PathCursorState.CreateDefault(NativeContactEnabled);
        _stagingCursor.Coarse = coarse;
        _stagingCursor.Fine = fine;
        _stagingCursor.Map = coarse?.Map;
        _stagingCursor.PathingWorkOwner = _createdWorkOwner;
    }

    // Clear only the state that SetPath does not already replace. The caller
    // must still cancel quota reservations and install a fresh route afterward.
    // Engine, map and owner identity stay bound to the same world/order.
    internal void ResetForReuse(object pathingWorkOwner)
    {
    PathingWorkOwner= pathingWorkOwner;
        CoarseSlotHeld = false;
        FinePathHasConnectors = false;
        CoarseResultPartial = false;
        MemberTargetChanged = false;
    FrameCounter= 0;
        PartialEndpoints = null;
    UnitBlockedReroute = false;
    PhysicalContactRefine= false;
    ContactBlocker= null;
    RequestTerminalFailure= false;
        NativeNormalContactDispatch = NativeContactEnabled;
        LastNativeEarlyReturnWithoutWaypointWrite = false;
        LocalCollisionCheckSerial = 0;
        LastLocalCheckClean = false;
    }

    public void SetPath(List<Vec2> coarseWaypoints, Vec2 goal,
        MovementType mt, float collisionSize, UnitLegacy self,
        float completionRadius = 0f, IReadOnlySet<UnitLegacy> ignore = null,
        UnitLegacy contactTarget = null, bool coarseReachedGoal = true,
        bool physicalContactEdge = false,
        CPathingFootprint pathingTarget = null,
        IReadOnlySet<UnitLegacy> hierarchicalIgnore = null,
        IReadOnlyList<PathSpecialEdge> specialEdges = null,
        bool nativeFineBuffer = false, int? initialFineSearchFrame = null,
        uint initialCoarseSearchStamp = 0, float searchGoalRadius = 0f)
    {
    Self= self;
        if (self != null) self.Path = this;
    ContactTarget= contactTarget;
    PathingTarget= pathingTarget;
        // PathTex object routes use the same native 112230 fine/coarse slot
        // dispatch as ordinary object routes. Recompute on every install so a
        // reused cursor cannot carry this choice into a later point order.
        if (!NativeDispatchExplicit)
            NativeNormalContactDispatch = NativeContactEnabled || pathingTarget != null;
    PhysicalContactEdge= physicalContactEdge || pathingTarget != null;
        CoarseWaypoints = nativeFineBuffer
            ? Array.Empty<Vec2>()
            : coarseWaypoints ?? (IReadOnlyList<Vec2>)Array.Empty<Vec2>();
        CoarseSpecialEdges=specialEdges;
        CoarseReachedGoal = coarseReachedGoal;
        CoarseResultPartial = !nativeFineBuffer && !coarseReachedGoal;
    GoalPoint= goal;
        AdaptiveGoal = goal;
        SearchGoalRadius = MathF.Max(0f, searchGoalRadius);
        if (SearchGoalRadius > 0f && coarseReachedGoal && coarseWaypoints is { Count: > 0 })
            AdaptiveGoal = coarseWaypoints[^1];
        // F1: 安装期锚点与目标同源 (EP75 静态读法: +0x1c/+0x20 由 1152d0/1153d0 写入)。
        MemberResetAnchor = goal;
        FineResultPartial = false;
    MoveType= mt;
    CollisionSize= collisionSize;
    Self= self;
        _pathingQueryVersion=self?.PathingQueryVersion??0;
        CompletionRadius = completionRadius;
    Ignore= ignore;
        HierarchicalIgnore = MergeIgnoreSets(ignore, hierarchicalIgnore);
        RouteOrigin = Self?.Pos ?? (coarseWaypoints != null && coarseWaypoints.Count > 0
            ? coarseWaypoints[0] : goal);
    NeedsRepath= false;
        // 0x6f114e90 clears +0x88 bit20 on every route install, so an installed route
        // is never the closed state.
        Closed = false;
        CoarseCursor = NativeNormalContactDispatch ? this.NativeInitialCoarseIndex(CoarseWaypoints.Count) : 0;
        if (!NativeNormalContactDispatch) SkipInitialCoarseCell(Self?.Pos ?? default);
        // FUN_6f10f180 writes the CLrPathingAcc parent chain straight into
        // CLrPath +0x54. FUN_6f114230 consumes that same buffer; mixed-level
        // nodes are not an intermediate coarse route that needs a second A*.
    FineWaypoints= nativeFineBuffer ? coarseWaypoints : null;
        FineSpecialEdgePoints = FineWaypoints;
        FineSpecialEdges = nativeFineBuffer ? specialEdges : null;
        if (nativeFineBuffer) FinePathHasConnectors = specialEdges is { Count: > 0 };
    FineCursor= nativeFineBuffer ? 0 : -1;
    SuspendCount = 0;
        LocalCollisionBlocker = null;
    RetryCount= 0;
        // 1135e0's initial search ran in the order adapter; preserve its slot-0
        // feedback exactly as the cursor's own coarse search would.
    CoarseStamp= initialCoarseSearchStamp;
        // 113380 enters through 115060(slot=1), which stamps +0x80 before
        // searching. The initial Acc result is computed by the order adapter
        // before SetPath, so retain that same CLrPath timestamp here.
    FineStamp= nativeFineBuffer && initialFineSearchFrame.HasValue
            ? unchecked((uint)initialFineSearchFrame.Value) : 0;
    RouteGenerationState= 1;
        ReanchorInstalledFine(RouteOrigin);
    }

    // 目标移动时重算 (对标 COrderTarget 追击目标移动)
    public void UpdateTarget(Vec2 target, float repathThreshold = 64f, float completionRadius = 0f)
    {
        if (completionRadius > 0f) CompletionRadius = completionRadius;
        // Object pursuit publishes the live point through CAbilityMove._target.
        // 11c320 -> 114590 -> 1152d0 owns its member route refresh. Running
        // the point-order adapter here as well resets the route twice, arms
        // an extra reroute, and reports coordinate motion as target identity
        // replacement. That stalls a chase at each refresh of a fleeing unit.
        if (ContactTarget != null && NativeNormalContactDispatch) return;
        if (Vec2.Dist(target, GoalPoint) <= repathThreshold) return;
        if (NativeNormalContactDispatch)
        {
            if (!NativeRequestTerminalEligible(target, Self?.World?.MovementTick ?? FrameCounter)) return;
            // 1152d0 resets both route slots and retry/wait before target writes.
            ResetForMovementRequestTerminal();
            CoarseSpecialEdges = null;
        }
    GoalPoint= target;
        AdaptiveGoal = target;
        CoarseResultPartial = false;
        FineResultPartial = false;
    NeedsRepath= true;
        CoarseReachedGoal = false;
        // 0x6f11c3de `CMP EAX,[ECX+0xa4]` / 0x6f11c3ea `CMOVNZ`: 目标身份变化 ⇒
        // 下一次成员 tick (0x6f11c400 支) 重置两个路线槽。
        MemberTargetChanged = true;
    }

    public bool HasPath => CoarseWaypoints != null && CoarseWaypoints.Count > 0;
    public Vec2 Goal => GoalPoint;
    // 判到达用的目标: 有追击目标时取它的实时位置 (路径本身仍按 repathThreshold 节流重算)
    internal Vec2 ArrivalGoal => ContactTarget != null && ContactTarget.Alive ? ContactTarget.Pos : GoalPoint;
    public int RouteGeneration => RouteGenerationState;
    /// <summary>诊断: 配额门的 owner 身份 (同一 CLrPath 的所有搜索共用)。</summary>
    public object WorkOwner => PathingWorkOwner;

    // FUN_6f114590(param_3=1): its third output is true when the stored target
    // and current target share the same two-cell quantized block, or when both
    // route timestamps are at least 10 ticks old. FUN_6f11c320 only turns a
    // return-4 terminal into entry 0x20000 when this output is true.
    // EP75: 1152d0/1153d0 write the target to +1c/+20, not the route origin.
    internal bool NativeRequestTerminalEligible(Vec2 target, int frame)
    {
        bool sameBlock = (MapRef.CellX(GoalPoint.X) >> 1) == (MapRef.CellX(target.X) >> 1)
            && (MapRef.CellY(GoalPoint.Y) >> 1) == (MapRef.CellY(target.Y) >> 1);
        uint now = unchecked((uint)frame);
        bool bothOld = unchecked(now - CoarseStamp) > 9u
            && unchecked(now - FineStamp) > 9u;
        return sameBlock || bothOld;
    }

    // EP73: 114e90(-1,1,0,1) calls 114f30, which clears BOTH +98
    // (retry) and +94 (suspend), unlike the ordinary 1139e0 retry reset.
    // 0x6f114f15 `AND dword [ESI+0x88],0xcfffffff` also clears bit28 AND bit29
    // (executed: 0x30000000 -> 0x0), so both managed equivalents must be cleared:
    // bit28 = CoarseResultPartial, bit29 = FineResultPartial.
    internal void ResetForMovementRequestTerminal()
    {
        CoarseWaypoints = null;
        CoarseCursor = -1;
        CoarseReachedGoal = false;
        CoarseResultPartial = false;
        FineResultPartial = false;
    FineWaypoints= null;
    FineCursor= -1;
    NeedsRepath= true;
    RetryCount= 0;
        SuspendCount = 0;
        UnitBlockedReroute = false;
        // 0x6f114eb0 `AND dword [ESI+0x88],0xffefffff` clears bit20: a request-terminal
        // reset reopens a path that the finalization tail had closed.
        Closed = false;
        // 118ae0@118bd3..118be1 passes (-1,1,0,1) to 114e90, so native
        // contact reset does not call 114f50 or detach its queued seat here.
        // Keep legacy terminal cancellation for paths outside that dispatch.
        if (!NativeNormalContactDispatch)
        {
            Self?.World?.PathingWork.Release(PathingWorkOwner);
            CoarseSlotHeld = false;
        }
    }

    // 119df0 -> 114e90(-1,1,0,1) clears a member's route slots during
    // 115ef0(1,1). Unlike the terminal reset, arg10=0 leaves its scheduler
    // seat untouched; the request publishes a replacement frontier next.
    internal void ResetForClusterRearm()
    {
        CoarseWaypoints = null;
        CoarseCursor = -1;
        CoarseSpecialEdges = null;
        CoarseReachedGoal = false;
        CoarseResultPartial = false;
        FineResultPartial = false;
    FineWaypoints= null;
    FineCursor= -1;
    NeedsRepath= true;
    RetryCount= 0;
        SuspendCount = 0;
        UnitBlockedReroute = false;
        Closed = false;
    }

    // E1 (0x6f11c320 的每帧每成员 pass): 逐帧逐成员重置两个路线槽的触发器。
    // 门 = `(114590 返回 != 0 && 第三输出 != 0) || 目标对象变化` (0x6f11c3f2-0x6f11c3fe),
    // 而 114590 的第三输出 = "同块 || 两条戳都 >=10 旧" (切片 E) => `!sameBlock && bothOld`;
    // 边界严格: 恰好 9 旧不算, 同块一律不算。
    // F1: 同块比较的操作数是 CLrPath 自持的 +0x1c/+0x20 = `MemberResetAnchor` (切片 B-D),
    // **不是** `GoalPoint`; 载荷每帧把传入点写回该字段, 于是"重置 ⇒ 下一帧同块 ⇒ 不触发"。
    internal bool NativeMemberRouteSlotResetDue(Vec2 point, int frame)
    {
        bool sameBlock = (MapRef.CellX(MemberResetAnchor.X) >> 1) == (MapRef.CellX(point.X) >> 1)
            && (MapRef.CellY(MemberResetAnchor.Y) >> 1) == (MapRef.CellY(point.Y) >> 1);
        uint now = unchecked((uint)frame);
        bool bothOld = unchecked(now - CoarseStamp) > 9u
            && unchecked(now - FineStamp) > 9u;
        bool memberResetDue = (!sameBlock && bothOld) || MemberTargetChanged;
        return memberResetDue;
    }

    // 载荷 = 0x6f1152d0 → 0x6f114e90(-1,1,0,1) (切片 D1): 两容器清零、两游标写 0xffffffff、
    // 重试/挂起清零、bit20/28/29 清零, 随后把传入点写进 +0x1c/+0x20 (0x6f1152ec-0x6f11530a,
    // 切片 A 逐位执行)。故意不写: `NeedsRepath` (原生不 arm 重搜)、
    // `CoarseStamp`/`FineStamp` (原生不写 +0x7c/+0x80, 清零会让 bothOld 恒真)。
    // 粗表给空表而不是 null —— 否则会命中端口自有的
    // `UpdateCore` 的 `CoarseWaypoints == null → GivenUp`。
    internal void ResetRouteSlotsForMemberTick(Vec2 point)
    {
        // F1: 自我解除武装的第一步, 必须是首行 —— 记录本次传入点供下一帧同块比较。
        MemberResetAnchor = point;
    GoalPoint= point;
        AdaptiveGoal = point;
        MemberTargetChanged = false;
        CoarseWaypoints = Array.Empty<Vec2>();
        CoarseCursor = 0;
        CoarseReachedGoal = false;
        CoarseResultPartial = false;
        FineResultPartial = false;
    FineWaypoints= null;
    FineCursor= -1;
    RetryCount= 0;
        SuspendCount = 0;
        UnitBlockedReroute = false;
        Closed = false;
        // 1152d0 传给 114e90 的第三实参为 0；重置本身不调用 114f50。
        // 保留 Sys 席位，由随后的正常细化/粗搜分发决定何时交还。
    }

    // FUN_6f11da90's tail (0x6f11db45-0x6f11db72), reached from FUN_6f119c30. This is
    // the native "close the path" action, and it differs from
    // ResetForMovementRequestTerminal in exactly one way: it leaves no re-search armed.
    // 0x6f1152d0 -> 0x6f114e90(CLrPath,-1,1,0,1): both route slots cleared
    // (+0x50/+0x70 -> 0), both cursors written 0xffffffff unconditionally
    // (+0x74/+0x78), +0x94/+0x98 cleared, +0x88 bit20 and bit28/bit29 cleared;
    // then 0x6f114f50 unlinks the path from the priority table, and 0x6f11db72
    // `OR dword [ESI+0x88],0x100000` latches bit20. 0x6f112230 tests that bit on
    // entry and returns 0x100000, so the path stays closed instead of rebuilding.
    internal void CloseForMovementRequestTerminal()
    {
        CoarseWaypoints = null;
        CoarseCursor = -1;
        CoarseReachedGoal = false;
        CoarseResultPartial = false;
        FineResultPartial = false;
    FineWaypoints= null;
    FineCursor= -1;
        CoarseSpecialEdges = null;
    NeedsRepath= false;
    RetryCount= 0;
        SuspendCount = 0;
        UnitBlockedReroute = false;
        Closed = true;
        Self?.World?.PathingWork.Release(PathingWorkOwner);
        CoarseSlotHeld = false;
    }

    int _pathingQueryVersion;
    public CursorState Update(Vec2 curPos, int frame, out Vec2 nextWaypoint)
    {
        if(Self!=null&&_pathingQueryVersion!=Self.PathingQueryVersion)
        {
            _pathingQueryVersion=Self.PathingQueryVersion;
    FineWaypoints=null;
    FineCursor=-1;
    NeedsRepath=true;
            CoarseReachedGoal=false;
        SuspendCount=0;
        }
        
        try
        {
        // FUN_6f112230: 细层返回 0 才进粗层；1137c0 返回 0 时收集局部碰撞。
        // 受状态门控，但可以连续更新重复执行，并非每个粗路径段只执行一次。
        var state = UpdateCore(curPos, frame, out nextWaypoint);
        
        return state;
        }
        finally {  }
    }

    CursorState UpdateCore(Vec2 curPos, int frame, out Vec2 nextWaypoint)
    {
        LastNativeEarlyReturnWithoutWaypointWrite = false;
        nextWaypoint = curPos;
    FrameCounter= frame;
        if (Closed)
        {
            // 0x6f112230 tests +0x88 bit20 on entry and returns 0x100000 straight away,
            // so a path closed by the finalization tail never re-searches. This is the
            // whole difference against the previous "order ends, NeedsRepath armed".
            nextWaypoint = curPos;
            LastNativeEarlyReturnWithoutWaypointWrite = true;
            return CursorState.GivenUp;
        }
        if (SuspendCount > 0)
        {
            // 112230 returns Suspended even when this decrement reaches zero;
            // setup resumes on the next invocation (contact_order_resume.json).
    SuspendCount--;
            nextWaypoint = DeferredWaypoint(curPos);
            LastNativeEarlyReturnWithoutWaypointWrite = true;
            return CursorState.Suspended;
        }
        // Native 112230 consumes +0x94 before considering path progression.
        // Keep the managed range adapter after that gate. ArrivalGoal follows
        // a moving contact target when GoalPoint has not yet been refreshed.
        // PathTex records stay in 1122b0/1123b0 search; order-level contact
        // completion remains in CAbilityMove.
        // COrderTarget's range decision uses materialized positions. Predicting
        // only the pursuer here stops it one interval before it can attack;
        // a moving target then keeps it alternating between chase and zero speed.
        Vec2 arrivalPosition = ContactTarget != null && Self != null
            ? Self.Pos : curPos;
        if (Vec2.Dist(arrivalPosition, ArrivalGoal) <= Math.Max(CompletionRadius, GoalTolerance))
            return CursorState.Arrived;

        if (NeedsRepath)
        {
    NeedsRepath= false;
            // 动态阻挡也必须走正式重寻链。预算耗尽的 partial 仍可执行，
            // 但 RequestReroute 会保留 FUN_6f1139e0 的有限重试计数；只有
            // 真实移动提交才能清零，不能把“找到另一段几何路线”当成进展。
            return RequestReroute(curPos, out nextWaypoint);
        }
        if (CoarseWaypoints == null) return CursorState.GivenUp;
        // The point before the destination is represented by a typed sentinel
        // edge.  Consume it before AdvanceFine attempts to interpret the remote
        // endpoint as an ordinary world-space segment.
        WaygateConsumeResult waygate=TryConsumeWaygate(curPos);
        if(waygate==WaygateConsumeResult.Consumed)return CursorState.Waygate;
        if(waygate==WaygateConsumeResult.Blocked)
        {
            // 112660 and 1137c0 both latch +94 to at least 0x14 after
            // 112460 reports a failed connector landing.
        SuspendCount = Math.Max(SuspendCount, SuspendFrames);
            nextWaypoint=DeferredWaypoint(curPos);
            return CursorState.Refining;
        }

        // Game.dll 1122b0 refines selector-1 (+0x24) after the coarse slot
        // is spent; the legacy adapter refines +0x1c. Switch to the native
        // dispatch when those targets differ and the fine slot is exhausted.
        // The broader near-slot switch regresses cliff continuation (EP534).
        if (PartialNativeHandoffEnabled
            && !CoarseReachedGoal && CoarseWaypoints.Count > 1
            && Vec2.Dist(AdaptiveGoal, GoalPoint) > 0.001f
            && CoarseCursor >= CoarseWaypoints.Count
            && FineWaypoints != null && FineCursor >= FineWaypoints.Count)
        {
            
            NativeNormalContactDispatch = true;
        }
        CursorState r = AdvanceFine(curPos, out nextWaypoint);
        if (r == CursorState.Stepping)
        {
            if (!NativeNormalContactDispatch) return r;
            return AdvanceNormalContact(curPos, out nextWaypoint);
        }
        if (r == CursorState.Refining) return r;   // 细搜等待或失败，本帧不进粗层
        // The fine layer returns zero only when its current step is complete;
        // a failed 113380 search returns 2 and stops before coarse dispatch.
        // Native 1123b0 fetches/rebuilds the coarse slot (114430) before
        // probing the local frontier (112890). Falling through the legacy
        // AdvanceCoarse/LocalCollisionThenReroute path reversed that order:
        // a stale contact could repeatedly return 4 without ever rebuilding.
        return NativeNormalContactDispatch
            ? AdvanceNormalContact(curPos, out nextWaypoint)
            : AdvanceCoarse(curPos, out nextWaypoint);
    }

    internal enum NativeCoarseAction { Rebuild, Contact, Reselect, FineHandoff, Terminal }

    // Buffers here run start->goal, opposite to the native arrays. The last
    // valid managed index corresponds to native index 0; Count is invalid.


    CursorState AdvanceNormalContact(Vec2 curPos, out Vec2 next)
    {
        next = curPos;
        // Native 114430 is entered again after 1139e0 returns terminal 4
        // for a one-slot route at the current position. EP568's five-frame
        // Game.dll run repeats the coarse search on every such frame while
        // bit20 stays clear; the managed cursor previously kept returning 4
        // from the stale slot even after its blocker moved away.
        bool retryTerminalSlot = RetryCount == 1
            && CoarseWaypoints.Count == 1 && !CoarseReachedGoal
            && SamePathingCell(curPos, CoarseWaypoints[0]);
        if (CoarseCursor < 0 || CoarseCursor >= CoarseWaypoints.Count
            || retryTerminalSlot)
        {
            if (!TryAcquireCoarseBudget(out int budget)) return CursorState.Refining;
            // Ledger site 0: AdvanceNormalContact (empty/terminal slot rebuild).
            PathResult coarse=RunCoarseSearch(curPos,budget);
            if (coarse.Points == null || coarse.Points.Count == 0) return CursorState.Refining;
            CoarseWaypoints = coarse.Points;
            CoarseSpecialEdges = coarse.SpecialEdges;
            CoarseReachedGoal = coarse.ReachedGoal;
            CoarseResultPartial = !coarse.ReachedGoal;
            CoarseCursor = this.NativeInitialCoarseIndex(CoarseWaypoints.Count);
            // 114fc0 skips the exact start slot once. Let 1137c0's distance gate
            // below select 1125b0/114340; it has no same-cell skip and no
            // Foot/Hover distinction. Preselecting here bypassed that gate.
        }
        next = CoarseWaypoints[CoarseCursor];
        bool nearWaypoint = Vec2.Dist(curPos, next) <= NativeArrivalThreshold;
        // An interaction approach point is useful only once the unit enters
        // the live completion circle; do not consume it at point tolerance.
        if (SearchGoalRadius > 0f && Vec2.Dist(curPos, GoalPoint) > CompletionRadius
            && Vec2.Dist(next, GoalPoint) <= CompletionRadius) nearWaypoint = false;
        var action = this.ClassifyNativeCoarseProgress(nearWaypoint,
            CoarseCursor, CoarseWaypoints.Count, FineCursor, FineWaypoints?.Count ?? 0);
        if (action == NativeCoarseAction.Terminal)
        {
            // 1137c0's internal 4 is consumed by 1123b0 -> 1139e0.
            // It is not the dispatcher's final 4 until finite retries expire.
            return ConsumeFiniteRetry(curPos, out next);
        }
        if (action == NativeCoarseAction.FineHandoff)
        {
            // 1137c0 -> 112460: advance fine, invalidate only coarse cursor,
            // retain both buffers, and emit native 2 (no translation).
    FineCursor= ArcLengthScanFine(curPos);
            CoarseCursor = CoarseWaypoints.Count;
            return CursorState.Refining;
        }
        // 1137c0 resets through 114f30 when far, or near a native coarse
        // index > 0. Native arrays are goal->start: index 0 is the final
        // point, corresponding to managed Count-1, not managed index 0.
        if (this.ShouldResetNativeRetry(nearWaypoint,CoarseCursor,CoarseWaypoints.Count))
        {
        UnitBlockedReroute = false;
    RetryCount= 0;
        }
    SuspendCount = 0;
        if (action == NativeCoarseAction.Reselect)
        {
            // 114340 starts one native index nearer the goal, then tests
            // subsequent candidates. Do not remain on the consumed point.
            CoarseCursor++;
            PullCoarseRope(curPos);
            next = CoarseWaypoints[CoarseCursor];
        }
        if (!MapRef.LocalCollisionEnabled || Self == null)
        {
            return CursorState.Stepping;
        }
        
        CursorState result = CheckLocalCollision(curPos, ref next);
        // 1123b0@1123fa..11240b returns native 0 directly when 112890 is
        // clean, retaining 114430/1137c0's coarse waypoint. Only the retry
        // branch at 11242b restores the entry operand, then returns nonzero.
        // Replacing a clean coarse waypoint with the attack target bypassed
        // the planned detour and drove rear units through the front rank.
        // Evidence: Tool/Scripts/NativeCoarseOperandProbe.py.
        
        return result;
    }



    // 114fc0(level=0): native Count-1, then decrement if nonzero.
    // Reversing goal->start storage gives managed index 1 (or 0 for one slot).


    // EP79: 112890 collects near the next step; 114ab0 coordinates waiting.
    // The searcher's own footprint is excluded, not the entire request/group.
    CursorState CheckLocalCollision(Vec2 curPos, ref Vec2 nextWaypoint)
    {
        LocalCollisionCheckSerial++;
        LocalCollisionBlocker = null;
        List<UnitLegacy> collisions = MapRef.RentLocalCollisionList();
        try
        {
        MapRef.CollectLocalCollision(Self, curPos, nextWaypoint, collisions);
        LastLocalCheckClean = collisions.Count == 0;
        
            
        if (collisions.Count == 0)
        {
            
            return CursorState.Stepping;
        }
        MapRef.LocalCollisionBlockedCount++;
        
        var batch = Self.World?.MovementBatch;
        // FUN_6f114ab0 compares vx*vx + vy*vy directly. Sqrt can round
        // distinct squared speeds to the same float and reverse who yields.
        float ownSpeedSquared = this.LocalCollisionSpeedSquared(batch is CPrCluster velocitySource ? velocitySource.InstalledMovementVelocity(Self) : default);
        // 114ab0 preserves list order: prior holdOther writes survive a later
        // holdSelf early return. Do not sort contacts or defer these writes.
        foreach (UnitLegacy other in collisions)
        {
            if (other == null || batch == null) {  continue; }
            MovementExecution otherMove = batch is CPrCluster moverSource ? moverSource.InstalledMover(other) : null;
            CLrPath otherPath = otherMove?.DebugCursor;
            float otherSpeedSquared = this.LocalCollisionSpeedSquared(batch is CPrCluster otherVelocitySource ? otherVelocitySource.InstalledMovementVelocity(other) : default);
            // FUN_6f114ab0@114b6c..b7c skips a zero-speed neighbor's
            // arbitration entry. 1123b0 still sees the nonempty bucket and
            // uses 1139e0 if no live blocker handle or wait was assigned.
            if (otherSpeedSquared <= 0f)
            {
                
                continue;
            }
            // otherMove==null 表示"批次里已登记但订单非活跃"(CPrCluster.InstalledMover);
            // otherPath==null 才是"有活跃订单但无游标"。零速度者已由原版门跳过。
            if (otherMove == null)
            {  continue; }
            if (otherPath == null) {  continue; }
            bool airMover = Self.MovementType == MovementType.Fly;
            if (otherPath.LocalCollisionBlocker is { Alive: true, Removed: false })
            {  continue; }
            // +8a's low nibble is the route category, NOT footprint tier.
            int ownTier = (PathingWorkOwner as MovementExecution)?.NativeRouteTier ?? 0;
            bool sameRequestNoFormation = batch is CPrCluster motionSource ? motionSource.ShareMovementRequest(Self, other) : false
                && otherMove.Group?.FormationEnabled != true;
            if (!airMover && (sameRequestNoFormation || otherSpeedSquared >= ownSpeedSquared
                || otherMove.NativeRouteTier != ownTier))
            {
                
                
                this.HoldForLocalCollision(other, 4);
                return CursorState.Suspended;
            }
            
            
            otherPath.HoldForLocalCollision(Self, 20);
        }
        // 收集器非空且自己未被挂起时，即使已让对方等待 20 次更新，1123b0
        // 仍进入 1139e0；让对方等待不代表自己本次获准移动。原版普通重试分支
        // 递减 +98、清粗路径并保留细路径（见 contact_wait_assignment.json）。112890/114ab0/1139e0
        // 的 callee 闭包内没有任何路径搜索, 所以这里不发搜索。
        // FUN_6f1123b0@11240e..112439: a nonempty local bucket without a
        // blocker handle or active wait enters FUN_6f1139e0. Static terrain
        // contributes null bucket entries but cannot assign a blocker handle.
        if (SuspendCount > 0) return CursorState.Suspended;
        CursorState ladder = ConsumeFiniteRetry(curPos, out Vec2 retryWaypoint);
        nextWaypoint = retryWaypoint;
        
        return ladder;
        }
        finally { MapRef.ReturnLocalCollisionList(collisions); }
    }

    internal long LocalCollisionCheckSerial { get; private set; }
    // 112890 本次前沿收集是否完全无碰撞；1123b0 返回 0 并保留粗航点。
    internal bool LastLocalCheckClean { get; private set; }



    // FUN_6f114ab0 -> 0527e0 twice, then 0529d0. These integer float
    // helpers truncate mantissas; IEEE round-to-nearest can change priority.
    // Scope is the nonnegative squared-speed reduction, not general fadd/fmul.


    // EP71: this point is only a heading operand while suspended/refining.
    // 11c320 -> 11cfd0 explicitly zeros translation for these native results.
    // The fine/coarse fallback geometry is not yet proven equivalent to the
    // native operand retained by 112230; it must not authorize continued motion.
    Vec2 DeferredWaypoint(Vec2 curPos)
    {
        if (FineWaypoints != null && FineCursor >= 0
            && FineCursor < FineWaypoints.Count)
            return FineWaypoints[FineCursor];
        return TryAheadCoarse(curPos, out Vec2 coarseAhead) ? coarseAhead : curPos;
    }

    // 细层推进不会前移粗游标 (原生 +0x78 由 FUN_6f114230 的前视选点维护),
    // 所以延后出口直接取 CoarseWaypoints[CoarseCursor] 常取到身后的点, 会
    // 让单位掉头。这里只读地跳过"同格或已在到达容差内"的粗航点, 取第一个
    // 仍在身前的; 找不到就交回上层 (返回 false)。
    bool TryAheadCoarse(Vec2 curPos, out Vec2 target)
    {
        target = curPos;
        if (CoarseWaypoints == null || CoarseCursor < 0
            || CoarseCursor >= CoarseWaypoints.Count) return false;
        for (int i = CoarseCursor; i < CoarseWaypoints.Count; i++)
        {
            Vec2 w = CoarseWaypoints[i];
            if (Vec2.Dist(curPos, w) <= ArrivalThreshold
                || SamePathingCell(curPos, w)) continue;
            target = w;
            return true;
        }
        return false;
    }

    // 细路径推进: 自动跳过已抵达的航点 + 视线拉绳 + 段细化
    CursorState AdvanceFine(Vec2 curPos, out Vec2 nextWaypoint)
    {
        nextWaypoint = curPos;
        var previousFine = FineWaypoints;
        int previousFineCursor = FineCursor;
        // A one-slot native table has +0x78 == 0; 112660 returns zero and
        // 112230 dispatches the coarse branch even if the managed point is
        // still stored at index zero.
        if (NativeNormalContactDispatch && FineWaypoints is { Count: 1 }
            && FineCursor == 0)
            return CursorState.Arrived;
        // 112660 returns zero for a one-slot partial even after the member
        // moves away from its origin. Rechecking distance here pulled it back
        // from the coarse heading on alternating frames (EP525 corridor).
        if (!NativeNormalContactDispatch && FineResultPartial
            && FineWaypoints is { Count: 1 }
            && CoarseCursor < CoarseWaypoints.Count)
            return AdvanceNormalContact(curPos, out nextWaypoint);
        // 自动推进已抵达的细航点 (只看到达容差)。原生的推进只有 112460 的
        // 收绳重锚, 路径里没有"同格即跳过"的判定 —— 同格的航点照样要交给
        // 执行层走过去, 否则 partial 终点与单位同格时游标会直接跳空,
        // 落回 RefineSegment 反复重细化而锁死在 Refining。
        while (!NativeNormalContactDispatch && FineWaypoints != null && FineCursor < FineWaypoints.Count
               && Vec2.Dist(curPos, FineWaypoints[FineCursor]) <= ArrivalThreshold)
        {
            FineCursor++;
        }
        if (FineWaypoints == null || FineCursor >= FineWaypoints.Count)
        {
            var refine = RefineSegment(curPos, 1);
            if (refine == RefineResult.Throttled || refine == RefineResult.Deferred)
            {
                // EP777 executes 112230 -> 1122b0 -> 113380: either denied
                // gate returns native 2 and skips 1123b0 entirely this frame.
                // Existing coarse storage is not permission to advance it.
                nextWaypoint = DeferredWaypoint(curPos);
                return CursorState.Refining;
            }
            if (refine == RefineResult.Failed)
            {
                nextWaypoint = curPos;
                // FUN_6f1122b0@6f11234d returns 2 when 113380 fails;
                // FUN_6f112230 then skips 1123b0 for this frame.
                return CursorState.Refining;
            }
            // 10f400 的单槽 partial 即使只含精确起点，113380 仍返回 1。
            // 原版 114fc0 将 +78 置为 count-1=0；112460 保持 0，
            // 112660 因 cursor==0 返回 0，让同帧进入粗层。默认路径仅在
            // 已有粗航点时借用这一分派；粗层耗尽仍交既有终态链。
            if (FineWaypoints is { Count: 1 }
                && (NativeNormalContactDispatch
                    || (FineResultPartial && CoarseCursor < CoarseWaypoints.Count)))
            {
                if (!NativeNormalContactDispatch)
                    return AdvanceNormalContact(curPos, out nextWaypoint);
                return CursorState.Arrived;
            }
        }

        if (FineWaypoints != null && FineCursor < FineWaypoints.Count)
        {
            // 112660(0): only advance when near the current fine point.
            int farthest = !NativeNormalContactDispatch
                || Vec2.Dist(curPos, FineWaypoints[FineCursor]) <= NativeFineArrivalThreshold
                ? ArcLengthScanFine(curPos) : FineCursor;
    FineCursor= Math.Max(FineCursor, farthest);
            if (FineCursor < FineWaypoints.Count)
            {
                // 112660 invalidates +74 after successful ordinary fine
                // advancement. The existing coarse route targets the old
                // fine point; retain its storage but require a new cursor.
                if (NativeNormalContactDispatch && previousFineCursor >= 0
                    && ReferenceEquals(previousFine, FineWaypoints)
                    && FineCursor != previousFineCursor)
                    CoarseCursor = CoarseWaypoints?.Count ?? 0;
                nextWaypoint = FineWaypoints[FineCursor];
                return CursorState.Stepping;
            }
        }

        // 细路径刚耗尽, 落入 AdvanceCoarse
        nextWaypoint = curPos;
        return CursorState.Arrived;  // 信号: 让 AdvanceCoarse 接手
    }

    bool SamePathingCell(Vec2 first, Vec2 second)
        => MapRef.CellX(first.X) == MapRef.CellX(second.X)
            && MapRef.CellY(first.Y) == MapRef.CellY(second.Y);

    // Coarse A* reconstructs the start node as the first point. A newly issued
    // order may arrive just after the unit moved away from that cell's center;
    // walking back to the center then restarting the same order creates an
    // exact A-B-A loop. Keep a sole point because same-cell destinations store
    // the real goal there, not a synthetic start node.
    void SkipInitialCoarseCell(Vec2 curPos)
    {
        while (CoarseWaypoints != null
            && CoarseCursor < CoarseWaypoints.Count - 1
            && SamePathingCell(curPos, CoarseWaypoints[CoarseCursor]))
            CoarseCursor++;
    }

    // 粗路径推进: 取下一粗航点, 触发重算/重寻
    CursorState AdvanceCoarse(Vec2 curPos, out Vec2 nextWaypoint)
    {
        nextWaypoint = curPos;
        if (CoarseCursor < CoarseWaypoints.Count)
        {
            // 还有粗航点, 细化下一段 (RefineSegment 在 AdvanceFine 已尝试, 这里重试)
            RefineResult refine = RefineSegment(curPos, 2);
            if (refine == RefineResult.Ok
                && FineWaypoints != null && FineCursor < FineWaypoints.Count)
            {
                nextWaypoint = FineWaypoints[FineCursor];
                return CursorState.Stepping;
            }
            if (refine == RefineResult.Deferred)
            {
                nextWaypoint = DeferredWaypoint(curPos);
                return CursorState.Refining;
            }
            return LocalCollisionThenReroute(curPos, out nextWaypoint);
        }
        // 粗路径耗尽: 检查是否到达 goal
        if (Vec2.Dist(curPos, GoalPoint) <= ArrivalThreshold)
            return CursorState.Arrived;
        return LocalCollisionThenReroute(curPos, out nextWaypoint);
    }

    // 原生 1123b0: 1137c0 (粗层推进) 返回 0 之后才 CALL 112890 (本地碰撞);
    // 收集器非空 ⇒ 走 1139e0 有限重试阶梯, 否则做普通重寻/重算。
    CursorState LocalCollisionThenReroute(Vec2 curPos, out Vec2 nextWaypoint)
    {
        // 原生 1123b0 先 CALL 114430 把**当前粗航点** ([path+0x40][[path+0x74]],
        // 越界则拉绳 1135e0) 写进调用者的出参, 再用同一个 (curPos, *出参) 调 112890;
        // 1137c0 的到达判据 6f053660 也是这两点。⇒ 本地碰撞的前视点是粗航点,
        // 不是自身位置 —— 传 curPos 会让前视方向退化成 0 向量, 只扫到自身格。
        nextWaypoint = CoarseWaypoints != null && CoarseCursor >= 0
            && CoarseCursor < CoarseWaypoints.Count
            ? CoarseWaypoints[CoarseCursor]
            : GoalPoint;
        if (MapRef.LocalCollisionEnabled && Self != null)
        {
            CursorState blocked = CheckLocalCollision(curPos, ref nextWaypoint);
            if (blocked != CursorState.Stepping) return blocked;
        }
        return RequestReroute(curPos, out nextWaypoint);
    }

    enum WaygateConsumeResult { None,Consumed,Blocked }

    WaygateConsumeResult TryConsumeWaygate(Vec2 curPos)
    {
        // 112780 reads the sentinel from the fine (+60/+78) table. The
        // managed buffer omits the sentinel slot and retains its typed edge.
        bool fine=false;
        PathSpecialEdge? match=null;
        if(ReferenceEquals(FineWaypoints,FineSpecialEdgePoints)&&FineSpecialEdges!=null)
            for(int i=0;i<FineSpecialEdges.Count;i++)
            {
                PathSpecialEdge edge=FineSpecialEdges[i];
                if(edge.DestinationPointIndex-1==FineCursor
                    &&Vec2.Dist(curPos,FineWaypoints[FineCursor])<=NativeFineArrivalThreshold)
                {match=edge;fine=true;break;}
            }
        if(match==null&&CoarseSpecialEdges!=null&&CoarseCursor>=0)
            for(int i=0;i<CoarseSpecialEdges.Count;i++)
            {
                PathSpecialEdge edge=CoarseSpecialEdges[i];
                if(edge.DestinationPointIndex==CoarseCursor){match=edge;break;}
            }
        if(match is not PathSpecialEdge connector)return WaygateConsumeResult.None;
        if(!fine&&MapRef.ConnectorIdAt(MapRef.CellX(curPos.X),MapRef.CellY(curPos.Y))
            !=connector.ConnectorId)return WaygateConsumeResult.None;
        if(!MapRef.TryGetActiveConnector(connector.ConnectorId,out UnitLegacy gate)
            ||!ReferenceEquals(gate,connector.Gate))
        {
            // 112460 skips the pair when 111950 reports inactive. Only a
            // failed landing preserves the sentinel for retry.
            if(fine)AdvanceFineConnectorPair(connector,curPos);
            return WaygateConsumeResult.None;
        }
        // Native 112460 reads the point adjacent to the sentinel, not the
        // connector's potentially changed destination record.
        Vec2 destination=fine?FineWaypoints[connector.DestinationPointIndex]:gate.WaygateDestination;
        // FUN_6f112460 reaches 115650 only for a typed connector sentinel.
        // 115650 -> 11b350 passes six attempts to 0f6940: the exact point
        // consumes one, leaving five perimeter rings. Failure preserves the
        // cursor for retry; this is not a gate on ordinary velocity integration.
        // The native 11b550 local-route callback remains a separate parity gap.
        if(!MapRef.TryFindNearestLegalPointInclusive(Self,destination,5,
                out Vec2 resolved))
            return WaygateConsumeResult.Blocked;
        Self.Pos=resolved;
        Self.Transform.MarkWriter("waygate");
        Self.TeleportVersion++;
        if(fine)
        {
            // 112460 consumes the sentinel and its destination pair, then
            // reanchors the remaining fine buffer. 112660 invalidates +74.
            AdvanceFineConnectorPair(connector,resolved);
        }
        else
        {
            CoarseCursor++;
    FineWaypoints=null;
    FineCursor=-1;
        }
        RouteOrigin=Self.Pos;
        return WaygateConsumeResult.Consumed;
    }

    void AdvanceFineConnectorPair(PathSpecialEdge connector,Vec2 position)
    {
    FineCursor=connector.DestinationPointIndex;
    FineCursor=ArcLengthScanFine(position);
        CoarseCursor=CoarseWaypoints?.Count??0;
    }

    // 段细化 (对标 FUN_6f113380): 从 curPos 到下一粗航点 (或 goal) 跑 CLrPathingAcc
    RefineResult RefineSegment(Vec2 curPos, int site = 0)
    {
        RefineResult result = RefineSegmentCore(curPos, site);
        
        return result;
    }

    RefineResult RefineSegmentCore(Vec2 curPos, int site = 0)
    {
        PullCoarseRope(curPos);
        bool hasCoarse = CoarseCursor < CoarseWaypoints.Count;
        // 1122b0 -> 1144c0(selector=1) -> 113380 uses adapted +24,
        // independently of the coarse cursor. The legacy adapter refines segments.
        Vec2 segGoal = NativeNormalContactDispatch ? AdaptiveGoal
            : hasCoarse ? CoarseWaypoints[CoarseCursor] : GoalPoint;

        // 原生的细化门只有下面这一道槽门 (FUN_6f115060 槽1), 没有"同一粗段重算"的
        // 额外节流 —— 那是自创件 (EP87 D4b), 2026-09-16 删除。

        // FUN_6f115060(槽1, now, &out): 每条 CLrPath 的真细化最多 10 帧一次
        // (DAT_6f9612ec[1] = 10)。原生 refineSegment 每次都是一次搜索, 没有
        // LOS 快速路径 —— 槽只被真搜索刷新, 不记上方快路径 (否则快路径会
        // 把紧随其后的真细化误节流 10 帧, 拖垮凹形悬崖与雅典娜波次)。
        if (!War3PathingWorkSystem.TryEnterSearchSlot(ref FineStamp,
                unchecked((uint)FrameCounter)))
        {
            return RefineResult.Throttled;
        }

        // E-A: 0x6f11339c (节流 FUN_6f115060 槽 1) 之后才是 0x6f1133ad —— bit25 置位就把本
        // CLrPath 从 Sys 槽 (+0x54) 摘出并清位 (c3 执行: 队列 1→0、两链接归 0、bit25 清 0),
        // 然后才问 Acc 门 (0x6f113404)。只摘链, 不放行也不计 granted。
        if (NativeNormalContactDispatch) this.ReleaseCoarseSeat();

        if (Self?.World?.PathingWork.TryAcquire(PathingWorkOwner, FineBudget,
                PathingWorkKind.Fine, Self.PlayerId & 0xf) == false)
        {
            // FUN_6f113380@6f11340f clears slot 1 after quota rejection.
    FineStamp= 0;
            
            return RefineResult.Deferred;
        }
        int fineBudget = Self?.World?.PathingWork.CurrentSearchBudget ?? FineBudget;
        bool physicalContactRefine = PhysicalContactRefine;
        var r = Fine.FindMovementPath(curPos, segGoal, MoveType, CollisionSize, Self, PathingTarget,
            fineBudget, HierarchicalIgnore,
            physicalContactRefine || PhysicalContactEdge,
            forceLevelZero: physicalContactRefine,
            forceOccupancy: ContactBlocker,
            // EP377: Game.dll 109830/109910 does not bake ordinary Presence.
            // Keep the former path only to replay pre-EP377 diagnostics.
            ordinaryPresenceUnbaked: CLrPathingAcc.DefaultOrdinaryPresenceUnbaked,
            includeNativeFineSlots: NativeNormalContactDispatch,
            nativeWorldPointsOnly: NativeNormalContactDispatch);
        FinePathHasConnectors = r.SpecialEdges is { Count: > 0 };
        if (NativeNormalContactDispatch)
            r = new PathResult(CLrPathSystem.NativeFineWorldPointsInPlace(r, MapRef), r.ReachedGoal,
                r.ExpandedNodes, r.BudgetExhausted, r.SpecialEdges, r.NativeFineSlots);
        if (ContactBlocker != null && Self?.World != null)
            {}
    PhysicalContactRefine= false;
    ContactBlocker= null;
        Self?.World?.PathingWork.CompleteSearch(r.ExpandedNodes);
        // FUN_6f113380@6f113506..50b: cheap searches do not retain the
        // ten-tick refine throttle, regardless of success or failure.
        if (r.ExpandedNodes < 0x20) FineStamp = 0;
        
        if (r.Points == null || r.Points.Count == 0)
        {
            return RefineResult.Failed;
        }
        // 部分细路径可在同一粗段内增量推进, 但未连通当前粗航点 ——
        // 绝不能递增 CoarseCursor。走到部分终点后从新位置继续细化同一段:
        // 保留固定预算的前进能力, 且不会在逻辑上吞段向目标反方向漂移。
        if (!r.ReachedGoal)
        {
            // Native 113380 accepts a one-slot partial at the start. Only
            // preserve the legacy no-progress failure when coarse has no
            // point to hand off to, or the partial had multiple slots.
            if (!NativeNormalContactDispatch
                && (CoarseCursor >= CoarseWaypoints.Count || r.Points.Count > 1)
                && Vec2.Dist(curPos, r.Points[^1]) <= ArrivalThreshold)
            {
                return RefineResult.Failed;
            }
    FineWaypoints= r.Points;
            FineSpecialEdgePoints = FineWaypoints;
            FineSpecialEdges = r.SpecialEdges;
    FineCursor= 0;
            RecordFineEndpoint(segGoal, r.Points[^1]);
            ReanchorInstalledFine(curPos);
            return RefineResult.Ok;
        }
        // 已在细化最终目标段却细出一条终点就在脚下的路径 = 目标不可达且已到最近点。
        // 不判失败就永远等不到重寻升级, 单位会贴着障碍原地打转且订单永不结束。
        // 只在 !hasCoarse 时判: 粗路径首点通常是起点自身, 否则第一段会被误判为无进展。
        if (!NativeNormalContactDispatch && !hasCoarse
            && Vec2.Dist(curPos, r.Points[^1]) <= ArrivalThreshold)
        {
            return RefineResult.Failed;
        }
    FineWaypoints= r.Points;
        FineSpecialEdgePoints = FineWaypoints;
        FineSpecialEdges = r.SpecialEdges;
    FineCursor= 0;
        RecordFineEndpoint(segGoal, r.Points[^1]);
        ReanchorInstalledFine(curPos);
        // 只在细化成功后推进粗游标: 放在前面会让节流命中或细化失败的那一帧
        // 静默吞掉一个从未细化的粗航点, 连续发生会整条粗路径丢失。
        // Native 1137c0 keeps a distant point until the 0.49-cell arrival
        // gate. Retain a static corner, or a forward point on a short partial
        // frontier. Long partial routes are consumed by the legacy adapter;
        // holding all their one-slot points shifts large-wave contact timing.
        bool retainCoarsePoint = hasCoarse && !NativeNormalContactDispatch
            && r.Points.Count == 1
            && Vec2.Dist(curPos, segGoal) > NativeArrivalThreshold
            && ((!CoarseReachedGoal && CoarseWaypoints.Count <= 10
                    && (segGoal.X - curPos.X) * (GoalPoint.X - curPos.X)
                        + (segGoal.Y - curPos.Y) * (GoalPoint.Y - curPos.Y) >= 0f)
                || (CoarseCursor + 1 < CoarseWaypoints.Count
                    && MapRef.IsNativeStaticRopeBlockedAlong(curPos,
                        CoarseWaypoints[CoarseCursor + 1], MoveType, CollisionSize)));
        if (hasCoarse && !NativeNormalContactDispatch && !retainCoarsePoint)
            CoarseCursor++;
        return RefineResult.Ok;
    }

    void PullCoarseRope(Vec2 curPos)
    {
        // FUN_6f114340 从当前游标起朝目标逐索引回扫, 遇第一个不可通即停 (EP88 §2.3):
        // 起点是游标本身, 不是整条粗路径的末端 —— 从末端取"最远可见点"会跳过
        // 中间未验证的索引, 把游标推到一个从未测过的地方。
        if (CoarseWaypoints == null || CoarseCursor >= CoarseWaypoints.Count) return;
        for (int candidate = CoarseCursor + 1;
             candidate < CoarseWaypoints.Count; candidate++)
        {
            Vec2 point = CoarseWaypoints[candidate];
            if (MapRef.IsNativeRopeBlockedAlong(curPos, point,
                    MoveType, CollisionSize, Self, Ignore))
                break;
            CoarseCursor = candidate;
        }
    }

    // FUN_6f114230 从 fineCursor-1 反向遍历原生的 goal->start 缓冲，逐段累加
    // 相邻点距离，在首次达到 DAT_6fbc66fc=10 cell 时返回该索引；若不足则返回
    // 最终点。我们的缓冲方向相反(start->goal)，所以从当前游标正向做同构扫描。
    // FUN_6f112460 把返回值直接写回 +0x78，随后 FUN_6f11c320 用该点减当前位置
    // 生成移动朝向。原生缓冲节点描述的是可直接消费的通道；OpenWC3 的
    // CLrPathingAcc 则重建为稠密格点。曲折通道若直接连接第 10 格，会把折线
    // 变成切穿悬崖的弦。原版 112460/114230 只按路径累计长度选点，
    // 不在游标重锚时做额外的静态/动态直线判定。此前的回退会将游标留在
    // 搜索起点，粗搜却追最终目标；下一次推进后又回追身后的中间点。
    // 1122b0 successful installation calls 112460(0) before the distance gate.
    // Preserve the coarse buffer/cursor during this initial reanchor.
    // Preserve the native slot coordinates while adapting goal->start storage
    // to this cursor's forward indices. Typed connector sentinels require their
    // separate consumer; do not reinterpret them as ordinary world points.


    // Only fresh, exclusively owned search results may use this conversion.
    // It matches NativeFineWorldPoints while retaining the first point buffer;
    // published routes/caller snapshots continue to use the copying helper.


    void ReanchorInstalledFine(Vec2 curPos)
    {
        if (NativeNormalContactDispatch && FineWaypoints is { Count: > 0 })
    FineCursor= ArcLengthScanFine(curPos);
    }

    int ArcLengthScanFine(Vec2 curPos)
    {
        if (FineWaypoints == null || FineCursor >= FineWaypoints.Count) return FineCursor;
        int selected=CLrPathSystem.SelectArcLengthWaypoint(FineWaypoints, FineCursor);
        // 114230 stops at the sentinel. Never turn a discontinuity into an
        // ordinary long segment while selecting an arc-length lookahead.
        if(ReferenceEquals(FineWaypoints,FineSpecialEdgePoints)&&FineSpecialEdges!=null)
            foreach(PathSpecialEdge edge in FineSpecialEdges)
            {
                int source=edge.DestinationPointIndex-1;
                if(source>=FineCursor&&source<selected)selected=source;
            }
        return selected;
    }


    // FUN_6f112580: the native fresh-route cursor sits on the route start
    // (= anchor position), so the 10-cell arc accumulates from the consumer
    // position, not from the current cursor waypoint.


    // 三级触发之三: 重寻 (对标 FUN_6f1139e0)
    internal CursorState RequestReroute(Vec2 curPos, out Vec2 nextWaypoint)
    {
        nextWaypoint = curPos;
        // FUN_6f112230 runs 0x6f1122b0 (the fine entry) before 0x6f1123b0; a
        // fine-exhausted member performs its Acc search there, which releases
        // the Sys seat (0x6f1133ad). The reroute short-circuit skipped that
        // entry, so one coarse refusal leaked the seat and every later
        // acquire returned Refining forever (S11 freeze).
        if (NativeNormalContactDispatch
            && (FineWaypoints == null || FineCursor >= (FineWaypoints?.Count ?? 0)))
            this.ReleaseCoarseSeat();
        // 114430 rebuilds an exhausted slot through 1135e0, whose first
        // gate is 115060(slot=0). Share it with AdvanceNormalContact below.
        if (!TryAcquireCoarseBudget(out int searchBudget))
        {
            nextWaypoint = DeferredWaypoint(curPos);
            return CursorState.Refining;
        }

        // Ledger site 1: RequestReroute (blocked/local-collision re-search).
        PathResult r=RunCoarseSearch(curPos,searchBudget);
        bool unitBlockedCycle = UnitBlockedReroute;
    UnitBlockedReroute = false;
        if (TryInstallReroute(curPos, r, out nextWaypoint,
                requireReachedGoal: false))
        {
            // 1123b0 does not turn a successful 114430 search into return 3.
            // It continues through 1137c0 and 112890; return 3 belongs to
            // 1139e0 -> 112a60 (the PathTex/contact terminal branch).
            if (NativeNormalContactDispatch)
                return AdvanceNormalContact(curPos, out nextWaypoint);
            return RerouteAfterInstall(curPos, unitBlockedCycle, out nextWaypoint);
        }

        // FUN_6f114430 == 0 -> 0x6f1123b0 returns 2 (wait); the next tick
        // re-fetches. FUN_6f1139e0 is not invoked on this path natively.
        if (NativeNormalContactDispatch)
            return CursorState.Refining;
        return ConsumeFiniteRetry(curPos, out nextWaypoint);
    }

    bool TryAcquireCoarseBudget(out int searchBudget)
    {
        searchBudget = CoarseBudget;
        bool frameBudgetActive = Self?.World?.PathingWork.Active == true;
        // 1135e0@113623 enters 115060 before setting bit25 or asking the
        // shared quota. Unsigned time rewind/wrap makes the slot due again.
        // Legacy standalone routes retain their zero-stamp bootstrap; native
        // CLrPath treats zero as an ordinary timestamp (due at tick 10).
        uint now = unchecked((uint)FrameCounter);
        if (NativeNormalContactDispatch || CoarseStamp != 0)
        {
            if (now < CoarseStamp)
    CoarseStamp= unchecked(now - (uint)RecomputeInterval);
            if (unchecked(now - CoarseStamp) < RecomputeInterval)
            {
                
                return false;
            }
        }
    CoarseStamp= now;
        // E-A: 0x6f11362c `OR [EBX+0x88],0x2000000` —— Sys 入口过完节流、问门之前
        // 置 bit25 (c4 执行); 0x6f113690 拒签时只清 +0x7c, 不动 bit25。
        if (NativeNormalContactDispatch) CoarseSlotHeld = true;
        // 原生粗搜入口就是配额门入口 B (FUN_6f1135e0, EP24 §7) ⇒ 必过门。
        if (Self?.World?.PathingWork.TryAcquire(PathingWorkOwner, searchBudget,
                PathingWorkKind.Coarse, Self.PlayerId & 0xf) == false)
        {
            // FUN_6f114a60 拒绝后 FUN_6f1135e0@0x6f113690 只执行
            // `mov [ebx+0x7c], eax`(eax=0) 再 `xor eax,eax; ret 8` ——
            // 原生不写任何"下帧重试"状态位, 也不改航点缓冲。
            // 上层 FUN_6f112230 的返回 2 只让本帧无位移: 下一帧仍从
            // FUN_6f1122b0(细层推进) 无条件进入, 手上已有的路线照走。
            // 曾在此锁存 NeedsRepath, 会让 UpdateCore 每帧抢占细层推进 ⇒
            // 有可用细路径却永不前移(雅典娜 120 只波次怪冻结的直接原因)。
    CoarseStamp= 0;
            
            return false;
        }
        if (frameBudgetActive)
            searchBudget = Self.World.PathingWork.CurrentSearchBudget;
        return true;
    }

    PathResult RunCoarseSearch(Vec2 curPos, int searchBudget)
    {
        // 1144c0 selector 0: 原生门是 `i != 0 && (uint)i < count`（完整函数验证）。原型缓冲
        // 方向相反——原生 element 0 是目标端（`0x6f0f4520` 把 raw start 写进 data[count-1]、
        // goal 写进 data[0]，且游标向下走），C# points[0] 是起点端，故 i = Count-1-j。
        // 原版只排除 i==0（托管 j==Count-1）；若游标尚在起点，
        // 1144c0 也确实返回该起点，而不是 Route+0x1c。
        Vec2 searchGoal = NativeNormalContactDispatch
            ? this.SelectNativeCoarseTarget(FineWaypoints, FineCursor, GoalPoint) : GoalPoint;
        // Do not retain exceptional long-path capacities after their route is
        // replaced. The installed list itself remains valid until replacement.
        if(CoarseSearchBufferA?.Capacity>MaxRetainedCoarseSearchPoints)CoarseSearchBufferA=null;
        if(CoarseSearchBufferB?.Capacity>MaxRetainedCoarseSearchPoints)CoarseSearchBufferB=null;
        var resultBuffer=CoarseSearchBufferA??=new List<Vec2>();
        if(ReferenceEquals(resultBuffer,CoarseWaypoints))
            resultBuffer=CoarseSearchBufferB??=new List<Vec2>();
        PathResult r = Coarse.FindPath(curPos, searchGoal, MoveType, CollisionSize, Self,
            searchBudget, Ignore, ContactTarget, PathingTarget,
            physicalContactEdge: PhysicalContactEdge,
            forceOccupancy: ContactBlocker,
            goalRadius: Vec2.Dist(searchGoal, GoalPoint) <= .001f ? SearchGoalRadius : 0f,
            resultBuffer:resultBuffer);
        if (SearchGoalRadius > 0f && r.ReachedGoal && r.Points is { Count: > 0 })
            AdaptiveGoal = r.Points[^1];
        if (ContactBlocker != null && ContactBlocker.Count > 0 && Self?.World != null)
            {}
        Self?.World?.PathingWork.CompleteSearch(r.ExpandedNodes);
        RouteGenerationState++;
        // 1135e0 compares the subtable's cumulative charge with 64.
        int coarseCharge = Self?.World?.PathingWork.CompletedSearchQuotaUsed ?? r.ExpandedNodes;
    CoarseStamp= coarseCharge < 0x40 ? 0u : (uint)FrameCounter;
        
        return r;
    }

    // FUN_6f1144c0(selector=0): native fine cursor zero falls back to
    // Route+0x1c. Managed points run start->goal, so their final index also
    // maps to native zero. Every earlier slot, including the start, is returned.


    // 几何上合法的替换路线在"同一局部阻挡仍未消除"时不构成进展。
    // FUN_6f11c320 reports CLrPath terminal state to FUN_6f118ae0, whose
    // member retry branch is finite before FUN_6f119c30 completes it. A
    // closest-partial continuation is not proof that the unit made progress:
    // FUN_6f1139e0's counter is cleared by productive route execution, not
    // merely by rebuilding another valid partial. The movement commit calls
    // NotifyMovementProgress after a full pathing-cell improvement; without
    // that gate an unreachable cliff boundary can cycle among adjacent
    // partial endpoints forever while every rebuild resets the counter.
    CursorState RerouteAfterInstall(Vec2 curPos, bool unitBlockedCycle, out Vec2 nextWaypoint)
    {
        nextWaypoint = curPos;
        bool repeatedPartial = RecordPartialEndpoint();
        if (!unitBlockedCycle && !repeatedPartial && !RequestTerminalFailure)
        {
            return CursorState.Rerouted;
        }
        return ConsumeFiniteRetry(curPos, out nextWaypoint);
    }

    // EP81 correction: 1139e0 -> 114e90(0,0,0,0) clears native slot 0
    // (the coarse/local route). The experimental dispatch preserves slot 1;
    // the default retains the existing buffer adapter until regression passes.
    // decrements +98 and returns native 1. It does not write +94.
    // The 20-frame wait belongs to 112660, not this retry transition.
    CursorState ConsumeFiniteRetry(Vec2 curPos, out Vec2 next)
    {
        next = curPos;
        // 1139e0 probes Route+0xa4 before arming or spending a retry. A
        // PathTex pixel in the footprint ring returns native code 3 even
        // when the current cell is outside the exact contact fringe.
        if (PathingTarget != null)
        {
            int tier = Footprint.FpLevel(CollisionSize);
            (int ring, int span) = tier switch
            {
                0 => (1, 3), 1 => (2, 4), 2 => (2, 5), _ => (3, 6),
            };
            if (MapRef.PathTexRecordInRing(MapRef.CellX(curPos.X),
                    MapRef.CellY(curPos.Y), ring, span, MoveType, PathingTarget,Self))
                return CursorState.Rerouted;
        }
        if (RetryCount == 0)
    RetryCount= ArmRetryBudget(curPos);
        if (RetryCount == 1)
            return CursorState.GivenUp;
        if (NativeNormalContactDispatch)
        {
            CoarseWaypoints = Array.Empty<Vec2>();
            CoarseSpecialEdges = null;
            CoarseCursor = 0;
            // 114e90(0,0,0,0) invalidates the coarse slot but does not
            // write the independent +0x7c search timestamp.
            // 11c320 leaves arg +0x24 at 1 for a nonzero cursor verdict;
            // 11cfd0@11cfe2..d01b then writes zero translation speed.
            // Keep slot 1 but do not turn ladder verdict 1 into movement.
            if (FineWaypoints != null && FineCursor >= 0
                && FineCursor < FineWaypoints.Count)
                next = FineWaypoints[FineCursor];
            RetryCount--;
            return CursorState.Suspended;
        }
    FineWaypoints= null;
    FineCursor= -1;
        RetryCount--;
        return CursorState.Suspended;
    }

    // FUN_6f115120(path, &curPos): FUN_6f053660 求 d² = |*arg - (path+0x24)|²,
    // 再按 SETA 的两条门选档。EBX = 112230 传下来的当前点, EDI = 被 114430
    // 写回的下一航点 —— 前者才是 d² 的端点 (EP125/EP128)。
    int ArmRetryBudget(Vec2 curPos)
    {
        // 115120 reads +24 even after a partial fine result; +1c remains
        // the original destination. Keep the legacy adapter's operand until
        // native dispatch is enabled for normal gameplay.
        Vec2 retryGoal = NativeNormalContactDispatch ? AdaptiveGoal : GoalPoint;
        // Managed positions use map world units (typically 32 per pathing
        // cell); 115120 compares points in native base-cell coordinates.
        float dx = (curPos.X - retryGoal.X) / MapRef.CellSize;
        float dy = (curPos.Y - retryGoal.Y) / MapRef.CellSize;
        if (dx * dx + dy * dy <= ShortWindowDistSq && RequestMemberCount() <= 1)
            return ShortWindowRetries;
        return RerouteRetryBase + (Self?.World?.Rng.Next(2) ?? 0);
    }

    // 原生 [拥有者簇+0x38] = 请求装配期一次定下的成员数 (EP127/EP130), 逐帧不增删、
    // 不过滤死亡。本层取同请求 (MoveReqId) 的装配成员数; 无组 / 单体订单视为 1。

    int RequestMemberCount()
    {
        if (Self == null || Self.MoveReqId < 0) return 1;
        return PathingWorkOwner is MovementExecution execution
            ? execution.Group?.RequestMemberCount(Self.MoveReqId) ?? 1 : 1;
    }

    // 外部碰撞系统抬高退避。FUN_6f1147c0 只做 max(existing, frames)，
    // 这里不能擅自把短退避放大到细化失败专用的 0x14。


    // FUN_6f112660 走一步失败的挂起设置: +0x94 = 0x14(20 tick)。


    static IReadOnlySet<UnitLegacy> MergeIgnoreSets(IReadOnlySet<UnitLegacy> first,
        IReadOnlySet<UnitLegacy> second)
    {
        if (first == null || first.Count == 0) return second;
        if (second == null || second.Count == 0) return first;
        var merged = new HashSet<UnitLegacy>(first);
        merged.UnionWith(second);
        return merged;
    }

    // 被动态单位挡住: 请求重算粗路径绕行。粗 A* 会把其他单位的 Presence 计入障碍,
    // 没有这一步游标会永久指向同一个被挡航点, 单位原地冻结且订单永不结束。


    // NotifyBlocked 的同款 10 tick 节流判定, 供调用方决定是否升级/记日志。
    internal bool RepathThrottled =>
        CoarseStamp != 0 && FrameCounter - CoarseStamp < RecomputeInterval;

    // 执行层 ucol 拒绝证明: 需要细化的是首条连续边 (不是远处分层通道)。
    // 下一次 400 节点成员搜索停在 level-0, 让首边从单位精确位置验证。
    // blocker: 物理 AABB 挡住自己的单位, 下次细化强制纳入 A* 占用 (无视
    // moving 过滤) —— 量化格与连续 AABB 的缝隙会让重寻反复装回"格不占、
    // 物理挡"的直线, 烧光重试预算。被挡的绕行方重寻是立即的; 等待方的
    // 20 帧挂起是 FUN_6f112660 ucol 合法点失败的等待节流 (两条链不同)。
    // 记录物理接触者(粗/细重寻均强制占用) + 强制当前段重细化(level-0 逃逸)
    // + 置粗重寻标志(9 帧节流防抖)。


    // 细层逃逸通道(重算风暴闸的廉价侧): 只记录接触者与 level-0 逃逸标记,
    // 供下一次自然细化/重寻消费 —— 不清 FineStamp (那会打破 Refine 的 9 帧
    // 节流, 高密度下 fine.find 每 tick 重跑反而更慢), 也不触发 700 节点粗重算。






    // A new closest partial is a valid continuation. Reinstalling an endpoint
    // already consumed since the last productive 32-unit advance is a closed
    // A-B-...-A cycle and must retain FUN_6f1139e0's finite retry state.
    bool RecordPartialEndpoint()
    {
        if (CoarseReachedGoal || CoarseWaypoints == null
            || CoarseWaypoints.Count == 0)
        {
            PartialEndpoints?.Clear();
            return false;
        }
        Vec2 endpoint = CoarseWaypoints[^1];
        return !(PartialEndpoints ??= new()).Add((MapRef.CellX(endpoint.X),
            MapRef.CellY(endpoint.Y)));
    }

    // 静止友军已经成为确定的动态障碍，不需要套用“双方仍在移动”的
    // CMoveReq 退避。调用方先从 ignore 集合恢复该单位，再在当前 tick 立即重建。


    internal bool TryInstallReroute(Vec2 curPos, PathResult route, out Vec2 nextWaypoint,
        bool requireReachedGoal)
    {
        nextWaypoint = curPos;
        if (route.Points == null || route.Points.Count == 0) return false;
        if (!route.ReachedGoal && (requireReachedGoal
                || SamePathingCell(curPos, route.Points[^1])))
            return false;

        CoarseWaypoints = route.Points;
        CoarseSpecialEdges=route.SpecialEdges;
        RouteOrigin = curPos;
        CoarseReachedGoal = route.ReachedGoal;
        CoarseResultPartial = !route.ReachedGoal;
        CoarseCursor = NativeNormalContactDispatch ? this.NativeInitialCoarseIndex(CoarseWaypoints.Count) : 0;
        if (!NativeNormalContactDispatch) SkipInitialCoarseCell(curPos);
    FineWaypoints= null;
    FineCursor= -1;
        if (!NativeNormalContactDispatch) FineStamp = 0;
    NeedsRepath= false;
    SuspendCount = 0;
        if (!NativeNormalContactDispatch)
        {
            // legacy adapter: the install-time fine refill is load-bearing
            // here (the flag-OFF fine gate has no slot-gated refill of its
            // own). Restored verbatim; the flag-OFF review baseline keeps
            // 15/15 only with this path intact.
            if (RefineSegment(curPos) != RefineResult.Ok || FineWaypoints == null)
                return false;
            while (FineCursor < FineWaypoints.Count
                && (Vec2.Dist(curPos, FineWaypoints[FineCursor]) <= ArrivalThreshold
                    || SamePathingCell(curPos, FineWaypoints[FineCursor])))
                FineCursor++;
            if (FineCursor >= FineWaypoints.Count)
                return false;
    FineCursor= Math.Max(FineCursor, ArcLengthScanFine(curPos));
            if (FineCursor >= FineWaypoints.Count
                || Vec2.Dist(curPos, FineWaypoints[FineCursor]) <= ArrivalThreshold)
                return false;
            nextWaypoint = FineWaypoints[FineCursor];
            return true;
        }
        // native: FUN_6f114430 installs the coarse route WITHOUT a fine
        // refine; the fine refill belongs to 0x6f1122b0's slot-gated entry.
        // The old site-0 refine here refreshed the slot-1 stamp on every
        // reroute, starving the fine gate's own 10-frame window and
        // rejecting installs on throttled refines (S11 u=1 freeze).
    NeedsRepath= false;
        // FUN_6f1123b0 -> 1137c0 -> the arc advance: the member walks the
        // fresh route's first ahead point on the install frame itself.
        // Returning curPos here degenerated the enqueue into a zero
        // velocity (waypoint == position) and froze the member (S11 u=1).
        if (TryAheadCoarse(curPos, out var ahead))
            nextWaypoint = ahead;
        return true;
    }

    // 移动层报告地形挡住了游标给出的航点 (细化与移动的可走性判定不一致时会发生)。
    // 必须走正规重寻链路累加 retryCount, 用尽后 GivenUp, 否则单位会永久卡在障碍前。

}
