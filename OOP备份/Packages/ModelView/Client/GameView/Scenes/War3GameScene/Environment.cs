using TerrainData = ET.OpenWC3.MapBrowser.TerrainData;
using MeleeRules = ET.OpenWC3.Game.MeleeRules;


using Godot;
using System.Collections.Generic;

namespace ET.WorldEditor.Game;

public sealed partial class War3GameScene
{
    /// <summary>
    /// MeleeInitVictoryDefeat 的最小版本：没有建筑即判负，只剩一家存活即结束。
    /// 完整客户端还有「建造/死亡/离开/同盟变化」触发器与 2 秒延迟检查，这里先对齐判定口径。
    /// </summary>

    private void TickTerrainLights(float delta)
    {
        if (State.Visual.TerrainBuilder?.TerrainMaterial == null) return;
        State.Visual.TerrainLightTimer += delta;
        if (State.Visual.TerrainLightTimer < 0.1f) return;
        State.Visual.TerrainLightTimer = 0f;

        DynamicLightCollector lights = State.Visual.LightCollector.Entity ?? (State.Visual.LightCollector = ClientScene.Entity.AddChild<DynamicLightCollector>());
        lights.Clear();
        Camera3D camera = State.Visual.Camera?.Camera;
        foreach (Node3D node in State.Visual.TerrainBuilder.DoodadLightNodes)
        {
            if (lights.IsFull) break;
            if (!GodotObject.IsInstanceValid(node) || !node.IsVisibleInTree()) continue;
            if (camera != null && !camera.IsPositionInFrustum(node.GlobalPosition)) continue;
            lights.Add(DynamicLight.FromNode(node));
        }
        foreach (Unit unit in State.Sim.AllUnits)
        {
            if (lights.IsFull) break;
            UnitSceneComponent view = unit?.View;
            if (view == null || view.FogFrozen || !view.Root.Visible) continue;
            foreach (Node3D node in view.LightNodes)
            {
                if (lights.IsFull) break;
                if (camera != null && !camera.IsPositionInFrustum(node.GlobalPosition)) continue;
                lights.Add(DynamicLight.FromNode(node));
            }
        }
        State.Visual.TerrainBuilder.ApplyDynamicLights(lights);
    }


    private void TickClock()
    {
        float scale = 1f / Mathf.Max(0.02f, State.Sim.TimeScaleHint);
        State.Visual.TodHours += ET.OpenWC3.World.TickSeconds * scale * 24f / Mathf.Max(60f, State.Settings.DaySeconds);
        if (State.Visual.TodHours >= 24f) State.Visual.TodHours -= 24f;
        if (State.Visual.SceneLighting.Entity != null && Mathf.Abs(State.Visual.TodHours - State.Visual.SceneLightingHour) >= 0.05f)
        {
            State.Visual.SceneLightingHour = State.Visual.TodHours;
            State.Visual.SceneLighting.Entity.Update(State.Visual.TodHours);
            SceneLightRig.Apply(Node, State.Visual.SceneLighting.Entity.Terrain, State.Visual.SceneLighting.Entity.Units);
        }
    }


    /// <summary>白天用 sight、夜里用 nsight（UnitBalance 的两列）；夜视与物品视野在这里叠加。</summary>
    private float SightOf(Unit unit)
    {
        ET.War3UnitVitalsComponent vitals = unit?.EtVitals.Entity;
        if (vitals != null && ((State.Visual.TodHours < 6f || State.Visual.TodHours >= 18f) ? vitals.SightRadiusNight : vitals.SightRadius) > 0f)
            return (State.Visual.TodHours < 6f || State.Visual.TodHours >= 18f) ? vitals.SightRadiusNight : vitals.SightRadius;
        if (unit?.Type == null) return 800f;
        return (State.Visual.TodHours < 6f || State.Visual.TodHours >= 18f) ? unit.Type.SightNight : unit.Type.SightDay;
    }

    /// <summary>迷雾外看不见的敌人也不出声（脚步/建造循环音同口径）。</summary>
    private bool UnitAudibleForAudio(Unit unit)
    {
        if (unit == null) return false;
        bool own = unit.Player == State.Sim.ViewPlayer || AreAllied(unit.Player, State.Sim.ViewPlayer);
        return own || State.Visual.Fog.Entity.Fog.Entity == null || State.Visual.Fog.Entity.Fog.Entity.IsVisible(unit.Position.X, unit.Position.Z);
    }

    private void TickFog(float delta)
    {
        if (State.Visual.Fog.Entity.Fog.Entity == null) return;

        State.Visual.Fog.Entity.Timer += delta;
        if (State.Visual.Fog.Entity.Timer < 0.2f) return;
        State.Visual.Fog.Entity.Timer = 0f;

        State.Visual.Fog.Entity.Fog.Entity.ObserverPlayerId = State.Sim.ViewPlayer;
        RefreshBuildingScouting();
        if (State.Visual.Fog.Entity.Fog.Entity.MaskAllVisible) return;

        foreach (Unit unit in State.Sim.AllUnits)
        {
            if (!unit.Alive || unit.View == null) continue;
            // 进矿的侍僧、装进货舱的尸体与驻军里的苦工都不显示模型
            if (unit.CargoHolder != null || unit.PresentationHidden || unit.WispMountedOnTree)
            {
                unit.View.Root.Visible = false;
                continue;
            }
            bool own = unit.Player == State.Sim.ViewPlayer || AreAllied(unit.Player, State.Sim.ViewPlayer);
            // 金矿是地图地标：已探明就保持可见，原版不会因为它暂时离开单位视野就消失
            bool landmark = unit.IsBuilding && unit.Player == MeleeRules.PlayerNeutralPassive
                && State.Visual.Fog.Entity.Fog.Entity.IsExplored(unit.Position.X, unit.Position.Z);
            bool visible = own || landmark || State.Visual.Fog.Entity.Fog.Entity.IsVisible(unit.Position.X, unit.Position.Z);
            // 隐身（疾风步）：敌方看不见（有反隐单位/岗哨在附近时照常显示）；自己/盟友能看见，但只能看到一个淡影
            if (unit.PresentationInvisible) visible = own || (State.Visual.Fog.Entity.Fog.Entity.IsVisible(unit.Position.X, unit.Position.Z) && unit.PresentationDetectedToViewer);

            if (visible)
            {
                unit.View.FogSeen = true;
                unit.View.SetFogFrozen(false);
                unit.View.Root.Visible = true;
                continue;
            }

            if (unit.IsBuilding && unit.View.FogSeen && State.Visual.Fog.Entity.Fog.Entity.IsExplored(unit.Position.X, unit.Position.Z))
            {
                unit.View.SetFogFrozen(true);
                continue;
            }

            unit.View.Root.Visible = false;
        }
    }

    private void RefreshBuildingScouting()
    {
        State.EnsureScouting().Begin(State.Visual.Fog.Entity.Fog.Entity, State.Visual.RetiredBuildingViews);
        foreach (KeyValuePair<int, UnitSceneComponent> pair in State.Visual.RetiredBuildingViews)
        {
            UnitSceneComponent view = pair.Value;
            if (view?.Root == null || !GodotObject.IsInstanceValid(view.Root)) continue;
            view.FogMemorial = false;
            view.Root.Visible = false;
        }
        State.Visual.RetiredBuildingViews.Clear();

        foreach (KeyValuePair<int, ScoutingMemory.Entry> pair
            in State.EnsureScouting().AllEntries())
        {
            ScoutingMemory.Entry entry = pair.Value;
            var position = new Vector3(entry.X, 0f, entry.Y);
            if (State.Visual.Fog.Entity.Fog.Entity.IsVisible(position.X, position.Z) || !State.Visual.Fog.Entity.Fog.Entity.IsExplored(position.X, position.Z)) continue;
            entry.State.Root.Visible = true;
        }
    }




    /// <summary>
    /// 环境三件套（FogSettings / War3TerrainConfig / War3Paths）对齐检查：
    /// 雾来自 w3i 且落到材质、地形美术表覆盖本图调色板与悬崖、路径换算可逆。
    /// </summary>
    public int RunEnvironmentAlignment()
    {
        int failures = 0;
        void Verify(string label, bool ok, string detail = "")
        {
            if (!ok) failures++;
            Log.Info($"[ENV-ALIGN] {(ok ? "通过" : "不符")} {label}"
                + (string.IsNullOrEmpty(detail) ? "" : $"  {detail}"));
        }

        FogSettings expected = FogSettings.FromW3i(State.Visual.World.Entity.Map.Entity?.Info);
        Verify("雾配置来自 w3i 且已生效",
            State.Visual.FogConfig == expected && FogSettings.Current == expected, State.Visual.FogConfig.Describe());
        ShaderMaterial terrainMaterial = State.Visual.TerrainBuilder?.TerrainMaterial;
        if (terrainMaterial != null)
        {
            Vector4 actual = terrainMaterial.GetShaderParameter("fog_params").AsVector4();
            Verify("地形材质雾参数与配置一致", actual == State.Visual.FogConfig.Params, $"{actual}");
        }

        var sample = new FogSettings(FogStyle.EXPONENTIAL_2, new Color(0.25f, 0.5f, 0.75f, 1f),
            0.4f, 100f, 900f);
        var sampleMaterial = new ShaderMaterial
        {
            Shader = GD.Load<Shader>("res://assets/shaders/terrain_map.gdshader"),
        };
        sample.Apply(sampleMaterial);
        Verify("雾样式/颜色/密度写进材质",
            sampleMaterial.GetShaderParameter("fog_params").AsVector4() == new Vector4(3, 100f, 900f, 0.4f)
            && sampleMaterial.GetShaderParameter("fog_color").AsVector4()
                == new Vector4(0.25f, 0.5f, 0.75f, 1f),
            $"{sampleMaterial.GetShaderParameter("fog_params").AsVector4()}");

        War3TerrainConfig config = War3TerrainConfig.Current;
        TerrainData data = State.Visual.World.Entity.Map.Entity?.Terrain ?? default;
        Verify("地形美术表已载入",
            config != null && config.GroundCount > 50 && config.CliffCount > 10,
            $"地表 {config?.GroundCount} 悬崖 {config?.CliffCount} 腐地 {config?.BlightTexturePath}");

        if (data.Corners != null)
        {
            int missingGround = 0;
            foreach (string id in data.GroundTextures)
                if (config?.Ground(id) == null) missingGround++;
            Verify("调色板地表全部有贴图路径", missingGround == 0,
                $"{data.GroundTextures.Count} 种，缺 {missingGround}");

            var missingCliff = new List<string>();
            int knownCliffs = 0;
            foreach (string id in data.CliffTextures)
            {
                War3TerrainConfig.CliffType? standardCliff = config?.Cliff(id);
                if (standardCliff is not { } cliff) continue;
                knownCliffs++;
                if (cliff.TexturePath == null || !War3Assets.Exists(cliff.TexturePath))
                    missingCliff.Add(id);
            }
            Verify("悬崖贴图全部可解析", missingCliff.Count == 0,
                $"{knownCliffs} 种，缺 {string.Join(",", missingCliff)}");

            War3WaterConfig? water = config?.WaterFor(data.Tileset, Colors.White);
            Verify("水面参数来自地表表",
                water is { FrameCount: > 0, Texture: not null } waterValue && waterValue.TextureCells >= 1,
                $"帧数 {water?.FrameCount} cells {water?.TextureCells} 高度 {water?.HeightOffset:0.0}");
        }

        Verify("腐地贴图存在", War3Paths.TextureExists(config?.BlightTexturePath),
            config?.BlightTexturePath ?? "");
        bool paths = War3Paths.ToResource(@"Sound\Music\mp3Music\Human1.mp3")
                == War3Paths.ConvertedRoot + "Sound/Music/mp3Music/Human1.mp3"
            && War3Paths.RelativeToConverted(War3Paths.ToResource("Units/x.mdx")) == "Units/x.mdx"
            && War3Paths.Texture(@"ReplaceableTextures\CommandButtons\BTNHolyBolt.blp") != null
            && War3Paths.Model(@"Units\Human\Footman\Footman.mdx") != null;
        Verify("路径换算（资源/反向/贴图/模型）", paths);

        Log.Info(failures == 0 ? "[ENV-ALIGN] 全部通过" : $"[ENV-ALIGN] {failures} 项不符");
        return failures;
    }

    internal bool IsDetectedByViewer(Unit unit) => unit != null && unit.PresentationDetectedToViewer;
}
