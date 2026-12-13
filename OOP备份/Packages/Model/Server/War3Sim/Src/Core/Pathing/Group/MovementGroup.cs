using System;
using System.Collections.Generic;
using System.Linq;
namespace ET.OpenWC3.Pathing;

// Game.dll group command context: one shared command target and bounded member requests.
// Each request derives centered per-member target offsets; CLrPath remains per member.

[EnableClass]
public sealed class MovementGroup
{
    [StaticField]
    static readonly bool FormationLogEnabled =
        Environment.GetEnvironmentVariable("OPENWC3_FORMATION_LOG") == "1";

    [StaticField]
    static int NextGroupId;
    struct GroupSequences
    {
        public int NextRequestId;
    }
    GroupSequences _sequences;
    readonly HashSet<UnitLegacy> _completed = new();
    readonly Dictionary<UnitLegacy, bool> _routeCapable = new();
    readonly Dictionary<UnitLegacy, int> _requestIds = new();
    readonly Dictionary<UnitLegacy, MovementExecution> _activeOrders = new();
    readonly Dictionary<int, Vec2> _requestDirections = new();
    readonly Dictionary<int, MovementRequest> _requestRoutes = new();
    readonly Dictionary<UnitLegacy, Vec2> _memberOffsets = new();
    readonly HashSet<int> _adjustedTargetRequests = new();
    readonly Dictionary<int, int> _suppressionCooldowns = new();
    readonly Dictionary<int, int> _sharedRouteWaitCounts = new();
    readonly Dictionary<int, int> _sharedRouteWaitTicks = new();
    readonly Dictionary<int, bool> _sharedRouteAdvance = new();
    readonly Dictionary<int, int> _postProcessCounts = new();
    readonly Dictionary<int, int> _postProcessTicks = new();
    readonly Dictionary<int, int> _completionResetTicks = new();
    readonly Dictionary<UnitLegacy, int> _completionTicks = new();
    readonly Dictionary<UnitLegacy, int> _pointCompletionGenerations = new();
    readonly Dictionary<int, int> _targetObjectTicks = new();
    readonly HashSet<int> _targetFallbackLatched = new();
    readonly Dictionary<int, int> _preparedTargetTicks = new();
    readonly Dictionary<UnitLegacy, bool> _entryPlanningComplete = new();
    readonly Dictionary<int, int> _preparedPlanningTicks = new();
    readonly Dictionary<int, HashSet<UnitLegacy>> _preparedSuppressed = new();
    readonly Dictionary<int, int> _contactRefreshTicks = new();
    // 请求 -> (成员 -> 该成员的同请求忽略集合)。成员关系在 BuildSpatialRequests 内固定。
    readonly Dictionary<int, Dictionary<UnitLegacy, HashSet<UnitLegacy>>> _requestIgnoreCache = new();
    readonly List<UnitLegacy> _movementMembersScratch = new();
    readonly List<UnitLegacy> _presenceMembersScratch = new();
    readonly List<UnitLegacy> _contactMembersScratch = new();
    readonly List<CPrCluster.SuppressionCandidate>
        _suppressionCandidatesScratch = new();
    readonly Stack<List<UnitLegacy>> _formationOrderLists = new();
    struct GroupExtentCache
    {
        public int Tick;
        public float Value;
    }
    GroupExtentCache _extentCache = new() { Tick = int.MinValue };

    public int Id { get; }
    public Vec2 GroupTarget { get; private set; }
    public bool FormationEnabled { get; }
    public bool SuppressMemberOffsets { get; }
    public bool CaptainWideRequest { get; }
    public UnitLegacy TargetObject { get; private set; }
    public List<UnitLegacy> Members { get; } = new();
    public int RequestCount { get; private set; }

    public MovementGroup(Vec2 target, bool formationEnabled = false,
        UnitLegacy targetObject = null, bool captainWideRequest = false,
        bool suppressMemberOffsets = false)
    {
        Id = ++NextGroupId;
        GroupTarget = target;
        FormationEnabled = formationEnabled;
        SuppressMemberOffsets = suppressMemberOffsets;
        TargetObject = targetObject;
        CaptainWideRequest = captainWideRequest;
    }

    public bool Contains(UnitLegacy unit) => Members.Contains(unit);
    public bool IsMovingWith(MovementGroup group) => ReferenceEquals(this, group);

    internal void RetargetCommand(Vec2 target,UnitLegacy targetObject)
    {
        GroupTarget=target;
        TargetObject=targetObject;
    }

    internal Vec2 CommandTarget => TargetObject != null
        && !TargetObject.Removed
            ? TargetObject.World?.MovementBatch?.PredictedObjectPoint(TargetObject)
                ?? TargetObject.Pos
            : GroupTarget;

    internal void BuildSpatialRequests()
    {
        _extentCache.Tick = int.MinValue;
        _requestIds.Clear();
        // 请求成员关系在此重建, 共享忽略集合必须失效。
        _requestIgnoreCache.Clear();
        _routeCapable.Clear();
        _requestDirections.Clear();
        _requestRoutes.Clear();
        _memberOffsets.Clear();
        _adjustedTargetRequests.Clear();
        _suppressionCooldowns.Clear();
        
        _sharedRouteWaitCounts.Clear();
        _sharedRouteWaitTicks.Clear();
        _sharedRouteAdvance.Clear();
        _postProcessCounts.Clear();
        _postProcessTicks.Clear();
        _completionResetTicks.Clear();
        _completionTicks.Clear();
        _pointCompletionGenerations.Clear();
        _targetObjectTicks.Clear();
        _targetFallbackLatched.Clear();
        _preparedTargetTicks.Clear();
        _entryPlanningComplete.Clear();
        _preparedPlanningTicks.Clear();
        _preparedSuppressed.Clear();
        RequestCount = 0;
        for (int batchStart = 0; batchStart < Members.Count; batchStart += MoveReqPolicy.MaxSlots)
        {
            UnitLegacy[] remaining = Members.Skip(batchStart).Take(MoveReqPolicy.MaxSlots)
                .Where(unit => unit != null).ToArray();
            var unassigned = new HashSet<UnitLegacy>(remaining);
            foreach (UnitLegacy seed in remaining)
            {
                if (!unassigned.Remove(seed)) continue;
                int requestId = ++_sequences.NextRequestId;
                RequestCount++;
                AssignNearby(seed, requestId, remaining, unassigned);
                _requestRoutes[requestId] = new MovementRequest(Id, requestId);
            }
        }
        foreach (IGrouping<int, KeyValuePair<UnitLegacy, int>> request in
            _requestIds.GroupBy(pair => pair.Value))
        {
            Vec2 centroid = default;
            int count = 0;
            foreach (KeyValuePair<UnitLegacy, int> member in request)
            {
                centroid += member.Key.Pos;
                count++;
            }
            if (count == 0) continue;
            centroid *= 1f / count;
            Vec2 direction = (GroupTarget - centroid).Normalized;
            _requestDirections[request.Key] = direction.Length > 0f
                ? direction : new Vec2(1f, 0f);
            RebuildRequestTargets(request.Key, GroupTarget,
                request.Select(pair => pair.Key).ToArray());
            foreach (KeyValuePair<UnitLegacy, int> member in request)
                _routeCapable[member.Key] = true;
        }
    }

    void AssignNearby(UnitLegacy source, int requestId, UnitLegacy[] slots, HashSet<UnitLegacy> unassigned)
    {
        _requestIds[source] = requestId;
        foreach (UnitLegacy candidate in slots)
        {
            uint candidateDistance = MovementRequestDistance.Measure(source, candidate, CaptainWideRequest);
            if (!unassigned.Contains(candidate)
                || candidateDistance > (CaptainWideRequest
                        ? MovementRequestDistance.CaptainThreshold
                        : MovementRequestDistance.PlayerThreshold)) continue;
            unassigned.Remove(candidate);
            AssignNearby(candidate, requestId, slots, unassigned);
        }
    }


    internal int Activate(UnitLegacy unit, MovementExecution order)
    {
        _completed.Remove(unit);
        _completionTicks.Remove(unit);
        if (unit == null || order == null || !Contains(unit)
            || !_requestIds.TryGetValue(unit, out int requestId)) return -1;
        if (_requestRoutes.TryGetValue(requestId, out MovementRequest route))
            route.Register(order.NativeRouteCapable, order.NativeRouteTier);
        _routeCapable[unit] = order.NativeRouteCapable;
        _activeOrders[unit] = order;
        if (unit.World?.MovementBatch is CPrCluster cluster) cluster.RegisterGroupedOrder(this, requestId, order);
        _entryPlanningComplete.TryAdd(unit, false);
        return requestId;
    }

    internal void PreparePresencePlanning(UnitLegacy unit, int tick,
        CPrCluster coordinator)
    {
        if (unit == null || coordinator == null
            || !_requestIds.TryGetValue(unit, out int requestId)
            || !_requestRoutes.TryGetValue(requestId, out MovementRequest route)
            || (_preparedPlanningTicks.TryGetValue(requestId, out int prepared)
                && prepared == tick)) return;
        _preparedPlanningTicks[requestId] = tick;

        _presenceMembersScratch.Clear();
        for (int index = 0; index < Members.Count; index++)
        {
            UnitLegacy member = Members[index];
            if (member?.Alive == true && !member.Removed
                && !_completed.Contains(member)
                && _requestIds.TryGetValue(member, out int memberRequest)
                && memberRequest == requestId
                && _activeOrders.TryGetValue(member, out MovementExecution memberOrder)
                && memberOrder.IsActive)
                _presenceMembersScratch.Add(member);
        }
        if (!_preparedSuppressed.TryGetValue(requestId, out HashSet<UnitLegacy> suppressed))
        {
            suppressed = new HashSet<UnitLegacy>();
            _preparedSuppressed[requestId] = suppressed;
        }
        else suppressed.Clear();
        if (_presenceMembersScratch.Count > 1 && CanSelectSuppressed(requestId)
            && _requestDirections.TryGetValue(requestId, out Vec2 direction))
        {
            _suppressionCandidatesScratch.Clear();
            for (int index = 0; index < _presenceMembersScratch.Count; index++)
            {
                UnitLegacy member = _presenceMembersScratch[index];
                _suppressionCandidatesScratch.Add(
                    new CPrCluster.SuppressionCandidate(member,
                        member.Pos, member.CollisionSize, member.FormationRank));
            }
            if ((Members.Count > 0 ? Members[0].World : null)?.SceneRef.Entity is { } scene)
                ET.EventSystem.Instance.Publish(scene, new War3MovementSuppressionRequest
                {
                    Candidates = _suppressionCandidatesScratch,
                    Direction = direction,
                    Suppressed = suppressed,
                });
        }

        if (!route.Protected || route.Age >= 0x42)
            foreach (UnitLegacy member in _presenceMembersScratch)
                _entryPlanningComplete[member] = true;

        if (_presenceMembersScratch.Count <= 1) return;
        foreach (UnitLegacy member in _presenceMembersScratch)
        {
            bool complete = _entryPlanningComplete.GetValueOrDefault(member);
            if (!complete && !suppressed.Contains(member))
                if (member?.World?.SceneRef.Entity is { } filterScene)
                    ET.EventSystem.Instance.Publish(filterScene, new War3PresencePlanningFilter { Member = member });
        }
    }

    internal void CompletePresencePlanning(UnitLegacy unit, float desiredSpeed)
    {
        if (unit == null || desiredSpeed <= 0f
            || !_requestIds.TryGetValue(unit, out int requestId)
            || (_preparedSuppressed.TryGetValue(requestId, out HashSet<UnitLegacy> suppressed)
                && suppressed.Contains(unit))) return;
        if (!_entryPlanningComplete.GetValueOrDefault(unit))
            _entryPlanningComplete[unit] = true;
    }

    internal bool TryGetPreparedSuppressed(int requestId, int tick,
        out IReadOnlySet<UnitLegacy> suppressed)
    {
        suppressed = null;
        if (!_preparedPlanningTicks.TryGetValue(requestId, out int prepared)
            || prepared != tick
            || !_preparedSuppressed.TryGetValue(requestId, out HashSet<UnitLegacy> value))
            return false;
        suppressed = value;
        return true;
    }

    internal object SharedMovementIdentity(UnitLegacy unit)
    {
        if (unit == null || !_requestIds.TryGetValue(unit, out int requestId))
            return null;
        return _requestRoutes.TryGetValue(requestId, out MovementRequest route)
            && route.RouteCapable ? route.EnsureIdentity(unit.World) : null;
    }

    internal IReadOnlySet<UnitLegacy> HierarchicalPathingIgnore(UnitLegacy unit)
    {
        if (unit == null || !_requestIds.TryGetValue(unit, out int requestId))
            return null;
        // 同一请求的成员集合在 BuildSpatialRequests 内固定 (改成员关系必然重建请求,
        // 会清空 _requestIgnoreCache), 所以忽略表可按请求缓存。
        // 表格用"该请求的成员数"做容量: 每个成员存除自己以外的同请求成员,
        // 因此同一请求的不同成员拿到的是内容相同但互不覆盖的集合 ——
        // 调用方 (CLrPath) 会把集合合并进自己的 _hierarchicalIgnore 并长期持有,
        // 共享同一个实例会让后一个成员覆盖前一个成员的忽略表。
        if (!_requestIgnoreCache.TryGetValue(requestId, out Dictionary<UnitLegacy, HashSet<UnitLegacy>> perMember))
        {
            int requestMemberCount = 0;
            foreach ((UnitLegacy candidate, int candidateRequest) in _requestIds)
                if (candidate != null && candidateRequest == requestId) requestMemberCount++;
            perMember = new Dictionary<UnitLegacy, HashSet<UnitLegacy>>(requestMemberCount);
            _requestIgnoreCache[requestId] = perMember;
        }
        if (perMember.TryGetValue(unit, out HashSet<UnitLegacy> cached)) return cached;
        // 与原先逐成员构建完全一致: 只收同请求、存活、未移除的其他成员。
        HashSet<UnitLegacy> ignored = null;
        foreach ((UnitLegacy candidate, int candidateRequest) in _requestIds)
        {
            if (candidate == null || candidate == unit || !candidate.Alive
                || candidate.Removed || candidateRequest != requestId) continue;
            (ignored ??= new HashSet<UnitLegacy>()).Add(candidate);
        }
        perMember[unit] = ignored;
        return ignored;
    }

    internal int SharedMovementTier(UnitLegacy unit)
    {
        if (unit == null || !_requestIds.TryGetValue(unit, out int requestId))
            return 3;
        return _requestRoutes.TryGetValue(requestId, out MovementRequest route)
            ? route.Tier : 3;
    }

    internal uint SharedMovementAge(UnitLegacy unit)
    {
        if (unit == null || !_requestIds.TryGetValue(unit, out int requestId))
            return 0;
        return _requestRoutes.TryGetValue(requestId, out MovementRequest route)
            ? route.Age : 0;
    }

    internal bool SharedMovementProtected(UnitLegacy unit)
    {
        if (unit == null || !_requestIds.TryGetValue(unit, out int requestId))
            return false;
        return _requestRoutes.TryGetValue(requestId, out MovementRequest route)
            && route.Protected;
    }

    internal int SharedMovementGeneration(UnitLegacy unit)
    {
        if (unit == null || !_requestIds.TryGetValue(unit, out int requestId))
            return 0;
        return _requestRoutes.TryGetValue(requestId, out MovementRequest route)
            ? route.Generation : 0;
    }

    internal Vec2? SharedMovementTarget(UnitLegacy unit)
    {
        if (unit == null || !_requestIds.TryGetValue(unit, out int requestId)
            || !_requestRoutes.TryGetValue(requestId, out MovementRequest route)
            || !route.HasTarget) return null;
        return route.CurrentTarget;
    }

    internal bool SharedMovementBudgetExhausted(UnitLegacy unit)
    {
        if (unit == null || !_requestIds.TryGetValue(unit, out int requestId)
            || !_requestRoutes.TryGetValue(requestId, out MovementRequest route))
            return false;
        return route.LastBudgetExhausted;
    }

    internal string SharedMovementDebug(UnitLegacy unit)
    {
        if (unit == null || !_requestIds.TryGetValue(unit, out int requestId)
            || !_requestRoutes.TryGetValue(requestId, out MovementRequest route))
            return "<none>";
        UnitLegacy anchor = RequestAnchor(unit);
        Vec2 anchorTarget = anchor != null && route.HasTarget
            ? route.CurrentTarget + _memberOffsets.GetValueOrDefault(anchor)
            : anchor?.Pos ?? default;
        return route.DebugState + $" anchor={anchor?.SimulationId ?? -1}"
            + $"/{anchor?.Pos} anchorTarget={anchorTarget}"
            + $" anchorDistance={(anchor == null ? -1f : Vec2.Dist(anchor.Pos, anchorTarget)):0.0}";
    }

    internal void CancelRequestPathingWork(World world, int requestId)
    {
        if (_requestRoutes.TryGetValue(requestId, out MovementRequest route))
            world.PathingWork.Cancel(route.EnsureIdentity(world));
    }

    internal void CompleteSharedMovementRefresh(UnitLegacy unit)
    {
        if (unit == null || !_requestIds.TryGetValue(unit, out int requestId)
            || !_requestRoutes.TryGetValue(requestId, out MovementRequest route))
            return;
        route.InstallSuccessfulRefresh();
        _postProcessCounts[requestId] = 0;
    }

    internal bool UpdateSharedMovement(UnitLegacy unit, int tick)
    {
        if (unit?.World == null || !_requestIds.TryGetValue(unit, out int requestId)
            || !_requestRoutes.TryGetValue(requestId, out MovementRequest route))
            return false;
        if (route.EnsureIdentity(unit.World).LastDriveTick == tick) return false;
        _movementMembersScratch.Clear();
        for (int index = 0; index < Members.Count; index++)
        {
            UnitLegacy member = Members[index];
            if (member?.Alive == true && !member.Removed
                && _requestIds.TryGetValue(member, out int memberRequest)
                && memberRequest == requestId
                && _activeOrders.TryGetValue(member, out MovementExecution memberOrder)
                && memberOrder.IsActive)
                _movementMembersScratch.Add(member);
        }
        if (_movementMembersScratch.Count == 0) return false;
        route.BeginBatch(tick);
        UnitLegacy anchor = RequestAnchor(unit);
        if (anchor == null) return false;
        // 119560 does not retain a failed search result across world frames.
        // Preserve the failure for every other member of this same request
        // tick, then rearm only when the next frame actually drives the host.
        War3MovementReservation identity = route.EnsureIdentity(unit.World);
        if (identity.LastDriveTick != tick)
            route.RearmFailedRefresh();
        identity.LastDriveTick = tick;
        identity.LastDriveUnit = unit.SimulationId;
        bool advanceTarget = CanAdvanceSharedTarget(
            requestId, route, _movementMembersScratch, tick);
        Vec2 commandTarget = CommandTarget;
        bool published = route.Update(unit.World, anchor, commandTarget,
            _movementMembersScratch, advanceTarget, tick, GroupExtentForTick(tick), TargetObject);
        if (published)
        {
            _postProcessCounts[requestId] = 0;
            _sharedRouteWaitCounts[requestId] = 0;
        }
        // 1188a0 dispatches a successful 119560 pass to 118c40 when its
        // cursor-zero notification is clear. A reused fine buffer is also a
        // successful pass, even though Update did not publish a new point.
        bool refreshSucceeded = published || route.LastUpdateReusedRoute;
        bool notifyEndpoint = route.LastNotifyEndpoint;
        if (refreshSucceeded && route.LastRefreshEligible && !notifyEndpoint
            && !AgePendingSharedRequest(requestId, route, _movementMembersScratch)
            && route.HasInteriorNativeFineCursor)
        {
            foreach (UnitLegacy member in _movementMembersScratch)
            {
                CLrPath cursor = _activeOrders.GetValueOrDefault(member)?.DebugCursor;
                cursor?.ResetForClusterRearm();
            }
            if (route.RearmPendingFrontier(unit.World))
            {
                _postProcessCounts[requestId] = 0;
                _sharedRouteWaitCounts[requestId] = 0;
                published = true;
            }
        }
        if (!published) return false;

        Vec2 publishedTarget = route.HasTarget ? route.CurrentTarget : commandTarget;
        Vec2 previous = _requestDirections.TryGetValue(requestId, out Vec2 oldDirection)
            ? oldDirection : new Vec2(1f, 0f);
        Vec2 direction = (publishedTarget - anchor.Pos).Normalized;
        if (direction.Length <= 0f) direction = previous;
        _requestDirections[requestId] = direction;
        RebuildRequestTargets(requestId, publishedTarget, _movementMembersScratch);
        return true;
    }

    bool AgePendingSharedRequest(int requestId, MovementRequest route,
        IReadOnlyList<UnitLegacy> activeMembers)
    {
        int arrived = 0;
        int close = 0;
        float nearSquared = CaptainWideRequest ? 16f : 256f;
        foreach (UnitLegacy member in Members)
        {
            if (member == null || _requestIds.GetValueOrDefault(member) != requestId)
                continue;
            if (_pointCompletionGenerations.TryGetValue(member, out int generation)
                && generation == route.Generation)
            {
                arrived++;
                continue;
            }
            if (!activeMembers.Contains(member)) continue;
            Vec2 target = route.CurrentTarget
                + _memberOffsets.GetValueOrDefault(member);
            Vec2 predicted = member.World?.MovementBatch
                ?.PredictedObjectPoint(member) ?? member.Pos;
            Vec2 delta = predicted - target;
            if (delta.X * delta.X + delta.Y * delta.Y < nearSquared)
                close++;
        }
        if (arrived == 0) return true;
        int eligible = RequestMemberCount(requestId) - arrived - close;
        if (_suppressionCooldowns.GetValueOrDefault(requestId) > 0)
            eligible = 0;
        int limit = !CaptainWideRequest ? 99 : route.Protected ? 396 : 198;
        int count = _postProcessCounts.GetValueOrDefault(requestId);
        if (eligible == 0 || count > limit) return false;
        _postProcessCounts[requestId] = count + 1;
        return true;
    }

    // The world request chain visits a live cluster even when none of its
    // members executed an order in this frame. Drive such a request once;
    // member execution remains the earlier path when it did occur.
    internal void DriveUndrivenRequest(int requestId, int tick)
    {
        if (!_requestRoutes.TryGetValue(requestId, out MovementRequest route)
            || route.Identity is War3MovementReservation identity
            && identity.LastDriveTick == tick) return;
        foreach (UnitLegacy member in Members)
            if (member?.Alive == true && !member.Removed
                && _requestIds.TryGetValue(member, out int memberRequest)
                && memberRequest == requestId
                && _activeOrders.TryGetValue(member, out MovementExecution order)
                && order.IsActive)
            {
                UpdateSharedMovement(member, tick);
                return;
            }
        // No live order can retry this request. Its reserved FIFO seat must
        // not outlive its driver, otherwise unrelated requests wait forever.
        foreach (UnitLegacy member in Members)
            if (member?.World != null)
            {
                member.World.PathingWork.Cancel(route.EnsureIdentity(member.World));
                break;
            }
    }

    float GroupExtentForTick(int tick)
    {
        if (_extentCache.Tick == tick) return _extentCache.Value;
        _extentCache.Tick = tick;
        _extentCache.Value = 0f;
        foreach (UnitLegacy member in Members)
            if (member?.Alive == true && !member.Removed
                && _requestIds.ContainsKey(member)
                && _activeOrders.TryGetValue(member, out MovementExecution order)
                && order.IsActive)
                _extentCache.Value = MathF.Max(_extentCache.Value,
                    MathF.Max(member.CollisionSize, 1f));
        return _extentCache.Value;
    }

    bool CanAdvanceSharedTarget(int requestId, MovementRequest route,
        IReadOnlyList<UnitLegacy> members, int tick)
    {
        if (route == null || !route.HasTarget || route.IsFinalTarget
            || members == null || members.Count == 0) return false;
        if (_sharedRouteWaitTicks.GetValueOrDefault(requestId, int.MinValue) == tick)
            return _sharedRouteAdvance.GetValueOrDefault(requestId);
        bool anyCompleted = false;
        bool anyFar = false;
        for (int index = 0; index < members.Count; index++)
        {
            UnitLegacy member = members[index];
            Vec2 target = route.CurrentTarget
                + _memberOffsets.GetValueOrDefault(member);
            Vec2 predicted = member.World?.MovementBatch
                ?.PredictedObjectPoint(member) ?? member.Pos;
            Vec2 delta = predicted - target;
            float distanceSquared = delta.X * delta.X + delta.Y * delta.Y;
            bool pointCompleted = _pointCompletionGenerations.TryGetValue(
                    member, out int completedGeneration)
                    && completedGeneration == route.Generation;
            bool completed = pointCompleted
                    || (distanceSquared <= MovementExecution.NativeMovementArrivalRadius
                        * MovementExecution.NativeMovementArrivalRadius
                        && member.Transform.IsFacingToward(target,
                            MovementExecution.NativeMovementArrivalAngle));
            if (completed) anyCompleted = true;
            else if (!(distanceSquared < (CaptainWideRequest ? 16f : 256f)))
                anyFar = true;
        }
        int waitCount = _sharedRouteWaitCounts.GetValueOrDefault(requestId);
        bool advance = anyCompleted
            && (FormationEnabled || !anyFar || waitCount > 99);
        int nextWait = anyCompleted && !advance ? waitCount + 1 : waitCount;
        _sharedRouteWaitTicks[requestId] = tick;
        _sharedRouteWaitCounts[requestId] = nextWait;
        _sharedRouteAdvance[requestId] = advance;
        return advance;
    }

    internal static (bool Advance, int NextWait) EvaluateFormationAdvance(
        bool formationEnabled,
        IReadOnlyList<(bool Completed, float Distance)> members,
        int waitCount)
    {
        if (members == null || members.Count == 0) return (false, waitCount);
        bool anyCompleted = false;
        bool anyFar = false;
        foreach ((bool completed, float distance) in members)
        {
            if (completed)
            {
                anyCompleted = true;
                continue;
            }
            if (!(distance * distance < 256f)) anyFar = true;
        }
        if (!anyCompleted) return (false, waitCount);
        if (formationEnabled || !anyFar || waitCount > 99)
            return (true, waitCount);
        return (false, waitCount + 1);
    }

    internal bool TryGetRequestDirection(UnitLegacy unit, out Vec2 direction)
    {
        direction = default;
        return unit != null
            && _requestIds.TryGetValue(unit, out int requestId)
            && _requestDirections.TryGetValue(requestId, out direction);
    }

    internal int RequestMemberCount(int requestId)
    {
        int count = 0;
        for (int index = 0; index < Members.Count; index++)
        {
            UnitLegacy member = Members[index];
            if (member != null && _requestIds.GetValueOrDefault(member) == requestId) count++;
        }
        return count;
    }

    internal bool RefreshContactTargets(UnitLegacy unit, int tick)
    {
        if(unit==null||!_requestIds.TryGetValue(unit,out int requestId)
            ||_contactRefreshTicks.GetValueOrDefault(requestId)==tick)return false;
        _contactMembersScratch.Clear();
        for(int index=0;index<Members.Count;index++)
        {
            UnitLegacy member=Members[index];
            if(member?.Alive==true&&!member.Removed
                &&_requestIds.GetValueOrDefault(member)==requestId)
                _contactMembersScratch.Add(member);
        }
        if(_contactMembersScratch.Count<2)return false;
        Vec2 sharedTarget=_requestRoutes.TryGetValue(requestId,
                out MovementRequest route)&&route.HasTarget
            ?route.CurrentTarget:CommandTarget;
        Vec2 centroid=default;
        foreach(UnitLegacy member in _contactMembersScratch)centroid+=member.Pos;
        centroid*=1f/_contactMembersScratch.Count;
        Vec2 direction=(sharedTarget-centroid).Normalized;
        if(direction.Length>0f)_requestDirections[requestId]=direction;
        RebuildRequestTargets(requestId,sharedTarget,_contactMembersScratch);
        _contactRefreshTicks[requestId]=tick;
        return true;
    }

    internal UnitLegacy RequestAnchor(UnitLegacy unit)
    {
        if (unit == null || !_requestIds.TryGetValue(unit, out int requestId))
            return null;
        UnitLegacy capableAnchor = null;
        UnitLegacy fallbackAnchor = null;
        float capableDistanceSquared = float.PositiveInfinity;
        float fallbackDistanceSquared = float.PositiveInfinity;
        for (int index = 0; index < Members.Count; index++)
        {
            UnitLegacy member = Members[index];
            if (member == null || !member.Alive || member.Removed
                || _completed.Contains(member)
                || !_requestIds.TryGetValue(member, out int memberRequest)
                || memberRequest != requestId) continue;
            float distanceSquared = NativeFormationDistance.Squared(
                member.Pos, CommandTarget);
            if (_routeCapable.GetValueOrDefault(member, true))
            {
                if (!(distanceSquared < capableDistanceSquared)) continue;
                capableAnchor = member;
                capableDistanceSquared = distanceSquared;
            }
            else
            {
                if (!(distanceSquared < fallbackDistanceSquared)) continue;
                fallbackAnchor = member;
                fallbackDistanceSquared = distanceSquared;
            }
        }
        return capableAnchor ?? fallbackAnchor;
    }

    internal static UnitLegacy SelectNativeAnchor(IReadOnlyList<UnitLegacy> members,
        Func<UnitLegacy, Vec2> reference, Func<UnitLegacy, bool> routeCapable)
    {
        UnitLegacy capableAnchor = null;
        UnitLegacy fallbackAnchor = null;
        float capableDistanceSquared = float.PositiveInfinity;
        float fallbackDistanceSquared = float.PositiveInfinity;
        if (members == null || reference == null || routeCapable == null)
            return null;
        foreach (UnitLegacy member in members)
        {
            if (member == null) continue;
            float distanceSquared = NativeFormationDistance.Squared(
                member.Pos, reference(member));
            if (routeCapable(member))
            {
                if (!(distanceSquared < capableDistanceSquared)) continue;
                capableAnchor = member;
                capableDistanceSquared = distanceSquared;
            }
            else
            {
                if (!(distanceSquared < fallbackDistanceSquared)) continue;
                fallbackAnchor = member;
                fallbackDistanceSquared = distanceSquared;
            }
        }
        return capableAnchor ?? fallbackAnchor;
    }

    internal bool CanSelectSuppressed(int requestId)
    {
        if (FormationEnabled) return false;
        if (_suppressionCooldowns.TryGetValue(requestId, out int remaining)
            && remaining > 0)
        {
            _suppressionCooldowns[requestId] = remaining - 1;
            return false;
        }
        bool memberGateFailed=false;
        for(int index=0;index<Members.Count;index++)
        {
            UnitLegacy member=Members[index];
            if(member!=null&&_requestIds.GetValueOrDefault(member,-1)==requestId
                &&_activeOrders.TryGetValue(member,out MovementExecution order)
                &&order.BlocksGroupSuppression)
            {
                memberGateFailed=true;
                break;
            }
        }
        if(memberGateFailed)
        {
            // Store the value after 1188a0's same-frame tail decrement.
            _suppressionCooldowns[requestId]=0x41;
            return false;
        }
        if (!_adjustedTargetRequests.Contains(requestId)) return true;
        _suppressionCooldowns[requestId] = 0x41;
        return false;
    }

    static MovementGroup()
    {
    }

    internal Vec2 MemberTarget(UnitLegacy unit, Vec2 sharedTarget)
    {
        if (unit == null) return sharedTarget;
        if (_requestIds.TryGetValue(unit, out int requestId)
            && _requestRoutes.TryGetValue(requestId, out MovementRequest route)
            && route.HasTarget)
            sharedTarget = route.CurrentTarget;
        return _memberOffsets.TryGetValue(unit, out Vec2 offset)
            ? sharedTarget + offset : sharedTarget;
    }

    internal Vec2 FinalMemberTarget(UnitLegacy unit) => unit != null
        && _memberOffsets.TryGetValue(unit, out Vec2 offset)
            ? CommandTarget + offset : CommandTarget;

    internal bool IsSharedMovementFinal(UnitLegacy unit)
    {
        if (unit == null || !_requestIds.TryGetValue(unit, out int requestId)
            || !_requestRoutes.TryGetValue(requestId, out MovementRequest route))
            return true;
        return !route.HasTarget || route.IsFinalTarget;
    }

    internal bool SharedMovementTargetIsConnector(UnitLegacy unit)
    {
        if (unit == null || !_requestIds.TryGetValue(unit, out int requestId)
            || !_requestRoutes.TryGetValue(requestId, out MovementRequest route))
            return false;
        return route.HasTarget && route.CurrentTargetIsConnector;
    }

    void RebuildRequestTargets(int requestId, Vec2 sharedTarget,
        IReadOnlyList<UnitLegacy> members)
    {
        _adjustedTargetRequests.Remove(requestId);
        if (SuppressMemberOffsets)
        {
            foreach (UnitLegacy member in members)
                _memberOffsets[member] = default;
            return;
        }
        List<UnitLegacy> ordered = _formationOrderLists.Count > 0
            ? _formationOrderLists.Pop() : new List<UnitLegacy>();
        try
        {
            MovementFormationOffsets.BuildInto(members, _requestDirections[requestId],
                _memberOffsets, ordered);
            foreach (UnitLegacy unit in ordered)
            {
                Vec2 offset = _memberOffsets[unit];
                Vec2 proposed = sharedTarget + offset;
                Vec2 point = MovementRequestDistance.ValidateFormationTarget(unit, sharedTarget,
                    proposed, out bool adjusted);
                (Vec2 Point,bool Adjusted) acceptedFormation = (point, adjusted);
                if (acceptedFormation.Adjusted) _adjustedTargetRequests.Add(requestId);
                _memberOffsets[unit] = acceptedFormation.Point - sharedTarget;
                if (FormationLogEnabled)
                    {}
                if (FormationLogEnabled
                    && members.Count > 0 && members[0].World != null)
                    {}
            }
        }
        finally
        {
            ordered.Clear();
            _formationOrderLists.Push(ordered);
        }
        if (_adjustedTargetRequests.Contains(requestId))
            _suppressionCooldowns[requestId] = 0x42;
    }

    internal void AdvancePostProcess(UnitLegacy unit, int tick)
    {
        if (unit == null || !_requestIds.TryGetValue(unit, out int requestId)) return;
        PrepareTargetObjectLifecycle(unit, requestId, tick);
        if (_requestRoutes.TryGetValue(requestId, out MovementRequest route))
            route.BeginBatch(tick);
        if (_postProcessTicks.TryGetValue(requestId, out int lastTick) && lastTick == tick)
            return;
        if (TargetObject != null
            && _targetObjectTicks.GetValueOrDefault(requestId) <= 0x20)
        {
            _postProcessTicks[requestId] = tick;
            return;
        }
        if (_completionResetTicks.TryGetValue(requestId, out int resetTick)
            && resetTick < tick)
        {
            _postProcessCounts[requestId] = 0;
            _completionResetTicks.Remove(requestId);
        }
        _postProcessTicks[requestId] = tick;
        _postProcessCounts.TryGetValue(requestId, out int count);
        _postProcessCounts[requestId] = count + 1;
    }

    void PrepareTargetObjectLifecycle(UnitLegacy unit, int requestId, int tick)
    {
        if (_preparedTargetTicks.TryGetValue(requestId, out int prepared)
            && prepared == tick) return;
        _preparedTargetTicks[requestId] = tick;
        if (TargetObject == null)
        {
            _targetObjectTicks[requestId] = 0;
            _targetFallbackLatched.Remove(requestId);
            return;
        }

        bool accepted = !TargetObject.Removed && !TargetObject.IsBuilding;
        if (accepted)
        {
            _targetObjectTicks[requestId] =
                _targetObjectTicks.GetValueOrDefault(requestId) + 1;
            return;
        }

        _targetObjectTicks[requestId] = 0;
        _targetFallbackLatched.Add(requestId);
    }

    internal int TargetObjectTicks(UnitLegacy unit) =>
        unit != null && _requestIds.TryGetValue(unit, out int requestId)
            ? _targetObjectTicks.GetValueOrDefault(requestId) : 0;

    internal bool TargetFallbackLatched(UnitLegacy unit) =>
        unit != null && _requestIds.TryGetValue(unit, out int requestId)
            && _targetFallbackLatched.Contains(requestId);

    internal bool CanResetSpecialTerminal(UnitLegacy unit, int tick,
        bool specialTerminal, bool awayFromTarget)
    {
        if (!specialTerminal || !awayFromTarget || unit == null
            || !_requestIds.TryGetValue(unit, out int requestId)) return false;
        _postProcessCounts.TryGetValue(requestId, out int count);
        if (count >= 0x14) return false;
        int members = 0;
        foreach ((UnitLegacy candidate, int candidateRequest) in _requestIds)
        {
            if (candidateRequest != requestId) continue;
            // A member completed earlier in this same sequential project tick
            // still belonged to the native batch whose count was snapshotted.
            if (!_completed.Contains(candidate)
                || (_completionTicks.TryGetValue(candidate, out int completedTick)
                    && completedTick == tick))
                members++;
        }
        return members > 1;
    }

    internal bool AcknowledgeSharedPointTerminal(UnitLegacy unit)
    {
        if (unit == null || !_requestIds.TryGetValue(unit, out int requestId)
            || !_requestRoutes.TryGetValue(requestId, out MovementRequest route)
            || !route.HasTarget) return false;
        if (_pointCompletionGenerations.TryGetValue(unit, out int generation)
            && generation == route.Generation) return false;
        _pointCompletionGenerations[unit] = route.Generation;
        return true;
    }

    internal bool IsSharedPointComplete(UnitLegacy unit)
    {
        return unit != null && _requestIds.TryGetValue(unit, out int requestId)
            && _requestRoutes.TryGetValue(requestId, out MovementRequest route)
            && route.HasTarget
            && _pointCompletionGenerations.TryGetValue(unit, out int generation)
            && generation == route.Generation;
    }

    internal bool SharedMovementRefreshFailed(UnitLegacy unit)
    {
        if (unit == null || !_requestIds.TryGetValue(unit, out int requestId)
            || !_requestRoutes.TryGetValue(requestId, out MovementRequest route))
            return true;
        return route.LastRefreshFailed;
    }

    internal bool SharedMovementNotifyEndpoint(UnitLegacy unit)
    {
        if (unit == null || !_requestIds.TryGetValue(unit, out int requestId)
            || !_requestRoutes.TryGetValue(requestId, out MovementRequest route))
            return false;
        return route.LastNotifyEndpoint;
    }

    internal int PostProcessCount(UnitLegacy unit) =>
        unit != null && _requestIds.TryGetValue(unit, out int requestId)
            && _postProcessCounts.TryGetValue(requestId, out int count) ? count : 0;

    internal string DescribeRequestLifetime(int requestId)
    {
        War3DescriptionOutcome outcome = new();
        UnitLegacy first = Members.FirstOrDefault(u => u?.World != null);
        if (first?.World?.SceneRef.Entity is { } scene)
            ET.EventSystem.Instance.Publish(scene, new War3GroupHostDescription { Group = this, RequestId = requestId, Outcome = outcome });
        return (outcome.Text ?? "") + ";" + string.Join(";",
            Members.Where(u => _requestIds.GetValueOrDefault(u, -1) == requestId)
                .Select(u => $"u{u.SimulationId} alive={u.Alive} removed={u.Removed} "
                + $"active={_activeOrders.TryGetValue(u, out var order)} "
                + $"mover={(order==null?"":order.DescribeOwner())} current={u.Current?.GetType().Name}"));
    }

    internal void Finish(UnitLegacy unit, bool interrupted)
    {
        if (unit == null) return;
        if (_activeOrders.Remove(unit, out MovementExecution order)
            && _requestIds.TryGetValue(unit, out int activeRequestId))
            if (unit.World?.SceneRef.Entity is { } unregisterScene)
                ET.EventSystem.Instance.Publish(unregisterScene, new War3GroupedOrderUnregister
                {
                    Unit = unit,
                    Group = this,
                    RequestId = activeRequestId,
                    Execution = order,
                });
        if (interrupted)
        {
            _completed.Remove(unit);
            _completionTicks.Remove(unit);
        }
        else if (Contains(unit))
        {
            _completed.Add(unit);
            int tick = unit.World?.MovementTick ?? 0;
            _completionTicks[unit] = tick;
            if (_requestIds.TryGetValue(unit, out int requestId))
                _completionResetTicks[requestId] = tick;
        }
    }
}
