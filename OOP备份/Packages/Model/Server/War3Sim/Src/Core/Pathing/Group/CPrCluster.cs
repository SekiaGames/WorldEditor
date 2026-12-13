using System;
using System.Collections.Generic;
using System.Linq;
namespace ET.OpenWC3.Pathing;



[EnableClass]
public sealed class CPrCluster
{
    static MovementVelocityPlan WithSuppressedResult(MovementVelocityPlan plan) =>
        new(plan.Velocity, MovementResult.Suppressed, plan.BlockingUnit,
            plan.NativeFacingAfterCommit, plan.SettlementVelocity, plan.SettlementPosition);

    // ---- 链节点基类 (EP14 §3 P2) ----
    public CPrCluster Prev { get; private set; }
    public CPrCluster Next { get; private set; }
    public int PoolIndex { get; set; } = -1;
    public int Serial { get; set; } = -1;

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
    EntityRef<War3CPrClusterGroup> _group;
    internal War3CPrClusterGroup GroupCluster() => _group.Entity;

    public void SetGroup(War3CPrClusterGroup group)
    {
        War3CPrClusterGroup current = _group.Entity;
        if (current != null) current.RefCount--;
        if (group != null) group.RefCount++;
        _group = group;
    }

    // ---- 逐帧计数 (EP14 §3 P9) ----
    public int FrameCount { get; private set; }

    struct ClusterStorage
    {
        public List<EntityRef<War3CClMember>> MemberRecords;
        public HashSet<UnitLegacy> PresenceFiltered;
        public Dictionary<UnitLegacy, InstalledVelocity> Installed;
        public List<UnitLegacy> InstalledOrder;
        public Dictionary<object,List<UnitLegacy>> InstalledByOwner;
        public Dictionary<UnitLegacy,long> InstalledOrdinals;
        public Stack<List<UnitLegacy>> InstalledOwnerLists;
        public Dictionary<int, float> SharedSpeedCaps;
        public HashSet<int> RequestsWithoutSharedSpeed;
        public HashSet<MovementExecution> Suppressed;
        public Dictionary<CPrCluster, CPrCluster> SoloCommitByRequestHost;
        public HashSet<UnitLegacy> Renewed;
        public HashSet<UnitLegacy> FallbackSettled;
        public Dictionary<(MovementGroup Group, int RequestId), IReadOnlySet<UnitLegacy>> PreparedSuppression;
        public Dictionary<(int CellX, int CellY, MovementType Mt), List<List<UnitLegacy>>> IndependentRequests;
        public List<List<UnitLegacy>> IndependentRequestLists;
        public Stack<List<EntityRef<War3CClMember>>> CommitMemberLists;
        public Stack<List<UnitLegacy>> InstalledSnapshots;
        public Dictionary<SettlementKey, CPrCluster> PerRequestBuckets;
        public List<CPrCluster> PerRequestOrder;
        public HashSet<CPrCluster> ActiveRequestBuckets;
        public Dictionary<(MovementGroup Group, int RequestId), CPrCluster> GroupRequestHosts;
        public Dictionary<(MovementGroup Group, int RequestId), HashSet<MovementExecution>> GroupRequestOrders;
        public HashSet<UnitLegacy> IntentUnits;
        public Dictionary<MovementGroup, EntityRef<War3CPrClusterGroup>> Groups;
        public List<MovementGroup> GroupScratch;
        public Dictionary<(int CellX, int CellY, MovementType Mt), List<EntityRef<War3IndependentRequestHost>>> IndependentHosts;
        public List<EntityRef<War3IndependentRequestHost>> IndependentHostOrder;
        public Dictionary<CPrCluster, EntityRef<War3IndependentRequestHost>> IndependentHostByNode;
        public Dictionary<UnitLegacy, EntityRef<War3IndependentRequestHost>> IndependentHostOfUnit;
        public Dictionary<(UnitLegacy UnitLegacy, MovementExecution Order), EntityRef<War3IndependentRequestHost>> IndependentHostByOrder;
        public List<(int CellX, int CellY, MovementType Mt)> HostKeyScratch;
        public List<(int CellX, int CellY, MovementType Mt)> HostStaleScratch;
        public List<CPrCluster> SettlementBucketPool;
    }
    ClusterStorage _storage;
    struct ClusterState
    {
        public int MemberRecordCursor;
        public int Tick;
        public bool TransientSettlementBucket;
        public List<int> LastCommittedRequestUnitIds;
        public List<int> LastDrivenSoloHostUnitIds;
        public int IndependentHostSerial;
        public int RequestChainDepth;
        public List<MovementExecution> MovementRetired;
        public bool MemberRecordsDirty;
    }
    ClusterState _state;

    List<EntityRef<War3CClMember>> _memberRecords => _storage.MemberRecords ??= new();
    List<EntityRef<War3CClMember>> _members = new();
    internal List<EntityRef<War3CClMember>> Members => _members;
    internal const int NativeMemberCapacity = 12;

    // ---- 本层簿记 (原生无对应偏移) ----
    // Leaf request nodes only use members/linkage. Allocate root bookkeeping on demand.
    internal object BucketKey;          // 请求桶键
    internal List<UnitLegacy> FilterScope;    // 独立点请求的 Presence 过滤范围

    HashSet<UnitLegacy> _presenceFiltered => _storage.PresenceFiltered ??= new();
    Dictionary<UnitLegacy, InstalledVelocity> Installed => _storage.Installed ??= new();
    List<UnitLegacy> InstalledOrder => _storage.InstalledOrder ??= new();
    // 118cc0 traverses the current request, not every installed mover. Group
    // identity is immutable on CAbilityMove; MoveReqId remains a live filter.
    Dictionary<object,List<UnitLegacy>> _installedByOwner => _storage.InstalledByOwner??=new();
    Dictionary<UnitLegacy,long> InstalledOrdinals => _storage.InstalledOrdinals??=new();
    Stack<List<UnitLegacy>> _installedOwnerLists => _storage.InstalledOwnerLists??=new();
    long _nextInstalledOrdinal;
    Dictionary<int, float> SharedSpeedCaps => _storage.SharedSpeedCaps ??= new();
    HashSet<int> _requestsWithoutSharedSpeed => _storage.RequestsWithoutSharedSpeed ??= new();
    HashSet<MovementExecution> _suppressed => _storage.Suppressed ??= new();
    Dictionary<CPrCluster, CPrCluster> SoloCommitByRequestHost => _storage.SoloCommitByRequestHost ??= new();
    HashSet<UnitLegacy> _renewed => _storage.Renewed ??= new();
    HashSet<UnitLegacy> _fallbackSettled => _storage.FallbackSettled ??= new();
    Dictionary<(MovementGroup Group, int RequestId), IReadOnlySet<UnitLegacy>> _preparedSuppression
        => _storage.PreparedSuppression ??= new();
    Dictionary<(int CellX, int CellY, MovementType Mt), List<List<UnitLegacy>>> _independentRequests => _storage.IndependentRequests ??= new();
    List<List<UnitLegacy>> _independentRequestLists => _storage.IndependentRequestLists ??= new();
    readonly World _world;
    // Settlement buckets are adapters, not the persistent 1071d0 request hosts.
    // Reuse them only after unlinking and clearing their member references.
    Stack<List<EntityRef<War3CClMember>>> _commitMemberLists => _storage.CommitMemberLists ??= new();
    Stack<List<UnitLegacy>> _installedSnapshots => _storage.InstalledSnapshots ??= new();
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
    internal int InstalledVelocityCount => Installed.Count;
    internal bool HasInstalledVelocity(UnitLegacy unit) =>
        unit != null && Installed.ContainsKey(unit);

    internal Vec2 InstalledMovementVelocity(UnitLegacy unit) =>
        unit != null && Installed.TryGetValue(unit, out var installed)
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
        unit != null && Installed.TryGetValue(unit, out var installed)
            && installed.Order.IsActive ? installed.Order : null;

    // 11c9f0 resolves the candidate's existing request before 5dd3d0
    // compares its command point and +38 capacity. Final member offsets
    // and world-wide same-destination counts are different quantities.
    public bool TryGetNearbyRequest(UnitLegacy unit,out Vec2 point,out int count)
    {
        if(TryHostOfUnit(unit,out var solo)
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

    Dictionary<SettlementKey, CPrCluster> PerRequestBuckets => _storage.PerRequestBuckets ??= new();
    List<CPrCluster> PerRequestOrder => _storage.PerRequestOrder ??= new();
    HashSet<CPrCluster> _activeRequestBuckets => _storage.ActiveRequestBuckets ??= new();
    internal List<int> LastCommittedRequestUnitIds => _state.LastCommittedRequestUnitIds ??= new();
    internal List<int> LastDrivenSoloHostUnitIds => _state.LastDrivenSoloHostUnitIds ??= new();
    Dictionary<(MovementGroup Group, int RequestId), CPrCluster> GroupRequestHosts => _storage.GroupRequestHosts ??= new();
    Dictionary<(MovementGroup Group, int RequestId), HashSet<MovementExecution>> _groupRequestOrders => _storage.GroupRequestOrders ??= new();
    HashSet<UnitLegacy> _intentUnits => _storage.IntentUnits ??= new();
    Dictionary<MovementGroup, EntityRef<War3CPrClusterGroup>> _groups => _storage.Groups ??= new();
    List<MovementGroup> GroupScratch => _storage.GroupScratch ??= new();

    [StaticField]
    public static bool DefaultIndependentRequestHosts { get; } = CLrPath.NativeContactEnabled;
    public bool IndependentRequestHosts { get; set; } = DefaultIndependentRequestHosts;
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


    Dictionary<(int CellX, int CellY, MovementType Mt),
        List<EntityRef<War3IndependentRequestHost>>> _independentHosts => _storage.IndependentHosts ??= new();
    List<EntityRef<War3IndependentRequestHost>> _independentHostOrder => _storage.IndependentHostOrder ??= new();
    Dictionary<CPrCluster, EntityRef<War3IndependentRequestHost>> _independentHostByNode => _storage.IndependentHostByNode ??= new();
    Dictionary<UnitLegacy, EntityRef<War3IndependentRequestHost>> _independentHostOfUnit => _storage.IndependentHostOfUnit ??= new();
    Dictionary<(UnitLegacy UnitLegacy, MovementExecution Order), EntityRef<War3IndependentRequestHost>> _independentHostByOrder => _storage.IndependentHostByOrder ??= new();
    List<(int CellX, int CellY, MovementType Mt)> HostKeyScratch => _storage.HostKeyScratch ??= new();
    List<(int CellX, int CellY, MovementType Mt)> HostStaleScratch => _storage.HostStaleScratch ??= new();
    const int IndependentHostPoolLimit = 256;
    List<EntityRef<War3IndependentRequestHost>> _independentHostRetired;
    const int MovementPoolLimit = 256;
    Stack<MovementExecution> _movementFree;

    bool TryHostOfUnit(UnitLegacy unit, out War3IndependentRequestHost host)
    {
        host = _independentHostOfUnit.TryGetValue(unit, out EntityRef<War3IndependentRequestHost> entry) ? entry.Entity : null;
        return host != null;
    }

    bool TryHostOfNode(CPrCluster node, out War3IndependentRequestHost host)
    {
        host = _independentHostByNode.TryGetValue(node, out EntityRef<War3IndependentRequestHost> entry) ? entry.Entity : null;
        return host != null;
    }

    bool TryHostByOrder((UnitLegacy UnitLegacy, MovementExecution Order) key, out War3IndependentRequestHost host)
    {
        host = _independentHostByOrder.TryGetValue(key, out EntityRef<War3IndependentRequestHost> entry) ? entry.Entity : null;
        return host != null;
    }


    void ResetMemberRecords()
    {
        for(int i=0;i<_state.MemberRecordCursor;i++)
        {
            War3CClMember member=_memberRecords[i];
            member.UnitLegacy=null;member.Mover=null;member.BlockingUnit=null;
        }
        _state.MemberRecordCursor=0;
        _state.MemberRecordsDirty = false;
        PromoteMovementForReuse();
    }

    public void BeginTick(int tick)
    {
        ResetMemberRecords();
        if (_world?.NativeMovementEventsEnabled != true)
        {
            Chain1();
            foreach (CPrCluster host in GroupRequestHosts.Values) host.FrameCount++;
            FrameCount++;
        }
        ClearPresencePlanningFilters();
        _state.Tick = tick;
        _members.Clear();
        _renewed.Clear();
        _fallbackSettled.Clear();
        _intentUnits.Clear();
        LastCommittedRequestUnitIds.Clear();
        LastDrivenSoloHostUnitIds.Clear();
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
        foreach (CPrCluster host in GroupRequestHosts.Values) host.FrameCount++;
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
        foreach (UnitLegacy unit in InstalledOrder)
            if (Installed.TryGetValue(unit, out InstalledVelocity installed)
                && unit.Alive && !unit.Removed && installed.Order.IsActive
                && !MovementControlDisabled(unit) && !installed.Order.BehaviorSuspended)
                unit.Transform.SettlePathingVelocity(installed.Velocity, dt);
    }

    // EP149: 独立请求由移动能力的订单事件建立，不随 BeginTick 重新枚举成员。
    public void RegisterSoloOrder(UnitLegacy unit, MovementExecution order, Vec2 commandTarget)
    {
        if (!IndependentRequestHosts || !SoloNoMerge || unit == null || order == null)
            return;
        if (TryHostByOrder((unit, order), out War3IndependentRequestHost previous))
        {
            previous.CommandTarget = commandTarget;
            _independentHostOfUnit[unit] = previous;
            return;
        }
        var key = (unit.MoveReqCellX, unit.MoveReqCellY, unit.MovementType);
        War3IndependentRequestHost host = CreateIndependentHost(key);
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
        if (unit != null && TryHostOfUnit(unit, out War3IndependentRequestHost host)
            && ReferenceEquals(host.Order, order))
            host.CommandTarget = commandTarget;
    }

    public void UnregisterSoloOrder(UnitLegacy unit, MovementExecution order)
    {
        if (unit == null || order == null) return;
        if (!_independentHostByOrder.Remove((unit, order),
                out EntityRef<War3IndependentRequestHost> removedEntry))
        {
            if (TryHostOfUnit(unit, out War3IndependentRequestHost alive)
                && ReferenceEquals(alive.Order, order))
                _world.PathingWork.Cancel(alive.Route.EnsureIdentity(_world));
            return;
        }
        War3IndependentRequestHost host = removedEntry.Entity;
        if (TryHostOfUnit(unit, out War3IndependentRequestHost active) && ReferenceEquals(active, host))
        {
            _independentHostOfUnit.Remove(unit);
            for (int index = _independentHostOrder.Count - 1; index >= 0; index--)
            {
                War3IndependentRequestHost earlier = _independentHostOrder[index];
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
            War3IndependentRequestHost host = _independentHostOrder[i];
            if (host.Order == null) continue; // 兼容模式创建的宿主由同步器管理
            UnitLegacy unit = host.Members.Count != 0 ? host.Members[0] : null;
            if (unit == null)
            {
                _independentHostOrder.RemoveAt(i);
                DestroyIndependentHost(host);
            }
            else if (!unit.Alive || unit.Removed || !host.Order.IsActive)
            {
                _world.PathingWork.Cancel(host.Route.EnsureIdentity(_world));
                UnregisterSoloOrder(unit, host.Order);
            }
        }
    }

    // 旧目标格归并兼容路径：从逐帧扫描结果同步宿主；默认单成员路径走订单事件。
    void SyncIndependentRequestHosts()
    {
        HostKeyScratch.Clear();
        foreach (KeyValuePair<(int CellX, int CellY, MovementType Mt), List<List<UnitLegacy>>> entry
            in _independentRequests)
            HostKeyScratch.Add(entry.Key);

        HostStaleScratch.Clear();
        foreach (KeyValuePair<(int CellX, int CellY, MovementType Mt),
            List<EntityRef<War3IndependentRequestHost>>> entry in _independentHosts)
            if (!HostKeyScratch.Contains(entry.Key)) HostStaleScratch.Add(entry.Key);
        for (int index = 0; index < HostStaleScratch.Count; index++)
        {
            foreach (War3IndependentRequestHost host in _independentHosts[HostStaleScratch[index]])
                DestroyIndependentHost(host);
            _independentHosts.Remove(HostStaleScratch[index]);
        }

        _independentHostOrder.Clear();
        _independentHostOfUnit.Clear();
        _independentHostByOrder.Clear();
        for (int keyIndex = 0; keyIndex < HostKeyScratch.Count; keyIndex++)
        {
            (int CellX, int CellY, MovementType Mt) key = HostKeyScratch[keyIndex];
            List<List<UnitLegacy>> requests = _independentRequests[key];
            if (!_independentHosts.TryGetValue(key, out List<EntityRef<War3IndependentRequestHost>> hosts))
            {
                hosts = new List<EntityRef<War3IndependentRequestHost>>();
                _independentHosts[key] = hosts;
            }
            for (int index = 0; index < requests.Count; index++)
            {
                if (index == hosts.Count) hosts.Add(CreateIndependentHost(key));
                War3IndependentRequestHost host = hosts[index];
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

    War3IndependentRequestHost CreateIndependentHost(
        (int CellX, int CellY, MovementType Mt) key)
    {
        War3IndependentRequestHost host = _world.Scene.AddChild<War3IndependentRequestHost>();
        host.Node = new CPrCluster(_world);
        host.Key = key;
        // The request object may be reused, but its scheduler Reservation is
        // always fresh and all retained route state is replaced.
        if (host.Route == null) host.Route = new MovementRequest(0, ++_state.IndependentHostSerial);
        else host.Route.ResetForReuse(0, ++_state.IndependentHostSerial);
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
        host.Node.LinkInto(this);
        return host;
    }

    void DestroyIndependentHost(War3IndependentRequestHost host, bool reuse = false)
    {
        _world.PathingWork.Cancel(host.Route.EnsureIdentity(_world));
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
        // pass, so only the outermost ReleaseRequestChain may dispose it.
        if (_state.RequestChainDepth == 0) host.Dispose();
        else (_independentHostRetired ??= new()).Add(host);
    }

    internal void RetireMovementForReuse(MovementExecution order)
    {
        if (order == null || order.IsActive) return;
        if (_state.RequestChainDepth == 0 && !_state.MemberRecordsDirty)
        {
            if ((_movementFree ??= new()).Count < MovementPoolLimit)
                _movementFree.Push(order);
        }
        else (_state.MovementRetired ??= new()).Add(order);
    }

    void PromoteMovementForReuse()
    {
        if (_state.RequestChainDepth != 0 || _state.MemberRecordsDirty
            || _state.MovementRetired is not { Count: > 0 }) return;
        foreach (MovementExecution order in _state.MovementRetired)
            if ((_movementFree ??= new()).Count < MovementPoolLimit)
                _movementFree.Push(order);
        _state.MovementRetired.Clear();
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

    void DriveIndependentRequestHosts(int tick)
    {
        for (int index = 0; index < _independentHostOrder.Count; index++)
            DriveHost(_independentHostOrder[index], tick);
    }

    public void DriveHost(UnitLegacy unit, int tick)
    {
        if (!IndependentRequestHosts || !InterleaveIndependentRequestHosts
            || unit == null || !TryHostOfUnit(unit, out War3IndependentRequestHost host)) return;
        DriveHost(host, tick);
    }

    internal void FinishIndependentRequestHosts(int tick)
    {
        if (IndependentRequestHosts && InterleaveIndependentRequestHosts)
            DriveIndependentRequestHosts(tick);
    }

    internal void FinishRequestHostsInChainOrder(int tick)
    {
        for (CPrCluster node = Next; node != null;)
        {
            // 1071d0 saves node+8 before calling 1188a0; the callback may
            // unlink this host while the remaining chain must still run.
            CPrCluster next = node.Next;
            if (node.BucketKey is ValueTuple<MovementGroup, int> key
                && GroupRequestHosts.TryGetValue(key, out CPrCluster grouped)
                && ReferenceEquals(grouped, node))
            {
                key.Item1.DriveUndrivenRequest(key.Item2, tick);
            }
            else if (IndependentRequestHosts && InterleaveIndependentRequestHosts
                && TryHostOfNode(node, out War3IndependentRequestHost solo))
                DriveHost(solo, tick);
            node = next;
        }
    }

    internal List<(CPrCluster Host, List<UnitLegacy> Members)> SnapshotRequestChain()
    {
        
        _state.RequestChainDepth++;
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
                    if (!unit.Removed && unit.MoveReqId == key.Item2) members.Add(unit);
            }
            else if (TryHostOfNode(node, out War3IndependentRequestHost solo))
                foreach (UnitLegacy unit in solo.Members)
                    if (!unit.Removed) members.Add(unit);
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
        if (_state.RequestChainDepth > 0) _state.RequestChainDepth--;
        if (_state.RequestChainDepth != 0 || _independentHostRetired is not { Count: > 0 })
            return;
        foreach (EntityRef<War3IndependentRequestHost> host in _independentHostRetired)
            host.Entity?.Dispose();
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
        => TryHostOfNode(host, out War3IndependentRequestHost solo)
            ? solo.Order : MoveReqPolicy.MoverOf(unit);

    void DriveRequestHostCore(CPrCluster node, int tick)
    {
        if (node.BucketKey is ValueTuple<MovementGroup, int> key
            && GroupRequestHosts.TryGetValue(key, out CPrCluster grouped)
            && ReferenceEquals(grouped, node))
            key.Item1.DriveUndrivenRequest(key.Item2, tick);
        else if (IndependentRequestHosts && TryHostOfNode(node, out War3IndependentRequestHost solo))
            DriveHost(solo, tick);
    }

    // 1071d0 visits each registered request cluster, including a grouped
    // cluster whose members produced no movement intent this frame.
    internal void FinishGroupedRequestHosts(int tick)
    {
        for (CPrCluster node = Next; node != null; node = node.Next)
            if (node.BucketKey is ValueTuple<MovementGroup, int> key
                && GroupRequestHosts.TryGetValue(key, out CPrCluster host)
                && ReferenceEquals(host, node))
                key.Item1.DriveUndrivenRequest(key.Item2, tick);
    }

    void DriveHost(War3IndependentRequestHost host, int tick)
    {
        if (host.LastDrivenTick == tick) return;
        host.LastDrivenTick = tick;
        // 1188c5 increments the cluster age before 119560 may reset it via
        // 115ef0. Keep the solo host's exposed counter on the same request
        // clock as grouped MovementRequests.
        host.Route.BeginBatch(tick);
        host.FrameCount = unchecked((int)host.Route.Age);
        IndependentRequestPassCount++;
        host.Route.RearmFailedRefresh();
        UnitLegacy anchor = SelectHostAnchor(host);
        if (anchor == null)
        {
            host.RefreshSucceeded = false;
            host.AnchorUnitId = -1;
            _world.PathingWork.Cancel(host.Route.EnsureIdentity(_world));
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
        }
    }

    bool IndependentAdvanceDue(War3IndependentRequestHost host, int tick)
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

    UnitLegacy SelectHostAnchor(War3IndependentRequestHost host)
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
    public bool HasWar3IndependentRequestHost(UnitLegacy unit) =>
        unit != null && _independentHostOfUnit.ContainsKey(unit);

    internal CPathingFootprint IndependentRequestTargetRecord(UnitLegacy unit) =>
        unit != null && TryHostOfUnit(unit, out War3IndependentRequestHost host) ? host.Route.TargetRecord : null;
    internal CPathingFootprint IndependentObjectRequestRecord(UnitLegacy unit) =>
        unit!=null&&TryHostOfUnit(unit, out War3IndependentRequestHost host)
            ?host.Route.ObjectRequestRecord:null;

    public bool SoloRequestConsumeFailed(UnitLegacy unit) =>
        unit != null
        && TryHostOfUnit(unit, out War3IndependentRequestHost host)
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
            || !TryHostOfUnit(unit, out War3IndependentRequestHost host)
            || !host.Route.HasTarget) return false;
        target = host.Route.CurrentTarget;
        return true;
    }

    public bool IsSharedPointFinal(UnitLegacy unit) => unit == null
        || !TryHostOfUnit(unit, out War3IndependentRequestHost host)
        || !host.Route.HasTarget || host.Route.IsFinalTarget;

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
            || !TryHostOfUnit(unit, out War3IndependentRequestHost host)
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
        || !TryHostOfUnit(unit, out War3IndependentRequestHost host)
        || host.Route.LastRefreshFailed;

    internal bool SharedPostProcessWindowOpen(UnitLegacy unit) => unit != null
        && TryHostOfUnit(unit, out War3IndependentRequestHost host)
        && host.PostProcessCount < 0x14;

    internal void ResetSharedPostProcessCount(UnitLegacy unit)
    {
        if (unit != null
            && TryHostOfUnit(unit, out War3IndependentRequestHost host))
            host.PostProcessCount = 0;
    }
    internal int SharedPostProcessCount(UnitLegacy unit) => unit != null
        && TryHostOfUnit(unit, out War3IndependentRequestHost host)
            ? host.PostProcessCount : 0;

    public string SharedPointDebug(UnitLegacy unit) => unit != null
        && TryHostOfUnit(unit, out War3IndependentRequestHost host)
            ? $"host#{_independentHostOrder.IndexOf(host)} {host.Route.DebugState}"
                + $" slots=[{host.Route.DebugNativeFineWindow}]"
                + $" anchor={host.AnchorUnitId}"
            : "<none>";

    public int War3IndependentRequestHostCount => _independentHostOrder.Count;
    public long IndependentRequestPassCount { get; private set; }
    public long IndependentRequestRefreshCount { get; private set; }

    void Chain1()
    {
        if (_groups.Count == 0) return;
        GroupScratch.Clear();
        foreach (KeyValuePair<MovementGroup, EntityRef<War3CPrClusterGroup>> entry in _groups)
            if (entry.Value.Entity == null || !entry.Value.Entity.BeginFrame()) GroupScratch.Add(entry.Key);
        for (int index = 0; index < GroupScratch.Count; index++)
            _groups.Remove(GroupScratch[index]);
    }

    War3CPrClusterGroup GroupOf(MovementGroup group)
    {
        if (_groups.TryGetValue(group, out EntityRef<War3CPrClusterGroup> native)
            && native.Entity != null) return native.Entity;
        War3CPrClusterGroup created = _world.Scene.AddChild<War3CPrClusterGroup>();
        _groups[group] = created;
        return created;
    }

    // 118500 creates a request cluster and attaches its group once; 116110
    // detaches it only when its final member order is gone. Keep that host
    // across frames rather than rebuilding a group reference in every Commit.
    public string DescribeGroupedHost(MovementGroup group, int requestId)
        => GroupRequestHosts.TryGetValue((group, requestId), out var host)
            ? $"host=registered linked={host.Prev != null} refs={host.GroupCluster()?.RefCount} "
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
            GroupRequestHosts.Add(key, host);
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
        CPrCluster host = GroupRequestHosts[key];
        host.Unlink();
        host.SetGroup(null);
        GroupRequestHosts.Remove(key);
    }

    public void Enqueue(UnitLegacy unit, MovementExecution order, Vec2 target, float dt,
        bool stopTranslation = false)
    {
        if (!Collecting || unit == null || order == null || !order.IsActive || order.BehaviorSuspended) return;
        _state.MemberRecordsDirty = true;
        order.LastEnqueueTick = _state.Tick;
        _intentUnits.Add(unit);
        // Retain records through partial request passes; recycle after final commit.
        War3CClMember member;
        if(_state.MemberRecordCursor<_memberRecords.Count)member=_memberRecords[_state.MemberRecordCursor].Entity;
        else { member=_world.Scene.AddChild<War3CClMember>();_memberRecords.Add(member); }
        _state.MemberRecordCursor++;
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
        if (_members.Count == 0 && InstalledOrder.Count == 0) return;
        List<EntityRef<War3CClMember>> original;
        var selected = RentCommitMembers();
        var pending = RentCommitMembers();
        
        try
        {
            original = _members;
            foreach (EntityRef<War3CClMember> entry in _members)
            {
                War3CClMember member = entry.Entity;
                bool belongs = host.BucketKey is ValueTuple<MovementGroup, int> key
                    ? ReferenceEquals(member.Mover.Group, key.Item1)
                        && member.UnitLegacy.MoveReqId == key.Item2
                    : TryHostOfNode(host, out War3IndependentRequestHost solo)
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

    List<EntityRef<War3CClMember>> RentCommitMembers() => _commitMemberLists.Count != 0
        ? _commitMemberLists.Pop() : new();

    void ReturnCommitMembers(List<EntityRef<War3CClMember>> members)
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
            : TryHostOfNode(host, out War3IndependentRequestHost request)
                ? request.Order : null;
        // 118cc0 loops only over this request's records. Empty requests need
        // no snapshot. One captured UnitLegacy is already a mutation-safe snapshot:
        // its callback may cancel/reinstall entries but cannot change that ref.
        if (owner == null || _storage.InstalledByOwner == null
            || !_storage.InstalledByOwner.TryGetValue(owner, out var candidates)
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
            || !Installed.TryGetValue(unit, out installed)
            || !unit.Alive || unit.Removed || !installed.Order.IsActive) return false;
        bool belongs = host.BucketKey is ValueTuple<MovementGroup, int> key
            ? ReferenceEquals(installed.Order.Group, key.Item1)
                && unit.MoveReqId == key.Item2
            : TryHostOfNode(host, out War3IndependentRequestHost solo)
                && ReferenceEquals(solo.Order, installed.Order)
                && solo.Members.Contains(unit);
        return belongs;
    }

    void BuildSharedSpeedCaps()
    {
        SharedSpeedCaps.Clear();
        _requestsWithoutSharedSpeed.Clear();
        foreach (War3CClMember member in _members)
            if (member.UnitLegacy.MoveReqId >= 0
                && (_suppressed.Contains(member.Mover)
                    || member.Mover.Group?.IsSharedPointComplete(member.UnitLegacy) == true))
                _requestsWithoutSharedSpeed.Add(member.UnitLegacy.MoveReqId);
        foreach (War3CClMember member in _members)
        {
            UnitLegacy unit = member.UnitLegacy;
            if (!unit.Alive || unit.Removed || !member.Mover.IsActive
                || member.Mover.Group?.FormationEnabled != false
                || unit.MoveReqId < 0
                || _requestsWithoutSharedSpeed.Contains(unit.MoveReqId)) continue;
            float speed = MathF.Max(0f, unit.MoveSpeed);
            if (!SharedSpeedCaps.TryGetValue(unit.MoveReqId, out float current)
                || speed < current)
                SharedSpeedCaps[unit.MoveReqId] = speed;
        }
    }

    void PlanMemberVelocity(War3CClMember member)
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
        float speedCap = SharedSpeedCaps.GetValueOrDefault(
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

    static bool CurrentMovementIntent(War3CClMember member) =>
        member.UnitIntentVersion == member.UnitLegacy.Transform.MovementIntentVersion
        && member.MoverIntentVersion == member.Mover.IntentVersion;

    MovementVelocityPlan ComputeMemberPlan(War3CClMember member, bool zeroBroadcast,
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

    static void EvaluateMember(War3CClMember member, MovementVelocityPlan plan)
    {
        member.Result = plan.Velocity;
        member.PlanResult = plan.Result;
        member.NativeFacingAfterCommit = plan.NativeFacingAfterCommit;
        member.SettlementVelocity = plan.SettlementVelocity;
        member.SettlementPosition = plan.SettlementPosition;
        member.BlockingUnit = plan.BlockingUnit;
        member.Mover.LastPlanSuppressed = plan.Result == MovementResult.Suppressed;

    }

    bool SoloZeroBroadcast(UnitLegacy unit) => ConsumeGatedVelocity
        && unit != null
        && TryHostOfUnit(unit, out War3IndependentRequestHost host)
        && host != null && !host.RefreshSucceeded;

    bool RequestZeroBroadcast(UnitLegacy unit, MovementExecution mover) => SoloZeroBroadcast(unit)
        || (ConsumeGatedVelocity && mover.Group?.SharedMovementRefreshFailed(unit) == true);

    void ApplyConsumeGate(War3CClMember member)
    {
        UnitLegacy unit = member.UnitLegacy;
        if (!RequestZeroBroadcast(unit, member.Mover)) return;
        member.Mover.DebugCursor?.ReleaseSearchQuota();
        if (member.PlanResult != MovementResult.Moved) return;
        member.Result = default;
        ConsumeGateZeroBroadcasts++;
    }

    void CommitPerRequest(bool final)
    {
        
        SelectSuppressedMembers(_members, _suppressed);
        BuildSharedSpeedCaps();
        PerRequestBuckets.Clear();
        PerRequestOrder.Clear();
        SoloCommitByRequestHost.Clear();
        foreach (CPrCluster host in GroupRequestHosts.Values)
            host.Members.Clear();
        
        
        foreach (War3CClMember member in _members)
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
            if (!PerRequestBuckets.TryGetValue(key, out CPrCluster cluster))
            {
                if (group != null && unit.MoveReqId >= 0)
                {
                    // Orders created during this world tick may arrive after
                    // the frame's existing host snapshot.
                    RegisterGroupedOrder(group, unit.MoveReqId, member.Mover);
                    cluster = GroupRequestHosts[(group, unit.MoveReqId)];
                }
                else
                {
                    int poolCount = _storage.SettlementBucketPool?.Count ?? 0;
                    if (poolCount != 0)
                    {
                        cluster = _storage.SettlementBucketPool[poolCount - 1];
                        _storage.SettlementBucketPool.RemoveAt(poolCount - 1);
                    }
                    else
                    {
                        cluster = new CPrCluster(_world);
                        cluster._state.TransientSettlementBucket = true;
                    }
                    cluster.BucketKey = SoloNoMerge ? unit
                        : (unit.MoveReqCellX, unit.MoveReqCellY, unit.MovementType);
                    cluster.FilterScope = filterScope;
                    // Keep the transient settlement bucket separate from the
                    // request host. 115f90/118fd0 already linked that host
                    // at order creation; 1071d0 visits that persistent chain.
                    // Linking this bucket at intent-collection time would put
                    // later World.Units entries ahead of a fresh command.
                    if (SoloNoMerge
                        && TryHostOfUnit(unit, out War3IndependentRequestHost soloHost)
                        && ReferenceEquals(soloHost.Order, member.Mover)
                        && soloHost.Node != null)
                        SoloCommitByRequestHost[soloHost.Node] = cluster;
                    else
                        cluster.LinkInto(this);
                }
                PerRequestBuckets[key] = cluster;
                PerRequestOrder.Add(cluster);
            }
            cluster.Members.Add(member);
        }
        

        
        _activeRequestBuckets.Clear();
        CPrCluster singleBucket = PerRequestOrder.Count == 1 ? PerRequestOrder[0] : null;
        if (singleBucket == null)
            foreach (CPrCluster cluster in PerRequestOrder)
                _activeRequestBuckets.Add(cluster);
        PerRequestOrder.Clear();
        if (singleBucket != null || _activeRequestBuckets.Count == 1)
        {
            // 单桶快路径: 全链遍历的结果只可能是 [桶] (桶在链上) 或 [] (已摘链)。
            // 直接按链上标志判定, 与遍历输出逐语义一致, 免 O(链长) 扫描。
            CPrCluster only = singleBucket;
            if (only == null)
                foreach (CPrCluster cluster in _activeRequestBuckets) only = cluster;
            bool findable = only.Prev != null || only.Next != null;
            if (!findable && SoloCommitByRequestHost.Count == 1)
                foreach (var pair in SoloCommitByRequestHost)
                    if (ReferenceEquals(pair.Value, only))
                    {
                        CPrCluster hostNode = pair.Key;
                        findable = hostNode.Prev != null || hostNode.Next != null;
                    }
            if (findable) PerRequestOrder.Add(only);
        }
        else
        {
            for (CPrCluster node = Next; node != null; node = node.Next)
            {
                if (_activeRequestBuckets.Contains(node))
                    PerRequestOrder.Add(node);
                else if (SoloCommitByRequestHost.TryGetValue(node,
                    out CPrCluster soloCommit))
                    PerRequestOrder.Add(soloCommit);
            }
        }
        _activeRequestBuckets.Clear();
        SoloCommitByRequestHost.Clear();
        
        

        if (_groups.Count != 0)
            foreach (CPrCluster cluster in PerRequestOrder)
            {
                if (cluster.GroupCluster() == null) continue;
                foreach (War3CClMember member in cluster.Members)
                    cluster.GroupCluster().AccumulateMax(
                        MathF.Max(member.UnitLegacy.CollisionSize, 1f) / 32f);
            }

        // Compatibility fallback for active installed entries without an intent.
        // EP71 now explicitly submits cursor waits; the other missing-intent
        // paths still need native lifecycle tracing before this can be removed.
        for (int index = 0; final && index < InstalledOrder.Count; index++)
        {
            UnitLegacy unit = InstalledOrder[index];
            if (_intentUnits.Contains(unit) || _fallbackSettled.Contains(unit)) continue;
            if (!Installed.TryGetValue(unit, out InstalledVelocity installed)) continue;
            if (!unit.Alive || unit.Removed || !installed.Order.IsActive) continue;
            SettleUndrivenInstalled(unit, installed);
        }
        foreach (CPrCluster cluster in PerRequestOrder)
        {
            LastCommittedRequestUnitIds.Add(cluster.Members[0].Entity.UnitLegacy.SimulationId);
            foreach (EntityRef<War3CClMember> entry in cluster.Members)
            {
                War3CClMember member = entry.Entity;
                UnitLegacy unit = member.UnitLegacy;
                if (!unit.Alive || unit.Removed || !member.Mover.IsActive) continue;
                PlanMemberVelocity(member);
            }
            // 豁免位在方向求值完成后、提交前清除 (原生时序)。
            if (cluster.FilterScope != null) Unfilter(cluster.FilterScope);
            else
                foreach (War3CClMember member in cluster.Members)
                    UnfilterMember(member.UnitLegacy);
            foreach (EntityRef<War3CClMember> entry in cluster.Members)
            {
                War3CClMember member = entry.Entity;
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
                    if (Installed.TryGetValue(unit, out InstalledVelocity stopping))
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
                        member.PlanResult, _state.Tick, member.BlockingUnit);
                    continue;
                }
                // Each native event settles its old interval before installing
                // velocity. A .05s host sample can contain two such events;
                // use their integrated displacement, not the final velocity.
                Vec2 previousVelocity = member.SettlementVelocity ?? (Installed.TryGetValue(unit,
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
            if (cluster.GroupCluster() == null) cluster.Unlink();
            if (cluster._state.TransientSettlementBucket)
            {
                cluster._members.Clear();
                cluster.BucketKey = null;
                cluster.FilterScope = null;
                (_storage.SettlementBucketPool ??= new()).Add(cluster);
            }
        }
        for (int index = InstalledOrder.Count - 1; final && index >= 0; index--)
        {
            UnitLegacy unit = InstalledOrder[index];
            if (_renewed.Contains(unit)) continue;
            RemoveInstalledOwner(unit,Installed[unit].Order);
            Installed.Remove(unit);
            InstalledOrder.RemoveAt(index);
            unit.MovingPresenceFilteredForPlanning = false;
        }
        if (final) ClearPresencePlanningFilters();
        _members.Clear();
        PerRequestBuckets.Clear();
        PerRequestOrder.Clear();
        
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
        order.CommitMovement(unit, target, settle, _state.Tick, blocker);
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
        unit?.Transform.TurnToward(target,dt);
        return new(default,MovementResult.Suppressed);
    }

    void Install(UnitLegacy unit, MovementExecution order, Vec2 target, Vec2 velocity, float dt)
    {
        object owner=(object)order.Group??order;
        if (!Installed.TryGetValue(unit,out var previous))
        {
            InstalledOrder.Add(unit);
            InstalledOrdinals[unit]=++_nextInstalledOrdinal;
            AddInstalledOwner(unit,owner);
        }
        else if(!ReferenceEquals((object)previous.Order.Group??previous.Order,owner))
        {
            RemoveInstalledOwner(unit,previous.Order,removeOrdinal:false);
            AddInstalledOwner(unit,owner);
        }
        Installed[unit] = new InstalledVelocity(order, target, velocity, dt);
        unit.MovingPresenceFilteredForPlanning = velocity.Length > 0.0001f;
    }

    // 65c480 -> 655ee0/6568b0 emits d0144; CAbilityMove's
    // 5e02f0 -> 5e2c20 -> 67d100 stops the mover even with no active task.
    // An installed execution may no longer belong to the public order head.
    // End that execution too, so its registered request cannot restart on revive.
    internal void RetireUnitOnDeath(UnitLegacy unit)
    {
        if (Installed.TryGetValue(unit, out InstalledVelocity installed))
            COrderDispatch.OnEnd(installed.Order, unit, true);
        // An executor killed before its first velocity commit is not reachable
        // through Installed, but its solo request is still linked. If death and
        // revival happen in one tick, the dead-frame prune (PruneEndedSoloOrders)
        // never sees it, so the preserved request drives the revived unit at move
        // speed toward the old destination. End every registered solo executor
        // for this unit, not only the one with an installed velocity.
        var soloOrders = _storage.IndependentHostByOrder;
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
        if (!Installed.TryGetValue(unit, out InstalledVelocity installed)
            || order != null && !ReferenceEquals(installed.Order, order)) return;
        RemoveInstalledOwner(unit,installed.Order);
        Installed.Remove(unit);
        InstalledOrder.Remove(unit);
        unit.MovingPresenceFilteredForPlanning = false;
    }

    void AddInstalledOwner(UnitLegacy unit,object owner)
    {
        if(!_installedByOwner.TryGetValue(owner,out var units))
        {
            units=_installedOwnerLists.Count!=0?_installedOwnerLists.Pop():new();
            _installedByOwner.Add(owner,units);
        }
        long ordinal=InstalledOrdinals[unit];
        int index=units.Count;
        while(index>0&&InstalledOrdinals[units[index-1]]>ordinal)index--;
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
        if(removeOrdinal)InstalledOrdinals.Remove(unit);
    }

    void ClearPresencePlanningFilters()
    {
        foreach (UnitLegacy unit in _presenceFiltered)
            if (unit != null) unit.RequestPresenceFilteredForPlanning = false;
        _presenceFiltered.Clear();
    }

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
                ConsiderIndependentRequest(_members[index].Entity.UnitLegacy);
        }
        // EP149/EP143 回流（2026-09-22 转正）: native 收人键 = 句柄对身份段 + 点段
        // 浮点精确等值 ⇒ 独立点命令**永不合簇**（各自单成员簇, 6f5dd3d0 字节）。
        // 跨单位 Presence 豁免是"同桶互穿"的制度性根源（移动中重叠/女神像堆叠）,
        // 已删除 —— 独立单位互为硬阻挡者（6f0f5230 异簇占位门）。
        IndependentRequestGroupCount += _independentRequestLists.Count;
    }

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

    void SelectSuppressedMembers(IReadOnlyList<EntityRef<War3CClMember>> members,
        HashSet<MovementExecution> result)
    {
        result.Clear();
        if (members.Count == 0) return;
        var preparedByRequest = _preparedSuppression;
        preparedByRequest.Clear();
        bool allPrepared = true;
        for (int index = 0; index < members.Count; index++)
        {
            War3CClMember member = members[index].Entity;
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
                War3CClMember member = members[index].Entity;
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
        foreach (IGrouping<(MovementGroup Group, int RequestId), EntityRef<War3CClMember>> request
            in members
                .Where(entry => entry.Entity.UnitLegacy.MoveReqId >= 0 && entry.Entity.Mover.Group != null)
                .GroupBy(entry => (entry.Entity.Mover.Group, entry.Entity.UnitLegacy.MoveReqId)))
        {
            War3CClMember[] requestMembers = request.Select(entry => entry.Entity).ToArray();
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

    static void AddPreparedSuppression(IReadOnlyList<War3CClMember> members,
        MovementGroup group,int requestId,IReadOnlySet<UnitLegacy> prepared,
        HashSet<MovementExecution> result)
    {
        if (prepared.Count == 0) return;
        // Prepared bits belong to this request's movement entries. A member
        // can switch to a solo chase after preparation but before commit;
        // never carry its old bit over to the replacement movement behavior.
        for(int index=0;index<members.Count;index++)
        {
            War3CClMember member=members[index];
            if(member.Mover.IsActive&&ReferenceEquals(member.Mover.Group,group)
                &&member.UnitLegacy.MoveReqId==requestId&&prepared.Contains(member.UnitLegacy))
                result.Add(member.Mover);
        }
    }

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
