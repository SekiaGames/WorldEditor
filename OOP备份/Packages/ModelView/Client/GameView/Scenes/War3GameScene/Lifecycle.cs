using UnitFactory = ET.WorldEditor.Game.Legacy.UnitFactory;
using ET.WorldEditor.Game.Legacy;
using PathingData = ET.OpenWC3.War3Formats.PathingData;
using TerrainData = ET.OpenWC3.MapBrowser.TerrainData;
using MeleeRules = ET.OpenWC3.Game.MeleeRules;
using MapPlayerInfo = ET.OpenWC3.MapBrowser.MapPlayerInfo;
using MapForceInfo = ET.OpenWC3.MapBrowser.MapForceInfo;
using GameUiCommand = ET.OpenWC3.Game.GameUiCommand;
using GameUiCommandKind = ET.OpenWC3.Game.GameUiCommandKind;

using Godot;
using System;
using System.Collections.Generic;
using System.Threading.Tasks;

using ET.WorldEditor.Game.UI;
using ET.Fdf;
using ET.Client;
using Unity.Mathematics;
using NVector4 = System.Numerics.Vector4;
namespace ET.WorldEditor.Game;

[EnableClass]
public sealed partial class War3GameScene : ET.Client.ILoadingHost, ET.Client.IGameHudHost, ET.Client.ILauncherGameView, IWar3LoadingStageHost
{
    public ET.EntityRef<ET.Scene> ClientScene;


    private UIGameHudComponent GameHudUI => State.UI.UiGameHud;

    internal bool HudAlive => State.Visual.World.Entity is { NewHud: { } hud } && GodotObject.IsInstanceValid(hud.Node);

    private UILoadingComponent LoadingUI => State.UI.Loading;
    private Action _back;


    /// <summary>暂停只停模拟层与玩家镜头输入，脚本/界面照常存在。</summary>

    /// <summary>设置等对话框可见时暂停模拟（客户端 MenuPauseRequested，不改动手动暂停状态）。</summary>
    internal bool MenuPauseRequested => State.Visual.World.Entity?.NewHud?.AutoPauseRequested == true;

    /// <summary>模拟是否停步：手动暂停或设置类对话框可见。</summary>
    internal bool SimulationBlocked => State.Sim.Paused || MenuPauseRequested;


    private void ApplyFrameRateLimit(int fps) => Engine.MaxFps = GameUserSettings.NormalizeFrameRate(fps);

    private void ApplyRenderScale(float scale)
    {
        Viewport viewport = Node.GetViewport();
        if (viewport == null) return;
        viewport.Scaling3DScale = GameUserSettings.NormalizeRenderScale(scale);
    }

    /// <summary>-1 表示跟随客户端 melee 模板（TFT 500/150、RoC 750/200）。</summary>
    /// <summary>全局速度倍率：Sim 规则时间与昼夜推进共用，只应用一次。</summary>

    /// <summary>调试用：强制所有电脑座位用同一个种族（0 表示按默认随机）。</summary>


    /// <summary>0=简单 1=普通 2=困难：只影响波次间隔、编成厚度与后撤阈值。</summary>

    /// <summary>0 表示自动：w3i 里 controller 为玩家/电脑且有出生点的座位全部参战。</summary>

    /// <summary>大厅里的队伍划分（每项是一队玩家号）；为空时用地图 forces。</summary>

    private bool IsActivePlayer(int playerId) => State.Sim.Active.Contains(playerId);

    private string HudRaceName()
    {
        int race = 1;
        foreach (MapPlayerInfo player in State.Visual.World.Entity.Map.Entity.Players)
        {
            if (player.Id == State.Sim.ViewPlayer) { race = player.Race; break; }
        }
        return race switch { 2 => "Orc", 3 => "Undead", 4 => "NightElf", _ => "Human" };
    }

    private LoadingStage CurrentStage => _stateView.Entity?.Settings.Stage ?? LoadingStage.Begin;

    private static string StageName(LoadingStage stage) => War3LoadingStageLabels.Name(stage);

    // 阶段推进由 War3LoadingPipeline 统一驱动；本类只提供各阶段的具体实现。
    async Task<bool> IWar3LoadingStageHost.SetStage(LoadingStage stage)
    {
        State.Settings.Stage = stage;
        return true;
    }

    async Task<bool> IWar3LoadingStageHost.FailStage(LoadingStage stage)
    {
        State.Settings.FailedStage = StageName(stage);
        await Task.CompletedTask;
        return false;
    }

    async Task<bool> IWar3LoadingStageHost.LoadTerrain(MapSource map) => await LoadTerrain(map);
    async Task<bool> IWar3LoadingStageHost.LoadTextures(MapSource map) { await LoadTextures(map); return true; }
    async Task<bool> IWar3LoadingStageHost.LoadTerrainPresentation(MapSource map) { await LoadTerrainPresentation(map); return true; }
    async Task<bool> IWar3LoadingStageHost.LoadSceneResources() { await LoadSceneResources(); return true; }
    async Task<bool> IWar3LoadingStageHost.LoadWorldConfiguration(MapSource map) { await LoadWorldConfiguration(map); return true; }
    async Task<bool> IWar3LoadingStageHost.LoadPlacedUnits() { await LoadPlacedUnits(); return true; }
    async Task<bool> IWar3LoadingStageHost.LoadPresentationPreload() { await LoadPresentationPreload(); return true; }
    async Task<bool> IWar3LoadingStageHost.LoadPathing(MapSource map) { await LoadPathing(map); return true; }
    async Task<bool> IWar3LoadingStageHost.LoadSelection(MapSource map) { await LoadSelection(map); return true; }
    async Task<bool> IWar3LoadingStageHost.AttachBehaviours() { AttachBehaviours(); return true; }
    async Task<bool> IWar3LoadingStageHost.LoadScriptStage(LoadingStage stage) { await Loading(stage == LoadingStage.MapAot ? .73f : .76f, StageName(stage)); return true; }

    private void AttachBehaviours()
    {
        State.Visual.MusicPending = State.Settings.MusicEnabled;
    }

    // 阶段之间让出一帧, 该帧的 _Process/_PhysicsProcess 被 LoadingBlocked 挡住
    private async Task Loading(float progress, string stage)
    {
        LoadingUI?.Report(progress, stage);
        if (LoadingUI == null) return;
        await ToSignal(Node.GetTree(), SceneTree.SignalName.ProcessFrame);
    }

    private bool LoadingBlocked => LoadingUI != null && !LoadingUI.Finished;
    internal bool GameStartReady => State.Sim.GameStart;

    private void SendSimGate()
    {
        if (_exiting) return;
        if (!State.Sim.GameStart) return;
        bool canStep = !LoadingBlocked && !SimulationBlocked;
        if (State.Sim.SimGateSent == canStep) return;
        ET.Scene client = ClientScene.Entity;
        ET.Scene server = EtUnitWorld?.ServerScene.Entity;
        ET.ProcessInnerSender sender = client?.GetComponent<ET.ProcessInnerSender>();
        if (server == null || sender == null) return;
        ET.C2M_War3SimGate message = ET.C2M_War3SimGate.Create();
        message.CanStep = canStep;
        ET.War3ClientSend.Instance?.Send?.Invoke(sender,
            new ET.FiberInstanceId(server.Fiber.Id, server.InstanceId), message);
        State.Sim.SimGateSent = canStep;
    }

    private ET.EntityRef<ET.Client.War3SceneStateView> _stateView;

    public ET.Client.War3SceneStateView State
    {
        get
        {
            if (_stateView.Entity == null)
            {
                _stateView = ClientScene.Entity.AddComponent<ET.Client.War3SceneStateView>();
            }
            return _stateView.Entity;
        }
    }

    public void SetPlayerCount(int players) => State.Sim.ActivePlayers = players;

    public void SetViewPlayer(int player) => State.Sim.ViewPlayer = player;


    public Node3D Node { get; } = new();

    Godot.Node ET.Client.ILauncherGameView.Node => this.Node;

    private static bool IsInstanceValid(Godot.GodotObject obj) => Godot.GodotObject.IsInstanceValid(obj);

    private Godot.Viewport GetViewport() => Node.GetViewport();

    private void AddChild(Godot.Node child) => Node.AddChild(child);

    private void QueueFree() => Node.QueueFree();

    private bool Visible { get => Node.Visible; set => Node.Visible = value; }

    private Godot.SignalAwaiter ToSignal(Godot.GodotObject source, Godot.StringName signal) =>
        Node.ToSignal(source, signal);

    public string Name { get => Node.Name; set => Node.Name = value; }

    public War3GameScene()
    {
        Node.TreeEntered += OnSceneTreeEntered;
        Node.TreeExiting += OnSceneTreeExiting;
    }

    // 客户端在加载屏 dispose 之后才进第一帧，音乐与模拟都从那时开始
    private void StartPendingMusic()
    {
        if (!State.Visual.MusicPending || !State.Settings.MusicEnabled) return;
        State.Visual.MusicPending = false;
        int musicVersion = IsReignOfChaos ? 0 : 1;
        State.Visual.Audio.Entity.GetComponent<War3MusicPlayer>()?.Start(RaceMusicName(State.Sim.ViewPlayer), musicVersion);
    }

    public float MapOffsetX => State.Visual.World.Entity.Map.Entity.Terrain.OffsetX;
    public float MapOffsetY => State.Visual.World.Entity.Map.Entity.Terrain.OffsetY;

    private void ConfigureNewMinimap(MapSource map)
    {
        int cellsX = Mathf.Max(1, map.Terrain.Width - 1);
        int cellsY = Mathf.Max(1, map.Terrain.Height - 1);
        State.Visual.World.Entity.MapUiBounds = MinimapBounds(map, cellsX, cellsY);

        MinimapFrame minimap = State.Visual.World.Entity.NewHud.Minimap;
        minimap.SetMapTexture(State.Visual.World.Entity.MinimapBaseTexture == null ? null : new GodotUiTexture(State.Visual.World.Entity.MinimapBaseTexture),
            State.UI.Minimap.Entity.BaseUv);
        minimap.OnMinimapClick = world =>
            State.Visual.Camera.Focus(new Vector3(-world.X, State.Visual.Camera.Target.Y, world.Y));
        minimap.OnSignalPing = PingMinimap;
        minimap.AltHeld = () => Input.IsKeyPressed(Key.Alt);
        minimap.FilterChanged = (allyState, showCreeps, allyEnabled, creepEnabled, formationEnabled) =>
        {
            State.UI.MinimapFilter = (allyState, showCreeps, allyEnabled, creepEnabled, formationEnabled);
            State.UI.FormationMovementEnabled = formationEnabled;
            SendFormation(formationEnabled);
        };
        minimap.SetFilterState(State.UI.MinimapFilter.AllyState, State.UI.MinimapFilter.ShowCreeps,
            State.UI.MinimapFilter.AllyEnabled, State.UI.MinimapFilter.CreepEnabled, State.UI.FormationMovementEnabled);
        minimap.Update(State.Visual.World.Entity.MapUiBounds, Array.Empty<MinimapUnitView>(), State.Sim.ViewPlayer, State.Sim.ViewPlayer,
            FogTexture(), FogUvRect(), State.UI.Minimap.Entity.Pings, State.UI.Minimap.Entity.Icons, 0f);
    }

    private static NVector4 MinimapBounds(MapSource map, int cellsX, int cellsY)
    {
        float cell = MeleeRules.CellWidth;
        float width = cellsX * cell, height = cellsY * cell;
        var full = new NVector4(0f, 0f, width, height);
        int[] inset = map.PlayableInsets;
        if (inset == null || inset.Length < 4) return full;
        float minX = inset[0] * cell, maxX = width - inset[1] * cell;
        float minY = inset[2] * cell, maxY = height - inset[3] * cell;
        if (maxX - minX <= 0f || maxY - minY <= 0f) return full;
        return new NVector4(minX, minY, maxX, maxY);
    }

    private NVector4 FogUvRect()
    {
        if (State.Visual.Fog.Entity.Renderer.Entity == null) return new NVector4(0f, 0f, 1f, 1f);
        Vector4 uvp = State.Visual.Fog.Entity.Renderer.Entity.Uvp();
        Vector2 uvMax = State.Visual.Fog.Entity.Renderer.Entity.MinimapUvMax();
        float u0 = uvp.Z - State.Visual.World.Entity.MapUiBounds.X * uvp.X;
        float u1 = uvp.Z - State.Visual.World.Entity.MapUiBounds.Z * uvp.X;
        float v0 = uvMax.Y - (uvp.W + State.Visual.World.Entity.MapUiBounds.W * uvp.Y);
        float v1 = uvMax.Y - (uvp.W + State.Visual.World.Entity.MapUiBounds.Y * uvp.Y);
        return new NVector4(MathF.Min(u0, u1), MathF.Min(v0, v1),
            MathF.Abs(u1 - u0), MathF.Abs(v1 - v0));
    }

    private GodotUiTexture FogTexture()
    {
        if (State.Visual.Fog.Entity.Renderer.Entity == null || State.Visual.Fog.Entity.Renderer.Entity.MinimapTexture == null || State.Visual.Fog.Entity.Fog.Entity == null || State.Visual.Fog.Entity.Fog.Entity.MaskAllVisible) return null;
        return State.Visual.World.Entity.MinimapFogTexture ??= new GodotUiTexture(State.Visual.Fog.Entity.Renderer.Entity.MinimapTexture);
    }

    private void LogUnitSummary()
    {
        var byPlayer = new Dictionary<int, int>();
        int neutralPassive = 0;
        int neutralHostile = 0;
        int mines = 0;
        foreach (Unit unit in State.Sim.AllUnits)
        {
            if (unit.Gold > 0) mines++;
            if (unit.Player is >= 0 and <= 11 && IsActivePlayer(unit.Player))
            {
                byPlayer.TryGetValue(unit.Player, out int count);
                byPlayer[unit.Player] = count + 1;
            }
            else if (unit.Player == MeleeRules.PlayerNeutralPassive) neutralPassive++;
            else if (unit.Player == MeleeRules.PlayerNeutralHostile) neutralHostile++;
        }

        var parts = new List<string>();
        var ids = new List<int>(byPlayer.Keys);
        ids.Sort();
        foreach (int id in ids) parts.Add($"P{id}={byPlayer[id]}");

        Log.Info($"[INIT] 单位汇总 {(parts.Count > 0 ? string.Join(" ", parts) : "无玩家单位")}"
            + $" 中立被动={neutralPassive} 中立敌对={neutralHostile} 金矿/矿点={mines} 总计={State.Sim.AllUnits.Count}");
    }

    private bool IsReignOfChaos => false;



    private static float SunShadowStrength(double timeOfDay)
    {
        double hour = ((timeOfDay % 24) + 24) % 24;
        if (hour < 6 || hour >= 19) return 0f;
        if (hour < 9) return (float)((hour - 6) / 3);
        if (hour > 16) return (float)((19 - hour) / 3);
        return 1f;
    }

    private bool StatusBarVisible(Unit unit)
        => State.Visual.Fog.Entity.Fog.Entity == null || State.Visual.Fog.Entity.Fog.Entity.IsVisible(unit.Position.X, unit.Position.Z);

    private float StatusBarHeightAt(float worldX, float worldZ)
        => State.Visual.World.Entity.Map.Entity == null ? 0f : MapWorldBuilder.SurfaceHeightAt(State.Visual.World.Entity.Map.Entity.Terrain, worldX, worldZ);

    private bool StatusBarEnemy(Unit unit)
        => unit.Player != State.Sim.ViewPlayer
            && unit.Player != MeleeRules.PlayerNeutralPassive
            && !AreAllied(unit.Player, State.Sim.ViewPlayer);


    private void Back()
    {
        State.Settings.UserSettings?.Save();
        State.Visual.Audio.Entity.GetComponent<War3MusicPlayer>()?.Stop();
        Input.MouseMode = Input.MouseModeEnum.Visible;
        ClientScene.Entity.HideGameHud();
        State.UI.UiGameHud = default;
        if (State.Visual.World.Entity is { } world)
        {
            world.NewHud = null;
            world.Hud = null;
        }
        QueueFree();
        ReturnToMapList();
    }

    private void ReturnToMapList()
    {
        ClientScene.Entity.FogUniforms().Reset();
        _back?.Invoke();
    }
}
