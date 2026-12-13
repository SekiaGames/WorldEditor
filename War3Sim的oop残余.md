# War3Sim 的 OOP 残余（Launcher）

## 0. 工作交接（新会话从这里开始）

交接时间：2026-12-13。当前 Launcher `49c8bc84`、根仓库 `8b5750d`，两边工作区均干净。

### 已完成到哪

- 最后成功冒烟：第 110 轮检查点（`/tmp/smoke_checkpoint_110.log`）：`EXIT=0`、`EXC=0`、`冒烟结束`×2。
- `OOP备份` 最后刷新也是第 110 轮：**361 个文件 / 54,131 行**（运行时技能装配 19,263 行）。
- 第 110 轮之后已迁移 12 个切片，**只有 `dotnet build` 0 Error(s) 验证，尚未冒烟**：GrabTree、Impale、CorrosiveBreath、EatTree、CorruptionOrb、PhaseShift、PhoenixFire、ItemRegeneration、Sanctuary、SpiritLink、IllusionModifier、BlizzardDot。
- 第 120 轮检查点必须用 BootyBay 冒烟覆盖上面 12 个切片，并刷新 `OOP备份` 与本文档（快照会包含新增 `Unit*State` 组件后的行数变化，新组件本身不进快照）。

### 每轮固定流程

1. 扫描候选（在 `Launcher/` 下执行）：

```bash
python3 - <<'PY'
import os,re
root='Packages/Model/Server/War3Sim/GameCore/L3_Simulation/Simulation/Configuration'
for f in sorted(os.listdir(root)):
    if not f.endswith('.cs'): continue
    s=open(os.path.join(root,f),encoding='utf-8').read()
    for m in re.finditer(r'class\s+(\w+)\b[^{]*\{',s):
        name=m.group(1); start=m.end(); depth=1; i=start
        while i<len(s) and depth:
            if s[i]=='{': depth+=1
            elif s[i]=='}': depth-=1
            i+=1
        body=s[start:i]
        fields=re.findall(r'^\s+(?!readonly)(?:float|int|bool|double|string|List<[^>]+>|Dictionary<[^>]+>|Vector\w*)\s+(_\w+)(?:\s*[=;])',body,re.M)
        if fields: print(f'{f}: {name}: '+', '.join(fields))
PY
```

2. 选一个类，先 `grep` 它的外部引用与 Tick 分派，确认状态语义（单实例还是可叠加）。
3. 新建组件 `Packages/Model/Server/War3Sim/Src/Units/Components/Unit*State.cs`；可叠加的用 `Dictionary<Ability, ...>` 或 `HashSet<Ability>` 按 Buff 实例键控，单实例才用标量。
4. 新建系统 `.../Simulation/Configuration/*System.cs`：`OnBuffAdd`/`OnBuffRemove`/`Refresh`/`Tick` 从类里搬进来，系统里做 `Owner?.EcsUnit?.GetComponent<>() ?? AddComponent<>()`。
5. 类里只留只读构造值、名称/驱散开关、转发方法；构造参数改 `readonly`；`protected` 基类成员（`RefreshExpiration`、`Extend`、`ObjectDataArtLifeSpan` 等）用 `internal` 包装暴露。
6. 构建并只看汇总行：`dotnet build Launcher.csproj -v q 2>&1 | grep -E "error|Error\(s\)"`，必须是 `0 Error(s)`。
7. 提交两笔：Launcher 代码一笔；根仓库的 `War3Sim的oop残余.md` 一笔。
8. 只有第 10 轮检查点才刷新 `OOP备份` 并跑冒烟（命令见第 6 节）。

### 已知坑

- `State` 是引用计数的：同一单位多个同类 Buff 实例时，每个实例的 `Add`/`Remove` 必须配对，否则状态清不干净；这类一律按实例键控，不要用单位级 bool。
- Buff 是 `internal` 时系统也要 `internal`，否则 `CS0051`；组件里若用 `Dictionary<internal 类型, ...>` 会报 `CS0052`，键统一用 `Ability`。
- 新建组件前先 `grep "class UnitXxxState"`：曾把既有 `UnitSleepState`（`CAbilitySleepAlways` 使用）误覆盖，后来用 `UnitSleepBuffState` 区分。
- `AbilityDispatch` 里内联的 Tick 逻辑要整段搬进系统，注意保留原有 `return`/到期调用差异（如 LiquidFire 不在 Tick 末尾调 `TickExpiration`）。
- 构建验证不能用 `grep "error CS"`，`ET0111` 这类分析器错误会漏判；统一看 `0 Error(s)`。

### 下一步候补

扫描当前命中、可直接接着做的：

- `RuntimeIncinerateBuff`：`_stacks`（层数叠加）。
- `RuntimeBlizzardTimedBuff`：基类 `Deadline` 与 `RuntimeBlizzardMarkerBuff.Damage`（三个 Blizzard Buff 共享时间轴，需按实例键控或整体设计）。
- `RuntimeHexBuff`：`_sourceNormalDuration`/`_sourceHeroDuration`（当前保留为转移上下文，若要彻底清掉需改成不可变上下文对象）。
- Ability 侧仍有大量可变状态：`RuntimeImmolationAbility._intervalRemaining`、`RuntimeCloudOfFogAbility._remaining/_scanTimer`、`RuntimeBlightGrowthAbility._currentRadius/_timer`、`RuntimeMirrorImageAbility` 的待生成队列、`RuntimeMonsoonDrainAbility._phase/_due` 等。
- 完整命中列表以第 1 步扫描输出为准。

### 关键文件

- 组件目录：`Launcher/Packages/Model/Server/War3Sim/Src/Units/Components/`
- 系统与 Runtime 类：`Launcher/Packages/Model/Server/War3Sim/GameCore/L3_Simulation/Simulation/Configuration/`
- Tick/死亡/施法分派：`Launcher/Packages/Model/Server/War3Sim/Src/Abilities/AbilityDispatch.cs`
- 生命周期分派：`Launcher/Packages/Model/Server/War3Sim/Src/Skills/AbilityDispatchSystem.cs`
- 快照：`OOP备份/`（其 `README.md` 有分区统计）

## 1. 判断标准

只按形状判断：

- **已 ECS**：`Entity`/`Component`（`[ComponentOf]`，挂在 `WorldEntity`/`Unit`/`Scene` 上）、`AEvent`/`EventSystem`、`enum`、`struct`（数据载体）、`static class` 扩展方法（行为）、`readonly` 数据常量（`[StaticField]`）。
- **OOP 残余**：普通 `class`，尤其是带继承链、用 `new` 构造、用字段保存状态、方法直接改自身状态的类型。
- War3 游戏逻辑最终必须 ECS 化或转插件；只有引擎/第三方边界、协议结构、原生内存布局镜像可以保留。

行为落在 `[EntitySystemOf]` 系统、`[Event]` 处理器或扩展方法；`Entity` 上只放字段。分析器强制：`ET0006`、`ET0007`/`ET0010`、`ET0011`、`ET0014`、`ET0024`、`ET0032`、`ET0204`（record 为 error）、`CCD001`（禁止声明 class）。

### 验证节奏（2026-12-13 起）

- 每 10 轮执行一次：同步 `OOP备份`、执行 `测试流程.md` 的 BootyBay 冒烟。
- 其余 9 轮只要求 `dotnet build Launcher.csproj` 为 0 error，不跑冒烟、不刷新 `OOP备份`。
- 构建验证看汇总行的 `0 Error(s)`，不能只用 `grep "error CS"`：`ET0111` 等分析器错误不带该前缀，会漏判。
- 冒烟检查点必须覆盖自上次成功冒烟以来的全部改动。
- 首轮起步要执行冒烟。


## 2. Launcher 现状（2026-12-12）

**仿真层**

- `WorldEntity`：41 个 `[ComponentOf(typeof(WorldEntity))]` 组件承接世界状态（事件订阅、特效池、采集认领、物品放置、午夜/时钟、目标/排斥/集结点成员、英雄选择序、掉落表、对话/定时文字/作弊/建筑掩码缓存、路径工作队列、`CLrPathingSys`/`CLrPathingAcc`、`PathingMap`、`Terrain`、`War3GameplayConfig`、脚本环境、金矿通道等）。
- `World.cs`：620 行，只剩组件转发属性与少量真逻辑入口（`AttachScene`、`Publish`、`BindCreatedUnit`、`NotifySpellManaPaid`、`PrimaryWorkersOf`/`TrackPrimaryWorkerSpawn`、`ApplyExternalUnitStates`）。分片行为已迁到 `WorldSpatialSystem`、`WorldTargetingSystem`、`WorldRelationMemberSystem`、`WorldMechanismMemberSystem`、`WorldDamageMemberSystem`、`WorldRepulseCandidateSystem`、`WorldUnitLookupSystem`、`WorldUiMemberSystem`、`WorldHeroSelectionOrderSystem`、`WorldSpatialFlushSystem`、`WorldOrderTargetNotificationSystem`、`WorldRallySystem`、`WorldEntityAccessSystem`。
- `UnitLegacy`：组件容器 + 门面属性，状态在 `Src/Units/Components/` 102 个组件里；`*Fallback` 双轨字段已清零；`UnitFactory.Create` 的 bind 钩子和 `World.BindCreatedUnit` 保证实体先于类型初始化存在。
- 能力：`AbilityAspect`（`[ChildOf(typeof(Unit))]`）是每个能力挂在自己单位下的实体，承接 `Level`/`SourceItem`/`Cooldown`/`CooldownRemaining`/`ManaCost`/`ScriptHideCount`/`CommandInstanceId`/`AttachmentVersion`/`LastTickStep`，以及光环的 `AuraRadius`/`AuraTargets`。`Ability` 仍是抽象 class，`AbilityContainer` 内部存 `List<EntityRef<AbilityAspect>>`，`AbilityAspect.Runtime` 直连对应 `Ability`，`Items` 返回按版本缓存的 `Ability[]` 投影；不再有 `Aspect.Id → Ability` 字典，Aspect 销毁时清空 `Runtime`，避免实体池复用串引用。模板化样例：`RuntimeMaxLifeBonusAbility`/`RuntimeMaxManaBonusAbility`/`RuntimeInvulnerableAbility`/`RuntimeEtherealAbility`/`RuntimeGhostAbility`/`RuntimeLocustAbility`/`RuntimeMagicImmunityAbility`/`RuntimePermanentInvisibilityAbility`/`RuntimeInvisibleGhostAbility` 的淡入/隐身/攻击抑制/碰撞状态、`RuntimeCycloneBuffTemplateAbility`/`RuntimeStunBuffTemplateAbility` 的应用标志、`RuntimeInvisibilityAbility`/`RuntimeInvisibilityBuff` 的隐身应用状态、`RuntimeWindWalkAbility`/`RuntimeWindWalkBuff` 的淡入/破隐/移动状态、`RuntimeBanishAbility`/`RuntimeBanishBuff` 的移速/攻速/施法者状态、`RuntimeFrenzyAbility`/`RuntimeRaiseDeadAbility` 的科技持续时间加成、`RuntimeParasiteAbility`/`RuntimeParasiteBuff` 的持续时间加成/每秒伤害/召唤配置、`RuntimeCarrionBeetlesAbility` 的持续时间加成、`RuntimeLocustSwarmAbility` 的存活/计时/Agent/召唤列表、`RuntimeLocustSwarmAgent` 的扫描/返回/目标状态、`RuntimeEntanglingRootsAbility`/`RuntimeEntanglingRootsBuff` 的持续时间加成/伤害计时/定身状态进 `Unit*State` 组件，行为进系统；`RuntimeFrostAttackAbility` 的配置缓存已删，`FrostAttackSystem` 实时读取并写入既有 `UnitFrostAttack`；`RuntimePoisonAttackAbility` 的配置缓存已删，`PoisonAttackSystem` 实时读取并写入既有 `UnitPoisonAttack`；`RuntimeSlowAbility` 的配置缓存已删，`SlowAbilitySystem` 按等级实时读取，减速应用仍走 `StatBuffEntry`；`RuntimeSlowAuraAbility` 的 BuffID 缓存已删，`RuntimeSlowAuraBuff` 的施加倍率进 `UnitSlowAuraState`，均由 `SlowAuraSystem` 维护；`RuntimeThornsAuraAbility` 的 BuffID 缓存已删，`ThornsAuraSystem` 实时解析；`RuntimeCommandAuraAbility` 的科技伤害加成按能力实例存入 `UnitCommandAuraState`，BuffID 由 `CommandAuraSystem` 实时解析；`RuntimeBrillianceAuraAbility`/`RuntimeLifeRegenerationAuraAbility` 的 BuffID 缓存已删，由 `AuraAbilityDataSystem` 实时解析（保留 `ACnr → ANrl` 特例）；`RuntimeManaRegenerationAuraAbility`/`RuntimeUnholyAuraAbility` 的 BuffID 缓存已删，同由 `AuraAbilityDataSystem` 实时解析；`RuntimeUnholyAuraBuff` 的施加倍率/生命回复/剩余时间进 `UnitUnholyAuraState`，由 `UnholyAuraSystem` 维护；`RuntimeBrillianceAuraBuff` 的法力回复/施加值/剩余时间进 `UnitBrillianceAuraState`，由 `BrillianceAuraSystem` 维护；`RuntimeManaRegenerationAuraBuff` 的法力回复/施加值/剩余时间进 `UnitManaRegenerationAuraState`，由 `ManaRegenerationAuraSystem` 维护；`RuntimeLifeRegenerationAuraBuff` 的生命回复/施加值/剩余时间进 `UnitLifeRegenerationAuraState`，由 `LifeRegenerationAuraSystem` 维护；`RuntimeNeutralRegenBuff` 的生命/法力倍率、双施加值与 BuffID 进 `UnitNeutralRegenState`，由 `NeutralRegenSystem` 维护；`RuntimeAttackBonusAuraBuff`/`RuntimeDefenseBonusAuraBuff`/`RuntimeAttackSpeedBonusAuraBuff` 的冗余 `_applied` 已删，施加/撤销进 `AuraFlatBonusSystem`；`RuntimeBloodlustBuff` 的攻速/移速倍率、施加值与视觉缩放进 `UnitBloodlustState`，由 `BloodlustSystem` 维护；`RuntimePurgeBuff` 的减速倍率/施加值/恢复时钟/根状态进 `UnitPurgeState`，由 `PurgeSystem` 维护；`RuntimeSilenceBuff` 的施加值/沉默/缴械标志进 `UnitSilenceState`，由 `SilenceBuffSystem` 维护；`RuntimeSoulBurnBuff` 的伤害调度时间/施加值进 `UnitSoulBurnState`，由 `SoulBurnBuffSystem` 维护；`RuntimeThunderClapBuff` 的减速倍率与施加值进 `UnitThunderClapState`，由 `ThunderClapBuffSystem` 维护；`RuntimeFrostNovaBuff` 的减速倍率与施加值进 `UnitFrostNovaState`，由 `FrostNovaBuffSystem` 维护；`RuntimeVenomSpearBuff` 的减速合计/施加值/伤害计时/来源列表进 `UnitVenomSpearState`，由 `VenomSpearBuffSystem` 维护；`RuntimeColdArrowsBuff` 的减速倍率与施加值进 `UnitColdArrowsState`，由 `ColdArrowsBuffSystem` 维护；`RuntimePoisonArrowsBuff` 的每秒伤害/减速倍率/施加值/伤害计时进 `UnitPoisonArrowsState`，由 `PoisonArrowsBuffSystem` 维护；`RuntimeShadowStrikeBuff` 的时间轴/满额减速/施加值进 `UnitShadowStrikeState`，由 `ShadowStrikeBuffSystem` 维护；`RuntimeIncinerateBuff` 的死亡消耗标志进 `UnitIncinerateState`，死亡爆炸进 `IncinerateBuffSystem`；`RuntimeDrunkenHazeBuff` 的移速施加值进 `UnitDrunkenHazeState`，由 `DrunkenHazeBuffSystem` 维护；`RuntimeAcidBombBuff` 的移速/攻速/护甲削减与伤害时间轴进 `UnitAcidBombState`，由 `AcidBombBuffSystem` 维护；`RuntimeCurseAbility` 的配置缓存已删，`CurseAbilitySystem` 按等级实时读取；`RuntimeCloudOfFogBuff` 的沉默/缴械/攻速施加状态进 `UnitCloudOfFogState`，由 `CloudOfFogBuffSystem` 维护；`RuntimeRoarBuff` 的武器伤害贡献表/护甲/回复/倍率进 `UnitRoarState`，由 `RoarBuffSystem` 维护；`RuntimeBattleRoarBuff` 的冗余护甲/回复副本已删，施加/撤销进 `BattleRoarBuffSystem`；`RuntimeInnerFireBuff` 的冗余护甲/回复副本已删，施加/撤销进 `InnerFireBuffSystem`；`RuntimeEarthquakeBuff` 的减速倍率/施加值进 `UnitEarthquakeState`，由 `EarthquakeBuffSystem` 维护；`RuntimeFaerieFireBuff` 的护甲施加值/玩家探测状态进 `UnitFaerieFireState`，由 `FaerieFireBuffSystem` 维护；`RuntimeManaFlareBuff` 的护甲施加标志进 `UnitManaFlareState`，生命周期与结束事件进 `ManaFlareBuffSystem`；`RuntimeSleepBuff`/`RuntimeSleepProtectionBuff` 的睡眠/保护/暂停标志进 `UnitSleepBuffState`，生命周期进 `SleepBuffSystem`；`RuntimeDrainBonusBuff` 的生命/法力加成与衰减进 `UnitDrainBonusState`，由 `DrainBonusBuffSystem` 维护；`RuntimeItemAreaBuff` 的护甲/移速施加值进 `UnitItemAreaBuffState`，由 `ItemAreaBuffSystem` 维护；`RuntimeCycloneBuff` 的施加上升高度/标志进 `UnitCycloneState`，生命周期进 `CycloneBuffSystem`；`RuntimePlagueBuff` 的每秒伤害/下次结算刻进 `UnitPlagueState`，由 `PlagueBuffSystem` 维护；`RuntimeHexBuff` 的移速施加值/前后皮肤类型进 `UnitHexState`，生命周期进 `HexBuffSystem`（构造参数改只读，来源时长仍留在 Buff 上做转移上下文）；`RuntimePolymorphBuff` 的旧皮肤/旧护甲类型进 `UnitPolymorphState`，生命周期进 `PolymorphBuffSystem`，构造参数改只读；`RuntimeLiquidFireBuff` 的 DoT 时钟/移速与攻速施加值/禁修标志/每秒伤害/可修状态进 `UnitLiquidFireState`，生命周期、重施与逐帧 DoT 进 `LiquidFireBuffSystem`；`RuntimeEnsnareBuff` 的武器射程增量表/原高度/减速状态进 `UnitEnsnareState`/`UnitDoomState`/`UnitBlackArrowState`/`UnitDeathDecayState`/`UnitUnholyFrenzyState`/`UnitImpaleState`/`UnitCorrosiveBreathState`/`UnitEatTreeState`/`UnitCorruptionOrbState`/`UnitPhaseShiftState`/`UnitPhoenixFireState`/`UnitItemRegenerationState`/`UnitSanctuaryState`/`UnitSpiritLinkState`/`UnitIllusionModifierState`/`UnitBlizzardDotState`，生命周期与渐降插值进 `EnsnareBuffSystem`；`RuntimeCarrionBeetleBuff` 的持续时间改只读，定时生命施加/移除/刷新进 `CarrionBeetleBuffSystem`；`RuntimeDoomBuff` 的 DoT 时间轴/首跳标志/召唤归属进 `UnitDoomState`，施加、到期、死亡召唤与逐帧 DoT 进 `DoomBuffSystem`；`RuntimeBlackArrowMarkBuff` 的已消耗标志进 `UnitBlackArrowState`，死亡召唤进 `BlackArrowMarkBuffSystem`，构造参数改只读；`RuntimeDeathDecayBuff` 的脉冲刻/叠加区域计数进 `UnitDeathDecayState`，施加、区域增减与逐秒伤害进 `DeathDecayBuffSystem`；`RuntimeUnholyFrenzyBuff` 的伤害计时进 `UnitUnholyFrenzyState`，攻速施加与逐秒自伤进 `UnholyFrenzyBuffSystem`；`RuntimeGrabTreeBuff` 的升级动画标志并入既有 `UnitGrabTree`，武器开关与动画增删进 `GrabTreeBuffSystem`；`RuntimeImpaleBuff` 的滞空剩余/原高度/施加与滞空标志按 Buff 实例存入 `UnitImpaleState` 的 `Ability → ImpaleRuntime` 表，施加、落地、移除与逐帧滞空判定进 `ImpaleBuffSystem`（保留多段穿刺叠加语义）；攻击/防御/攻速/辉煌/邪恶/命令/减速/荆棘/生命回复/魔法回复/中立回复等光环的数值走 `GetLevelFloat`/`GetLevelInt` 快照，半径与目标掩码统一进 `AbilityAspect`，升级钩子由 `AbilityDispatchSystem` 分派；`RuntimePassiveDefenseAbility`、`RuntimeFlameStrikeAbility`、`RuntimeRainOfFireAbility`、`RuntimePoisonAttackAbility`、`RuntimePoisonArrowsAbility`、`RuntimeFrostBreathAbility`、`RuntimeAcidBombAbility`、`RuntimeColdArrowsAbility`、`RuntimeFrenzyAbility`、`RuntimeBanishAbility`、`RuntimeIncinerateAbility`、`RuntimeShadowStrikeAbility` 改为按快照取数；`RuntimeLiquidFireAbility` 原本已走 `GetLevelFloat`。生命周期、攻击、逐技能 Tick 已全部收进 `AbilityDispatch*` 类型分派，`OnTick` 虚方法与覆写表都已删除；`Buff` 到期与 `AuraBuff` 衰减也走系统回退。
- 配置：读表仍是 class（`War3ObjectData`/`War3TypeData` 家族），运行时数值已改为快照：`AbilityAspect.LevelNumbers` 存“字段 + 数据指针 → 当级数值”；`AbilityDataSystem.GetLevelFloat` 的读取顺序是运行时改数 → 等级快照 → 配置表。仍有 860 处直接调用 `RuntimeAbilityNumbers.Read*`，按技能族逐个改。
- 事件/容器：`EventContext` 只有字段 + `EventContextSystem`；`War3EventSubscriptions` 是 `WorldEntity` 组件；组件内只放 `List<EntityRef<T>>`，`World` 只存标量缓存。
- Jass 门面：服务端 3 个 partial / 260 行，行为在 68 个 `*System.cs`（9,388 行）。`JassGameNatives.cs`（55）只剩 4 个转发成员和资源扣减方法；`Harvest.cs`（141）只剩嵌套 `PlayerHarvestOrder`；`OrdersAndItems.cs`（64）只剩静态表。Share 侧 `JassGameNatives.Models.cs`（612）仍是外层普通 class 的 partial，计入残余。

**客户端**

- 场景：`War3GameScene` 的 36 个 partial 共 8,230 行；核心 `Lifecycle` 只保留 `ClientScene`、`_stateView` 与 `_back` 等生命周期胶水，游戏状态都在 `War3SceneStateView`（`Entity`）及其系统里；`[ComponentOf(typeof(Scene))]` 组件 130 个。
- 单位：`Unit`（视图）与 `EcsUnit`（镜像实体）都是 `Entity`；`UnitVisualComponent`/`UnitAnimationComponent`/`UnitShadowComponent` 按职责拆组件。
- 相机/HUD/输入/地面物品/浮动文字/特效/建筑放置/拖拽预览：均已实体化为 `Entity` + 组件 + 系统。
- UI：`GameHudScreen`、`*Frame` 等仍是 `Control` 子类，按 Godot 节点生命周期保留；HUD 菜单、脚本面板、帧状态、相机状态已进 Scene 组件，`TopBarFrame` 的 FPS/时钟计数器进 `War3HudFrameState`，`MinimapFrame` 的视口/单位/雾/标记/滤镜/拖拽状态进 `War3MinimapState`，`UnitInfoPanelFrame` 的显示标志/面板位置/buff 缓存进 `War3UnitInfoPanelState`。
- `War3GameScene.Smoke.cs`（1,062 行）是测试驱动胶水，不是游戏规则，等冒烟脚本独立后再收。

**规约**

- 不写注释；名字表达功能。
- 不用 `record`、不用 static 辅助类（用扩展方法/静态系统）、不用 `[EnableAccessEntiyChild]`/`[AllowEntityMember]` 绕过分析器。
- 每次改动：`dotnet build Launcher.csproj` 0 Error → 按 `测试流程.md` 冒烟。

## 3. 剩余 OOP 规模

`OOP备份/` 保存尚未实体化的 War3 逻辑当前快照（只收普通 class，不收 enum/static class/struct/Entity）。同步数据见其 `README.md`：**361 个文件 / 54,131 行**。

| 区域 | 文件 | 行数 |
| --- | ---: | ---: |
| 运行时技能装配（Simulation/Configuration） | 187 | 19,263 |
| 视图层（ModelView/Client/GameView） | 54 | 15,006 |
| 路径镜像（Src/Core/Pathing） | 42 | 12,651 |
| 技能与 Buff（Src/Skills） | 29 | 1,649 |
| 能力（Src/Abilities） | 18 | 1,922 |
| 单位（UnitLegacy 分片） | 11 | 730 |
| 资源（Src/Resources） | 2 | 659 |
| 世界门面（World.cs） | 1 | 620 |
| 订单族（Src/Orders） | 9 | 614 |
| Jass 门面（JassEconomy） | 3 | 808 |
| 其它 | 5 | 209 |

最大文件：`CPrCluster.cs` 2,019、`CLrPath.cs` 1,346、`War3GameScene/Lifecycle.cs` 1,345、`GameHudScreen.cs` 1,228、`MovementExecution.cs` 1,187、`CProximityMap.cs` 1,138。

## 4. 长期路线

**P3 门面收缩**

- `World`、`JassGameNatives` 已完成门面收缩，后续只做收尾。
- 路径镜像：`CPathingFootprint` 已无 `CAgentWar3` 继承；`CTask` 完成首个脱镜像试点，内联 `FieldC`/`Field10`/`ReferenceCount4`/`RefCount`/`Field20` 并移除 `CAgentWar3` 基类，`TaskLinkage.CurrentTask54` 收窄为 `CTask`。`CAbility` 已完成脱基类，内联同一组代理字段，`NativeAgentContext.Agent54`/`AbilityLookupServices.Resolve044150` 收为 `object`。`CUnit` 完成脱基类，内联代理字段并保留 `VtableVa` 虚分派。`COrder` 完成脱基类后，`CAgentWar3` 空壳已删除，两处 cargo delegate 签名改为 `object?`；当前工程没有 `CAgentWar3` 类型，也没有类型继承它。
- 订单族：`COrderPoint2` 已并入 `COrderPoint`（`X2/Y2/PointB/HasSecondPoint`），巡逻订单不再靠子类类型区分。`MovementExecution` 已改为组合：内含 `COrderPoint Order`，字段代理到它，隐式转换为 `COrderPoint`；`COrderDispatch` 增加 `MovementExecution` 重载，订单分派语义不变。`COrderTarget` 已不再继承 `COrderPoint`，改为内部持有的 `COrderPoint PointData` 点单视图，视图用 `PointHost` 回指原订单；`AsPointOrder()`/`IsPointOrder()` 统一适配点单入口，移动执行保存视图、`ExecuteMove`/`ExecutePatrol` 返回原订单，避免 `UnitStepSystem` 把当前订单替换成视图。目标字段 `Target64/TargetIds/Field68..F80` 已拆进 `COrderTargetData` 结构，`Target64` 通过属性代理；`ConfigureTargetRequest`/`BindTargetRequest`/`UnbindTargetRequest`/`Retarget*`/`Is*` 等行为方法已迁到 `COrderTargetSystem`；`AllowsChase`/`BoundAttack`/`Request*`/`Diagnostic*`/`Strategic*` 等只读查询也改为系统方法；`IsAttackCommand`/`IsPointAttackCommand`/`AutoRetarget` 的属性模式已改成普通条件，这三个查询属性也已删除。
- 这两项是 `Src/Core/Pathing` 12,651 行和 `MovementExecution` 的前置条件。

**P4 Ability/Buff**

- `Ability` 的虚钩子已收口到 `AbilityDispatch`/`AbilityDispatchSystem`；`OnTick` 虚方法与 `AbilityTickOverrideTable` 已删除，`CAbilityAttack`/`CAbilitySleepAlways`/`Buff`/`AuraBuff` 全部走类型分派：攻击/睡眠进各自系统，Buff 到期进 `TickExpiration`，AuraBuff 衰减进 `AuraBuffDecaySystem`。
- 周期/引导/光环类 Tick 已按族分派：`PeriodicDamageBuffSystem`（Shadow Strike、Venom Spear）、`BuffExpirySystem`（Purge、Blizzard Marker）、`ChannelAbilitySystem`（Magic Leash、通用 Channel）、`PlagueAuraSystem`、`ImmolationSystem`、`WhirlWindCasterBuffSystem`、`AutonomousAbilitySystem`（吞噬、挖尸、凤凰火、混乱、游荡）、`LocustSwarmAgentSystem`、`AlternateFormSystem`、`ShadowMeldSystem`。
- 容器与回指：`AbilityContainer` 内部已是 `List<EntityRef<AbilityAspect>>`，`AbilityAspect.Runtime` 直连 `Ability`，容器不再持有 `Id → Ability` 注册表，`Items` 用版本缓存投影维持现有 API。下一步按技能族继续模板化：状态进 `Unit*State` 组件、行为进系统，类只剩类型标识；注册表随模板化逐族收缩。
- 模板化样例：`RuntimeMaxLifeBonusAbility`/`RuntimeMaxManaBonusAbility`/`RuntimeInvulnerableAbility`/`RuntimeEtherealAbility`/`RuntimeGhostAbility`/`RuntimeLocustAbility`/`RuntimeMagicImmunityAbility`/`RuntimePermanentInvisibilityAbility`/`RuntimeInvisibleGhostAbility`/`RuntimeCycloneBuffTemplateAbility`/`RuntimeStunBuffTemplateAbility`/`RuntimeInvisibilityAbility`/`RuntimeInvisibilityBuff`/`RuntimeWindWalkAbility`/`RuntimeWindWalkBuff`/`RuntimeBanishAbility`/`RuntimeBanishBuff`/`RuntimeFrenzyAbility`/`RuntimeRaiseDeadAbility`/`RuntimeParasiteAbility`/`RuntimeParasiteBuff`/`RuntimeCarrionBeetlesAbility`/`RuntimeLocustSwarmAbility`/`RuntimeLocustSwarmAgent`/`RuntimeEntanglingRootsAbility`/`RuntimeEntanglingRootsBuff` 的状态进入 `UnitMaxLifeBonusState`/`UnitMaxManaBonusState`/`UnitInvulnerableState`/`UnitEtherealState`/`UnitGhostState`/`UnitLocustState`/`UnitMagicImmunityState`/`UnitPermanentInvisibilityState`/`UnitCycloneBuffState`/`UnitStunBuffState`/`UnitInvisibilityState`/`UnitWindWalkState`/`UnitBanishState`/`UnitFrenzyState`/`UnitRaiseDeadState`/`UnitParasiteState`/`UnitCarrionBeetlesState`/`UnitLocustSwarmCaster`/`UnitLocustSwarm`/`UnitEntanglingRootsState`/`UnitSlowAuraState`/`UnitCommandAuraState`/`UnitUnholyAuraState`/`UnitBrillianceAuraState`/`UnitManaRegenerationAuraState`/`UnitLifeRegenerationAuraState`/`UnitNeutralRegenState`/`UnitBloodlustState`/`UnitPurgeState`/`UnitSilenceState`/`UnitSoulBurnState`/`UnitThunderClapState`/`UnitFrostNovaState`/`UnitVenomSpearState`/`UnitColdArrowsState`/`UnitPoisonArrowsState`/`UnitShadowStrikeState`/`UnitIncinerateState`/`UnitDrunkenHazeState`/`UnitAcidBombState`/`UnitCloudOfFogState`/`UnitRoarState`/`UnitEarthquakeState`/`UnitFaerieFireState`/`UnitManaFlareState`/`UnitSleepBuffState`/`UnitDrainBonusState`/`UnitItemAreaBuffState`/`UnitCycloneState`/`UnitPlagueState`/`UnitHexState`/`UnitPolymorphState`/`UnitLiquidFireState`/`UnitEnsnareState`，`Refresh`/`Clear` 进 `MaxLifeBonusSystem`/`MaxManaBonusSystem`/`InvulnerableSystem`/`EtherealSystem`/`GhostSystem`/`LocustSystem`/`MagicImmunitySystem`/`PermanentInvisibilitySystem`/`CycloneBuffTemplateSystem`/`StunBuffTemplateSystem`/`InvisibilityAbilitySystem`/`InvisibilityBuffSystem`/`WindWalkAbilitySystem`/`WindWalkBuffSystem`/`BanishAbilitySystem`/`BanishBuffSystem`/`SlowAbilitySystem`/`FrenzySystem`/`RaiseDeadSystem`/`ParasiteAbilitySystem`/`ParasiteBuffSystem`/`CarrionBeetlesSystem`/`LocustSwarmSystem`/`LocustSwarmAgentSystem`/`EntanglingRootsAbilitySystem`/`EntanglingRootsBuffSystem`/`FrostAttackSystem`/`PoisonAttackSystem`/`SlowAuraSystem`/`ThornsAuraSystem`/`CommandAuraSystem`/`UnholyAuraSystem`/`BrillianceAuraSystem`/`ManaRegenerationAuraSystem`/`LifeRegenerationAuraSystem`/`NeutralRegenSystem`/`AuraFlatBonusSystem`/`BloodlustSystem`/`PurgeSystem`/`SilenceBuffSystem`/`SoulBurnBuffSystem`/`ThunderClapBuffSystem`/`FrostNovaBuffSystem`/`VenomSpearBuffSystem`/`ColdArrowsBuffSystem`/`PoisonArrowsBuffSystem`/`ShadowStrikeBuffSystem`/`IncinerateBuffSystem`/`DrunkenHazeBuffSystem`/`AcidBombBuffSystem`/`CurseAbilitySystem`/`CloudOfFogBuffSystem`/`RoarBuffSystem`/`BattleRoarBuffSystem`/`InnerFireBuffSystem`/`EarthquakeBuffSystem`/`FaerieFireBuffSystem`/`ManaFlareBuffSystem`/`SleepBuffSystem`/`DrainBonusBuffSystem`/`ItemAreaBuffSystem`/`CycloneBuffSystem`/`PlagueBuffSystem`/`HexBuffSystem`/`PolymorphBuffSystem`/`LiquidFireBuffSystem`/`EnsnareBuffSystem`/`CarrionBeetleBuffSystem`/`DoomBuffSystem`/`BlackArrowMarkBuffSystem`/`DeathDecayBuffSystem`/`UnholyFrenzyBuffSystem`/`GrabTreeBuffSystem`/`ImpaleBuffSystem`/`CorrosiveBreathBuffSystem`/`EatTreeBuffSystem`/`CorruptionOrbBuffSystem`/`PhaseShiftBuffSystem`/`PhoenixFireBuffSystem`/`ItemRegenerationBuffSystem`/`SanctuaryBuffSystem`/`SpiritLinkBuffSystem`/`IllusionModifierBuffSystem`/`BlizzardDotBuffSystem`；`RuntimeAttackBonusAbility`/`RuntimeDefenseBonusAbility`/`RuntimeAttackSpeedBonusAbility`/辉煌/邪恶/命令/减速/荆棘/生命回复/魔法回复/中立回复的数值改为 `GetLevelFloat`/`GetLevelInt`，`AuraRadius`/`AuraTargets` 统一进 `AbilityAspect`；`RuntimePassiveDefenseAbility`/`RuntimeFlameStrikeAbility`/`RuntimeRainOfFireAbility`/`RuntimePoisonAttackAbility`/`RuntimePoisonArrowsAbility`/`RuntimeFrostBreathAbility`/`RuntimeAcidBombAbility`/`RuntimeColdArrowsAbility`/`RuntimeFrenzyAbility`/`RuntimeBanishAbility`/`RuntimeIncinerateAbility`/`RuntimeShadowStrikeAbility` 去掉数值字段，按快照取数；`RuntimeLiquidFireAbility` 已无普通数值字段。
- 860 处 `RuntimeAbilityNumbers.Read*` 直读按技能族改为快照读取。

**P5 视图**

- 场景状态、HUD 菜单/脚本面板/帧状态、相机状态、地图选择已组件化。
- `TopBarFrame` 已无 FPS/时钟实例计数器，`MinimapFrame` 已无视口/单位/雾/标记/滤镜/拖拽状态，`UnitInfoPanelFrame` 已无显示标志/面板位置/buff 缓存，分别进 `War3HudFrameState`/`War3MinimapState`/`War3UnitInfoPanelState`。剩余 `AboutDialogFrame` 的设置为控件状态，随 FDF 插件整体搬出游戏程序集；`GameHudScreen` 的控件缓存属于渲染层，不组件化。
- `War3GameScene` 的 `Lifecycle`/`Players` 分片属场景生命周期胶水，最后收。

## 5. 保留项

| 项 | 依据 | 归属 |
| --- | --- | --- |
| MemoryPack 消息 DTO（`War3AbilityCooldownInfo` 等） | 协议结构 | Share 协议层 |
| `War3ArchiveLease`、`War3ResourceManager`、`MpqArchive` | MPQ/文件 IO 与租约，`IDisposable` 跟引擎走，不含战斗/经济规则 | 资源层，可整包转插件 |
| `BTInput`/`BTOutput` | 行为树编辑器特性类型，不进运行时 | Editor |
| NativeMirror 的 `struct` | 带原生偏移的布局镜像 | 数据镜像 |
| `COrder` 家族（含嵌套 `PlayerHarvestOrder`、`PlayerRepairOrder`） | 原生订单布局 | 数据镜像，待 P3 重写 |
| Godot `Control`/`Node` 子类（`GameHudScreen`、`*Frame`） | 节点生命周期由引擎驱动 | 视图层，随 FDF 插件迁出 |
| `War3GameScene.Smoke.cs` | 冒烟测试驱动，不是游戏规则 | 测试胶水 |

## 6. 验收

- `dotnet build Launcher.csproj` 0 Error（分析器全开；`-p:RunAnalyzers=false` 只用于诊断）。
- 冒烟固定 BootyBay：

```bash
cd /Volumes/Data/Work/WorldEditor/Launcher
pkill -f "smoke --run-seconds"
/Applications/Godot_mono.app/Contents/MacOS/Godot --path . -- \
  --play '(2)BootyBay.gmap' --race 1 --players 1 --time 2 \
  --smoke --run-seconds 600 > /tmp/smoke.log 2>&1
grep -E "\[SMOKE\] 阶段|经济|状态|野怪" /tmp/smoke.log
```

- 通过标准同 `测试流程.md`：金/木增长、农民 = 8、祭坛/兵营 `在建=False`、英雄 `hpal` 出现且参战、步兵/火枪手齐、野怪被击杀、掉落入包；`grep -ciE "exception|unhandled"` 为 0。

## 7. 边界

- 不改 `test/ET/Packages` 与 `MemoryPack` 第三方包。
- 不改 FDF 引擎与新增插件（第三方打包管理）。
- 不改 JASS 镜像运行时与 `War3UnitMessages` 的 message 结构。
- `COrder` 家族与路径镜像按原布局保留，直到 P3 的脱镜像/订单重写落地。
