using UiCommand = ET.Fdf.UiCommand;
using UiCommandKind = ET.Fdf.UiCommandKind;
using IUiCommandListener = ET.Fdf.IUiCommandListener;
using GameUiCommand = ET.OpenWC3.Game.GameUiCommand;
using Godot;
using System;
using System.Collections.Generic;
using ET.Client;

namespace ET.WorldEditor.Game.UI;





[EnableClass]
public sealed class MeleeHudController : IUiCommandListener, ET.Client.IUIGameHudCommandExecutor
{
    readonly GameHudScreen _host;
    string _hint;

    public Func<Unit, string> DetailProvider;
    public Action<Unit> SelectionSlotClicked;
    public Func<IReadOnlyList<CommandEntry>> CommandSource;
    public Func<UiCommand, bool> CommandRouter;

    public MeleeHudController(GameHudScreen host, string mapName)
    {
        _host = host;
        _host.Listener = this;
    }

    public void SetSelection(IReadOnlyList<Unit> selected, Unit primary,
        IReadOnlyList<Unit> cargo = null)
    {
        _host.SetSelection(primary, selected ?? Array.Empty<Unit>(), cargo);
    }

    public bool LearnMenuOpen => _host.LearnMenuOpen;

    public bool BuildMenuOpen => _host.BuildMenuOpen;

    public bool SpellBookOpen => _host.SpellBookOpen;

    public string CurrentSpellBookId => _host.CurrentSpellBookId;
    public long SpellBookOwnerId => _host.SpellBookOwnerId;

    public void OpenLearnMenu(Unit selected) => _host.OpenLearnMenu(selected);

    public void CloseLearnMenu() => _host.CloseLearnMenu();

    public void OpenBuildMenu(Unit selected) => _host.OpenBuildMenu(selected);

    public void CloseBuildMenu() => _host.CloseBuildMenu();

    public void OpenSpellBook(Unit selected, string bookId) => _host.OpenSpellBook(selected, bookId);

    public void BackFromSpellBook() => _host.BackFromSpellBook();

    public void BackMenu() => _host.BackMenu();

    public void ClickCommandSlot(int slot) => _host.ClickCommandSlot(slot);

    public CommandEntry CommandAtHotkey(char hotkey) => _host.CommandAtHotkey(hotkey);

    public string DescribeCommandSlots() => _host.DescribeCommandSlots();

    public string DescribeInventory() => _host.DescribeInventory();

    public void SetSelectionBox(Rect2 rect, bool visible) => _host.SetSelectionBox(rect, visible);

    public void SetPendingCommand(UiCommandKind? kind) => _host.SetPendingCommand(kind);

    public void UpdatePending(GameUiCommand? pending) => _host.UpdatePending(pending);

    public UiCommand? CommandAtSlot(int slot) => _host.CommandAtSlot(slot);

    public CommandEntry SlotEntryAt(int slot) => _host.SlotEntryAt(slot);

    public (string IconPath, string Hotkey, bool Castable) CommandSlotView(int slot)
        => _host.CommandSlotView(slot);

    public int[] CastableCommandSlots() => _host.CastableCommandSlots();


    public void SetCommands(IReadOnlyList<CommandEntry> commands)
    {
        _host.SetCommands(commands);
    }

    public void RefreshCommands()
    {
        SetCommands(CommandSource?.Invoke() ?? Array.Empty<CommandEntry>());
    }

    public void SetInventory(IReadOnlyList<CommandEntry> items)
    {
        _host.SetInventory(items);
    }

    public void SetQueueSlots(IReadOnlyList<QueueEntry> entries)
    {
        _host.SetQueueSlots(entries);
    }

    public void SetConstructionRow(string action, float ratio, Texture2D icon, string tooltip) =>
        _host.SetConstructionRow(action, ratio, icon, tooltip);

    public void UpdateUnitInfo(Unit view, War3UiSkin? skin,
        Func<int, int> techLevel = null)
    {
        _host.SetUnitInfo(view, techLevel);
        _host.RefreshUnitInfoHover();
    }

    public void SetHint(string text)
    {
        _hint = text;
        _host.ShowCommandError(text);
    }

    public bool ActivateItemSlot(int index)
    {
        CommandEntry entry = _host.InventoryEntryAt(index);
        if (entry == null) return false;
        if (entry is not { Enabled: true }) return false;
        if (entry.Routed)
        {
            CommandRouter?.Invoke(new UiCommand(UiCommandKind.UseItem, entry.Payload, index));
            return true;
        }
        if (entry.Action == null) return false;
        entry.Action();
        return true;
    }

    public static string ItemDetailText(ItemType? itemType)
    {
        if (itemType is not { } item) return "";
        var lines = new List<string> { item.Name };
        string bonus = War3Text.Describe(item.BonusText);
        if (!string.IsNullOrWhiteSpace(bonus) && bonus != "-") lines.Add(bonus);
        var meta = new List<string> { $"等级 {item.Level}" };
        if (item.GoldCost > 0) meta.Add($"{item.GoldCost} 金");
        if (item.Uses > 0) meta.Add($"{item.Uses} 次");
        if (item.PowerUp) meta.Add("一次性");
        lines.Add(string.Join("    ", meta));
        string description = War3Text.Describe(item.Ubertip);
        if (string.IsNullOrWhiteSpace(description)) description = War3Text.Describe(item.Tip);
        if (!string.IsNullOrWhiteSpace(description)) lines.Add(description);
        return string.Join("\n", lines);
    }

    public EntityRef<War3UiSoundService> UiSounds { get; set; }

    void ET.Client.IUIGameHudCommandExecutor.ExecuteCommandSlot(int slot, int eventKind)
    {
        CommandEntry entry = _host.SlotEntryAt(slot);
        if (entry == null) return;
        OnUiCommand(new UiCommand(entry.Kind, entry.Payload, slot, entry, NativeEventKind: eventKind));
    }

    void ET.Client.IUIGameHudCommandExecutor.ExecuteInventoryItem(int slot, bool right)
    {
        CommandEntry entry = _host.InventoryEntryAt(slot);
        if (entry == null) return;
        OnUiCommand(new UiCommand(entry.Kind, entry.Payload, slot, entry,
            NativeEventKind: right ? 2 : 1));
    }

    public void OnUiCommand(UiCommand command)
    {
        UiSounds.Entity?.Play(command.Kind == UiCommandKind.SelectUnit
            ? "SubGroupSelectionChange" : "InterfaceClick");
        if (command.Context is not CommandEntry entry)
        {
            CommandRouter?.Invoke(command);
            return;
        }
        if (command.NativeEventKind >= 2)
        {
            if (entry.NativeBinding != null && CommandRouter?.Invoke(new UiCommand(
                UiCommandKind.ToggleAutoCast, entry.Payload, entry.SlotIndex, entry,
                NativeBinding: entry.NativeBinding, NativeEventKind: 4)) == true) return;
            if (entry.SupportsAutoCast)
            {
                CommandRouter?.Invoke(new UiCommand(UiCommandKind.ToggleAutoCast,
                    entry.Payload, entry.SlotIndex, entry));
                return;
            }
            entry.RightAction?.Invoke();
            return;
        }
        if (entry.Routed && CommandRouter?.Invoke(command) == true) return;
        entry.Action?.Invoke();
    }
}