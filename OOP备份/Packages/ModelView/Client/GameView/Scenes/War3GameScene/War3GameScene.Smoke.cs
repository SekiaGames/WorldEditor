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
        public double LastSend;
        public double LastResume;
    }

    private bool _smokeLogged;
    private double _smokeDiag;
    private double _smokeElapsed;
    private double _smokeThink;
    private int _smokeStage;
    private bool _smokeRebalanced;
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
    private Unit _smokeHall;
    private Unit _smokeMine;
    private TreeState _smokeTree;
    private Unit _smokeAltar;
    private readonly List<SmokeBuildOrder> _smokeBuilds = new();

    private void SmokeTick(float delta)
    {
        if (!_smokeLogged)
        {
            _smokeLogged = true;
            Log.Info($"[SMOKE] tick smoke={Options.Instance.Smoke} ready={GameStartReady} hud={State.Visual.World.Entity?.NewHud != null} units={State.Sim.AllUnits.Count} 类型hpal={ET.WorldEditor.Game.Legacy.UnitFactory.Get("hpal") != null} 类型hfoo={ET.WorldEditor.Game.Legacy.UnitFactory.Get("hfoo") != null} 单位表={TechTree.Source?.Units.Count} pal类={string.Join(",", TechTree.Source.Units.Select(u => u.Id).Where(id => id.Contains("pal")))} 大写={ET.WorldEditor.Game.Legacy.UnitFactory.Get("Hpal") != null}");
        }
        if (!Options.Instance.Smoke || !GameStartReady || State.Visual.World.Entity?.NewHud == null) return;
        _smokeElapsed += delta;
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

        int miners = Math.Min(4, workers.Count - 1);
        List<Unit> mining = workers.Take(miners).ToList();
        Unit lumber = workers[miners];
        SelectPresentedRect(mining, false);
        Log.Info($"[SMOKE] 选中采矿农民 {mining.Count} 金矿={_smokeMine.TypeId} 树={_smokeTree.Id}");
        _smokePending = () =>
        {
            SendInteract(_smokeMine.Position, _smokeMine, null, null, false);
            SelectPresentedRect(new[] { lumber }, false);
        };
        _smokePendingDelay = 0.4;
        _smokeStage = 1;
        _smokeElapsed = 0;
        SmokeShot("eco_select");
    }

    private void SmokeOrderEconomy()
    {
        SendInteract(_smokeTree.Position, null, _smokeTree, null, false);
        Log.Info($"[SMOKE] 下达采矿与伐木：农民 {SmokeWorkers().Count} 树距离={_smokeTree.Position.DistanceTo(_smokeHall.Position):0} 树号={_smokeTree.CreationNumber}");
        SmokeShot("eco_order");
        _smokeStage = 2;
        _smokeElapsed = 0;
    }

    private void SmokeSetup()
    {
        if (_smokeHall == null || !_smokeHall.SimAlive) return;
        List<Unit> workers = SmokeWorkers();
        _smokeBuilds.Clear();
        AddSmokeBuild("halt", workers.ElementAtOrDefault(0), new[]
        {
            _smokeHall.Position + new Vector3(360f, 0f, 360f),
            _smokeHall.Position + new Vector3(-360f, 0f, 360f),
            _smokeHall.Position + new Vector3(0f, 0f, 460f),
        });
        AddSmokeBuild("hhou", workers.ElementAtOrDefault(1), new[]
        {
            _smokeHall.Position + new Vector3(360f, 0f, -80f),
            _smokeHall.Position + new Vector3(-360f, 0f, -80f),
            _smokeHall.Position + new Vector3(-80f, 0f, -360f),
        });
        AddSmokeBuild("hbar", workers.ElementAtOrDefault(2),
            SmokeRingPoints(_smokeHall.Position, 760f, 24)
                .Concat(SmokeRingPoints(_smokeHall.Position, 980f, 16)).ToArray());
        SelectPresentedRect(new[] { _smokeHall }, false);
        Log.Info($"[SMOKE] 城镇大厅训练农民，建筑计划 祭坛/农场/兵营 工人={workers.Count}");
        _smokePending = () =>
        {
            State.SendTargetCommand(GameUiCommandKind.Train, _smokeHall, null, default, "hpea", false);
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

    private static IEnumerable<Vector3> SmokeRingPoints(Vector3 center, float radius, int count)
    {
        for (int i = 0; i < count; i++)
        {
            float angle = Mathf.Tau * i / count;
            yield return center + new Vector3(Mathf.Cos(angle) * radius, 0f, Mathf.Sin(angle) * radius);
        }
    }

    private void AddSmokeBuild(string rawcode, Unit worker, Vector3[] points)
    {
        if (worker == null) return;
        _smokeBuilds.Add(new SmokeBuildOrder
        {
            Rawcode = rawcode,
            Worker = worker,
            Points = points,
            LastSend = double.NegativeInfinity,
        });
    }

    private void SendSmokeBuild(SmokeBuildOrder order)
    {
        if (order.Worker == null || !order.Worker.SimAlive || HasOwnBuilding(order.Rawcode)) return;
        if (_smokeElapsed - order.LastSend < 4.0 || order.Attempt >= order.Points.Length) return;
        order.LastSend = _smokeElapsed;
        Vector3 point = order.Points[order.Attempt++];
        State.SendTargetCommand(GameUiCommandKind.Build, order.Worker, null, point, order.Rawcode, false);
        Log.Info($"[SMOKE] 建造 {order.Rawcode} 工人={order.Worker.TypeId} 位置=({point.X:0},{point.Z:0}) 第{order.Attempt}次");
    }

    private bool HasOwnBuilding(string rawcode)
        => State.Sim.AllUnits.Any(unit => unit.Player == State.Sim.ViewPlayer && unit.TypeId == rawcode);

    private Unit OwnBuilding(string rawcode, bool complete)
        => State.Sim.AllUnits.FirstOrDefault(unit => unit.Player == State.Sim.ViewPlayer && unit.TypeId == rawcode
            && unit.SimAlive && (!complete || !unit.IsUnderConstruction));

    private void SmokeManage()
    {
        if ((int)_smokeElapsed % 3 == 0)
        {
            Log.Info($"[SMOKE] 经济 祭坛在建={OwnBuilding("halt", true) == null} 兵营在建={OwnBuilding("hbar", true) == null} 金={GoldOf(State.Sim.ViewPlayer)} 木={LumberOf(State.Sim.ViewPlayer)} 农民={SmokeWorkers().Count} 建筑={State.Sim.AllUnits.Count(u => u.SimAlive && u.Player == State.Sim.ViewPlayer && u.IsBuilding)} 部队={State.Sim.AllUnits.Count(u => u.SimAlive && u.Player == State.Sim.ViewPlayer && !u.IsBuilding)} 工人位置={string.Join(";", SmokeWorkers().Select(w => $"({w.Position.X:0},{w.Position.Z:0})"))} 矿位=({_smokeMine?.Position.X:0},{_smokeMine?.Position.Z:0}) 单位={string.Join(";", State.Sim.AllUnits.Where(u => u.SimAlive && u.Player == State.Sim.ViewPlayer && !u.IsBuilding).Select(u => $"{u.TypeId}{u.IsHero}{(u.IsWorker ? "w" : "")}({u.Position.X:0},{u.Position.Z:0})"))}");
        }
        foreach (SmokeBuildOrder order in _smokeBuilds)
        {
            SendSmokeBuild(order);
        }
        foreach (SmokeBuildOrder order in _smokeBuilds)
        {
            Unit site = OwnBuilding(order.Rawcode, false);
            if (site == null || !site.IsUnderConstruction || order.Worker == null) continue;
            if (_smokeElapsed - order.LastResume < 8.0) continue;
            order.LastResume = _smokeElapsed;
            SelectPresentedRect(new List<Unit> { order.Worker }, false);
            _smokePending = () => SendInteract(site.Position, site, null, null, false);
            _smokePendingDelay = 0.4;
            Log.Info($"[SMOKE] 续建 {order.Rawcode} 工人={order.Worker.TypeId} 剩余={site.BuildRemaining:0}");
            break;
        }

        if (!_smokeRebalanced && _smokeBuilds.Count > 0
            && _smokeBuilds.All(order => OwnBuilding(order.Rawcode, true) != null))
        {
            _smokeRebalanced = true;
            List<Unit> back = SmokeWorkers().Take(3).ToList();
            SelectPresentedRect(back, false);
            _smokePending = () => SendInteract(_smokeMine.Position, _smokeMine, null, null, false);
            _smokePendingDelay = 0.4;
            SmokeShot("rebalance");
            return;
        }

        Unit hero = State.Sim.AllUnits.FirstOrDefault(unit => unit.SimAlive && unit.Player == State.Sim.ViewPlayer && unit.IsHero);
        Unit altar = OwnBuilding("halt", complete: true);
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
        if (footmen < 3 && barracks != null && GoldOf(State.Sim.ViewPlayer) >= 270
            && _smokeElapsed - _smokeFootTry >= 20.0)
        {
            _smokeFootTry = _smokeElapsed;
            SelectPresentedRect(new[] { barracks }, false);
            _smokePending = () =>
            {
                for (int i = 0; i < 6; i++) State.SendTargetCommand(GameUiCommandKind.Train, barracks, null, default, "hfoo", false);
                Log.Info("[SMOKE] 兵营训练步兵 hfoo x6");
            };
            _smokePendingDelay = 0.4;
            SmokeShot("barracks");
            return;
        }

        Unit creep = State.Sim.AllUnits
            .Where(unit => unit.SimAlive && unit.Player == MeleeRules.PlayerNeutralHostile)
            .OrderBy(unit => unit.Position.DistanceSquaredTo(_smokeHall.Position))
            .FirstOrDefault();
        if (hero != null && hero.Hp < hero.MaxHp * 0.4f)
            _smokeRetreated = true;
        else if (hero != null && hero.Hp > hero.MaxHp * 0.75f)
            _smokeRetreated = false;
        if (hero != null && _smokeRetreated && hero.Position.DistanceSquaredTo(_smokeHall.Position) > 900f)
        {
            List<Unit> escape = new() { hero };
            escape.AddRange(State.Sim.AllUnits.Where(unit => unit.SimAlive && unit.Player == State.Sim.ViewPlayer && unit.TypeId == "hfoo").Take(3));
            SelectPresentedRect(escape, false);
            _smokePending = () => MarchUnits(escape, _smokeHall.Position);
            _smokePendingDelay = 0.3;
            Log.Info($"[SMOKE] 撤退回大厅 HP{hero.Hp:0}/{hero.MaxHp:0} 步兵={footmen}");
            return;
        }
        if (_smokeAttacked && _smokeElapsed - _smokeCombatStart >= 25.0)
        {
            _smokeAttacked = false;
            SmokeReport();
            SmokeShot("combat");
            _smokeThink = 5.0;
        }
        if (hero != null && !_smokeRetreated && footmen >= 3 && creep == null
            && _smokeElapsed - _smokeContactAt >= 25.0)
        {
            _smokeContactAt = _smokeElapsed;
            List<Unit> march = new() { hero };
            march.AddRange(State.Sim.AllUnits.Where(unit => unit.SimAlive && unit.Player == State.Sim.ViewPlayer && unit.TypeId == "hfoo").Take(3));
            SelectPresentedRect(march, false);
            _smokePending = () => MarchUnits(march, new Vector3(-7666f, 0f, 6157f));
            _smokePendingDelay = 0.3;
            Log.Info($"[SMOKE] 开赴野怪营地 英雄=({hero.Position.X:0},{hero.Position.Z:0}) HP{hero.Hp:0} 步兵={footmen} 可见野怪={State.Sim.AllUnits.Count(u => u.Player == MeleeRules.PlayerNeutralHostile)}");
            return;
        }
        if (hero != null && !_smokeRetreated && footmen >= 3 && creep != null
            && _smokeElapsed - _smokeContactAt >= 60.0)
        {
            _smokeContactAt = _smokeElapsed;
            _smokeAttacked = true;
            _smokeClashed = false;
            _smokeCombatStart = _smokeElapsed;
            List<Unit> army = new() { hero };
            army.AddRange(State.Sim.AllUnits.Where(unit => unit.SimAlive && unit.Player == State.Sim.ViewPlayer && unit.TypeId == "hfoo").Take(3));
            SelectPresentedRect(army, false);
            List<Unit> heroOnly = new() { hero };
            List<Unit> footOnly = army.Where(unit => unit.TypeId == "hfoo").ToList();
            _smokePending = () =>
            {
                SendOrder(ET.War3OrderKind.AttackMove, creep.Position, false);
                Log.Info($"[SMOKE] 进攻 野怪={creep.TypeId} HP{creep.Hp:0} 英雄HP{hero.Hp:0} 步兵={footmen} 位置=({creep.Position.X:0},{creep.Position.Z:0})");
                SmokeShot("army");
            };
            _smokePendingDelay = 0.5;
            return;
        }

    }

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
        if (!_smokeRebalanced && _smokeBuilds.Count > 0
            && _smokeBuilds.All(order => OwnBuilding(order.Rawcode, true) != null))
        {
            _smokeRebalanced = true;
            List<Unit> back = SmokeWorkers().Take(3).ToList();
            SelectPresentedRect(back, false);
            _smokePending = () => SendInteract(_smokeMine.Position, _smokeMine, null, null, false);
            _smokePendingDelay = 0.4;
            SmokeShot("rebalance");
            return;
        }

        Unit hero = State.Sim.AllUnits.FirstOrDefault(unit => unit.SimAlive && unit.Player == State.Sim.ViewPlayer && unit.IsHero);
        int footmen = State.Sim.AllUnits.Count(unit => unit.SimAlive && unit.Player == State.Sim.ViewPlayer && unit.TypeId == "hfoo");
        int workers = SmokeWorkers().Count;
        int buildings = State.Sim.AllUnits.Count(unit => unit.SimAlive && unit.Player == State.Sim.ViewPlayer && unit.IsBuilding);
        int kills = State.Sim.AllUnits.Count(unit => !unit.SimAlive && unit.Player == MeleeRules.PlayerNeutralHostile);
        Log.Info($"[SMOKE] 状态 英雄={(hero == null ? "无" : $"{hero.TypeId} Lv{hero.Level} XP{hero.Xp:0} HP{hero.Hp:0}/{hero.MaxHp:0} 位置=({hero.Position.X:0},{hero.Position.Z:0})")} 步兵={footmen} 农民={workers} 建筑={buildings} 野怪死亡={kills}");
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
