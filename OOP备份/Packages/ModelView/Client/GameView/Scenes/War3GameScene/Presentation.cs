using System.Linq;
using ET.WorldEditor.Game.Legacy;
using MapPlayerInfo = ET.OpenWC3.MapBrowser.MapPlayerInfo;
using Godot;
using ET.Client;
using System;
using System.Collections.Generic;
using NVector4 = System.Numerics.Vector4;

namespace ET.WorldEditor.Game
{

public sealed partial class War3GameScene
{
    void BeginGroundItemBirth(Item item) => State.Visual.Presentation.Entity.GroundItemView.Entity?.BeginGroundItemBirth(State, item);

    void CancelGroundItemBirth(Node3D node) => State.Visual.Presentation.Entity.GroundItemView.Entity?.CancelGroundItemBirth(State, node);

    void BeginGroundItemDeparture(Item item) => State.Visual.Presentation.Entity.GroundItemView.Entity?.BeginGroundItemDeparture(State, item);

    void TickGroundItemBirths(float delta) => State.Visual.Presentation.Entity.GroundItemView.Entity?.TickGroundItemBirths(State, delta);

    void TickDepartingItems(float delta) => State.Visual.Presentation.Entity.GroundItemView.Entity?.TickDepartingItems(State, delta);

    void TickGroundDecals(float delta) => State.Visual.Presentation.Entity.GroundItemView.Entity?.TickGroundDecals(State, delta);




    private void OnMissileFired(Unit attacker, Unit target)
    {
        if (attacker?.View == null || target == null) return;

        Node3D node = null;
        string missileScene = attacker.Type.MissileScene;
        PackedScene scene = Assets.LoadScene(missileScene);
        if (scene == null)
        {
            // 客户端（Presentation.RenderProjectiles）找不到弹道模型只记日志，不画任何占位物。
            if (State.Visual.Presentation.Entity.MissileLogBudget > 0)
            {
                State.Visual.Presentation.Entity.MissileLogBudget--;
                Log.Info($"[MISSILE] {attacker.Type.Id} 缺弹道模型 {missileScene}，按客户端不绘制");
            }
            return;
        }
        node = scene.Instantiate<Node3D>();
        MapWorldBuilder.ApplyUnitTextureFilter(node);
        PrepareMissileScene(node);
        LowerMissileAlphaCutoff(node);
        State.Visual.FogConfig.ApplyTo(node);
        Vector3 from = LaunchPoint(attacker);
        float impactHeight = ImpactHeight(target);
        Vector3 to = target.Position + new Vector3(0f, impactHeight, 0f);
        node.Position = from;
        node.Name = $"Missile_{attacker.Type.Id}";
        AddChild(node);

        Projectile projectile = State.Visual.Presentation.Entity.AddChild<Projectile>();
        projectile.Node = node;
        projectile.From = from;
        projectile.To = to;
        projectile.Arc = Mathf.Max(0f, attacker.Type.MissileArc);
        projectile.Speed = Mathf.Max(200f, attacker.Type.MissileSpeed);
        projectile.Length = Mathf.Max(1f, from.DistanceTo(to));
        projectile.TargetId = target != null ? target.SimulationId : 0;
        projectile.TargetHeight = impactHeight;
        projectile.Player = node.FindChild("AnimationPlayer", true, false) as AnimationPlayer;
        projectile.Ribbon = MdxRibbonViewSystem.Create(ClientScene.Entity, node, attacker.TeamColorIndex, State.Visual.FogConfig);
        projectile.Animation.Entity.Start(projectile.Player);
        State.Visual.Presentation.Entity.Projectiles.Add(projectile);
        if (State.Visual.Presentation.Entity.MissileLogBudget > 0)
        {
            State.Visual.Presentation.Entity.MissileLogBudget--;
            Log.Info($"[MISSILE] {attacker.Type.Id} → {target.Type.Id} 距离 {projectile.Length:0} 速度 {projectile.Speed:0} 弧 {projectile.Arc:0.00}");
        }
    }


    private static void LowerMissileAlphaCutoff(Node3D node)
    {
        foreach (Node child in node.FindChildren("*", "MeshInstance3D", true, false))
        {
            var mesh = (MeshInstance3D)child;
            LowerModelAlphaCutoff(mesh.MaterialOverride as ShaderMaterial);
            if (mesh.Mesh == null) continue;
            for (int surface = 0; surface < Math.Min(mesh.Mesh.GetSurfaceCount(), mesh.GetSurfaceOverrideMaterialCount()); surface++)
            {
                LowerModelAlphaCutoff(mesh.GetSurfaceOverrideMaterial(surface) as ShaderMaterial);
                LowerModelAlphaCutoff(mesh.Mesh.SurfaceGetMaterial(surface) as ShaderMaterial);
            }
        }
    }

    private static void LowerModelAlphaCutoff(ShaderMaterial material)
    {
        if (material?.Shader?.ResourcePath?.Contains("war3_model_") != true) return;
        material.SetShaderParameter("alpha_cutoff", 0.01f);
    }

    /// <summary>技能投射物：与武器共用 Projectile 飞行列表，只是模型与速度来自技能。</summary>
    private void OnAbilityMissileFired(Unit caster, string abilityName, string abilityRawcode,
        string missileArt, float missileArc, float missileSpeed, Unit target)
    {
        if (caster?.View == null || target == null) return;

        Node3D node = null;
        PackedScene scene = Assets.LoadScene(PathResolve.ModelScene(missileArt));
        if (scene == null)
        {
            // 技能没有弹道模型（或资源缺）时客户端整条弹道都不渲染，只留技能自己的命中艺术。
            if (State.Visual.Presentation.Entity.MissileLogBudget > 0)
            {
                State.Visual.Presentation.Entity.MissileLogBudget--;
                Log.Info($"[MISSILE] 技能 {abilityName} 缺弹道模型 {missileArt}，按客户端不绘制");
            }
            return;
        }
        node = scene.Instantiate<Node3D>();
        MapWorldBuilder.ApplyUnitTextureFilter(node);
        PrepareMissileScene(node);
        LowerMissileAlphaCutoff(node);
        State.Visual.FogConfig.ApplyTo(node);

        Vector3 from = LaunchPoint(caster);
        float impactHeight = ImpactHeight(target);
        Vector3 to = target.Position + new Vector3(0f, impactHeight, 0f);
        node.Position = from;
        node.Name = $"AbilityMissile_{abilityRawcode}";
        AddChild(node);

        var projectile = new Projectile
        {
            Node = node,
            From = from,
            To = to,
            Arc = Mathf.Max(0f, missileArc),
            Speed = Mathf.Max(200f, missileSpeed),
            Length = Mathf.Max(1f, from.DistanceTo(to)),
            TargetId = target != null ? target.SimulationId : 0,
            TargetHeight = impactHeight,
            Player = node.FindChild("AnimationPlayer", true, false) as AnimationPlayer,
            Ribbon = MdxRibbonViewSystem.Create(ClientScene.Entity, node, caster.TeamColorIndex, State.Visual.FogConfig),
        };
        projectile.Animation.Entity.Start(projectile.Player);
        State.Visual.Presentation.Entity.Projectiles.Add(projectile);

        if (State.Visual.Presentation.Entity.MissileLogBudget > 0)
        {
            State.Visual.Presentation.Entity.MissileLogBudget--;
            Log.Info($"[MISSILE] 技能 {abilityName} → {target.Type?.Id} 距离 {from.DistanceTo(to):0}"
                + $" 速度 {missileSpeed:0} 模型 {missileArt}");
        }
    }

    /// <summary>出手点：武器挂点优先，其次是右手，最后按身高估。</summary>
    private static Vector3 LaunchPoint(Unit shooter)
    {
        if (shooter == null) return Vector3.Zero;
        Node3D root = shooter.View.Root;
        Node3D attach = AttachmentPoints.Find(root, "weapon")
            ?? AttachmentPoints.Find(root, "hand right")
            ?? AttachmentPoints.Find(root, "origin");
        if (attach != null) return attach.GlobalPosition;
        return shooter.Position + new Vector3(0f, (shooter.View.Height) * 0.6f, 0f);
    }

    /// <summary>命中高度：胸口挂点优先，缺失时按身高一半。</summary>
    private static float ImpactHeight(Unit target)
    {
        if (target == null) return 0f;
        Node3D attach = AttachmentPoints.Find(target.View.Root, "chest");
        if (attach != null) return attach.GlobalPosition.Y - target.Position.Y;
        return (target.View.Height) * 0.5f;
    }

    /// <summary>
    /// 引导中的落点表现。客户端没有通用范围盘：每个引导技能把**自己的**艺术持续播在落点上
    /// （ANmo 用 buff 的 Effectart 播满 Duration，ANrf 用 RainEffect 逐波发射）。
    /// 这里按 AreaEffectArt → SpecialArt 取艺术，寿命取引导总时长。
    /// </summary>


    private void TickProjectiles(float delta)
    {
        float deathLimit = Mathf.Max(0f, GameplayConfig().BulletDeathTime);
        for (int index = State.Visual.Presentation.Entity.Projectiles.Count - 1; index >= 0; index--)
        {
            Projectile projectile = State.Visual.Presentation.Entity.Projectiles[index].Entity;
            if (projectile == null)
            {
                State.Visual.Presentation.Entity.Projectiles.RemoveAt(index);
                continue;
            }
            if (projectile.Node == null || !IsInstanceValid(projectile.Node))
            {
                projectile.Dispose();
                State.Visual.Presentation.Entity.Projectiles.RemoveAt(index);
                continue;
            }

            projectile.Age += delta;
            if (!projectile.Impacted)
            {
                Unit flightTarget = projectile.TargetId != 0 ? PresentationById(projectile.TargetId) : null;
                if (flightTarget != null && flightTarget.Alive)
                {
                    projectile.To = flightTarget.Position
                        + new Vector3(0f, projectile.TargetHeight, 0f);
                }

                projectile.Travel += projectile.Speed * delta / projectile.Length;
                if (projectile.Travel >= 1f)
                {
                    projectile.Impacted = true;
                    projectile.ImpactAge = 0f;
                    projectile.ImpactPosition = projectile.To;
                    Vector3 impactDirection = projectile.To - projectile.From;
                    projectile.ImpactYaw = impactDirection.LengthSquared() > 1f
                        ? Mathf.Atan2(-impactDirection.Z, impactDirection.X)
                        : projectile.Node.Rotation.Y;
                    projectile.ImpactPitch = FlightPitch(projectile, 1f);
                    projectile.Node.Position = projectile.ImpactPosition;
                    projectile.Node.Rotation = new Vector3(0f,
                        projectile.ImpactYaw, projectile.ImpactPitch);
                    bool impactDone = projectile.Animation.Entity.Advance(projectile.Player, projectile.Age, 0f);
                    // 客户端 BulletDeathTime=0 的弹道命中即消失，不留死亡尾巴。
                    if (impactDone || deathLimit <= 0f)
                    {
                        projectile.Node.QueueFree();
                        projectile.Dispose();
                        State.Visual.Presentation.Entity.Projectiles.RemoveAt(index);
                    }
                    continue;
                }

                float progress = Mathf.Clamp(projectile.Travel, 0f, 1f);
                // 客户端 RenderArcOffset：4·arc·全长·t·(1-t)，叠在线性插值上。
                Vector3 position = projectile.From.Lerp(projectile.To, progress);
                position.Y += projectile.Arc * projectile.Length * 4f * progress * (1f - progress);
                Vector3 direction = projectile.To - projectile.From;
                float yaw = direction.LengthSquared() > 1f
                    ? Mathf.Atan2(-direction.Z, direction.X)
                    : projectile.Node.Rotation.Y;
                projectile.Node.Position = position;
                // 客户端 VisualPitch：线性坡度 + 弧线切线，弹道沿飞行方向抬头/低头。
                projectile.Node.Rotation = new Vector3(0f, yaw, FlightPitch(projectile, progress));
                // 客户端 RenderVisibility.IsPositionVisible：黑雾里的弹道不画。
                projectile.Node.Visible = IsAudible(position);
                projectile.Ribbon.Entity?.Tick(delta, projectile.Node.Visible);
                projectile.Animation.Entity.Advance(projectile.Player, projectile.Age, null);
                continue;
            }

            projectile.ImpactAge += delta;
            projectile.Node.Position = projectile.ImpactPosition;
            projectile.Node.Rotation = new Vector3(0f, projectile.ImpactYaw, projectile.ImpactPitch);
            projectile.Node.Visible = IsAudible(projectile.ImpactPosition);
            projectile.Ribbon.Entity?.Tick(delta, false);
            bool deathDone = projectile.Animation.Entity.Advance(projectile.Player, projectile.Age, projectile.ImpactAge);
            if (deathDone || deathLimit <= 0f || projectile.ImpactAge >= deathLimit)
            {
                projectile.Node.QueueFree();
                projectile.Dispose();
                State.Visual.Presentation.Entity.Projectiles.RemoveAt(index);
            }
        }
    }

    /// <summary>客户端 Effect.VisualPitch：atan(线性坡度 + 4·arc·(1-2t))。</summary>
    private static float FlightPitch(Projectile projectile, float progress)
    {
        Vector3 delta = projectile.To - projectile.From;
        float horizontal = new Vector2(delta.X, delta.Z).Length();
        float linearSlope = delta.Y / Mathf.Max(1f, horizontal);
        float arcSlope = 4f * projectile.Arc * (1f - 2f * progress);
        return Mathf.Atan(linearSlope + arcSlope);
    }

    /// <summary>客户端语音：训练完工 Ready（音效集取自 UnitUI.unitSound）。</summary>
    private void PlayVoice(Unit unit, string kind)
    {
        if (unit?.Type == null || State.Visual.Audio.Entity.GetComponent<War3AudioSystem>() == null) return;
        if (string.IsNullOrEmpty(unit.Type.SoundSet)) return;

        string name = unit.Type.SoundSet + kind;
        if (!War3SoundTables.TryGet(name, out War3SoundTables.SoundEntry entry)) return;
        State.Visual.Audio.Entity.PlayTransientUnitSound(entry, State.Visual.Audio.Entity.GetComponent<War3AudioSystem>(), unit.Position + new Vector3(0f, 80f, 0f), 1f, -1, SoundChannel.Combat, 60);
    }

    /// <summary>只看得见的地方才听得到（迷雾外的战斗音不播）。</summary>
    private bool IsAudible(Vector3 position)
    {
        return State.Visual.Fog.Entity.Fog.Entity == null || State.Visual.Fog.Entity.Fog.Entity.IsVisible(position.X, position.Z);
    }

    private void OnTreeChopped(Unit worker)
    {
        if (worker == null || !IsAudible(worker.Position)) return;
        if (!War3SoundTables.TryGet("AxeMediumChopWood", out War3SoundTables.SoundEntry entry)) return;
        State.Visual.Audio.Entity.PlayTransientUnitSound(entry, State.Visual.Audio.Entity.GetComponent<War3AudioSystem>(), worker.Position + new Vector3(0f, 40f, 0f), 0.8f, -1, SoundChannel.Effect, 55);
    }

    private void PlayPlacementSound(Vector3 ground)
    {
        if (!War3SoundTables.TryGet("PlaceBuildingDefault", out War3SoundTables.SoundEntry entry)) return;
        State.Visual.Audio.Entity.PlayTransientUnitSound(entry, State.Visual.Audio.Entity.GetComponent<War3AudioSystem>(), ground + new Vector3(0f, 40f, 0f), 1f, -1, SoundChannel.Effect, 55);
    }

    private void OnAttackLanded(Unit attacker, Unit target)
    {
        if (attacker?.Type == null || target == null) return;
        if (!IsAudible(target.Position)) return;
        State.Visual.Audio.Entity.AckSounds.Entity?.PlayCombatHit(attacker, target, target.Position + new Vector3(0f, 40f, 0f));
    }

    /// <summary>
    /// 建筑完工：客户端没有「每栋建筑一个完成音」的条目（Ready 是单位语音），
    /// 所以只有该音效集确实带 Ready 时才播，否则安静。
    /// </summary>
    private void OnConstructionFinished(Unit site)
    {
        if (site?.Type == null) return;
        if (site.Player == State.Sim.ViewPlayer) State.Visual.Audio.Entity.AckSounds.Entity?.PlayReady(site);
        PlayUiSound("JobDoneSound", site.Position, State.Sim.ViewPlayer);
        if (site.Player == State.Sim.ViewPlayer) AddChatLine($"{site.Type.Name} 建造完成");
    }

    /// <summary>英雄复活：回到场上时播 Ready 语音（客户端同口径）。</summary>
    private void OnHeroRevived(Unit hero)
    {
        if (hero?.Type == null) return;
        hero.DeathElapsed = 0f;
        hero.IsCorpse = false;
        hero.IsBone = false;
        hero.DeathPresentationGone = false;
        if (hero.View != null)
        {
            hero.View.MovingHoldSeconds = 0f;
            hero.View.Play("Stand", restart: true);
        }
        float duration = hero.Player == State.Sim.ViewPlayer ? State.Visual.Audio.Entity.AckSounds.Entity?.PlayReady(hero) ?? 0f : 0f;
        if (ReferenceEquals(hero, PrimarySelection())) State.Visual.World.Entity.NewHud?.PlayPortraitTalk(hero, duration);
        RefreshHud();
    }

    /// <summary>war3skins.txt 里的段名 / UI 音后缀：Human / Orc / Undead / NightElf。</summary>
    private string RaceMusicName(int player)
    {
        foreach (MapPlayerInfo entry in State.Visual.World.Entity.Map.Entity.Players)
        {
            if (entry.Id != player) continue;
            return entry.Race switch
            {
                2 => "Orc",
                3 => "Undead",
                4 => "NightElf",
                _ => "Human",
            };
        }
        return "Human";
    }

    /// <summary>UI 音里的种族后缀：Human / Orc / Undead / NightElf。</summary>
    private string RaceSoundSuffix(int player)
    {
        foreach (MapPlayerInfo entry in State.Visual.World.Entity.Map.Entity.Players)
        {
            if (entry.Id != player) continue;
            return entry.Race switch
            {
                2 => "Orc",
                3 => "Undead",
                4 => "NightElf",
                _ => "Human",
            };
        }
        return "Human";
    }















    private void PrepareMissileScene(Node3D node)
    {
        if (node.FindChild("AnimationTree", true, false) is AnimationTree tree) tree.Active = false;
        State.Visual.Billboards.Entity?.AttachBones(node);
    }


    private void TickSplatEvents(float delta)
    {
        State.Visual.Presentation.Entity.GroundItemView.Entity.GroundSplats.Entity?.Update(delta);
        foreach (Unit unit in State.Sim.AllUnits)
        {
            UnitSceneComponent view = unit != null ? unit.View : default;
            if (view == null || view.Root == null || !IsInstanceValid(view.Root)) continue;
            view.ResolveModelEvents(ClientScene.Entity)?.Tick(HandleModelEvent, view.Root.Visible);
        }
    }

    private void HandleModelEvent(War3ModelEventData data, Vector3 position)
    {
        if (data.Kind == War3ModelEventKind.Sound)
        {
            PlayModelEventSound(data, position);
            return;
        }
        if (data.IsGroundSplat)
        {
            State.Visual.Presentation.Entity.GroundItemView.Entity.GroundSplats.Entity?.Add(data, position);
            return;
        }
        if (!data.IsSpawn || string.IsNullOrWhiteSpace(data.Resource)) return;
        AddSimArts(new[] { data.Resource }, null, null, null, position, true, 0,
            data.LifeSpan > 0f ? data.LifeSpan : 5f);
    }

    private void PlayModelEventSound(War3ModelEventData data, Vector3 position)
    {
        if (State.Visual.Audio.Entity.GetComponent<War3AudioSystem>() == null || string.IsNullOrWhiteSpace(data.SoundLabel)) return;
        if (!War3SoundTables.TryGet(data.SoundLabel, out War3SoundTables.SoundEntry entry)) return;
        State.Visual.Audio.Entity.PlayTransientUnitSound(entry, State.Visual.Audio.Entity.GetComponent<War3AudioSystem>(), position, 1f, -1, SoundChannel.Combat, 60);
    }








    private void PlayUiSound(string soundName, Vector3 position, int player)
    {
        if (player != State.Sim.ViewPlayer) return;
        PlayUiSound(soundName);
    }

    internal void PlaySelectionSound() => State.Visual.Audio.Entity.UiSounds.Entity?.PlaySelectionChanged();

    private void PlayUiSound(string soundName)
    {
        State.Visual.Audio.Entity.UiSounds.Entity?.Play(soundName);
        if (State.Visual.Presentation.Entity.UiSoundLogBudget > 0)
        {
            State.Visual.Presentation.Entity.UiSoundLogBudget--;
            Log.Info($"[AUDIO] UI {soundName}");
        }
    }

    private void PlayErrorSound()
    {
        PlayUiSound("InterfaceError", State.Visual.Camera.Target, State.Sim.ViewPlayer);
    }

    private void PlaySelectionVoice(Unit unit, bool wasSelected)
    {
        if (unit == null) return;
        if (!CanControlUnit(unit))
        {
            State.Visual.Audio.Entity.AckSounds.Entity?.ResetSelection();
            State.Visual.Audio.Entity.UiSounds.Entity?.Play("InterfaceClick");
            return;
        }
        float duration = State.Visual.Audio.Entity.AckSounds.Entity?.PlaySelection(unit, wasSelected) ?? 0f;
        State.Visual.World.Entity.NewHud?.PlayPortraitTalk(unit, duration);
    }

    private bool CanControlUnit(Unit unit)
        => unit.Player == State.Sim.ViewPlayer || AreAllied(unit.Player, State.Sim.ViewPlayer);






    private void RenderVisualEffects(float delta)
    {
        if (State.Visual.World.Entity.Root == null) return;
        State.Visual.Presentation.Entity.VisualEffectFrame++;
        State.Visual.Presentation.Entity.VisualEffectDelta = delta;
        CollectUnitEffectVisuals();
        CollectWorldEffectVisuals();
        CollectWorldLineMissileVisuals();
        RemoveUnseenVisualEffects();
        ReportVisualEffects(delta);
    }

    private void CollectWorldEffectVisuals()
    {
        ET.Scene client = ClientScene.Entity;
        ET.Client.War3VisualWorldComponent visual =
            client?.GetComponent<ET.Client.War3VisualWorldComponent>();
        if (visual == null) return;
        for (int index = 0; index < visual.Effects.Count; index++)
        {
            ET.War3WorldEffectInfo info = visual.Effects[index];
            if (info.Kind != (int)ET.War3WorldEffectKind.Special) continue;
            string modelPath = info.ModelPath;
            if (string.IsNullOrWhiteSpace(modelPath)) continue;

            Unit target = null;
            if (info.TargetUnitId != 0 && (target = PresentationById(info.TargetUnitId)) == null) continue;

            Vector3 position = Vector3.Zero;
            bool worldPosition = target == null;
            if (worldPosition)
            {
                Vector3 worldPoint = ToWorld(info.X, info.Y);
                position = new Vector3(worldPoint.X,
                    EffectHeightAt(worldPoint.X, worldPoint.Z) + info.Height,
                    worldPoint.Z);
            }

            int teamColor = info.TeamColor >= 0 ? info.TeamColor : target?.TeamColorIndex ?? 0;
            DrawVisualEffect(State.Visual.Presentation.Entity.VisualEffectDelta, new VisualEffectRequest(
                new VisualEffectKey(5, info.EffectId, 0, 0), modelPath, target,
                info.Attachment, position, worldPosition, info.Scale,
                info.Age, info.Death,
                new NVector4(info.ColorR, info.ColorG, info.ColorB, info.ColorA),
                teamColor, info.StandAfterBirth, info.AnimationName,
                info.AnimationProperties, info.EffectId, info.LifeSpan));
        }
    }

    private float EffectHeightAt(float worldX, float worldZ)
    {
        if (State.Visual.World.Entity.Map.Entity?.Terrain.Corners == null) return 0f;
        float height = MapWorldBuilder.SurfaceHeightAt(State.Visual.World.Entity.Map.Entity.Terrain, worldX, worldZ);
        if (State.Visual.TerrainBuilder != null
            && State.Visual.TerrainBuilder.TryGetWalkableHeight(worldX, worldZ, out float deck))
            height = Mathf.Max(height, deck);
        return height;
    }


    private void ReportVisualEffects(float delta)
    {
        State.Visual.Presentation.Entity.VisualEffectReportTimer += delta;
        if (State.Visual.Presentation.Entity.VisualEffectReportTimer < 2f) return;
        State.Visual.Presentation.Entity.VisualEffectReportTimer = 0f;
        if (State.Visual.Presentation.Entity.VisualEffects.Count == State.Visual.Presentation.Entity.VisualEffectReported) return;
        State.Visual.Presentation.Entity.VisualEffectReported = State.Visual.Presentation.Entity.VisualEffects.Count;
        Log.Info($"[FX] 在场特效 {State.Visual.Presentation.Entity.VisualEffects.Count}");
    }


    private void CollectUnitEffectVisuals()
    {
        for (int index = 0; index < State.Sim.AllUnits.Count; index++)
        {
            Unit unit = State.Sim.AllUnits[index];
            if (unit == null || !unit.Alive || unit.View.Root == null) continue;
            if (!unit.View.Root.Visible) continue;
            CollectBuffVisuals(unit);
            CollectPersistentArts(unit);
        }
    }


    private string StableEffectKey(string raw)
    {
        if (string.IsNullOrEmpty(raw)) return string.Empty;
        if (State.Visual.Presentation.Entity.StableEffectKeys.TryGetValue(raw, out string stable)) return stable;
        stable = string.Intern(raw);
        State.Visual.Presentation.Entity.StableEffectKeys[raw] = stable;
        return stable;
    }

    private void CollectBuffVisuals(Unit unit)
    {
        State.Visual.Presentation.Entity.UnitBuffVisuals.Clear();
        IReadOnlyList<ET.War3UnitVisualEffectInfo> effects = unit.EtVisualEffectItems;
        if (effects == null) return;
        foreach (ET.War3UnitVisualEffectInfo effect in effects)
            if (effect.Kind == 1) DrawBuffVisual(unit, effect);
        State.Visual.Presentation.Entity.UnitBuffVisuals.Clear();
    }

    private void DrawBuffVisual(Unit unit, ET.War3UnitVisualEffectInfo effect)
    {
        string modelPath = effect.ModelPath;
        if (string.IsNullOrWhiteSpace(modelPath)) return;
        string attachment = effect.Attachment;
        if (AlreadyDrawnForUnit(modelPath, attachment)) return;
        State.Visual.Presentation.Entity.UnitBuffVisuals.Add((modelPath, attachment));
        DrawVisualEffect(State.Visual.Presentation.Entity.VisualEffectDelta, new VisualEffectRequest(
            new VisualEffectKey(1, StableEffectKey(effect.Key), effect.Art, effect.AttachmentIndex),
            modelPath, unit, attachment, Vector3.Zero, false, 1f, effect.Age, false,
            NVector4.One, unit.TeamColorIndex, false, null, null, 0L));
    }

    private void DrawBuffVisual(Unit unit, ET.OpenWC3.Buff buff)
    {
        if (buff == null) return;
        string modelPath = buff.VisualModelPath;
        if (string.IsNullOrWhiteSpace(modelPath)) return;
        string attachment = buff.VisualAttachmentPoint;
        if (AlreadyDrawnForUnit(modelPath, attachment)) return;
        State.Visual.Presentation.Entity.UnitBuffVisuals.Add((modelPath, attachment));
        DrawVisualEffect(State.Visual.Presentation.Entity.VisualEffectDelta, new VisualEffectRequest(
            new VisualEffectKey(1, buff, 0, 0), modelPath, unit, attachment,
            Vector3.Zero, false, 1f, buff.VisualAgeSeconds, false, NVector4.One,
            unit.TeamColorIndex, false, null, null, 0L));
    }

    private bool AlreadyDrawnForUnit(string modelPath, string attachment)
    {
        foreach ((string model, string point) in State.Visual.Presentation.Entity.UnitBuffVisuals)
        {
            if (!string.Equals(model, modelPath, StringComparison.OrdinalIgnoreCase)) continue;
            if (!string.Equals(point, attachment, StringComparison.OrdinalIgnoreCase)) continue;
            return true;
        }
        return false;
    }

    private void CollectPersistentArts(Unit unit)
    {
        IReadOnlyList<ET.War3UnitVisualEffectInfo> effects = unit.EtVisualEffectItems;
        if (effects == null) return;
        foreach (ET.War3UnitVisualEffectInfo effect in effects)
        {
            if (effect.Kind < 2 || string.IsNullOrWhiteSpace(effect.ModelPath)) continue;
            DrawVisualEffect(State.Visual.Presentation.Entity.VisualEffectDelta, new VisualEffectRequest(
                new VisualEffectKey(effect.Kind, StableEffectKey(effect.Key),
                    effect.Art, effect.AttachmentIndex),
                effect.ModelPath, unit, effect.Attachment, Vector3.Zero, false, 1f,
                effect.Age, false, NVector4.One, unit.TeamColorIndex, false, null, null, 0L));
        }
    }

    private void DrawVisualEffect(float delta, in VisualEffectRequest request)
    {
        if (!State.Visual.Presentation.Entity.VisualEffects.TryGetValue(request.Key, out EntityRef<VisualEffectNode> reference)
            || reference.Entity is not { } reused || !IsReusable(reused, request))
        {
            FreeVisualEffectNode(reference);
            VisualEffectNode node = CreateVisualEffectNode(request);
            State.Visual.Presentation.Entity.VisualEffects[request.Key] = node;
            reference = node;
        }
        VisualEffectNode current = reference.Entity;
        current.LastSeenFrame = State.Visual.Presentation.Entity.VisualEffectFrame;
        if (current.Player != null) ApplyVisualEffectPose(current, request);
        TickVisualEffectEvents(current, delta);
    }

    private void TickVisualEffectEvents(VisualEffectNode node, float delta)
    {
        if (node?.Root == null || !IsInstanceValid(node.Root)) return;
        if (!node.EventsResolved)
        {
            node.EventsResolved = true;
            node.Events = ModelEventEmitterSystem.Create(ClientScene.Entity, node.Root);
        }
        node.Events.Entity?.Tick(HandleModelEvent, node.Root.IsVisibleInTree());
        if (!node.RibbonsResolved)
        {
            node.RibbonsResolved = true;
            node.Ribbons = MdxRibbonViewSystem.Create(ClientScene.Entity, node.Root, node.TeamColor, State.Visual.FogConfig);
        }
        node.Ribbons.Entity?.Tick(delta, node.Root.IsVisibleInTree());
    }

    private static bool IsReusable(VisualEffectNode node, in VisualEffectRequest request)
        => node != null && (node.Failed
            || (IsInstanceValid(node.Root)
                && node.TargetId == request.TargetId
                && string.Equals(node.Attachment, request.Attachment, StringComparison.OrdinalIgnoreCase)));

    private void FreeVisualEffectNode(EntityRef<VisualEffectNode> reference)
    {
        VisualEffectNode node = reference.Entity;
        if (node == null) return;
        if (node.Root != null && IsInstanceValid(node.Root)) node.Root.QueueFree();
        node.Dispose();
    }

    private VisualEffectNode CreateVisualEffectNode(in VisualEffectRequest request)
    {
        string path = PathResolve.ModelScene(request.ModelPath);
        PackedScene scene = Assets.LoadScene(path);
        if (scene == null)
        {
            if (State.Visual.Presentation.Entity.MissingEffectModels.Add(request.ModelPath))
                Log.Info($"[FX] 缺模型 {request.ModelPath}");
            VisualEffectNode failed = State.Visual.Presentation.Entity.AddChild<VisualEffectNode>();
            failed.Failed = true;
            return failed;
        }

        Node3D root = scene.Instantiate<Node3D>();
        if (root == null)
        {
            VisualEffectNode failed = State.Visual.Presentation.Entity.AddChild<VisualEffectNode>();
            failed.Failed = true;
            return failed;
        }
        ModelLibrary.ApplyMissingMaterials(root, path);
        UnitSceneComponent.EnsureFallbackMaterials(root);
        MapWorldBuilder.ApplyUnitTextureFilter(root);
        var tree = root.FindChild("AnimationTree", true, false) as AnimationTree;
        if (tree != null) tree.Active = false;

        VisualEffectNode node = State.Visual.Presentation.Entity.AddChild<VisualEffectNode>();
        node.Root = root;
        node.Player = root.FindChild("AnimationPlayer", true, false) as AnimationPlayer;
        node.TargetId = request.TargetId;
        node.Attachment = request.Attachment;
        root.Name = "fx_" + System.IO.Path.GetFileNameWithoutExtension(request.ModelPath);
        if (node.Player != null) node.Player.Autoplay = "";

        Unit attachTarget = request.TargetId != 0 ? PresentationById(request.TargetId) : null;
        if (attachTarget != null)
        {
            Node3D host = AttachmentPoints.Find(attachTarget.View.Root, request.Attachment)
                ?? attachTarget.View.Root;
            host.AddChild(root);
        }
        else
        {
            root.Position = request.Position;
            State.Visual.World.Entity.Root.AddChild(root);
        }

        ApplyVisualEffectTeamColor(node, request.TeamColor);
        ApplyVisualEffectColor(root, request.Color);
        State.Visual.FogConfig.ApplyTo(root);
        if (State.Visual.Presentation.Entity.VisualEffectLoadLogBudget > 0)
        {
            State.Visual.Presentation.Entity.VisualEffectLoadLogBudget--;
            Log.Info($"[FX] 载入 {path.Replace("res://extract/", "")}"
                + $"{(attachTarget == null ? "" : $" → {attachTarget.Type?.Name} 的 {request.Attachment}")}");
        }
        return node;
    }

    private void CollectWorldLineMissileVisuals()
    {
        ET.Scene client = ClientScene.Entity;
        ET.Client.War3VisualWorldComponent visual =
            client?.GetComponent<ET.Client.War3VisualWorldComponent>();
        if (visual == null) return;
        for (int index = 0; index < visual.Effects.Count; index++)
        {
            ET.War3WorldEffectInfo info = visual.Effects[index];
            if (info.Kind != (int)ET.War3WorldEffectKind.LineMissile) continue;
            if (string.IsNullOrWhiteSpace(info.ModelPath)) continue;
            Vector3 launchWorld = ToWorld(info.LaunchX, info.LaunchY);
            Vector3 targetWorld = ToWorld(info.TargetX, info.TargetY);
            float launchZ = EffectHeightAt(launchWorld.X, launchWorld.Z) + info.LaunchHeight;
            float targetZ = EffectHeightAt(targetWorld.X, targetWorld.Z) + info.ImpactHeight;
            Vector3 worldPosition = ToWorld(info.X, info.Y);
            worldPosition.Y = Mathf.Lerp(launchZ, targetZ, info.TravelProgress) + info.ArcOffset;
            float pitch = LineMissilePitch(info, launchZ, targetZ);
            DrawVisualEffect(State.Visual.Presentation.Entity.VisualEffectDelta, new VisualEffectRequest(
                new VisualEffectKey(6, info.EffectId, 0, 0), info.ModelPath, null, "",
                worldPosition, true, info.Scale, info.Age, false, NVector4.One,
                info.Team, false, "Stand", null, 0L, 0f, info.Yaw, pitch));
        }
    }

    private static void ApplyVisualEffectTeamColor(VisualEffectNode node, int teamColor)
    {
        if (node.TeamColor == teamColor) return;
        node.TeamColor = teamColor;
        UnitSceneComponent.ApplyTeamColorTo(node.Root, UnitSceneComponent.ColorOf(teamColor), teamColor);
    }

    private static void ApplyVisualEffectColor(Node3D root, NVector4 color)
    {
        if (color == NVector4.One) return;
        foreach (Node child in root.FindChildren("*", "MeshInstance3D", true, false))
        {
            if (child is not MeshInstance3D mesh || mesh.Mesh == null) continue;
            for (int surface = 0; surface < Math.Min(mesh.Mesh.GetSurfaceCount(), mesh.GetSurfaceOverrideMaterialCount()); surface++)
            {
                Material material = mesh.MaterialOverride
                    ?? mesh.GetSurfaceOverrideMaterial(surface)
                    ?? mesh.Mesh.SurfaceGetMaterial(surface);
                if (material is not ShaderMaterial shader) continue;
                var copy = (ShaderMaterial)shader.Duplicate();
                copy.SetShaderParameter("geoset_tint", new Color(color.X, color.Y, color.Z, 1f));
                copy.SetShaderParameter("layer_alpha", color.W);
                if (ReferenceEquals(mesh.MaterialOverride, material)) mesh.MaterialOverride = copy;
                else mesh.SetSurfaceOverrideMaterial(surface, copy);
            }
        }
    }

    private void ApplyVisualEffectPose(VisualEffectNode node, in VisualEffectRequest request)
    {
        node.Root.Scale = Vector3.One * Mathf.Max(0.001f, request.Scale);
        node.Root.Rotation = new Vector3(0f, request.Yaw, request.Pitch);
        if (request.WorldPosition) node.Root.Position = request.Position;

        string sequence = SelectEffectSequence(node, request);
        if (sequence == null) return;
        Animation animation = node.Player.GetAnimation(sequence);
        float age = Mathf.Max(0f, request.Age);
        float length = animation == null ? 0f : (float)animation.Length;

        if (request.StandAfterBirth && !request.Death)
        {
            string birth = FindEffectSequence(node.Player, "Birth", request.AnimationProperties);
            if (birth != null && string.Equals(sequence, birth, StringComparison.Ordinal)
                && length > 0f && age >= length)
            {
                string stand = FindEffectSequence(node.Player, "Stand", request.AnimationProperties);
                if (stand != null)
                {
                    sequence = stand;
                    animation = node.Player.GetAnimation(sequence);
                    length = animation == null ? 0f : (float)animation.Length;
                    age -= Mathf.Max(1f, length);
                }
            }
        }

        if (node.Sequence != sequence || node.Player.CurrentAnimation != sequence)
        {
            node.Sequence = sequence;
            node.Player.Play(sequence);
            node.Player.Pause();
        }

        bool loop = animation != null && animation.LoopMode != Animation.LoopModeEnum.None;
        float time = length <= 0f ? 0f : loop ? age % length : Mathf.Min(length, age);
        node.Player.Seek(time, true);

        if (request.EffectId == 0L) return;
        if (request.LifeSpan > 0f || loop || length <= 0f) return;
        if (age >= length && State.Visual.Presentation.Entity.ExpiredEffectIds.Add(request.EffectId))
            RequestEffectExpire(request.EffectId);
    }

    private static string SelectEffectSequence(VisualEffectNode node, in VisualEffectRequest request)
    {
        string key = (request.Death ? "death|" : "live|")
            + (request.PrimaryAnimation ?? "") + "|" + (request.AnimationProperties ?? "");
        if (node.SequenceKey == key && node.Sequence != null
            && node.Player.HasAnimation(node.Sequence)) return node.Sequence;
        node.SequenceKey = key;

        string found = request.Death
            ? FindEffectSequence(node.Player, "Death", request.AnimationProperties) : null;
        if (found == null && !string.IsNullOrEmpty(request.PrimaryAnimation))
            found = FindEffectSequence(node.Player, request.PrimaryAnimation, request.AnimationProperties);
        found ??= FindEffectSequence(node.Player, "Birth", request.AnimationProperties);
        found ??= FindEffectSequence(node.Player, "Stand", request.AnimationProperties);
        if (found == null)
        {
            string[] names = node.Player.GetAnimationList();
            found = names.Length > 0 ? names[0] : null;
        }
        node.Sequence = found;
        return found;
    }

    private static string FindEffectSequence(AnimationPlayer player, string primary, string properties)
    {
        if (player == null || string.IsNullOrEmpty(primary)) return null;
        string[] requested = SplitSequenceTokens(primary + " " + properties);
        if (requested.Length == 0) return null;

        string best = null;
        int bestMatches = -1;
        int bestExtra = int.MaxValue;
        foreach (string name in player.GetAnimationList())
        {
            string[] tokens = SplitSequenceTokens(name);
            if (tokens.Length == 0) continue;
            if (!string.Equals(tokens[0], requested[0], StringComparison.OrdinalIgnoreCase)) continue;
            int matches = 0;
            for (int index = 1; index < requested.Length; index++)
            {
                for (int candidate = 1; candidate < tokens.Length; candidate++)
                {
                    if (!string.Equals(tokens[candidate], requested[index],
                        StringComparison.OrdinalIgnoreCase)) continue;
                    matches++;
                    break;
                }
            }
            int extra = tokens.Length - matches;
            if (matches < bestMatches || (matches == bestMatches && extra >= bestExtra)) continue;
            best = name;
            bestMatches = matches;
            bestExtra = extra;
        }
        return best;
    }

    private static string[] SplitSequenceTokens(string value)
        => string.IsNullOrWhiteSpace(value)
            ? Array.Empty<string>()
            : value.Split(new[] { ' ', '\t', ',', '\r', '\n' },
                StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);


    private void PreloadPresentationResources()
    {
        int unitsBefore = State.Visual.Presentation.Entity.Preload.Entity.UnitTypeCount;
        int abilitiesBefore = State.Visual.Presentation.Entity.Preload.Entity.AbilityCount;
        int scenesBefore = State.Visual.Presentation.Entity.Preload.Entity.SceneCount;

        State.Visual.Presentation.Entity.Preload.Entity.Collect(State.Sim.AllUnits);
        foreach (string scene in State.Visual.Presentation.Entity.Preload.Entity.PendingScenes.ToArray()) Assets.LoadScene(scene);
        State.Visual.Presentation.Entity.Preload.Entity.ClearPending();

        Log.Info($"[PRELOAD] 单位类型 {State.Visual.Presentation.Entity.Preload.Entity.UnitTypeCount - unitsBefore}，"
            + $"技能 {State.Visual.Presentation.Entity.Preload.Entity.AbilityCount - abilitiesBefore}，"
            + $"模型 {State.Visual.Presentation.Entity.Preload.Entity.SceneCount - scenesBefore}");
    }

    private void RemoveUnseenVisualEffects()
    {
        State.Visual.Presentation.Entity.StaleVisualEffects.Clear();
        foreach (KeyValuePair<VisualEffectKey, EntityRef<VisualEffectNode>> pair in State.Visual.Presentation.Entity.VisualEffects)
        {
            VisualEffectNode node = pair.Value.Entity;
            if (node != null && node.LastSeenFrame == State.Visual.Presentation.Entity.VisualEffectFrame) continue;
            State.Visual.Presentation.Entity.StaleVisualEffects.Add(pair.Key);
        }
        foreach (VisualEffectKey key in State.Visual.Presentation.Entity.StaleVisualEffects)
        {
            if (!State.Visual.Presentation.Entity.VisualEffects.TryGetValue(key, out EntityRef<VisualEffectNode> stale)) continue;
            FreeVisualEffectNode(stale);
            State.Visual.Presentation.Entity.VisualEffects.Remove(key);
        }
        State.Visual.Presentation.Entity.StaleVisualEffects.Clear();
    }

    internal static (float Pitch, float Roll) ComputeUnitTerrainTilt(
        float worldX, float worldZ, float facing, float radius,
        float maxPitchDegrees, float maxRollDegrees, Func<float, float, float> heightAt)
    {
        float fixedPitch = maxPitchDegrees < 0f ? maxPitchDegrees * Mathf.Pi / 180f : 0f;
        float fixedRoll = maxRollDegrees < 0f ? maxRollDegrees * Mathf.Pi / 180f : 0f;
        if (radius <= 0.01f || heightAt == null) return (fixedPitch, fixedRoll);

        float sin = Mathf.Sin(facing);
        float cos = Mathf.Cos(facing);

        float forward = heightAt(worldX + radius * sin, worldZ - radius * cos);
        float backward = heightAt(worldX - radius * sin, worldZ + radius * cos);
        float right = heightAt(worldX + radius * cos, worldZ + radius * sin);
        float left = heightAt(worldX - radius * cos, worldZ - radius * sin);

        float maxPitch = Mathf.Pi / 180f * Mathf.Max(0f, maxPitchDegrees);
        float maxRoll = Mathf.Pi / 180f * Mathf.Max(0f, maxRollDegrees);
        float pitch = Mathf.Clamp(Mathf.Atan2(forward - backward, radius * 2f), -maxPitch, maxPitch);
        float roll = Mathf.Clamp(Mathf.Atan2(left - right, radius * 2f), -maxRoll, maxRoll);
        return (maxPitchDegrees < 0f ? fixedPitch : pitch, maxRollDegrees < 0f ? fixedRoll : roll);
    }
}

}
