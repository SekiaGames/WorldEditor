using ET.Fdf;
using NVector2 = System.Numerics.Vector2;
using NVector4 = System.Numerics.Vector4;

namespace ET.WorldEditor.Game.UI;

[EnableClass]
sealed class SolidFrame : UiFrame
{
    readonly NVector4 _color;

    public SolidFrame(string name, NVector4 color) : base(name)
    {
        _color = color;
        MouseTransparent = true;
    }

    public override void Render(IUiRenderDevice device)
    {
        if (!Visible) return;
        device.DrawTexturedQuad(RenderBounds, device.WhiteTexture, _color);
        base.Render(device);
    }
}

[EnableClass]
sealed class ListViewport : UiFrame
{
    public ListViewport(string name) : base(name) => MouseTransparent = true;

    public override void Render(IUiRenderDevice device)
    {
        if (!Visible) return;
        device.PushScissor(RenderBounds);
        base.Render(device);
        device.PopScissor();
    }

    public override UiFrame HitTest(NVector2 point) =>
        RenderBounds.Contains(point.X, point.Y) ? base.HitTest(point) : null;
}

[EnableClass]
sealed class MapRowButton : ButtonFrame
{
    public readonly string MapPath;
    public bool Selected;

    public MapRowButton(string name, string mapPath) : base(name) => MapPath = mapPath;

    public override void Render(IUiRenderDevice device)
    {
        if (!Visible) return;
        NVector4 color = Selected ? new(.27f, .20f, .07f, .96f)
            : IsHovered ? new(.16f, .18f, .18f, .92f)
            : new(.07f, .09f, .10f, .76f);
        device.DrawTexturedQuad(RenderBounds, device.WhiteTexture, color);
        base.Render(device);
    }
}

[EnableClass]
sealed class AllianceSlotWidget
{
    public int Index;
    public UiFrame Root;
    public BackdropFrame ColorBackdrop, ColorBorder, GoldBackdrop, LumberBackdrop;
    public StringFrame Name, GoldText, LumberText;
    public CheckBoxFrame Ally, Vision, Units;
    public ButtonFrame GoldHit, LumberHit;
}
