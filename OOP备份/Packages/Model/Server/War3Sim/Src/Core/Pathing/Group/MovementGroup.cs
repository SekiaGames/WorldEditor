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
    // 请求 -> (成员 -> 该成员的同请求忽略集合)。成员关系在 BuildSpatialRequests 内固定。

    internal EntityRef<MovementGroupStorage> _storageRef;
    internal World World { get; private set; }
    internal MovementGroupStorage _storage
    {
        get
        {
            if (_storageRef.Entity is { } bound) return bound;
            World ??= Members.Count > 0 ? Members[0]?.World : null;
            World ??= TargetObject?.World;
            if (World?.Scene is { } scene)
            {
                _storageRef = scene.AddChild<MovementGroupStorage>();
                return _storageRef.Entity;
            }
            return null;
        }
    }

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

        internal void CompleteSharedMovementRefresh(UnitLegacy unit)
    {
        if (unit == null || !_storage._requestIds.TryGetValue(unit, out int requestId)
            || !_storage._requestRoutes.TryGetValue(requestId, out MovementRequest route))
            return;
        route.InstallSuccessfulRefresh();
        _storage._postProcessCounts[requestId] = 0;
    }

    // The world request chain visits a live cluster even when none of its
    // members executed an order in this frame. Drive such a request once;
    // member execution remains the earlier path when it did occur.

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
        _storage._adjustedTargetRequests.Remove(requestId);
        if (SuppressMemberOffsets)
        {
            foreach (UnitLegacy member in members)
                _storage._memberOffsets[member] = default;
            return;
        }
        List<UnitLegacy> ordered = _storage._formationOrderLists.Count > 0
            ? _storage._formationOrderLists.Pop() : new List<UnitLegacy>();
        try
        {
            MovementFormationOffsets.BuildInto(members, _storage._requestDirections[requestId],
                _storage._memberOffsets, ordered);
            foreach (UnitLegacy unit in ordered)
            {
                Vec2 offset = _storage._memberOffsets[unit];
                Vec2 proposed = sharedTarget + offset;
                Vec2 point = MovementRequestDistance.ValidateFormationTarget(unit, sharedTarget,
                    proposed, out bool adjusted);
                (Vec2 Point,bool Adjusted) acceptedFormation = (point, adjusted);
                if (acceptedFormation.Adjusted) _storage._adjustedTargetRequests.Add(requestId);
                _storage._memberOffsets[unit] = acceptedFormation.Point - sharedTarget;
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
            _storage._formationOrderLists.Push(ordered);
        }
        if (_storage._adjustedTargetRequests.Contains(requestId))
            _storage._suppressionCooldowns[requestId] = 0x42;
    }

    internal void PrepareTargetObjectLifecycle(UnitLegacy unit, int requestId, int tick)
    {
        if (_storage._preparedTargetTicks.TryGetValue(requestId, out int prepared)
            && prepared == tick) return;
        _storage._preparedTargetTicks[requestId] = tick;
        if (TargetObject == null)
        {
            _storage._targetObjectTicks[requestId] = 0;
            _storage._targetFallbackLatched.Remove(requestId);
            return;
        }

        bool accepted = !TargetObject.Removed && !TargetObject.IsBuilding;
        if (accepted)
        {
            _storage._targetObjectTicks[requestId] =
                _storage._targetObjectTicks.GetValueOrDefault(requestId) + 1;
            return;
        }

        _storage._targetObjectTicks[requestId] = 0;
        _storage._targetFallbackLatched.Add(requestId);
    }

            internal bool CanResetSpecialTerminal(UnitLegacy unit, int tick,
        bool specialTerminal, bool awayFromTarget)
    {
        if (!specialTerminal || !awayFromTarget || unit == null
            || !_storage._requestIds.TryGetValue(unit, out int requestId)) return false;
        _storage._postProcessCounts.TryGetValue(requestId, out int count);
        if (count >= 0x14) return false;
        int members = 0;
        foreach ((UnitLegacy candidate, int candidateRequest) in _storage._requestIds)
        {
            if (candidateRequest != requestId) continue;
            // A member completed earlier in this same sequential project tick
            // still belonged to the native batch whose count was snapshotted.
            if (!_storage._completed.Contains(candidate)
                || (_storage._completionTicks.TryGetValue(candidate, out int completedTick)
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
            Members.Where(u => _storage._requestIds.GetValueOrDefault(u, -1) == requestId)
                .Select(u => $"u{u.SimulationId} alive={u.Alive} removed={u.Removed} "
                + $"active={_storage._activeOrders.TryGetValue(u, out var order)} "
                + $"mover={(order==null?"":order.DescribeOwner())} current={u.Current?.GetType().Name}"));
    }

    }
