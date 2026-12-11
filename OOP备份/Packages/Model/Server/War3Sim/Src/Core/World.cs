using System;
using System.Collections.Generic;
using ET.OpenWC3.War3Formats.Jass;
using ET.OpenWC3.Game;

namespace ET.OpenWC3;

// 世界 + 确定性主循环 (对标 §8.2: 固定步长同步模拟)


[EnableClass]
public sealed partial class World
{
    public const float TickSeconds = 0.05f;   // 20 tick/s 固定步长
    internal EntityRef<WorldEntity> WorldEntityRef;

    static WorldEntity FindWorldEntity(Scene scene)
    {
        foreach (Entity child in scene.Children.Values)
            if (child is WorldEntity existing) return existing;
        return null;
    }

    internal WorldEntity WorldEntityState => WorldEntityRef.Entity;

    internal War3WorldClockState ClockState =>
        WorldEntityState?.GetComponent<War3WorldClockState>() ?? SceneRef.Entity?.GetComponent<War3WorldClockState>();
    War3MapCompatibility _compatibility = War3MapCompatibility.Default;
    public War3MapCompatibility Compatibility
    {
        get => ClockState?.Compatibility ?? _compatibility;
        set { if (ClockState is { } state) state.Compatibility = value; else _compatibility = value; }
    }

    internal ET.StandalonePathing.Execution.NativeRelationClock MemberRelationClock
    {
        get => WorldEntityState?.GetComponent<War3RelationClock>()?.Clock;
        set
        {
            if (WorldEntityState?.GetComponent<War3RelationClock>() is { } clockState)
                clockState.Clock = value;
        }
    }
    internal bool NativeMemberRelationClockEnabled =>
        Transform.NativeMemberExecutionEnabled
        && ReleaseRelationClockEnabled;
    [StaticField]
    static readonly bool ReleaseRelationClockEnabled =
        Environment.GetEnvironmentVariable("OPENWC3_NATIVE_RELATION_CLOCK") == "1";
    internal bool NativeMemberRelationClockEventDriven =>
        ReleaseRelationClockEventDriven;
    [StaticField]
    static readonly bool ReleaseRelationClockEventDriven =
        Environment.GetEnvironmentVariable("OPENWC3_NATIVE_RELATION_CLOCK_DRIVE") == "events";
    // Called at the event-delivery boundary when a host event trace is available.
    // The movement-phase ordering must be supplied by that trace.
    // Diagnostic tick mapping: original event callbacks use separate deltas;
    // their order relative to the movement event is not established (EP424).
    internal float NativeMemberRelationClockFrameDelta =>
        ReleaseRelationClockFrameDelta;
    [StaticField]
    static readonly float ReleaseRelationClockFrameDelta =
        Environment.GetEnvironmentVariable("OPENWC3_NATIVE_RELATION_CLOCK_FRAME_DELTA") == "0.05"
            ? TickSeconds : 0.1f;
    public int Tick
    {
        get => ClockState?.Tick ?? _tick;
        internal set { if (ClockState is { } state) state.Tick = value; else _tick = value; }
    }
    int _tick;
    public EntityRef<Scene> SceneRef { get; internal set; }
    public void Publish<T>(T callback) where T : struct
    {
        if (SceneRef.Entity is { } scene) ET.EventSystem.Instance.Publish(scene, callback);
    }

    public void PublishDamageCallback<T>(T callback) where T : struct => Publish(callback);

    public void AttachScene(Scene scene)
    {
        SceneRef = scene;
        if (scene == null) return;
        WorldEntity worldEntity = FindWorldEntity(scene) ?? scene.AddChild<WorldEntity>();
        WorldEntityRef = worldEntity;
        War3TerrainState terrainState = scene.GetComponent<War3TerrainState>()
            ?? scene.AddComponent<War3TerrainState>();
        if (terrainState.Terrain == null)
        {
            terrainState.Terrain = new TerrainGrid(100, 100);
            terrainState.Terrain.FillDefault();
        }
        War3CollisionState collisionState = scene.GetComponent<War3CollisionState>()
            ?? scene.AddComponent<War3CollisionState>();
        collisionState.Terrain ??= terrainState.Terrain;
        CollisionSystem.EnsureCells(collisionState);
        War3PathingState pathing = scene.GetComponent<War3PathingState>() ?? scene.AddComponent<War3PathingState>();
        pathing.MovementBatch ??= new ET.OpenWC3.Pathing.CPrCluster(this);
        if (pathing.Work.Entity == null) pathing.Work = scene.AddComponent<ET.OpenWC3.Pathing.War3PathingWork>();
        _ = WorldEntityState.GetComponent<War3UnitLookupState>() ?? WorldEntityState.AddComponent<War3UnitLookupState>();
        _ = WorldEntityState.GetComponent<War3UiMemberIndexState>() ?? WorldEntityState.AddComponent<War3UiMemberIndexState>();
        _ = WorldEntityState.GetComponent<War3RelationIndexState>() ?? WorldEntityState.AddComponent<War3RelationIndexState>();
        _ = WorldEntityState.GetComponent<War3SpatialMirrorState>() ?? WorldEntityState.AddComponent<War3SpatialMirrorState>();
        _ = WorldEntityState.GetComponent<War3MechanismIndexState>() ?? WorldEntityState.AddComponent<War3MechanismIndexState>();
        War3FloatingTextPool floatPool = WorldEntityState?.GetComponent<War3FloatingTextPool>() ?? WorldEntityState.AddComponent<War3FloatingTextPool>();
        _ = WorldEntityState.GetComponent<War3EffectPool>() ?? WorldEntityState.AddComponent<War3EffectPool>();
        War3GuardTimerState guardTimer = WorldEntityState?.GetComponent<War3GuardTimerState>()
            ?? WorldEntityState.AddComponent<War3GuardTimerState>();
        guardTimer.Clock ??= new();
        War3RelationClock relationClock = WorldEntityState?.GetComponent<War3RelationClock>()
            ?? WorldEntityState.AddComponent<War3RelationClock>();
        relationClock.Clock ??= new();
        _ = WorldEntityState?.GetComponent<War3WorldVersions>() ?? WorldEntityState.AddComponent<War3WorldVersions>();
        if (worldEntity.GetComponent<War3WorldClockState>() is not { } clockState)
        {
            clockState = worldEntity.AddComponent<War3WorldClockState>();
            clockState.Tick = _tick;
            clockState.Compatibility = _compatibility;
            clockState.TimeOfDay = _timeOfDay;
        }
        _ = worldEntity.GetComponent<War3WorldScratchState>() ?? worldEntity.AddComponent<War3WorldScratchState>();
        _ = WorldEntityState?.GetComponent<War3DeathRules>() ?? WorldEntityState.AddComponent<War3DeathRules>();
        War3SimRandomState randomState = WorldEntityState?.GetComponent<War3SimRandomState>() ?? WorldEntityState.AddComponent<War3SimRandomState>();
        SeedRandomState(randomState);
        War3FogState state = scene.GetComponent<War3FogState>() ?? scene.AddComponent<War3FogState>();
        state.Terrain ??= terrainState.Terrain;
        if (state.Fog != null || state.Terrain == null) return;
        War3FogOfWar created = scene.AddComponent<War3FogOfWar, TerrainGrid>(state.Terrain);
        created.World = this;
        created.FogEnabled = true;
        created.MaskAllVisible = false;
        state.Fog = created;
    }
    public Scene Scene => SceneRef.Entity;
    public void BindCreatedUnit(UnitLegacy unit)
    {
        Scene scene = SceneRef.Entity;
        if (scene == null || unit == null) return;
        if (unit.SimulationId == 0) unit.SimulationId = Scratch.NextSimulationId++;
        War3SimUnitComponent units = scene.GetComponent<War3SimUnitComponent>();
        if (units == null) units = scene.AddComponent<War3SimUnitComponent>();
        War3UnitBridge.AddUnit(units, unit);
    }
    public JassGameNatives SceneJass => SceneRef.Entity?.GetComponent<War3ServerSimComponent>()?.Host?.Jass;
    public float Now => Tick * TickSeconds;
    public ET.StandalonePathing.Execution.NativeRelationClock GuardTimerClock
    {
        get => WorldEntityState?.GetComponent<War3GuardTimerState>()?.Clock;
        set
        {
            if (WorldEntityState?.GetComponent<War3GuardTimerState>() is { } state)
                state.Clock = value;
        }
    }
    internal bool InMovementEvent
    {
        get => StepState?.InMovementEvent ?? false;
        set { if (StepState is { } st) st.InMovementEvent = value; }
    }
    internal bool IsStepping
    {
        get => StepState?.IsStepping ?? false;
        set { if (StepState is { } st) st.IsStepping = value; }
    }
    internal float MovementEventDelta
    {
        get => StepState?.MovementEventDelta ?? 0f;
        set { if (StepState is { } st) st.MovementEventDelta = value; }
    }
    internal int MovementTick => NativeMovementEventsEnabled && IsStepping
        ? InMovementEvent ? Scratch.MovementEventTick : Tick * 5 / 3 : Tick;
    internal bool NativeMovementEventsEnabled => MovementBatch.NativeRequestPumpEnabled
        && Transform.NativeMemberExecutionEnabled && !NativeMemberRelationClockEnabled
        && ReleaseMovementEventsEnabled;
    [StaticField]
    static readonly bool ReleaseMovementEventsEnabled =
        Environment.GetEnvironmentVariable("OPENWC3_NATIVE_MEMBER_EVENTS") != "0";
    double _timeOfDay = 12;
    // AIct 临时改变可见时刻，但底层昼夜钟仍继续推进；效果结束后自然回到当前时刻。
    public double TimeOfDay
    {
        get => TimeOfDayOverride ?? ClockState?.TimeOfDay ?? _timeOfDay;
        set
        {
            double normalized = ((value % 24) + 24) % 24;
            if (ClockState is { } state) state.TimeOfDay = normalized; else _timeOfDay = normalized;
        }
    }
    public double? TimeOfDayOverride
    {
        get => ClockState?.TimeOfDayOverride;
        set { if (ClockState is { } state) state.TimeOfDayOverride = value; }
    }
    public bool IsDay => TimeOfDay >= 6 && TimeOfDay < 18;
    public bool IsNight => !IsDay;

    public List<UnitLegacy> Units
    {
        get
        {
            Scene scene = SceneRef.Entity;
            if (scene == null)
                throw new InvalidOperationException("World.Units accessed before AttachScene");
            War3SimUnitComponent state = scene.GetComponent<War3SimUnitComponent>();
            if (state == null)
            {
                state = scene.AddComponent<War3SimUnitComponent>();
            }
            War3WorldUnits units = state.WorldUnits.Entity;
            if (units == null)
            {
                units = WorldEntityState.AddComponent<War3WorldUnits>();
                state.WorldUnits = units;
            }
            return units.Items;
        }
    }
    public List<FloatingText> Floats
    {
        get
        {
            War3FloatingTextPool pool = WorldEntityState?.GetComponent<War3FloatingTextPool>();
            return pool?.Items ?? throw new InvalidOperationException("World.Floats accessed before AttachScene");
        }
    }
    // Dedicated book stream. Native stream 31 seed/other consumers remain under audit.
    // Combat spell reactions use their own native random stream (675f70, index 16).
    // Bash proc selection draws from native stream 3, independently of visuals.
    // Other stream-3 consumers and native game seed derivation remain under audit.
    // CAbilityStoneSkin draws from native stream 29.
    // BUdd initial damage phase uses native stream 22 (5ca360 -> 675f70).
    // Aloc patrol draws use native stream 27; engine seed distribution remains under audit.
    (Vec2 Min,Vec2 Max)? _playableBounds;
    public (Vec2 Min,Vec2 Max) PlayableBounds=>_playableBounds??(
        new Vec2(Terrain.OriginX,Terrain.OriginY),
        new Vec2(Terrain.OriginX+Terrain.Width*Terrain.CellSize,Terrain.OriginY+Terrain.Height*Terrain.CellSize));
    // YDWE wraps the whole native damage entry, including nested non-damage events.
    public EventContext CurrentDamageDispatch
    {
        get => Scratch?.CurrentDamageDispatch;
        internal set { if (Scratch is { } scratch) scratch.CurrentDamageDispatch = value; }
    }
    // Simulation observers need committed payment, before SpellEffect triggers
    // can mutate mana again. This is independent of the configured spell Cost.
    internal void NotifySpellManaPaid(Ability ability,float amount)
    {
        if (SceneRef.Entity is { } scene)
            ET.EventSystem.Instance.Publish(scene, new War3SpellManaPaid { Ability = ability, Amount = amount });
    }
    // Headless 不消费伤害飘字等纯表现对象；投射物和技能 Effect 仍正常参与模拟。
    public bool PresentationEnabled
    {
        get => WorldConfigState?.PresentationEnabled ?? true;
        set { if (WorldConfigState is { } wc) wc.PresentationEnabled = value; }
    }
    /// <summary>
    /// 「伤害数字显示」(2026-10-24 玩家全局设置, 默认关闭)。
    /// 开启后, 非暴击、非魔法的普通伤害也会补一条朴素数字(见
    /// <see cref="FloatingText.ShowOrdinaryDamage"/> 与 Health.TakeDamageCore 的触发点)。
    /// ★ 状态放在 World 上是因为 Core 层看不到玩家设置(OpenWC3.Game 的 GameUserSettings
    ///   是 internal); Game 层在换图与改开关时写入, 这里只读。
    /// </summary>
    public bool ShowOrdinaryDamageNumbers
    {
        get => WorldConfigState?.ShowOrdinaryDamageNumbers ?? false;
        set { if (WorldConfigState is { } wc) wc.ShowOrdinaryDamageNumbers = value; }
    }
    // 0=关闭；诊断/压力测试可按固定 tick 周期检查空间注册表一致性。
    // 地图级 Gameplay Constants。正式地图启动时覆盖为 map-first 加载结果。
    War3GameplayConfig? _gameplayConfig;

    public War3GameplayConfig? GameplayConfigOrNull => GameplayConfigState?.Config ?? _gameplayConfig;

    public War3GameplayConfig GameplayConfig
    {
        get=>GameplayConfigState?.Config??_gameplayConfig??War3GameplayConfig.ForEdition(Compatibility.Edition);
        set
        {
            _gameplayConfig = value;
            War3GameplayConfigState configState = GameplayConfigState;
            if (configState != null) configState.Config = value;
        }
    }

    EntityRef<War3GameplayConfigState> _gameplayConfigState;
    EntityRef<War3WorldConfigState> _worldConfigState;
    EntityRef<War3StepState> _stepState;

    internal War3StepState StepState
    {
        get
        {
            Scene scene = SceneRef.Entity;
            if (scene == null)
                return null;
            if (_stepState.Entity == null)
            {
                War3StepState created = scene.GetComponent<War3StepState>();
                if (created == null)
                    created = scene.AddComponent<War3StepState>();
                _stepState = created;
            }
            return _stepState.Entity;
        }
    }
    EntityRef<War3WorldScratchState> _worldScratchState;

    internal War3WorldScratchState Scratch
    {
        get
        {
            Scene scene = SceneRef.Entity;
            if (scene == null)
                throw new InvalidOperationException("World.Scratch accessed before AttachScene");
            if (_worldScratchState.Entity == null)
                _worldScratchState = WorldEntityRef.Entity?.GetComponent<War3WorldScratchState>()
                    ?? throw new InvalidOperationException("World.Scratch accessed before WorldEntity attached");
            return _worldScratchState.Entity;
        }
    }

    internal War3ScriptEnvironmentState ScriptEnvironmentState =>
        WorldEntityState?.GetComponent<War3ScriptEnvironmentState>()
        ?? WorldEntityState?.AddComponent<War3ScriptEnvironmentState>();

    internal War3TimedTextState TimedTextState =>
        WorldEntityState?.GetComponent<War3TimedTextState>()
        ?? WorldEntityState?.AddComponent<War3TimedTextState>();

    internal War3DialogState DialogState =>
        WorldEntityState?.GetComponent<War3DialogState>()
        ?? WorldEntityState?.AddComponent<War3DialogState>();

    internal TerrainGrid FogTerrain
    {
        get
        {
            War3FogState fogState = FogState;
            return fogState?.Terrain;
        }
        set
        {
            War3FogState fogState = FogState;
            if (fogState != null) fogState.Terrain = value;
        }
    }

    EntityRef<War3FogState> _fogStateRef;

    War3FogState FogState
    {
        get
        {
            Scene scene = SceneRef.Entity;
            if (scene == null)
                return null;
            if (_fogStateRef.Entity == null)
                _fogStateRef = scene.GetComponent<War3FogState>();
            return _fogStateRef.Entity;
        }
    }

    War3WorldConfigState WorldConfigState
    {
        get
        {
            Scene scene = SceneRef.Entity;
            if (scene == null)
                return null;
            if (_worldConfigState.Entity == null)
            {
                War3WorldConfigState created = WorldEntityState?.GetComponent<War3WorldConfigState>();
                if (created == null)
                    created = WorldEntityState.AddComponent<War3WorldConfigState>();
                _worldConfigState = created;
            }
            return _worldConfigState.Entity;
        }
    }

    War3GameplayConfigState GameplayConfigState
    {
        get
        {
            Scene scene = SceneRef.Entity;
            if (scene == null)
                return null;
            if (_gameplayConfigState.Entity == null)
                _gameplayConfigState = scene.GetComponent<War3GameplayConfigState>();
            return _gameplayConfigState.Entity;
        }
    }
    // MiscData.txt [Misc] 全局尸体腐化时长; 单位入世时套用, 否则训练/脚本单位
    // 留在组件默认值上, 尸体几秒就消失, 复活类技能 (AHre) 拿不到尸体。
    public float DefaultDecayTime
    {
        get => WorldConfigState?.DefaultDecayTime ?? 2f;
        set { if (WorldConfigState is { } wc) wc.DefaultDecayTime = value; }
    }
    public float DefaultBoneDecayTime
    {
        get => WorldConfigState?.DefaultBoneDecayTime ?? 88f;
        set { if (WorldConfigState is { } wc) wc.DefaultBoneDecayTime = value; }
    }
    public ET.OpenWC3.Game.War3DeathConfig? DeathConfig
    {
        get
        {
            if (WorldEntityState?.GetComponent<War3DeathRules>() is { } rules)
                return rules.Config;
            return null;
        }
        set
        {
            if (WorldEntityState?.GetComponent<War3DeathRules>() is { } rules)
                rules.Config = value;
        }
    }
    // 原版按击杀者玩家的 SHARED_XP 联盟关系筛选接收英雄。无 JASS 玩家表的
    // 纯模拟场景退化为同一战斗阵营；JASS runtime 会覆盖为玩家联盟查询。

    // Team 是地图槽位的静态分组；JASS 的 SetPlayerAlliance 则是可在运行期改变、
    // 且具有方向性的玩家关系。纯模拟仍以 Team 为默认，地图 runtime 会覆盖此查询。
    // UnitLegacy AI context lives in the JASS host; pure simulation defaults to players.

    // 47ff50 reads game difficulty and the player's AI easy-mode bit separately.





    // Buffs may retain a caster player number after that unit changes owner
    // or is removed. The map host supplies its directional PASSIVE relation.

    // Directional command authority is independent of PASSIVE and shared vision.


    // Directional shared/forced vision (alliance types 5/9). Detection uses
    // the donor's direct relation to the recipient, without transitive sharing.

    // The map host owns unit-specific UnitShareVision grants. Ownership changes
    // must rebuild alliance vision without copying another unit's private grants.
    // Game.dll 67c450 / alliance type 4: directional spell sharing, independent
    // of PASSIVE. Standalone simulations have no player alliance table.


    // Reapply owner research after a one-way conversion installs a new type.
    // Apply map-owned availability before a newly attached ability starts running.
    // Morphing uses the host's same player balances and live food accounting.
    // Corpse revival restores type food through the host's live player ledger.
    // 背包实体由 JASS runtime 持有；CMoveReq 只读查询，避免在 Core 再造第二份状态。
    // The host owns item handles. Standalone simulations still copy their
    // aggregate equipment contribution without sharing mutable item state.

    // Native inventory death cleanup runs in phase 4, before death notification.
    // The host owns player balances; Transmute supplies gross conversion income.
    // Asal supplies resource type (1 gold / 2 lumber) and gross integer quantum.
    // The target owns the timed Buns process; resource state belongs to the
    // JASS host. Shared by explicit Auns orders and the AMAI command pipeline.

    // Arep is a data-driven ability, while repair resource ownership lives in the
    // map/JASS player table. This bridge installs the same sustained order used by
    // manual repair, so autocast never forks a second repair implementation.
    // Presentation notification only. The missile has completed exactly one
    // simulation lifetime; listeners may retain a visual, never its damage step.
    // 原生范围技能与树木/可破坏物交互由 JASS 世界持有；模拟层只发布确定性范围请求。
    // 按单位 typeId 生成完整物编单位(由持有 War3ObjectData 的装配层注入)。
    // 召唤/转化类技能需要它; 模拟层自己没有物编数据。
    public Func<string,int,Vec2,UnitLegacy> CreateUnitById { get; set; }
    // 自然之力只消耗有限棵树，并在每棵树的位置生成一个树人。可破坏物实体仍由
    // JASS runtime 持有，核心模拟只接收被实际消耗的树木位置。
    // Validate the widget, install the spell effect, then dispatch tree death.
    // 单位集合变异计数: Spawn/移除/死亡/复活/变身/PlayerId 变更时递增,
    // 供按玩家 typed-count 等缓存做整体失效 (漏一处会被逐位一致 A/B 抓出)。
    War3WorldVersions Versions => WorldEntityState?.GetComponent<War3WorldVersions>();
    public long UnitVersion { get => Versions?.Unit ?? 0; internal set { if (Versions is { } versions) versions.Unit = value; } }
    public void BumpUnitVersion() => UnitVersion++;
    public long UnitCollectionVersion { get => Versions?.UnitCollection ?? 0; internal set { if (Versions is { } versions) versions.UnitCollection = value; } }
    public long UnitOwnershipVersion { get => Versions?.UnitOwnership ?? 0; internal set { if (Versions is { } versions) versions.UnitOwnership = value; } }
    public long UnitTypeNameVersion { get => Versions?.UnitTypeName ?? 0; internal set { if (Versions is { } versions) versions.UnitTypeName = value; } }
    public long BuildingMembershipVersion { get => Versions?.BuildingMembership ?? 0; internal set { if (Versions is { } versions) versions.BuildingMembership = value; } }
    public long RescueMembershipVersion { get => Versions?.RescueMembership ?? 0; internal set { if (Versions is { } versions) versions.RescueMembership = value; } }
    public long PresentationMembershipVersion { get => Versions?.PresentationMembership ?? 0; internal set { if (Versions is { } versions) versions.PresentationMembership = value; } }
    internal void OnUnitCollectionChanged()
    { UnitCollectionVersion++;BumpUnitVersion();BumpPresentationMembershipVersion(); }
    // Presentation membership ignores health, ownership and name changes.
    internal void BumpPresentationMembershipVersion() => PresentationMembershipVersion++;

    public TerrainGrid Terrain
    {
        get => SceneRef.Entity?.GetComponent<War3TerrainState>()?.Terrain;
        set
        {
            if (SceneRef.Entity?.GetComponent<War3TerrainState>() is { } state)
                state.Terrain = value;
            if (SceneRef.Entity?.GetComponent<War3CollisionState>() is { } collision)
            {
                collision.Terrain = value;
                CollisionSystem.EnsureCells(collision);
            }
        }
    }
    internal War3PathingState PathingState => SceneRef.Entity?.GetComponent<War3PathingState>();
    public ET.OpenWC3.Pathing.CProximityMap PathingMap { get => PathingState?.PathingMap; set { if (PathingState is { } s) s.PathingMap = value; } }
    public ET.OpenWC3.Pathing.CLrPathingSys CLrPathingSys { get => PathingState?.CLrPathingSys; set { if (PathingState is { } s) s.CLrPathingSys = value; } }
    public ET.OpenWC3.Pathing.CLrPathingAcc CLrPathingAcc { get => PathingState?.CLrPathingAcc; set { if (PathingState is { } s) s.CLrPathingAcc = value; } }
    public ET.OpenWC3.Pathing.War3PathingWork PathingWork
    {
        get => PathingState?.Work.Entity;
        set { if (PathingState is { } s) s.Work = value; }
    }
    public IExternalUnitStateSource ExternalUnitStateSource { get; set; }

    public ET.OpenWC3.Pathing.CPrCluster MovementBatch { get => PathingState?.MovementBatch; set { if (PathingState is { } s) s.MovementBatch = value; } }
    public War3FogOfWar FogOfWar
    {
        get => SceneRef.Entity?.GetComponent<War3FogState>()?.Fog;
        set
        {
            if (SceneRef.Entity is not { } scene) return;
            War3FogState state = scene.GetComponent<War3FogState>() ?? scene.AddComponent<War3FogState>();
            state.Fog = value;
        }
    }
    public System.Random Rng
    {
        get
        {
            War3SimRandomState state = RandomState;
            return state != null ? state.Rng : throw new InvalidOperationException("World.Rng accessed before AttachScene");
        }
    }

    public ET.StandalonePathing.Core.NativeScriptRandom ScriptRandom
    {
        get
        {
            War3SimRandomState state = RandomState;
            return state != null ? state.ScriptRandom : throw new InvalidOperationException("World.ScriptRandom accessed before AttachScene");
        }
    }

    public ET.StandalonePathing.Core.NativeRng SpellBookRng
    {
        get
        {
            War3SimRandomState state = RandomState;
            return state != null ? state.SpellBookRng : throw new InvalidOperationException("World.SpellBookRng accessed before AttachScene");
        }
    }

    public ET.StandalonePathing.Core.NativeRng CombatSpellRng
    {
        get
        {
            War3SimRandomState state = RandomState;
            return state != null ? state.CombatSpellRng : throw new InvalidOperationException("World.CombatSpellRng accessed before AttachScene");
        }
    }

    public ET.StandalonePathing.Core.NativeRng AttackProcRng
    {
        get
        {
            War3SimRandomState state = RandomState;
            return state != null ? state.AttackProcRng : throw new InvalidOperationException("World.AttackProcRng accessed before AttachScene");
        }
    }

    public ET.StandalonePathing.Core.NativeRng HardenedSkinRng
    {
        get
        {
            War3SimRandomState state = RandomState;
            return state != null ? state.HardenedSkinRng : throw new InvalidOperationException("World.HardenedSkinRng accessed before AttachScene");
        }
    }

    public ET.StandalonePathing.Core.NativeRng DeathDecayRng
    {
        get
        {
            War3SimRandomState state = RandomState;
            return state != null ? state.DeathDecayRng : throw new InvalidOperationException("World.DeathDecayRng accessed before AttachScene");
        }
    }

    public ET.StandalonePathing.Core.NativeRng LocustSwarmRng
    {
        get
        {
            War3SimRandomState state = RandomState;
            return state != null ? state.LocustSwarmRng : throw new InvalidOperationException("World.LocustSwarmRng accessed before AttachScene");
        }
    }

    readonly int _seed;
    EntityRef<War3SimRandomState> _randomState;

    void SeedRandomState(War3SimRandomState state)
    {
        state.Rng ??= new Random(_seed);
        state.ScriptRandom ??= new ET.StandalonePathing.Core.NativeScriptRandom(unchecked((uint)_seed));
        state.SpellBookRng ??= new ET.StandalonePathing.Core.NativeRng(unchecked((uint)_seed));
        state.CombatSpellRng ??= new ET.StandalonePathing.Core.NativeRng(unchecked((uint)_seed));
        state.AttackProcRng ??= new ET.StandalonePathing.Core.NativeRng(unchecked((uint)_seed));
        state.HardenedSkinRng ??= new ET.StandalonePathing.Core.NativeRng(unchecked((uint)_seed));
        state.DeathDecayRng ??= new ET.StandalonePathing.Core.NativeRng(unchecked((uint)_seed));
        state.LocustSwarmRng ??= new ET.StandalonePathing.Core.NativeRng(unchecked((uint)_seed));
    }

    War3SimRandomState RandomState
    {
        get
        {
            Scene scene = SceneRef.Entity;
            if (scene == null)
                return null;
            if (_randomState.Entity == null)
            {
                War3SimRandomState created = WorldEntityState?.GetComponent<War3SimRandomState>() ?? WorldEntityState.AddComponent<War3SimRandomState>();
                SeedRandomState(created);
                _randomState = created;
            }
            return _randomState.Entity;
        }
    }

    EntityRef<War3HeroCreationCountsState> _heroCreationCountsState;

    internal Dictionary<string, int> HeroTypeCreationCounts
    {
        get
        {
            Scene scene = SceneRef.Entity;
            if (scene == null)
                throw new InvalidOperationException("World.HeroTypeCreationCounts accessed before AttachScene");
            if (_heroCreationCountsState.Entity == null)
                _heroCreationCountsState = scene.GetComponent<War3HeroCreationCountsState>()
                    ?? scene.AddComponent<War3HeroCreationCountsState>();
            return _heroCreationCountsState.Entity.Counts;
        }
    }

    public World(int seed)
    {
        ET.OpenWC3.Pathing.PathingHooks.Install();
        _seed = seed;
    }

    // 地图 WPM 往往晚于 war3mapUnits.doo 加载。替换寻路网格时必须同时重建
    // 碰撞层和 Presence；否则已经 Spawn 的地图单位只会挡执行移动，却对 A* 隐形。


    // CreateUnit's CUnit placement slot resolves a mobile unit before its
    // Presence is registered. Keep Spawn as the raw host insertion for map
    // bootstrap and controlled overlap fixtures.



















    // 每玩家主工人列表 (生成序, 与 Units 相对顺序一致): AI 每 tick 的建工
    // 跟踪扫描只遍历本列表, 终判谓词仍在扫描处逐项评估。
    [StaticField]
    internal static readonly HashSet<string> PrimaryWorkerTypes = new(
        StringComparer.OrdinalIgnoreCase) { "hpea", "opeo", "uaco", "ewsp" };
    public List<UnitLegacy> PrimaryWorkersOf(int playerId)
    {
        List<UnitLegacy>[] slots = Scratch.PrimaryWorkersByPlayer;
        List<UnitLegacy> list = playerId >= 0 && playerId < War3WorldScratchState.PrimaryWorkerSlotCount
            ? slots[playerId] : null;
        if (list != null) return list;
        list = new List<UnitLegacy>();
        if (playerId >= 0 && playerId < War3WorldScratchState.PrimaryWorkerSlotCount)
            slots[playerId] = list;
        return list;
    }
    internal void TrackPrimaryWorkerSpawn(UnitLegacy u)
    {
        if (u.TypeId == null || !PrimaryWorkerTypes.Contains(u.TypeId)) return;
        if ((uint)u.PlayerId >= War3WorldScratchState.PrimaryWorkerSlotCount) return;
        PrimaryWorkersOf(u.PlayerId).Add(u);
    }

    // 一个确定性 tick: 步进活单位 → 腐化死单位 → 步进效果 → 帧末安全点清理


    internal void ApplyExternalUnitStates()
    {
        IExternalUnitStateSource source = ExternalUnitStateSource;
        if (source == null) return;
        int count = Units.Count;
        for (int index = 0; index < count; index++)
        {
            UnitLegacy unit = Units[index];
            if (unit == null || !unit.ExternalMovement) continue;
            if (!source.TryGetState(unit.SimulationId, out Vec2 position, out float facing)) continue;
            unit.ApplyExternalPosition(position);
            unit.Transform.SetFacing(facing);
        }
    }



    // JASS RemoveUnit: 静默移除 (无 UnitDies), 立即从存活查询消失, 帧末彻底清理 (触发 UnitRemoved)




    // SetUnitPosition / explicit teleport path. Game.dll CUnit vtable +0x180
    // temporarily removes spatial registration, runs the legal-position query,
    // then reattaches. Ordinary movement must
    // not call this; its contact decisions belong to MovementRequest.


    // 运行中修改 CollisionSize/MovementType/IsBuilding 等空间分类前后，必须用旧分类摘链、
    // 再用新分类重挂。直接改字段会把 Collision/Presence 留在旧层或旧 footprint 中。











    // 死亡单位不再参与空间查询。过去普通尸体虽然会被 Alive 过滤，不会真的挡路，
    // 但 Collision/Presence 节点要等完整腐化后才回收；兵线持续死亡时会留下大量
    // 无效链节点。死亡当帧摘链，英雄/重生单位复活时再按新位置确定性重挂。


    // Aast's shared revive callback invokes the CUnit position slot while
    // still dead (677ef0 -> 67c4d0 -> 67a920 -> 633ec0). Resolve before
    // re-registering Presence; failed searches preserve the corpse position.




    // ShowUnit(false): 66abd0 -> +14c/6334d0 disables Presence-B and
    // removes PathTex regions. Preserve the independent SetUnitPathing state.





}


