using UiCommandKind = ET.Fdf.UiCommandKind;
using GameUiCommand = ET.OpenWC3.Game.GameUiCommand;
using GameUiCommandKind = ET.OpenWC3.Game.GameUiCommandKind;

using Godot;
using System.Collections.Generic;

using ET.Client;
namespace ET.WorldEditor.Game;

public sealed partial class War3GameScene
{
    internal ET.OpenWC3.War3GameplayConfig GameplayConfig() => State.Sim.GameplayConfig ??= LoadGameplayConfig();

    internal ET.OpenWC3.War3GameDataSource GameDataSource()
    {
        if (State.Sim.GameDataSource.Entity is { } existing) return existing;
        ET.OpenWC3.War3GameDataSource source = LoadGameDataSource();
        State.Sim.GameDataSource = source;
        return source;
    }

    private ET.OpenWC3.War3GameDataSource LoadGameDataSource()
    {
        Dictionary<string, byte[]> mapFiles = ET.OpenWC3.GmapPckReader.ReadMapFiles(State.Visual.World.Entity.GmapPath);
        return ClientScene.Entity.AddComponent<ET.OpenWC3.War3GameDataSource, ET.OpenWC3.BinaryTableSource, ET.OpenWC3.DictionaryMapFileSource, ET.OpenWC3.War3GameEdition>(
            ET.OpenWC3.BinaryTableSource.Instance,
            new ET.OpenWC3.DictionaryMapFileSource(mapFiles),
            ET.OpenWC3.War3GameEdition.TheFrozenThrone);
    }

    private ET.OpenWC3.War3GameplayConfig LoadGameplayConfig()
    {
        if (string.IsNullOrEmpty(State.Visual.World.Entity.GmapPath) || !System.IO.File.Exists(State.Visual.World.Entity.GmapPath))
            return ET.OpenWC3.War3GameplayConfig.Default;
        return ET.OpenWC3.War3GameplayConfigSystem.LoadGameplayConfig(GameDataSource());
    }

    internal Unit[] PresentedLiveControlled()
    {
        var views = new List<Unit>();
        foreach (Unit unit in State.UI.Selected)
            if (unit != null && unit.SimAlive) views.Add(unit);
        return views.ToArray();
    }

    internal Unit[] PresentedMovableControlled()
    {
        var views = new List<Unit>();
        foreach (Unit unit in State.UI.Selected)
            if (unit != null && unit.SimAlive && unit.CanMove) views.Add(unit);
        return views.ToArray();
    }

    internal void SelectPresented(Unit unit, bool additive, bool mouseChannel = false)
    {
        if (unit == null) return;
        if (!additive) State.SelectionClear();
        State.SelectionAppend(unit);
        SendSelection(ET.War3SelectionKind.Clicked, new[] { unit }, additive, mouseChannel);
    }

    internal void SelectPresentedRect(IReadOnlyList<Unit> units, bool additive)
    {
        if (!additive) State.SelectionClear();
        if (units != null)
            for (int index = 0; index < units.Count; index++) State.SelectionAppend(units[index]);
        SendSelection(ET.War3SelectionKind.Rect, units, additive);
    }

    internal void SelectPresentedSingle(Unit unit)
    {
        if (unit == null) return;
        SendSelection(ET.War3SelectionKind.Single, new[] { unit });
    }

    internal void SelectPresentedFromGroup(Unit unit)
    {
        if (unit == null) return;
        SendSelection(ET.War3SelectionKind.FromGroup, new[] { unit });
    }

    internal ET.OpenWC3.Vec2 SimPoint(Vector3 world)
    {
        Vector2 map = ToMap(world);
        return new ET.OpenWC3.Vec2(map.X, map.Y);
    }

    public void IssueMoveOrders(Vector3 ground, bool queue)
    {
        SendOrder(ET.War3OrderKind.Move, ground, queue);
    }

    public void IssuePatrolOrders(Vector3 ground, bool queue)
    {
        SendOrder(ET.War3OrderKind.Patrol, ground, queue);
    }

    public void IssueAttackMoveOrders(Vector3 ground, bool queue)
    {
        SendOrder(ET.War3OrderKind.AttackMove, ground, queue);
    }

    public void IssueAttackOrders(Unit target, bool queue)
    {
        if (target == null) return;
        int targetId = target.SimulationId;
        if (targetId <= 0)
        {
            SendOrder(ET.War3OrderKind.Move, target.Position, queue);
            return;
        }
        SendOrder(ET.War3OrderKind.AttackUnit, target.Position, queue, targetId);
    }

    public void IssueStopOrders()
    {
        SendOrder(ET.War3OrderKind.Stop, default, false);
    }

    public void IssueHoldOrders()
    {
        SendOrder(ET.War3OrderKind.Hold, default, false);
    }

    internal bool SendOrder(ET.War3OrderKind kind, Vector3 ground, bool queue, long targetUnitId = 0,
        int targetCreatureId = 0, IReadOnlyList<Unit> units = null)
    {
        ET.War3UnitWorldComponent world = EtUnitWorld;
        ET.Scene client = ClientScene.Entity;
        ET.Scene server = world?.ServerScene.Entity;
        ET.ProcessInnerSender sender = client?.GetComponent<ET.ProcessInnerSender>();
        if (world == null || server == null || sender == null) return false;

        ET.C2M_War3Command message = ET.C2M_War3Command.Create();
        message.Kind = (int)kind;
        message.Queue = queue;
        message.TargetPoint = new Unity.Mathematics.float3(ground.X, ground.Y, ground.Z);
        message.TargetUnitId = targetUnitId;
        message.TargetCreatureId = targetCreatureId;
        message.PlayerId = State.Sim.ViewPlayer;
        if (units != null)
            foreach (Unit unit in units)
            {
                int id = unit?.SimulationId ?? 0;
                if (id > 0) message.UnitIds.Add(id);
            }
        ET.War3ClientSend.Instance?.Send?.Invoke(sender, new ET.FiberInstanceId(server.Fiber.Id, server.InstanceId), message);
        return true;
    }

    internal bool SendUnitOrder(ET.War3OrderKind kind, Vector3 ground, bool queue,
        Unit target, IReadOnlyList<Unit> units = null, int creatureId = 0)
        => SendOrder(kind, ground, queue, target?.SimulationId ?? 0, creatureId, units);

    internal void SendCheat(string action, float centerX, float centerY)
    {
        ET.Scene server = EtUnitWorld.ServerScene.Entity;
        if (server == null) return;
        ET.C2M_War3Cheat message = ET.C2M_War3Cheat.Create();
        message.Action = action;
        message.CenterX = centerX;
        message.CenterY = centerY;
        message.PlayerId = State.Sim.ViewPlayer;
        var sender = server.GetComponent<ET.ProcessInnerSender>();
        ET.War3ClientSend.Instance?.Send?.Invoke(sender, new ET.FiberInstanceId(server.Fiber.Id, server.InstanceId), message);
    }

    internal bool SendChat(string text, bool alliesOnly)
    {
        ET.War3UnitWorldComponent world = EtUnitWorld;
        ET.Scene client = ClientScene.Entity;
        ET.Scene server = world?.ServerScene.Entity;
        ET.ProcessInnerSender sender = client?.GetComponent<ET.ProcessInnerSender>();
        if (world == null || server == null || sender == null) return false;

        ET.C2M_War3Chat message = ET.C2M_War3Chat.Create();
        message.Text = text;
        message.AlliesOnly = alliesOnly;
        message.PlayerId = State.Sim.ViewPlayer;
        ET.War3ClientSend.Instance?.Send?.Invoke(sender, new ET.FiberInstanceId(server.Fiber.Id, server.InstanceId), message);
        return true;
    }

    internal bool SendAlliance(ET.War3AllianceKind kind, int source, int target, int type,
        bool enabled, int stateId, int delta)
    {
        ET.War3UnitWorldComponent world = EtUnitWorld;
        ET.Scene client = ClientScene.Entity;
        ET.Scene server = world?.ServerScene.Entity;
        ET.ProcessInnerSender sender = client?.GetComponent<ET.ProcessInnerSender>();
        if (world == null || server == null || sender == null) return false;

        ET.C2M_War3Alliance message = ET.C2M_War3Alliance.Create();
        message.Kind = (int)kind;
        message.Source = source;
        message.Target = target;
        message.Type = type;
        message.Enabled = enabled;
        message.StateId = stateId;
        message.Delta = delta;
        message.PlayerId = State.Sim.ViewPlayer;
        ET.War3ClientSend.Instance?.Send?.Invoke(sender, new ET.FiberInstanceId(server.Fiber.Id, server.InstanceId), message);
        return true;
    }

    internal bool SendInteract(Vector3 ground, Unit target, TreeState tree, Item item, bool queue)
    {
        ET.War3UnitWorldComponent world = EtUnitWorld;
        ET.Scene client = ClientScene.Entity;
        ET.Scene server = world?.ServerScene.Entity;
        ET.ProcessInnerSender sender = client?.GetComponent<ET.ProcessInnerSender>();
        if (world == null || server == null || sender == null) return false;

        ET.C2M_War3Interact message = ET.C2M_War3Interact.Create();
        message.TargetX = ground.X;
        message.TargetY = ground.Y;
        message.TargetZ = ground.Z;
        message.TargetUnitId = target?.SimulationId ?? 0;
        message.TargetCreatureId = tree != null ? tree.CreationNumber : 0;
        message.TargetItemId = item?.Id ?? 0;
        message.Queue = queue;
        message.PlayerId = State.Sim.ViewPlayer;
        ET.War3ClientSend.Instance?.Send?.Invoke(sender, new ET.FiberInstanceId(server.Fiber.Id, server.InstanceId), message);
        return true;
    }

    private bool SendItemCommand(ET.War3ItemCommandKind kind, Unit source, Unit target,
        int slot, Vector3 point, int targetItemId = 0, bool queue = false, int targetSlot = -1)
    {
        if (source?.SimulationId <= 0) return false;
        ET.War3UnitWorldComponent world = EtUnitWorld;
        ET.Scene client = ClientScene.Entity;
        ET.Scene server = world?.ServerScene.Entity;
        ET.ProcessInnerSender sender = client?.GetComponent<ET.ProcessInnerSender>();
        if (world == null || server == null || sender == null) return false;

        ET.C2M_War3ItemCommand message = ET.C2M_War3ItemCommand.Create();
        message.Kind = (int)kind;
        message.SourceUnitId = source?.SimulationId ?? 0;
        message.TargetUnitId = target?.SimulationId ?? 0;
        message.Slot = slot;
        message.TargetSlot = targetSlot;
        message.TargetItemId = targetItemId;
        message.Queue = queue;
        message.PlayerId = State.Sim.ViewPlayer;
        message.TargetPoint = new Unity.Mathematics.float3(point.X, point.Y, point.Z);
        ET.War3ClientSend.Instance?.Send?.Invoke(sender, new ET.FiberInstanceId(server.Fiber.Id, server.InstanceId), message);
        return true;
    }

    private bool SendFormation(bool enabled)
    {
        ET.Scene client = ClientScene.Entity;
        ET.Scene server = EtUnitWorld?.ServerScene.Entity;
        ET.ProcessInnerSender sender = client?.GetComponent<ET.ProcessInnerSender>();
        if (server == null || sender == null) return false;
        ET.C2M_War3Formation message = ET.C2M_War3Formation.Create();
        message.Enabled = enabled;
        ET.War3ClientSend.Instance?.Send?.Invoke(sender, new ET.FiberInstanceId(server.Fiber.Id, server.InstanceId), message);
        return true;
    }

    private bool SendSelection(ET.War3SelectionKind kind, IReadOnlyList<Unit> units,
        bool additive = false, bool mouseChannel = false, int group = -1)
    {
        ET.War3UnitWorldComponent world = EtUnitWorld;
        ET.Scene client = ClientScene.Entity;
        ET.Scene server = world?.ServerScene.Entity;
        ET.ProcessInnerSender sender = client?.GetComponent<ET.ProcessInnerSender>();
        if (world == null || server == null || sender == null) return false;

        ET.C2M_War3Selection message = ET.C2M_War3Selection.Create();
        message.Kind = (int)kind;
        message.Additive = additive;
        message.MouseChannel = mouseChannel;
        message.Group = group;
        message.PlayerId = State.Sim.ViewPlayer;
        if (units != null)
            foreach (Unit unit in units)
            {
                int id = unit?.SimulationId ?? 0;
                if (id > 0) message.UnitIds.Add(id);
            }
        ET.War3ClientSend.Instance?.Send?.Invoke(sender, new ET.FiberInstanceId(server.Fiber.Id, server.InstanceId), message);
        return true;
    }

    internal void SetControlGroupInput(int group)
    {
        SendSelection(ET.War3SelectionKind.SetGroup, null, group: group);
    }

    internal void AddControlGroupInput(int group)
    {
        SendSelection(ET.War3SelectionKind.AddToGroup, null, group: group);
    }

    /// <summary>
    /// 基础命令（客户端 AddBaseCommands）：移动/巡逻/保持位置只在能移动时才有格子，
    /// 攻击按单位有没有武器给格 —— 混选时「全员都有」才留得下，所以这里不能拿禁用代替缺失。
    /// </summary>
    private void AddStandardCommands(List<CommandEntry> commands, Unit unit)
    {
        if (unit == null) return;

        if (!unit.IsBuilding)
        {
            commands.Add(new CommandEntry
            {
                Id = "cmd-move",
                Name = "移动",
                Kind = UiCommandKind.Move,
                SlotIndex = 0,
                Hotkey = "M",
                Tooltip = "点地面移动。Shift 追加到队列末尾",
                Icon = TechTree.Icon(@"ReplaceableTextures\CommandButtons\BTNMove.blp"),
                Enabled = true,
                Routed = true,
            });

            commands.Add(new CommandEntry
            {
                Id = "cmd-patrol",
                Name = "巡逻",
                Kind = UiCommandKind.Patrol,
                SlotIndex = 4,
                Hotkey = "P",
                Tooltip = "在当前位置与落点之间往返，遇敌自动开火",
                Icon = TechTree.Icon(@"ReplaceableTextures\CommandButtons\BTNPatrol.blp"),
                Enabled = true,
                Routed = true,
            });

            commands.Add(new CommandEntry
            {
                Id = "cmd-hold",
                Name = "保持位置",
                Kind = UiCommandKind.Hold,
                SlotIndex = 2,
                Hotkey = "H",
                Tooltip = "原地不动，只攻击进入射程的敌人",
                Icon = TechTree.Icon(@"ReplaceableTextures\CommandButtons\BTNHoldPosition.blp"),
                Enabled = true,
                Routed = true,
            });
        }

        if (unit.Type is { CanAttack: true })
        {
            commands.Add(new CommandEntry
            {
                Id = "cmd-attack",
                Name = "攻击",
                Kind = UiCommandKind.AttackMove,
                SlotIndex = 3,
                Hotkey = "A",
                Tooltip = "点目标攻击。Shift 追加到队列末尾",
                Icon = TechTree.Icon(@"ReplaceableTextures\CommandButtons\BTNAttack.blp"),
                Enabled = true,
                Routed = true,
            });
        }

        commands.Add(new CommandEntry
        {
            Id = "cmd-stop",
            Name = "停止",
            Kind = UiCommandKind.Stop,
            SlotIndex = 1,
            Hotkey = "S",
            Tooltip = "停下手上的指令并清空队列",
            Icon = TechTree.Icon(@"ReplaceableTextures\CommandButtons\BTNStop.blp"),
            Enabled = true,
            Routed = true,
        });
    }
}
