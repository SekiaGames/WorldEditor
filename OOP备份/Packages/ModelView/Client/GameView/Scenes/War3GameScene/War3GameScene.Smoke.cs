using GameUiCommandKind = ET.OpenWC3.Game.GameUiCommandKind;
using MeleeRules = ET.OpenWC3.Game.MeleeRules;
using ET.Client;
using Godot;
using System;
using System.Collections.Generic;
using System.Linq;

namespace ET.WorldEditor.Game;

public sealed partial class War3GameScene
{
    [EnableClass]
    class SmokeBuildOrder
    {
        public string Rawcode;
        public Unit Worker;
        public Vector3[] Points;
        public int Attempt;
        public int Cycle;
        public float Radius;
        public float Degrees;
        public double LastSend;
        public double LastResume = double.NegativeInfinity;
        public float LastRemaining = -1f;
    }

    private bool _smokeLogged;
    private double _smokeDiag;
    private bool _smokeUpgradeSent;
    private bool _smokeUpgradeSelected;
    private bool _smokeSkillSelected;
    private bool _smokeUpgradeIssued;
    private bool _smokeUpgradeProbed;
    private double _smokeUpgradeAt;
    private Unit _smokeUpgradeFootman;
    private Vector3 _smokeUpgradeFootmanStart;
    private double _smokeElapsed;
    private double _smokeThink;
    private int _smokeStage;
    private bool _smokeRebalanced;
    private bool _smokeResearchLogged;
    private double _smokeResearchTry = double.NegativeInfinity;
    private readonly HashSet<string> _smokeResearched = new();
    private readonly List<Unit> _smokeMiners = new();
    private Unit _smokeBuilder;
    private bool _smokeLumberSelected;
    private double _smokeWorkerReportAt;
    private double _smokeLevel2QuitAt = -1;
    private SmokeBuildOrder _smokeBuildQueryOrder;
    private Vector3 _smokeBuildQueryPoint;
    private bool _smokeBuildQueryInFlight;
    private int _smokeGatherTries;
    private double _smokeRetreatAt;
    private Unit _smokeReviveTarget;
    private double _smokeHeroTry = double.NegativeInfinity;
    private double _smokeFootTry = double.NegativeInfinity;
    private bool _smokeAttacked;
    private double _smokeCombatStart;
    private Unit _smokeCreep;
    private bool _smokeClashed;
    private bool _smokeRetreated;
    private bool _smokeReengaged;
    private bool _smokeHeroProbed;
    private double _smokeContactAt = -100.0;
    private double _smokePendingDelay;
    private Action _smokePending;
    private bool _smokeSkillProbed;
    private bool _smokeSkillLearned;
    private double _smokeSkillTry = double.NegativeInfinity;
    private bool _smokeAuraProbed;
    private bool _smokeAuraSelected;
    private bool _smokeAuraLearned;
    private double _smokeAuraTry = double.NegativeInfinity;
    private double _smokeHealAt = double.NegativeInfinity;
    private double _smokeIdleAt = double.NegativeInfinity;
    private Unit _smokeHall;
    private Unit _smokeMine;
    private TreeState _smokeTree;
    private Unit _smokeAltar;
    private readonly List<SmokeBuildOrder> _smokeBuilds = new();
    private double _smokeBuildProgressAt;
    private Vector3 _smokeBuilderMark;
    private float _smokeBuildRemainingMark = -1f;
    private int _smokeBuildDoneMark = -1;
    private double _smokeBuildShortfallAt = double.NegativeInfinity;
    private readonly List<Vector3> _smokeRoute = new();
    private int _smokeCampIndex;
    private double _smokeLootAt = double.NegativeInfinity;
    private double _smokeLootGiveUpAt = double.PositiveInfinity;
    private Item _smokeLootTarget;
    private double _smokeItemUseCheckAt = double.PositiveInfinity;
    private Unit _smokeItemUser;
    private int _smokeItemSlot = -1;
    private string _smokeItemName;
    private float _smokeItemHpBefore;
    private Action _smokeLootPending;
    private double _smokeLootPendingDelay;

    private void SmokeTick(float delta)
    {
        if (!_smokeLogged)
        {
            _smokeLogged = true;
            Log.Info($"[SMOKE] tick smoke={Options.Instance.Smoke} ready={GameStartReady} hud={State.Visual.World.Entity?.NewHud != null} units={State.Sim.AllUnits.Count} 类型hpal={ET.WorldEditor.Game.Legacy.UnitFactory.Get("hpal") != null} 类型hfoo={ET.WorldEditor.Game.Legacy.UnitFactory.Get("hfoo") != null} 单位表={TechTree.Source?.Units.Count} pal类={string.Join(",", TechTree.Source.Units.Select(u => u.Id).Where(id => id.Contains("pal")))} 大写={ET.WorldEditor.Game.Legacy.UnitFactory.Get("Hpal") != null}");
        }
        if (!Options.Instance.Smoke || !GameStartReady || State.Visual.World.Entity?.NewHud == null) return;
        _smokeElapsed += delta;
        if (_smokeLootPending != null)
        {
            _smokeLootPendingDelay -= delta;
            if (_smokeLootPendingDelay > 0f) return;
            Action lootPending = _smokeLootPending;
            _smokeLootPending = null;
            lootPending();
            return;
        }
        if (_smokePending != null)
        {
            _smokePendingDelay -= delta;
            if (_smokePendingDelay > 0f) return;
            Action pending = _smokePending;
            _smokePending = null;
            pending();
            return;
        }
        switch (_smokeStage)
        {
            case 0:
                if (_smokeElapsed >= 1.0) SmokeSelectEconomy();
                break;
            case 1:
                if (_smokeElapsed >= 0.4) SmokeOrderEconomy();
                break;
            case 2:
                if (_smokeElapsed >= 0.4) SmokeSetup();
                break;
            case 3:
                _smokeThink -= delta;
                if (_smokeThink > 0f) return;
                _smokeThink = 0.5;
                SmokeManage();
                break;
            case 4:
                _smokeThink -= delta;
                if (_smokeThink > 0f) return;
                _smokeThink = 5.0;
                SmokeReport();
                break;
        }
    }

    private List<Unit> SmokeWorkers()
        => State.Sim.AllUnits.Where(unit => unit.SimAlive && unit.Player == State.Sim.ViewPlayer
            && unit.IsWorker && !unit.IsBuilding).ToList();

    private void SmokeSelectEconomy()
    {
        _smokeHall = FindHall(State.Sim.ViewPlayer);
        if (_smokeHall == null) return;
        _smokeMine = State.Sim.AllUnits
            .Where(unit => unit.SimAlive && IsGoldMineType(unit.Type))
            .OrderBy(unit => unit.Position.DistanceSquaredTo(_smokeHall.Position))
            .FirstOrDefault();
        _smokeTree = State.Sim.Trees
            .Where(tree => !tree.Dead)
            .OrderBy(tree => tree.Position.DistanceSquaredTo(_smokeHall.Position))
            .FirstOrDefault();
        List<Unit> workers = SmokeWorkers();
        if (_smokeMine == null || workers.Count < 2 || _smokeTree == null) return;

        List<Unit> mining = workers.Take(4).ToList();
        _smokeBuilder = workers.Count > 7 ? workers[7] : workers.Count > 5 ? workers[5] : workers.LastOrDefault(worker => !mining.Contains(worker));
        List<Unit> lumber = workers.Where(worker => !mining.Contains(worker) && worker != _smokeBuilder).ToList();
        _smokeMiners.Clear();
        _smokeMiners.AddRange(mining);
        SelectPresentedRect(mining, false);
        Log.Info($"[SMOKE] 选中采矿农民 {mining.Count} 金矿={_smokeMine.TypeId} 树={_smokeTree.Id}");
        _smokePending = () =>
        {
            SendInteract(_smokeMine.Position, _smokeMine, default, null, false);
            _smokeLumberSelected = lumber.Count > 0;
            if (_smokeLumberSelected) SelectPresentedRect(lumber, false);
        };
        _smokePendingDelay = 0.4;
        _smokeStage = 1;
        _smokeElapsed = 0;
        SmokeShot("eco_select");
    }

    private void SmokeOrderEconomy()
    {
        if (_smokeLumberSelected) SendInteract(_smokeTree.Position, null, _smokeTree, null, false);
        else Log.Info("[SMOKE] 开局无多余农民伐木，等第 6 个农民到位后再派");
        Log.Info($"[SMOKE] 下达采矿与伐木：农民 {SmokeWorkers().Count} 伐木选中={_smokeLumberSelected} 树距离={_smokeTree.Position.DistanceTo(_smokeHall.Position):0} 树号={_smokeTree.CreationNumber}");
        SmokeShot("eco_order");
        _smokeStage = 2;
        _smokeElapsed = 0;
    }

    private void SmokeSetup()
    {
        if (_smokeHall == null || !_smokeHall.SimAlive) return;
        List<Unit> workers = SmokeWorkers();
        _smokeBuilds.Clear();
        AddSmokeBuild("hhou", _smokeBuilder, 330f, 180f);
        AddSmokeBuild("hhou", _smokeBuilder, 330f, 270f);
        AddSmokeBuild("hhou", _smokeBuilder, 330f, 0f);
        AddSmokeBuild("hhou", _smokeBuilder, 330f, 45f);
        AddSmokeBuild("hbla", _smokeBuilder, 560f, 135f);
        AddSmokeBuild("hbar", _smokeBuilder, 560f, 225f);
        AddSmokeBuild("halt", _smokeBuilder, 700f, 90f);
        _smokeBuildProgressAt = 0;
        _smokeBuildRemainingMark = -1f;
        _smokeBuildDoneMark = -1;
        _smokeBuilderMark = _smokeBuilder?.Position ?? default;
        SelectPresentedRect(new[] { _smokeHall }, false);
        Log.Info($"[SMOKE] 城镇大厅训练农民，建筑计划 农场×4→铁匠铺→兵营→祭坛 工人={workers.Count} 采矿=4 伐木=3 建造={( _smokeBuilder == null ? "无" : "1")}");
        _smokePending = () =>
        {
            for (int i = 0; i < 3; i++) State.SendTargetCommand(GameUiCommandKind.Train, _smokeHall, null, default, "hpea", false);
            foreach (SmokeBuildOrder order in _smokeBuilds)
            {
                SendSmokeBuild(order);
            }
        };
        _smokePendingDelay = 0.4;
        _smokeStage = 3;
        _smokeThink = 0;
        _smokeElapsed = 0;
        SmokeShot("build_plan");
    }

    private static Vector3[] SmokeArcPoints(Vector3 center, float radius, float centerDegrees, float spreadDegrees, int count)
    {
        Vector3[] points = new Vector3[count];
        for (int i = 0; i < count; i++)
        {
            float degrees = centerDegrees + (count == 1 ? 0f : spreadDegrees * (2f * i / (count - 1) - 1f));
            float angle = Mathf.DegToRad(degrees);
            points[i] = center + new Vector3(Mathf.Cos(angle) * radius, 0f, Mathf.Sin(angle) * radius);
        }
        return points;
    }

    private static Vector3[] SmokeRingPoints(Vector3 center, float radius, int count, float offsetDegrees)
    {
        Vector3[] points = new Vector3[count];
        for (int i = 0; i < count; i++)
        {
            float angle = Mathf.DegToRad(offsetDegrees) + Mathf.Tau * i / count;
            points[i] = center + new Vector3(Mathf.Cos(angle) * radius, 0f, Mathf.Sin(angle) * radius);
        }
        return points;
    }

    private static IEnumerable<Vector3> SmokeRingPoints(Vector3 center, float radius, int count)
    {
        for (int i = 0; i < count; i++)
        {
            float angle = Mathf.Tau * i / count;
            yield return center + new Vector3(Mathf.Cos(angle) * radius, 0f, Mathf.Sin(angle) * radius);
        }
    }

    private void AddSmokeBuild(string rawcode, Unit worker, float radius, float degrees)
    {
        if (worker == null) return;
        _smokeBuilds.Add(new SmokeBuildOrder
        {
            Rawcode = rawcode,
            Worker = worker,
            Points = SmokeRingPoints(_smokeHall.Position, radius, 12, degrees),
            Radius = radius,
            Degrees = degrees,
            LastSend = double.NegativeInfinity,
        });
    }

    private void AddSmokeBuildLazy(string rawcode, Vector3[] points)
        => _smokeBuilds.Add(new SmokeBuildOrder { Rawcode = rawcode, Points = points, LastSend = double.NegativeInfinity });

    private void SendSmokeBuild(SmokeBuildOrder order)
    {
        if (State.Sim.AllUnits.Any(unit => unit.SimAlive && unit.Player == State.Sim.ViewPlayer
            && unit.IsBuilding && unit.IsUnderConstruction)) return;
        if (_smokeBuilder == null || !_smokeBuilder.SimAlive) _smokeBuilder = SmokeWorkers().LastOrDefault();
        if (order.Worker == null || !order.Worker.SimAlive) order.Worker = _smokeBuilder;
        int wanted = _smokeBuilds.Count(other => other.Rawcode == order.Rawcode);
        int sites = State.Sim.AllUnits.Count(unit => unit.SimAlive && unit.Player == State.Sim.ViewPlayer
            && unit.IsBuilding && unit.TypeId == order.Rawcode);
        if (order.Worker == null || !order.Worker.SimAlive || sites >= wanted) return;
        if (order.Attempt >= order.Points.Length)
        {
            order.Cycle++;
            order.Attempt = 0;
            order.Points = SmokeRingPoints(_smokeHall.Position, order.Radius + order.Cycle * 120f, 8, order.Degrees + order.Cycle * 45f);
            Log.Info($"[SMOKE] 建造 {order.Rawcode} 换位重试 第{order.Cycle}轮 半径={order.Radius + order.Cycle * 120f:0}");
        }
        int sentSites = State.Sim.AllUnits.Count(unit => unit.SimAlive && unit.Player == State.Sim.ViewPlayer
            && unit.IsBuilding && unit.TypeId == order.Rawcode);
        double retryDelay = sentSites > 0 || State.Sim.AllUnits.Any(unit =>
            unit.Player == State.Sim.ViewPlayer && unit.IsBuilding && unit.IsUnderConstruction) ? 2.5 : 4.0;
        if (_smokeElapsed - order.LastSend < retryDelay) return;
        if (_smokeBuildQueryInFlight) return;
        order.LastSend = _smokeElapsed;
        Vector3 point = order.Points[order.Attempt++];
        _smokeBuildQueryOrder = order;
        _smokeBuildQueryPoint = point;
        _smokeBuildQueryInFlight = true;
        State.UI.BuildQuery.Entity.HasReply = false;
        SendBuildQuery(order.Rawcode, order.Worker, false, point, true);
        Log.Info($"[SMOKE] 建造查询 {order.Rawcode} 工人={order.Worker.TypeId} 位置=({point.X:0},{point.Z:0}) 第{order.Attempt}次");
    }

    private void ResolveSmokeBuildQuery()
    {
        if (!_smokeBuildQueryInFlight || _smokeBuildQueryOrder == null) return;
        if (!State.UI.BuildQuery.Entity.HasReply)
        {
            SmokeBuildOrder pending = _smokeBuildQueryOrder;
            if (_smokeElapsed - pending.LastSend < 3.0) return;
            _smokeBuildQueryInFlight = false;
            _smokeBuildQueryOrder = null;
            Log.Info($"[SMOKE] 建造查询无回执 {pending.Rawcode} 第{pending.Attempt}次，换点重试");
            return;
        }
        _smokeBuildQueryInFlight = false;
        SmokeBuildOrder order = _smokeBuildQueryOrder;
        _smokeBuildQueryOrder = null;
        if (!State.UI.BuildQuery.Entity.ReplyValid)
        {
            Log.Info($"[SMOKE] 建造位置无效 {order.Rawcode} 位置=({_smokeBuildQueryPoint.X:0},{_smokeBuildQueryPoint.Z:0})");
            return;
        }
        Vector3 snapped = State.UI.BuildQuery.Entity.ReplyPoint;
        State.SendTargetCommand(GameUiCommandKind.Build, order.Worker, null, snapped, order.Rawcode, false);
        Log.Info($"[SMOKE] 建造 {order.Rawcode} 工人={order.Worker.TypeId} 位置=({snapped.X:0},{snapped.Z:0}) 第{order.Attempt}次");
    }

    private void SmokeWatchBuildBlock()
    {
        if (_smokeBuilds.Count == 0 || _smokeBuilder == null) return;
        int done = 0;
        foreach (SmokeBuildOrder order in _smokeBuilds)
            if (SmokeCompletedCount(order.Rawcode) >= _smokeBuilds.Count(x => x.Rawcode == order.Rawcode)) done++;
        if (done >= _smokeBuilds.Count)
        {
            _smokeBuildProgressAt = _smokeElapsed;
            return;
        }

        float remaining = 0f;
        int building = 0;
        foreach (Unit unit in State.Sim.AllUnits)
        {
            if (unit.Player != State.Sim.ViewPlayer || !unit.IsBuilding || !unit.IsUnderConstruction) continue;
            remaining += unit.BuildRemaining;
            building++;
        }
        if (building == 0) remaining = -1f;

        Vector3 position = _smokeBuilder.SimAlive ? _smokeBuilder.Position : _smokeBuilderMark;
        bool moved = position.DistanceTo(_smokeBuilderMark) > 2f;
        bool advanced = building > 0 && remaining < _smokeBuildRemainingMark - 0.05f;
        bool completed = done > _smokeBuildDoneMark;
        if (moved || advanced || completed)
        {
            _smokeBuilderMark = position;
            _smokeBuildRemainingMark = remaining;
            _smokeBuildDoneMark = done;
            _smokeBuildProgressAt = _smokeElapsed;
            return;
        }

        string hint = State.Visual.World.Entity?.NewHud?.CommandErrorMessage ?? "";
        if (hint.Contains("不足")) _smokeBuildShortfallAt = _smokeElapsed;
        if (_smokeBuildQueryInFlight || _smokeElapsed - _smokeBuildShortfallAt < 6.0)
        {
            _smokeBuildProgressAt = _smokeElapsed;
            return;
        }

        double idle = _smokeElapsed - _smokeBuildProgressAt;
        if (idle < 5.0) return;
        Log.Info($"[SMOKE] 建造阻塞 建造农民={_smokeBuilder.TypeId}#{_smokeBuilder.SimulationId} 空闲={idle:0.0}s 完成={done}/{_smokeBuilds.Count} 在建={building} 查询中={_smokeBuildQueryInFlight} 剩余={remaining:0} 提示={hint}");
        ET.Client.RunControl.ExitRequested = true;
    }

    private int SmokeCompletedCount(string rawcode)
        => State.Sim.AllUnits.Count(unit => unit.SimAlive && unit.Player == State.Sim.ViewPlayer
            && unit.IsBuilding && !unit.IsUnderConstruction && unit.TypeId == rawcode);

    private bool HasOwnBuilding(string rawcode)
        => State.Sim.AllUnits.Any(unit => unit.Player == State.Sim.ViewPlayer && unit.TypeId == rawcode);

    private Unit OwnBuilding(string rawcode, bool complete)
        => State.Sim.AllUnits.FirstOrDefault(unit => unit.Player == State.Sim.ViewPlayer && unit.TypeId == rawcode
            && unit.SimAlive && (!complete || !unit.IsUnderConstruction));

    private void SmokeManage()
    {
        Unit levelHero = SmokeHero();
        if (_smokeLevel2QuitAt < 0 && levelHero != null && levelHero.Level >= 2)
        {
            _smokeLevel2QuitAt = _smokeElapsed + 10.0;
            Log.Info($"[SMOKE] 英雄到2级 等级={levelHero.Level} 10秒后结束冒烟");
        }
        if (_smokeLevel2QuitAt >= 0 && _smokeElapsed >= _smokeLevel2QuitAt)
        {
            Log.Info("[SMOKE] 冒烟结束");
            ET.Client.RunControl.ExitRequested = true;
            return;
        }
        if (_smokeElapsed - _smokeWorkerReportAt >= 20.0)
        {
            _smokeWorkerReportAt = _smokeElapsed;
            Log.Info($"[SMOKE] 农民状态 {DescribeWorkers()}");
        }
        if ((int)_smokeElapsed % 3 == 0)
        {
            Log.Info($"[SMOKE] 建造调试 查询中={_smokeBuildQueryInFlight} 在建={State.Sim.AllUnits.Count(u => u.Player == State.Sim.ViewPlayer && u.IsBuilding && u.IsUnderConstruction)} 明细={string.Join(";", _smokeBuilds.Select(o => $"{o.Rawcode}:{SmokeCompletedCount(o.Rawcode)}/{_smokeBuilds.Count(x => x.Rawcode == o.Rawcode)}:a{o.Attempt}:{(o.Worker?.SimAlive == true ? "w" : "-")}"))}");
        Log.Info($"[SMOKE] 经济 祭坛在建={OwnBuilding("halt", true) == null} 兵营在建={OwnBuilding("hbar", true) == null} 金={GoldOf(State.Sim.ViewPlayer)} 木={LumberOf(State.Sim.ViewPlayer)} 农民={SmokeWorkers().Count} 建筑={State.Sim.AllUnits.Count(u => u.SimAlive && u.Player == State.Sim.ViewPlayer && u.IsBuilding)} 部队={State.Sim.AllUnits.Count(u => u.SimAlive && u.Player == State.Sim.ViewPlayer && !u.IsBuilding)} 工人位置={string.Join(";", SmokeWorkers().Select(w => $"({w.Position.X:0},{w.Position.Z:0})"))} 矿位=({_smokeMine?.Position.X:0},{_smokeMine?.Position.Z:0}) 单位={string.Join(";", State.Sim.AllUnits.Where(u => u.SimAlive && u.Player == State.Sim.ViewPlayer && !u.IsBuilding).Select(u => $"{u.TypeId}{u.IsHero}{(u.IsWorker ? "w" : "")}({u.Position.X:0},{u.Position.Z:0})"))}");
        }
        SmokeWatchBuildBlock();
        ResolveSmokeBuildQuery();
        foreach (SmokeBuildOrder order in _smokeBuilds)
        {
            if (_smokeBuildQueryInFlight) break;
            int wanted = _smokeBuilds.Count(other => other.Rawcode == order.Rawcode);
            SendSmokeBuild(order);
            if (SmokeCompletedCount(order.Rawcode) < wanted) break;
        }
        foreach (SmokeBuildOrder order in _smokeBuilds)
        {
            Unit site = OwnBuilding(order.Rawcode, false);
            if (site == null || !site.IsUnderConstruction || order.Worker == null) continue;
            if (Mathf.Abs(site.BuildRemaining - order.LastRemaining) > 0.5f)
            {
                order.LastRemaining = site.BuildRemaining;
                order.LastResume = _smokeElapsed;
                continue;
            }
            if (_smokeElapsed - order.LastResume < 16.0) continue;
            order.LastResume = _smokeElapsed;
            SelectPresentedRect(new List<Unit> { order.Worker }, false);
            _smokePending = () => SendInteract(site.Position, site, default, null, false);
            _smokePendingDelay = 0.4;
            Log.Info($"[SMOKE] 续建 {order.Rawcode} 工人={order.Worker.TypeId} 剩余={site.BuildRemaining:0}");
            break;
        }

        SmokeLearnHolyLight();
        SmokeLearnDefenseAura();
        SmokeHealWoundedFootman();
        SmokeAssignIdleWorkers();
        SmokePickupLoot();
        SmokeCheckItemUse();
        SmokeUpgradeKeep();
        SmokeResearchBlacksmith();
        SmokeReportRevive();

        bool buildsComplete = _smokeBuilds.Count > 0 && _smokeBuilds.All(order => SmokeCompletedCount(order.Rawcode) >= _smokeBuilds.Count(other => other.Rawcode == order.Rawcode));
        if (!_smokeRebalanced && buildsComplete)
        {
            _smokeRebalanced = true;
            List<Unit> back = SmokeWorkers().Take(3).ToList();
            SelectPresentedRect(back, false);
            _smokePending = () => SendInteract(_smokeMine.Position, _smokeMine, default, null, false);
            _smokePendingDelay = 0.4;
            SmokeShot("rebalance");
            return;
        }

        Unit hero = State.Sim.AllUnits.FirstOrDefault(unit => unit.SimAlive && unit.Player == State.Sim.ViewPlayer && unit.IsHero);
        Unit altar = OwnBuilding("halt", complete: true);
        Unit deadHero = State.Sim.AllUnits.FirstOrDefault(unit => !unit.SimAlive && unit.Player == State.Sim.ViewPlayer && unit.IsHero);
        if (altar != null && deadHero != null && _smokeElapsed - _smokeHeroTry >= 15.0)
        {
            _smokeHeroTry = _smokeElapsed;
            _smokeReviveTarget = deadHero;
            SelectPresentedRect(new[] { altar }, false);
            _smokePending = () =>
            {
                State.SendGameCommand(new ET.OpenWC3.Game.GameUiCommand(GameUiCommandKind.ReviveHero, _smokeReviveTarget.SimulationId.ToString()));
                Log.Info($"[SMOKE] 祭坛复活英雄 编号={_smokeReviveTarget.SimulationId} 等级={_smokeReviveTarget.Level} XP={_smokeReviveTarget.Xp:0}");
            };
            _smokePendingDelay = 0.4;
            return;
        }
        if (hero == null && altar != null && GoldOf(State.Sim.ViewPlayer) >= 425
            && LumberOf(State.Sim.ViewPlayer) >= 40
            && _smokeElapsed - _smokeHeroTry >= 90.0)
        {
            _smokeHeroTry = _smokeElapsed;
            _smokeAltar = altar;
            SelectPresentedRect(new[] { altar }, false);
            _smokePending = () =>
            {
                State.SendTargetCommand(GameUiCommandKind.Train, _smokeAltar, null, default, "hpal", false);
                Log.Info("[SMOKE] 祭坛训练圣骑士 hpal");
            };
            _smokePendingDelay = 0.4;
            SmokeShot("altar");
            return;
        }

        Unit barracks = OwnBuilding("hbar", complete: true);
        int footmen = State.Sim.AllUnits.Count(unit => unit.SimAlive && unit.Player == State.Sim.ViewPlayer && unit.TypeId == "hfoo");
        int rifles = State.Sim.AllUnits.Count(unit => unit.SimAlive && unit.Player == State.Sim.ViewPlayer && unit.TypeId == "hrif");
        bool needFootmen = footmen < 3;
        bool needRifles = !needFootmen && rifles < 3 && OwnBuilding("hbla", true) != null;
        if ((needFootmen || needRifles) && barracks != null && GoldOf(State.Sim.ViewPlayer) >= 270
            && _smokeElapsed - _smokeFootTry >= 20.0)
        {
            _smokeFootTry = _smokeElapsed;
            string unitRawcode = needFootmen ? "hfoo" : "hrif";
            string unitLabel = needFootmen ? "步兵 hfoo" : "矮人火枪手 hrif";
            SelectPresentedRect(new[] { barracks }, false);
            _smokePending = () =>
            {
                for (int i = 0; i < 3; i++) State.SendTargetCommand(GameUiCommandKind.Train, barracks, null, default, unitRawcode, false);
                Log.Info($"[SMOKE] 兵营训练{unitLabel} x3");
            };
            _smokePendingDelay = 0.4;
            SmokeShot("barracks");
            return;
        }

        Vector3 campCenter = SmokeCurrentCampCenter();
        Unit creep = State.Sim.AllUnits
            .Where(unit => unit.SimAlive && unit.Player == MeleeRules.PlayerNeutralHostile)
            .OrderBy(unit => unit.Position.DistanceSquaredTo(campCenter))
            .ThenBy(unit => unit.Position.DistanceSquaredTo(_smokeHall.Position))
            .FirstOrDefault();
        if (hero != null && hero.Hp < hero.MaxHp * 0.4f)
            _smokeRetreated = true;
        else if (hero != null && hero.Hp > hero.MaxHp * 0.75f)
            _smokeRetreated = false;
        if (hero != null && _smokeRetreated && _smokeLootTarget == null
            && _smokeElapsed - _smokeRetreatAt >= 3.0)
        {
            _smokeRetreatAt = _smokeElapsed;
            _smokeAttacked = false;
            List<Unit> escape = SmokeCompany(hero);
            SelectPresentedRect(escape, false);
            _smokePending = () => MarchUnits(escape, _smokeHall.Position);
            _smokePendingDelay = 0.3;
            Log.Info($"[SMOKE] 撤退回大厅 HP{hero.Hp:0}/{hero.MaxHp:0} 步兵={footmen} 距离={hero.Position.DistanceTo(_smokeHall.Position):0}");
            return;
        }
        if (_smokeAttacked && _smokeElapsed - _smokeCombatStart >= 25.0)
        {
            _smokeAttacked = false;
            SmokeAdvanceCamp();
            SmokeReport();
            SmokeShot("combat");
            _smokeThink = 5.0;
        }
        bool companyReady = footmen >= 3 && rifles >= 3;
        if (hero != null && !_smokeRetreated && companyReady && creep == null
            && _smokeElapsed - _smokeContactAt >= 25.0)
        {
            _smokeContactAt = _smokeElapsed;
            List<Unit> march = SmokeCompany(hero);
            List<Unit> marchingEscorts = march.Where(unit => unit != hero).ToList();
            SelectPresentedRect(march, false);
            Vector3 target = campCenter;
            Vector3 heroTrail = campCenter + (hero.Position - campCenter).Normalized() * 700f;
            _smokePending = () =>
            {
                MarchUnits(marchingEscorts, target);
                MarchUnits(new List<Unit> { hero }, heroTrail);
            };
            _smokePendingDelay = 0.3;
            Log.Info($"[SMOKE] 开赴野怪营地 第{_smokeCampIndex + 1}站=({target.X:0},{target.Z:0}) 英雄=({hero.Position.X:0},{hero.Position.Z:0}) HP{hero.Hp:0} 步兵={footmen} 可见野怪={State.Sim.AllUnits.Count(u => u.Player == MeleeRules.PlayerNeutralHostile)}");
            return;
        }
        if (hero != null && !_smokeRetreated && companyReady && creep != null
            && _smokeElapsed - _smokeContactAt >= 12.0)
        {
            List<Unit> army = SmokeCompany(hero);
            float farthest = army.Count == 0 ? 0f : army.Max(unit => unit.Position.DistanceTo(campCenter));
            if (farthest > 1100f && _smokeGatherTries < 6)
            {
                _smokeContactAt = _smokeElapsed;
                _smokeGatherTries++;
                SelectPresentedRect(army, false);
                List<Unit> gatherEscorts = army.Where(unit => unit != hero).ToList();
                Vector3 gatherTrail = campCenter + (hero.Position - campCenter).Normalized() * 700f;
                _smokePending = () =>
                {
                    MarchUnits(gatherEscorts, campCenter);
                    MarchUnits(new List<Unit> { hero }, gatherTrail);
                };
                _smokePendingDelay = 0.3;
                Log.Info($"[SMOKE] 队伍未集结 重新开赴 第{_smokeGatherTries}次 队伍={army.Count} 最远={farthest:0} 英雄=({hero.Position.X:0},{hero.Position.Z:0})");
                return;
            }
            _smokeContactAt = _smokeElapsed;
            _smokeGatherTries = 0;
            _smokeAttacked = true;
            _smokeCombatStart = _smokeElapsed;
            List<Unit> escorts = army.Where(unit => unit != hero).ToList();
            List<Unit> heroOnly = new() { hero };
            Vector3 heroStandoff = campCenter + (hero.Position - campCenter).Normalized() * 500f;
            _smokePending = () =>
            {
                SendOrder(ET.War3OrderKind.AttackMove, creep.Position, false, 0, 0, escorts);
                SendOrder(ET.War3OrderKind.Move, heroStandoff, false, 0, 0, heroOnly);
                Log.Info($"[SMOKE] 进攻 步兵先手 野怪={creep.TypeId} HP{creep.Hp:0} 英雄HP{hero.Hp:0} 队伍={escorts.Count} 英雄待命=({heroStandoff.X:0},{heroStandoff.Z:0}) 位置=({creep.Position.X:0},{creep.Position.Z:0})");
                SmokeShot("army");
            };
            _smokePendingDelay = 0.5;
            return;
        }

    }

    private void SmokeUpgradeKeep()
    {
        Unit hall = OwnBuilding("htow", false);
        if (!_smokeUpgradeSent)
        {
            if (hall == null || hall.SimConstructing || _smokeElapsed < 75) return;
            _smokeUpgradeSent = true;
            _smokeUpgradeAt = _smokeElapsed;
            Unit footman = State.Sim.AllUnits.FirstOrDefault(u => u.SimAlive && u.Player == State.Sim.ViewPlayer && u.TypeId == "hfoo");
            _smokeUpgradeFootman = footman;
            if (footman != null) _smokeUpgradeFootmanStart = footman.Position;
            Vector3 destination = _smokeUpgradeFootmanStart + new Vector3(600f, 0f, 600f);
            _smokePending = () =>
            {
                if (_smokeUpgradeFootman != null)
                {
                    SelectPresentedRect(new List<Unit> { _smokeUpgradeFootman }, false);
                    MarchUnits(new List<Unit> { _smokeUpgradeFootman }, destination);
                }
                SelectPresentedRect(new List<Unit> { hall }, false);
                _smokeUpgradeSelected = true;
                Log.Info($"[SMOKE] 升级主城 hkee 下达 步兵=({_smokeUpgradeFootmanStart.X:0},{_smokeUpgradeFootmanStart.Z:0})");
            };
            _smokePendingDelay = 0.3;
            return;
        }
        if (_smokeUpgradeSelected && !_smokeUpgradeIssued)
        {
            _smokeUpgradeIssued = true;
            State.SendGameCommand(new ET.OpenWC3.Game.GameUiCommand(GameUiCommandKind.UpgradeBuilding, "hkee"));
            return;
        }
        if (_smokeUpgradeProbed || _smokeElapsed - _smokeUpgradeAt < 45) return;
        _smokeUpgradeProbed = true;
        bool keep = State.Sim.AllUnits.Any(u => u.Player == State.Sim.ViewPlayer && u.TypeId == "hkee");
        float moved = _smokeUpgradeFootman == null || !_smokeUpgradeFootman.SimAlive
            ? -1f : (_smokeUpgradeFootman.Position - _smokeUpgradeFootmanStart).Length();
        Unit reportHero = SmokeHero();
        int abilityRows = reportHero?.AcquiredAbilities?.Count ?? -1;
        Log.Info($"[SMOKE] 升级结果 主城={keep} 步兵移动={(moved < 0 ? -1 : moved):0} 建筑数={State.Sim.AllUnits.Count(u => u.Player == State.Sim.ViewPlayer && u.IsBuilding)} 英雄技能行={abilityRows}");
    }

    private void SmokeResearchBlacksmith()
    {
        Unit smith = OwnBuilding("hbla", complete: true);
        if (smith == null || _smokeElapsed - _smokeResearchTry < 20.0) return;
        _smokeResearchTry = _smokeElapsed;
        string[] researches = ET.WorldEditor.Game.Legacy.UnitFactory.Get("hbla").Researches ?? Array.Empty<string>();
        if (!_smokeResearchLogged)
        {
            _smokeResearchLogged = true;
            Log.Info($"[SMOKE] 铁匠铺科研列表 {string.Join(",", researches)}");
        }
        string rawcode = researches.FirstOrDefault(code => !_smokeResearched.Contains(code));
        if (rawcode == null) return;
        _smokeResearched.Add(rawcode);
        _smokePending = () =>
        {
            SelectPresentedRect(new[] { smith }, false);
            State.SendGameCommand(new ET.OpenWC3.Game.GameUiCommand(GameUiCommandKind.Research, rawcode));
            Log.Info($"[SMOKE] 铁匠铺升级科技 {rawcode}");
        };
        _smokePendingDelay = 0.4;
    }

    private List<Unit> SmokeCompany(Unit hero)
    {
        List<Unit> company = new() { hero };
        company.AddRange(State.Sim.AllUnits.Where(unit => unit.SimAlive && unit.Player == State.Sim.ViewPlayer && unit.TypeId == "hfoo")
            .OrderBy(unit => unit.Position.DistanceTo(hero.Position)).Take(3));
        company.AddRange(State.Sim.AllUnits.Where(unit => unit.SimAlive && unit.Player == State.Sim.ViewPlayer && unit.TypeId == "hrif")
            .OrderBy(unit => unit.Position.DistanceTo(hero.Position)).Take(3));
        return company;
    }

    private Unit SmokeHero()
        => State.Sim.AllUnits.FirstOrDefault(unit => unit.SimAlive && unit.Player == State.Sim.ViewPlayer && unit.IsHero);

    private void SmokeLearnHolyLight()
    {
        if (_smokeSkillLearned || _smokeElapsed - _smokeSkillTry < 2.0) return;
        Unit hero = SmokeHero();
        if (hero == null) return;
        ET.War3AbilityStateInfo ability = State.EtAbilityOf(hero, "AHhb");
        if (!_smokeSkillProbed)
        {
            _smokeSkillProbed = true;
            Log.Info($"[SMOKE] 英雄技能 类型表={string.Join(",", hero.Type.HeroAbilList ?? Array.Empty<string>())} 已学={string.Join(",", hero.AcquiredAbilities.Select(a => $"{a.Rawcode}:{a.Level}:{a.Learnable}"))}");
        }
        _smokeSkillTry = _smokeElapsed;
        if (ability is { Level: > 0 })
        {
            _smokeSkillLearned = true;
            Log.Info($"[SMOKE] 神圣之光 AHhb Lv{ability.Level} 技能点={hero.EtVitals.Entity?.SkillPoints} 英雄等级={hero.Level}");
            return;
        }
        if (!_smokeSkillSelected)
        {
            _smokeSkillSelected = true;
            SelectPresentedRect(new List<Unit> { hero }, false);
            return;
        }
        State.SendGameCommand(new ET.OpenWC3.Game.GameUiCommand(GameUiCommandKind.LearnSkill, "AHhb"));
        _smokeSkillSelected = false;
        Log.Info($"[SMOKE] 学习技能 神圣之光 AHhb 客户端可学={ability != null && ability.Learnable}");
    }

    private void SmokeLearnDefenseAura()
    {
        if (_smokeAuraLearned || !_smokeSkillLearned) return;
        if (_smokeElapsed - _smokeAuraTry < 2.0) return;
        Unit hero = SmokeHero();
        if (hero == null || hero.Level < 2) return;
        ET.War3AbilityStateInfo ability = State.EtAbilityOf(hero, "AHad");
        if (ability == null)
        {
            if (!_smokeAuraProbed)
            {
                _smokeAuraProbed = true;
                Log.Info($"[SMOKE] 防御光环 AHad 未在技能表中 已学={string.Join(",", hero.AcquiredAbilities.Select(a => $"{a.Rawcode}:{a.Level}:{a.Learnable}"))}");
            }
            return;
        }
        _smokeAuraTry = _smokeElapsed;
        if (ability.Level > 0)
        {
            _smokeAuraLearned = true;
            Log.Info($"[SMOKE] 防御光环 AHad Lv{ability.Level} 技能点={hero.EtVitals.Entity?.SkillPoints} 英雄等级={hero.Level}");
            return;
        }
        if (!ability.Learnable) return;
        if (!_smokeAuraSelected)
        {
            _smokeAuraSelected = true;
            SelectPresentedRect(new List<Unit> { hero }, false);
            return;
        }
        State.SendGameCommand(new ET.OpenWC3.Game.GameUiCommand(GameUiCommandKind.LearnSkill, "AHad"));
        _smokeAuraSelected = false;
        Log.Info($"[SMOKE] 学习技能 防御光环 AHad 英雄等级={hero.Level} 客户端可学={ability.Learnable}");
    }

    private void SmokeHealWoundedFootman()
    {
        if (_smokeElapsed - _smokeHealAt < 2.0) return;
        Unit hero = SmokeHero();
        if (hero == null) return;
        ET.War3AbilityStateInfo ability = State.EtAbilityOf(hero, "AHhb");
        if (ability is { Level: <= 0 }) return;
        Unit wounded = State.Sim.AllUnits
            .Where(unit => unit.SimAlive && unit.Player == State.Sim.ViewPlayer && unit.TypeId == "hfoo"
                && unit.Hp < unit.MaxHp / 3f)
            .OrderBy(unit => unit.Hp / Mathf.Max(1f, unit.MaxHp))
            .FirstOrDefault();
        if (wounded == null) return;
        _smokeHealAt = _smokeElapsed;
        State.SendTargetCommand(GameUiCommandKind.Ability, hero, wounded, wounded.Position, "AHhb", false);
        Log.Info($"[SMOKE] 神圣之光 步兵HP{wounded.Hp:0}/{wounded.MaxHp:0} 技能等级={ability?.Level ?? -1} 英雄=({hero.Position.X:0},{hero.Position.Z:0})");
    }

    private void SmokeReportRevive()
    {
        if (_smokeReviveTarget == null) return;
        if (!_smokeReviveTarget.SimAlive) return;
        Log.Info($"[SMOKE] 复活完成 英雄={_smokeReviveTarget.TypeId} 等级={_smokeReviveTarget.Level} XP={_smokeReviveTarget.Xp:0} HP={_smokeReviveTarget.Hp:0}/{_smokeReviveTarget.MaxHp:0}");
        _smokeReviveTarget = null;
    }

    private void SmokeAssignIdleWorkers()
    {
        if (_smokeElapsed - _smokeIdleAt < 3.0) return;
        List<Unit> idle = SmokeWorkers().Where(unit => unit.IdleOrder).ToList();
        if (idle.Count == 0) return;
        _smokeMiners.RemoveAll(unit => unit == null || !unit.SimAlive || !SmokeWorkers().Contains(unit));
        foreach (Unit worker in idle)
        {
            if (_smokeMiners.Count >= 4 || worker == _smokeBuilder) break;
            if (!_smokeMiners.Contains(worker)) _smokeMiners.Add(worker);
        }
        List<Unit> backToMine = idle.Where(worker => _smokeMiners.Contains(worker)).ToList();
        if (backToMine.Count > 0 && _smokeMine != null)
        {
            _smokeIdleAt = _smokeElapsed;
            SelectPresentedRect(backToMine, false);
            _smokePending = () => SendInteract(_smokeMine.Position, _smokeMine, default, null, false);
            _smokePendingDelay = 0.3;
            Log.Info($"[SMOKE] 空闲农民回金矿 {backToMine.Count} 采矿员={_smokeMiners.Count}");
            return;
        }
        idle = idle.Where(worker => !_smokeMiners.Contains(worker) && worker != _smokeBuilder).ToList();
        if (idle.Count == 0) return;
        TreeState tree = State.Sim.Trees
            .Where(candidate => !candidate.Dead && candidate.CreationNumber > 0)
            .OrderBy(candidate => candidate.Position.DistanceSquaredTo(idle[0].Position))
            .FirstOrDefault();
        if (tree == null) return;
        _smokeIdleAt = _smokeElapsed;
        SelectPresentedRect(idle, false);
        _smokePending = () => SendInteract(tree.Position, null, tree, null, false);
        _smokePendingDelay = 0.3;
        Log.Info($"[SMOKE] 空闲农民派去伐木 {idle.Count} 树={tree.Id} 编号={tree.CreationNumber} 型号={tree.Id} 采矿员={_smokeMiners.Count}");
    }

    private Vector3 SmokeCurrentCampCenter()
    {
        SmokeBuildRoute();
        if (_smokeRoute.Count == 0) return _smokeHall != null ? _smokeHall.Position : Vector3.Zero;
        return _smokeRoute[Math.Clamp(_smokeCampIndex, 0, _smokeRoute.Count - 1)];
    }

    private void SmokeBuildRoute()
    {
        if (_smokeRoute.Count > 0 || _smokeMine == null) return;
        List<Unit> creeps = State.Sim.AllUnits
            .Where(unit => unit.Player == MeleeRules.PlayerNeutralHostile)
            .ToList();
        var groups = new List<(Vector3 Center, float HallDistance, float MineDistance, float TotalHp)>();
        var assigned = new HashSet<Unit>();
        foreach (Unit creep in creeps)
        {
            if (!assigned.Add(creep)) continue;
            var members = new List<Unit> { creep };
            foreach (Unit other in creeps)
                if (!assigned.Contains(other) && other.Position.DistanceSquaredTo(creep.Position) < 700f * 700f)
                {
                    assigned.Add(other);
                    members.Add(other);
                }
            Vector3 center = Vector3.Zero;
            foreach (Unit member in members) center += member.Position;
            center /= members.Count;
            float totalHp = 0f;
            foreach (Unit member in members) totalHp += member.MaxHp;
            groups.Add((center, center.DistanceSquaredTo(_smokeHall.Position),
                center.DistanceSquaredTo(_smokeMine.Position), totalHp));
        }
        if (groups.Count == 0) return;
        int mineIndex = -1;
        const float reachableHallDistance = 4500f * 4500f;
        for (int i = 0; i < groups.Count; i++)
            if (groups[i].HallDistance <= reachableHallDistance
                && (mineIndex < 0 || groups[i].HallDistance < groups[mineIndex].HallDistance))
                mineIndex = i;
        if (mineIndex < 0)
        {
            mineIndex = 0;
            for (int i = 1; i < groups.Count; i++)
                if (groups[i].HallDistance < groups[mineIndex].HallDistance) mineIndex = i;
        }
        _smokeRoute.Add(groups[mineIndex].Center);
        Log.Info($"[SMOKE] 练级路线 1站 金矿点=({groups[mineIndex].Center.X:0},{groups[mineIndex].Center.Z:0}) 离大厅={MathF.Sqrt(groups[mineIndex].HallDistance):0}");
    }

    private void SmokeAdvanceCamp()
    {
        SmokeBuildRoute();
        if (_smokeRoute.Count == 0) return;
        Vector3 center = SmokeCurrentCampCenter();
        bool cleared = !State.Sim.AllUnits.Any(unit => unit.SimAlive
            && unit.Player == MeleeRules.PlayerNeutralHostile
            && unit.Position.DistanceSquaredTo(center) < 900f * 900f);
        if (!cleared) return;
        if (_smokeCampIndex >= _smokeRoute.Count - 1) return;
        _smokeCampIndex++;
        Log.Info($"[SMOKE] 营地清空 转第{_smokeCampIndex + 1}站=({SmokeCurrentCampCenter().X:0},{SmokeCurrentCampCenter().Z:0})");
    }

    private void SmokePickupLoot()
    {
        Unit hero = State.Sim.AllUnits.FirstOrDefault(unit => unit.SimAlive
            && unit.Player == State.Sim.ViewPlayer && unit.IsHero);
        if (hero == null) return;
        if (_smokeLootTarget != null && (!State.Sim.GroundItems.Contains(_smokeLootTarget) || _smokeLootTarget.Owner != null))
        {
            string picked = ItemLabel(_smokeLootTarget);
            string pickedType = _smokeLootTarget.Type?.Id;
            Log.Info($"[SMOKE] 掉落已入包 {picked} 物品栏={DescribeHudInventory()}");
            _smokeLootTarget = null;
            _smokeLootGiveUpAt = double.PositiveInfinity;
            if (picked.Contains("药水")) SmokeClickUseItem(hero, pickedType, picked);
        }
        if (_smokeLootTarget == null)
        {
            if (_smokeElapsed - _smokeLootAt < 3.0) return;
            Vector3 camp = SmokeCurrentCampCenter();
            List<Unit> hostiles = State.Sim.AllUnits
                .Where(unit => unit.SimAlive && unit.Player == MeleeRules.PlayerNeutralHostile)
                .ToList();
            _smokeLootTarget = State.Sim.GroundItems
                .Where(item => item.Owner == null)
                .Where(item => hostiles.All(hostile => hostile.Position.DistanceSquaredTo(item.Position) > 900f * 900f))
                .Where(item => item.Position.DistanceSquaredTo(camp) <= 700f * 700f)
                .Where(item => item.Position.DistanceSquaredTo(hero.Position) <= 2500f * 2500f)
                .OrderBy(item => item.Position.DistanceSquaredTo(hero.Position))
                .FirstOrDefault();
            if (_smokeLootTarget == null) return;
            _smokeLootAt = _smokeElapsed;
            _smokeLootGiveUpAt = _smokeElapsed + 40.0;
            Vector3 at = _smokeLootTarget.Position;
            Item target = _smokeLootTarget;
            SelectPresentedRect(new List<Unit> { hero }, false);
            _smokeLootPending = () =>
            {
                ET.OpenWC3.Game.JassGameNatives.PickupItemResult issued = IssueSimPickup(hero, target, false);
                Log.Info($"[SMOKE] 下达拾取 {ItemLabel(target)} 结果={issued}");
            };
            _smokeLootPendingDelay = 0.3;
            Log.Info($"[SMOKE] 去捡掉落 物品={ItemLabel(_smokeLootTarget)} 位置=({at.X:0},{at.Z:0}) 英雄=({hero.Position.X:0},{hero.Position.Z:0})");
            return;
        }
        if (_smokeElapsed >= _smokeLootGiveUpAt)
        {
            Log.Warning($"[SMOKE] 拾取超时 物品={ItemLabel(_smokeLootTarget)} 英雄=({hero.Position.X:0},{hero.Position.Z:0})");
            _smokeLootTarget = null;
            return;
        }
        float distance = _smokeLootTarget.Position.DistanceTo(hero.Position);
        if (distance > 250f)
        {
            if (_smokeElapsed - _smokeLootAt < 8.0) return;
            _smokeLootAt = _smokeElapsed;
            Item again = _smokeLootTarget;
            _smokeLootPending = () => IssueSimPickup(hero, again, false);
            _smokeLootPendingDelay = 0.3;
            return;
        }
        _smokeLootAt = _smokeElapsed;
        ET.OpenWC3.Game.JassGameNatives.PickupItemResult result = IssueSimPickup(hero, _smokeLootTarget, false);
        Log.Info($"[SMOKE] 拾取物品 结果={result} 物品={ItemLabel(_smokeLootTarget)} 距离={distance:0} 地面物品={State.Sim.GroundItems.Count} 物品栏={DescribeHudInventory()}");
    }

    private void SmokeClickUseItem(Unit hero, string typeId, string label)
    {
        for (int slot = 0; slot < hero.Inventory.Length; slot++)
        {
            Item view = hero.Inventory[slot];
            if (view == null || view.Type?.Id != typeId) continue;
            _smokeItemUseCheckAt = _smokeElapsed + 1.5;
            _smokeItemUser = hero;
            _smokeItemSlot = slot;
            _smokeItemName = label;
            _smokeItemHpBefore = hero.Hp;
            bool clicked = State.UI.CommandInteraction.ActivateUseItemFor(hero, slot) == true;
            Log.Info($"[SMOKE] 点击使用物品 {label} 槽={slot} 点击={clicked} HP={hero.Hp:0}/{hero.MaxHp:0} MP={hero.Mana:0}/{hero.MaxMana:0}");
            return;
        }
    }

    private void SmokeCheckItemUse()
    {
        if (_smokeItemUser == null || _smokeElapsed < _smokeItemUseCheckAt) return;
        Unit user = _smokeItemUser;
        _smokeItemUser = null;
        Item view = _smokeItemSlot >= 0 && _smokeItemSlot < user.Inventory.Length
            ? user.Inventory[_smokeItemSlot] : null;
        Log.Info($"[SMOKE] 使用物品结果 {_smokeItemName} 槽={_smokeItemSlot} HP {_smokeItemHpBefore:0}→{user.Hp:0}/{user.MaxHp:0} MP={user.Mana:0}/{user.MaxMana:0} 剩余物品={(view == null ? "空" : ItemLabel(view))} 物品栏={DescribeHudInventory()}");
    }

    private string DescribeWorkers()
    {
        List<Unit> workers = SmokeWorkers();
        List<string> details = new();
        int mining = 0, lumber = 0, building = 0, idle = 0;
        foreach (Unit worker in workers)
        {
            string role;
            float distance;
            if (_smokeMiners.Contains(worker))
            {
                role = "采矿";
                distance = _smokeMine == null ? -1f : worker.Position.DistanceTo(_smokeMine.Position);
                mining++;
            }
            else if (worker == _smokeBuilder)
            {
                bool working = State.Sim.AllUnits.Any(unit => unit.SimAlive && unit.Player == State.Sim.ViewPlayer && unit.IsBuilding && unit.SimConstructing);
                Unit site = State.Sim.AllUnits.FirstOrDefault(unit => unit.SimAlive && unit.Player == State.Sim.ViewPlayer && unit.IsBuilding && unit.SimConstructing);
                role = working ? "建造" : "待建";
                distance = site == null ? -1f : worker.Position.DistanceTo(site.Position);
                building++;
            }
            else if (_smokeTree != null)
            {
                role = "伐木";
                distance = worker.Position.DistanceTo(_smokeTree.Position);
                lumber++;
            }
            else
            {
                role = "空闲";
                distance = -1f;
                idle++;
            }
            details.Add($"#{worker.SimulationId}{role}距{(distance < 0f ? "-" : distance.ToString("0"))}");
        }
        return $"总数={workers.Count} 采矿={mining} 伐木={lumber} 建造={building} 空闲={idle} | {string.Join(" ", details)}";
    }

    private string DescribeHudInventory()
    {
        War3WorldView world = State.Visual.World.Entity;
        return world != null ? world.Hud.DescribeInventory() : "无";
    }

    private static string ItemLabel(Item item) => item.Type?.Name ?? item.Type?.Id ?? $"物品{item.Id}";

    private void MarchUnits(List<Unit> units, Vector3 point)
    {
        for (int i = 0; i < units.Count; i++)
        {
            float dx = (i % 3 - 1) * 140f;
            float dz = (i / 3 - 1) * 140f;
            SendOrder(ET.War3OrderKind.Move, point + new Vector3(dx, 0f, dz), false, 0, 0, new List<Unit> { units[i] });
        }
    }

    private void SmokeReport()
    {
        SmokeLearnHolyLight();
        SmokeLearnDefenseAura();
        SmokeHealWoundedFootman();
        SmokeAssignIdleWorkers();
        SmokePickupLoot();
        SmokeUpgradeKeep();

        if (!_smokeRebalanced && _smokeBuilds.Count > 0
            && _smokeBuilds.All(order => OwnBuilding(order.Rawcode, true) != null))
        {
            _smokeRebalanced = true;
            List<Unit> back = SmokeWorkers().Take(3).ToList();
            SelectPresentedRect(back, false);
            _smokePending = () => SendInteract(_smokeMine.Position, _smokeMine, default, null, false);
            _smokePendingDelay = 0.4;
            SmokeShot("rebalance");
            return;
        }

        Unit hero = State.Sim.AllUnits.FirstOrDefault(unit => unit.SimAlive && unit.Player == State.Sim.ViewPlayer && unit.IsHero);
        int footmen = State.Sim.AllUnits.Count(unit => unit.SimAlive && unit.Player == State.Sim.ViewPlayer && unit.TypeId == "hfoo");
        int workers = SmokeWorkers().Count;
        int buildings = State.Sim.AllUnits.Count(unit => unit.SimAlive && unit.Player == State.Sim.ViewPlayer && unit.IsBuilding);
        int kills = State.Sim.AllUnits.Count(unit => !unit.SimAlive && unit.Player == MeleeRules.PlayerNeutralHostile);
        Log.Info($"[SMOKE] 状态 英雄={(hero == null ? "无" : $"{hero.TypeId} Lv{hero.Level} XP{hero.Xp:0} HP{hero.Hp:0}/{hero.MaxHp:0} 位置=({hero.Position.X:0},{hero.Position.Z:0})")} 步兵={footmen} 农民={workers} 建筑={buildings} 野怪死亡={kills} 地面物品={State.Sim.GroundItems.Count} 物品栏={DescribeHudInventory()}");
    }

    private void SmokeShot(string tag)
    {
        try
        {
            Image image = Node.GetViewport().GetTexture()?.GetImage();
            image?.SavePng($"/tmp/smoke_{tag}.png");
        }
        catch (Exception error)
        {
            Log.Warning($"[SMOKE] 截图失败 {tag}: {error.Message}");
        }
    }
}
