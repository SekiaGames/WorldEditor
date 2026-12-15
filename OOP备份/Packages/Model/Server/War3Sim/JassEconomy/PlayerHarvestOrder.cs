using System;
using System.Collections.Generic;
using ET.OpenWC3.Pathing;

namespace ET.OpenWC3.Game;

public sealed partial class JassGameNatives
{
    public sealed class PlayerHarvestOrder : COrder
    {
        public const int OrderHarvest = 852018;
        public const int OrderResume = 852017;
        public const float ReachRange = 120f;
        public const float HallStandOff = 160f;
        public const float TreeStandOff = 60f;
        public const float Interval = 1.1f;
        public const int Capacity = 10;

        public enum Phase { ToResource, RetryLumber, WaitingForMine, MiningInside, FacingResource, Harvesting, ToHome }

        public Phase Current { get; internal set; } = Phase.ToResource;

        public bool ReturnOnly { get; init; }
        public UnitLegacy ReturnReceiver { get; set; }
        public bool ReturnCargoOnStart { get; init; }

        internal readonly EntityRef<JassGameNatives> _ownerRef;
        internal JassGameNatives _owner => _ownerRef.Entity;
        internal readonly UnitLegacy _mine;
        internal readonly bool _returnGold;
        internal readonly int _workerId;
        internal readonly bool _goldChannel;
        internal readonly bool _acolyteChannel;
        internal readonly bool _wispGoldChannel;
        internal readonly bool _wispLumberChannel;
        internal int _treeId;
        internal MovementExecution _move;
        internal Vec2 _goal;
        internal CPathingFootprint? _minePath;
        internal float _timer;

        internal PlayerHarvestOrder(JassGameNatives owner, UnitLegacy worker, UnitLegacy mine, int treeId)
        {
            _ownerRef = owner;
            _mine = mine;
            _treeId = treeId;
            _workerId = worker?.SimulationId ?? -1;
            _returnGold = worker?.HarvestCargoGold == true;
            _acolyteChannel = mine != null && JassHarvestSystem.HasAcolyteHarvest(worker)
                && JassHarvestSystem.IsHauntedMine(mine);
            _wispGoldChannel = mine != null && JassHarvestSystem.HasWispHarvest(worker)
                && JassHarvestSystem.IsEntangledMine(mine);
            _goldChannel = _acolyteChannel || _wispGoldChannel;
            _wispLumberChannel = mine == null && JassHarvestSystem.HasWispHarvest(worker);
            JassOrderId = mine != null ? OrderHarvest : OrderResume;
        }

        internal bool _insideMine;
        internal bool _joinedChannel;
        internal int _channelSlot = -1;
        internal bool _wispTreeClaim;
        internal bool _mountedTree;
        internal Vec2 _wispDismountPosition;
        internal EntityRef<War3SpecialEffect> _wispTreeEffect;
        internal bool _wispPathingWasEnabled;
        internal int _arrivalRetries;
        internal int _approachTicks;
        internal bool _collisionDisabled;
        internal bool _startApplied;
        internal CPathingFootprint? _homePath;
        internal Vec2 _homeTarget;
        internal int _homeTicks;
        internal int _homeRetries;
        internal Vec2 _homeGoal;
        internal bool _homeGoalValid;
        internal Vec2 _lastPos;
        internal int _stuckTicks;
        internal bool _wasHidden, _wasInvulnerable, _wasUntargetable, _pathingWasEnabled;

        public bool Gold => ReturnOnly ? _returnGold : _mine != null;

        public string HarvestWorkAnimation => Current == Phase.Harvesting && _goldChannel ? "Stand"
            : Current == Phase.Harvesting && !_wispLumberChannel && !_goldChannel ? "Attack"
            : null;

        public int WorkAnimationRestartVersion => _workAnimationVersion;

        public string WorkAnimationFollowup => HarvestWorkAnimation == "Attack" ? "Stand" : null;

        [StaticField]
        static readonly string[] AcolyteGoldAnimationTags = { "Work", "Gold" };

        public IReadOnlyCollection<string> WorkAnimationSecondaryTags =>
            Current == Phase.Harvesting && _acolyteChannel
                ? AcolyteGoldAnimationTags
                : Array.Empty<string>();

        public int ChannelSlot => _channelSlot;

        public bool IsAcolyteChanneling =>
            _acolyteChannel && Current == Phase.Harvesting && _channelSlot >= 0;

        public bool IsWispMounted =>
            _wispLumberChannel && _mountedTree && Current == Phase.Harvesting;

        internal int _workAnimationVersion;

        public int TreeId => _treeId;

        public UnitLegacy Mine => _mine;

        public int CurrentJassOrderId => JassOrderId;

        public bool IsReturning => Current == Phase.ToHome;

        internal string DebugState => $"{Current}"
            + $"|m={(_move == null ? "-" : (_move.IsActive ? "a" : "i"))}"
            + $"{(_move.HasSustainedNoProgress ? "N" : "")}"
            + $"{(_move.AbandonedByUnitBlock ? "U" : "")}"
            + $"{(_move.AbandonedByFriendlyBlock ? "F" : "")}"
            + $"{(_move.TerrainGiveUp ? "T" : "")}"
            + $"{(_move.LastPlanSuppressed ? "P" : "")}"
            + $"{(_move.InitialCoarseBudgetExhausted ? "B" : "")}"
            + $"|r={_arrivalRetries}/{_homeRetries}";

        internal static Vec2 Towards(Vec2 from, Vec2 target, float standOff)
        {
            float dx = from.X - target.X;
            float dy = from.Y - target.Y;
            float length = MathF.Sqrt(dx * dx + dy * dy);
            if (length < 0.01f) return target;
            return new Vec2(target.X + dx / length * standOff, target.Y + dy / length * standOff);
        }

        [StaticField]
        internal static readonly HashSet<string> HallIds = new(StringComparer.OrdinalIgnoreCase)
        {
            "htow", "hkee", "hcas", "ogre", "ostr", "ofrt", "etol", "etoa", "etoe", "unpl", "unp1", "unp2",
        };
    }
}
