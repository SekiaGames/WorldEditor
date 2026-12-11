using System.Collections.Generic;

namespace ET.OpenWC3.Game;

public sealed partial class JassGameNatives
{
    War3DialogState DialogState => World?.DialogState;

    List<EntityRef<War3Dialog>> Dialogs => DialogState?.Dialogs;

    Dictionary<int, (int DialogId, int ButtonId)> DialogSelections => DialogState?.Selections;

    int NextDialogId { get => DialogState?.NextDialogId ?? 1; set { if (DialogState is { } state) state.NextDialogId = value; } }

    int NextDialogButtonId { get => DialogState?.NextDialogButtonId ?? 1; set { if (DialogState is { } state) state.NextDialogButtonId = value; } }

    public bool GameEnded => DialogState?.GameEnded ?? false;

    static War3Dialog FindDialog(List<EntityRef<War3Dialog>> dialogs, int id)
    {
        if (dialogs == null) return null;
        foreach (EntityRef<War3Dialog> candidate in dialogs)
            if (candidate.Entity is { } dialog && dialog.Id == id) return dialog;
        return null;
    }

    static War3DialogButton FindDialogButton(War3Dialog dialog, int id)
    {
        foreach (EntityRef<War3DialogButton> candidate in dialog.Buttons)
            if (candidate.Entity is { } button && button.Id == id) return button;
        return null;
    }

    public War3Dialog CreateDialog()
    {
        WorldEntity host = World?.WorldEntityState;
        if (host == null) return null;
        War3Dialog dialog = host.AddChild<War3Dialog>();
        dialog.Id = NextDialogId++;
        Dialogs.Add(dialog);
        return dialog;
    }

    public void DestroyDialog(War3Dialog dialog)
    {
        if (dialog == null) return;
        dialog.Destroyed = true;
        dialog.VisiblePlayers.Clear();
        Dialogs.Remove(dialog);
        dialog.Dispose();
    }

    public void DialogSetMessage(War3Dialog dialog, string message)
    {
        if (dialog != null && !dialog.Destroyed) dialog.Message = ResolveUiText(message);
    }

    public War3DialogButton DialogAddButton(War3Dialog dialog, string text, int hotkey)
    {
        if (dialog == null || dialog.Destroyed) return null;
        War3DialogButton button = dialog.AddChild<War3DialogButton>();
        button.Id = NextDialogButtonId++;
        button.Text = ResolveUiText(text);
        button.Hotkey = hotkey;
        dialog.Buttons.Add(button);
        return button;
    }

    public War3DialogButton DialogAddQuitButton(War3Dialog dialog, bool doScoreScreen, string text, int hotkey)
    {
        War3DialogButton button = DialogAddButton(dialog, text, hotkey);
        if (button == null) return null;
        button.IsQuit = true;
        button.DoScoreScreen = doScoreScreen;
        return button;
    }

    public void DialogClear(War3Dialog dialog)
    {
        if (dialog == null || dialog.Destroyed) return;
        dialog.Message = "";
        foreach (EntityRef<War3DialogButton> candidate in dialog.Buttons)
            candidate.Entity?.Dispose();
        dialog.Buttons.Clear();
    }

    public void DialogDisplay(int playerId, War3Dialog dialog, bool display)
    {
        if (dialog == null || dialog.Destroyed) return;
        if (display) dialog.VisiblePlayers.Add(playerId);
        else dialog.VisiblePlayers.Remove(playerId);
    }

    public bool SelectDialogButton(int playerId, int dialogId, int buttonId)
    {
        War3Dialog dialog = FindDialog(Dialogs, dialogId);
        if (dialog == null || dialog.Destroyed || !dialog.VisiblePlayers.Contains(playerId))
            return false;
        War3DialogButton button = FindDialogButton(dialog, buttonId);
        if (button == null) return false;
        dialog.VisiblePlayers.Remove(playerId);
        DialogSelections[playerId] = (dialogId, buttonId);
        if (button.IsQuit)
        {
            if (DialogState is { } state) state.GameEnded = true;
        }
        return true;
    }

    public bool TryTakeDialogSelection(int playerId, out int dialogId, out int buttonId)
    {
        if (DialogSelections.Remove(playerId, out var selection))
        {
            dialogId = selection.DialogId;
            buttonId = selection.ButtonId;
            return true;
        }
        dialogId = 0;
        buttonId = 0;
        return false;
    }

    public DialogView? GetVisibleDialogView(int playerId)
    {
        if (Dialogs == null) return null;
        War3Dialog dialog = null;
        foreach (EntityRef<War3Dialog> candidate in Dialogs)
            if (candidate.Entity is { Destroyed: false } alive && alive.VisiblePlayers.Contains(playerId))
            {
                dialog = alive;
                break;
            }
        if (dialog == null) return null;
        var buttons = new List<DialogButtonView>(dialog.Buttons.Count);
        foreach (EntityRef<War3DialogButton> candidate in dialog.Buttons)
            if (candidate.Entity is { } button)
                buttons.Add(new DialogButtonView(button.Id, button.Text, button.Hotkey, button.IsQuit));
        return new DialogView(dialog.Id, dialog.Message, buttons);
    }
}
