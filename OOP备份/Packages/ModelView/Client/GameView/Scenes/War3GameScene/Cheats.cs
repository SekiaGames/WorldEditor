using Godot;

namespace ET.WorldEditor.Game;

public sealed partial class War3GameScene
{
    internal void ToggleCheatDialog() => State.Visual.World.Entity.NewHud?.ToggleCheatDialog();

    void ApplyCheat(string action)
    {
        Vector2 center = CheatCenter();
        SendCheat(action, center.X, center.Y);
    }

    Vector2 CheatCenter()
    {
        if (State.Visual.Camera == null) return default;
        return ToMap(State.Visual.Camera.Target);
    }
}
