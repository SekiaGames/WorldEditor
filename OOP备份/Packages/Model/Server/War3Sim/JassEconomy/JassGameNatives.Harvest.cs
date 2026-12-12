using System;
using System.Collections.Generic;
using System.Linq;
using ET.OpenWC3.Pathing;

namespace ET.OpenWC3.Game;


public sealed partial class JassGameNatives
{
    internal static System.Collections.Generic.Dictionary<int, PlayerHarvestOrder> WispClaims(JassGameNatives owner)
    {
        return owner?.World?.WorldEntityState?.HarvestClaims()?.WispTreeClaims;
    }


    public void IssueHarvest(UnitLegacy worker, UnitLegacy mine)
    {
        if (worker == null || mine == null || !CanHarvestGold(worker, mine)) return;
        worker.Issue(HarvestOrders.Create(this, worker, mine, -1));
    }

    public void IssueLumber(UnitLegacy worker, int treeId)
    {
        if (worker == null || treeId < 0) return;
        worker.Issue(HarvestOrders.Create(this, worker, null, treeId));
    }

    public bool IssuePlayerHarvest(UnitLegacy worker, UnitLegacy target, Vec2 point, bool queued = false)
    {
        if (target?.ResourceAmount > 0)
        {
            if (!CanHarvestGold(worker, target)) return false;
            var order = HarvestOrders.Create(this, worker, target, -1);
            if (queued) worker.Issue(order, true);
            else worker.ForceIssue(order);
            return true;
        }
        return false;
    }

    public bool IssuePlayerReturnResources(UnitLegacy worker, UnitLegacy receiver = null)
    {
        if (!CanHarvest(worker) || worker.HarvestCargo <= 0) return false;
        receiver ??= FindHarvestDropOff(worker, worker.HarvestCargoGold, worker.Pos);
        if (receiver == null || receiver.PlayerId != worker.PlayerId) return false;
        worker.ForceIssue(HarvestOrders.CreateReturn(this, worker, receiver));
        return true;
    }

    public bool IssuePlayerResumeHarvest(UnitLegacy worker)
    {
        if (!CanHarvest(worker)) return false;
        if (worker.HarvestCargo > 0) return IssuePlayerReturnResources(worker);
        return worker.Current is PlayerHarvestOrder;
    }

    public static bool IsHarvestAbility(Ability ability)
    {
        if (ability == null) return false;
        if (ability is RuntimeHarvestAbility) return true;
        string order = ability.OrderId ?? "";
        if (order.Equals("harvest", StringComparison.OrdinalIgnoreCase)
            || order.Equals("autoharvestgold", StringComparison.OrdinalIgnoreCase)
            || order.Equals("autoharvestlumber", StringComparison.OrdinalIgnoreCase)
            || order.Equals("resumeharvesting", StringComparison.OrdinalIgnoreCase)
            || order.Equals("wispharvest", StringComparison.OrdinalIgnoreCase)
            || order.Equals("acolyteharvest", StringComparison.OrdinalIgnoreCase)) return true;
        string baseId = AbilityBase(ability);
        return baseId.Equals("Ahar", StringComparison.OrdinalIgnoreCase)
            || baseId.Equals("Ahrl", StringComparison.OrdinalIgnoreCase)
            || baseId.Equals("Aaha", StringComparison.OrdinalIgnoreCase)
            || baseId.Equals("Awha", StringComparison.OrdinalIgnoreCase);
    }

    bool CanHarvest(UnitLegacy worker) =>
        worker != null && worker.Alive && worker.GetAbility<RuntimeHarvestAbility>() != null;

    internal static string AbilityBase(Ability ability) =>
        RuntimeAbilityNumbers.ResolveBaseCode(ability?.ObjectData);

    static bool HasAbilityBase(UnitLegacy worker, string baseId)
    {
        var abilities = worker?.Abilities.Items;
        for (int index = 0; abilities != null && index < abilities.Count; index++)
            if (AbilityBase(abilities[index]).Equals(baseId, StringComparison.OrdinalIgnoreCase))
                return true;
        return false;
    }

    internal static bool HasAcolyteHarvest(UnitLegacy worker) => HasAbilityBase(worker, "Aaha");
    internal static bool HasWispHarvest(UnitLegacy worker) => HasAbilityBase(worker, "Awha");
    internal static bool HasGhoulLumber(UnitLegacy worker) => HasAbilityBase(worker, "Ahrl");

    // 背在身上的金袋/木料是模型里的独立 geoset，靠序列名区分（Walk Gold / Stand Gold…）。
    // 只有真正能看见货物的采集者才带标签：食尸鬼伐木或带 Ahar 的工人。
    internal static bool CarriesVisibleHarvestBundle(UnitLegacy worker) =>
        HasGhoulLumber(worker) || HasAbilityBase(worker, "Ahar");

    public string HarvestAnimationTag(UnitLegacy worker) =>
        worker != null && worker.Alive && !worker.Removed
            && worker.HarvestCargo > 0 && CarriesVisibleHarvestBundle(worker)
                ? worker.HarvestCargoGold ? "Gold" : "Lumber"
                : null;

    internal static bool IsHauntedMine(UnitLegacy mine) =>
        GoldMineIdentity.Kind(mine) == GoldMineKind.Haunted;

    internal static bool IsEntangledMine(UnitLegacy mine) =>
        GoldMineIdentity.Kind(mine) == GoldMineKind.Entangled;

    internal bool CanHarvestGold(UnitLegacy worker, UnitLegacy mine)
    {
        if (!CanHarvest(worker) || mine == null) return false;
        GoldMineKind kind = GoldMineIdentity.Kind(mine);
        if (HasAcolyteHarvest(worker))
            return kind == GoldMineKind.Haunted && mine.PlayerId == worker.PlayerId;
        if (HasWispHarvest(worker))
            return kind == GoldMineKind.Entangled && mine.PlayerId == worker.PlayerId;
        if (HasGhoulLumber(worker)) return false;
        return kind == GoldMineKind.Ordinary;
    }

    internal Ability HarvestAbility(UnitLegacy worker)
    {
        var abilities = worker?.Abilities.Items;
        for (int index = 0; abilities != null && index < abilities.Count; index++)
            if (abilities[index] is RuntimeHarvestAbility) return abilities[index];
        return null;
    }

    Ability GoldMineAbility(UnitLegacy mine) => GoldMineIdentity.ResourceAbility(mine);

    internal int GoldMineCapacity(UnitLegacy mine)
    {
        int capacity = GoldMineAbility(mine)?.GetLevelInt("DataC", fallback: 0) ?? 0;
        if (capacity <= 0)
        {
            var abilities = mine?.Abilities.Items;
            for (int index = 0; abilities != null && index < abilities.Count; index++)
            {
                if (!AbilityBase(abilities[index]).Equals("Aenc", StringComparison.OrdinalIgnoreCase))
                    continue;
                capacity = abilities[index].GetLevelInt("DataA", fallback: 0);
                break;
            }
        }
        if (capacity <= 0)
            capacity = IsHauntedMine(mine) || IsEntangledMine(mine) ? 5 : 1;
        return Math.Clamp(capacity, 1, IsHauntedMine(mine) ? 8 : 32);
    }

    internal float GoldMineDuration(UnitLegacy mine)
    {
        float duration = GoldMineAbility(mine)?.GetLevelFloat("DataB", fallback: 1f) ?? 1f;
        return duration > 0f ? MathF.Max(0.01f, duration) : 1f;
    }

    int GoldMineAmount(UnitLegacy mine) =>
        Math.Max(1, GoldMineAbility(mine)?.GetLevelInt("DataA", fallback: 10) ?? 10);

    internal float GoldMineChannelRadius(UnitLegacy mine) =>
        MathF.Max(64f, GoldMineAbility(mine)?.GetLevelFloat("DataD", fallback: 200f) ?? 200f);

    internal int GoldPerTrip(UnitLegacy worker) =>
        Math.Max(1, HarvestAbility(worker)?.GetLevelInt("DataC", fallback: 10) ?? 10);

    internal int WispLumberPerSwing(UnitLegacy worker) =>
        Math.Max(1, HarvestAbility(worker)?.GetLevelInt("DataA", fallback: 5) ?? 5);

    internal float WispLumberInterval(UnitLegacy worker)
    {
        float duration = HarvestAbility(worker)?.GetLevelFloat("Dur", fallback: 8f) ?? 8f;
        return MathF.Max(0.1f, duration);
    }

    internal void DepositHarvest(UnitLegacy worker, bool gold, int amount)
    {
        if (worker == null || amount <= 0) return;
        amount *= (int)LauncherTuning.HarvestYieldScale;
        int playerId = worker.PlayerId;
        if (gold)
        {
            int credited = Math.Max(0, OrdersAndItems.AdjustGold(amount, this.CurrentFoodUsed(playerId),
                World.GameplayConfig));
            this.AddResources(playerId, credited, 0);
            this.RecordHarvestScore(playerId, true, amount, credited);
            if (credited > 0) ShowResource(worker, credited, false);
        }
        else
        {
            this.AddResources(playerId, 0, amount);
            this.RecordHarvestScore(playerId, false, amount, amount);
            ShowResource(worker, amount, true);
        }
    }

    UnitLegacy FindHarvestDropOff(UnitLegacy worker, bool gold, Vec2 from, UnitLegacy excluded = null)
    {
        UnitLegacy best = null;
        float bestDistance = float.MaxValue;
        IReadOnlyList<UnitLegacy> units = worker?.World?.Units;
        if (units == null) return null;
        for (int index = 0; index < units.Count; index++)
        {
            UnitLegacy unit = units[index];
            if (unit == null || ReferenceEquals(unit, excluded) || !unit.Alive || !unit.IsBuilding) continue;
            if (unit.PlayerId != worker.PlayerId) continue;
            if (!AcceptsHarvestReturn(unit, gold)) continue;
            float distance = HarvestGeometry.Square(worker.Pos, unit.Pos);
            if (distance >= bestDistance) continue;
            bestDistance = distance;
            best = unit;
        }
        return best;
    }

    internal UnitLegacy FindHarvestDropOffForReview(UnitLegacy worker, bool gold, Vec2 center) =>
        FindHarvestDropOff(worker, gold, center);

    internal UnitLegacy FindHarvestRetryDropOff(UnitLegacy worker, bool gold, UnitLegacy previous) =>
        FindHarvestDropOff(worker, gold, worker.Pos, previous)
        ?? FindHarvestDropOff(worker, gold, worker.Pos);

    internal static bool AcceptsHarvestReturn(UnitLegacy unit, bool gold)
    {
        if (unit?.Alive != true || unit.Removed || !unit.IsBuilding
            || unit.GetAbility<ConstructionProgress>() != null) return false;
        var abilities = unit.Abilities.Items;
        for (int index = 0; index < abilities.Count; index++)
        {
            Ability ability = abilities[index];
            string code = RuntimeAbilityNumbers.ResolveBaseCode(ability.ObjectData);
            if (ability is not RuntimeReturnResourceAbility
                && !code.Equals("Artn", StringComparison.OrdinalIgnoreCase)) continue;
            return ability.GetLevelInt(gold ? "DataA" : "DataB", fallback: 0) != 0;
        }
        return CanDropOff(unit.TypeId, gold);
    }

    static bool CanDropOff(string rawcode, bool gold)
    {
        rawcode = (rawcode ?? "").ToLowerInvariant();
        if (rawcode is "htow" or "hkee" or "hcas" or "ogre" or "ostr" or "ofrt"
            or "unpl" or "unp1" or "unp2" or "etol" or "etoa" or "etoe") return true;
        return !gold && rawcode is "hlum" or "owar" or "ugrv";
    }

    public static int ApplyMeleeAiResourceCredit(int amount, bool computer, int aiDifficulty) =>
        computer && aiDifficulty >= 2 ? JassScoreMath.SaturatingAdd(amount, amount) : amount;

    bool CanHarvestLumber(UnitLegacy worker) => CanHarvest(worker)
        && worker.TypeId is not ("uaco" or "ugar");

    public bool CanPlayerHarvest(UnitLegacy worker) => CanHarvest(worker);

    public bool IsWispMountedOnTree(UnitLegacy worker) =>
        worker?.Current is PlayerHarvestOrder order && order.IsWispMounted;

    bool IsLiveHarvestTree(int treeId) => treeId >= 0 && TreeAlive(treeId)
        && !IsDestructableInvulnerable(treeId)
        && GetDestructableLife(treeId) > 0f;

    public Vec2 TreePositionOf(int treeId) => TreePosition(treeId);

    public int FindHarvestTree(Vec2 point, float radius)
    {
        radius = Math.Max(0f, radius);
        var nearby = new List<int>();
        this.CollectNearbyTrees(point, radius, nearby);
        int best = -1;
        float bestDistance = float.PositiveInfinity;
        foreach (int tree in nearby)
        {
            if (!IsLiveHarvestTree(tree)) continue;
            Vec2 position = TreePosition(tree);
            float distance = Vec2.Dist(position, point);
            if (distance > radius) continue;
            if (best >= 0 && (distance > bestDistance
                || distance == bestDistance && tree >= best)) continue;
            best = tree;
            bestDistance = distance;
        }
        return best;
    }

    public int FindNearestHarvestTree(UnitLegacy worker, Vec2 point, int except = -1)
    {
        int tree = FindHarvestTree(point, 900f);
        return tree == except ? -1 : tree;
    }

    public bool IssuePlayerHarvest(UnitLegacy worker, int treeId, bool queued = false)
    {
        if (!CanHarvestLumber(worker)) return false;
        if (!IsLiveHarvestTree(treeId))
        {
            treeId = FindHarvestTree(worker.Pos, 400f);
            if (treeId < 0) return false;
        }
        if (!queued && worker.Current is PlayerHarvestOrder current
            && !current.Gold && current.TreeId == treeId) return true;
        var order = HarvestOrders.Create(this, worker, null, treeId);
        order.JassOrderId = 852018;
        order.EventTargetKind = EventTargetKind.Destructable;
        if (queued) worker.Issue(order, true);
        else worker.ForceIssue(order);
        return true;
    }

    public int IssuePlayerHarvest(IReadOnlyList<UnitLegacy> workers, int treeId, bool queued = false)
    {
        if (workers == null || !IsLiveHarvestTree(treeId)) return 0;
        int started = 0;
        foreach (UnitLegacy worker in workers)
            if (IssuePlayerHarvest(worker, treeId, queued)) started++;
        return started;
    }


readonly Dictionary<int, EntityRef<War3GoldChannel>> _goldChannels = new();
    readonly List<EntityRef<War3GoldChannel>> _goldChannelScratch = new();

    War3GoldChannel ChannelOf(UnitLegacy mine)
    {
        if (!_goldChannels.TryGetValue(mine.SimulationId, out EntityRef<War3GoldChannel> channel))
        {
            channel = World.WorldEntityState.AddComponent<War3GoldChannel>();
            channel.Entity.Mine = mine;
            _goldChannels[mine.SimulationId] = channel;
        }
        return channel.Entity;
    }

    internal void LeaveGoldChannel(PlayerHarvestOrder order)
    {
        UnitLegacy mine = order?.Mine;
        if (mine == null) return;
        if (!_goldChannels.TryGetValue(mine.SimulationId, out EntityRef<War3GoldChannel> channel)) return;
        channel.Entity.Orders.Remove(order);
        if (channel.Entity.Orders.Count == 0)
        {
            _goldChannels.Remove(mine.SimulationId);
            channel.Entity.Dispose();
        }
    }

    void AdvanceGoldChannels(float delta)
    {
        if (_goldChannels.Count == 0 || World == null) return;
        _goldChannelScratch.Clear();
        foreach (EntityRef<War3GoldChannel> channel in _goldChannels.Values) _goldChannelScratch.Add(channel);
        for (int index = 0; index < _goldChannelScratch.Count; index++)
        {
            War3GoldChannel channel = _goldChannelScratch[index].Entity;
            UnitLegacy mine = channel.Mine;
            if (mine == null || mine.Removed || !mine.Alive || channel.Orders.Count == 0)
            {
                if (mine != null) _goldChannels.Remove(mine.SimulationId);
                channel.Dispose();
                continue;
            }
            if (mine.ResourceAmount <= 0)
            {
                FinishGoldExtraction(mine);
                continue;
            }
            int channels = channel.Orders.Count;
            channel.Progress += delta * channels / (GoldMineCapacity(mine) * GoldMineDuration(mine));
            for (int events = 0; channel.Progress >= 1.0 && mine.ResourceAmount > 0
                && events < JassHarvestTiming.EventBudget; events++)
            {
                channel.Progress -= 1.0;
                int amount = Math.Min(GoldMineAmount(mine), mine.ResourceAmount);
                mine.ResourceAmount -= amount;
                DepositHarvest(mine, true, amount);
                if (mine.ResourceAmount <= 0) FinishGoldExtraction(mine);
            }
        }
    }

    internal void FinishGoldExtraction(UnitLegacy mine)
    {
        if (mine?.Alive != true || mine.Removed || mine.ResourceAmount > 0
            || mine.GetAbility<RuntimeGoldMineDepletion>() != null) return;
        if (IsHauntedMine(mine))
            mine.AddAbility(new RuntimeGoldMineDepletion(Objects, mine,
                (gold, lumber) => this.AddResources(mine.PlayerId, gold, lumber)));
        else
            mine.Death.Die(null, allowBounty: false);
    }



    public sealed class PlayerHarvestOrder : COrder
    {
        internal readonly Func<UnitLegacy,bool> _hasAcolyteHarvest;
        internal readonly Func<UnitLegacy,bool> _isHauntedMine;
        internal readonly Func<UnitLegacy,bool> _hasWispHarvest;
        internal readonly Func<UnitLegacy,bool> _isEntangledMine;
        internal readonly Func<UnitLegacy,War3GoldChannel> _channelOf;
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

        internal readonly JassGameNatives _owner;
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
        internal CPathingFootprint _minePath;
        internal float _timer;

        internal PlayerHarvestOrder(JassGameNatives owner, UnitLegacy worker, UnitLegacy mine, int treeId, Func<UnitLegacy,bool> hasAcolyteHarvest = null, Func<UnitLegacy,bool> isHauntedMine = null, Func<UnitLegacy,bool> hasWispHarvest = null, Func<UnitLegacy,bool> isEntangledMine = null, Func<UnitLegacy,War3GoldChannel> channelOf = null)
        {
            _hasAcolyteHarvest = hasAcolyteHarvest ?? HasAcolyteHarvest;
            _isHauntedMine = isHauntedMine ?? IsHauntedMine;
            _hasWispHarvest = hasWispHarvest ?? HasWispHarvest;
            _isEntangledMine = isEntangledMine ?? IsEntangledMine;
            _owner = owner;
            _channelOf = channelOf ?? owner.ChannelOf;
            _mine = mine;
            _treeId = treeId;
            _workerId = worker?.SimulationId ?? -1;
            _returnGold = worker?.HarvestCargoGold == true;
            _acolyteChannel = mine != null && _hasAcolyteHarvest(worker) && _isHauntedMine(mine);
            _wispGoldChannel = mine != null && _hasWispHarvest(worker) && _isEntangledMine(mine);
            _goldChannel = _acolyteChannel || _wispGoldChannel;
            _wispLumberChannel = mine == null && _hasWispHarvest(worker);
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
        internal CPathingFootprint _homePath;
        internal Vec2 _homeTarget;
        internal int _homeTicks;
        internal int _homeRetries;
        internal Vec2 _homeGoal;
        internal bool _homeGoalValid;

        public bool Gold => ReturnOnly ? _returnGold : _mine != null;

        public override string WorkAnimation => Current == Phase.Harvesting && _goldChannel ? "Stand"
            : Current == Phase.Harvesting && !_wispLumberChannel && !_goldChannel ? "Attack"
            : null;

        public override int WorkAnimationRestartVersion => _workAnimationVersion;

        public override string WorkAnimationFollowup => WorkAnimation == "Attack" ? "Stand" : null;

        [StaticField]
        static readonly string[] AcolyteGoldAnimationTags = { "Work", "Gold" };

        public override IReadOnlyCollection<string> WorkAnimationSecondaryTags =>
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
            + $"{(_move?.HasSustainedNoProgress == true ? "N" : "")}"
            + $"{(_move?.AbandonedByUnitBlock == true ? "U" : "")}"
            + $"{(_move?.AbandonedByFriendlyBlock == true ? "F" : "")}"
            + $"{(_move?.TerrainGiveUp == true ? "T" : "")}"
            + $"{(_move?.LastPlanSuppressed == true ? "P" : "")}"
            + $"{(_move?.InitialCoarseBudgetExhausted == true ? "B" : "")}"
            + $"|r={_arrivalRetries}/{_homeRetries}";

















        internal Vec2 _lastPos;
        internal int _stuckTicks;













        internal bool _wasHidden, _wasInvulnerable, _wasUntargetable, _pathingWasEnabled;
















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
