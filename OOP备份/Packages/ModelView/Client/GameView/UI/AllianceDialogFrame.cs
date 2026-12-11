using System;
using System.Collections.Generic;
using UiCommand = ET.Fdf.UiCommand;
using UiCommandKind = ET.Fdf.UiCommandKind;
using System.Numerics;
using ET.Fdf;

namespace ET.WorldEditor.Game.UI;

/// <summary>
/// 盟友对话框（原版 <c>CAllianceDialog</c> / <c>CAllianceSlot</c>）。
///
/// 证据（Game.dll 1.27，SHA-256 e04d1716…）：
///  - 构造/字段：<c>0x6f37e710</c>；<c>0x6f37e82e/0x6f37e83e</c> 从 Misc 读
///    <c>TradingIncSmall</c> / <c>TradingIncLarge</c>；
///  - 刷新：<c>0x6f3a8fc0</c> 遍历 0..11，跳过空槽/观察者，逐槽调用 <c>0x6f3b2950</c>；
///  - 槽位绑定：<c>0x6f3b2950</c> 读目标玩家 <c>+0x38</c>（结盟）、<c>+0x88</c>（共享视野）、
///    <c>+0x98</c>（共享单位）中 <c>1&lt;&lt;localPlayer</c> 位；Playing 槽名字金色，其余灰色；
///  - 资源交易：<c>0x6f3a5820</c> 左键赠送、右键请求，Shift 用 Large 增量，
///    写入槽位 <c>+0x17c/+0x180</c> 并更新 <c>GoldText/LumberText</c>；
///  - 布局：<c>0x6f3b58xx</c> 克隆 <c>AllianceSlot</c>，资源图标为
///    <c>AllianceGold/AllianceLumber</c>，不可用时换 <c>…Disabled</c> 贴图。
/// </summary>
[EnableClass]
public sealed class AllianceDialogFrame : UiContainer
{
    const int SlotCount = 12;
    // AllianceDialog.fdf: 0.576 x 0.48；AllianceSlot.fdf: 0.528 x 0.024。
    const float DialogWidth = .576f, DialogHeight = .48f;
    const float SlotWidth = .528f, SlotHeight = .024f;
    // PlayersHeader 在对话框顶部 0.060875；槽位从标题行下方开始（原版 CAllianceDialog::InitSlots）。
    const float SlotsTop = .084f, SlotsLeft = .024f;

    /// <summary>一行的原始状态。勾选关系方向 = 该行玩家 → 本地玩家（原版读取的是目标玩家掩码）。</summary>
    public readonly struct SlotView
    {
        public readonly int PlayerId;
        public readonly string Name;
        public readonly int Color;
        public readonly bool Playing;
        public readonly bool Ally;
        public readonly bool Vision;
        public readonly bool Units;
        public readonly int Gold;
        public readonly int Lumber;

        public SlotView(int PlayerId, string Name, int Color, bool Playing,
            bool Ally, bool Vision, bool Units, int Gold, int Lumber)
        {
            this.PlayerId = PlayerId;
            this.Name = Name;
            this.Color = Color;
            this.Playing = Playing;
            this.Ally = Ally;
            this.Vision = Vision;
            this.Units = Units;
            this.Gold = Gold;
            this.Lumber = Lumber;
        }
    }

    /// <summary>打开时的整面板快照。</summary>
    public readonly struct Snapshot
    {
        public readonly int LocalPlayerId;
        public readonly IReadOnlyList<SlotView> Slots;
        public readonly bool AlliedVictory;
        public readonly int Gold;
        public readonly int Lumber;
        public readonly int TradingIncSmall;
        public readonly int TradingIncLarge;

        public Snapshot(int LocalPlayerId, IReadOnlyList<SlotView> Slots,
            bool AlliedVictory, int Gold, int Lumber, int TradingIncSmall, int TradingIncLarge)
        {
            this.LocalPlayerId = LocalPlayerId;
            this.Slots = Slots;
            this.AlliedVictory = AlliedVictory;
            this.Gold = Gold;
            this.Lumber = Lumber;
            this.TradingIncSmall = TradingIncSmall;
            this.TradingIncLarge = TradingIncLarge;
        }
    }

    [EnableClass]
sealed class Slot
    {
        public UiFrame Root;
        public BackdropFrame ColorBackdrop, ColorBorder, GoldBackdrop, LumberBackdrop;
        public StringFrame Name, GoldText, LumberText;
        public CheckBoxFrame Ally, Vision, Units;
        public ButtonFrame GoldHit, LumberHit;
        public SlotView? Original;
        public bool AllyState, VisionState, UnitsState;
        public int GoldPending, LumberPending;   // 待交易量（实际资源单位；默认 100/200）
        public bool Enabled;
    }

    readonly FdfUiFactory _fdf;
    readonly IUiTextureResolver _textures;
    readonly ITexture _goldIcon, _goldDisabled, _lumberIcon, _lumberDisabled;
    readonly UiFrame _dialog;
    readonly ButtonFrame _accept, _cancel;
    readonly CheckBoxFrame _alliedVictory;
    readonly StringFrame _title, _resourceTitle, _playersHeader;
    readonly StringFrame _allyHeader, _visionHeader, _unitsHeader, _goldHeader, _lumberHeader;
    readonly StringFrame _alliedVictoryLabel;
    readonly List<Slot> _slots = new(12);
    bool _ready, _open, _victoryState;
    Snapshot? _snapshot;
    float _fontScale = UiFontScale.Factor;

    /// <summary>读取当前玩家/资源状态。</summary>
    public Func<Snapshot?> Read { get; set; }
    /// <summary>写有向联盟：sourceId → targetId, alliancetype。</summary>
    public Action<int, int, int, bool> SetAlliance { get; set; }
    /// <summary>写本地玩家的 PLAYER_STATE_ALLIED_VICTORY(8)。</summary>
    public Action<bool> SetAlliedVictory { get; set; }
    /// <summary>转移资源：targetId, stateId(1 金/2 木), 带符号的实际资源量。</summary>
    public Action<int, int, int> TransferResource { get; set; }
    /// <summary>Shift 增量选择（原版 0x6f0576f0）。</summary>
    public Func<bool> ShiftHeld { get; set; }

    public AllianceDialogFrame(IUiTextureResolver textures, War3UiSkin? skin, FdfUiFactory fdf)
        : base("AllianceDialogHost")
    {
        _textures = textures;
        _fdf = fdf;
        // FDF 缺失时构造函数提前返回；readonly 字段需要在所有路径上有值。
        _dialog = null;
        _accept = _cancel = null;
        _alliedVictory = null;
        _title = _resourceTitle = _playersHeader = null;
        _allyHeader = _visionHeader = _unitsHeader = _goldHeader = _lumberHeader = null;
        _alliedVictoryLabel = null;
        _goldIcon = textures.Resolve(skin.Get("AllianceGold",
            @"UI\Widgets\EscMenu\Human\alliance-gold.blp"));
        _goldDisabled = textures.Resolve(skin.Get("AllianceGoldDisabled",
            @"UI\Widgets\EscMenu\Human\alliance-gold-disabled.blp"));
        _lumberIcon = textures.Resolve(skin.Get("AllianceLumber",
            @"UI\Widgets\EscMenu\Human\alliance-lumber.blp"));
        _lumberDisabled = textures.Resolve(skin.Get("AllianceLumberDisabled",
            @"UI\Widgets\EscMenu\Human\alliance-lumber-disabled.blp"));
        if (fdf == null || !fdf.LoadTemplate(@"UI\FrameDef\UI\AllianceDialog.fdf")
            || !fdf.LoadTemplate(@"UI\FrameDef\UI\AllianceSlot.fdf")
            || fdf.Create("AllianceDialog", this) is not { } root)
        {
            ET.Log.Info("[alliance] 原版 AllianceDialog.fdf 缺失，盟友面板无法装配");
            Visible = false;
            return;
        }
        _dialog = root;
        UseNativeFontHeight(root);
        root.SetText("AllianceTitle", Strings("ALLIANCES", "盟友"));
        root.SetText("ResourceTradingTitle", Strings("RESOURCE_TRADING", "资源交易"));
        root.SetText("PlayersHeader", Strings("PLAYERS", "玩家"));
        root.SetText("AllyHeader", Strings("ALLY", "盟友"));
        root.SetText("VisionHeader", Strings("SHARE_VISION", "共享视野"));
        root.SetText("UnitsHeader", Strings("SHARE_UNITS", "共享单位"));
        root.SetText("GoldHeader", Strings("GOLD", "金币"));
        root.SetText("LumberHeader", Strings("LUMBER", "木材"));
        root.SetText("AlliedVictoryLabel", Strings("ALLIED_VICTORY", "联盟胜利"));
        root.SetText("AllianceAcceptButtonText", Strings("ACCEPT", "接受"));
        root.SetText("AllianceCancelButtonText", Strings("CANCEL", "取消"));
        _title = root.FindByName<StringFrame>("AllianceTitle");
        _resourceTitle = root.FindByName<StringFrame>("ResourceTradingTitle");
        _playersHeader = root.FindByName<StringFrame>("PlayersHeader");
        _allyHeader = root.FindByName<StringFrame>("AllyHeader");
        _visionHeader = root.FindByName<StringFrame>("VisionHeader");
        _unitsHeader = root.FindByName<StringFrame>("UnitsHeader");
        _goldHeader = root.FindByName<StringFrame>("GoldHeader");
        _lumberHeader = root.FindByName<StringFrame>("LumberHeader");
        _alliedVictoryLabel = root.FindByName<StringFrame>("AlliedVictoryLabel");
        _accept = root.FindByName<ButtonFrame>("AllianceAcceptButton");
        _cancel = root.FindByName<ButtonFrame>("AllianceCancelButton");
        _alliedVictory = root.FindByName<CheckBoxFrame>("AlliedVictoryCheckBox");
        if (_accept != null) _accept.Clicked += _ => Accept();
        if (_cancel != null) _cancel.Clicked += _ => Hide();
        if (_alliedVictory != null)
        {
            _alliedVictory.Clicked += _ =>
            {
                _victoryState = !_victoryState;
                _alliedVictory.Checked = _victoryState;
            };
        }
        BuildSlots();
        _ready = _dialog != null;
        Visible = false;
    }

    public bool IsOpen => _open;

    public void Show()
    {
        if (!_ready) return;
        _snapshot = Read?.Invoke();
        // 原版打开时刷新所有槽位（CAllianceDialog::Update 0x6f3a8fc0）。
        for (int i = 0; i < _slots.Count; i++)
        {
            Slot slot = _slots[i];
            SlotView? view = _snapshot is { } currentSnapshot && i < currentSnapshot.Slots.Count
                ? currentSnapshot.Slots[i] : null;
            BindSlot(slot, view);
        }
        _victoryState = _snapshot?.AlliedVictory ?? false;
        if (_alliedVictory != null) _alliedVictory.Checked = _victoryState;
        _open = true;
        Visible = true;
    }


    public void Hide()
    {
        if (!_open) return;
        // Cancel 语义：只丢弃本面板的待交易值，不改动已提交状态。
        foreach (Slot slot in _slots) slot.GoldPending = slot.LumberPending = 0;
        _open = false;
        Visible = false;
    }

    public void Update(float viewportWidth, float viewportHeight)
    {
        Visible = _open;
        if (!_open || !_ready) return;
        RenderBounds = new UiRect(0, 0, viewportWidth, viewportHeight);
        float width = FdfScale.S(DialogWidth), height = FdfScale.S(DialogHeight);
        _dialog.SetPoints.Clear();
        _dialog.RenderBounds = new UiRect((viewportWidth - width) * .5f,
            (viewportHeight - height) * .5f, width, height);
        _dialog.InvalidateLayout();
        _dialog.Position();
        LayoutSlots();
        if (_fontScale != UiFontScale.Factor)
        {
            _fontScale = UiFontScale.Factor;
            InvalidateLayout();
        }
    }

    void BuildSlots()
    {
        for (int i = 0; i < SlotCount; i++)
        {
            string suffix = "_" + i;
            if (_fdf.Create("AllianceSlot", _dialog, suffix) is not { } root) continue;
            var slot = new Slot
            {
                Root = root,
                ColorBackdrop = root.FindByName<BackdropFrame>("ColorBackdrop" + suffix),
                // 颜色块的真实贴图在 ColorBorder 上（ColorBackdrop 只是父级空帧）。
                ColorBorder = root.FindByName<BackdropFrame>("ColorBorder" + suffix),
                Name = root.FindByName<StringFrame>("PlayerNameLabel" + suffix),
                Ally = root.FindByName<CheckBoxFrame>("AllyCheckBox" + suffix),
                Vision = root.FindByName<CheckBoxFrame>("VisionCheckBox" + suffix),
                Units = root.FindByName<CheckBoxFrame>("UnitsCheckBox" + suffix),
                GoldBackdrop = root.FindByName<BackdropFrame>("GoldBackdrop" + suffix),
                LumberBackdrop = root.FindByName<BackdropFrame>("LumberBackdrop" + suffix),
                GoldText = root.FindByName<StringFrame>("GoldText" + suffix),
                LumberText = root.FindByName<StringFrame>("LumberText" + suffix),
            };
            if (slot.GoldBackdrop != null)
            {
                slot.GoldHit = new ButtonFrame("AllianceGoldHit" + suffix)
                {
                    Command = new UiCommand(UiCommandKind.AllianceResource,
                        i.ToString() + ":1"),
                    TooltipTitle = Strings("GOLD", "金币"),
                    TooltipBody = "左键赠送，右键请求；按住 Shift 使用大额增量。",
                };
                root.AddChild(slot.GoldHit);
            }
            if (slot.LumberBackdrop != null)
            {
                slot.LumberHit = new ButtonFrame("AllianceLumberHit" + suffix)
                {
                    Command = new UiCommand(UiCommandKind.AllianceResource,
                        i.ToString() + ":2"),
                    TooltipTitle = Strings("LUMBER", "木材"),
                    TooltipBody = "左键赠送，右键请求；按住 Shift 使用大额增量。",
                };
                root.AddChild(slot.LumberHit);
            }
            if (slot.Ally != null)
                slot.Ally.Clicked += _ => ToggleCheck(slot, 0);
            if (slot.Vision != null)
                slot.Vision.Clicked += _ => ToggleCheck(slot, 1);
            if (slot.Units != null)
                slot.Units.Clicked += _ => ToggleCheck(slot, 2);
            _slots.Add(slot);
        }
    }

    void BindSlot(Slot slot, SlotView? view)
    {
        slot.Original = view;
        slot.Enabled = view is { } current && _snapshot is { } currentHead
            && current.PlayerId != currentHead.LocalPlayerId;
        slot.GoldPending = slot.LumberPending = 0;
        slot.AllyState = view?.Ally ?? false;
        slot.VisionState = view?.Vision ?? false;
        slot.UnitsState = view?.Units ?? false;
        slot.Root.Visible = view != null;
        if (view is not { } visible) return;
        if (slot.Name != null)
        {
            slot.Name.Text = visible.Name;
            slot.Name.Color = visible.Playing
                ? new Vector4(252f / 255f, 210f / 255f, 17f / 255f, 1f)
                : new Vector4(0x88 / 255f, 0x88 / 255f, 0x88 / 255f, 1f);
        }
        Vector4 playerColor = PlayerColor(visible.Color);
        if (slot.ColorBorder != null) slot.ColorBorder.Color = playerColor;
        else if (slot.ColorBackdrop != null) slot.ColorBackdrop.Color = playerColor;
        foreach (CheckBoxFrame box in new[] { slot.Ally, slot.Vision, slot.Units })
            if (box != null) box.Disabled = !slot.Enabled;
        if (slot.Ally != null) slot.Ally.Checked = slot.AllyState;
        if (slot.Vision != null) slot.Vision.Checked = slot.VisionState;
        if (slot.Units != null) slot.Units.Checked = slot.UnitsState;
        // 原版 0x6f39ed80：未结盟或未共享视野时共享单位不可用。
        if (slot.Units != null) slot.Units.Disabled = !slot.Enabled
            || !slot.AllyState || !slot.VisionState;
        if (slot.GoldHit != null)
            slot.GoldHit.Command = new UiCommand(UiCommandKind.AllianceResource,
                _slots.IndexOf(slot).ToString() + ":1");
        if (slot.LumberHit != null)
            slot.LumberHit.Command = new UiCommand(UiCommandKind.AllianceResource,
                _slots.IndexOf(slot).ToString() + ":2");
        UpdateResourceText(slot);
    }

    void LayoutSlots()
    {
        float x = _dialog.RenderBounds.X + FdfScale.S(SlotsLeft);
        float y = _dialog.RenderBounds.Y + FdfScale.S(SlotsTop);
        float width = FdfScale.S(SlotWidth), height = FdfScale.S(SlotHeight);
        for (int i = 0; i < _slots.Count; i++)
        {
            Slot slot = _slots[i];
            var bounds = new UiRect(x, y + i * height, width, height);
            slot.Root.SetPoints.Clear();
            slot.Root.RenderBounds = bounds;
            slot.Root.InvalidateLayout();
            slot.Root.Position();
            // 资源点击热区覆盖在 Gold/Lumber 背板上（FDF 的文字本身不可点击）。
            if (slot.GoldHit != null && slot.GoldBackdrop != null)
            {
                slot.GoldHit.RenderBounds = slot.GoldBackdrop.RenderBounds;
                slot.GoldHit.Visible = slot.Enabled;
            }
            if (slot.LumberHit != null && slot.LumberBackdrop != null)
            {
                slot.LumberHit.RenderBounds = slot.LumberBackdrop.RenderBounds;
                slot.LumberHit.Visible = slot.Enabled;
            }
        }
    }

    void ToggleCheck(Slot slot, int column)
    {
        if (!slot.Enabled) return;
        switch (column)
        {
            case 0:
                slot.AllyState = !slot.AllyState;
                slot.Ally.Checked = slot.AllyState;
                break;
            case 1:
                slot.VisionState = !slot.VisionState;
                slot.Vision.Checked = slot.VisionState;
                break;
            default:
                slot.UnitsState = !slot.UnitsState;
                slot.Units.Checked = slot.UnitsState;
                break;
        }
        // 视野/结盟变化后立即重算 Units 的可用性（原版 UI 同帧刷新）。
        if (slot.Units != null)
            slot.Units.Disabled = !slot.Enabled || !slot.AllyState || !slot.VisionState;
    }

    /// <summary>MeleeHudController 的命令分发入口：slotIndex:resource（1 金 / 2 木）。</summary>
    public bool HandleResourceCommand(string payload, bool rightClicked)
    {
        if (!_open || string.IsNullOrEmpty(payload)) return false;
        string[] parts = payload.Split(':');
        if (parts.Length != 2 || !int.TryParse(parts[0], out int index)
            || !int.TryParse(parts[1], out int resource)) return false;
        if ((uint)index >= (uint)_slots.Count) return false;
        ApplyResourceClick(_slots[index], resource, rightClicked);
        return true;
    }

    void ApplyResourceClick(Slot slot, int resource, bool request)
    {
        if (!slot.Enabled || slot.Original == null) return;
        if (_snapshot is not { } snapshot) return;
        int stateId = resource == 1 ? 1 : 2;
        int localValue = stateId == 1 ? snapshot.Gold : snapshot.Lumber;
        int targetValue = resource == 1 ? slot.Original.Value.Gold : slot.Original.Value.Lumber;
        int step = ShiftHeld?.Invoke() == true
            ? Math.Max(1, snapshot.TradingIncLarge) : Math.Max(1, snapshot.TradingIncSmall);
        int pending = resource == 1 ? slot.GoldPending : slot.LumberPending;
        if (request)
        {
            int limit = Math.Max(0, targetValue);
            pending = Math.Max(pending - step, -limit);
        }
        else
        {
            // 原版 0x6F3A5820 用全局已承诺量 (0x6FBE6574/0x6FBE6578) 限制总赠送；
            // 每个槽位的 pending 不能各自按本地总量封顶，否则多个盟友可重复送出
            // 同一笔资源，Accept 时又会 Math.Max(0) 只扣本地、目标照收，凭空造资源。
            int committed = 0;
            foreach (Slot other in _slots)
            {
                if (ReferenceEquals(other, slot) || other.Original == null) continue;
                int otherPending = resource == 1 ? other.GoldPending : other.LumberPending;
                if (otherPending > 0) committed += otherPending;
            }
            int limit = Math.Max(0, localValue - committed);
            pending = Math.Min(pending + step, limit);
        }
        if (resource == 1) slot.GoldPending = pending;
        else slot.LumberPending = pending;
        UpdateResourceText(slot);
    }

    void UpdateResourceText(Slot slot)
    {
        int localGold = _snapshot?.Gold ?? 0, localLumber = _snapshot?.Lumber ?? 0;
        if (slot.GoldText != null)
        {
            slot.GoldText.Text = slot.GoldPending.ToString();
            slot.GoldText.Color = slot.GoldPending < 0
                ? new Vector4(1f, .25f, .25f, 1f) : Vector4.One;
        }
        if (slot.LumberText != null)
        {
            slot.LumberText.Text = slot.LumberPending.ToString();
            slot.LumberText.Color = slot.LumberPending < 0
                ? new Vector4(1f, .25f, .25f, 1f) : Vector4.One;
        }
        if (slot.GoldBackdrop != null)
        {
            ITexture texture = localGold + slot.GoldPending <= 0 && _goldDisabled != null
                ? _goldDisabled : _goldIcon;
            if (texture != null) slot.GoldBackdrop.BackgroundTexture = texture;
        }
        if (slot.LumberBackdrop != null)
        {
            ITexture texture = localLumber + slot.LumberPending <= 0 && _lumberDisabled != null
                ? _lumberDisabled : _lumberIcon;
            if (texture != null) slot.LumberBackdrop.BackgroundTexture = texture;
        }
    }

    void Accept()
    {
        if (!_open) return;
        foreach (Slot slot in _slots)
        {
            if (slot.Original == null) continue;
            if (slot.Enabled)
            {
                int target = slot.Original.Value.PlayerId;
                // 原版 CAllianceSlot 勾选写入目标玩家对本地玩家的授权（target → local）。
                if (slot.AllyState != slot.Original.Value.Ally)
                    SetAlliance?.Invoke(target, _snapshot?.LocalPlayerId ?? target, 0, slot.AllyState);
                if (slot.VisionState != slot.Original.Value.Vision)
                    SetAlliance?.Invoke(target, _snapshot?.LocalPlayerId ?? target, 5, slot.VisionState);
                if (slot.UnitsState != slot.Original.Value.Units)
                {
                    // 原版在未结盟/未共享视野时禁用 Units；禁用态的勾选不提交。
                    bool units = slot.UnitsState && slot.AllyState && slot.VisionState;
                    if (units != slot.Original.Value.Units)
                    {
                        SetAlliance?.Invoke(target, _snapshot?.LocalPlayerId ?? target, 6, units);
                        SetAlliance?.Invoke(target, _snapshot?.LocalPlayerId ?? target, 7, units);
                    }
                }
            }
            // 资源交易：Pending 以 10 为单位；Accept 时一次应用。
            if (slot.GoldPending != 0)
                TransferResource?.Invoke(slot.Original.Value.PlayerId, 1, slot.GoldPending);
            if (slot.LumberPending != 0)
                TransferResource?.Invoke(slot.Original.Value.PlayerId, 2, slot.LumberPending);
        }
        if (_snapshot is { } victorySnapshot && _victoryState != victorySnapshot.AlliedVictory)
            SetAlliedVictory?.Invoke(_victoryState);
        Hide();
    }

    string Strings(string key, string fallback) => _fdf?.Localized(key, fallback) ?? fallback;

    static Vector4 PlayerColor(int color) => color switch
    {
        0 => new(1f, .12f, .12f, 1f), 1 => new(.12f, .35f, 1f, 1f),
        2 => new(.1f, .9f, .9f, 1f), 3 => new(.55f, .15f, .8f, 1f),
        4 => new(1f, .95f, .12f, 1f), 5 => new(1f, .55f, .1f, 1f),
        6 => new(.1f, .8f, .2f, 1f), 7 => new(1f, .45f, .7f, 1f),
        8 => new(.55f, .55f, .55f, 1f), 9 => new(.55f, .75f, 1f, 1f),
        10 => new(.1f, .45f, .1f, 1f), 11 => new(.45f, .25f, .12f, 1f),
        _ => Vector4.One,
    };

    static void UseNativeFontHeight(UiFrame frame)
    {
        if (frame is StringFrame text)
        {
            text.UseFontLineHeight = true;
            // 与 StringFrame 的绘制字号同步放大, 否则原生行高会裁掉放大的字形。
            text.Height = UiFontScale.Apply(text.FontSize);
        }
        foreach (UiFrame child in frame.Children) UseNativeFontHeight(child);
    }
}