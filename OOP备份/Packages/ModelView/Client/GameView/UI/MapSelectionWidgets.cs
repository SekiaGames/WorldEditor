using System;
using System.Collections.Generic;
using ET.Fdf;
using JassGameNatives = ET.OpenWC3.Game.JassGameNatives;
using NVector2 = System.Numerics.Vector2;
using NVector4 = System.Numerics.Vector4;

namespace ET.WorldEditor.Game.UI;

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
struct AllianceSlotWidget
{
    public int Index;
    public UiFrame Root;
    public BackdropFrame ColorBackdrop, ColorBorder, GoldBackdrop, LumberBackdrop;
    public StringFrame Name, GoldText, LumberText;
    public CheckBoxFrame Ally, Vision, Units;
    public ButtonFrame GoldHit, LumberHit;
}
sealed class FrameHost : UiContainer
{
    public Action PositionBefore;
    public Action PositionAfter;
    public FrameHost(string name) : base(name) { }
    public override void Position()
    {
        PositionBefore?.Invoke();
        base.Position();
        PositionAfter?.Invoke();
    }
}

sealed class ScrollHotzone : UiFrame, IScrollTarget
    {
        readonly ScrollBarFrame _bar;
        public ScrollHotzone(UiFrame container, string name, ScrollBarFrame bar) : base(name)
        { _bar = bar; container.ScrollTarget = this; container.InsertChild(0, this); }
        bool IScrollTarget.CanScroll => _bar.Max > _bar.Min;
        void IScrollTarget.ScrollBy(float delta) => _bar.Value += delta;
        void IScrollTarget.ClampScroll() { }
    }

    [EnableClass]
struct QuestRow
    {
        public readonly UiFrame Root;
        readonly Func<string, string, string> _strings;
        readonly IUiTextureResolver _textures;
        readonly ITexture _undiscoveredIcon;
        readonly ButtonFrame _button;
        readonly StringFrame _title, _complete;
        readonly BackdropFrame _iconContainer;
        readonly TextureFrame _failed, _completed, _selected;
        JassGameNatives.QuestView _quest;

        public QuestRow(FdfUiFactory fdf, IUiTextureResolver textures, ITexture undiscoveredIcon,
            UiFrame container, string suffix, Action<JassGameNatives.QuestView> select,
            Func<JassGameNatives.QuestView> currentQuest, Func<string, string, string> strings)
        {
            _strings = strings;
            _textures = textures;
            _undiscoveredIcon = undiscoveredIcon;
            _quest = default;
            Root = fdf.Create("QuestListItem", container, suffix)
                ?? throw new InvalidOperationException("QuestListItem template missing");
            UiFrameTextStyle.UseNativeFontHeight(Root);
            MakeVisualsTransparent(Root);
            var clickRegion = new ButtonFrame("QuestRowClickRegion" + suffix);
            Root.InsertChild(0, clickRegion);
            clickRegion.SetAllPoints(Root);
            clickRegion.Clicked += _ => select(currentQuest());
            _button = Root.FindByName<ButtonFrame>("QuestListItemButton" + suffix);
            _title = Root.FindByName<StringFrame>("QuestListItemTitle" + suffix);
            if (_title != null) _title.TruncateWidth = FdfScale.S(.145f);
            _complete = Root.FindByName<StringFrame>("QuestListItemComplete" + suffix);
            _iconContainer = Root.FindByName<BackdropFrame>("QuestListItemIconContainer" + suffix);
            _failed = Root.FindByName<TextureFrame>("QuestListItemFailedHighlight" + suffix);
            _completed = Root.FindByName<TextureFrame>("QuestListItemCompletedHighlight" + suffix);
            _selected = Root.FindByName<TextureFrame>("QuestListItemSelectedHighlight" + suffix);
            if (_button != null) _button.Clicked += _ => select(currentQuest());
        }

        internal JassGameNatives.QuestView BoundQuest => _quest;

        static void MakeVisualsTransparent(UiFrame frame)
        {
            if (frame is not ButtonFrame) frame.MouseTransparent = true;
            foreach (var child in frame.Children) MakeVisualsTransparent(child);
        }

        public void Bind(JassGameNatives.QuestView quest, bool selected)
        {
            _quest = quest;
            if (_title != null)
                _title.Text = quest.Discovered ? UiFrameTextStyle.SingleLine(quest.Title)
                    : _strings("UNDISCOVERED_QUEST", "隐藏任务");
            if (_complete != null)
            {
                _complete.Text = quest.Completed ? _strings("QUESTCOMPLETED", "完成")
                    : quest.Failed ? _strings("QUESTFAILED", "失败了") : "";
                _complete.Visible = quest.Completed || quest.Failed;
            }
            // Native row update gives Completed precedence over Failed for visuals.
            if (_button != null) _button.BackdropState = quest.Completed ? "ControlPushedBackdrop"
                : quest.Failed ? "ControlDisabledPushedBackdrop" : "ControlBackdrop";
            if (_failed != null) _failed.Visible = quest.Failed && !quest.Completed;
            if (_completed != null) _completed.Visible = quest.Completed;
            if (_selected != null) _selected.Visible = selected;
            // Native sets the icon as the container BACKDROP background. Its .005
            // FDF insets and border define the icon rectangle; no guessed .82 scale.
            if (_iconContainer != null)
                _iconContainer.BackgroundTexture = quest.Discovered && !string.IsNullOrWhiteSpace(quest.IconPath)
                    ? _textures.Resolve(quest.IconPath) ?? _undiscoveredIcon
                    : _undiscoveredIcon;
        }

        public void LayoutText()
        {
            if (_title == null || _button == null) return;
            // Native CTextFrame update truncates to the actual button width.
            float offset = FdfScale.S(.002f);
            _title.Width = Math.Max(0, _button.RenderBounds.Width - offset);
            _title.InvalidateLayout();
            _title.Position();
        }
    }

    [EnableClass]
readonly struct ObjectiveRow
    {
        public readonly UiFrame Root;
        public readonly StringFrame Title;
        public ObjectiveRow(FdfUiFactory fdf, UiFrame container, string suffix)
        {
            Root = fdf.Create("QuestItemListItem", container, suffix)
                ?? throw new InvalidOperationException("QuestItemListItem template missing");
            UiFrameTextStyle.UseNativeFontHeight(Root);
            Title = Root.FindByName<StringFrame>("QuestItemListItemTitle" + suffix);
        }
    }
sealed class SolidFill : UiFrame
    {
        readonly NVector4 _color;

        public SolidFill(string name, NVector4 color) : base(name)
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

