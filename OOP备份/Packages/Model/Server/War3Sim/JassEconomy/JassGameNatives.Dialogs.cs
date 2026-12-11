using System.Collections.Generic;

namespace ET.OpenWC3.Game;


public sealed partial class JassGameNatives
{
    public sealed record DialogRef
    {
        public int Id;
        public string Message = "";
        public readonly List<DialogButtonRef> Buttons = new();
        public readonly HashSet<int> VisiblePlayers = new();
        public bool Destroyed;
    }

    public sealed record DialogButtonRef
    {
        public int Id;
        public int Hotkey;
        public string Text = "";
        public bool IsQuit;
        public bool DoScoreScreen;
        public DialogRef Dialog;
    }

    readonly List<DialogRef> _dialogs = new();
    readonly Dictionary<int, (int DialogId, int ButtonId)> _dialogSelections = new();
    int _nextDialogId = 1;
    int _nextDialogButtonId = 1;
    bool _gameEnded;
    public bool GameEnded => _gameEnded;

    public DialogRef CreateDialog()
    {
        var dialog = new DialogRef { Id = _nextDialogId++ };
        _dialogs.Add(dialog);
        return dialog;
    }

    public void DestroyDialog(DialogRef dialog)
    {
        if (dialog == null) return;
        dialog.Destroyed = true;
        dialog.VisiblePlayers.Clear();
        _dialogs.Remove(dialog);
    }

    public void DialogSetMessage(DialogRef dialog, string message)
    {
        if (dialog != null && !dialog.Destroyed) dialog.Message = ResolveUiText(message);
    }

    public DialogButtonRef DialogAddButton(DialogRef dialog, string text, int hotkey)
    {
        if (dialog == null || dialog.Destroyed) return null;
        var button = new DialogButtonRef
        {
            Id = _nextDialogButtonId++,
            Text = ResolveUiText(text),
            Hotkey = hotkey,
            Dialog = dialog,
        };
        dialog.Buttons.Add(button);
        return button;
    }

    public DialogButtonRef DialogAddQuitButton(DialogRef dialog, bool doScoreScreen, string text, int hotkey)
    {
        DialogButtonRef button = DialogAddButton(dialog, text, hotkey);
        if (button == null) return null;
        button.IsQuit = true;
        button.DoScoreScreen = doScoreScreen;
        return button;
    }

    public void DialogClear(DialogRef dialog)
    {
        if (dialog == null || dialog.Destroyed) return;
        dialog.Message = "";
        dialog.Buttons.Clear();
    }

    public void DialogDisplay(int playerId, DialogRef dialog, bool display)
    {
        if (dialog == null || dialog.Destroyed) return;
        if (display) dialog.VisiblePlayers.Add(playerId);
        else dialog.VisiblePlayers.Remove(playerId);
    }

    public bool SelectDialogButton(int playerId, int dialogId, int buttonId)
    {
        DialogRef dialog = _dialogs.Find(candidate => candidate.Id == dialogId);
        if (dialog == null || dialog.Destroyed || !dialog.VisiblePlayers.Contains(playerId))
            return false;
        DialogButtonRef button = dialog.Buttons.Find(candidate => candidate.Id == buttonId);
        if (button == null) return false;
        dialog.VisiblePlayers.Remove(playerId);
        _dialogSelections[playerId] = (dialogId, buttonId);
        if (button.IsQuit) _gameEnded = true;
        return true;
    }

    public bool TryTakeDialogSelection(int playerId, out int dialogId, out int buttonId)
    {
        if (_dialogSelections.Remove(playerId, out var selection))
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
        DialogRef dialog = _dialogs.Find(candidate => !candidate.Destroyed
            && candidate.VisiblePlayers.Contains(playerId));
        if (dialog == null) return null;
        var buttons = new List<DialogButtonView>(dialog.Buttons.Count);
        foreach (DialogButtonRef button in dialog.Buttons)
            buttons.Add(new DialogButtonView(button.Id, button.Text, button.Hotkey, button.IsQuit));
        return new DialogView(dialog.Id, dialog.Message, buttons);
    }

}
