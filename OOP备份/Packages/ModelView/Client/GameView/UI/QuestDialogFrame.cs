using System;
using System.Collections.Generic;
using System.Linq;
using ET.Fdf;
using JassGameNatives = ET.OpenWC3.Game.JassGameNatives;
using NVector2 = System.Numerics.Vector2;

namespace ET.WorldEditor.Game.UI;

/// <summary>
/// 左上角“任务”按钮打开的任务日志。帧树来自 1.27 QuestDialog.fdf，
/// 列表行高、状态及隐藏任务规则来自 CQuestDialog / CQuestListBoxItem。
/// </summary>
public sealed class QuestDialogFrame : UiContainer
{
    // CQuestDialog::Init overrides the template heights through CListBox setters.
    const float QuestHeight = .035f, ObjectiveHeight = .013f, ListInset = .001f;
    readonly FdfUiFactory _fdf;
    readonly IUiTextureResolver _textures;
    readonly UiFrame _dialog, _mainContainer, _optionalContainer, _itemListContainer;
    readonly StringFrame _detailsTitle;
    readonly TextAreaFrame _display;
    readonly ScrollBarFrame _mainScroll, _optionalScroll, _itemScroll, _displayScroll;
    readonly ITexture _undiscoveredIcon;
    readonly List<QuestRow> _mainRows = new(), _optionalRows = new();
    readonly List<ObjectiveRow> _itemRows = new();
    readonly List<JassGameNatives.QuestView> _main = new(), _optional = new();
    readonly List<JassGameNatives.QuestItemView> _objectives = new();
    IReadOnlyList<JassGameNatives.DefeatConditionView> _defeats =
        Array.Empty<JassGameNatives.DefeatConditionView>();
    JassGameNatives.QuestView? _selected;
    bool _open;
    // 行高/原生字高都随「UI字体大小」变; 记住已应用的倍率, 变化时重算文字帧高度。
    float _fontScale = UiFontScale.Factor;

    public QuestDialogFrame(IUiTextureResolver textures, War3UiSkin? skin, FdfUiFactory fdf)
        : base("QuestDialogHost")
    {
        _textures = textures;
        _fdf = fdf;
        _fdf?.LoadStrings(@"UI\FrameDef\GlobalStrings.fdf");
        if (_fdf == null || !_fdf.LoadTemplate(@"UI\FrameDef\UI\QuestDialog.fdf")
            || _fdf.Create("QuestDialog", this) is not { } root)
        {
            ET.Log.Info("[quest] 原版 QuestDialog.fdf 缺失，任务日志无法装配");
            Visible = false;
            return;
        }
        _dialog = root;
        UiFrameTextStyle.UseNativeFontHeight(root);
        _mainContainer = root.FindByName("QuestMainContainer");
        _optionalContainer = root.FindByName("QuestOptionalContainer");
        _itemListContainer = root.FindByName("QuestItemListContainer");
        _detailsTitle = root.FindByName<StringFrame>("QuestDetailsTitle");
        if (_detailsTitle != null) _detailsTitle.TruncateWidth = FdfScale.S(.25f);
        _display = root.FindByName<TextAreaFrame>("QuestDisplay");
        if (_display != null) _display.MaxLines = 0; // Native Init resets +0x21c after inflating the FDF.
        // These are independent FDF templates, explicitly instantiated by native Init.
        _mainScroll = CreateListScroll("QuestMainListScrollBar", _mainContainer);
        _optionalScroll = CreateListScroll("QuestOptionalListScrollBar", _optionalContainer);
        _itemScroll = CreateListScroll("QuestItemListScrollBar", _itemListContainer);
        _displayScroll = root.FindByName<ScrollBarFrame>("QuestDisplayScrollBar");
        if (_displayScroll != null && _display != null)
        {
            _displayScroll.Height = _display.Height;
            _displayScroll.SetPoint(FramePoint.BottomRight, _display, FramePoint.BottomRight,
                new NVector2(FdfScale.S(.015f), 0));
            _display.AttachScrollBar(_displayScroll);
            new ScrollHotzone(_display, "QuestDisplayScrollHotzone", _displayScroll);
        }
        root.SetText("QuestTitleValue", Strings("QUESTS", "任务"));
        root.SetText("QuestSubtitleValue", "");
        root.SetText("QuestMainTitle", Strings("QUESTSMAIN", "主要任务"));
        root.SetText("QuestOptionalTitle", Strings("QUESTSOPTIONAL", "可选任务"));
        if (root.FindByName<ButtonFrame>("QuestAcceptButton") is { } accept)
            accept.Clicked += _ => Hide();
        _undiscoveredIcon = _textures.Resolve(skin.Get("UndiscoveredQuestIcon",
            @"UI\Widgets\EscMenu\Human\quest-unknown.blp"));
        Visible = false;
    }

    ScrollBarFrame CreateListScroll(string template, UiFrame container)
    {
        if (container == null) return null;
        container.ClipChildren = true;
        var bar = _fdf.Create(template, _dialog) as ScrollBarFrame;
        if (bar == null) return null;
        // CListBox layout (6f28df10) overrides the FDF anchor. Setter arguments
        // map to top, left, bottom, scrollbar-right; rows use twice the left inset.
        float inset = FdfScale.S(ListInset);
        bar.Height = Math.Max(0, (container.Height ?? 0) - 2 * inset);
        bar.SetPoints.Clear();
        bar.SetPoint(FramePoint.TopRight, container, FramePoint.TopRight,
            new NVector2(-FdfScale.S(template == "QuestItemListScrollBar" ? .003f : ListInset), inset));
        bar.ValueChanged += _ => InvalidateLayout();
        new ScrollHotzone(container, template + "Hotzone", bar);
        return bar;
    }

    string Strings(string key, string fallback) => _fdf?.Localized(key, fallback) ?? fallback;
    public void Show() { _open = true; Visible = _dialog != null; InvalidateLayout(); }
    public void Hide() { _open = false; Visible = false; }
    public void Update(IReadOnlyList<JassGameNatives.QuestView> quests,
        IReadOnlyList<JassGameNatives.DefeatConditionView> defeatConditions,
        float viewportWidth, float viewportHeight)
    {
        Visible = _open && _dialog != null;
        if (!Visible) return;
        RenderBounds = new UiRect(0, 0, viewportWidth, viewportHeight);
        _defeats = defeatConditions ?? Array.Empty<JassGameNatives.DefeatConditionView>();
        _main.Clear();
        _optional.Clear();
        // Native CQuestList::Refresh (6f3ba240): active, failed, then completed.
        // Undiscovered quests remain in the list; only disabled quests are excluded.
        for (int phase = 0; phase < 3; phase++)
            foreach (var q in quests ?? Array.Empty<JassGameNatives.QuestView>())
                if (q.Enabled && (q.Failed ? 1 : q.Completed ? 2 : 0) == phase)
                    (q.Required ? _main : _optional).Add(q);
        bool kept = false;
        foreach (JassGameNatives.QuestView quest in _main.Concat(_optional))
            if (SameQuest(quest, _selected)) { _selected = quest; kept = true; break; }
        if (!kept)
        {
            if (_main.Count > 0) Select(_main[0]);
            else if (_optional.Count > 0) Select(_optional[0]);
            else _selected = null;
        }
        _dialog.SetPoints.Clear();
        _dialog.RenderBounds = new UiRect(
            (viewportWidth - FdfScale.S(.48f)) * .5f,
            (viewportHeight - FdfScale.S(.41875f)) * .5f,
            FdfScale.S(.48f), FdfScale.S(.41875f));
        InvalidateLayout();
        SyncDetails();
    }

    static bool SameQuest(JassGameNatives.QuestView? a, JassGameNatives.QuestView? b) =>
        a is { } left && b is { } right && (left.Identity != null && right.Identity != null
            ? ReferenceEquals(left.Identity, right.Identity) : left.Equals(right));

    void SyncDetails()
    {
        if (_selected is not { } selected)
        {
            // Native null-selection branch clears QuestDisplay (6f3a8215).
            _display?.SetText("");
            return;
        }
        bool discovered = selected.Discovered;
        if (_detailsTitle != null)
            _detailsTitle.Text = discovered ? UiFrameTextStyle.SingleLine(selected.Title)
                : Strings("UNDISCOVERED_QUEST", "隐藏任务");
        _objectives.Clear();
        if (discovered)
        {
            _objectives.AddRange(selected.Items);
            // CQuestItemList::Refresh (6f3b9e00) appends global defeat conditions
            // to the selected quest's objectives, without a synthetic extra panel.
            foreach (var condition in _defeats)
                _objectives.Add(new(condition.Description, false));
        }
        _display?.SetText(discovered ? selected.Description
            : Strings("QUESTNOTDISCOVERED", "还没发现的任务"));
    }

    public override void Position()
    {
        if (Visible && _dialog != null && _fontScale != UiFontScale.Factor)
        {
            _fontScale = UiFontScale.Factor;
            UiFrameTextStyle.UseNativeFontHeight(_dialog);
        }
        base.Position();
        if (!Visible || _dialog == null) return;
        SyncList(_mainContainer, _mainScroll, _mainRows, _main, "Main");
        SyncList(_optionalContainer, _optionalScroll, _optionalRows, _optional, "Optional");
        SyncObjectives();
        foreach (var container in new[] { _mainContainer, _optionalContainer, _itemListContainer, _display })
            if (container != null)
                foreach (var child in container.Children)
                    if (child is ScrollHotzone) child.RenderBounds = container.RenderBounds;
        _mainScroll?.Position();
        _optionalScroll?.Position();
        _itemScroll?.Position();
        _display?.Position();
    }

    static float ConfigureScroll(ScrollBarFrame bar, float view, float total)
    {
        if (bar == null) return 0;
        bar.Min = 0;
        bar.Max = Math.Max(0, total - view);
        bar.SetPage(view, total);
        bar.Visible = bar.Max > 0;
        return bar.Value; // Max may clamp the value when rows are removed.
    }

    void SyncList(UiFrame container, ScrollBarFrame bar, List<QuestRow> pool,
        List<JassGameNatives.QuestView> quests, string column)
    {
        if (container == null) return;
        // 行距按字号倍率放大, 列表容量/滚动量随之重算, 否则放大的字会互相叠住。
        float height = UiFontScale.Apply(FdfScale.S(QuestHeight)), inset = FdfScale.S(ListInset);
        var b = container.RenderBounds;
        int capacity = Math.Max(1, (int)MathF.Floor((b.Height - 2 * inset) / height));
        float scroll = ConfigureScroll(bar, capacity * height, quests.Count * height);
        int first = Math.Min(Math.Max(0, quests.Count - capacity), (int)MathF.Round(scroll / height));
        int needed = Math.Min(quests.Count - first, capacity);
        while (pool.Count < needed) pool.Add(new QuestRow(_fdf, _textures, _undiscoveredIcon, container, $"#{column}#{pool.Count}", Select, Strings));
        for (int i = 0; i < pool.Count; i++)
        {
            var row = pool[i];
            row.Root.Visible = i < needed;
            if (i >= needed) continue;
            var q = quests[first + i];
            row.Bind(q, SameQuest(q, _selected));
            Place(row.Root, new UiRect(b.X + inset,
                b.Y + inset + i * height, b.Width - 2 * inset, height));
            row.LayoutText();
        }
    }

    void SyncObjectives()
    {
        if (_itemListContainer == null) return;
        float height = UiFontScale.Apply(FdfScale.S(ObjectiveHeight)), inset = FdfScale.S(ListInset);
        var b = _itemListContainer.RenderBounds;
        int capacity = Math.Max(1, (int)MathF.Floor((b.Height - 2 * inset) / height));
        float scroll = ConfigureScroll(_itemScroll, capacity * height, _objectives.Count * height);
        int first = Math.Min(Math.Max(0, _objectives.Count - capacity), (int)MathF.Round(scroll / height));
        int needed = Math.Min(_objectives.Count - first, capacity);
        while (_itemRows.Count < needed)
            _itemRows.Add(new ObjectiveRow(_fdf, _itemListContainer, $"#Objective#{_itemRows.Count}"));
        for (int i = 0; i < _itemRows.Count; i++)
        {
            var row = _itemRows[i];
            row.Root.Visible = i < needed;
            if (i >= needed) continue;
            var item = _objectives[first + i];
            row.Title.Text = " - " + UiFrameTextStyle.SingleLine(item.Description)
                + (item.Completed ? " ( " + Strings("QUESTCOMPLETED", "完成") + " )" : "");
            row.Title.Disabled = item.Completed;
            Place(row.Root, new UiRect(b.X + inset,
                b.Y + inset + i * height, b.Width - 2 * inset, height));
        }
    }

    static void Place(UiFrame frame, UiRect bounds)
    {
        frame.Width = bounds.Width;
        frame.Height = bounds.Height;
        frame.SetPoints.Clear();
        frame.RenderBounds = bounds;
        frame.InvalidateLayout();
        frame.Position();
    }


    public void Select(JassGameNatives.QuestView quest)
    {
        if (SameQuest(quest, _selected)) { _selected = quest; return; }
        _selected = quest;
        if (_itemScroll != null) _itemScroll.Value = 0;
        if (_displayScroll != null) _displayScroll.Value = 0;
        SyncDetails();
        InvalidateLayout();
    }

    public void ScrollMain(float delta) { if (_mainScroll != null) _mainScroll.Value += delta; }
    public void ScrollOptional(float delta) { if (_optionalScroll != null) _optionalScroll.Value += delta; }
    public void ScrollItems(float delta) { if (_itemScroll != null) _itemScroll.Value += delta; }
    public bool ScrollAt(NVector2 pos, float delta)
    {
        if (_mainContainer?.RenderBounds.Contains(pos.X, pos.Y) == true) { ScrollMain(delta); return true; }
        if (_optionalContainer?.RenderBounds.Contains(pos.X, pos.Y) == true) { ScrollOptional(delta); return true; }
        if (_itemListContainer?.RenderBounds.Contains(pos.X, pos.Y) == true) { ScrollItems(delta); return true; }
        if (_display?.RenderBounds.Contains(pos.X, pos.Y) == true && _displayScroll != null)
        { _displayScroll.Value += delta; return true; }
        return false;
    }

    [EnableClass]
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
sealed class QuestRow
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
            Func<string, string, string> strings)
        {
            _strings = strings;
            _textures = textures;
            _undiscoveredIcon = undiscoveredIcon;
            Root = fdf.Create("QuestListItem", container, suffix)
                ?? throw new InvalidOperationException("QuestListItem template missing");
            UiFrameTextStyle.UseNativeFontHeight(Root);
            MakeVisualsTransparent(Root);
            var clickRegion = new ButtonFrame("QuestRowClickRegion" + suffix);
            Root.InsertChild(0, clickRegion);
            clickRegion.SetAllPoints(Root);
            clickRegion.Clicked += _ => select(_quest);
            _button = Root.FindByName<ButtonFrame>("QuestListItemButton" + suffix);
            _title = Root.FindByName<StringFrame>("QuestListItemTitle" + suffix);
            if (_title != null) _title.TruncateWidth = FdfScale.S(.145f);
            _complete = Root.FindByName<StringFrame>("QuestListItemComplete" + suffix);
            _iconContainer = Root.FindByName<BackdropFrame>("QuestListItemIconContainer" + suffix);
            _failed = Root.FindByName<TextureFrame>("QuestListItemFailedHighlight" + suffix);
            _completed = Root.FindByName<TextureFrame>("QuestListItemCompletedHighlight" + suffix);
            _selected = Root.FindByName<TextureFrame>("QuestListItemSelectedHighlight" + suffix);
            if (_button != null) _button.Clicked += _ => select(_quest);
        }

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
sealed class ObjectiveRow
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
}