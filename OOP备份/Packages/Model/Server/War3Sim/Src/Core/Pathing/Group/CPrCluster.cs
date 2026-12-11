using System;
using System.Collections.Generic;
using System.Linq;
namespace ET.OpenWC3.Pathing;

// NIpse::CPrClusterGroup (链 1 元素, 虚表 0x6f960358, ctor FUN_6f0fc4d0) ——
// 聚合挂在它下面的簇。四个字段全部由字节直接定 (EP14 §3 P5/P6)。

[EnableClass]
public sealed class CPrClusterGroup
{
    // P6: 0x6fb59478 全 .text 零写者, 静态字节 0x7f7fffff。
    public const float MinSentinel = float.MaxValue;
    // P6: 0x6fbb81d4 在 BSS, 初值桩 0x6f001a37 经 FUN_6f053b90(0) ⇒ 0.0f。
    public const float MaxSentinel = 0.0f;

    public int RefCount;         // +0x1c 引用本组的簇数
    public float PreviousMin;    // +0x20 上一帧的 min 结果
    public float CurrentMin;     // +0x24 本帧 min 累积器
    public float CurrentMax;     // +0x28 本帧 max 累积器

    public CPrClusterGroup()
    {
        PreviousMin = MinSentinel;
        CurrentMin = MinSentinel;
        CurrentMax = MaxSentinel;
    }

    // FUN_6f118970 (链 1 回调): 计数非零 ⇒ 翻帧并复位本帧累积器; 归零 ⇒ 槽 0x10 解链自毁。
    public bool BeginFrame()
    {
        if (RefCount == 0) return false;
        PreviousMin = CurrentMin;
        CurrentMin = MinSentinel;
        CurrentMax = MaxSentinel;
        return true;
    }

    // FUN_6f11a940 (链 2a 回调) 的 max 侧: 源是移动者 +0x90。
    // FUN_6f676e70→03f100→10c640 写入 max(type collisionSize,1)/32。
    public void AccumulateMax(float value)
    {
        if (value > CurrentMax) CurrentMax = value;
    }
}

// NIpse::CClMember —— CPrCluster+0x1c 内嵌容器的元素, 步长 0x2c (EP1 §3 / EP14 §3 P7)。
// 头 8 字节 = 池句柄 {索引@0x00, 序号@0x04}: 原生经 FUN_6f1185f0 -> FUN_6f037350
// 解析成移动者对象; 本层直接持引用, 不做句柄往返。
// 原生偏移: +0x0c/+0x10 f32 操作数对; +0x14 -> 移动者;
// +0x18/+0x1c f32 **目标点** (FUN_6f11a9a0 写 = 载体锚点+槽位; 逐帧求值期只读,
// 见 EP128 §4.3); +0x20 f32 (与 0x6fb5939c=0.01f 比较后置 0x100000); +0x24 dword;
// +0x28 标志字 (掩码 0x300000, 每轮清 0x200000)。后三者本层暂无落位, 不虚设字段。
// 求值与提交分两相位: 求值写 Result, 提交相位才读 —— 与原生次序一致。
public sealed record CClMember
{
    public UnitLegacy UnitLegacy;           // 句柄解析结果
    public MovementExecution Mover;  // +0x14 -> 移动者
    public Vec2 Operand;        // +0x0c/+0x10 操作数对 (本层写入请求目标)
    // 本层装的是本帧求值速度; 原生 +0x18/+0x1c 是**只读目标点**, 不是求值结果
    // —— 字段落位冲突见 U-EP128-2, 本包只订正注释。
    public Vec2 Result;
    public float Dt;            // 本层簿记, 原生记录无此偏移
    public MovementResult PlanResult;
    public float? NativeFacingAfterCommit; // 11c570 +8c write, deferred from 11c320.
    public Vec2? SettlementVelocity; // Average over native .03-second velocity intervals.
    public Vec2? SettlementPosition;
    public bool StopTranslation; // Adapter for 11c320 -> 11cfd0 nonzero cursor result.
    public UnitLegacy BlockingUnit;
    internal uint UnitIntentVersion, MoverIntentVersion;
}

// NIpse::CPrCluster (虚表 0x6f960424, ctor FUN_6f0fc3a0) —— 世界第 2 条链
// (world+0x3b0 / 首节点 +0x3b8) 的元素, 逐帧回调 FUN_6f1188a0。
// 每个簇 = 一个请求(CMoveReq)的成员集合, 挂在可选的组 (+0x7c) 下。
// 本类同时充当该链的头哨兵 (原生的头就是同一个类, 只换析构槽 0x08)。
// 相位边界:
//   FUN_6f1189a0 先算出每个成员的期望速度;
//   FUN_6f118cc0 只在该 pass 结束后才提交已解算的速度。
// 本类复现该次序, 不含转向/分离。

[EnableClass]
public sealed class CPrCluster
{
    static MovementVelocityPlan WithSuppressedResult(MovementVelocityPlan plan) =>
        new(plan.Velocity, MovementResult.Suppressed, plan.BlockingUnit,
            plan.NativeFacingAfterCommit, plan.SettlementVelocity, plan.SettlementPosition);

    // ---- 链节点基类 (EP14 §3 P2) ----
    public CPrCluster Prev { get; private set; }   // +0x04
    public CPrCluster Next { get; private set; }   // +0x08
    public int PoolIndex { get; set; } = -1;       // +0x14 (0xffffffff = 无效)
    public int Serial { get; set; } = -1;          // +0x18 (0xffffffff = 无效)

    // FUN_6f118fd0 / FUN_6f118ff0 (逐字节相同的两个前置插入):
    // [node+4]=head; [node+8]=[head+8]; if([head+8]) [head+8].prev=node; [head+8]=node。
    public void LinkInto(CPrCluster head)
    {
        Prev = head;
        Next = head.Next;
        if (head.Next != null) head.Next.Prev = this;
        head.Next = this;
    }

    public void Unlink()
    {
        if (Prev != null) Prev.Next = Next;
        if (Next != null) Next.Prev = Prev;
        Prev = null;
        Next = null;
    }

    // ---- 组回指 + 引用计数 (EP14 §3 P5) ----
    public CPrClusterGroup Group { get; private set; }   // +0x7c

    // FUN_6f119fe0: 旧组计数减, 新组计数加, 再写回指。调用点恰 2 处。
    public void SetGroup(CPrClusterGroup group)
    {
        if (Group != null) Group.RefCount--;
        if (group != null) group.RefCount++;
        Group = group;
    }

    // ---- 逐帧计数 (EP14 §3 P9) ----
    public int FrameCount { get; private set; }          // +0x5c, 链 2 回调每帧自增

    // ---- 成员容器 (EP14 §3 P7): +0x1c 内嵌容器, 基址 +0x28, 计数 +0x38 ----
    List<CClMember> _memberRecordsStorage;
    List<CClMember> _memberRecords => _memberRecordsStorage ??= new();
    int _memberRecordCursor;
    List<CClMember> _members = new();
    internal List<CClMember> Members => _members;
    // FUN_6f5dd3d0 要求枚举到的 CMoveReq 少于 12 项 (CMoveReq +0x38),
    // 即一个请求的成员数不超过内嵌容器的预分配容量。
    internal const int NativeMemberCapacity = 12;

    // ---- 本层簿记 (原生无对应偏移) ----
    // Leaf request nodes only use members/linkage. Allocate root bookkeeping on demand.
    internal object BucketKey;          // 请求桶键
    internal List<UnitLegacy> FilterScope;    // 独立点请求的 Presence 过滤范围

    HashSet<UnitLegacy> _presenceFilteredStorage;
    HashSet<UnitLegacy> _presenceFiltered => _presenceFilteredStorage ??= new();
    Dictionary<UnitLegacy, InstalledVelocity> _installedStorage;
    Dictionary<UnitLegacy, InstalledVelocity> _installed => _installedStorage ??= new();
    List<UnitLegacy> _installedOrderStorage;
    List<UnitLegacy> _installedOrder => _installedOrderStorage ??= new();
    // 118cc0 traverses the current request, not every installed mover. Group
    // identity is immutable on CAbilityMove; MoveReqId remains a live filter.
    Dictionary<object,List<UnitLegacy>> _installedByOwnerStorage;
    Dictionary<object,List<UnitLegacy>> _installedByOwner => _installedByOwnerStorage??=new();
    Dictionary<UnitLegacy,long> _installedOrdinalsStorage;
    Dictionary<UnitLegacy,long> _installedOrdinals => _installedOrdinalsStorage??=new();
    Stack<List<UnitLegacy>> _installedOwnerListsStorage;
    Stack<List<UnitLegacy>> _installedOwnerLists => _installedOwnerListsStorage??=new();
    long _nextInstalledOrdinal;
    Dictionary<int, float> _sharedSpeedCapsStorage;
    Dictionary<int, float> _sharedSpeedCaps => _sharedSpeedCapsStorage ??= new();
    HashSet<int> _requestsWithoutSharedSpeedStorage;
    HashSet<int> _requestsWithoutSharedSpeed => _requestsWithoutSharedSpeedStorage ??= new();
    HashSet<MovementExecution> _suppressedStorage;
    HashSet<MovementExecution> _suppressed => _suppressedStorage ??= new();
    Dictionary<CPrCluster, CPrCluster> _soloCommitByRequestHostStorage;
    Dictionary<CPrCluster, CPrCluster> _soloCommitByRequestHost => _soloCommitByRequestHostStorage ??= new();
    HashSet<UnitLegacy> _renewedStorage;
    HashSet<UnitLegacy> _renewed => _renewedStorage ??= new();
    HashSet<UnitLegacy> _fallbackSettledStorage;
    HashSet<UnitLegacy> _fallbackSettled => _fallbackSettledStorage ??= new();
    Dictionary<(MovementGroup Group, int RequestId), IReadOnlySet<UnitLegacy>> _preparedSuppressionStorage;
    Dictionary<(MovementGroup Group, int RequestId), IReadOnlySet<UnitLegacy>> _preparedSuppression
        => _preparedSuppressionStorage ??= new();
    Dictionary<(int CellX, int CellY, MovementType Mt), List<List<UnitLegacy>>> _independentRequestsStorage;
    Dictionary<(int CellX, int CellY, MovementType Mt), List<List<UnitLegacy>>> _independentRequests => _independentRequestsStorage ??= new();
    List<List<UnitLegacy>> _independentRequestListsStorage;
    List<List<UnitLegacy>> _independentRequestLists => _independentRequestListsStorage ??= new();
    readonly World _world;
    int _tick;
    // Settlement buckets are adapters, not the persistent 1071d0 request hosts.
    // Reuse them only after unlinking and clearing their member references.
    List<CPrCluster> _settlementBucketPool;
    bool _transientSettlementBucket;
    Stack<List<CClMember>> _commitMemberListsStorage;
    Stack<List<CClMember>> _commitMemberLists => _commitMemberListsStorage ??= new();
    Stack<List<UnitLegacy>> _installedSnapshotsStorage;
    Stack<List<UnitLegacy>> _installedSnapshots => _installedSnapshotsStorage ??= new();
    Stack<List<(CPrCluster Host,List<UnitLegacy> Members)>> _requestChainSnapshots;
    Stack<List<UnitLegacy>> _requestMemberSnapshots;

    public CPrCluster(World world = null) => _world = world;

    internal const int NativeRequestMemberCap = NativeMemberCapacity;

    // 诊断: 累积的"独立点订单被归并成的请求数"与"被授予临时 Presence 豁免的成员数"。
    // 两者都是本层的实现计数, 原生无对应字段。
    public long IndependentRequestGroupCount { get; private set; }
    public long IndependentFilteredMemberCount { get; private set; }

    readonly struct InstalledVelocity
    {
        public readonly MovementExecution Order;
        public readonly Vec2 Target;
        public readonly Vec2 Velocity;
        public readonly float Dt;

        public InstalledVelocity(MovementExecution Order, Vec2 Target, Vec2 Velocity, float Dt)
        {
            this.Order = Order;
            this.Target = Target;
            this.Velocity = Velocity;
            this.Dt = Dt;
        }
    }
    public readonly struct SuppressionCandidate
    {
        public readonly UnitLegacy UnitLegacy;
        public readonly Vec2 Position;
        public readonly float Radius;
        public readonly int FormationRank;

        public SuppressionCandidate(UnitLegacy UnitLegacy, Vec2 Position, float Radius,
            int FormationRank)
        {
            this.UnitLegacy = UnitLegacy;
            this.Position = Position;
            this.Radius = Radius;
            this.FormationRank = FormationRank;
        }
    }

    readonly struct ProjectionEntry
    {
        public readonly SuppressionCandidate Candidate;
        public readonly float First;
        public readonly float Second;

        public ProjectionEntry(SuppressionCandidate Candidate, float First, float Second)
        {
            this.Candidate = Candidate;
            this.First = First;
            this.Second = Second;
        }
    }

    public bool Collecting { get; private set; }
    internal int InstalledVelocityCount => _installed.Count;
    internal bool HasInstalledVelocity(UnitLegacy unit) =>
        unit != null && _installed.ContainsKey(unit);

    internal Vec2 InstalledMovementVelocity(UnitLegacy unit) =>
        unit != null && _installed.TryGetValue(unit, out var installed)
            ? installed.Velocity : default;

    // 118440→1186c0 reads the target object's 10d790/03ebf0 projection
    // before adding generator+e8. The source can reproduce that read only
    // while its selected relation clock and old-velocity writer are enabled.
    internal Vec2 PredictedObjectPoint(UnitLegacy target)
    {
        if (target?.World?.NativeMemberRelationClockEnabled != true)
            return target?.Pos ?? default;
        return NativeMemberVelocityCommit.Settle(target.Pos,
            InstalledMovementVelocity(target),
            target.Transform.NativeMemberReadout(0f));
    }

    internal MovementExecution InstalledMover(UnitLegacy unit) =>
        unit != null && _installed.TryGetValue(unit, out var installed)
            && installed.Order.IsActive ? installed.Order : null;

    // 11c9f0 resolves the candidate's existing request before 5dd3d0
    // compares its command point and +38 capacity. Final member offsets
    // and world-wide same-destination counts are different quantities.
    public bool TryGetNearbyRequest(UnitLegacy unit,out Vec2 point,out int count)
    {
        if(_independentHostOfUnit.TryGetValue(unit,out var solo)
            &&solo.Order?.IsActive==true&&solo.HasCommandTarget)
        {point=solo.CommandTarget;count=solo.Members.Count;return true;}
        var mover=MoveReqPolicy.MoverOf(unit);
        if(mover?.IsActive==true&&mover.Group is {} group&&unit.MoveReqId>=0)
        {
            point=group.CommandTarget;count=0;
            foreach(UnitLegacy member in group.Members)if(member.MoveReqId==unit.MoveReqId)count++;
            return count>0;
        }
        point=default;count=0;return false;
    }

    internal bool ShareMovementRequest(UnitLegacy first, UnitLegacy second)
    {
        // 刀1 转正 (EP149): 独立点订单在 native 是各自单成员簇 —— 陌生人, 不共享
        // 请求; 桶归并子句已删除。共享面 = 显式 MovementGroup 命令。
        return first.MoveReqId >= 0 && first.MoveReqId == second.MoveReqId;
    }

    // 逐请求结算 (reports/csharp_pathing_disposition_plan_20260914.md §4.7)。
    // 原生 FUN_6f1071d0 -> FUN_6f1188a0(全成员方向求值) -> FUN_6f118cc0(逐成员
    // EP-W1 (fresh_audit 22/23): 消费制零速广播旗门 —— FUN_6f118d20 对位。
    // 原生 6f1188a0 的请求侧刷新 (6f119560) 失败 → 整簇走不消费支:
    // 逐成员 6f11c570(host, 0, facing) 装零速、清阻塞者; 订单保持、不烧搜索,
    // 旧速度区间仍先结算一拍 (settle 先于 install 的一拍延迟)。
    // 端口对位 = 本 tick 独立宿主 RefreshSucceeded == false 的成员, 装速段覆盖为 0。
    // 每次读取 (契约内可翻转); EP-Y1 转正: 默认 ON (=1 或未设), OPENWC3_CONSUME_GATED_VELOCITY=0 可关。
    [StaticField]
    public static bool DefaultConsumeGatedVelocity { get; } =
        Environment.GetEnvironmentVariable("OPENWC3_CONSUME_GATED_VELOCITY") != "0";
    public bool ConsumeGatedVelocity { get; set; } = DefaultConsumeGatedVelocity;
    public long ConsumeGateZeroBroadcasts { get; private set; }   // 诊断计数

    // Distinct variants keep grouped requests, solo units and independent cells
    // separate without boxing a tuple for every movement member on every tick.
    readonly struct SettlementKey : System.IEquatable<SettlementKey>
    {
        readonly MovementGroup _group;
        readonly int _requestId;
        readonly UnitLegacy _solo;
        readonly int _cellX;
        readonly int _cellY;
        readonly MovementType _movementType;

        public SettlementKey(MovementGroup Group, int RequestId, UnitLegacy Solo,
            int CellX, int CellY, MovementType MovementType)
        {
            _group = Group;
            _requestId = RequestId;
            _solo = Solo;
            _cellX = CellX;
            _cellY = CellY;
            _movementType = MovementType;
        }

        public bool Equals(SettlementKey other) => ReferenceEquals(_group, other._group)
            && _requestId == other._requestId && ReferenceEquals(_solo, other._solo)
            && _cellX == other._cellX && _cellY == other._cellY
            && _movementType == other._movementType;

        public override bool Equals(object obj) => obj is SettlementKey other && Equals(other);

        public override int GetHashCode() => System.HashCode.Combine(
            _group == null ? 0 : System.Runtime.CompilerServices.RuntimeHelpers.GetHashCode(_group),
            _requestId,
            _solo == null ? 0 : System.Runtime.CompilerServices.RuntimeHelpers.GetHashCode(_solo),
            _cellX, _cellY, (int)_movementType);
    }

    Dictionary<SettlementKey, CPrCluster> _perRequestBucketsStorage;
    Dictionary<SettlementKey, CPrCluster> _perRequestBuckets => _perRequestBucketsStorage ??= new();
    List<CPrCluster> _perRequestOrderStorage;
    List<CPrCluster> _perRequestOrder => _perRequestOrderStorage ??= new();
    HashSet<CPrCluster> _activeRequestBucketsStorage;
    HashSet<CPrCluster> _activeRequestBuckets => _activeRequestBucketsStorage ??= new();
    List<int> _LastCommittedRequestUnitIds;
    internal List<int> LastCommittedRequestUnitIds => _LastCommittedRequestUnitIds ??= new();
    List<int> _LastDrivenSoloHostUnitIds;
    internal List<int> LastDrivenSoloHostUnitIds => _LastDrivenSoloHostUnitIds ??= new();
    Dictionary<(MovementGroup Group, int RequestId), CPrCluster> _groupRequestHostsStorage;
    Dictionary<(MovementGroup Group, int RequestId), CPrCluster> _groupRequestHosts => _groupRequestHostsStorage ??= new();
    Dictionary<(MovementGroup Group, int RequestId), HashSet<MovementExecution>> _groupRequestOrdersStorage;
    Dictionary<(MovementGroup Group, int RequestId), HashSet<MovementExecution>> _groupRequestOrders => _groupRequestOrdersStorage ??= new();
    HashSet<UnitLegacy> _intentUnitsStorage;
    HashSet<UnitLegacy> _intentUnits => _intentUnitsStorage ??= new();
    // 链 1 (world+0x384): 本层按 MovementGroup 建组, 计数 = 挂上来的请求簇数。
    Dictionary<MovementGroup, CPrClusterGroup> _groupsStorage;
    Dictionary<MovementGroup, CPrClusterGroup> _groups => _groupsStorage ??= new();
    List<MovementGroup> _groupScratchStorage;
    List<MovementGroup> _groupScratch => _groupScratchStorage ??= new();

    // ---- 独立点订单的请求宿主 (原生 [world+0x3b8] 链节点 = CPrCluster + CMoveReq) ----
    // 原生世界帧循环 0x6f1071d0 对 [world+0x3b8] 上**每个订单对象**每帧调一次
    // 0x6f1188a0 (全镜像唯一调用点 0x6f107237); 其最前面的 0x6f119560 是请求级刷新
    // (唯一调用点 0x6f1188ec), 入口门只要求"成员数 != 0"
    // (0x6f118360 -> 0x6f119910, 切片 M6b) ⇒ solo 点订单同样进入该 pass。
    // 端口此前只在 CGroup 命令 (MovementGroup) 下才有这一层请求对象
    // (MovementRequest 的构造点唯一: MovementGroup.cs:120), 而雅典娜波次是 solo 订单
    // (selfMoveReqId=-1) ⇒ 请求级刷落在端口整体没有宿主
    // (docs/request-level-invalidation-20260919.md §7.1)。
    // 单成员请求宿主随 CAbilityMove.OnStart/OnEnd 登记和撤销；native 模式在成员
    // 求值前驱动对应宿主，帧尾补驱动未执行成员的宿主。成员数组/计数
    // (+0x28/+0x38)、请求 CLrPath (+0x3c)、帧计数
    // (+0x5c)、链节点 (+0x04/+0x08) 仍由同一宿主承载。
    // 只在 OPENWC3_NATIVE_CONTACT_DISPATCH=1 下建立, flag-OFF 路径一行不变。
    [StaticField]
    public static bool DefaultIndependentRequestHosts { get; } = CLrPath.NativeContactEnabled;
    public bool IndependentRequestHosts { get; set; } = DefaultIndependentRequestHosts;
    // FUN_6f1188a0 refreshes one request before evaluating its members.
    // Keep the old all-hosts-first schedule available for map A/B runs.
    // These are process-level experiment switches: read them once instead of
    // costing two environment lookups for every cluster constructed per tick.
    // The instance properties stay settable, so contract overrides are unchanged.
    [StaticField]
    static readonly bool DefaultInterleaveIndependentRequestHosts =
        CLrPath.NativeContactEnabled
        && Environment.GetEnvironmentVariable("OPENWC3_SOLO_HOST_INTERLEAVED") != "0";
    [StaticField]
    static readonly bool DefaultNativeRequestPumpEnabled =
        CLrPath.NativeContactEnabled
        && Environment.GetEnvironmentVariable("OPENWC3_NATIVE_REQUEST_PUMP") != "0";
    public bool InterleaveIndependentRequestHosts { get; set; } =
        DefaultInterleaveIndependentRequestHosts;
    public bool NativeRequestPumpEnabled { get; set; } =
        DefaultNativeRequestPumpEnabled;

    // 原生簇节点 (CPrCluster) 与它的请求 CLrPath (+0x3c) 在本层是同一个宿主对象;
    // 原生字段 -> 本层落位: +0x28/+0x38 成员表 -> Members, +0x3c -> Route,
    // +0x5c 帧计数 -> FrameCount, +0x60 波次计数 -> PostProcessCount (0x6f118ae0
    // 的载荷, 本阶段只维护字段不驱动), 链节点 -> Node (+0x04/+0x08)。

internal sealed record IndependentRequestHost
    {
        internal (int CellX, int CellY, MovementType Mt) Key;
        internal readonly List<UnitLegacy> Members = new();   // +0x28 / +0x38
        internal MovementRequest Route;                 // +0x3c 请求 CLrPath
        internal MovementExecution Order;                    // 登记该请求的订单身份
        internal CPrCluster Node;                       // [world+0x3b8] 元素
        internal Vec2 CommandTarget;                    // 0x6f119480 的命令点
        internal bool HasCommandTarget;
        internal int FrameCount;                        // +0x5c (0x6f1188c5 INC)
        internal int PostProcessCount;                  // +0x60
        internal int AnchorUnitId = -1;                 // 0x6f117710 当前锚成员
        internal int LastDrivenTick = -1;
        internal bool RefreshSucceeded;                 // 0x6f119560 的返回值
        internal int AdvanceWaitCount;                  // 0x6f118c40 的 +0x60 等待计数
        // 成员记录 +0x28 bit 0x10000 (入口完成位) 的端口对位物: 由 0x6f116ee0 写入,
        // 由请求的 0x6f117870 逐代消费。判据与 MovementGroup._pointCompletionGenerations
        // 相同 —— 按请求代数作用域, 不能带给下一个前沿。
        internal readonly Dictionary<UnitLegacy, int> PointCompletionGenerations = new();
        internal long AdvanceEvaluated, AdvanceFired;   // 诊断: 推进门
    }

    Dictionary<(int CellX, int CellY, MovementType Mt),
        List<IndependentRequestHost>> _independentHostsStorage;
    Dictionary<(int CellX, int CellY, MovementType Mt),
        List<IndependentRequestHost>> _independentHosts => _independentHostsStorage ??= new();
    List<IndependentRequestHost> _independentHostOrderStorage;
    List<IndependentRequestHost> _independentHostOrder => _independentHostOrderStorage ??= new();
    Dictionary<CPrCluster, IndependentRequestHost> _independentHostByNodeStorage;
    Dictionary<CPrCluster, IndependentRequestHost> _independentHostByNode => _independentHostByNodeStorage ??= new();
    Dictionary<UnitLegacy, IndependentRequestHost> _independentHostOfUnitStorage;
    Dictionary<UnitLegacy, IndependentRequestHost> _independentHostOfUnit => _independentHostOfUnitStorage ??= new();
    Dictionary<(UnitLegacy UnitLegacy, MovementExecution Order), IndependentRequestHost> _independentHostByOrderStorage;
    Dictionary<(UnitLegacy UnitLegacy, MovementExecution Order), IndependentRequestHost> _independentHostByOrder => _independentHostByOrderStorage ??= new();
    List<(int CellX, int CellY, MovementType Mt)> _hostKeyScratchStorage;
    List<(int CellX, int CellY, MovementType Mt)> _hostKeyScratch => _hostKeyScratchStorage ??= new();
    List<(int CellX, int CellY, MovementType Mt)> _hostStaleScratchStorage;
    List<(int CellX, int CellY, MovementType Mt)> _hostStaleScratch => _hostStaleScratchStorage ??= new();
    int _independentHostSerial;
    const int IndependentHostPoolLimit = 256;
    Stack<IndependentRequestHost> _independentHostFree;
    List<IndependentRequestHost> _independentHostRetired;
    int _requestChainDepth;
    const int MovementPoolLimit = 256;
    Stack<MovementExecution> _movementFree;
    List<MovementExecution> _movementRetired;
    bool _memberRecordsDirty;

    void ResetMemberRecords()
    {
        for(int i=0;i<_memberRecordCursor;i++)
        {
            CClMember member=_memberRecords[i];
            member.UnitLegacy=null;member.Mover=null;member.BlockingUnit=null;
        }
        _memberRecordCursor=0;
        _memberRecordsDirty = false;
        PromoteMovementForReuse();
    }

    public void BeginTick(int tick)
    {
        ResetMemberRecords();
        if (_world?.NativeMovementEventsEnabled != true)
        {
            Chain1();
            foreach (CPrCluster host in _groupRequestHosts.Values) host.FrameCount++;
            FrameCount++;
        }
        ClearPresencePlanningFilters();
        _tick = tick;
        _members.Clear();
        _renewed.Clear();
        _fallbackSettled.Clear();
        _intentUnits.Clear();
        LastCommittedRequestUnitIds.Clear();
        LastDrivenSoloHostUnitIds.Clear();
        // 过滤窗口必须覆盖**成员方向求值**(本项目 = World.Step 的单位循环,
        // 订单在那里跑游标/寻路查询), 而不是 Commit 里的速度规划。
        // 原生 FUN_6f1189a0 是"先给成员打豁免位, 再统一求方向", 因此
        // 归并必须在单位循环之前完成; 标记由 Commit 的
        // ClearPresencePlanningFilters 在安装速度前清除。
        if (SoloNoMerge)
        {
            if (IndependentRequestHosts && _world != null)
                PruneEndedSoloOrders();
        }
        else
        {
            GroupIndependentRequests();
            if (IndependentRequestHosts && _world != null)
                SyncIndependentRequestHosts();
        }
        if (IndependentRequestHosts && _world != null
            && !InterleaveIndependentRequestHosts)
        {
            DriveIndependentRequestHosts(tick);
        }
        Collecting = true;
    }

    internal void BeginMovementEvent()
    {
        ResetMemberRecords();
        Chain1();FrameCount++;
        foreach (CPrCluster host in _groupRequestHosts.Values) host.FrameCount++;
        ClearPresencePlanningFilters();
        _members.Clear();_renewed.Clear();_fallbackSettled.Clear();_intentUnits.Clear();
        Collecting = true;
    }

    internal void DiscardLateMovementIntents()
    {
        _members.Clear();ClearPresencePlanningFilters();ResetMemberRecords();Collecting = false;
    }

    internal void SettleMovementSampleTail(float dt)
    {
        if (dt <= 0f) return;
        foreach (UnitLegacy unit in _installedOrder)
            if (_installed.TryGetValue(unit, out InstalledVelocity installed)
                && unit.Alive && !unit.Removed && installed.Order.IsActive
                && !MovementControlDisabled(unit) && !installed.Order.BehaviorSuspended)
                unit.Transform.SettlePathingVelocity(installed.Velocity, dt);
    }

    // EP149: 独立请求由移动能力的订单事件建立，不随 BeginTick 重新枚举成员。
    public void RegisterSoloOrder(UnitLegacy unit, MovementExecution order, Vec2 commandTarget)
    {
        if (!IndependentRequestHosts || !SoloNoMerge || unit == null || order == null)
            return;
        if (_independentHostByOrder.TryGetValue((unit, order),
            out IndependentRequestHost previous))
        {
            previous.CommandTarget = commandTarget;
            _independentHostOfUnit[unit] = previous;
            return;
        }
        var key = (unit.MoveReqCellX, unit.MoveReqCellY, unit.MovementType);
        IndependentRequestHost host = CreateIndependentHost(key);
        host.Order = order;
        host.Members.Add(unit);
        host.CommandTarget = commandTarget;
        host.HasCommandTarget = true;
        host.Route.Register(order.NativeRouteCapable, order.NativeRouteTier);
        host.Route.SetTargetRecord(order.PathingTargetRecord);
        host.Route.SetObjectRequestRecord(order.RequestPathingRecord);
        _independentHostOfUnit[unit] = host;
        _independentHostByOrder.Add((unit, order), host);
        _independentHostOrder.Add(host);
        IndependentRequestGroupCount++;
    }

    public void UpdateSoloOrderTarget(UnitLegacy unit, MovementExecution order, Vec2 commandTarget)
    {
        if (unit != null && _independentHostOfUnit.TryGetValue(unit, out IndependentRequestHost host)
            && ReferenceEquals(host.Order, order))
            host.CommandTarget = commandTarget;
    }

    public void UnregisterSoloOrder(UnitLegacy unit, MovementExecution order)
    {
        if (unit == null || order == null) return;
        if (!_independentHostByOrder.Remove((unit, order),
                out IndependentRequestHost host))
        {
            if (_independentHostOfUnit.TryGetValue(unit, out IndependentRequestHost alive)
                && ReferenceEquals(alive.Order, order))
                _world.PathingWork.Cancel(alive.Route.Identity);
            return;
        }
        if (_independentHostOfUnit.TryGetValue(unit,
            out IndependentRequestHost active) && ReferenceEquals(active, host))
        {
            _independentHostOfUnit.Remove(unit);
            for (int index = _independentHostOrder.Count - 1; index >= 0; index--)
            {
                IndependentRequestHost earlier = _independentHostOrder[index];
                if (!ReferenceEquals(earlier, host)
                    && earlier.Members.Contains(unit)
                    && earlier.Order?.IsActive == true)
                {
                    _independentHostOfUnit[unit] = earlier;
                    break;
                }
            }
        }
        _independentHostOrder.Remove(host);
        // Only this path has detached every by-order/by-unit/order index.
        // Compatibility and exceptional prune paths must not enter the pool.
        DestroyIndependentHost(host, reuse: true);
    }

    void PruneEndedSoloOrders()
    {
        for (int i = _independentHostOrder.Count - 1; i >= 0; i--)
        {
            IndependentRequestHost host = _independentHostOrder[i];
            if (host.Order == null) continue; // 兼容模式创建的宿主由同步器管理
            UnitLegacy unit = host.Members.Count != 0 ? host.Members[0] : null;
            if (unit == null)
            {
                _independentHostOrder.RemoveAt(i);
                DestroyIndependentHost(host);
            }
            else if (!unit.Alive || unit.Removed || !host.Order.IsActive)
            {
                _world.PathingWork.Cancel(host.Route.Identity);
                UnregisterSoloOrder(unit, host.Order);
            }
        }
    }

    // 旧目标格归并兼容路径：从逐帧扫描结果同步宿主；默认单成员路径走订单事件。
    void SyncIndependentRequestHosts()
    {
        _hostKeyScratch.Clear();
        foreach (KeyValuePair<(int CellX, int CellY, MovementType Mt), List<List<UnitLegacy>>> entry
            in _independentRequests)
            _hostKeyScratch.Add(entry.Key);

        _hostStaleScratch.Clear();
        foreach (KeyValuePair<(int CellX, int CellY, MovementType Mt),
            List<IndependentRequestHost>> entry in _independentHosts)
            if (!_hostKeyScratch.Contains(entry.Key)) _hostStaleScratch.Add(entry.Key);
        for (int index = 0; index < _hostStaleScratch.Count; index++)
        {
            foreach (IndependentRequestHost host in _independentHosts[_hostStaleScratch[index]])
                DestroyIndependentHost(host);
            _independentHosts.Remove(_hostStaleScratch[index]);
        }

        _independentHostOrder.Clear();
        _independentHostOfUnit.Clear();
        _independentHostByOrder.Clear();
        for (int keyIndex = 0; keyIndex < _hostKeyScratch.Count; keyIndex++)
        {
            (int CellX, int CellY, MovementType Mt) key = _hostKeyScratch[keyIndex];
            List<List<UnitLegacy>> requests = _independentRequests[key];
            if (!_independentHosts.TryGetValue(key, out List<IndependentRequestHost> hosts))
            {
                hosts = new List<IndependentRequestHost>();
                _independentHosts[key] = hosts;
            }
            for (int index = 0; index < requests.Count; index++)
            {
                if (index == hosts.Count) hosts.Add(CreateIndependentHost(key));
                IndependentRequestHost host = hosts[index];
                host.Members.Clear();
                host.Members.AddRange(requests[index]);
                for (int member = 0; member < host.Members.Count; member++)
                {
                    UnitLegacy unit = host.Members[member];
                    if (unit == null) continue;
                    _independentHostOfUnit[unit] = host;
                    MovementExecution order = MoveReqPolicy.MoverOf(unit);
                    if (order != null)
                        host.Route.Register(order.NativeRouteCapable,
                            order.NativeRouteTier);
                    host.Route.SetTargetRecord(order?.PathingTargetRecord);
                    host.Route.SetObjectRequestRecord(order?.RequestPathingRecord);
                    if (!host.HasCommandTarget)
                    {
                        // 0x6f773630 在请求装配期把订单点写进请求 +0x4c/+0x50;
                        // 兼容路径按目标格归并，命令点取该桶首成员并保持稳定。
                        host.CommandTarget = order?.FinalTarget ?? unit.Pos;
                        host.HasCommandTarget = true;
                    }
                }
                _independentHostOrder.Add(host);
            }
            for (int index = hosts.Count - 1; index >= requests.Count; index--)
            {
                DestroyIndependentHost(hosts[index]);
                hosts.RemoveAt(index);
            }
            if (hosts.Count == 0) _independentHosts.Remove(key);
        }
    }

    IndependentRequestHost CreateIndependentHost(
        (int CellX, int CellY, MovementType Mt) key)
    {
        IndependentRequestHost host = _independentHostFree?.Count > 0
            ? _independentHostFree.Pop()
            : new IndependentRequestHost { Node = new CPrCluster(_world) };
        host.Key = key;
        // The request object may be reused, but its scheduler Reservation is
        // always fresh and all retained route state is replaced.
        if (host.Route == null) host.Route = new MovementRequest(0, ++_independentHostSerial);
        else host.Route.ResetForReuse(0, ++_independentHostSerial);
        host.Order = null;
        host.CommandTarget = default;
        host.HasCommandTarget = false;
        host.FrameCount = 0;
        host.PostProcessCount = 0;
        host.AnchorUnitId = -1;
        host.LastDrivenTick = -1;
        host.RefreshSucceeded = false;
        host.AdvanceWaitCount = 0;
        host.AdvanceEvaluated = 0;
        host.AdvanceFired = 0;
        host.Members.Clear();
        host.PointCompletionGenerations.Clear();
        host.Node.BucketKey = null;
        _independentHostByNode.Add(host.Node, host);
        // 原生 FUN_6f118fd0 前置插入 [world+0x3b0] 链头。
        host.Node.LinkInto(this);
        return host;
    }

    void DestroyIndependentHost(IndependentRequestHost host, bool reuse = false)
    {
        _world.PathingWork.Cancel(host.Route.Identity);
        host.Route.ReleaseRetainedReferences();
        if (host.Node != null) _independentHostByNode.Remove(host.Node);
        host.Node?.Unlink();
        host.Members.Clear();
        host.PointCompletionGenerations.Clear();
        host.Order = null;
        if (!reuse)
        {
            host.Route = null;
            host.Node = null;
            return;
        }
        host.Node.BucketKey = null;
        // A request snapshot retains node references. Reusing one now could map
        // an old snapshot to a new order during EndMove -> BeginMove in the same
        // pass, so only the outermost ReleaseRequestChain may promote to free.
        if (_requestChainDepth == 0) ReleaseIndependentHostToPool(host);
        else (_independentHostRetired ??= new()).Add(host);
    }

    void ReleaseIndependentHostToPool(IndependentRequestHost host)
    {
        var pool = _independentHostFree ??= new();
        if (pool.Count < IndependentHostPoolLimit) pool.Push(host);
        else
        {
            host.Node = null;
            host.Route = null;
        }
    }

    internal void RetireMovementForReuse(MovementExecution order)
    {
        if (order == null || order.IsActive) return;
        if (_requestChainDepth == 0 && !_memberRecordsDirty)
        {
            if ((_movementFree ??= new()).Count < MovementPoolLimit)
                _movementFree.Push(order);
        }
        else (_movementRetired ??= new()).Add(order);
    }

    void PromoteMovementForReuse()
    {
        if (_requestChainDepth != 0 || _memberRecordsDirty
            || _movementRetired is not { Count: > 0 }) return;
        foreach (MovementExecution order in _movementRetired)
            if ((_movementFree ??= new()).Count < MovementPoolLimit)
                _movementFree.Push(order);
        _movementRetired.Clear();
    }

    internal MovementExecution RentMovementForReuse(Vec2 target,
        MovementGroup group = null, IReadOnlySet<UnitLegacy> ignoredUnits = null,
        float completionRadius = 0f, UnitLegacy contactTarget = null,
        CPathingFootprint pathingTarget = null, UnitLegacy requestTargetObject = null,
        float searchGoalRadius = 0f, CPathingFootprint requestPathingRecord = null)
    {
        if (_movementFree?.Count > 0)
        {
            MovementExecution order = _movementFree.Pop();
            order.ResetForReuse(target, group, ignoredUnits, completionRadius,
                contactTarget, pathingTarget, requestTargetObject,
                searchGoalRadius, requestPathingRecord);
            return order;
        }
        return new MovementExecution(target, group, ignoredUnits, completionRadius,
            contactTarget, pathingTarget, requestTargetObject, searchGoalRadius,
            requestPathingRecord);
    }

    // 原生 0x6f1188a0 的前段 (每帧每订单对象一次):
    //   INC [簇+0x5c] (0x6f1188c5) → 锚成员 0x6f117710 (成员表里距命令点最近者)
    //   → 命令点 0x6f119480 → 0x6f119560 (请求级刷新) → 0x6f1189a0 (成员方向 pass)。
    // 端口对位: MovementRequest.Update —— 与 MovementGroup.cs:400 是同一个入口。
    // 只跑这一条 pass: 0x6f118ae0 的成员分离支 (bit16 实测不可达) 与 0x6f1189a0 的
    // 请求级投影停让不在本阶段范围内; +0x60 只作批次计数维护 (成员侧的终态窗口
    // 由 SharedPostProcessCount 读出)。
    void DriveIndependentRequestHosts(int tick)
    {
        for (int index = 0; index < _independentHostOrder.Count; index++)
            DriveIndependentRequestHost(_independentHostOrder[index], tick);
    }

    public void DriveIndependentRequestHost(UnitLegacy unit, int tick)
    {
        if (!IndependentRequestHosts || !InterleaveIndependentRequestHosts
            || unit == null || !_independentHostOfUnit.TryGetValue(unit,
                out IndependentRequestHost host)) return;
        DriveIndependentRequestHost(host, tick);
    }

    internal void FinishIndependentRequestHosts(int tick)
    {
        if (IndependentRequestHosts && InterleaveIndependentRequestHosts)
            DriveIndependentRequestHosts(tick);
    }

    // 1071d0 visits the single +0x3b8 chain. An undriven solo host and an
    // undriven grouped host must therefore share one traversal; running all
    // groups and then all solos changes both request age and quota order.
    internal void FinishRequestHostsInChainOrder(int tick)
    {
        for (CPrCluster node = Next; node != null;)
        {
            // 1071d0 saves node+8 before calling 1188a0; the callback may
            // unlink this host while the remaining chain must still run.
            CPrCluster next = node.Next;
            if (node.BucketKey is ValueTuple<MovementGroup, int> key
                && _groupRequestHosts.TryGetValue(key, out CPrCluster grouped)
                && ReferenceEquals(grouped, node))
            {
                key.Item1.DriveUndrivenRequest(key.Item2, tick);
            }
            else if (IndependentRequestHosts && InterleaveIndependentRequestHosts
                && _independentHostByNode.TryGetValue(node,
                    out IndependentRequestHost solo))
                DriveIndependentRequestHost(solo, tick);
            node = next;
        }
    }

    internal List<(CPrCluster Host, List<UnitLegacy> Members)> SnapshotRequestChain()
    {
        
        _requestChainDepth++;
        try
        {
            return SnapshotRequestChainCore();
        }
        catch
        {
            EndRequestChainSnapshot();
            throw;
        }
        finally {  }
    }

    List<(CPrCluster Host, List<UnitLegacy> Members)> SnapshotRequestChainCore()
    {
        var result = _requestChainSnapshots?.Count > 0
            ? _requestChainSnapshots.Pop() : new List<(CPrCluster,List<UnitLegacy>)>();
        for (CPrCluster node = Next; node != null; node = node.Next)
        {
            List<UnitLegacy> members = _requestMemberSnapshots?.Count > 0
                ? _requestMemberSnapshots.Pop() : new();
            if (node.BucketKey is ValueTuple<MovementGroup, int> key)
            {
                foreach (UnitLegacy unit in key.Item1.Members)
                    if (unit.MoveReqId == key.Item2) members.Add(unit);
            }
            else if (_independentHostByNode.TryGetValue(node,
                out IndependentRequestHost solo))
                members.AddRange(solo.Members);
            // 1071d0@107234 calls 1188a0 for every linked host. A paused
            // strategic member may expose its solo chase request id here;
            // omitting that host leaves its shared search FIFO seat silent.
            result.Add((node, members));
        }
        return result;
    }

    internal void ReleaseRequestChain(List<(CPrCluster Host,List<UnitLegacy> Members)> snapshot)
    {
        foreach (var entry in snapshot)
        {
            entry.Members.Clear();
            (_requestMemberSnapshots ??= new()).Push(entry.Members);
        }
        snapshot.Clear();
        (_requestChainSnapshots ??= new()).Push(snapshot);
        EndRequestChainSnapshot();
        PromoteMovementForReuse();
    }

    void EndRequestChainSnapshot()
    {
        if (_requestChainDepth > 0) _requestChainDepth--;
        if (_requestChainDepth != 0 || _independentHostRetired is not { Count: > 0 })
            return;
        foreach (IndependentRequestHost host in _independentHostRetired)
            ReleaseIndependentHostToPool(host);
        _independentHostRetired.Clear();
    }

    internal void DriveRequestHost(CPrCluster node, int tick)
    {
        
        try
        {
        DriveRequestHostCore(node, tick);
        }
        finally {  }
    }

    internal MovementExecution RegisteredMover(CPrCluster host, UnitLegacy unit)
        => _independentHostByNode.TryGetValue(host, out IndependentRequestHost solo)
            ? solo.Order : MoveReqPolicy.MoverOf(unit);

    void DriveRequestHostCore(CPrCluster node, int tick)
    {
        if (node.BucketKey is ValueTuple<MovementGroup, int> key
            && _groupRequestHosts.TryGetValue(key, out CPrCluster grouped)
            && ReferenceEquals(grouped, node))
            key.Item1.DriveUndrivenRequest(key.Item2, tick);
        else if (IndependentRequestHosts && _independentHostByNode.TryGetValue(
            node, out IndependentRequestHost solo))
            DriveIndependentRequestHost(solo, tick);
    }

    // 1071d0 visits each registered request cluster, including a grouped
    // cluster whose members produced no movement intent this frame.
    internal void FinishGroupedRequestHosts(int tick)
    {
        for (CPrCluster node = Next; node != null; node = node.Next)
            if (node.BucketKey is ValueTuple<MovementGroup, int> key
                && _groupRequestHosts.TryGetValue(key, out CPrCluster host)
                && ReferenceEquals(host, node))
                key.Item1.DriveUndrivenRequest(key.Item2, tick);
    }

    void DriveIndependentRequestHost(IndependentRequestHost host, int tick)
    {
        if (host.LastDrivenTick == tick) return;
        host.LastDrivenTick = tick;
        // 1188c5 increments the cluster age before 119560 may reset it via
        // 115ef0. Keep the solo host's exposed counter on the same request
        // clock as grouped MovementRequests.
        host.Route.BeginBatch(tick);
        host.FrameCount = unchecked((int)host.Route.Age);
        IndependentRequestPassCount++;
        // FUN_6f113870 失败不写跨帧锁存; 下一帧 0x6f119560 会再次请求
        // 配额。端口的失败旗只保留到本帧的零速广播。
        host.Route.RearmFailedRefresh();
        UnitLegacy anchor = SelectHostAnchor(host);
        if (anchor == null)
        {
            host.RefreshSucceeded = false;
            host.AnchorUnitId = -1;
            _world.PathingWork.Cancel(host.Route.Identity);
            return;
        }
        host.AnchorUnitId = anchor.SimulationId;
        LastDrivenSoloHostUnitIds.Add(anchor.SimulationId);
        bool advanceTarget = IndependentAdvanceDue(host, tick);
        bool published = host.Route.Update(_world, anchor,
            host.CommandTarget, host.Members, advanceTarget, tick,
            targetObject: (host.Order ?? MoveReqPolicy.MoverOf(anchor))?.RequestTargetObject);
        host.RefreshSucceeded = published || host.Route.LastUpdateReusedRoute;
        // 1188a0 dispatches the successful same-cell request to 118c40
        // when 119560's cursor-zero notification is false. The rearm path
        // still requires a member-completion bit under 117870/118c40.
        // Capture the notification before re-publishing: 119560's outputs
        // are fixed for this batch even if 115ef0 rewinds to cursor zero.
        bool notifyEndpoint = host.Route.LastNotifyEndpoint;
        // 118c40 -> 117870 returns the member count when nobody has set
        // record bit 0x10000. Its 118c90 branch then exits without rearming
        // the request fine cursor. Publishing successive frontiers while a
        // member is still waiting for its first search discards that route.
        bool anyCompleted = false;
        for (int memberIndex = 0; memberIndex < host.Members.Count; memberIndex++)
            if (host.PointCompletionGenerations.TryGetValue(
                    host.Members[memberIndex], out int generation)
                && generation == host.Route.Generation)
            {
                anyCompleted = true;
                break;
            }
        if (host.RefreshSucceeded && host.Route.LastRefreshEligible
            && !notifyEndpoint && anyCompleted
            && host.Route.HasInteriorNativeFineCursor)
        {
            for (int memberIndex = 0; memberIndex < host.Members.Count; memberIndex++)
            {
                UnitLegacy member = host.Members[memberIndex];
                if (member == null || !member.Alive || member.Removed) continue;
                CLrPath cursor = (host.Order ?? MoveReqPolicy.MoverOf(member))?.DebugCursor;
                cursor?.ResetForClusterRearm();
            }
            if (host.Route.RearmPendingFrontier(_world))
            {
                host.PostProcessCount = 0;
                host.AdvanceWaitCount = 0;
                published = true;
            }
        }
        host.FrameCount = unchecked((int)host.Route.Age);
        // 1188a0's failed 119560 branch runs 118d20 and bypasses 118ae0.
        // 1188a0 enters 118ae0 only when both 114590's output gate and
        // 119560's cursor-zero notification are set.
        if (host.RefreshSucceeded && notifyEndpoint)
            host.PostProcessCount++;
        
        if (host.RefreshSucceeded)
        {
            IndependentRequestRefreshCount++;
            // FUN_6f118ae0 clears +0x60 ONLY on a member teardown
            // (0x6f118c26, after 0x6f119c30); a refresh success does not
            // touch it. The old success-clear kept the 0x14 window open
            // forever and froze boxed members (S9/S11).
        }
    }

    // 原生 FUN_6f117870 → FUN_6f118c40: 请求只有在"有成员走完当前发布点"(且其余成员
    // 到发布点的距离平方小于 256, 或 +0x60 等待计数已超过 99)时才能消费 +0x50 游标推进到下一个
    // 前沿; 没有成员完成时该批不推进 (也不该重搜)。端口对位与
    // MovementGroup.CanAdvanceSharedTarget 同判据 (同一常量 256.0 = DAT_6fbc670c),
    // 含它的 pointCompleted 分支 (成员经 CAbilityMove.AcknowledgeSharedPointTerminal
    // 写入的点完成代数 —— 原生入口完成位 0x10000)。
    bool IndependentAdvanceDue(IndependentRequestHost host, int tick)
    {
        if (!host.Route.HasTarget || host.Route.IsFinalTarget) return false;
        Vec2 published = host.Route.CurrentTarget;
        bool anyCompleted = false;
        bool anyFar = false;
        for (int index = 0; index < host.Members.Count; index++)
        {
            UnitLegacy member = host.Members[index];
            if (member == null || !member.Alive || member.Removed) continue;
            Vec2 delta = PredictedObjectPoint(member) - published;
            float distanceSquared = delta.X * delta.X + delta.Y * delta.Y;
            // 成员终态应答的是它完成的那一代请求 (FUN_6f116ee0 写入口完成位
            // 0x10000 → 0x6f117870 消费); 订单结束后该成员不再被允许推进每一个
            // 后续前沿。判据与 MovementGroup.CanAdvanceSharedTarget 的
            // pointCompleted 分支逐条相同。
            bool pointCompleted = host.PointCompletionGenerations.TryGetValue(
                    member, out int completedGeneration)
                    && completedGeneration == host.Route.Generation;
            bool completed = pointCompleted
                || distanceSquared <= MovementExecution.NativeMovementArrivalRadius
                    * MovementExecution.NativeMovementArrivalRadius;
            if (completed) anyCompleted = true;
            else if (!(distanceSquared < 256f)) anyFar = true;
        }
        bool advance = anyCompleted && (!anyFar || host.AdvanceWaitCount > 99);
        host.AdvanceWaitCount = anyCompleted && !advance
            ? host.AdvanceWaitCount + 1 : host.AdvanceWaitCount;
        host.AdvanceEvaluated++;
        if (advance) host.AdvanceFired++;
        return advance;
    }

    // 0x6f117710/FUN_6f118e20: 成员表里距请求命令点最近的成员, 分"路线可用"与
    // "退档"两桶并优先前桶; 严格小于保持先出现者 (与 MovementGroup.RequestAnchor 同判据)。
    UnitLegacy SelectHostAnchor(IndependentRequestHost host)
    {
        UnitLegacy capable = null;
        UnitLegacy fallback = null;
        float capableDistanceSquared = float.PositiveInfinity;
        float fallbackDistanceSquared = float.PositiveInfinity;
        for (int index = 0; index < host.Members.Count; index++)
        {
            UnitLegacy member = host.Members[index];
            if (member == null || !member.Alive || member.Removed) continue;
            MovementExecution order = host.Order ?? MoveReqPolicy.MoverOf(member);
            if (order == null || !order.IsActive) continue;
            Vec2 delta = member.Pos - host.CommandTarget;
            float distanceSquared = delta.X * delta.X + delta.Y * delta.Y;
            if (order.NativeRouteCapable)
            {
                if (!(distanceSquared < capableDistanceSquared)) continue;
                capable = member;
                capableDistanceSquared = distanceSquared;
            }
            else
            {
                if (!(distanceSquared < fallbackDistanceSquared)) continue;
                fallback = member;
                fallbackDistanceSquared = distanceSquared;
            }
        }
        return capable ?? fallback;
    }

    // 宿主存在性的只读读数 (诊断用): 该单位此刻是否挂在独立点订单的请求宿主上。
    public bool HasIndependentRequestHost(UnitLegacy unit) =>
        unit != null && _independentHostOfUnit.ContainsKey(unit);

    internal CPathingFootprint IndependentRequestTargetRecord(UnitLegacy unit) =>
        unit != null && _independentHostOfUnit.TryGetValue(unit,
            out IndependentRequestHost host) ? host.Route.TargetRecord : null;
    internal CPathingFootprint IndependentObjectRequestRecord(UnitLegacy unit) =>
        unit!=null&&_independentHostOfUnit.TryGetValue(unit,out IndependentRequestHost host)
            ?host.Route.ObjectRequestRecord:null;

    public bool SoloRequestConsumeFailed(UnitLegacy unit) =>
        unit != null
        && _independentHostOfUnit.TryGetValue(unit, out IndependentRequestHost host)
        && !host.RefreshSucceeded;

    // ---- 成员侧消费面 (stage 2) ----
    // 原生成员 CLrPath 的共享目标由请求发布 (0x6f11a0e0), 成员入口完成位 0x10000 由
    // 0x6f116ee0 写入、由请求的 0x6f117870 逐代消费。以下五个入口是 MovementGroup
    // 同名入口 (MemberTarget / IsSharedMovementFinal / AcknowledgeSharedPointTerminal /
    // SharedMovementRefreshFailed / PostProcessCount) 在独立点订单上的对位物,
    // 只在独立请求宿主存在 (即 NativeNormalContactDispatch) 时可到达。
    public bool TryGetSharedPoint(UnitLegacy unit, out Vec2 target)
    {
        target = default;
        if (unit == null
            || !_independentHostOfUnit.TryGetValue(unit, out IndependentRequestHost host)
            || !host.Route.HasTarget) return false;
        target = host.Route.CurrentTarget;
        return true;
    }

    public bool IsSharedPointFinal(UnitLegacy unit) => unit == null
        || !_independentHostOfUnit.TryGetValue(unit, out IndependentRequestHost host)
        || !host.Route.HasTarget || host.Route.IsFinalTarget;

    // 0x6f116ee0 gates the entry completion bit on 0x6f11b060's distance test
    // (mover within unit+0xb0 of record+0x18). Acknowledging a generation
    // without standing on the published point let the solo host run the
    // publication to the final target while members were still en route (S1).
    internal bool MemberAtSharedPoint(UnitLegacy unit)
    {
        return unit != null
            && TryGetSharedPoint(unit, out Vec2 target)
            && Vec2.Dist(unit.Pos, target) <= MovementExecution.NativeMovementArrivalRadius;
    }

    internal bool AcknowledgeSharedPointTerminal(UnitLegacy unit,
        bool nativeCompletion = false)
    {
        if (unit == null
            || !_independentHostOfUnit.TryGetValue(unit, out IndependentRequestHost host)
            || !host.Route.HasTarget || host.Route.IsFinalTarget
            || (!nativeCompletion && !MemberAtSharedPoint(unit))) return false;
        if (host.PointCompletionGenerations.TryGetValue(unit, out int generation)
            && generation == host.Route.Generation)
        {
            return false;
        }
        host.PointCompletionGenerations[unit] = host.Route.Generation;
        return true;
    }

    internal bool SharedRefreshFailed(UnitLegacy unit) => unit == null
        || !_independentHostOfUnit.TryGetValue(unit, out IndependentRequestHost host)
        || host.Route.LastRefreshFailed;

    // FUN_6f118ae0: the bit17 teardown runs only while [cluster+0x60] < 0x14;
    // the count resets to zero after any member teardown (0x6f118c26).
    internal bool SharedPostProcessWindowOpen(UnitLegacy unit) => unit != null
        && _independentHostOfUnit.TryGetValue(unit, out IndependentRequestHost host)
        && host.PostProcessCount < 0x14;

    internal void ResetSharedPostProcessCount(UnitLegacy unit)
    {
        if (unit != null
            && _independentHostOfUnit.TryGetValue(unit, out IndependentRequestHost host))
            host.PostProcessCount = 0;
    }
    internal int SharedPostProcessCount(UnitLegacy unit) => unit != null
        && _independentHostOfUnit.TryGetValue(unit, out IndependentRequestHost host)
            ? host.PostProcessCount : 0;

    public string SharedPointDebug(UnitLegacy unit) => unit != null
        && _independentHostOfUnit.TryGetValue(unit, out IndependentRequestHost host)
            ? $"host#{_independentHostOrder.IndexOf(host)} {host.Route.DebugState}"
                + $" slots=[{host.Route.DebugNativeFineWindow}]"
                + $" anchor={host.AnchorUnitId}"
            : "<none>";

    // 诊断: 本帧存活的独立请求宿主数 (原生 [world+0x3b8] 链长度)。
    public int IndependentRequestHostCount => _independentHostOrder.Count;
    public long IndependentRequestPassCount { get; private set; }
    public long IndependentRequestRefreshCount { get; private set; }

    // EP14 §3 P4: 链 1 (world+0x384) 无条件每帧; 计数归零的组当帧自毁 (P5)。
    void Chain1()
    {
        if (_groups.Count == 0) return;
        _groupScratch.Clear();
        foreach (KeyValuePair<MovementGroup, CPrClusterGroup> entry in _groups)
            if (!entry.Value.BeginFrame()) _groupScratch.Add(entry.Key);
        for (int index = 0; index < _groupScratch.Count; index++)
            _groups.Remove(_groupScratch[index]);
    }

    CPrClusterGroup GroupOf(MovementGroup group)
    {
        if (!_groups.TryGetValue(group, out CPrClusterGroup native))
        {
            native = new CPrClusterGroup();
            _groups[group] = native;
        }
        return native;
    }

    // 118500 creates a request cluster and attaches its group once; 116110
    // detaches it only when its final member order is gone. Keep that host
    // across frames rather than rebuilding a group reference in every Commit.
    public string DescribeGroupedHost(MovementGroup group, int requestId)
        => _groupRequestHosts.TryGetValue((group, requestId), out var host)
            ? $"host=registered linked={host.Prev != null} refs={host.Group?.RefCount} "
                + $"orders={_groupRequestOrders.GetValueOrDefault((group, requestId))?.Count}"
            : "host=missing";

    internal void RegisterGroupedOrder(MovementGroup group, int requestId,
        MovementExecution order)
    {
        if (group == null || requestId < 0 || order == null) return;
        var key = (group, requestId);
        if (!_groupRequestOrders.TryGetValue(key, out var orders))
        {
            orders = new HashSet<MovementExecution>();
            _groupRequestOrders.Add(key, orders);
            var host = new CPrCluster(_world) { BucketKey = key };
            host.LinkInto(this);
            host.SetGroup(GroupOf(group));
            _groupRequestHosts.Add(key, host);
        }
        orders.Add(order);
    }

    public void UnregisterGroupedOrder(MovementGroup group, int requestId,
        MovementExecution order)
    {
        if (group == null || requestId < 0 || order == null) return;
        var key = (group, requestId);
        if (!_groupRequestOrders.TryGetValue(key, out var orders)
            || !orders.Remove(order) || orders.Count != 0) return;
        _groupRequestOrders.Remove(key);
        group.CancelRequestPathingWork(_world, requestId);
        CPrCluster host = _groupRequestHosts[key];
        host.Unlink();
        host.SetGroup(null);
        _groupRequestHosts.Remove(key);
    }

    public void Enqueue(UnitLegacy unit, MovementExecution order, Vec2 target, float dt,
        bool stopTranslation = false)
    {
        if (!Collecting || unit == null || order == null || !order.IsActive || order.BehaviorSuspended) return;
        _memberRecordsDirty = true;
        order.LastEnqueueTick = _tick;
        _intentUnits.Add(unit);
        // Retain records through partial request passes; recycle after final commit.
        CClMember member;
        if(_memberRecordCursor<_memberRecords.Count)member=_memberRecords[_memberRecordCursor];
        else { member=new CClMember();_memberRecords.Add(member); }
        _memberRecordCursor++;
        member.UnitLegacy=unit;member.Mover=order;member.Operand=target;member.Dt=dt;
        member.UnitIntentVersion=unit.Transform.MovementIntentVersion;
        member.MoverIntentVersion=order.IntentVersion;
        member.StopTranslation=stopTranslation;member.Result=default;
        member.PlanResult=default;member.NativeFacingAfterCommit=null;member.BlockingUnit=null;
        member.SettlementVelocity=null;member.SettlementPosition=null;
        _members.Add(member);
    }

    public void FilterPresenceForPlanning(UnitLegacy unit)
    {
        if (unit == null) return;
        unit.RequestPresenceFilteredForPlanning = true;
        _presenceFiltered.Add(unit);
    }

    // FUN_6f1188a0 consumes request hosts in linked-list order. Each host
    // evaluates its members before FUN_6f118cc0 settles and installs them.
    public void Commit()
    {
        Collecting = false;
        try { CommitPerRequest(final: true); }
        finally { ResetMemberRecords(); }
    }

    // A request registered by the later unit phase cannot enter the already
    // completed 1071d0 chain traversal. Its order will evaluate on the next
    // request pass; do not settle its freshly collected intent this frame.
    internal void CommitAfterNativeRequestPump()
    {
        _members.Clear();
        Commit();
    }

    internal void CommitCollectedRequest(CPrCluster host)
    {
        if (!Collecting || host == null) return;
        
        try
        {
        CommitCollectedRequestCore(host);
        }
        finally {  }
    }

    void CommitCollectedRequestCore(CPrCluster host)
    {
        // 空快速路径: 无成员且无已装速度时, 分区/结算/undriven 扫描均为空操作
        // (7.17M 次/局调用大多落此)。租借两个工作表与快照拷贝纯属浪费。
        if (_members.Count == 0 && _installedOrder.Count == 0) return;
        List<CClMember> original;
        var selected = RentCommitMembers();
        var pending = RentCommitMembers();
        
        try
        {
            original = _members;
            foreach (CClMember member in _members)
            {
                bool belongs = host.BucketKey is ValueTuple<MovementGroup, int> key
                    ? ReferenceEquals(member.Mover.Group, key.Item1)
                        && member.UnitLegacy.MoveReqId == key.Item2
                    : _independentHostByNode.TryGetValue(host,
                        out IndependentRequestHost solo)
                        && ReferenceEquals(solo.Order, member.Mover)
                        && solo.Members.Contains(member.UnitLegacy);
                (belongs ? selected : pending).Add(member);
            }
        }
        finally {  }
        if (selected.Count != 0)
        {
            _members = selected;
            
            try { CommitPerRequest(final: false); }
            finally
            {
                
                _members = pending;
                ReturnCommitMembers(selected);
                ReturnCommitMembers(original);
            }
        }
        else
        {
            ReturnCommitMembers(selected);
            ReturnCommitMembers(pending);
        }
        CommitUndrivenInstalledForHost(host);
    }

    List<CClMember> RentCommitMembers() => _commitMemberLists.Count != 0
        ? _commitMemberLists.Pop() : new();

    void ReturnCommitMembers(List<CClMember> members)
    {
        members.Clear();
        _commitMemberLists.Push(members);
    }

    void CommitUndrivenInstalledForHost(CPrCluster host)
    {
        
        try
        {
        CommitUndrivenInstalledForHostCore(host);
        }
        finally {  }
    }

    void CommitUndrivenInstalledForHostCore(CPrCluster host)
    {
        object owner=host.BucketKey is ValueTuple<MovementGroup,int> groupKey
            ? groupKey.Item1
            : _independentHostByNode.TryGetValue(host,out IndependentRequestHost request)
                ? request.Order : null;
        // 118cc0 loops only over this request's records. Empty requests need
        // no snapshot. One captured UnitLegacy is already a mutation-safe snapshot:
        // its callback may cancel/reinstall entries but cannot change that ref.
        if (owner == null || _installedByOwnerStorage == null
            || !_installedByOwnerStorage.TryGetValue(owner, out var candidates)
            || candidates.Count == 0) return;
        int firstIndex=0;
        InstalledVelocity firstInstalled=default;
        for(;firstIndex<candidates.Count;firstIndex++)
            if(TryGetUndrivenInstalledCandidate(host,candidates[firstIndex],ref firstInstalled))break;
        if(firstIndex==candidates.Count)return;
        UnitLegacy first=candidates[firstIndex];
        if (firstIndex == candidates.Count-1)
        {
            SettleUndrivenInstalled(first,firstInstalled);
            return;
        }
        // Multi-member callbacks can mutate the ordered owner list. Freeze
        // the candidate order, then retain the live eligibility checks below.
        List<UnitLegacy> snapshot = _installedSnapshots.Count != 0
            ? _installedSnapshots.Pop() : new();
        // Nothing before the first eligible entry invokes a callback. Freeze
        // only the remaining tail before the first settlement can mutate it.
        for(int index=firstIndex+1;index<candidates.Count;index++)snapshot.Add(candidates[index]);
        try
        {
            SettleUndrivenInstalled(first,firstInstalled);
            foreach (UnitLegacy unit in snapshot)
                SettleUndrivenInstalledCandidate(host, unit);
        }
        finally
        {
            snapshot.Clear();
            _installedSnapshots.Push(snapshot);
        }
    }

    [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.AggressiveInlining)]
    void SettleUndrivenInstalledCandidate(CPrCluster host, UnitLegacy unit)
    {
        InstalledVelocity installed=default;
        if(TryGetUndrivenInstalledCandidate(host,unit,ref installed))
            SettleUndrivenInstalled(unit,installed);
    }

    [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.AggressiveInlining)]
    bool TryGetUndrivenInstalledCandidate(CPrCluster host,UnitLegacy unit,ref InstalledVelocity installed)
    {
        if (_intentUnits.Contains(unit) || _fallbackSettled.Contains(unit)
            || !_installed.TryGetValue(unit, out installed)
            || !unit.Alive || unit.Removed || !installed.Order.IsActive) return false;
        bool belongs = host.BucketKey is ValueTuple<MovementGroup, int> key
            ? ReferenceEquals(installed.Order.Group, key.Item1)
                && unit.MoveReqId == key.Item2
            : _independentHostByNode.TryGetValue(host, out IndependentRequestHost solo)
                && ReferenceEquals(solo.Order, installed.Order)
                && solo.Members.Contains(unit);
        return belongs;
    }

    // FUN_6f118cc0→FUN_6f1162a0: request+0x80 bit 0x08(队形)置位返回 0
    // → 不共享限速; 位清零时 FUN_6f1177b0 取请求内最小速度(已抑制
    // 0x200000 的成员不参与)。此前的"置位=共享"是 je/jne 极性误读。
    void BuildSharedSpeedCaps()
    {
        _sharedSpeedCaps.Clear();
        _requestsWithoutSharedSpeed.Clear();
        // FUN_6f1162a0 returns zero for the whole request if any member has
        // record+0x28 bit 0x10000 or 0x200000. FUN_6f118cc0 then passes FLT_MAX to every
        // member instead of calling FUN_6f1177b0 for a partial minimum.
        foreach (CClMember member in _members)
            if (member.UnitLegacy.MoveReqId >= 0
                && (_suppressed.Contains(member.Mover)
                    || member.Mover.Group?.IsSharedPointComplete(member.UnitLegacy) == true))
                _requestsWithoutSharedSpeed.Add(member.UnitLegacy.MoveReqId);
        foreach (CClMember member in _members)
        {
            UnitLegacy unit = member.UnitLegacy;
            if (!unit.Alive || unit.Removed || !member.Mover.IsActive
                || member.Mover.Group?.FormationEnabled != false
                || unit.MoveReqId < 0
                || _requestsWithoutSharedSpeed.Contains(unit.MoveReqId)) continue;
            float speed = MathF.Max(0f, unit.MoveSpeed);
            if (!_sharedSpeedCaps.TryGetValue(unit.MoveReqId, out float current)
                || speed < current)
                _sharedSpeedCaps[unit.MoveReqId] = speed;
        }
    }

    // FUN_6f1189a0 evaluates one member in its request's phase.
    void PlanMemberVelocity(CClMember member)
    {
        UnitLegacy unit = member.UnitLegacy;
        if (!unit.Alive || unit.Removed || !member.Mover.IsActive || !CurrentMovementIntent(member)) return;
        // A restriction may arrive after this tick's intent was collected. Native
        // move deactivation removes the live movement entry; an already
        // collected host intent must not reinstall its velocity at commit.
        if(MovementControlDisabled(unit) || member.Mover.BehaviorSuspended)
        {
            Cancel(unit, member.Mover);
            member.Result=default;
            member.PlanResult=MovementResult.NoOp;
            return;
        }
        Vec2 planTarget = member.Operand;
        float speedCap = _sharedSpeedCaps.GetValueOrDefault(
            unit.MoveReqId, float.PositiveInfinity);
        bool zeroBroadcast = RequestZeroBroadcast(unit, member.Mover);
        Vec2 gateTarget = planTarget;
        EvaluateMember(member, ComputeMemberPlan(member, zeroBroadcast,
            gateTarget, speedCap));
        
        ApplyConsumeGate(member);
    }

    // Include the unit event's control gate and disabled movement ownership.
    // A restriction after collection must not let a stale intent restore motion.
    static bool MovementControlDisabled(UnitLegacy unit) => unit.State.Stunned
        || unit.State.Paused || unit.State.Sleeping || unit.State.Is(StateModType.Phased)
        || unit.TransportUnit != null || unit.Abilities.Move?.IsDisabled == true;

    static bool CurrentMovementIntent(CClMember member) =>
        member.UnitIntentVersion == member.UnitLegacy.Transform.MovementIntentVersion
        && member.MoverIntentVersion == member.Mover.IntentVersion;

    MovementVelocityPlan ComputeMemberPlan(CClMember member, bool zeroBroadcast,
        Vec2 gateTarget, float speedCap)
    {
        UnitLegacy unit = member.UnitLegacy;
        return zeroBroadcast
            ? new(default, CLrPath.NativeContactEnabled
                ? MovementResult.CursorHeld : MovementResult.CursorWaiting)
            : _suppressed.Contains(member.Mover)
            ? NativeMemberTurnGateEnabled
                ? WithSuppressedResult(unit.Transform.PlanNativeMemberInterval(
                    gateTarget, member.Dt, speedCap, InstalledMovementVelocity(unit),
                    unit.Pos, cursorHeld: true))
                : PlanSuppressedMovement(unit, gateTarget, member.Dt)
            : member.StopTranslation
                ? NativeMemberTurnGateEnabled
                    ? unit.Transform.PlanNativeMemberInterval(
                        gateTarget, member.Dt, speedCap,
                        InstalledMovementVelocity(unit),
                        NativePredictedMemberOrigin(unit, member.Dt) ?? unit.Pos,
                        cursorHeld: true)
                    : PlanCursorWaitingMovement(unit, gateTarget, member.Dt)
            : NativeMemberTurnGateEnabled
            ? unit.Transform.PlanNativeMemberInterval(
                gateTarget, member.Dt, speedCap,
                InstalledMovementVelocity(unit),
                NativePredictedMemberOrigin(unit, member.Dt) ?? unit.Pos)
            : unit.Transform.PlanPathingVelocity(
                gateTarget, member.Dt, maxSpeed: speedCap,
                evaluationOrigin: NativePredictedMemberOrigin(unit, member.Dt));
    }

    [StaticField]
    static bool NativeMemberTurnGateEnabled =>
        Transform.NativeMemberExecutionEnabled;

    // Per-member experiment switch; read once like the other pathing toggles.
    [StaticField]
    static readonly bool NativePredictedMemberOriginOverride =
        Environment.GetEnvironmentVariable("OPENWC3_NATIVE_PREDICTED_MEMBER_ORIGIN") == "1";

    // 116ee0 -> 10d790 -> 03ebf0 evaluates the cursor direction at the
    // position predicted by the velocity installed before this request.
    Vec2? NativePredictedMemberOrigin(UnitLegacy unit, float dt)
    {
        if (!NativeMemberTurnGateEnabled
            && !NativePredictedMemberOriginOverride)
            return null;
        float interval = unit.World == null ? dt : MathF.Min(dt, World.TickSeconds);
        interval = unit.Transform.NativeMemberPredictionInterval(interval);
        return NativeMemberVelocityCommit.Settle(unit.Pos,
            InstalledMovementVelocity(unit),
            unit.Transform.NativeMemberReadout(interval));
    }

    static void EvaluateMember(CClMember member, MovementVelocityPlan plan)
    {
        member.Result = plan.Velocity;
        member.PlanResult = plan.Result;
        member.NativeFacingAfterCommit = plan.NativeFacingAfterCommit;
        member.SettlementVelocity = plan.SettlementVelocity;
        member.SettlementPosition = plan.SettlementPosition;
        member.BlockingUnit = plan.BlockingUnit;
        member.Mover.LastPlanSuppressed = plan.Result == MovementResult.Suppressed;

    }

    // FUN_6f118d20: failed solo/group request broadcasts zero velocity and
    // releases every member route's quota seat, including waiting members.
    bool SoloZeroBroadcast(UnitLegacy unit) => ConsumeGatedVelocity
        && unit != null
        && _independentHostOfUnit.TryGetValue(unit, out IndependentRequestHost host)
        && host != null && !host.RefreshSucceeded;

    bool RequestZeroBroadcast(UnitLegacy unit, MovementExecution mover) => SoloZeroBroadcast(unit)
        || (ConsumeGatedVelocity && mover.Group?.SharedMovementRefreshFailed(unit) == true);

    void ApplyConsumeGate(CClMember member)
    {
        UnitLegacy unit = member.UnitLegacy;
        if (!RequestZeroBroadcast(unit, member.Mover)) return;
        member.Mover.DebugCursor?.ReleaseSearchQuota();
        if (member.PlanResult != MovementResult.Moved) return;
        member.Result = default;
        ConsumeGateZeroBroadcasts++;
    }

    // FUN_6f1188a0 consumes each request host in chain order.
    void CommitPerRequest(bool final)
    {
        
        SelectSuppressedMembers(_members, _suppressed);
        BuildSharedSpeedCaps();
        _perRequestBuckets.Clear();
        _perRequestOrder.Clear();
        _soloCommitByRequestHost.Clear();
        foreach (CPrCluster host in _groupRequestHosts.Values)
            host.Members.Clear();
        
        
        foreach (CClMember member in _members)
        {
            if (!member.Mover.IsActive) continue;
            UnitLegacy unit = member.UnitLegacy;
            MovementGroup group = member.Mover.Group;
            SettlementKey key;
            List<UnitLegacy> filterScope;
            if (group != null && unit.MoveReqId >= 0)
            {
                key = new(group, unit.MoveReqId, null, 0, 0, default);
                filterScope = null;
            }
            else
            {
                (int CellX, int CellY, MovementType Mt) indep =
                    (unit.MoveReqCellX, unit.MoveReqCellY, unit.MovementType);
                key = SoloNoMerge
                    ? new(null, 0, unit, 0, 0, default)
                    : new(null, 0, null, indep.CellX, indep.CellY, indep.Mt);
                filterScope = SoloNoMerge ? null : IndependentFilterScope(indep);
            }
            if (!_perRequestBuckets.TryGetValue(key, out CPrCluster cluster))
            {
                if (group != null && unit.MoveReqId >= 0)
                {
                    // Orders created during this world tick may arrive after
                    // the frame's existing host snapshot.
                    RegisterGroupedOrder(group, unit.MoveReqId, member.Mover);
                    cluster = _groupRequestHosts[(group, unit.MoveReqId)];
                }
                else
                {
                    int poolCount = _settlementBucketPool?.Count ?? 0;
                    if (poolCount != 0)
                    {
                        cluster = _settlementBucketPool[poolCount - 1];
                        _settlementBucketPool.RemoveAt(poolCount - 1);
                    }
                    else
                        cluster = new CPrCluster(_world)
                        { _transientSettlementBucket = true };
                    cluster.BucketKey = SoloNoMerge ? unit
                        : (unit.MoveReqCellX, unit.MoveReqCellY, unit.MovementType);
                    cluster.FilterScope = filterScope;
                    // Keep the transient settlement bucket separate from the
                    // request host. 115f90/118fd0 already linked that host
                    // at order creation; 1071d0 visits that persistent chain.
                    // Linking this bucket at intent-collection time would put
                    // later World.Units entries ahead of a fresh command.
                    if (SoloNoMerge
                        && _independentHostOfUnit.TryGetValue(unit,
                            out IndependentRequestHost soloHost)
                        && ReferenceEquals(soloHost.Order, member.Mover)
                        && soloHost.Node != null)
                        _soloCommitByRequestHost[soloHost.Node] = cluster;
                    else
                        cluster.LinkInto(this);
                }
                _perRequestBuckets[key] = cluster;
                _perRequestOrder.Add(cluster);
            }
            cluster.Members.Add(member);
        }
        

        // 1071d0 starts at world+0x3b8 and follows node+0x8. Existing
        // request hosts retain their position; newly issued hosts are at
        // the head. UnitLegacy/intent enumeration is a different order.
        
        _activeRequestBuckets.Clear();
        CPrCluster singleBucket = _perRequestOrder.Count == 1 ? _perRequestOrder[0] : null;
        if (singleBucket == null)
            foreach (CPrCluster cluster in _perRequestOrder)
                _activeRequestBuckets.Add(cluster);
        _perRequestOrder.Clear();
        if (singleBucket != null || _activeRequestBuckets.Count == 1)
        {
            // 单桶快路径: 全链遍历的结果只可能是 [桶] (桶在链上) 或 [] (已摘链)。
            // 直接按链上标志判定, 与遍历输出逐语义一致, 免 O(链长) 扫描。
            CPrCluster only = singleBucket;
            if (only == null)
                foreach (CPrCluster cluster in _activeRequestBuckets) only = cluster;
            bool findable = only.Prev != null || only.Next != null;
            if (!findable && _soloCommitByRequestHost.Count == 1)
                foreach (var pair in _soloCommitByRequestHost)
                    if (ReferenceEquals(pair.Value, only))
                    {
                        CPrCluster hostNode = pair.Key;
                        findable = hostNode.Prev != null || hostNode.Next != null;
                    }
            if (findable) _perRequestOrder.Add(only);
        }
        else
        {
            for (CPrCluster node = Next; node != null; node = node.Next)
            {
                if (_activeRequestBuckets.Contains(node))
                    _perRequestOrder.Add(node);
                else if (_soloCommitByRequestHost.TryGetValue(node,
                    out CPrCluster soloCommit))
                    _perRequestOrder.Add(soloCommit);
            }
        }
        _activeRequestBuckets.Clear();
        _soloCommitByRequestHost.Clear();
        
        

        // FUN_6f1071d0 runs 11a940 over grouped clusters before 1188a0
        // consumes any request. The value comes from mover+0x90, not from
        // the member's newly planned velocity vector.
        if (_groups.Count != 0)
            foreach (CPrCluster cluster in _perRequestOrder)
            {
                if (cluster.Group == null) continue;
                foreach (CClMember member in cluster.Members)
                    cluster.Group.AccumulateMax(
                        MathF.Max(member.UnitLegacy.CollisionSize, 1f) / 32f);
            }

        // Compatibility fallback for active installed entries without an intent.
        // EP71 now explicitly submits cursor waits; the other missing-intent
        // paths still need native lifecycle tracing before this can be removed.
        for (int index = 0; final && index < _installedOrder.Count; index++)
        {
            UnitLegacy unit = _installedOrder[index];
            if (_intentUnits.Contains(unit) || _fallbackSettled.Contains(unit)) continue;
            if (!_installed.TryGetValue(unit, out InstalledVelocity installed)) continue;
            if (!unit.Alive || unit.Removed || !installed.Order.IsActive) continue;
            SettleUndrivenInstalled(unit, installed);
        }
        foreach (CPrCluster cluster in _perRequestOrder)
        {
            LastCommittedRequestUnitIds.Add(cluster.Members[0].UnitLegacy.SimulationId);
            // FUN_6f1189a0: 本请求全成员方向求值 (共享当前 Presence 快照)。
            foreach (CClMember member in cluster.Members)
            {
                UnitLegacy unit = member.UnitLegacy;
                if (!unit.Alive || unit.Removed || !member.Mover.IsActive) continue;
                PlanMemberVelocity(member);
            }
            // 豁免位在方向求值完成后、提交前清除 (原生时序)。
            if (cluster.FilterScope != null) Unfilter(cluster.FilterScope);
            else
                foreach (CClMember member in cluster.Members)
                    UnfilterMember(member.UnitLegacy);
            // FUN_6f118cc0: 逐成员提交, 每提交一个即时结算 + 刷 Presence。
            foreach (CClMember member in cluster.Members)
            {
                UnitLegacy unit = member.UnitLegacy;
                if (!unit.Alive || unit.Removed || !member.Mover.IsActive || !CurrentMovementIntent(member)) continue;
                if (MovementControlDisabled(unit) || member.Mover.BehaviorSuspended)
                {
                    Cancel(unit, member.Mover);
                    continue;
                }
                if (member.PlanResult != MovementResult.Moved)
                {
                    // EP70: 11c570 -> 10bf30 settles the old interval even
                    // when the requested speed is zero, before clearing it.
                    if (_installed.TryGetValue(unit, out InstalledVelocity stopping))
                    {
                        Vec2 stopStart = unit.Pos;
                        Vec2 stopVelocity = member.SettlementVelocity ?? stopping.Velocity;
                        MovementResult stopSettle = member.SettlementPosition is Vec2 stopPosition
                            ? unit.Transform.SettlePathingPosition(stopPosition)
                            : unit.Transform.SettlePathingVelocity(stopVelocity, member.Dt);
                        ReportSettlement(unit, stopping.Order, stopping.Target,
                            member.Dt, stopVelocity, stopSettle, stopStart);
                    }
                    if (member.NativeFacingAfterCommit is float heldFacing)
                        unit.Transform.CommitNativeMemberFacing(heldFacing);
                    Cancel(unit, member.Mover);
                    member.Mover.CommitMovement(unit, member.Operand,
                        member.PlanResult, _tick, member.BlockingUnit);
                    continue;
                }
                // Each native event settles its old interval before installing
                // velocity. A .05s host sample can contain two such events;
                // use their integrated displacement, not the final velocity.
                Vec2 previousVelocity = member.SettlementVelocity ?? (_installed.TryGetValue(unit,
                    out InstalledVelocity installed) ? installed.Velocity : default);
                Vec2 movementStart = unit.Pos;
                MovementResult settle = member.SettlementPosition is Vec2 settlementPosition
                    ? unit.Transform.SettlePathingPosition(settlementPosition)
                    : unit.Transform.SettlePathingVelocity(previousVelocity, member.Dt);
                if (member.NativeFacingAfterCommit is float facing)
                    unit.Transform.CommitNativeMemberFacing(facing);
                SettleAndCommit(unit, member.Mover, member.Operand, member.Dt,
                    previousVelocity, member.Result, settle, movementStart);
            }
            if (cluster.Group == null) cluster.Unlink();
            if (cluster._transientSettlementBucket)
            {
                cluster._members.Clear();
                cluster.BucketKey = null;
                cluster.FilterScope = null;
                (_settlementBucketPool ??= new()).Add(cluster);
            }
        }
        for (int index = _installedOrder.Count - 1; final && index >= 0; index--)
        {
            UnitLegacy unit = _installedOrder[index];
            if (_renewed.Contains(unit)) continue;
            RemoveInstalledOwner(unit,_installed[unit].Order);
            _installed.Remove(unit);
            _installedOrder.RemoveAt(index);
            unit.MovingPresenceFilteredForPlanning = false;
        }
        if (final) ClearPresencePlanningFilters();
        _members.Clear();
        _perRequestBuckets.Clear();
        _perRequestOrder.Clear();
        
    }

    void SettleUndrivenInstalled(UnitLegacy unit, InstalledVelocity installed)
    {
        if (MovementControlDisabled(unit) || installed.Order.BehaviorSuspended)
        {
            Cancel(unit, installed.Order);
            return;
        }
        bool failedRequest = RequestZeroBroadcast(unit, installed.Order);
        if (failedRequest)
        {
            installed.Order.DebugCursor?.ReleaseSearchQuota();
            ConsumeGateZeroBroadcasts++;
        }
        Vec2 movementStart = unit.Pos;
        MovementResult settle = unit.Transform.SettlePathingVelocity(
            installed.Velocity, _world?.InMovementEvent == true ? _world.MovementEventDelta : installed.Dt);
        SettleAndCommit(unit, installed.Order, installed.Target,
            _world?.InMovementEvent == true ? _world.MovementEventDelta : installed.Dt,
            installed.Velocity, failedRequest ? default : installed.Velocity,
            settle, movementStart);
        _fallbackSettled.Add(unit);
    }

    // FUN_6f10cb20 -> FUN_6f10d7e0: 结算本帧速度并提交; settle 被拒 = 速度归零,
    // 单位立即成为"不移动目标"。供逐请求桶与"无 intent 已装速度"补结算共用。
    // settleVelocity = 本帧实际位移所用速度(上一帧装的), installVelocity = 本帧末
    // 安装的新速度。原生 FUN_6f10bf30 正是这个两步序; 两者在"无变向"时相同。
    void SettleAndCommit(UnitLegacy unit, MovementExecution order, Vec2 target, float dt,
        Vec2 settleVelocity, Vec2 installVelocity,
        MovementResult settle, Vec2 movementStart)
    {
        ReportSettlement(unit, order, target, dt, settleVelocity, settle, movementStart);
        // 10bf30 calls 10ce30 even when integrating zero old velocity (EP69).
        if (settle is MovementResult.Moved or MovementResult.NoOp)
        {
            Install(unit, order, target, installVelocity, dt);
            _renewed.Add(unit);
        }
        else
        {
            Cancel(unit, order);
        }
    }

    void ReportSettlement(UnitLegacy unit, MovementExecution order, Vec2 target, float dt,
        Vec2 settleVelocity, MovementResult settle, Vec2 movementStart)
    {
        unit.MovingPresenceFilteredForPlanning = settle == MovementResult.Moved;
        UnitLegacy blocker = settle == MovementResult.UnitBlocked
            ? unit.World?.CollisionState()?.BlockingUnitAlong(unit, movementStart,
                movementStart + settleVelocity * dt,
                unit.CollisionSize) : null;
        order.CommitMovement(unit, target, settle, _tick, blocker);
    }

    void Unfilter(List<UnitLegacy> units)
    {
        foreach (UnitLegacy unit in units)
            UnfilterMember(unit);
    }

    void UnfilterMember(UnitLegacy unit)
    {
        if (unit != null && _presenceFiltered.Remove(unit))
            unit.RequestPresenceFilteredForPlanning = false;
    }

    // 独立点订单桶的过滤范围 = 该 (目标格, 移动类型) 下全部 12 上限子请求的成员
    // (含持单静止者 —— 它们正是堵住通道的那批)。
    List<UnitLegacy> IndependentFilterScope(
        (int CellX, int CellY, MovementType Mt) key)
    {
        if (!_independentRequests.TryGetValue(key, out List<List<UnitLegacy>> requests))
            return null;
        List<UnitLegacy> units = new();
        for (int index = 0; index < requests.Count; index++)
            units.AddRange(requests[index]);
        return units;
    }

    // EP71: 11cfd0 zeros translation on a nonzero cursor result, but still
    // updates heading. Waiting is not a collision or an exhausted retry.
    static MovementVelocityPlan PlanCursorWaitingMovement(UnitLegacy unit, Vec2 target, float dt)
    {
        unit.Transform.TurnToward(target, dt);
        return new(default, CLrPath.NativeContactEnabled
            ? MovementResult.CursorHeld : MovementResult.CursorWaiting);
    }

    internal static MovementVelocityPlan PlanSuppressedMovement(
        UnitLegacy unit,Vec2 target,float dt)
    {
        // Game.dll FUN_6f11c4e0 still runs FUN_6f11b060/FUN_6f11cfd0 for an
        // entry carrying 0x200000. CAbilityMove already performs the shared
        // member-arrival test before enqueueing this intent; preserve the
        // remaining native effect here: turn toward the evaluated waypoint,
        // submit zero velocity, and do not advance the member CLrPath.
        unit?.Transform.TurnToward(target,dt);
        return new(default,MovementResult.Suppressed);
    }

    void Install(UnitLegacy unit, MovementExecution order, Vec2 target, Vec2 velocity, float dt)
    {
        object owner=(object)order.Group??order;
        if (!_installed.TryGetValue(unit,out var previous))
        {
            _installedOrder.Add(unit);
            _installedOrdinals[unit]=++_nextInstalledOrdinal;
            AddInstalledOwner(unit,owner);
        }
        else if(!ReferenceEquals((object)previous.Order.Group??previous.Order,owner))
        {
            RemoveInstalledOwner(unit,previous.Order,removeOrdinal:false);
            AddInstalledOwner(unit,owner);
        }
        _installed[unit] = new InstalledVelocity(order, target, velocity, dt);
        unit.MovingPresenceFilteredForPlanning = velocity.Length > 0.0001f;
    }

    // 65c480 -> 655ee0/6568b0 emits d0144; CAbilityMove's
    // 5e02f0 -> 5e2c20 -> 67d100 stops the mover even with no active task.
    // An installed execution may no longer belong to the public order head.
    // End that execution too, so its registered request cannot restart on revive.
    internal void RetireUnitOnDeath(UnitLegacy unit)
    {
        if (_installed.TryGetValue(unit, out InstalledVelocity installed))
            COrderDispatch.OnEnd(installed.Order, unit, true);
        // An executor killed before its first velocity commit is not reachable
        // through _installed, but its solo request is still linked. If death and
        // revival happen in one tick, the dead-frame prune (PruneEndedSoloOrders)
        // never sees it, so the preserved request drives the revived unit at move
        // speed toward the old destination. End every registered solo executor
        // for this unit, not only the one with an installed velocity.
        var soloOrders = _independentHostByOrderStorage;
        if (soloOrders != null && soloOrders.Count != 0)
        {
            List<MovementExecution> stale = null;
            foreach (var pair in soloOrders)
                if (ReferenceEquals(pair.Key.UnitLegacy, unit) && pair.Key.Order.IsActive)
                    (stale ??= new()).Add(pair.Key.Order);
            if (stale != null)
                foreach (MovementExecution order in stale)
                    COrderDispatch.OnEnd(order, unit, true);
        }
        Cancel(unit, null);
        unit.Transform.SyncNativeMemberClock();
    }

    public void Cancel(UnitLegacy unit, MovementExecution order)
    {
        if (unit == null) return;
        // Cancellation also retires collected intents, even before a velocity
        // exists. A same-frame resume may enqueue fresh work, never revive it.
        if (order == null)
        {
            unit.Transform.MovementIntentVersion++;
            unit.MovingPresenceFilteredForPlanning = false;
        }
        else order.IntentVersion++;
        if (!_installed.TryGetValue(unit, out InstalledVelocity installed)
            || order != null && !ReferenceEquals(installed.Order, order)) return;
        RemoveInstalledOwner(unit,installed.Order);
        _installed.Remove(unit);
        _installedOrder.Remove(unit);
        unit.MovingPresenceFilteredForPlanning = false;
    }

    void AddInstalledOwner(UnitLegacy unit,object owner)
    {
        if(!_installedByOwner.TryGetValue(owner,out var units))
        {
            units=_installedOwnerLists.Count!=0?_installedOwnerLists.Pop():new();
            _installedByOwner.Add(owner,units);
        }
        long ordinal=_installedOrdinals[unit];
        int index=units.Count;
        while(index>0&&_installedOrdinals[units[index-1]]>ordinal)index--;
        units.Insert(index,unit);
    }

    void RemoveInstalledOwner(UnitLegacy unit,MovementExecution order,bool removeOrdinal=true)
    {
        object owner=(object)order.Group??order;
        if(_installedByOwner.TryGetValue(owner,out var units))
        {
            units.Remove(unit);
            if(units.Count==0){_installedByOwner.Remove(owner);_installedOwnerLists.Push(units);}
        }
        if(removeOrdinal)_installedOrdinals.Remove(unit);
    }

    void ClearPresencePlanningFilters()
    {
        foreach (UnitLegacy unit in _presenceFiltered)
            if (unit != null) unit.RequestPresenceFilteredForPlanning = false;
        _presenceFiltered.Clear();
    }

    // 旧目标格归并兼容路径；默认单成员路径不调用本函数。
    //
    // 成员资格必须来自**持单状态**而不是"本帧算出方向": 原生 CMoveReq 的 entry
    // 在 addMain (FUN_6f115d70) 注册时就确定, FUN_6f1189a0 枚举的是成员表,
    // 与本帧是否得到正速度无关。本作 CAbilityMove 只在 CursorState.Stepping/
    // Rerouted 才 Enqueue, 处于 Suspended/Refining 的单位不会出现, 若只扫
    // _members 就会漏掉"正是堵住通道的那批静止单位"。
    // CMoveReq.CreateReq 对 FUN_6f5dd3d0 用的也是同一条世界枚举判据。
    void GroupIndependentRequests()
    {
        _independentRequests.Clear();
        _independentRequestLists.Clear();
        if (_world != null)
        {
            IReadOnlyList<UnitLegacy> units = _world.Units;
            for (int index = 0; index < units.Count; index++)
                ConsiderIndependentRequest(units[index]);
        }
        else
        {
            for (int index = 0; index < _members.Count; index++)
                ConsiderIndependentRequest(_members[index].UnitLegacy);
        }
        // EP149/EP143 回流（2026-09-22 转正）: native 收人键 = 句柄对身份段 + 点段
        // 浮点精确等值 ⇒ 独立点命令**永不合簇**（各自单成员簇, 6f5dd3d0 字节）。
        // 跨单位 Presence 豁免是"同桶互穿"的制度性根源（移动中重叠/女神像堆叠）,
        // 已删除 —— 独立单位互为硬阻挡者（6f0f5230 异簇占位门）。
        IndependentRequestGroupCount += _independentRequestLists.Count;
    }

    // 刀1: 独立点订单不合桶不豁免（EP149 单成员簇语义）。
    // 转正（2026-09-22）: 默认 ON，OPENWC3_SOLO_NO_MERGE=0 可回退桶豁免模型。
    [StaticField]
    internal static readonly bool SoloNoMerge =
        Environment.GetEnvironmentVariable("OPENWC3_SOLO_NO_MERGE") != "0";

    void ConsiderIndependentRequest(UnitLegacy unit)
    {
        if (unit == null || !unit.Alive || unit.Removed) return;
        if (unit.MoveReqId >= 0 || unit.RequestPresenceFilteredForPlanning) return;
        if (unit.MoveReqCellX < 0 || unit.MoveReqCellY < 0) return;
        MovementExecution mover = MoveReqPolicy.MoverOf(unit);
        if (mover == null || !mover.IsActive || _suppressed.Contains(mover)) return;
        var key = (unit.MoveReqCellX, unit.MoveReqCellY, unit.MovementType);
        if (!_independentRequests.TryGetValue(key, out List<List<UnitLegacy>> requests))
        {
            requests = new List<List<UnitLegacy>>();
            _independentRequests[key] = requests;
        }
        // 独立点订单没有相同的请求句柄对，默认各建一个单成员簇。旧目标格归并
        // 仅供显式兼容开关回退；满 12 时旧分支另起请求而非丢弃成员。
        List<UnitLegacy> members = !SoloNoMerge && requests.Count > 0 ? requests[^1] : null;
        if (members == null || members.Count >= NativeRequestMemberCap)
        {
            members = new List<UnitLegacy>();
            requests.Add(members);
            _independentRequestLists.Add(members);
        }
        members.Add(unit);
    }

    void SelectSuppressedMembers(IReadOnlyList<CClMember> members,
        HashSet<MovementExecution> result)
    {
        result.Clear();
        if (members.Count == 0) return;
        var preparedByRequest = _preparedSuppression;
        preparedByRequest.Clear();
        bool allPrepared = true;
        for (int index = 0; index < members.Count; index++)
        {
            CClMember member = members[index];
            MovementGroup group = member.Mover.Group;
            int requestId = member.UnitLegacy.MoveReqId;
            if (requestId < 0 || group == null
                || !preparedByRequest.TryAdd((group, requestId), null)) continue;
            if (group.TryGetPreparedSuppressed(requestId,
                    member.UnitLegacy.World?.MovementTick ?? 0, out IReadOnlySet<UnitLegacy> prepared))
                preparedByRequest[(group, requestId)] = prepared;
            else
                allPrepared = false;
        }
        if (allPrepared)
        {
            if (preparedByRequest.Count == 0) return;
            // 1189a0 applies each request's prepared flags to its own members.
            // Scan the batch once, not once per request. This set is consumed
            // only through Contains; its insertion order does not drive commits.
            for (int index = 0; index < members.Count; index++)
            {
                CClMember member = members[index];
                MovementGroup group = member.Mover.Group;
                int requestId = member.UnitLegacy.MoveReqId;
                if (requestId >= 0 && group != null
                    && preparedByRequest.TryGetValue((group, requestId), out var prepared)
                    && prepared.Count != 0 && member.Mover.IsActive
                    && prepared.Contains(member.UnitLegacy))
                    result.Add(member.Mover);
            }
            // Scratch lookups never retain a previous tick's prepared sets.
            preparedByRequest.Clear();
            return;
        }
        preparedByRequest.Clear();
        foreach (IGrouping<(MovementGroup Group, int RequestId), CClMember> request
            in members
                .Where(member => member.UnitLegacy.MoveReqId >= 0 && member.Mover.Group != null)
                .GroupBy(member => (member.Mover.Group, member.UnitLegacy.MoveReqId)))
        {
            CClMember[] requestMembers = request.ToArray();
            if (request.Key.Group.TryGetPreparedSuppressed(request.Key.RequestId,
                    requestMembers[0].UnitLegacy.World?.MovementTick ?? 0,
                    out IReadOnlySet<UnitLegacy> prepared))
            {
                AddPreparedSuppression(requestMembers, request.Key.Group,
                    request.Key.RequestId, prepared, result);
                continue;
            }
            if (requestMembers.Length <= 1
                || !request.Key.Group.CanSelectSuppressed(request.Key.RequestId)
                || !request.Key.Group.TryGetRequestDirection(
                    requestMembers[0].UnitLegacy, out Vec2 direction)) continue;
            var candidates = requestMembers.Select(member => new SuppressionCandidate(
                member.UnitLegacy, member.UnitLegacy.Pos, member.UnitLegacy.CollisionSize,
                member.UnitLegacy.FormationRank)).ToArray();
            AddPreparedSuppression(requestMembers, request.Key.Group,
                request.Key.RequestId, SelectSuppressed(candidates, direction), result);
        }
    }

    static void AddPreparedSuppression(IReadOnlyList<CClMember> members,
        MovementGroup group,int requestId,IReadOnlySet<UnitLegacy> prepared,
        HashSet<MovementExecution> result)
    {
        if (prepared.Count == 0) return;
        // Prepared bits belong to this request's movement entries. A member
        // can switch to a solo chase after preparation but before commit;
        // never carry its old bit over to the replacement movement behavior.
        for(int index=0;index<members.Count;index++)
        {
            CClMember member=members[index];
            if(member.Mover.IsActive&&ReferenceEquals(member.Mover.Group,group)
                &&member.UnitLegacy.MoveReqId==requestId&&prepared.Contains(member.UnitLegacy))
                result.Add(member.Mover);
        }
    }

    // Game.dll FUN_6f117a40/FUN_6f11a720. The request direction is established
    // from the initial member centroid to the shared target (FUN_6f116640 ->
    // FUN_6f11a030). Each collision circle becomes a half-open interval on that
    // axis with the exact native +1.0 expansion.
    internal static HashSet<UnitLegacy> SelectSuppressed(
        IReadOnlyList<SuppressionCandidate> candidates, Vec2 direction)
    {
        var suppressed = new HashSet<UnitLegacy>();
        SelectSuppressedInto(candidates, direction, suppressed);
        return suppressed;
    }

    public static void SelectSuppressedInto(
        IReadOnlyList<SuppressionCandidate> candidates, Vec2 direction,
        HashSet<UnitLegacy> suppressed)
    {
        suppressed.Clear();
        if (candidates == null || candidates.Count <= 1) return;
        Vec2 axis = direction.Normalized;
        if (axis.Length <= 0f) axis = new Vec2(1f, 0f);
        ProjectionEntry[] entries = System.Buffers.ArrayPool<ProjectionEntry>.Shared.Rent(
            candidates.Count);
        for (int index = 0; index < candidates.Count; index++)
        {
            SuppressionCandidate candidate = candidates[index];
            float projection = candidate.Position.X * axis.X
                + candidate.Position.Y * axis.Y;
            float extent = MathF.Max(0f, candidate.Radius) + 1f;
            entries[index] = new ProjectionEntry(
                candidate, projection - extent, projection + extent);
        }

        // Native selection sort repeatedly moves the strictly smallest first
        // endpoint to the tail, producing descending first-endpoint order.
        for (int tail = candidates.Count - 1; tail > 0; tail--)
        {
            int minimum = tail;
            float value = entries[tail].First;
            for (int index = tail - 1; index >= 0; index--)
            {
                if (!(entries[index].First < value)) continue;
                value = entries[index].First;
                minimum = index;
            }
            if (minimum == tail) continue;
            (entries[minimum], entries[tail]) = (entries[tail], entries[minimum]);
        }

        int minimumRank = 0x10;
        for (int current = candidates.Count - 1; current >= 0; current--)
        {
            ProjectionEntry entry = entries[current];
            int rank = entry.Candidate.FormationRank & 0xf;
            if (rank > minimumRank)
            {
                suppressed.Add(entry.Candidate.UnitLegacy);
                continue;
            }
            minimumRank = rank;
            for (int prior = current - 1;
                 prior >= 0 && entry.Second > entries[prior].First;
                 prior--)
            {
                int priorRank = entries[prior].Candidate.FormationRank & 0xf;
                if (priorRank < rank)
                {
                    suppressed.Add(entry.Candidate.UnitLegacy);
                    break;
                }
            }
        }
        System.Buffers.ArrayPool<ProjectionEntry>.Shared.Return(entries);
    }
}
