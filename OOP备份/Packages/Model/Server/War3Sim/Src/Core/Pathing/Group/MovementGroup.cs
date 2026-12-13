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
    internal struct GroupSequences
    {
        public int NextRequestId;
    }
    internal GroupSequences _sequences;
    internal readonly HashSet<UnitLegacy> _completed = new();
    internal readonly Dictionary<UnitLegacy, bool> _routeCapable = new();
    internal readonly Dictionary<UnitLegacy, int> _requestIds = new();
    internal readonly Dictionary<UnitLegacy, MovementExecution> _activeOrders = new();
    internal readonly Dictionary<int, Vec2> _requestDirections = new();
    internal readonly Dictionary<int, MovementRequest> _requestRoutes = new();
    internal readonly Dictionary<UnitLegacy, Vec2> _memberOffsets = new();
    internal readonly HashSet<int> _adjustedTargetRequests = new();
    internal readonly Dictionary<int, int> _suppressionCooldowns = new();
    internal readonly Dictionary<int, int> _sharedRouteWaitCounts = new();
    internal readonly Dictionary<int, int> _sharedRouteWaitTicks = new();
    internal readonly Dictionary<int, bool> _sharedRouteAdvance = new();
    internal readonly Dictionary<int, int> _postProcessCounts = new();
    internal readonly Dictionary<int, int> _postProcessTicks = new();
    internal readonly Dictionary<int, int> _completionResetTicks = new();
    internal readonly Dictionary<UnitLegacy, int> _completionTicks = new();
    internal readonly Dictionary<UnitLegacy, int> _pointCompletionGenerations = new();
    internal readonly Dictionary<int, int> _targetObjectTicks = new();
    internal readonly HashSet<int> _targetFallbackLatched = new();
    internal readonly Dictionary<int, int> _preparedTargetTicks = new();
    internal readonly Dictionary<UnitLegacy, bool> _entryPlanningComplete = new();
    internal readonly Dictionary<int, int> _preparedPlanningTicks = new();
    internal readonly Dictionary<int, HashSet<UnitLegacy>> _preparedSuppressed = new();
    internal readonly Dictionary<int, int> _contactRefreshTicks = new();
    // 请求 -> (成员 -> 该成员的同请求忽略集合)。成员关系在 BuildSpatialRequests 内固定。
    internal readonly Dictionary<int, Dictionary<UnitLegacy, HashSet<UnitLegacy>>> _requestIgnoreCache = new();
    internal readonly List<UnitLegacy> _movementMembersScratch = new();
    internal readonly List<UnitLegacy> _presenceMembersScratch = new();
    internal readonly List<UnitLegacy> _contactMembersScratch = new();
    internal readonly List<CPrCluster.SuppressionCandidate>
        _suppressionCandidatesScratch = new();
    internal readonly Stack<List<UnitLegacy>> _formationOrderLists = new();
    internal struct GroupExtentCache
    {
        public int Tick;
        public float Value;
    }
    internal GroupExtentCache _extentCache = new() { Tick = int.MinValue };

    public int Id { get; }
    public Vec2 GroupTarget { get; internal set; }
    public bool FormationEnabled { get; }
    public bool SuppressMemberOffsets { get; }
    public bool CaptainWideRequest { get; }
    public UnitLegacy TargetObject { get; internal set; }
    public List<UnitLegacy> Members { get; } = new();
    public int RequestCount { get; internal set; }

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



    internal void AssignNearby(UnitLegacy source, int requestId, UnitLegacy[] slots, HashSet<UnitLegacy> unassigned)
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




























        internal void CompleteSharedMovementRefresh(UnitLegacy unit)
    {
        if (unit == null || !_requestIds.TryGetValue(unit, out int requestId)
            || !_requestRoutes.TryGetValue(requestId, out MovementRequest route))
            return;
        route.InstallSuccessfulRefresh();
        _postProcessCounts[requestId] = 0;
    }



    internal bool AgePendingSharedRequest(int requestId, MovementRequest route,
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
        int eligible = this.RequestMemberCount(requestId) - arrived - close;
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


    internal float GroupExtentForTick(int tick)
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

    internal bool CanAdvanceSharedTarget(int requestId, MovementRequest route,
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



    static MovementGroup()
    {
    }









    internal void RebuildRequestTargets(int requestId, Vec2 sharedTarget,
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



    internal void PrepareTargetObjectLifecycle(UnitLegacy unit, int requestId, int tick)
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

    }
