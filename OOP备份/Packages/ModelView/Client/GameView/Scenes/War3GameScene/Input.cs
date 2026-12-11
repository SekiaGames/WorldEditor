using Godot;
using System;
using System.Collections.Generic;

namespace ET.WorldEditor.Game;

public sealed partial class War3GameScene
{
    internal void RecallControlGroup(int group, bool center)
    {
        if (!SendSelection(ET.War3SelectionKind.RecallGroup, null, group: group)) return;
        State.UI.PendingRecallCenter = center;
    }


    private void FocusSelectedCenter()
    {
        if (State.UI.Selected.Count == 0) return;
        Vector3 sum = Vector3.Zero;
        foreach (Unit unit in State.UI.Selected) sum += unit.Position;
        State.Visual.Camera?.Focus(sum / State.UI.Selected.Count);
    }

    private void PushClick(Vector2 position, MouseButton button)
    {
        var press = new InputEventMouseButton
        {
            ButtonIndex = button,
            Pressed = true,
            Position = position,
            GlobalPosition = position,
        };
        var release = new InputEventMouseButton
        {
            ButtonIndex = button,
            Pressed = false,
            Position = position,
            GlobalPosition = position,
        };
        GetViewport().PushInput(press);
        GetViewport().PushInput(release);
    }


    /// <summary>
    /// 选择里"当前聚焦"的那个单位。命令卡、头像、热键都跟它走，成员本身不因切子组而减少
    /// （客户端 PlayerSelectionController.Primary）。
    /// </summary>
    private Unit PrimarySelection()
        => State.UI.Selected.Count > 0 ? PresentationById(State.UI.SelectionPrimaryId) ?? State.UI.Selected[0] : null;

    private void RefreshSelection()
    {
        // 单位选择与"选中的地面物品"互斥：只要选了单位就收起物品详情。
        if (State.UI.Selected.Count > 0) State.UI.SelectedGroundItem = null;
        Unit primary = PrimarySelection();
        if (primary != null && !State.UI.Selected.Contains(primary))
            primary = State.UI.Selected.Count > 0 ? State.UI.Selected[0] : null;
        IReadOnlyList<Unit> cargo = UI.SelectionGroupFrame.DisplayedCargo(primary, State.UI.Selected,
            primary != null && CanControl(primary));
        State.Visual.World.Entity.Hud?.SetSelection(State.UI.Selected, primary, cargo);
    }

    /// <summary>地面物品被点中：清掉单位选择，右下角改显示物品详情（客户端 SelectGroundItem）。</summary>
    internal void SelectGroundItem(Item item)
    {
        if (item == null || !item.OnGround) return;
        ClearSelection();
        State.UI.SelectedGroundItem = item;
        RefreshHud();
    }

    internal void ClearGroundItemSelection()
    {
        if (State.UI.SelectedGroundItem == null) return;
        State.UI.SelectedGroundItem = null;
        RefreshHud();
    }

    private void UpdateGroundItemDetail()
    {
        Item item = State.UI.SelectedGroundItem;
        if (item != null && (!item.OnGround || item.Node == null)) State.UI.SelectedGroundItem = item = null;
        if (item == null || State.UI.Selected.Count > 0)
        {
            State.Visual.World.Entity.NewHud?.SetGroundItem(null, 0);
            return;
        }
        State.Visual.World.Entity.NewHud?.SetGroundItem(item.Type, ItemCharges.Left(item));
    }

    internal bool CanControl(Unit unit, bool advanced = false)
    {
        if (unit == null || !unit.SimAlive || unit.Removed) return false;
        if (unit.Player == State.Sim.ViewPlayer) return true;
        return PlayerAlliance(unit.Player, State.Sim.ViewPlayer, advanced ? 7 : 6);
    }

    /// <summary>Tab: 在当前选择内部轮换主位到下一个子组（原版 "Switch between subgroups"）。</summary>
    public void CycleSubgroup() => SendSelection(ET.War3SelectionKind.CycleSubgroup, Array.Empty<Unit>());

    private void CloseLearnMenu()
    {
        State.Visual.World.Entity.NewHud?.CloseLearnMenu();
        UpdateCommandCard();
    }

    /// <summary>客户端 Mac 桌面：聊天既是显示也是地图命令入口（秘籍/触发器都靠聊天事件）。</summary>
    internal void SendPlayerChat(string message, bool alliesOnly)
    {
        if (string.IsNullOrWhiteSpace(message)) return;
        string body = message.Length > 255 ? message[..255] : message;
        if (!SendChat(body, alliesOnly)) return;
        Log.Info($"[CHAT] 对象={(alliesOnly ? "盟友" : "所有人")} {body}");
    }

    private void CycleTownCenters()
    {
        var halls = new List<Unit>();
        foreach (Unit unit in State.Sim.AllUnits)
        {
            if (!unit.SimAlive || unit.Player != State.Sim.ViewPlayer || !unit.IsBuilding) continue;
            if (unit.Type.FoodMade <= 0 || unit.Type.Trains.Length == 0) continue;
            if (!CanControl(unit)) continue;
            halls.Add(unit);
        }
        if (halls.Count == 0) return;

        Unit current = PrimarySelection();
        int start = 0;
        for (int index = 0; index < halls.Count; index++)
        {
            if (!ReferenceEquals(halls[index], current)) continue;
            start = (index + 1) % halls.Count;
            break;
        }
        Unit next = halls[start];
        SelectPresentedSingle(next);
        State.Visual.Camera?.Focus(next.Position);
    }

    private void CenterCameraOnSelection()
    {
        Unit primary = PrimarySelection();
        if (primary != null) State.Visual.Camera?.Focus(primary.Position);
    }

    internal void ToggleFormationMovement()
    {
        State.UI.FormationMovementEnabled = !State.UI.FormationMovementEnabled;
        SendFormation(State.UI.FormationMovementEnabled);
        State.Visual.World.Entity.NewHud?.Minimap.SetFilterState(State.UI.MinimapFilter.AllyState, State.UI.MinimapFilter.ShowCreeps,
            State.UI.MinimapFilter.AllyEnabled, State.UI.MinimapFilter.CreepEnabled, State.UI.FormationMovementEnabled);
    }

    internal bool TryMinimapAltShortcut(char key)
        => State.Visual.World.Entity.NewHud?.Minimap.HandleAltShortcut(key) == true;

    /// <summary>玩家自己的操作改了选择/目标：作废待定的指令与施法（客户端 CancelPending）。</summary>
    public void CancelPending() => State.UI.CommandInteraction?.CancelPending();

    internal bool CommandPending() => State.UI.CommandInteraction is { HasPending: true };

    internal bool BuildingPlacementActive() => State.UI.CommandInteraction is { IsBuildingPlacement: true };

    internal bool IssuePendingAt(Vector2 screen) => State.UI.CommandInteraction?.IssueAt(screen) == true;

    /// <summary>命令卡待定格跟着组件走（客户端 CommandCardBuilder.UpdatePending）。</summary>
    internal void UpdatePendingHighlight() => State.Visual.World.Entity.Hud?.UpdatePending(State.UI.CommandInteraction?.Pending);

    /// <summary>把单位从选择里摘掉：走控制器，主位与选/取消选中事件都跟着更新。</summary>
    private bool DropFromSelection(Unit unit)
    {
        if (unit == null || !State.UI.Selected.Contains(unit)) return false;
        return SendSelection(ET.War3SelectionKind.Remove, new[] { unit });
    }

    private void ClearSelection()
    {
        SendSelection(ET.War3SelectionKind.Clear, null);
    }

    private Unit PickUnit(Vector2 screenPosition, int player, bool anyPlayer = false,
        bool includeCorpses = false)
        => State.UI.Picking.Entity?.PickUnit(screenPosition, player, anyPlayer, includeCorpses);

    private Unit PickUnit(Vector2 screenPosition, Func<Unit, bool> predicate)
        => State.UI.Picking.Entity?.PickUnit(screenPosition, predicate);
}
