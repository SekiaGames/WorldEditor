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
public sealed partial class War3GameScene : ET.Client.ILoadingHost, ET.Client.IGameHudHost, ET.Client.ILauncherGameView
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

    /// <summary>一昼夜多少秒。原版是 8 分钟，可用 --day-seconds 覆盖。</summary>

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

    public void Setup(string gmapPath, Action back)
    {
        _back = back;
        _ = RunSetupAsync(gmapPath);
    }

    // 加载完成（加载屏淡出前）触发, 之后的镜头预设与调试入口都挂在这里
    public event Action Loaded;

    private const float AbortHoldSeconds = 2.5f;


    private void EnsureSceneViews()
    {
        if (State.Visual.World.Entity == null) State.Visual.World = ClientScene.Entity.AddComponent<ET.Client.War3WorldView>();
        if (State.Visual.Audio.Entity == null) State.Visual.Audio = ClientScene.Entity.AddComponent<ET.Client.War3AudioView>();
        if (State.Visual.Fog.Entity == null) State.Visual.Fog = ClientScene.Entity.AddComponent<ET.Client.War3FogView>();
        if (State.UI.BuildQuery.Entity == null) State.UI.BuildQuery = ClientScene.Entity.AddComponent<ET.Client.BuildQueryView>();
        if (State.UI.ScriptPanels.Entity == null) State.UI.ScriptPanels = ClientScene.Entity.AddComponent<ET.Client.ScriptPanelsView>();
        if (State.UI.CommandCardSync.Entity == null) State.UI.CommandCardSync = ClientScene.Entity.AddComponent<ET.Client.CommandCardSyncView>();
        if (State.UI.Minimap.Entity == null) State.UI.Minimap = ClientScene.Entity.AddComponent<ET.Client.MinimapView>();
        if (State.Visual.Billboards.Entity == null) State.Visual.Billboards = ClientScene.Entity.AddComponent<ET.Client.BillboardBonesView>();
        if (State.Visual.SelectionCircles.Entity == null) State.Visual.SelectionCircles = ClientScene.Entity.AddComponent<ET.Client.SelectionCircleComponent, Node3D>(Node);
        if (State.Visual.UnitShadows.Entity == null) State.Visual.UnitShadows = ClientScene.Entity.AddComponent<ET.WorldEditor.Game.UnitShadowView, Node3D>(Node);
        if (State.UI.PlacementOverlay.Entity == null) State.UI.PlacementOverlay = ClientScene.Entity.AddComponent<ET.WorldEditor.Game.BuildPlacementOverlayView, Node3D>(Node);
        if (State.Visual.CommandMarkers.Entity == null) State.Visual.CommandMarkers = ClientScene.Entity.AddComponent<ET.WorldEditor.Game.CommandMarkerView, Node3D>(Node);
        if (State.UI.BattleOverlay.Entity == null) State.UI.BattleOverlay = ClientScene.Entity.AddComponent<ET.WorldEditor.Game.BattleOverlayView, Node3D>(Node);
        if (State.Visual.FloatingTexts.Entity == null) State.Visual.FloatingTexts = ClientScene.Entity.AddComponent<ET.WorldEditor.Game.FloatingTextsView>();
        if (State.Visual.Lightning.Entity == null) State.Visual.Lightning = ClientScene.Entity.AddComponent<ET.WorldEditor.Game.LightningView>();
        if (State.Visual.RallyFlags.Entity == null) State.Visual.RallyFlags = ClientScene.Entity.AddComponent<ET.WorldEditor.Game.RallyPointView>();
        State.Visual.SceneNode ??= Node;
        if (State.Visual.CameraFollow.Entity == null) State.Visual.CameraFollow = ClientScene.Entity.AddComponent<ET.WorldEditor.Game.CameraFollowView>();
        if (_presentation.Entity == null) _presentation = ClientScene.Entity.AddComponent<ET.Client.War3PresentationView>();
        if (State.UI.Economy.Entity == null) State.UI.Economy = ClientScene.Entity.AddComponent<ET.Client.War3EconomyView>();
        if (_presentation.Entity.GroundItemView.Entity == null)
            _presentation.Entity.GroundItemView = ClientScene.Entity.AddComponent<ET.WorldEditor.Game.GroundItemView>();
    }

    private async Task RunSetupAsync(string gmapPath)
    {
        EnsureSceneViews();
        State.Visual.World.Entity.GmapPath = gmapPath;
        State.Visual.World.Entity.Map = State.Visual.World.Entity.AddChild<ET.WorldEditor.Game.MapSource>();
        State.Visual.World.Entity.Map.Entity.Load(gmapPath);
        if (!State.Visual.World.Entity.Map.Entity.Loaded)
        {
            ReturnToMapList();
            return;
        }

        Visible = false;
        ET.Client.LoadingHost.Current = this;
        State.UI.Loading = await ClientScene.Entity.ShowLoadingAsync();
        await ToSignal(Node.GetTree(), SceneTree.SignalName.ProcessFrame);

        if (!await SetupSteps(State.Visual.World.Entity.Map.Entity))
        {
            LoadingUI?.Fail(State.Settings.FailedStage);
            await ToSignal(Node.GetTree().CreateTimer(AbortHoldSeconds), SceneTreeTimer.SignalName.Timeout);
            FinishLoadingUI();
            Visible = true;
            ReturnToMapList();
            return;
        }

        FinishLoadingUI();
        Visible = true;
        State.UI.Cursor = ET.WorldEditor.Game.War3CursorControllerSystem.TryCreate(ClientScene.Entity, State, Node, HudRaceName());
        Loaded?.Invoke();
    }

    private void FinishLoadingUI()
    {
        LoadingUI?.Finish();
        ClientScene.Entity.HideLoading();
        State.UI.Loading = default;
    }

    ET.Client.IUILoadingView ET.Client.ILoadingHost.CreateView()
    {
        return new War3LoadingScreenRenderer(State.Visual.World.Entity.Map.Entity, State.Sim.SelectedRace);
    }

    void ET.Client.IGameHudHost.SendChat(string text, bool alliesOnly) => SendPlayerChat(text, alliesOnly);

    void ET.Client.IGameHudHost.SaveSettings() => State.Settings.UserSettings?.Save();

    void ET.Client.IGameHudHost.ExitToMenu() => Back();

    void ET.Client.IGameHudHost.SelectDialogButton(int dialogId, int buttonId)
    {
        State.SendGameCommand(new GameUiCommand(GameUiCommandKind.DialogButton,
            $"{dialogId}:{buttonId}"));
    }

    void ET.Client.IGameHudHost.HandleItemDragReleased(int fromSlot, int toSlot,
        System.Numerics.Vector2 uiPosition) => HandleInventoryDragReleased(fromSlot, toSlot, uiPosition);

    private void AddChatLine(string line) => ET.Client.UIGameHudHelperSystem.AddChatLine(State.UI.UiGameHud, line);

    private bool ChatInputActive => ET.Client.UIGameHudHelperSystem.ChatInputActive(State.UI.UiGameHud);

    private void BeginChatInput(bool alliesOnly) => ET.Client.UIGameHudHelperSystem.BeginChatInput(State.UI.UiGameHud, alliesOnly);

    private void CancelChatInput() => ET.Client.UIGameHudHelperSystem.CancelChatInput(State.UI.UiGameHud);

    ET.Client.IUIGameHudView ET.Client.IGameHudHost.CreateView()
    {
        GameHudScreen screen = new() { GameplayConfig = GameplayConfig(), Scene = ClientScene };
        screen.Load(HudRaceName(), sample: false, State.Settings.UserSettings, State.Sim.Misc);
        return screen;
    }


    private LoadingStage CurrentStage => _stateView.Entity?.Settings.Stage ?? LoadingStage.Begin;

    private static string StageName(LoadingStage stage) => stage switch
    {
        LoadingStage.Begin => "初始化",
        LoadingStage.Terrain => "解析地形与地图配置",
        LoadingStage.Textures => "载入地形纹理",
        LoadingStage.TerrainPresentation => "建立地形、水面与光照",
        LoadingStage.SceneResources => "载入模型与场景资源",
        LoadingStage.WorldConfiguration => "合并地图物编与界面配置",
        LoadingStage.PlacedUnits => "创建地图预摆单位",
        LoadingStage.MapAot => "正在准备地图脚本…",
        LoadingStage.MapScript => "执行地图脚本与触发器",
        LoadingStage.PresentationPreload => "预热单位、头像、特效与弹道模型",
        LoadingStage.Pathing => "构建寻路与碰撞网格",
        LoadingStage.Selection => "初始化镜头与游戏界面",
        LoadingStage.Behaviours => "挂载行为组件",
        _ => "进入游戏",
    };

    // 阶段之间让出一帧, 该帧的 _Process/_PhysicsProcess 被 LoadingBlocked 挡住
    private async Task<bool> SetupSteps(MapSource map)
    {
        LoadingStage progress = LoadingStage.Begin;
        while (progress != LoadingStage.Complete)
        {
            LoadingStage stage = progress;
            State.Settings.Stage = stage;
            try
            {
                if (!await RunStage(stage, map))
                {
                    State.Settings.FailedStage = StageName(stage);
                    return false;
                }
            }
            catch (Exception error) when (stage >= LoadingStage.SceneResources && stage <= LoadingStage.Selection)
            {
                Log.Warning($"[INIT] {StageName(stage)} 失败，已跳过: {error.StackTrace}");
            }
            catch (Exception error)
            {
                Log.Error($"[INIT] {StageName(stage)} 失败，中止加载: {error}");
                State.Settings.FailedStage = StageName(stage);
                return false;
            }

            progress++;
        }
        State.Settings.Stage = LoadingStage.Complete;
        return true;
    }

    private async Task<bool> RunStage(LoadingStage stage, MapSource map)
    {
        switch (stage)
        {
            case LoadingStage.Terrain: return await LoadTerrain(map);
            case LoadingStage.Textures: await LoadTextures(map); break;
            case LoadingStage.TerrainPresentation: await LoadTerrainPresentation(map); break;
            case LoadingStage.SceneResources: await LoadSceneResources(); break;
            case LoadingStage.WorldConfiguration: await LoadWorldConfiguration(map); break;
            case LoadingStage.PlacedUnits: await LoadPlacedUnits(); break;
            case LoadingStage.MapAot:
            case LoadingStage.MapScript:
                await Loading(stage == LoadingStage.MapAot ? .73f : .76f, StageName(stage));
                break;
            case LoadingStage.PresentationPreload: await LoadPresentationPreload(); break;
            case LoadingStage.Pathing: await LoadPathing(map); break;
            case LoadingStage.Selection: await LoadSelection(map); break;
            case LoadingStage.Behaviours: AttachBehaviours(); break;
        }
        return true;
    }

    private async Task<bool> LoadTerrain(MapSource map)
    {
        if (!map.LoadTerrainAndObjects())
        {
            return false;
        }

        ResolveStartingPlayerRaces();
        ResolveActivePlayers();

        (int templateGold, int templateLumber) = MeleeRules.StartingResources(IsReignOfChaos);
        int gold = State.Sim.StartGold >= 0 ? State.Sim.StartGold : templateGold;
        int lumber = State.Sim.StartLumber >= 0 ? State.Sim.StartLumber : templateLumber;
        foreach (int id in State.Sim.Active)
        {
            State.Sim.StartResources[id] = (gold, lumber);
            Slot(id).Ai = false;
        }

        await Loading(.10f, StageName(LoadingStage.Terrain));
        return true;
    }

    private async Task LoadTextures(MapSource map)
    {
        State.Visual.TerrainBuilder = new MapWorldBuilder(ClientScene.Entity.AddComponent<War3DoodadShadowView>(), ClientScene);
        FogSettings fog = FogSettings.FromW3i(map.Info);
        State.Visual.FogConfig = fog;
        ClientScene.Entity.FogUniforms().Reset();
        Log.Info($"[FOG] 地图距离雾 {fog.Describe()}");
        Node3D worldRoot = State.Visual.TerrainBuilder.Build(ref map.Terrain, map.Doodads,
            War3WaterConfig.MapBaseColor(map.Info), fog);
        Node.AddChild(worldRoot);
        State.Visual.World.Entity.Root = worldRoot;
        TerrainShadowMap shadows = State.Visual.World.Entity.AddChild<TerrainShadowMap>();
        shadows.Awake(map.Terrain, State.Visual.TerrainBuilder.TerrainMaterial, State.Visual.TerrainBuilder.TreeShadows,
            State.Visual.TerrainBuilder.CliffMaterial);
        State.Visual.World.Entity.TerrainShadows = shadows;

        War3ClientTerrainHeight height = ClientScene.Entity.AddComponent<War3ClientTerrainHeight, EntityRef<War3WorldView>, EntityRef<WalkableSurfaceProbe>>(State.Visual.World, State.Visual.TerrainBuilder.Walkable);
        State.Visual.Weather = ClientScene.Entity.AddChild<WeatherSystem>();
        State.Visual.Weather.Entity.Initialize(Node, map.Info, height, fog);

        await Loading(.22f, StageName(LoadingStage.Textures));
    }

    private async Task LoadTerrainPresentation(MapSource map)
    {
        SceneLighting lighting = ClientScene.Entity.AddChild<SceneLighting>();
        lighting.Initialize(SceneLightingMath.ResolveTileset(
            map.Info?.LightEnvTileset ?? (char)0, map.Terrain.Tileset), State.Visual.TodHours);
        State.Visual.SceneLighting = lighting;
        State.Visual.SceneLightingHour = State.Visual.TodHours;
        SceneLightRig.Apply(State.Visual.World.Entity.Root, lighting.Terrain, lighting.Units);
        Log.Info($"[INIT] 昼夜光照 {SceneLightingMath.Describe(lighting.Terrain)}");

        State.Visual.World.Entity.SkyBackground = SkyBackgroundSystem.TryCreate(ClientScene.Entity, Node, map.SkyboxType);

        await Loading(.34f, StageName(LoadingStage.TerrainPresentation));
    }

    private async Task LoadSceneResources()
    {
        War3SoundTables.Load();
        Log.Info($"[INIT] 技能表 {TechTree.Source?.Abilities.Count ?? 0} 条");

        await Loading(.45f, StageName(LoadingStage.SceneResources));
    }

    private async Task LoadWorldConfiguration(MapSource map)
    {
        State.Sim.Trees = State.Visual.TerrainBuilder.Trees;

        await Loading(.56f, StageName(LoadingStage.WorldConfiguration));
    }

    private async Task LoadPlacedUnits()
    {
        LoadSimUnits();
        await Loading(.66f, StageName(LoadingStage.PlacedUnits));
    }

    private void LoadSimUnits()
    {
        ET.Scene serverScene = EtUnitWorld?.ServerScene.Entity;
        ET.Client.War3ClientCameraHost.Sink = HandleServerCameraOp;
        if (ClientScene.Entity.GetComponent<ET.Client.War3SelectionBridge>() == null)
            ClientScene.Entity.AddComponent<ET.Client.War3SelectionBridge, War3GameScene>(this);
        Item.ToWorldPoint = point => ToWorld(point.X, point.Y);
        Item.ToMapPoint = world => { Vector2 map = ToMap(world); return new ET.OpenWC3.Vec2(map.X, map.Y); };
        Item.OwnerResolver = id => PresentationById(id);
        ET.OpenWC3.TerrainGrid terrain = BuildSimTerrain();
        State.Visual.World.Entity.ClientTerrain = terrain;
        if (serverScene != null)
        {
            ET.War3ServerSimState simState = ET.War3ServerSimStateOf.Of(serverScene);
            simState.OffsetX = State.Visual.World.Entity.Map.Entity?.Terrain.Corners != null ? State.Visual.World.Entity.Map.Entity.Terrain.OffsetX : terrain.OriginX;
            simState.OffsetY = State.Visual.World.Entity.Map.Entity?.Terrain.Corners != null ? State.Visual.World.Entity.Map.Entity.Terrain.OffsetY : terrain.OriginY;
            if (State.Visual.World.Entity.Map.Entity != null) simState.HeightSource = State.Visual.World.Entity.Map.Entity.Terrain;
        }
        Unit.ViewerPlayer = State.Sim.ViewPlayer;
        if (!string.IsNullOrEmpty(State.Visual.World.Entity.GmapPath) && System.IO.File.Exists(State.Visual.World.Entity.GmapPath))
            TechTree.Source = ET.OpenWC3.Game.War3ObjectData.Load(GameDataSource());
        IllusionPresentation.AllianceQuery = (a, b) => AreAllied(a, b);

        ET.Scene clientScene = ClientScene.Entity;
        if (State.Visual.World.Entity is { } worldPath) worldPath.PathQuery = default;
        if (State.Visual.World.Entity.ClientTerrain != null && clientScene != null)
        {
            var pathfinding = State.Visual.World.Entity.AddChild<SimWar3Pathfinding, ET.OpenWC3.TerrainGrid, float, float>(terrain,
                State.Visual.World.Entity.Map.Entity?.Terrain.Corners != null ? State.Visual.World.Entity.Map.Entity.Terrain.OffsetX : terrain.OriginX,
                State.Visual.World.Entity.Map.Entity?.Terrain.Corners != null ? State.Visual.World.Entity.Map.Entity.Terrain.OffsetY : terrain.OriginY);
            State.Visual.World.Entity.PathQuery = pathfinding;
        }
        if (State.Visual.AudioPort.Entity == null)
        {
            AudioPortBridge audioPort = State.AddComponent<AudioPortBridge>();
            audioPort.Host = Node;
            audioPort.Terrain = State.Visual.World.Entity.Map.Entity?.Terrain;
            audioPort.StackedSounds = State.Visual.Audio.Entity.Ambience;
            State.Visual.AudioPort = audioPort;
        }
        if (State.Visual.CameraPort.Entity == null)
        {
            SceneCameraPort cameraPort = State.AddComponent<SceneCameraPort>();
            cameraPort.Terrain = State.Visual.World.Entity.Map.Entity?.Terrain;
            State.Visual.CameraPort = cameraPort;
        }

        Item.MirrorAvailable = false;
        Item.Views.Clear();
        SendGameStart();
    }

    private void SendGameStart()
    {
        ET.War3UnitWorldComponent world = EtUnitWorld;
        ET.Scene client = ClientScene.Entity;
        ET.Scene server = world?.ServerScene.Entity;
        ET.ProcessInnerSender sender = client?.GetComponent<ET.ProcessInnerSender>();
        if (world == null || server == null || sender == null) return;

        ET.C2M_War3GameStart message = ET.C2M_War3GameStart.Create();
        message.ViewPlayer = State.Sim.ViewPlayer;
        message.SeatCount = _players.Length;
        message.LobbyTeamsOverridden = State.Sim.Teams.Count > 0;
        for (int id = 0; id < 24; id++) message.Teams.Add(-1);
        for (int index = 0; index < State.Sim.Teams.Count; index++)
            foreach (int id in State.Sim.Teams[index])
                if (id >= 0 && id < 24) message.Teams[id] = index;
        foreach (int id in State.Sim.Active) message.Active.Add(id);
        foreach (int id in State.Sim.AlliedVictory) message.AlliedVictory.Add(id);
        for (int id = 0; id < 24; id++)
            message.PlayerNames.Add(State.Sim.PlayerNames.GetValueOrDefault(id) ?? "");
        foreach (KeyValuePair<int, (int Gold, int Lumber)> entry in State.Sim.StartResources)
        {
            message.StartResources.Add(entry.Key);
            message.StartResources.Add(entry.Value.Gold);
            message.StartResources.Add(entry.Value.Lumber);
        }
        message.GmapPath = State.Visual.World.Entity.GmapPath;
        message.FogEnabled = State.Settings.FogEnabled;
        message.FormationMovementEnabled = State.UI.FormationMovementEnabled;
        ET.War3ClientSend.Instance?.Send?.Invoke(sender, new ET.FiberInstanceId(server.Fiber.Id, server.InstanceId), message);
    }

    internal void HandleGameStartInfo(ET.M2C_War3GameStartInfo message)
    {
        for (int index = 0; index < message.CameraPlayers.Count; index++)
            State.Sim.StartFocus[message.CameraPlayers[index]] =
                ToWorld(message.CameraX[index], message.CameraY[index]);
        if (State.Visual.Camera != null) FocusStartPosition();
        State.Sim.GameStart = true;
        foreach (int creationNumber in message.BlightedTrees)
            FindDestructable(creationNumber)?.SetBlighted(true);
        Log.Info($"[SIM] 开局 units={message.Spawned} starts={message.Starts} 清野={message.Cleared} 枯化={message.BlightedTrees.Count}");
    }


    private ET.OpenWC3.TerrainGrid BuildSimTerrain(bool includeDoodads = true)
    {
        if (State.Visual.World.Entity.Map.Entity?.Pathing == null || State.Visual.World.Entity.Map.Entity?.Terrain.Corners == null)
        {
            var flat = new ET.OpenWC3.TerrainGrid(640, 640, -10240f, -10240f);
            flat.FillDefault();
            return flat;
        }

        PathingData pathing = State.Visual.World.Entity.Map.Entity.Pathing!.Value;
        TerrainData terrain = State.Visual.World.Entity.Map.Entity.Terrain;
        var grid = new ET.OpenWC3.TerrainGrid(pathing.Width, pathing.Height,
            terrain.OffsetX, terrain.OffsetY);
        grid.FillDefault();
        for (int y = 0; y < pathing.Height; y++)
        for (int x = 0; x < pathing.Width; x++)
        {
            byte cell = pathing.Cells[y * pathing.Width + x];
            var flags = ET.OpenWC3.PathingFlags.Walkable
                | ET.OpenWC3.PathingFlags.Flyable
                | ET.OpenWC3.PathingFlags.Buildable;
            if ((cell & 0x02) != 0) flags = (flags & ~ET.OpenWC3.PathingFlags.Walkable)
                | ET.OpenWC3.PathingFlags.Unwalkable;
            if ((cell & 0x04) != 0) flags = (flags & ~ET.OpenWC3.PathingFlags.Flyable)
                | ET.OpenWC3.PathingFlags.Unflyable;
            if ((cell & 0x08) != 0) flags &= ~ET.OpenWC3.PathingFlags.Buildable;
            if ((cell & 0x20) != 0) flags |= ET.OpenWC3.PathingFlags.Blighted;
            if ((cell & 0x80) != 0) flags |= ET.OpenWC3.PathingFlags.Unamphibious;

            int tx = Math.Clamp(x / 4, 0, terrain.Width - 1);
            int ty = Math.Clamp(y / 4, 0, terrain.Height - 1);
            TerrainData.Corner corner = terrain.Corners[ty * terrain.Width + tx];
            bool hasWater = corner.HasWater;
            bool water = hasWater && (cell & 0x40) == 0;
            if (water) flags |= ET.OpenWC3.PathingFlags.Water;
            else flags |= ET.OpenWC3.PathingFlags.Land;

            float mapX = terrain.OffsetX + (x + 0.5f) * grid.CellSize;
            float mapY = terrain.OffsetY + (y + 0.5f) * grid.CellSize;
            Vector3 world = ToWorld(mapX, mapY);
            float height = corner.HasWater
                ? State.Visual.TerrainBuilder.WaterHeightAt(terrain, world.X, world.Z)
                : MapWorldBuilder.HeightAt(terrain, world.X, world.Z);

            var terrainFlags = ET.OpenWC3.TerrainCellFlags.None;
            if (hasWater) terrainFlags |= ET.OpenWC3.TerrainCellFlags.Water;
            if (corner.Ramp) terrainFlags |= ET.OpenWC3.TerrainCellFlags.Ramp;
            grid.SetTerrain(x, y, terrainFlags);
            grid.SetTerrainData(x, y, corner.GroundTexture, corner.VariationIndex);
            grid.SetHeight(x, y, height);
            grid.SetCell(x, y, flags);
            grid.SetAuthoredWpmCell(x, y, cell);
        }
        if (includeDoodads && State.Visual.World.Entity.Map.Entity.Doodads != null)
        {
            foreach (ET.OpenWC3.War3Formats.PathingOverlay overlay in ET.War3DoodadPathingDefsSystem.GetOrAdd(ClientScene.Entity).FromMap(State.Visual.World.Entity.Map.Entity.Doodads))
            {
                if (overlay?.Texture?.Cells == null) continue;
                int handle = grid.AddPathingOverlay(overlay);
                if (handle != 0 && overlay.SourceCreationNumber >= 0)
                {
                    _simDoodadPathingHandles[overlay.SourceCreationNumber] = handle;
                    State.Visual.DoodadRadius[overlay.SourceCreationNumber] = overlay.Texture.Width * 16f;
                }
            }
        }
        return grid;
    }

    private Vector2 SimStartMap()
    {
        MapPlayerInfo? player = null;
        if (State.Visual.World.Entity.Map.Entity?.Info != null)
        {
            foreach (MapPlayerInfo entry in State.Visual.World.Entity.Map.Entity.Info.Value.Players)
            {
                if (entry.Id != State.Sim.ViewPlayer) continue;
                player = entry;
                break;
            }
            if (player == null && State.Visual.World.Entity.Map.Entity.Info.Value.Players.Count > 0)
                player = State.Visual.World.Entity.Map.Entity.Info.Value.Players[0];
        }
        return new Vector2(player?.StartX ?? 0f, player?.StartY ?? 0f);
    }

    private void NotifyTrainedPresentation(int trainedId, Unit unit)
    {
        if (unit == null) return;
        ApplyPendingRally(trainedId, unit);
        if (!State.UI.Economy.Entity.PendingTrained.Remove(trainedId)) return;
        float duration = unit.Player == State.Sim.ViewPlayer ? State.Visual.Audio.Entity.AckSounds.Entity?.PlayReady(unit) ?? 0f : 0f;
        if (ReferenceEquals(unit, PrimarySelection())) State.Visual.World.Entity.NewHud?.PlayPortraitTalk(unit, duration);
    }

    private static void ApplyInitialIdle(Unit unit)
    {
        if (unit?.View == null) return;
        bool sleeping = unit.Type?.CanSleep == true && unit.Player == MeleeRules.PlayerNeutralHostile;
        unit.View.Play(sleeping ? "Sleep" : "Stand");
    }

    private void SyncSimCargo(Unit unit)
    {
        ET.War3UnitVitalsComponent vitals = unit.EtVitals.Entity;
        if (vitals == null) return;
        foreach (int passengerId in vitals.CargoPassengers)
        {
            Unit passenger = PresentationById(passengerId);
            if (passenger == null || passenger == unit) continue;
            unit.Cargo.Add(passenger);
            passenger.CargoHolder = unit;
        }
    }

    private void SyncSimPresentation(Unit unit, int id)
    {
        if (EtUnitWorld?.TryGetClientPosition(id, out float3 etPosition) == true)
        {
            unit.EtPosition = new Vector3(etPosition.x, etPosition.y, etPosition.z);
            if (PathPlaybackOf(id) == null)
                unit.Position = unit.EtPosition;
        }
        BindEtMirror(unit, id);
        ET.War3UnitVitalsComponent etVitals = unit.EtVitals.Entity;
        unit.WispMountedOnTree = etVitals != null && etVitals.WispMountedOnTree;
        unit.ApplyAnimationProperties(etVitals?.AnimationProperties);
        if (etVitals != null && etVitals.BuildSeconds > 0f && unit.IsUnderConstruction && unit.BuildTotal <= 0f)
            unit.BuildTotal = etVitals.BuildSeconds;
        SyncSimCargo(unit);
        SyncSimAutoCastFlag(unit);
        SyncSimRally(unit);
        SyncSimUnitType(unit);
    }

    // 农民→民兵、德鲁伊变形、钻地这类形态切换是 Sim 侧原地换 TypeId(UnitFactory.Transform)，
    // 不会产生新的 Unit，所以表现层必须自己发现类型变化并重建模型，否则单位永远停留在旧形态。

    private void SyncSimUnitType(Unit unit)
    {
        ET.War3UnitVitalsComponent vitals = unit?.EtVitals.Entity;
        string live = vitals?.PresentationTypeId;
        if (unit == null || string.IsNullOrEmpty(live)
            || string.Equals(unit.Type?.Id, live, StringComparison.OrdinalIgnoreCase)) return;
        War3UnitType type = UnitFactory.Get(live);
        if (type == null)
        {
            if (State.Settings.MissedMorphTypes.Add(live)) Log.Warning($"[MORPH] 缺单位数据 {live}");
            return;
        }
        bool selected = State.UI.Selected.Contains(unit);
        unit.Type = type;
        unit.SelectionPriority = type.SelectionPriority;
        unit.IsBuilding = type.IsBuilding;
        unit.IsHero = type.IsHero;
        unit.Strength = type.Strength;
        unit.Agility = type.Agility;
        unit.Intelligence = type.Intelligence;
        unit.MaxHp = vitals.MaxHp > 0f ? vitals.MaxHp : type.Hp;
        unit.Hp = Mathf.Clamp(vitals.Hp, 0f, unit.MaxHp);
        unit.MaxMana = Mathf.Max(0f, vitals.MaxMana);
        unit.Mana = Mathf.Clamp(vitals.Mana, 0f, unit.MaxMana);
        DropMorphTransitions(unit);
        OnUnitMorphed(unit, false);
        if (!selected) return;
        RefreshSelection();
        RefreshHud();
        UpdateCommandCard();
    }


    private void OnEtTrained(int trainedId, Unit producer)
    {
        State.UI.Economy.Entity.PendingTrained.Add(trainedId);
        if (producer == null) return;
        if (producer.RallyTarget is { Gold: > 0 } rallyTarget)
            State.UI.Economy.Entity.PendingRally[trainedId] = (rallyTarget, null);
        else if (producer.RallyTree is { } rallyTree)
            State.UI.Economy.Entity.PendingRally[trainedId] = (null, rallyTree);
    }

    private void OnSimUnitDied(Unit unit)
    {
        if (unit == null) return;
        Log.Info($"[SIM] died {unit.Type?.Id} player={unit.Player} pos=({unit.Position.X:0},{unit.Position.Z:0})");
        unit.DeathElapsed = 0f;
        unit.IsCorpse = false;
        unit.IsBone = false;
        unit.DeathPresentationGone = false;
        unit.View?.Play("Death");
        OnUnitDied(unit);
    }

    private void RemoveSimPresentation(Unit unit)
    {
        if (unit == null) return;
        DropFromSelection(unit);
        State.Sim.AllUnits.Remove(unit);
        unit.View?.Destroy();
        RefreshSelection();
        RefreshHud();
        UpdateCommandCard();
    }

    private void FrameSimPresentation()
    {
        foreach (Unit carried in State.Sim.AllUnits)
        {
            carried.Cargo.Clear();
            carried.CargoHolder = null;
        }
        ET.UnitComponent etUnits = ClientScene.Entity?.GetComponent<ET.UnitComponent>();
        if (etUnits == null) return;
        foreach (ET.Entity child in etUnits.Children.Values)
        {
            if (child is not ET.Unit etUnit) continue;
            int id = (int)etUnit.Id;
            Unit unit = PresentationById(id);
            if (unit == null) continue;
            SyncSimPresentation(unit, id);
            if (unit.EtVitals.Entity != null) unit.PresentationAlive = unit.EtVitals.Entity.Alive;
        }
        AdvanceUnitPaths();
    }

    private War3UnitPathPlayback PathPlaybackOf(int id)
    {
        ET.Client.War3UnitPathComponent paths = ClientScene.Entity?.GetComponent<ET.Client.War3UnitPathComponent>();
        return paths != null && paths.Active.TryGetValue(id, out EntityRef<ET.Client.War3UnitPathPlayback> playback) ? playback.Entity : null;
    }

    private async Task LoadPresentationPreload()
    {
        if (System.Environment.GetEnvironmentVariable("OPENWC3_PRELOAD_MODELS") != "0")
            PreloadPresentationResources();

        await Loading(.86f, StageName(LoadingStage.PresentationPreload));
    }

    private async Task LoadPathing(MapSource map)
    {
        FogViewBridge bridge = State.Visual.Fog.Entity.AddChild<FogViewBridge>();
        bridge.Initialize(State.Visual.World.Entity.ClientTerrain, map.Terrain.OffsetX,
            map.Terrain.OffsetY, State.Sim.ViewPlayer);
        bridge.ObserverTeam = State.Sim.ViewPlayer;
        bridge.MaskedAreasPartiallyVisible = map.Info?.MaskedAreasPartiallyVisible ?? false;
        bridge.FogEnabled = State.Settings.FogEnabled;
        bridge.FogMaskEnabled = State.Settings.FogEnabled;
        bridge.MaskAllVisible = !State.Settings.FogEnabled;
        State.Visual.Fog.Entity.Fog = bridge;
        FogOfWarRenderer fogRenderer = State.Visual.Fog.Entity.AddComponent<FogOfWarRenderer>();
        fogRenderer.Init(State.Visual.Fog.Entity.Fog.Entity);
        bool pathReady = State.Visual.World.Entity.PathQuery.Entity?.Ready == true;
        Log.Info($"[INIT] 寻路 {(map.Pathing == null ? "缺 wpm" : $"{map.Pathing.Value.Width}x{map.Pathing.Value.Height}")}"
            + $"，网格就绪 {pathReady}，树 {State.Sim.Trees.Count} 棵");

        await Loading(.93f, StageName(LoadingStage.Pathing));
    }


    private async Task LoadSelection(MapSource map)
    {
        State.Settings.UserSettings ??= GameUserSettings.Load();
        State.Visual.CameraDistanceScale = War3Camera.ClampScale(State.Settings.UserSettings.CameraDistanceScale);
        State.Settings.CameraPanSensitivity = War3Camera.ClampScale(State.Settings.UserSettings.PanSensitivity);
        ApplyFrameRateLimit(State.Settings.UserSettings.FrameRateLimit);
        ApplyRenderScale(State.Settings.UserSettings.RenderScale);
        ET.Fdf.UiFontScale.Set(State.Settings.UserSettings.UiFontScale);

        State.Visual.Camera = new War3Camera(State, Node, CameraTargetHeightAt, map);
        State.Visual.Camera.SetPlayerDistanceScale(CameraDistanceScale());
        State.Visual.CameraComponent = State.AddComponent<War3CameraComponent>();
        State.UI.Picking = State.AddComponent<War3PickingComponent>();
        State.UI.WorldInteraction = State.AddComponent<War3WorldInteractionComponent>();
        State.UI.InputComponent = State.AddComponent<War3InputComponent>();
        SetCameraBounds();
        FocusStartPosition();

        State.Visual.Audio.Entity.AddComponent<War3AudioSystem, Node>(Node);
        State.Visual.Audio.Entity.Ambience = State.Visual.Audio.Entity.AddChild<War3StackedSoundManager, War3AudioSystem>(State.Visual.Audio.Entity.GetComponent<War3AudioSystem>());
        State.Visual.Audio.Entity.AckSounds = State.Visual.Audio.Entity.AddChild<War3AckSoundService, War3AudioSystem, ET.Client.War3AudioView>(State.Visual.Audio.Entity.GetComponent<War3AudioSystem>(), State.Visual.Audio.Entity);
        State.Visual.Audio.Entity.UiSounds = State.Visual.Audio.Entity.AddChild<War3UiSoundService, War3AudioSystem>(State.Visual.Audio.Entity.GetComponent<War3AudioSystem>());
        State.Visual.Audio.Entity.AddComponent<War3MusicPlayer, Node, ET.Client.War3WorldView>(Node, State.Visual.World.Entity);
State.Visual.Audio.Entity.LoopingSounds = State.Visual.Audio.Entity.AddChild<War3LoopingSoundService, War3AudioSystem, EntityRef<War3ClientTerrainHeight>>(State.Visual.Audio.Entity.GetComponent<War3AudioSystem>(),
            ClientScene.Entity.GetComponent<War3ClientTerrainHeight>());
        State.Visual.Audio.Entity.GetComponent<War3AudioSystem>().SetVolume(State.Settings.UserSettings.SoundVolume);
        State.Visual.Audio.Entity.GetComponent<War3MusicPlayer>().SetUserVolume(State.Settings.UserSettings.MusicVolume);
        State.Visual.Weather.Entity?.SetVolume(State.Settings.UserSettings.SoundVolume);

        State.Visual.World.Entity.MinimapBaseTexture = LoadMinimapBaseTexture(State.Visual.World.Entity.Map.Entity);
        EnsureSceneViews();
        State.Sim.Misc = ET.WorldEditor.Game.War3MiscDataSystem.LoadMap(ClientScene.Entity, State.Visual.World.Entity.Map.Entity);
        ET.Client.GameHudHost.Current = this;
        State.UI.UiGameHud = await ClientScene.Entity.ShowGameHudAsync();
        State.Visual.World.Entity.NewHud = GameHudUI?.View as GameHudScreen;
        Log.Info($"[HUD] 地图 Misc 迷雾Alpha={State.Sim.Misc.Entity.FogMaskAlpha:0.00}"
            + $" 营地阈值={State.Sim.Misc.Entity.MiddleCampThreshold:0}/{State.Sim.Misc.Entity.ToughCampThreshold:0}"
            + $" Blight=({State.Sim.Misc.Entity.BlightMask.X:0.00},{State.Sim.Misc.Entity.BlightMask.Y:0.00},{State.Sim.Misc.Entity.BlightMask.Z:0.00})");
        State.Visual.World.Entity.Hud = new MeleeHudController(State.Visual.World.Entity.NewHud, War3Strings.Resolve(State.Visual.World.Entity.Map.Entity.Name))
        {
            CommandSource = BuildCommandEntries,
            UiSounds = State.Visual.Audio.Entity.UiSounds,
        };
        State.UI.CommandInteraction = new War3CommandInteractionComponent(State);
        State.Visual.World.Entity.Hud.CommandRouter = command => State.UI.CommandInteraction.Activate(GameUiCommand.FromUi(command));
        State.Visual.Audio.Entity.UiSounds.Entity?.SetPlayerRace(HudRaceName());
        State.Visual.World.Entity.NewHud.HeroBar.HeroClicked = SelectHeroFromBar;
        State.Visual.World.Entity.NewHud.SelectionClicked = OnSelectionGroupClicked;
        State.Visual.World.Entity.NewHud.QueueSlotClicked = CancelProductionSlot;
        State.Visual.World.Entity.NewHud.QueueConstructionClicked = CancelSelectedConstruction;
        State.Visual.World.Entity.NewHud.IdlePeonClicked = SelectIdleWorkerUnit;
        State.Visual.World.Entity.NewHud.PortraitFollowStarted = BeginPortraitFollow;
        State.Visual.World.Entity.NewHud.PortraitFollowStopped = EndPortraitFollow;
        
        State.Visual.World.Entity.NewHud.CameraDistanceChanged = value =>
        {
            State.Settings.UserSettings.SetCameraDistance(value);
            SetCameraDistanceScale(value);
        };
        State.Visual.World.Entity.NewHud.PanSensitivityChanged = value =>
        {
            State.Settings.UserSettings.SetPanSensitivity(value);
            SetCameraPanSensitivity(value);
        };
        State.Visual.World.Entity.NewHud.MusicVolumeChanged = value =>
        {
            State.Settings.UserSettings.SetMusicVolume(value);
            State.Visual.Audio.Entity.GetComponent<War3MusicPlayer>().SetUserVolume(value);
        };
        State.Visual.World.Entity.NewHud.SoundVolumeChanged = value =>
        {
            State.Settings.UserSettings.SetSoundVolume(value);
            State.Visual.Audio.Entity.GetComponent<War3AudioSystem>().SetVolume(value);
            State.Visual.Weather.Entity?.SetVolume(value);
        };
        State.Visual.World.Entity.NewHud.FrameRateLimitChanged = value =>
        {
            State.Settings.UserSettings.SetFrameRateLimit(value);
            ApplyFrameRateLimit(value);
        };
        State.Visual.World.Entity.NewHud.RenderScaleChanged = value =>
        {
            State.Settings.UserSettings.SetRenderScale(value);
            ApplyRenderScale(value);
        };
        State.Visual.World.Entity.NewHud.UiFontScaleChanged = value =>
        {
            State.Settings.UserSettings.SetUiFontScale(value);
            ET.Fdf.UiFontScale.Set(value);
        };
        State.Visual.World.Entity.NewHud.AllianceDialog.Read = ReadAllianceSnapshot;
        State.Visual.World.Entity.NewHud.AllianceDialog.SetAlliance = SetPlayerAllianceState;
        State.Visual.World.Entity.NewHud.AllianceDialog.SetAlliedVictory = SetPlayerAlliedVictory;
        State.Visual.World.Entity.NewHud.AllianceDialog.TransferResource = TransferPlayerResource;
        ConfigureNewMinimap(State.Visual.World.Entity.Map.Entity);
        Log.Info($"[HUD] 界面已接管，种族 {HudRaceName()}");
        AddChatLine("Enter 输入消息");
        State.Visual.World.Entity.Hud.SetSelection(State.UI.Selected, PrimarySelection());
        RefreshHud();
        UpdateCommandCard();
        LogUnitSummary();

        await Loading(.98f, StageName(LoadingStage.Selection));
    }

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

    public void HandleUnhandledInput(InputEvent @event) => State.UI.InputComponent.Entity?.HandleEvent(@event);

    private void OnSceneTreeEntered()
    {
        if (Node.GetTree() == null) return;
        Node.GetTree().ProcessFrame += OnProcessFrame;
        Node.GetTree().PhysicsFrame += OnPhysicsFrame;
    }

    private void OnSceneTreeExiting()
    {
        OnExitSceneTree();
        if (Node.GetTree() != null)
        {
            Node.GetTree().ProcessFrame -= OnProcessFrame;
            Node.GetTree().PhysicsFrame -= OnPhysicsFrame;
        }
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

    // 客户端 Blizzard.j:7903 用 VersionGet()（运行版本）决定 750/200 还是 500/150。
    // Launcher 是 TFT 客户端（读 TFT 表、TFT 平衡），没有 RoC 运行模式，故恒为 false。
    // 不能按地图文件头 FormatVersion 判定——RoC 格式地图在 TFT 里跑，资源仍是 500/150。
    private bool IsReignOfChaos => false;



    internal void HandleServerCommandMarker(ET.M2C_War3CommandMarker message)
    {
        if (State.Visual.World.Entity.Map.Entity?.Terrain.Corners == null || State.Visual.CommandMarkers.Entity == null) return;
        Vector3 world = ToWorld(message.X, message.Y);
        world.Y = MapWorldBuilder.HeightAt(State.Visual.World.Entity.Map.Entity.Terrain, world.X, world.Z);
        State.Visual.CommandMarkers.Entity.Issue(world, UnitSceneComponent.ColorOf(State.Sim.ViewPlayer), State.Visual.FogConfig);
        State.Visual.Audio.Entity.UiSounds.Entity?.Play("InterfaceClick");
    }

    internal void HandleServerSelectionState(ET.M2C_War3SelectionState message)
    {
        State.UI.SelectionPrimaryId = message.Primary;
        State.UI.Selected.Clear();
        foreach (long id in message.Units)
        {
            Unit view = PresentationById(id);
            if (view != null && !State.UI.Selected.Contains(view)) State.UI.Selected.Add(view);
        }
        OnSelectionChanged();
    }

    internal void HandleServerSelectionVoice(ET.M2C_War3SelectionVoice message)
        => PlaySelectionVoice(PresentationById(message.UnitId), message.WasSelected);

    private void OnSelectionChanged()
    {
        foreach (Unit unit in State.Sim.AllUnits)
            unit.View?.SetSelected(State.UI.Selected.Contains(unit));
        RefreshSelection();
        UpdateCommandCard();
        if (State.UI.PendingRecallCenter)
        {
            State.UI.PendingRecallCenter = false;
            FocusSelectedCenter();
        }
    }

    private bool HeroBarIncludesPlayer(int player)
    {
        if (player == State.Sim.ViewPlayer) return true;
        if (State.Visual.World.Entity.Map.Entity?.Info?.Forces == null) return false;
        foreach (MapForceInfo force in State.Visual.World.Entity.Map.Entity.Info.Value.Forces)
        {
            if (force.ContainsPlayer(State.Sim.ViewPlayer)
                && (force.Flags & MapForceInfo.SharedControlFlag) != 0
                && force.ContainsPlayer(player)) return true;
        }
        return false;
    }

    private void RefreshHeroBar()
    {
        State.UI.HeroScratch.Clear();
        foreach (Unit unit in State.Sim.AllUnits)
        {
            if (unit == null || !unit.IsHero || !unit.SimAlive) continue;
            if (!HeroBarIncludesPlayer(unit.Player) || !HeroPresentation.ShowInHeroBar(unit)) continue;
            State.UI.HeroScratch.Add(unit);
        }
        Unit selected = PrimarySelection();
        State.Visual.World.Entity.NewHud?.SetHeroes(State.UI.HeroScratch, selected);
    }

    private bool TrySelectHeroByIndex(int index)
    {
        int current = 0;
        var heroes = new List<Unit>();
        foreach (Unit candidate in State.Sim.AllUnits)
        {
            if (candidate != null && candidate.IsHero && candidate.SimAlive) heroes.Add(candidate);
        }
        foreach (Unit unit in heroes)
        {
            if (unit == null || !HeroBarIncludesPlayer(unit.Player) || !unit.SimAlive
                || !HeroPresentation.ShowInHeroBar(unit)) continue;
            if (current++ != index) continue;
            SelectHeroFromBar(unit);
            return true;
        }
        return false;
    }

    private void SelectIdleWorker() => State.Visual.World.Entity.NewHud?.TriggerIdlePeon();

    private void SelectIdleWorkerUnit(Unit worker)
    {
        if (worker == null || !worker.SimAlive) return;
        SelectPresentedSingle(worker);
        State.Visual.Camera.Focus(worker.Position);
    }

    private void SelectHeroFromBar(Unit hero)
    {
        if (hero == null || !hero.SimAlive || hero.Player != State.Sim.ViewPlayer) return;

        if (ReferenceEquals(PrimarySelection(), hero))
        {
            State.Visual.Camera.Focus(hero.Position);
            return;
        }

        SelectPresentedSingle(hero);
    }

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


    private void OnProcessFrame()
    {
        double delta = Node.GetProcessDeltaTime();
        float frame = (float)delta;
        State.Settings.KeepAliveClock += frame;
        if (State.Settings.KeepAliveClock >= 2f)
        {
            State.Settings.KeepAliveClock = 0f;
            if (ET.War3NetMode.RemoteClient && !GameStartReady)
                EventSystem.Instance.Publish(ClientScene.Entity, new ET.Client.War3ClientKeepAlive());
        }
        if (LoadingBlocked) return;
        SmokeTick(frame);
        if (!HudAlive) return;
        State.Visual.World.Entity.NewHud?.Frame(frame);
        StartPendingMusic();

        State.Visual.CameraComponent.Entity?.Update(frame);
        State.UI.CommandInteraction?.UpdatePointer(Node.GetViewport().GetMousePosition());
        State.Visual.TerrainBuilder?.TickWater(delta);
        if (State.Visual.Fog.Entity.Renderer.Entity is { } fogRenderer) fogRenderer.Draw((float)delta);
        State.Visual.World.Entity.TerrainShadows.Entity?.Update(SunShadowStrength(State.Visual.TodHours));
        TickProjectiles((float)delta);
        RenderVisualEffects((float)delta);
        State.Visual.FloatingTexts.Entity?.Advance((float)delta);
        UpdateWorldText();
        State.Visual.Lightning.Entity?.Tick(State, (float)delta);
        State.Visual.Weather.Entity?.FrameSeconds(State.Visual.Camera.Target);
        State.Visual.World.Entity.SkyBackground.Entity?.FrameSeconds(State.Visual.Camera?.Camera, State.Visual.TodHours);

        State.Visual.RallyTimer -= (float)delta;
        if (State.Visual.RallyTimer <= 0f && State.Visual.World.Entity.Root != null)
        {
            State.Visual.RallyTimer = 0.3f;
            // 客户端只在"选中的生产者"上画旗，不是所有友方建筑。
            State.Visual.RallyFlags.Entity?.FrameSeconds(State.Visual.World.Entity.Root, State.Sim.AllUnits, unit => State.UI.Selected.Contains(unit), UnitSceneComponent.ColorOf, State.Visual.FogConfig);
        }

        TickFog((float)delta);
        if (State.Visual.Camera != null) State.Visual.Audio.Entity.GetComponent<War3AudioSystem>()?.UpdateListener(State.Visual.Camera.Position);
        State.Visual.Audio.Entity.GetComponent<War3AudioSystem>()?.Update((float)delta);
        if (State.Visual.Camera != null) State.Visual.Audio.Entity.Ambience.Entity?.Update(State.Visual.Camera.Position, (float)delta);
        State.Visual.Audio.Entity.GetComponent<War3MusicPlayer>()?.Update((float)delta);
        TickSplatEvents((float)delta);
        TickGroundDecals((float)delta);
        TickGroundItemBirths((float)delta);
        TickDepartingItems((float)delta);
        TickShopBuyerMarker((float)delta);
        UpdateMinimap((float)delta);
        State.Visual.TerrainBuilder?.TickBlight((float)delta, State.Sim.AllUnits, State.Visual.Fog.Entity.Fog.Entity);
        if (!HudAlive) return;
        RefreshHeroBar();
        RefreshConstruction();
        UpdateUnitAnimation(frame);
        if (State.UI.BattleOverlay.Entity != null) State.UI.BattleOverlay.Entity.Camera = State.Visual.Camera?.Camera;
        State.UI.BattleOverlay.Entity?.Frame(State.Sim.AllUnits, StatusBarVisible, StatusBarEnemy);
        State.Visual.SelectionCircles.Entity?.Frame(State.Sim.AllUnits, StatusBarHeightAt, StatusBarEnemy, StatusBarVisible);
        FrameBuildPlacement();
        State.Visual.CommandMarkers.Entity?.Frame((float)delta, MapHeightAt);
        State.Visual.UnitShadows.Entity?.Frame(State.Sim.AllUnits, StatusBarHeightAt, StatusBarVisible);
        State.Visual.Billboards.Entity?.TickBillboards();
        for (int index = 0; index < State.Sim.AllUnits.Count; index++)
        {
            Unit shaped = State.Sim.AllUnits[index];
            if (shaped?.View == null || shaped.View.FogMemorial) continue;
            shaped.View.SyncPlacement(shaped, (float)delta, StatusBarHeightAt);
            shaped.View.SyncAppearance(shaped, State.Sim.ViewPlayer, AreAllied);
            shaped.View.ResolveRibbons(ClientScene.Entity);
            shaped.View.TickRibbons((float)delta);
        }
        TickTerrainLights((float)delta);
        State.UI.Cursor.Entity?.Tick(frame);

        State.UI.HudTimer += (float)delta;
        if (State.UI.HudTimer >= 0.2f)
        {
            State.UI.HudTimer = 0f;
            PruneCargoedSelection();
            RefreshSelection();
            RefreshHud();
            UpdateCommandCard();
        }
    }

    private void OnExitSceneTree()
    {
        ET.Scene clientScene = ClientScene.Entity;
        if (clientScene != null)
        {
            clientScene.RemoveComponent<ET.Client.BillboardBonesView>();
            clientScene.RemoveComponent<ET.WorldEditor.Game.FloatingTextsView>();
            clientScene.RemoveComponent<ET.WorldEditor.Game.LightningView>();
            clientScene.RemoveComponent<ET.WorldEditor.Game.CameraFollowView>();
            clientScene.RemoveComponent<ET.WorldEditor.Game.GroundItemView>();
            ClientScene.Entity?.RemoveComponent<ET.Client.MinimapView>();
            ClientScene.Entity?.RemoveComponent<ET.Client.War3WorldView>();
            ClientScene.Entity?.RemoveComponent<ET.Client.War3AudioView>();
            ClientScene.Entity?.RemoveComponent<ET.Client.War3FogView>();
            ClientScene.Entity?.RemoveComponent<ET.Client.BuildQueryView>();
            ClientScene.Entity?.RemoveComponent<ET.Client.ScriptPanelsView>();
            ClientScene.Entity?.RemoveComponent<ET.Client.CommandCardSyncView>();
            State.UI.Minimap = default;
            _presentation = default;
            State.Visual.CameraFollow = default;
            State.Visual.Lightning = default;
            clientScene.RemoveComponent<ET.WorldEditor.Game.RallyPointView>();
            clientScene.RemoveComponent<ET.WorldEditor.Game.BattleOverlayView>();
            clientScene.RemoveComponent<ET.WorldEditor.Game.CommandMarkerView>();
            clientScene.RemoveComponent<ET.WorldEditor.Game.BuildPlacementOverlayView>();
            clientScene.RemoveComponent<ET.WorldEditor.Game.UnitShadowView>();
            clientScene.RemoveComponent<ET.Client.SelectionCircleComponent>();
        }
        State.Visual.Billboards = default;
        State.Visual.FloatingTexts = default;
        State.Visual.RallyFlags = default;
        State.UI.BattleOverlay = default;
        State.Visual.CommandMarkers = default;
        State.UI.PlacementOverlay = default;
        State.Visual.UnitShadows = default;
        State.Visual.SelectionCircles = default;
        if (State.Visual.World.Entity is { } world)
        {
            world.NewHud = null;
            world.Hud = null;
        }
        State.UI.UiGameHud = default;
        if (ReferenceEquals(ET.Client.LoadingHost.Current, this)) ET.Client.LoadingHost.Current = null;
        if (ReferenceEquals(ET.Client.GameHudHost.Current, this)) ET.Client.GameHudHost.Current = null;
        if (State.UI.Cursor.Entity is { } cursor) { cursor.Release(); cursor.Dispose(); }
        State.UI.Cursor = default;
        if (State.Visual.World.Entity is { } worldPath) worldPath.PathQuery = default;
        ET.Scene serverScene = EtUnitWorld?.ServerScene.Entity;
        if (serverScene != null)
        {
            ET.War3ServerMovementTickComponent tick =
                serverScene.GetComponent<ET.War3ServerMovementTickComponent>();
            if (tick != null)
            {
                long timerId = tick.TimerId;
                ET.TimerComponentSystem.Remove(serverScene.TimerComponent, ref timerId);
                serverScene.RemoveComponent<ET.War3ServerMovementTickComponent>();
            }
        }
                if (serverScene != null)
        {
            ET.War3ServerSimState simState = ET.War3ServerSimStateOf.Of(serverScene);
            simState.HeightSource = default;
        }
        War3ServerPlayerWorld.Reset(EtUnitWorld);
        War3ServerCommandCardWorld.Reset(EtUnitWorld);
        War3GameEventQueueOf.Reset(serverScene);
        War3ServerTreeWorld.Reset(EtUnitWorld);
        War3ServerVisualWorld.Reset(EtUnitWorld);
        War3ServerMeleeResultOf.Reset(serverScene);
        War3ServerSimWorld.Dispose(serverScene);
        Unit.ViewerPlayer = -1;
        IllusionPresentation.AllianceQuery = null;
        ET.War3TablesSingleton.Instance?.Unload();
    }

    private void SyncFogFromEt()
    {
        ET.Scene clientScene = ClientScene.Entity;
        if (State.Visual.Fog.Entity.Fog.Entity == null || clientScene == null) return;
        State.Visual.Fog.Entity.Fog.Entity.Apply(clientScene.GetComponent<ET.Client.War3FogComponent>());
    }

    private void OnPhysicsFrame()
    {
        double delta = Node.GetPhysicsProcessDeltaTime();
        SendSimGate();
        if (LoadingBlocked) return;
        if (SimulationBlocked) return;
        if (!HudAlive) return;
        FrameSimPresentation();
        SyncCommandCardContext();
        SyncFogFromEt();
        TickSimEconomy((float)delta);
        SyncItemViews();
        PushCameraState((float)delta);
        PushAudioState((float)delta);
        TickClock();
        State.Visual.Audio.Entity.LoopingSounds.Entity?.Update(State.Sim.AllUnits, (float)delta, UnitAudibleForAudio);

    }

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
