using GameUiCommand = ET.OpenWC3.Game.GameUiCommand;
using GameUiCommandKind = ET.OpenWC3.Game.GameUiCommandKind;
using Godot;
using System.Collections.Generic;

using ET.Client;
namespace ET.WorldEditor.Game;

/// <summary>
/// 技能施放输入与命令卡。对标客户端 Game/Scenes/War3GameScene/QuickCast.cs：
/// 点技能按钮进入待施放状态 → 再点目标/地面施放；右键或 Esc 取消。
/// </summary>
public sealed partial class War3GameScene
{
    public void CancelCast() => State.UI.CommandInteraction?.CancelPending();

    /// <summary>左键点击时优先走施法/物品使用；返回 true 表示这次点击已被消费掉。</summary>
    public bool TryCastAt(Vector2 screenPosition) => State.UI.CommandInteraction?.IssueAt(screenPosition) == true;

    /// <summary>
    /// 待施法的目标单位直接落到某个单位上（点选择面板头像 / 点矿里的工人走这里）。
    /// </summary>
    public bool TryCastOnUnit(Unit unit) => State.UI.CommandInteraction?.TryIssueUnitTarget(unit) == true;

    /// <summary>命令卡/小键盘点击物品：交给命令交互组件判定目标模式。</summary>
    private void ActivateItem(Unit hero, int slot)
        => State.UI.CommandInteraction?.ActivateUseItemFor(hero, slot);

    /// <summary>
    /// 原版命令卡是 4×3，物品栏固定占**右两列**（第 3、4 列 × 3 行），技能占左两列。
    /// 槽位顺序按行铺：2,3 / 6,7 / 10,11。
    /// </summary>

    internal bool HasPendingItemDrop => State.UI.PendingDropItemHero != null;

    internal bool BeginItemDropPending(Unit hero, int slot)
    {
        Item item = hero?.Inventory != null && slot >= 0 && slot < hero.Inventory.Length
            ? hero.Inventory[slot] : null;
        if (item?.Type == null) return false;
        if (!item.Type.Value.Droppable)
        {
            State.Visual.World.Entity.Hud?.SetHint("任务物品，无法丢弃。");
            return false;
        }
        if (!CanControl(hero)) return false;
        State.UI.PendingDropItemHero = hero;
        State.UI.PendingDropItemSlot = slot;
        State.Visual.World.Entity.Hud?.SetHint($"左键点击地面放下 {item.Type.Value.Name}，右键取消。");
        return true;
    }

    internal void CancelItemDropPending()
    {
        State.UI.PendingDropItemHero = default;
        State.UI.PendingDropItemSlot = -1;
    }

    internal bool TryDropPendingItemAt(Vector2 screenPosition)
    {
        Unit hero = State.UI.PendingDropItemHero;
        int slot = State.UI.PendingDropItemSlot;
        if (hero == null || slot < 0) return false;
        if (!hero.SimAlive || hero.Removed || !CanControl(hero)
            || !TryGroundPoint(screenPosition, out Vector3 ground))
        {
            CancelItemDropPending();
            return false;
        }
        CancelItemDropPending();
        if (!DropSimItem(hero, slot, ground))
        {
            State.Visual.World.Entity.Hud?.SetHint("该物品无法丢弃。");
            return true;
        }
        return true;
    }

    /// <summary>选中单位的热键：小键盘 1~6 用物品；字母键按命令卡当前可见按钮的 Hotkey 分发。</summary>
    public bool TrySelectionHotkey(Key keycode)
    {
        if (State.UI.Selected.Count == 0) return false;
        Unit picked = State.UI.Selected.Count == 1 ? PrimarySelection() : null;

        if (picked != null && TrySelectionItemHotkey(picked, keycode)) return true;

        char pressed = KeyToLetter(keycode);
        if (pressed == '\0') return false;
        CommandEntry entry = State.Visual.World.Entity.Hud?.CommandAtHotkey(pressed);
        if (entry == null) return false;
        if (entry.Routed)
            return State.UI.CommandInteraction?.Activate(new GameUiCommand((GameUiCommandKind)(int)entry.Kind,
                entry.Payload, entry.SlotIndex)) == true;
        if (entry.Action == null) return false;
        entry.Action();
        return true;
    }

    /// <summary>小键盘 1~6 对应物品栏六格（原版物品热键就在小键盘上）。</summary>
    public bool TryInventoryHotkey(Key keycode)
    {
        if (State.Visual.World.Entity.Hud == null) return false;
        // 不再是"只有英雄"：Aihn/Aion/Aien 这类 2 格单位同样有物品栏。
        if (State.UI.Selected.Count != 1 || PrimarySelection()?.Inventory.Usable != true) return false;
        int slot = keycode switch
        {
            Key.Kp1 => 0,
            Key.Kp2 => 1,
            Key.Kp3 => 2,
            Key.Kp4 => 3,
            Key.Kp5 => 4,
            Key.Kp6 => 5,
            _ => -1,
        };
        return slot >= 0 && State.Visual.World.Entity.Hud.ActivateItemSlot(slot);
    }

    private bool TrySelectionItemHotkey(Unit picked, Key keycode)
    {
        int slot = (int)(keycode - Key.Kp1);
        if (slot is < 0 or >= Unit.InventorySize || !picked.Inventory.Usable) return false;
        Item item = picked.Inventory[slot];
        if (item?.Type == null) return false;
        ActivateItem(picked, slot);
        return true;
    }

    private static char KeyToLetter(Key keycode)
    {
        if (keycode < Key.A || keycode > Key.Z) return '\0';
        return (char)('A' + (int)(keycode - Key.A));
    }

    /// <summary>
    /// 物品格：原版是英雄面板右下 2×3 的格子，这里先并到命令卡上（一物一格）。
    /// 能主动用的点一下就用（或进选目标），用不了的/右键都是丢到地上。
    /// <paramref name="controllable"/> 为 false 时是「看敌人的包」：照样显示图标与提示，但一律不可点。
    /// </summary>
    private void AddInventoryCommands(Unit hero, bool controllable)
    {
        var entries = new List<CommandEntry>(Unit.InventorySize);
        for (int slot = 0; slot < Unit.InventorySize; slot++)
        {
            Item item = hero.Inventory[slot];
            if (item?.Type == null)
            {
                entries.Add(null);
                continue;
            }

            int captured = slot;
            bool ready = controllable && item.Usable;
            int charges = ItemCharges.Left(item);
            string cost = item.CooldownRemaining > 0f
                ? $"{Mathf.CeilToInt(item.CooldownRemaining)}s"
                : charges > 0 ? charges.ToString() : "";
            entries.Add(new CommandEntry
            {
                Id = item.Type.Value.Id,
                Name = item.Type.Value.Name,
                Cost = cost,
                Kind = ET.Fdf.UiCommandKind.UseItem,
                Payload = item.Type.Value.Id,
                SlotIndex = captured,
                Hotkey = controllable ? (slot + 1).ToString() : "",
                Tooltip = controllable ? ItemTooltip(hero, slot, item)
                    : $"{item.Type.Value.Name}（等级 {item.Type.Value.Level} {item.Type.Value.Class}）\n敌方物品，不可使用",
                Icon = TechTree.Icon(item.Type.Value.IconArt),
                Enabled = controllable,
                RightAction = controllable ? (ready
                    ? () => ActivateItem(hero, captured)
                    : () => BeginItemDropPending(hero, captured)) : null,
                CooldownRemaining = item.CooldownRemaining,
                CooldownTotal = item.CooldownRemaining,
                Charges = charges,
                MaxCharges = item.Type.Value.Uses,
                Routed = controllable,
            });
        }
        State.Visual.World.Entity.Hud?.SetInventory(entries);
    }

    private string ItemTooltip(Unit hero, int slot, Item item)
    {
        if (item.Type is not { } type) return "";
        string text = War3Text.Describe(type.Ubertip ?? "");
        bool unitTarget = item.UnitTarget;
        bool pointTarget = item.PointTarget;
        bool usable = item.Usable;
        string action = !type.Droppable ? "任务物品，无法丢弃"
            : unitTarget ? "左键：使用（选目标）"
            : pointTarget ? "左键：使用（选落点）"
            : usable ? "左键：使用" : "左键：拿起，再点击地面放下";
        text += (text.Length > 0 ? "\n" : "") + action;
        if (item.CooldownRemaining > 0f) text += $"\n冷却 {item.CooldownRemaining:0.0}s";
        int charges = ItemCharges.Left(item);
        if (charges > 0) text += $"\n剩余 {charges} 次";
        return text;
    }

}
