using War3CombatTooltipStrings = ET.OpenWC3.Game.War3CombatTooltipStrings;
using UiCommand = ET.Fdf.UiCommand;
using UiCommandKind = ET.Fdf.UiCommandKind;
using IUiCommandListener = ET.Fdf.IUiCommandListener;
using GameUiCommand = ET.OpenWC3.Game.GameUiCommand;
using GameUiCommandKind = ET.OpenWC3.Game.GameUiCommandKind;
using Godot;
using System;
using System.Collections.Generic;
using ET.WorldEditor.Game.UI.Views;
using ET.Fdf;
using ET.Client;
using NVector2 = System.Numerics.Vector2;

namespace ET.WorldEditor.Game.UI;





[EnableClass]
public sealed partial class GameHudScreen : ET.Client.IUIGameHudView, ET.Client.IUIGameHudInputView,
    ET.Client.IUIGameHudItemDragView, ET.Client.IUIGameHudItemDragHost, ET.Client.IUIGameHudCommandView
{
    public Control Node { get; }

    public GameHudScreen()
    {
        Node = new Control { Name = ET.Client.UIType.UIGameHud };
        Node.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
        Node.MouseFilter = Control.MouseFilterEnum.Pass;
        Node.Draw += DrawHud;
        Node.GuiInput += HandleGuiInput;
        Node.TreeEntered += Build;
    }

    private Vector2 Size { get => Node.Size; set => Node.Size = value; }

    private Rect2 GetViewportRect() => Node.GetViewportRect();

    private void QueueRedraw() => Node.QueueRedraw();

    private void AddChild(Node child) => Node.AddChild(child);

    private const float TopChromeHeight = 40.96f;
    private const float BottomChromeHeight = 225.28f;
    private const float ConsoleBackdropHeight = 163.84f;
    

    public Node ViewNode => Node;

    public ET.OpenWC3.War3GameplayConfig GameplayConfig { get; set; } = ET.OpenWC3.War3GameplayConfig.Default;

    private War3UiViewport _viewport = new();
    private War3UiSkin? _skin;
    private War3UiTextureResolver _resolver;
    private UiRoot _root;
    private UiEventRouter _router;
    private GodotUiRenderDevice _device;
    private GodotWar3FontFace _font;
    private ConsoleSkinFrame _console;
    private TopBarFrame _topBar;
    private ET.EntityRef<HudFdfUi> _fdf;
    private CommandCardBuilder _card;
    private UnitInfoPanelFrame _infoPanel;
    private ItemDetailFrame _itemDetail;
    private MinimapFrame _minimap;
    private HeroBarFrame _heroBar;
    private PortraitFrame _portrait;
    private SelectionGroupFrame _selectionGroup;
    private IdlePeonFrame _idlePeon;
    private EntityRef<PortraitRenderTarget> _portraitViewport;
    private ET.EntityRef<ET.Client.TimeOfDayView> _timeOfDayViewport;
    private string _timeOfDayModel;
    public Func<int, CommandEntry> SlotEntryResolver;
    public Func<int, CommandEntry> InventoryEntryResolver;
    public Func<char, CommandEntry> HotkeyEntryResolver;
    public Action<IReadOnlyList<CommandEntry>> CommandsSetter;
    public Action<IReadOnlyList<CommandEntry>> InventorySetter;
    public Action<IReadOnlyList<QueueEntry>> QueueSetter;
    public Func<ET.EntityRef<ET.Scene>, Node, string, ET.EntityRef<ET.Client.TimeOfDayView>> TimeOfDayCreator;
    public Action<ET.Client.TimeOfDayView, double> TimeOfDayClockSetter;
    public Action<UiCommand, int> CommandClickedHandler;
    public Action<UiCommand> CommandRightClickedHandler;
    public Action<UiCommand> CommandLongPressedHandler;
    public Action<UiCommand> ItemDragBeginHandler;
    public Action<UiCommand, System.Numerics.Vector2> ItemDragMoveHandler;
    public Action<UiCommand, System.Numerics.Vector2> ItemDragReleaseHandler;
    public Action<InputEvent> GuiInputHandler;
    public ET.EntityRef<ET.Scene> Scene;
    private InventoryFrame _inventory;
    private QueueIconRowFrame _queue;
    private TooltipFrame _tooltip;
    private CommandErrorFrame _commandError;
    private TimedTextFrame _timedText;
    private QuestDialogFrame _questDialog;
    private DialogFrame _scriptDialog;
    private FdfUiFactory _strings;
    private War3CombatTooltipStrings? _combatText;
    private TextTagFrame _textTag;
private AboutDialogFrame _aboutDialog;
    private AllianceDialogFrame _allianceDialog;
    private CheatDialogFrame _cheatDialog;
    private ChatFrame _chat;
    private ControlGroupFrame _controlGroups;
    private IReadOnlyList<TextTagFrame.TagView> _worldText;
    private GodotUiTexture _portraitTexture;
    private GodotUiTexture _timeOfDayTexture;
    private Unit _selectedUnit;
    private ItemType? _groundItemType;
    public Action<Unit> SelectionClicked;
    public Action<int> QueueSlotClicked;
    public Action QueueConstructionClicked;
    public Action<Unit> IdlePeonClicked;
    public Action<Unit> PortraitFollowStarted;
    public Action PortraitFollowStopped;
    public Action<float> CameraDistanceChanged;
    public Action<float> PanSensitivityChanged;
    public Action<float> MusicVolumeChanged;
    public Action<float> SoundVolumeChanged;
    public Action<int> FrameRateLimitChanged;
    public Action<float> RenderScaleChanged;
    public Action<float> UiFontScaleChanged;
    private CommandCardView _commands = CommandCardView.Empty;
    private ET.EntityRef<ET.Client.UIGameHudInputComponent> _inputComponent;
    private ET.EntityRef<ET.Client.UIGameHudCommandDataComponent> _commandDataComponent;
    private ET.EntityRef<ET.Client.UIGameHudItemDragComponent> _itemDragComponent;
    private ET.EntityRef<ET.Client.UIGameHudCommandComponent> _commandComponent;
    private UiRect? _selectionBox;
    private UiCommandKind? _pendingKind;
    private GameUiCommand? _pendingCommand;

    public IUiCommandListener Listener { get; set; }

    public int FrameCount => _root?.Children.Count ?? 0;
    public MinimapFrame Minimap => _minimap;
    public HeroBarFrame HeroBar => _heroBar;
    private string _loadRace;
    private bool _loadSample;
    private GameUserSettings _loadSettings;
    private EntityRef<War3MiscData> _loadMisc;
    private bool _loaded;

    public void Load(string race = "Human", bool sample = true, GameUserSettings settings = null,
        EntityRef<War3MiscData> misc = default)
    {
        _loadRace = race;
        _loadSample = sample;
        _loadSettings = settings;
        _loadMisc = misc;
        Build();
    }

    private void Build()
    {
        if (_loaded || _loadRace == null || !Node.IsInsideTree()) return;
        _loaded = true;

        string race = _loadRace;
        bool sample = _loadSample;
        GameUserSettings settings = _loadSettings;
        EntityRef<War3MiscData> misc = _loadMisc;

        Node.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
        Node.MouseFilter = Control.MouseFilterEnum.Pass;

        War3UiSkin? skin = War3UiSkin.Load(race);
        _font = GodotWar3FontFace.Load(skin);
        var resolver = new War3UiTextureResolver { Skin = skin };
        _skin = skin;
        _resolver = resolver;
        _device = new GodotUiRenderDevice(Node, _font.Font)
        {
            LineSizeResolver = _font.PixelSizeForLine,
            TextureLoader = War3UiArt.Load,
        };
        var additiveLayer = new Control { Name = "AdditiveLayer", MouseFilter = Control.MouseFilterEnum.Ignore };
        additiveLayer.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
        additiveLayer.Material = new CanvasItemMaterial { BlendMode = CanvasItemMaterial.BlendModeEnum.Add };
        AddChild(additiveLayer);
        _device.AdditiveTarget = additiveLayer;

        _root = new UiRoot { MouseTransparent = true };
        _router = new UiEventRouter(_root);
        _router.CommandClicked += (frame, command, button) => CommandClickedHandler?.Invoke(command, button);
        _router.CommandRightClicked += (frame, command) => CommandRightClickedHandler?.Invoke(command);
        _router.CommandLongPressed += (frame, command, button) =>
        {
            if (command.Kind == UiCommandKind.UseItem)
            {
                ItemDragBeginHandler?.Invoke(command);
                return;
            }
            CommandLongPressedHandler?.Invoke(command);
        };
        _router.CommandDragMoved += (frame, command, position) => ItemDragMoveHandler?.Invoke(command, position);
        _router.CommandDragReleased += (frame, command, position) => ItemDragReleaseHandler?.Invoke(command, position);
        _console = new ConsoleSkinFrame(resolver, skin);
        _topBar = new TopBarFrame(resolver, skin);
        _topBar.SetChromeVisible(true);
        _card = new CommandCardBuilder(resolver);
        _infoPanel = new UnitInfoPanelFrame(resolver, skin, Scene.Entity.UnitInfoPanelState());
        _itemDetail = new ItemDetailFrame(resolver.Resolve);
        _minimap = new MinimapFrame(resolver, skin, misc, Scene.Entity.MinimapState());
        _heroBar = new HeroBarFrame(resolver, Scene.Entity.HeroBarState());
        _portrait = new PortraitFrame(Scene.Entity.PortraitState());
        _selectionGroup = new SelectionGroupFrame(resolver, Scene.Entity.SelectionGroupState());
        _idlePeon = new IdlePeonFrame(resolver, skin, Scene.Entity.IdlePeonState());
        _inventory = new InventoryFrame(resolver, Scene.Entity.InventoryState());
        _queue = new QueueIconRowFrame(resolver, skin, Scene.Entity.QueueIconState());
        _queue.SlotClicked = slot => QueueSlotClicked?.Invoke(slot);
        _queue.ConstructionClicked = () => QueueConstructionClicked?.Invoke();
        _tooltip = new TooltipFrame(resolver, skin)
        {
            TextMeasure = (text, size) => _device.MeasureTextLineWidth(text, size),
            TextHeightMeasure = (text, size) => _device.MeasureTextHeight(text, size),
        };
        _commandError = new CommandErrorFrame(Scene.Entity.CommandErrorState());
        _timedText = new TimedTextFrame(Scene.Entity.TimedTextState());
        _strings = new FdfUiFactory(resolver, FdfSource.Read);
        _questDialog = new QuestDialogFrame(resolver, skin, _strings, Scene.Entity.QuestDialogState());
        _scriptDialog = new DialogFrame(resolver, skin);
        _scriptDialog.ButtonSelected = (dialogId, buttonId) => ButtonSelected?.Invoke(dialogId, buttonId);

        _strings.LoadStrings(@"UI\FrameDef\GlobalStrings.fdf");
        _strings.LoadStrings(@"UI\FrameDef\InfoPanelStrings.fdf");
        _combatText = new War3CombatTooltipStrings(ET.OpenWC3.War3GameEdition.TheFrozenThrone,
            key => _strings.TryString(key, out string value) ? value : null);
        _textTag = new TextTagFrame();
        _portraitViewport = Scene.Entity.AddChild<PortraitRenderTarget, Node>(Node);
        _portraitTexture = new GodotUiTexture(_portraitViewport.Entity.Texture);
        _timeOfDayModel = skin?.Get("TimeOfDayIndicator", @"UI\Console\Human\HumanUI-TimeIndicator.mdl");
        EnsureTimeOfDay();
        _timeOfDayTexture = new GodotUiTexture(_timeOfDayViewport.Entity?.Texture);
        _portrait.OnStartFollow = () => PortraitFollowStarted?.Invoke(_selectedUnit);
        _portrait.OnStopFollow = () => PortraitFollowStopped?.Invoke();
        _selectionGroup.OnUnitClick = unit => SelectionClicked?.Invoke(unit);
        _idlePeon.OnIdlePeonClick = unit => IdlePeonClicked?.Invoke(unit);
        settings ??= GameUserSettings.Load();
        _aboutDialog = new AboutDialogFrame(resolver, skin, Scene.Entity.AboutDialogState(),
            cameraDistance: settings.CameraDistanceScale,
            panSensitivity: settings.PanSensitivity,
            fontScale: settings.UiFontScale,
            musicVolume: settings.MusicVolume,
            soundVolume: settings.SoundVolume,
            cameraDistanceChanged: value => CameraDistanceChanged?.Invoke(value),
            panSensitivityChanged: value => PanSensitivityChanged?.Invoke(value),
            fontScaleChanged: value => UiFontScaleChanged?.Invoke(value),
            musicVolumeChanged: value => MusicVolumeChanged?.Invoke(value),
            soundVolumeChanged: value => SoundVolumeChanged?.Invoke(value),
            frameRateLimit: settings.FrameRateLimit,
            frameRateLimitChanged: value => FrameRateLimitChanged?.Invoke(value),
            renderScale: settings.RenderScale,
            renderScaleChanged: value => RenderScaleChanged?.Invoke(value));
        _aboutDialog.Closed += () => Closed?.Invoke();
        _aboutDialog.ExitToMenuRequested += () => ExitToMenuRequested?.Invoke();
        _allianceDialog = new AllianceDialogFrame(resolver, skin, _strings, Scene.Entity.AllianceDialogState())
        {
            ShiftHeld = () => Input.IsKeyPressed(Key.Shift),
        };
        _cheatDialog = new CheatDialogFrame(resolver, skin);
        _topBar.MenuButton.Clicked += _ => ToggleAboutDialog();
        _topBar.QuestButton.Clicked += _ => ToggleQuests();
        _topBar.AlliesButton.Clicked += _ => ToggleAllianceDialog();
        _root.AddChild(_console);
        _root.AddChild(_infoPanel);
        _root.AddChild(_itemDetail);
        _root.AddChild(_card.Root);
        _root.AddChild(_topBar);
        _root.AddChild(_minimap);
        _root.AddChild(_heroBar);
        _root.AddChild(_portrait);
        _root.AddChild(_selectionGroup);
        _root.AddChild(_idlePeon);
        _root.AddChild(_inventory);
        _root.AddChild(_queue);
        _root.AddChild(_tooltip);
_chat = new ChatFrame(Node, UiToScreen, Scene.Entity.ChatFrameState());
        _chat.MessageSubmitted = (text, alliesOnly) => Submitted?.Invoke(text, alliesOnly);
        _controlGroups = new ControlGroupFrame(resolver);
        _controlGroups.CheatClicked = ToggleCheatDialog;
        _root.AddChild(_controlGroups);
        _root.AddChild(_chat);
        _root.AddChild(_aboutDialog);
        _root.AddChild(_allianceDialog);
        _root.AddChild(_cheatDialog);
        _root.AddChild(_timedText);
        _root.AddChild(_questDialog);
        _root.AddChild(_scriptDialog);
        _root.AddChild(_commandError);
        _router.HoverChanged += OnHoverChanged;
        BuildFdfChrome(resolver);

        SetResources(500, 220, 12, 24);
        SetClock(6.0);
        if (sample)
        {
            _card.Build(SampleCommands());
        }
        else SetCommands(null);
        QueueRedraw();
    }

    private void BuildFdfChrome(War3UiTextureResolver resolver)
    {
        if (System.Environment.GetEnvironmentVariable("OPENWC3_FDF_UI") == "0") return;
        HudFdfUi fdf = Scene.Entity.AddChild<HudFdfUi, IUiTextureResolver>(resolver);
        if (!fdf.Build()) { fdf.Dispose(); return; }

        _fdf = fdf;
        Log.Info("[HUD] FDF 界面已启用");
        _root.InsertChild(0, _fdf.Entity.ConsoleUI);
        _fdf.Entity.ConsoleUI.Width = HudLayout.ChromeWidth;
        _fdf.Entity.ConsoleUI.Height = HudLayout.ChromeHeight;
        _fdf.Entity.ConsoleUI.SetPoints.Clear();
        _fdf.Entity.ConsoleUI.SetPoint(FramePoint.TopLeft, _root, FramePoint.TopLeft,
            new System.Numerics.Vector2(HudLayout.ChromeLeft, 0f));
        if (_fdf.Entity.MenuButton != null)
        {
            _fdf.Entity.MenuButton.Clicked += _ => ToggleAboutDialog();
        }
        if (_fdf.Entity.AlliesButton != null)
        {
            _fdf.Entity.AlliesButton.Visible = true;
            _fdf.Entity.AlliesButton.Disabled = false;
            _fdf.Entity.AlliesButton.Clicked += _ => ToggleAllianceDialog();
        }
        if (_fdf.Entity.QuestButton != null)
        {
            _fdf.Entity.QuestButton.Visible = true;
            _fdf.Entity.QuestButton.Disabled = false;
            _fdf.Entity.QuestButton.Clicked += _ => ToggleQuests();
        }
        if (_fdf.Entity.ChatButton != null)
        {
            _fdf.Entity.ChatButton.Visible = false;
            _fdf.Entity.ChatButton.Disabled = true;
        }
    }

    private bool UseFdfResourceBar => _fdf.Entity?.HasResourceBar == true;

    public void SetResources(int gold, int lumber, int food, int foodCap)
    {
        Scene.Entity?.SetHudFood(food);
        if (UseFdfResourceBar) _fdf.Entity.SetResources(gold, lumber, food, foodCap);
        else _topBar.UpdateResources(gold, lumber, food, foodCap);
        QueueRedraw();
    }

    public void SetClock(double hours)
    {
        Scene.Entity?.SetHudClock(hours);
        if (_topBar != null && Scene.Entity is { } clockScene) _topBar.UpdateTime(hours, clockScene.HudFrames());
        if (_timeOfDayViewport.Entity is { } timeOfDay) TimeOfDayClockSetter?.Invoke(timeOfDay, hours);
        QueueRedraw();
    }

    public War3UiSkin? Skin => _skin;

    public ITexture SkinArt(string artPath) => string.IsNullOrEmpty(artPath) ? null : _resolver?.Resolve(artPath);

    public void SetUnitInfo(Unit view = null, Func<int, int> techLevel = null)
    {
        _selectedUnit = view;
        _infoPanel.Visible = view != null;
        Scene.Entity?.SetHudUnitInfoVisible(view != null);
        _infoPanel.Update(view, _skin, techLevel);
        QueueRedraw();
    }

    /// <summary>
    /// 多选：信息框只显示选中单位图标格，收起单位详情面板。
    /// 客户端多选时左下没有单位名/攻击/护甲/状态，只有图标格；
    /// 头像仍按主位单位画，所以这里只换单位、不碰头像框。
    /// </summary>
    public void SetPortraitOnly(Unit primary)
    {
        _selectedUnit = primary;
        _infoPanel.Visible = false;
        Scene.Entity?.SetHudUnitInfoVisible(false);
        QueueRedraw();
    }

    public void RefreshUnitInfoHover()
    {
        if (_router?.Hovered?.Name?.StartsWith("BuffIcon", StringComparison.Ordinal) == true)
            OnHoverChanged(_router.Hovered);
    }

    /// <summary>命令/建造提示（客户端 CommandErrorFrame）：黄字、console 上方、3s+每字符 0.1s 后淡出。</summary>
    public void ShowCommandError(string text) => _commandError?.Show(text);

    private string UiString(string key, string fallback = "")
        => _strings?.Localized(key, fallback) ?? fallback;

    private void OnHoverChanged(UiFrame frame)
    {
        if (frame == null)
        {
            _tooltip.Hide();
            return;
        }

        switch (frame.Name)
        {
            case "ResIcon0":
            case "ResVal0":
                ShowTip(frame, "金币", UiString("RESOURCE_UBERTIP_GOLD", "黄金是从金矿中采集到的。"));
                return;
            case "ResIcon1":
            case "ResVal1":
                ShowTip(frame, "木材", UiString("RESOURCE_UBERTIP_LUMBER", "木材是砍伐树木得到的。"));
                return;
            case "ResIcon2":
            case "ResVal2":
                ShowTip(frame, "人口", UiString("RESOURCE_UBERTIP_SUPPLY", "你目前使用的食物数量超过你所能携带的数值。"));
                return;
            case "ResVal3":
                ShowTip(frame, "维修费用", UpkeepTip());
                return;
            case "UnitAttackIcon":
            case "UnitAttackLabel":
                ShowTip(frame, "攻击力", DamageTip());
                return;
            case "UnitArmorIcon":
            case "UnitArmorLabel":
                ShowTip(frame, "护甲", ArmorTip());
                return;
            case "UnitStrLabel":
                ShowTip(frame, "力量", AttributeTip(StrengthAttributeTip(), "STR"));
                return;
            case "UnitAgiLabel":
                ShowTip(frame, "敏捷", AttributeTip(AgilityAttributeTip(), "AGI"));
                return;
            case "UnitIntLabel":
                ShowTip(frame, "智力", AttributeTip(IntellectAttributeTip(), "INT"));
                return;
            case "UnitStatusLabel":
                ShowTip(frame, "状态", "当前单位身上的魔法效果状态。");
                return;
            case "UnitXpBar":
                if (_selectedUnit is { IsHero: true } hero)
                {
                    int need = GameplayConfig.XpToNext(hero.Level);
                    string body = hero.Level >= GameplayConfig.MaxHeroLevel
                        ? $"已满级  经验: {hero.Xp:0}"
                        : $"经验: {hero.Xp:0} / {need:0}";
                    ShowTip(frame, "经验", body);
                }
                else _tooltip.Hide();
                return;
        }

        if (frame.Name?.StartsWith("BuffIcon", StringComparison.Ordinal) == true && frame.Visible)
        {
            if (int.TryParse(frame.Name["BuffIcon".Length..], out int buffSlot)
                && _infoPanel.TryGetBuffTooltip(buffSlot, out string buffTitle, out string buffBody))
            {
                ShowTip(frame, string.IsNullOrWhiteSpace(buffTitle) ? "状态效果" : buffTitle,
                    string.IsNullOrWhiteSpace(buffBody) ? "该单位身上的魔法效果。" : buffBody);
                return;
            }
            _tooltip.Hide();
            return;
        }

        if (frame is ButtonFrame { Visible: true } button
            && (!string.IsNullOrWhiteSpace(button.TooltipTitle)
                || !string.IsNullOrWhiteSpace(button.TooltipBody)))
        {
            _tooltip.ShowEx(frame, button.TooltipTitle, button.TooltipBody, button.TooltipExt,
                button.TooltipCosts, War3UiViewport.DesignWidth, War3UiViewport.DesignHeight);
            return;
        }
        _tooltip.Hide();
    }

    private void ShowTip(UiFrame anchor, string title, string body)
        => _tooltip.Show(anchor, title, body, War3UiViewport.DesignWidth, War3UiViewport.DesignHeight);

    private string UpkeepTip()
    {
        string text = UiString("RESOURCE_UBERTIP_UPKEEP", "");
        if (!string.IsNullOrWhiteSpace(text)) return text;
        int tier = GameplayConfig.UpkeepTier(Scene.Entity?.HudFood() ?? 0);
        float tax = tier switch { 0 => 0f, 1 => 0.3f, _ => 0.6f };
        string detail = tier switch
        {
            0 => "无维修费用: 金币 100% 入账",
            1 => $"低维修费用: 金币 {MathF.Round((1 - tax) * 100)}% 入账 (税 {MathF.Round(tax * 100)}%)",
            _ => $"高维修费用: 金币 {MathF.Round((1 - tax) * 100)}% 入账 (税 {MathF.Round(tax * 100)}%)",
        };
        return $"只影响金币获取, 不影响木材。{detail}";
    }

    private string DamageTip()
        => _selectedUnit == null ? "" : _combatText?.DamageTooltip(
            ET.OpenWC3.Game.War3CombatTooltipStrings.DamageIndex(
                (ET.OpenWC3.AttackType)_selectedUnit.PanelAttackType),
            _selectedUnit.PanelInfoPanelNamed) ?? "";

    private string ArmorTip()
        => _selectedUnit == null ? "" : _combatText?.ArmorTooltip(
            _selectedUnit.PanelDefenseType, _selectedUnit.PanelInfoPanelNamed) ?? "";

    private string AttributeTip(string text, string primary)
        => _selectedUnit?.Type?.Primary == primary && !string.IsNullOrWhiteSpace(text)
            ? text + "|n作为主属性，每点增加1点攻击力。"
            : text;

    private string StrengthAttributeTip()
    {
        string highlight = UiString("STRENGTH_HILIGHT", "");
        string hp = FillPercent(UiString("BONUS_HITPOINTS", ""), GameplayConfig.HeroStrHitPointBonus);
        string regen = UiString("BONUS_HPREGEN", "");
        return JoinTip(highlight, JoinTip(hp, regen),
            $"每点力量增加英雄{GameplayConfig.HeroStrHitPointBonus:0.###}点生命、每秒{GameplayConfig.HeroStrRegenBonus:0.###}点生命恢复。");
    }

    private string AgilityAttributeTip()
    {
        string highlight = UiString("AGILITY_HILIGHT", "");
        string armor = FillPercent(UiString("BONUS_DEFENSE_FIXED", ""),
            GameplayConfig.HeroAgiDefenseBonus > 0f ? 1f / GameplayConfig.HeroAgiDefenseBonus : 0f);
        string speed = UiString("BONUS_ATTACK_SPEED", "");
        return JoinTip(highlight, JoinTip(armor, speed),
            $"每点敏捷增加英雄{GameplayConfig.HeroAgiDefenseBonus:0.###}点护甲、{GameplayConfig.HeroAgiAttackSpeedBonus * 100:0.###}%攻击速度。");
    }

    private string IntellectAttributeTip()
    {
        string highlight = UiString("INTELLECT_HILIGHT", "");
        string mana = FillPercent(UiString("BONUS_MANA", ""), GameplayConfig.HeroIntManaBonus);
        string regen = UiString("BONUS_MANAREGEN", "");
        return JoinTip(highlight, JoinTip(mana, regen),
            $"每点智力增加英雄{GameplayConfig.HeroIntManaBonus:0.###}点魔法值、每秒{GameplayConfig.HeroIntRegenBonus:0.###}点魔法恢复。");
    }

    private static string FillPercent(string template, float value)
        => string.IsNullOrWhiteSpace(template) ? "" : template.Replace("%d", value.ToString("0.###"));

    private static string JoinTip(string first, string second)
    {
        if (string.IsNullOrWhiteSpace(first)) return string.IsNullOrWhiteSpace(second) ? "" : second;
        return string.IsNullOrWhiteSpace(second) ? first : $"{first}|n{second}";
    }

    private static string JoinTip(string first, string second, string fallback)
    {
        string joined = JoinTip(first, second);
        return string.IsNullOrWhiteSpace(joined) ? fallback : joined;
    }

    /// <summary>
    /// 世界层飘字（客户端 MeleeHudController.RenderWorldText）：只领取本帧的投影结果，
    /// 真正的绘制在 <see cref="_Draw"/> 里、所有 HUD 之前完成——数字盖在任何 UI 上都是错的。
    /// </summary>
    public void RenderWorldText(IReadOnlyList<TextTagFrame.TagView> tags)
    {
        _worldText = tags;
        QueueRedraw();
    }

    /// <summary>选中地面物品时的详情面板；传 null 收起。</summary>
    public void SetGroundItem(ItemType? type, int charges)
    {
        _itemDetail.Update(type, charges);
        _groundItemType = type;
        if (type != null)
        {
            _selectedUnit = null;
            _portrait.UpdateItem(type);
            _portraitViewport.Entity?.ShowItem(type);
        }
        else if (_selectedUnit == null)
        {
            _portrait.UpdateItem(null);
            _portraitViewport.Entity?.ShowItem(null);
        }
        QueueRedraw();
    }

    public void SetHeroes(IReadOnlyList<Unit> heroes, Unit selected)
    {
        _heroBar.Update(heroes, selected);
        QueueRedraw();
    }

    public void SetSelection(Unit selected, IReadOnlyList<Unit> selection,
        IReadOnlyList<Unit> cargo = null)
    {
        _selectedUnit = selected;
        _card.UpdateMenuSelection(selected);
        if (selected != null)
        {
            _groundItemType = null;
            _portrait.Update(selected);
            _portraitViewport.Entity?.Show(selected);
        }
        else if (_groundItemType == null)
        {
            _portrait.Update(null);
            _portraitViewport.Entity?.Show(null);
        }
        bool cargoMode = cargo != null && cargo.Count > 0;
        _selectionGroup.Update(selected, cargoMode ? cargo : selection, cargoMode);
        QueueRedraw();
    }

    public void PlayPortraitTalk(Unit unit, float durationSeconds)
    {
        if (unit == null) return;
        _portraitViewport.Entity?.Show(unit);
        _portraitViewport.Entity?.Talk(unit, durationSeconds);
    }

    public bool LearnMenuOpen => _card.LearnMenuOpen;

    public bool AboutDialogVisible => _aboutDialog?.Visible == true;

    public bool AllianceDialogOpen => _allianceDialog?.IsOpen == true;

    public AllianceDialogFrame AllianceDialog => _allianceDialog;

    /// <summary>设置/选项类对话框可见时请求暂停模拟（客户端 MeleeHudController.AutoPauseRequested）。</summary>
    public bool AutoPauseRequested => AboutDialogVisible || QuestsOpen || CheatDialogVisible;

    public void ToggleAboutDialog() => OptionsToggleRequested?.Invoke();

    public void ToggleCheatDialog() => CheatToggleRequested?.Invoke();

    public bool CheatDialogVisible => _cheatDialog?.Visible == true;

    public bool HandleCheatDialogKey(Key key)
    {
        if (!CheatDialogVisible) return false;
        if (key == Key.Escape) CheatCloseRequested?.Invoke();
        return true;
    }

    public void ToggleAllianceDialog() => AllianceToggleRequested?.Invoke();

    /// <summary>菜单/设置框打开期间吞掉游戏按键；Esc 关闭（客户端 HandlePauseMenuKey）。</summary>
    public bool HandlePauseMenuKey(Key key)
    {
        if (!AboutDialogVisible) return false;
        if (key == Key.Escape) OptionsCloseRequested?.Invoke();
        return true;
    }

    /// <summary>F11 开合盟友面板；打开后 Esc/Enter 关闭并吞掉游戏按键（客户端 HandleAllianceDialogKey）。</summary>
    public bool HandleAllianceDialogKey(Key key)
    {
        if (key == Key.F11)
        {
            ToggleAllianceDialog();
            return true;
        }
        if (!AllianceDialogOpen) return false;
        if (key is Key.Escape or Key.Enter or Key.KpEnter) AllianceCloseRequested?.Invoke();
        return true;
    }

    public bool BuildMenuOpen => _card.BuildMenuOpen;

    public bool SpellBookOpen => Scene.Entity != null && Scene.Entity.SpellBookOpen();

    public long SpellBookOwnerId => Scene.Entity?.SpellBookOwnerId() ?? 0;

    public string CurrentSpellBookId => Scene.Entity?.CurrentSpellBookId();



    public void OpenLearnMenu(Unit selected) => _card.OpenLearnMenu(selected);

    public void CloseLearnMenu() => _card.CloseLearnMenu();

    public void OpenBuildMenu(Unit selected) => _card.OpenBuildMenu(selected);

    public void CloseBuildMenu() => _card.CloseBuildMenu();

    public void OpenSpellBook(Unit selected, string bookId)
    {
        if (selected == null || string.IsNullOrEmpty(bookId)) return;
        Scene.Entity?.OpenSpellBookSelection(selected.SimulationId, bookId);
    }

    public void BackFromSpellBook() => Scene.Entity?.CloseSpellBookSelection();

    public void BackMenu() => _card.BackMenu();

    /// <summary>某一格当前挂的命令（探针用，空格返回 null）。</summary>
    public CommandEntry SlotEntryAt(int slot) => SlotEntryResolver?.Invoke(slot);

    /// <summary>调试用：等价于左键点某一格命令卡（走真实点击链路）。</summary>
    public void ClickCommandSlot(int slot) => InvokeEntry(SlotEntry(slot));

    public CommandEntry CommandAtHotkey(char hotkey) => HotkeyEntryResolver?.Invoke(hotkey);

    /// <summary>命令卡当前 12 格的占用情况（调试用：格号:名字）。</summary>
    public string DescribeCommandSlots()
    {
        var parts = new List<string>();
        ET.Client.UIGameHudCommandDataComponent data = CommandData;
        if (data == null) return "";
        for (int i = 0; i < data.SlotEntries.Length; i++)
        {
            CommandEntry entry = data.SlotEntries[i];
            if (entry == null) continue;
            parts.Add($"{i}:{entry.Name}{(entry.Enabled ? "" : "(禁用)")}"
                + (string.IsNullOrEmpty(entry.Overlay) ? "" : $"[{entry.Overlay}]"));
        }
        return string.Join(" ", parts);
    }

    public void SetInventory(IReadOnlyList<CommandEntry> entries)
    {
        ET.Client.UIGameHudCommandDataComponent data = CommandData;
        if (data == null) return;
        InventorySetter?.Invoke(entries);
        _inventory.Update(data.InventoryEntries);
        bool hasAny = false;
        foreach (CommandEntry entry in data.InventoryEntries)
            if (entry != null) { hasAny = true; break; }
        _console.SetInventoryVisible(hasAny);
        QueueRedraw();
    }

    /// <summary>物品栏诊断：栏/遮片可见性与每格是否有内容。</summary>
    public string DescribeInventory()
    {
        var parts = new List<string>();
        ET.Client.UIGameHudCommandDataComponent data = CommandData;
        if (data == null) return $"栏={(_inventory.Visible ? "显示" : "隐藏")}";
        for (int i = 0; i < data.InventoryEntries.Length; i++)
        {
            CommandEntry entry = data.InventoryEntries[i];
            if (entry != null)
                parts.Add($"{i}:{entry.Name}{(entry.Enabled ? "" : "(禁用)")}"
                    + (entry.Action == null && entry.RightAction == null ? "(只读)" : ""));
        }
        return $"栏={(_inventory.Visible ? "显示" : "隐藏")}"
            + $" 遮片={(_console.InventoryCoverVisible ? "显示" : "隐藏")}"
            + $" 有物品格={parts.Count}"
            + (parts.Count > 0 ? " " + string.Join(" ", parts) : "");
    }

    public void SetQueueSlots(IReadOnlyList<QueueEntry> entries)
    {
        if (CommandData == null) return;
        QueueSetter?.Invoke(entries);
        _queue.Update(entries);
        QueueRedraw();
    }

    public void SetConstructionRow(string action, float ratio, Texture2D icon, string tooltip)
    {
        _queue.UpdateConstruction(action, ratio, icon, tooltip);
        QueueRedraw();
    }

    private void InvokeEntry(CommandEntry entry)
    {
        if (entry == null) return;
        if (Listener != null)
        {
            Listener.OnUiCommand(new UiCommand(entry.Kind, entry.Payload,
                entry.SlotIndex, entry, NativeEventKind: 1));
            return;
        }
        entry.Action?.Invoke();
    }

    public void UpdateIdleWorkers(IReadOnlyList<Unit> workers, int localPlayerId, float time)
    {
        _idlePeon.Update(workers, localPlayerId, time);
        QueueRedraw();
    }

    public void TriggerIdlePeon() => _idlePeon.TriggerIdlePeon();

    public void SetCommands(IReadOnlyList<CommandEntry> commands)
    {
        ET.Client.UIGameHudCommandDataComponent data = CommandData;
        if (data == null) return;
        CommandsSetter?.Invoke(commands);

        var slots = new CommandSlotView?[CommandCardBuilder.SlotCount];
        for (int index = 0; index < data.SlotEntries.Length; index++)
        {
            CommandEntry entry = data.SlotEntries[index];
            if (entry == null) continue;

            float cooldown = entry.CooldownRatio >= 0f
                ? Mathf.Clamp(entry.CooldownRatio, 0f, 1f)
                : entry.CooldownTotal > 0.01f
                    ? Mathf.Clamp(entry.CooldownRemaining / entry.CooldownTotal, 0f, 1f)
                    : 0f;
            string overlay = !string.IsNullOrEmpty(entry.Overlay)
                ? entry.Overlay
                : entry.MaxCharges > 0 && entry.Charges > 0 ? entry.Charges.ToString() : null;
            slots[index] = new CommandSlotView(
                Icon: "", Hotkey: entry.Hotkey, Disabled: !entry.Enabled,
                Cooldown: cooldown, Overlay: overlay,
                Title: entry.Name,
                Body: entry.StructuredCostOnly
                    ? entry.Tooltip
                    : string.IsNullOrWhiteSpace(entry.Cost)
                        ? entry.Tooltip
                        : (entry.Tooltip ?? "")
                            + (string.IsNullOrEmpty(entry.Tooltip) ? "" : "\n") + entry.Cost,
                IconTexture: entry.Icon == null ? null : new GodotUiTexture(entry.Icon),
                AutoCastActive: entry.Active,
                CooldownId: entry.Id,
                Costs: entry.TooltipCosts,
                IconTint: entry.IconTint);
        }
        _commands = new CommandCardView(slots);
        _card.Build(_commands, _selectedUnit);
        ApplyPendingKind();
        QueueRedraw();
    }

    public void UpdateScriptPanels(IReadOnlyList<ET.OpenWC3.Game.JassGameNatives.QuestView> quests,
        IReadOnlyList<ET.OpenWC3.Game.JassGameNatives.DefeatConditionView> defeatConditions,
        IReadOnlyList<ET.OpenWC3.Game.JassGameNatives.TimedTextView> timedTexts)
    {
        IReadOnlyList<ET.OpenWC3.Game.JassGameNatives.QuestView> questStates =
            quests ?? Array.Empty<ET.OpenWC3.Game.JassGameNatives.QuestView>();
        IReadOnlyList<ET.OpenWC3.Game.JassGameNatives.DefeatConditionView> defeatStates =
            defeatConditions ?? Array.Empty<ET.OpenWC3.Game.JassGameNatives.DefeatConditionView>();
        IReadOnlyList<ET.OpenWC3.Game.JassGameNatives.TimedTextView> timedStates =
            timedTexts ?? Array.Empty<ET.OpenWC3.Game.JassGameNatives.TimedTextView>();
        Scene.Entity?.UpdateScriptPanels(questStates, defeatStates, timedStates);
        _questDialog.Update(questStates, defeatStates,
            War3UiViewport.DesignWidth, War3UiViewport.DesignHeight);
        _timedText.Update(timedStates, War3UiViewport.DesignWidth, War3UiViewport.DesignHeight);
        QueueRedraw();
    }

    public bool HandleDialogKey(Key keycode)
        => keycode is >= Key.A and <= Key.Z && _scriptDialog.HandleHotkey((char)keycode);

    public void UpdateDialogs(ET.OpenWC3.Game.JassGameNatives.DialogView? dialog)
    {
        _scriptDialog.Update(dialog, War3UiViewport.DesignWidth, War3UiViewport.DesignHeight);
        QueueRedraw();
    }

    public void ToggleQuests() => QuestToggleRequested?.Invoke();

    public bool QuestsOpen => _questDialog.Visible;

    public bool HandleQuestDialogKey(Key key)
    {
        if (key == Key.F9)
        {
            QuestToggleRequested?.Invoke();
            return true;
        }

        if (!QuestsOpen) return false;
        if (key is Key.Escape or Key.Enter or Key.KpEnter) QuestCloseRequested?.Invoke();
        return true;
    }

    public bool DialogVisible => _scriptDialog.Visible;

    public void SetPendingCommand(UiCommandKind? kind)
    {
        _pendingKind = kind;
        ApplyPendingKind();
        QueueRedraw();
    }

    /// <summary>按整条命令高亮待定格（客户端 CommandCardBuilder.UpdatePending）：Kind+Payload+Slot 全等。</summary>
    public void UpdatePending(GameUiCommand? pending)
    {
        _pendingCommand = pending;
        _pendingKind = null;
        ApplyPendingCommand();
        QueueRedraw();
    }

    /// <summary>某一格的命令（不可见/禁用时返回 null，客户端 CommandAtSlot）。</summary>
    public UiCommand? CommandAtSlot(int slot)
    {
        CommandEntry entry = SlotEntry(slot);
        if (entry == null || !entry.Enabled) return null;
        return new UiCommand(entry.Kind, entry.Payload, entry.SlotIndex);
    }

    /// <summary>槽位视图（客户端 SlotView）：主动技能的图标/热键，供轮盘与调试读取。</summary>
    public (string IconPath, string Hotkey, bool Castable) CommandSlotView(int slot)
    {
        if (slot < 0 || slot >= CommandCardBuilder.SlotCount) return (null, null, false);
        string fallback = CommandCardBuilder.FallbackHotkey(slot);
        CommandEntry entry = SlotEntryAt(slot);
        if (entry == null) return (null, fallback, false);
        bool castable = entry.Kind == UiCommandKind.Ability;
        string hotkey = string.IsNullOrWhiteSpace(entry.Hotkey) ? fallback : entry.Hotkey;
        return (castable ? entry.Id : null, hotkey, castable);
    }

    /// <summary>当前卡上所有主动技能的格号（客户端 CastableAbilitySlots，按格号升序）。</summary>
    public int[] CastableCommandSlots()
    {
        var slots = new List<int>(CommandCardBuilder.SlotCount);
        ET.Client.UIGameHudCommandDataComponent data = CommandData;
        if (data == null) return slots.ToArray();
        for (int i = 0; i < data.SlotEntries.Length; i++)
            if (data.SlotEntries[i] is { Kind: UiCommandKind.Ability }) slots.Add(i);
        return slots.ToArray();
    }

    private void ApplyPendingKind() => ApplyPendingCommand();

    private void ApplyPendingCommand()
    {
        _card.SetPending(slot =>
        {
            CommandEntry entry = SlotEntry(slot);
            if (entry == null) return false;
            if (_pendingCommand is { } pending)
                return (GameUiCommandKind)(int)entry.Kind == pending.Kind
                    && entry.Payload == pending.Payload
                    && (pending.Slot < 0 || entry.SlotIndex == pending.Slot);
            return _pendingKind.HasValue && entry.Kind == _pendingKind.Value;
        });
    }

    private void DispatchItem(int slot, bool right)
    {
        CommandEntry entry = InventoryEntryAt(slot);
        if (entry == null) return;
        if (!right)
        {
            InvokeEntry(entry);
            return;
        }
        if (Listener != null)
        {
            Listener.OnUiCommand(new UiCommand(entry.Kind, entry.Payload, slot, entry, NativeEventKind: 2));
            return;
        }
        entry.RightAction?.Invoke();
    }

    /// <summary>UI 设计单位 → 窗口像素（拖放落点要拿去射线拾取）。</summary>
    public Vector2 UiToScreen(NVector2 point)
    {
        SyncViewport();
        Vector2 size = ViewportSize();
        NVector2 window = _viewport.UiToWindow(point, (int)size.X, (int)size.Y);
        return new Vector2(window.X, window.Y);
    }

    private void DispatchCommandEntry(UiCommand command, int eventKind)
    {
        CommandEntry entry = SlotEntry(command.Slot);
        if (entry == null) return;
        if (Listener != null)
        {
            Listener.OnUiCommand(new UiCommand(entry.Kind, entry.Payload, command.Slot,
                entry, NativeEventKind: eventKind));
            return;
        }
        if (eventKind >= 2) entry.RightAction?.Invoke();
        else entry.Action?.Invoke();
    }

    public void SetSelectionBox(Rect2 rect, bool visible)
    {
        if (!visible || rect.Size.X <= 1f || rect.Size.Y <= 1f)
        {
            _selectionBox = null;
            QueueRedraw();
            return;
        }
        SyncViewport();
        Vector2 size = ViewportSize();
        int width = Mathf.Max(1, (int)size.X);
        int height = Mathf.Max(1, (int)size.Y);
        NVector2 lo = _viewport.WindowToUi(new NVector2(rect.Position.X, rect.Position.Y), width, height);
        NVector2 hi = _viewport.WindowToUi(new NVector2(rect.End.X, rect.End.Y), width, height);
        _selectionBox = new UiRect(lo.X, lo.Y, hi.X - lo.X, hi.Y - lo.Y);
        QueueRedraw();
    }

    private CommandEntry SlotEntry(int slot) => SlotEntryAt(slot);

    public bool HandlePointerDown(NVector2 uiPos, int button)
    {
        _router.PointerDown(uiPos, button);
        return IsPointerOverHud(uiPos);
    }

    public bool HandlePointerUp(NVector2 uiPos, int button)
    {
        bool hit = IsPointerOverHud(uiPos);
        _router.PointerUp(uiPos, button);
        return hit;
    }

    public void HandlePointerMove(NVector2 uiPos) => _router.PointerMove(uiPos);

    public bool HandleWheel(NVector2 uiPos, float delta) => _router.Wheel(uiPos, delta);

    public void ClearHover() => _router.ClearHover();

    public bool IsPointerOverHud(NVector2 uiPos)
    {
        if (uiPos.X >= HudLayout.ChromeLeft && uiPos.X < HudLayout.ChromeLeft + HudLayout.ChromeWidth
            && (uiPos.Y <= TopChromeHeight || uiPos.Y >= HudLayout.DesignHeight - BottomChromeHeight))
            return true;
        UiFrame hit = _root.HitTest(uiPos);
        return hit != null && !ReferenceEquals(hit, _root);
    }

    public bool IsScreenPointOverHud(Vector2 screenPoint)
        => IsPointerOverHud(ScreenToUi(screenPoint));

    private void HandleGuiInput(InputEvent @event) => GuiInputHandler?.Invoke(@event);

    void ET.Client.IUIGameHudInputView.BindInputComponent(
        ET.EntityRef<ET.Client.UIGameHudInputComponent> input) => _inputComponent = input;

    NVector2 ET.Client.IUIGameHudInputView.ScreenToUi(NVector2 point)
        => ScreenToUi(new Vector2(point.X, point.Y));

    bool ET.Client.IUIGameHudInputView.PointerDown(NVector2 point, int button)
        => HandlePointerDown(point, button);

    bool ET.Client.IUIGameHudInputView.PointerUp(NVector2 point, int button)
        => HandlePointerUp(point, button);

    void ET.Client.IUIGameHudInputView.PointerMove(NVector2 point)
        => HandlePointerMove(point);

    bool ET.Client.IUIGameHudInputView.Wheel(NVector2 point, float delta)
        => HandleWheel(point, delta);

    void ET.Client.IUIGameHudInputView.AcceptCurrentEvent() => Node.AcceptEvent();

    void ET.Client.IUIGameHudItemDragHost.BindItemDragComponent(
        ET.EntityRef<ET.Client.UIGameHudItemDragComponent> component) => _itemDragComponent = component;

    bool ET.Client.IUIGameHudItemDragView.BeginDrag(int slot)
        => _inventory.BeginDrag(slot, _inventory.SlotCenter(slot));

    void ET.Client.IUIGameHudItemDragView.MoveDrag(NVector2 point) => _inventory.MoveDrag(point);

    int ET.Client.IUIGameHudItemDragView.EndDrag(NVector2 point)
    {
        _inventory.EndDrag();
        return _inventory.HitSlot(point);
    }

    void ET.Client.IUIGameHudCommandView.BindCommandComponent(
        ET.EntityRef<ET.Client.UIGameHudCommandComponent> component) => _commandComponent = component;

    void ET.Client.IUIGameHudCommandView.BindCommandDataComponent(
        ET.EntityRef<ET.Client.UIGameHudCommandDataComponent> component) => _commandDataComponent = component;

    ET.Client.IUIGameHudCommandExecutor ET.Client.IUIGameHudCommandView.CommandExecutor
        => Listener as ET.Client.IUIGameHudCommandExecutor;

    private ET.Client.UIGameHudCommandDataComponent CommandData => _commandDataComponent;

    public CommandEntry InventoryEntryAt(int slot) => InventoryEntryResolver?.Invoke(slot);

    void ET.Client.IUIGameHudCommandView.HandleAllianceResource(string payload, bool right)
        => _allianceDialog?.HandleResourceCommand(payload, right);

    void ET.Client.IUIGameHudCommandView.HandleInventoryItem(int slot, bool right)
        => DispatchItem(slot, right);

    void ET.Client.IUIGameHudCommandView.ForwardCommand(UiCommand command)
        => Listener?.OnUiCommand(command);

    void ET.Client.IUIGameHudCommandView.DispatchCommand(UiCommand command, int eventKind)
        => DispatchCommandEntry(command, eventKind);

    /// <summary>窗口/画布像素 → UI 设计坐标（超宽屏要先扣掉居中 16:9 的横向偏移）。</summary>
    public NVector2 ScreenToUi(Vector2 point)
    {
        SyncViewport();
        Vector2 size = ViewportSize();
        return _viewport.WindowToUi(new NVector2(point.X, point.Y),
            Mathf.Max(1, (int)size.X), Mathf.Max(1, (int)size.Y));
    }

    private Vector2 ViewportSize()
    {
        Vector2 size = Size;
        if (size.X > 0f && size.Y > 0f) return size;
        size = GetViewportRect().Size;
        return size.X > 0f && size.Y > 0f ? size : new Vector2(1920f, 1080f);
    }

    private void SyncViewport()
    {
        Vector2 size = GetViewportRect().Size;
        if (Size != size) Size = size;
        _viewport.Update((int)size.X, (int)size.Y);
    }

    public void Frame(double delta)
    {
        _commandError?.Update();
        _portraitViewport.Entity?.FrameSeconds(delta);
        if (Scene.Entity is { } frameScene) _topBar?.UpdateFps(frameScene.HudFrames());
        QueueRedraw();
    }

    public bool TooltipVisible => _tooltip.Visible;
    public string TooltipTitle => _tooltip.TitleText;
    public string TooltipBody => _tooltip.BodyText;
    public bool TryGetBuffTooltip(int slot, out string title, out string body)
        => _infoPanel.TryGetBuffTooltip(slot, out title, out body);
    public bool CommandErrorVisible => _commandError?.Visible ?? false;
    public string CommandErrorMessage => _commandError?.Message ?? "";

    private static UiFrame FindFrame(UiFrame frame, string name)
    {
        if (frame == null) return null;
        if (frame.Name == name) return frame;
        foreach (UiFrame child in frame.Children)
        {
            UiFrame found = FindFrame(child, name);
            if (found != null) return found;
        }
        return null;
    }

    private static CommandCardView SampleCommands()
    {
        var slots = new CommandSlotView?[CommandCardBuilder.SlotCount];
        slots[0] = new(@"ReplaceableTextures\CommandButtons\BTNMove.blp", "M", Title: "移动");
        slots[1] = new(@"ReplaceableTextures\CommandButtons\BTNStop.blp", "S", Title: "停止");
        slots[2] = new(@"ReplaceableTextures\CommandButtons\BTNHoldPosition.blp", "H", Title: "保持位置");
        slots[3] = new(@"ReplaceableTextures\CommandButtons\BTNAttack.blp", "A", Title: "攻击");
        slots[4] = new(@"ReplaceableTextures\CommandButtons\BTNPatrol.blp", "P", Title: "巡逻");
        slots[5] = new(@"ReplaceableTextures\CommandButtons\BTNHolyBolt.blp", "T",
            Cooldown: 0.45f, Overlay: "3", Title: "圣光术");
        slots[7] = new(@"ReplaceableTextures\CommandButtons\BTNBuild.blp", "B", Disabled: true, Title: "建造");
        return new CommandCardView(slots);
    }

    private void DrawConsoleBackdrop()
    {
        var band = new UiRect(HudLayout.ChromeLeft, HudLayout.DesignHeight - ConsoleBackdropHeight,
            HudLayout.ChromeWidth, ConsoleBackdropHeight);
        _device.DrawTexturedQuad(band, _device.WhiteTexture,
            new System.Numerics.Vector4(0f, 0f, 0f, 1f));
    }

    private void EnsureTimeOfDay()
    {
        if (_timeOfDayViewport.Entity != null || TimeOfDayCreator == null
            || Scene.Entity == null || string.IsNullOrEmpty(_timeOfDayModel)) return;
        _timeOfDayViewport = TimeOfDayCreator(Scene, Node, _timeOfDayModel);
        if (_timeOfDayViewport.Entity is not { } view) return;
        _timeOfDayTexture = new GodotUiTexture(view.Texture);
        TimeOfDayClockSetter?.Invoke(view, Scene.Entity?.HudClock() ?? 0);
    }

    private void DrawHud()
    {
        if (_root == null || _device == null) return;

        SyncViewport();

        _root.UpdateViewport(HudLayout.DesignWidth, HudLayout.DesignHeight);
        bool handConsole = _fdf.Entity?.HasConsole != true;
        _console.SetTopTilesVisible(handConsole);
        _console.SetBottomTilesVisible(handConsole);
        _console.Layout(HudLayout.ChromeWidth, HudLayout.ChromeHeight);
        _infoPanel.Layout(HudLayout.ChromeWidth, HudLayout.ChromeHeight);
        _itemDetail.Layout(HudLayout.ChromeWidth, HudLayout.ChromeHeight);
        _card.Layout(HudLayout.ChromeWidth, HudLayout.ChromeHeight);
        Scene.Entity?.SetHudChromeVisible(!UseFdfResourceBar);
        _topBar.SetChromeVisible(!UseFdfResourceBar);
        _topBar.Layout(HudLayout.ChromeWidth, HudLayout.ChromeHeight);
        if (UseFdfResourceBar && _fdf.Entity.UpkeepText is { } upkeep)
            _topBar.LayoutFps(upkeep.RenderBounds);
        _minimap.Layout(HudLayout.ChromeWidth, HudLayout.ChromeHeight);
        _heroBar.Layout(War3UiViewport.DesignWidth, War3UiViewport.DesignHeight);
        _portrait.Layout(HudLayout.ChromeWidth, HudLayout.ChromeHeight);
        _selectionGroup.Layout(HudLayout.ChromeWidth, HudLayout.ChromeHeight);
        _idlePeon.Layout(War3UiViewport.DesignWidth, War3UiViewport.DesignHeight);
        _inventory.Layout(HudLayout.ChromeWidth, HudLayout.ChromeHeight);
        _queue.Layout(HudLayout.ChromeWidth, HudLayout.ChromeHeight);
        _tooltip.Layout(War3UiViewport.DesignWidth, War3UiViewport.DesignHeight);
        _controlGroups.Layout(HudLayout.ChromeWidth, HudLayout.ChromeHeight);
        _aboutDialog.Layout(War3UiViewport.DesignWidth, War3UiViewport.DesignHeight);
        _cheatDialog?.Layout(War3UiViewport.DesignWidth, War3UiViewport.DesignHeight);
        _allianceDialog?.Update(War3UiViewport.DesignWidth, War3UiViewport.DesignHeight);
        _commandError.Layout();
        _questDialog.Update(Scene.Entity?.ScriptQuests()
                ?? Array.Empty<ET.OpenWC3.Game.JassGameNatives.QuestView>(),
            Scene.Entity?.ScriptDefeatConditions()
                ?? Array.Empty<ET.OpenWC3.Game.JassGameNatives.DefeatConditionView>(),
            War3UiViewport.DesignWidth, War3UiViewport.DesignHeight);
        _timedText.Update(Scene.Entity?.ScriptTimedTexts()
                ?? Array.Empty<ET.OpenWC3.Game.JassGameNatives.TimedTextView>(),
            War3UiViewport.DesignWidth, War3UiViewport.DesignHeight);

        _device.Begin(HudLayout.DesignWidth, HudLayout.DesignHeight, 1f, 1f, 0f, 0f);
        DrawConsoleBackdrop();
        _chat.Update(War3UiViewport.DesignWidth, War3UiViewport.DesignHeight, _device);
        _textTag.Update(_worldText, War3UiViewport.DesignWidth, War3UiViewport.DesignHeight);
        if (_textTag.Visible) _textTag.Render(_device);
        if ((_selectedUnit != null || _groundItemType != null) && _portrait.Visible)
            _device.DrawTexturedQuad(PortraitFrame.ModelArea(War3UiViewport.DesignHeight),
                _portraitTexture, System.Numerics.Vector4.One);
        if (_selectionBox is { } box)
            _device.DrawTexturedQuad(box, _device.WhiteTexture,
                new System.Numerics.Vector4(0.35f, 0.85f, 0.35f, 0.16f));
        EnsureTimeOfDay();
        if (_timeOfDayViewport.Entity is { Loaded: true } timeOfDayView)
            _device.DrawTexturedQuad(timeOfDayView.ModelArea,
                _timeOfDayTexture, System.Numerics.Vector4.One);
        _root.Render(_device);
        _device.End();
    }
}
