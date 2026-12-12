# War3Sim 的 OOP 残余（Launcher）

## 1. 判断标准

一个类型算「已 ECS」还是「OOP 残余」，只按形状判断：

- **已 ECS**：`Entity`/`Component`（`[ComponentOf]`、挂在 WorldEntity/Unit/Scene 上）、`AEvent`/`EventSystem`、`enum`、`struct`（数据载体）、`static class` 扩展方法（行为）、`readonly` 数据常量（`[StaticField]`）。
- **OOP 残余**：普通 `class`——尤其是带继承链、以 `new` 构造、用字段保存状态、方法直接改自身状态的类型。
- War3相关的游戏逻辑都需要ECS化或转插件（FDF已转插件），下文中的“保留项”需要复查。

行为只能落在 `[EntitySystemOf]` 系统、`[Event]` 处理器或扩展方法上；`Entity` 上只放字段。分析器强制：`ET0006`（实体上禁止方法）、`ET0007`/`ET0010`（组件归属）、`ET0011`（容器不得存 Entity）、`ET0014`（禁止 `[EnableAccessEntiyChild]`）、`ET0024`（禁止 `[AllowEntityMember]`）、`ET0032`（Model 程序集非 Object 类必须标 `[EnableClass]`）、`ET0204`（禁止 record，已提为 error）、`CCD001`（禁止声明 class）。

## 2. Launcher 现状（2026-12-12）

**仿真层**

- `WorldEntity`：每张地图一个，27 个 `[ComponentOf(typeof(WorldEntity))]` 组件承接世界状态（事件订阅、特效池、采集认领、物品放置、午夜色、目标/排斥/集结点成员、英雄选择序、掉落表、对话/定时文字/作弊/建筑掩码缓存、路径工作队列、CLrPathingSys/Acc、PathingMap、Terrain、`War3GameplayConfig` 相关、脚本环境、金矿通道等）。
- `UnitLegacy`：已长成「组件容器 + 门面属性」，状态在 `Src/Units/Components/` 102 个组件里；`*Fallback` 双轨字段已清零；创建即绑定（`UnitFactory.Create` 的 bind 钩子 + `World.BindCreatedUnit`）保证实体先于类型初始化存在。
- 配置：读表仍是 class（`War3ObjectData`/`War3TypeData` 家族），但**运行时数值已经改为快照**：`AbilityAspect.LevelNumbers` 存「字段+数据指针 → 当级数值」，`AbilityDataSystem.GetLevelFloat` 命中即取组件、未命中才读表并写入；等级变化（`RefreshLevelData`）与数据重绑（`BindObjectData`）都会清缓存。`GetLevelFloat` 的读取顺序是**运行时改数（`War3UnitBridge.WriteAbilityNumber` 写的 `UnitAbility.Numbers`）→ 等级快照（`AbilityAspect.LevelNumbers`）→ 配置表**，所以科技改数不需要手动清缓存。`GetLevelFloat`/`GetLevelInt` 共 124 处调用点已走快照，五个光环刷新系统与 `AuraAbilityDataSystem` 的 19 处直读也已改走快照；另有约 690 处直接调用 `RuntimeAbilityNumbers.ReadFloat/ReadInt`，按技能族逐个改。
- 事件：`EventContext` 只剩字段 + `EventContextSystem` 扩展；`War3EventSubscriptions` 是 WorldEntity 组件；死事件（如原 `JassGameNatives.EnvironmentChanged`）已随迁移删除。
- 容器：组件内只放 `List<EntityRef<T>>`，不再放实体引用本身；`World` 上只存标量缓存（版本号、uch 上限、tick 等）。

**Jass 门面**

3 个 partial / 257 行，行为已迁到 68 个 `*System.cs`（9,352 行）。

- `JassGameNatives.cs`(55)：只剩 `ClockScale`/`ExpiredTimer`/`LocalPlayerId`/`TrackedInventoryOwners` 四个转发成员、资源扣减三方法；`ActiveItemCasts` 已删（只写不读的死列表）。字段袋已全部下沉：作弊与记账 → `War3CheatRuntimeState`，食物观测 → `War3FoodObservationState`，树枯萎缓存 → `War3BlightCacheState`，本地化/原始码/英雄死亡文案 → `War3ScriptStringState`，时钟缩放与过期计时器 → `War3TimerRuntimeState`。
- `JassGameNatives.Harvest.cs`(141)：只剩嵌套 `PlayerHarvestOrder`（`COrder` 家族，按 §7 边界保留）。
- `JassGameNatives.OrdersAndItems.cs`(64)：只剩嵌套静态表 `OrdersAndItems`/`HarvestSpec`/`Harvest`。
- 环境域：`War3ScriptEnvironmentState` 承接 19 个字段（开始点、小地图 ping/图标序号、过滤器状态、地图名/描述、日夜模型、天空、环境音、水色、玩家数、电影滤镜引用、过场文字、任务视图缓存），行为在 `JassScriptEnvironmentSystem`/`JassTextTagSystem`/`JassLightningSystem`/`JassQuestSystem`/`JassCinematicSystem`/`JassMinimapSystem`。
- 物品域：`JassInventorySystem`（栏位、冷却、目标需求、使用入口）、`JassItemTransferSystem`（拾取/丢弃/交易/卖给商店）、`JassItemDropTableSystem`（平衡掉落与随机物品表）、`JassPermanentItemSystem`（常驻物品能力）；掉落集进 `War3ItemDropState`，重置守卫进 `War3ItemTransferState`。
- 采集域：`JassHarvestSystem`（判定、查询、下单、结算）、`JassHarvestChannelSystem`（金矿通道，状态在 `War3HarvestChannelState`）。
- 订单域：`JassOrderIssueSystem`（`IssueOrder` 分派、`CurrentOrderId`）+ 既有 `JassOrderRequestSystem`/`JassOrderTargetSystem`/`JassOrderFormSystem`/`JassOrderControlSystem`/`JassOrderImmediateSystem`。
- 玩家与摆放：`JassPlayerSetupSystem`（队伍/颜色/控制器/槽位/种族/名字读写、联盟初始化、本地玩家解析，标记在 `War3PlayerSetupState`）、`JassMapPlacementSystem`（地图单位属性落位、句柄释放、雾效修饰）。

**客户端**

- 场景：`War3GameScene` 只留 1 个字段（`EntityRef<Scene>`），状态都在 `War3SceneStateView` 及其 `[EntitySystemOf]` 系统（30 个系统文件）。
- 单位：`Unit`（视图）与 `EcsUnit`（镜像实体）都是 Entity，`UnitVisualComponent`/`UnitAnimationComponent`/`UnitShadowComponent` 按职责拆组件。
- 相机/HUD/输入/地面物品/浮动文字/特效/建筑放置/拖拽预览：均已实体化为 Entity + 组件 + 系统。
- UI：`GameHudScreen` 等仍是 `Control` 子类（Godot 节点生命周期），按保留项处理。

**规约**

- 不写注释；名字表达功能。
- 不用 `record`、不用 static 辅助类（用扩展方法）、不用 `[EnableAccessEntiyChild]`/`[AllowEntityMember]` 绕过分析器。
- 每次改动：`dotnet build Launcher.csproj` 0 Error → 按 `测试流程.md` 冒烟。

## 3. 剩余 OOP 规模（`/Volumes/Data/Work/WorldEditor/OOP备份/`）

备份目录保存「尚未实体化」的 War3 逻辑快照，每轮同步一次，用于评估工作量：**361 个文件 / 58,404 行**（只收普通 class，enum 与 static class 不收），分组与逐文件行数见其 `README.md`。

最大的 12 个文件：

| 文件 | 行数 |
| --- | --- |
| `Src/Core/Pathing/Group/CPrCluster.cs` | 2161 |
| `Src/Core/Pathing/Move/CLrPath.cs` | 1592 |
| `Src/Core/Pathing/Move/MovementExecution.cs` | 1343 |
| `ModelView/.../War3GameScene/Lifecycle.cs` | 1343 |
| `ModelView/.../UI/GameHudScreen.cs` | 1227 |
| `Src/Core/Pathing/Map/CProximityMap.cs` | 1215 |
| `Src/Core/Pathing/Group/MovementGroup.cs` | 1084 |
| `GameCore/.../Configuration/War3ObjectData.cs` | 1005 |
| `ModelView/.../Camera/War3Camera.cs` | 991 |
| `ModelView/.../War3GameScene/Presentation.cs` | 970 |
| `ModelView/.../War3GameScene/Ui.cs` | 964 |
| `GameCore/.../Configuration/RuntimeTierThreeUnitAbilities.cs` | 794 |

## 4. 剩余路线（按已冻结的 P0→P5）

**P3 门面收缩（进行中）**

- `World`：已完成门面收缩。13 个分片里的行为全部迁成静态系统扩展方法（`WorldSpatialSystem`、`WorldTargetingSystem`、`WorldRelationMemberSystem`、`WorldMechanismMemberSystem`、`WorldDamageMemberSystem`、`WorldRepulseCandidateSystem`、`WorldUnitLookupSystem`、`WorldUiMemberSystem`、`WorldHeroSelectionOrderSystem`、`WorldSpatialFlushSystem`、`WorldOrderTargetNotificationSystem`、`WorldRallySystem`，加上此前的 `WorldEntityAccessSystem`），调用点语法不变。`World.cs` 只剩状态门面（组件转发属性）与 6 个真逻辑入口：`AttachScene`、`Publish`、`BindCreatedUnit`、`CreateUnitById`（委托）、`PrimaryWorkersOf`、`ApplyExternalUnitStates`。
- `JassGameNatives`：门面收缩已完成，1,583→55 行。三个 partial 里只剩嵌套 `PlayerHarvestOrder`、`OrdersAndItems`/`Harvest` 静态表（§7 边界）。
- 路径镜像：需要先做「脱镜像基类」设计决策（`COrder` 家族继承 `CAgentWar3`，`CLrPath`/`CPrCluster`/`MovementGroup`/`CPathingFootprint` 是原生布局镜像），否则实体化会破坏与原生的字段对齐。
- 订单族：`COrderPoint → COrderPoint2 → COrderTarget` 继承链要按「订单 = 实体 + 枚举 + 字段」重写，才能动 `MovementExecution`。

**P4 Ability/Buff（进行中）**

**能力状态已进组件**：`AbilityAspect`（`[ChildOf(typeof(Unit))]`，原名 `UnitAbilityMember`）是每个能力挂在自己单位下的实体，承接 `Level`/`SourceItem`/`Cooldown`/`CooldownRemaining`/`ManaCost`/`ScriptHideCount`/`FrameTickOverridden`/`CommandInstanceId`/`AttachmentVersion`/`LastTickStep`。`Ability.Level` 与 `Ability.SourceItem` 已从字段改为经 `AbilityAspect` 读写的属性，未挂载时走 `_levelFallback`/`_sourceItemFallback`；挂载时把 fallback 带进组件，卸载时 `StashMemberState` 回写 fallback，重挂不丢等级。

现状：`Ability` 是抽象类，虚钩子 `OnAdd`/`OnLevelUp`/`OnDisabledStateChanged`/`OnRemove`/`OnTick`/`PrepareAttack`/`ApplyOutgoing`，实例存在 `AbilityContainer.Items`（`List<Ability>`）；`Runtime*Ability` 187 个、`AuraAbility` 子类 14 个；伤害侧已有一半走 `War3OutgoingDamage_Abilities` 的类型 switch，攻击侧仍是 `AttackLaunchContext` 里的虚调用。

目标形状：能力 = 单位上的 `AbilityAspect` 组件（`Rawcode`/`Level`/`Cooldown`/`SourceItem`/`Member`）+ `[EntitySystemOf(typeof(AbilityAspect))]` 系统；容器存 `List<EntityRef<AbilityAspect>>`。

迁移顺序（每步可编译可冒烟）：

1. **已完成**：`AbilityDispatchSystem` 接管攻击侧 `PrepareAttack`，`AttackLaunchContext` 两处虚调用改成按类型分派；`CriticalStrike`(89→18) 的 `PrepareAttack`/`ApplyOutgoing`/`TryRoll`/`ApplyCrit`/`ForcePunch` 与 `NativeProcThreshold` 静态表迁 `CriticalStrikeSystem`，伤害事件处理器与 `RuntimeDemolishAbility`/`RuntimeDrunkenBrawlerAbility` 改调系统方法。
2. **已完成**：`Evasion`(29→15) 的 `_appliedEvasion` 进 `UnitEvasionState`，`RefreshEvasion`/`ClearEvasion` 迁 `EvasionSystem`；五个生命周期钩子已删，改由 `AbilityDispatchSystem.OnAdd/OnRemove/OnLevelUp/OnLevelDown/OnDisabledStateChanged` 分派（`AbilityContainer.Lifecycle` 3 处、`AbilityDataSystem` 5 处、`OnSpawn` 1 处共 9 处虚调用已收敛）。
3. **已完成**：14 个光环子类的 `CreateBuff` 全部进 `AuraBuffSystem`（按类型 switch，含 Devotion/Endurance 的 BuffID 合并语义），`Refresh*Data` 进 `AuraAbilityDataSystem`，`AuraAbility.CreateBuff` 虚方法删除。
3a. **已完成**：`FindExistingBuff`/`RefreshExistingBuff` 的 10 处虚重写与基类两个虚方法删除，改走 `AuraAbilitySystem` 的类型分派；`CanAffect`/`CanAffectExotic` 的 13 处虚重写与基类两个虚方法同样迁进 `AuraAbilitySystem`（按光环类型保留原判据：虚弱/魅魔的最大法力门、法力回复的满蓝与 `regenMana` 门、辉煌的变形门、吸血的近战武器门、耐力的 `ConfiguredTargets|Alive`）。光环子类现在只剩数据字段与 `CanRetainBuff` 重写。
3b. **已完成**：`AuraAbility.OnTick` 的扫描循环（含空间查询、距离/阵营判定、buff 授予与等级重挂）迁 `AuraAbilitySystem.TickAura`，`AuraAbility` 从 133 行降到 39 行，只剩构造、`TickRunsWhilePaused`、`CanBestowInCurrentForm` 与一行 `OnTick` 转发。
3c. **已完成**：`CanRetainBuff` 的 3 处重写与基类虚方法删除，改由 `AuraAbilitySystem.CanRetainBuff` 按类型判定（生命回复/命令/邪恶在目标失效时回收 buff，其余恒 true）；`AuraBuff` 的调用点不变。
3d. **已完成**：`AuraBuff.SourceAura` 从 `AuraAbility` 收窄为 `Ability`，buff 仅靠类型转换取光环专有成员；光环子类现在只有数据字段。
4. 生命周期事件化：9 处调用已收敛到 `AbilityDispatchSystem`（候选 seam），后续把 `AEvent` 处理器挂到 `WorldEntity`，再逐类删除 `Ability` 上的虚钩子。
4a. **Tick 分派起步**：`AbilityDispatch.Tick` 从「只走冷却」扩成「冷却 + 按类型分派」，`AbilityContainer.Step` 对未重写 `OnTick` 的技能改调 `AbilityDispatch.Tick`；首批迁入 `RuntimeFlamingArrowsAbility`（手动命令失效清理）与 `RuntimeDeathSpawnAbility`（复活后重置 `Done`），两个类的 `OnTick` 重写删除，状态字段改为 `internal`（`ManualCommand`/`EnsureState`）。首批之后再迁引导族：`RuntimeRainOfFireAbility`、`RuntimeManaFlareAbility` 的 `OnTick`（引导中断判定）收进 `ChannelAbilitySystem`；手动命令族 `RuntimeBlackArrowAbility`/`RuntimeColdArrowsAbility`/`RuntimeOrbOfAnnihilationAbility` 收进 `ManualAttackCommandSystem`；引导族第二批 `RuntimeTornadoAbility`/`RuntimeTranquilityAbility`/`RuntimeMonsoonAbility`/`RuntimeTownPortalAbility` 也进 `ChannelAbilitySystem`。`RuntimeDrainAbility`、`RuntimeMassTeleportAbility`、`RuntimeStarfallAbility`、`RuntimeStampedeAbility`、`RuntimePossessionAbility`、`RuntimeMeteorRainAbility`、`RuntimeRainOfChaosAbility`、`RuntimeDeathAndDecayAbility` 也已迁入，共 22 个技能走分派。DoT 族（`RuntimeSoulBurnBuff`/`RuntimeBreathOfFireBurnBuff`/`RuntimeDoomBuff`/`RuntimeAcidBombBuff`）的 `OnTick` 迁进 `DamageOverTimeBuffSystem`，`AbilityDispatch.Tick` 前置分派并保留「先结算伤害、再走到期」的原顺序。倒计时型光环 buff（`RuntimeBrillianceAuraBuff`/`RuntimeUnholyAuraBuff`/`DevotionAuraBuff`/`EnduranceAuraBuff`）的 `OnTick` 迁进 `BuffExpirySystem`。周期伤害 buff 族（`RuntimeRainOfFireBuff`/`RuntimeFrostBreathBuff`/`RuntimePhoenixFireBuff`/`RuntimePlagueBuff`/`RuntimePoisonArrowsBuff`/`RuntimeCorrosiveBreathBuff`/`RuntimeParasiteBuff`/`RuntimeEntanglingRootsBuff`/`RuntimeUnholyFrenzyBuff`）迁进 `PeriodicDamageBuffSystem`；`RuntimeLifeRegenerationAuraBuff`/`RuntimeManaRegenerationAuraBuff`/`RuntimeItemRegenerationBuff`/`RuntimeEatTreeBuff`/`VampiricAuraBuff`/`RuntimeNeutralRegenBuff` 与宁静回复迁 `BuffExpirySystem`；`RuntimeRoarBuff`/`RuntimeSleepBuff`/`RuntimeDetectAbility`/`RuntimeLavaSpawnSplit`/`RuntimeCloudOfFogBuff`/7 个空实现也退出虚重写；`RuntimeDrainBonusBuff`/`RuntimeSanctuaryBuff`/`RuntimeEnsnareBuff` 进 `BuffExpirySystem`；隐身与疾风步 buff 的前置分派收进 `AbilityDispatch`；集束火箭/镜像/暴风雪/蝗群/元素之怒/龙卷风伤害/号召民兵/灵魂链/狂暴 九件、地震/永久隐身/季风汲取/枯萎生长 四件、液态火焰/暴风雪 DoT/穿刺/焚身/永久焚身 五件迁入后置分派；`RuntimeProductionQueueAbility` 迁 `ProductionQueueSystem`、`ConstructionProgress` 迁 `ConstructionSystem`、巫毒/迷雾/金矿枯竭/死亡腐烂/怪物诱饵/黑暗转化 迁入分派（两者的状态本来就分别在 `UnitProductionQueue` 组件与自身字段里，这一刀只搬了行为）；光环族 `AuraAbility`/`DevotionAura`/`EnduranceAura`/`VampiricAura` 的 `OnTick` 删除，改由 `AbilityDispatch` 按类型刷新半径后调 `AuraAbilitySystem.TickAura`。`OnTick` 重写从 130 处降到 22 处（含 `Buff`/`AuraBuff` 两个基类实现），其余含逐技能周期逻辑（计时器、形态切换、隐身/风步状态机），按族分批搬进各自系统后填进同一 switch。
5. 批量：`Runtime*Ability` 按 rawcode 前缀分批，每批一提交。

卡点：`AbilityContainer` 是 struct + `List<Ability>`，换成 `EntityRef` 会动 100+ 处 `unit.Abilities.Items` 调用点，放到 1–4 完成后再评估。

**P5 视图（进行中）**

宿主是 Godot `Control`/`Node` 或 `War3GameScene` 分片，生命周期由引擎驱动。已完成四刀：

1. **HUD 法术书**：`_spellBookOwner`/`_spellBookId` 进 `War3HudMenuState`（`[ComponentOf(typeof(Scene))]`），读写走 `War3HudMenuSystem`；宿主只留 `OpenSpellBook`/`BackFromSpellBook` 两行转发，`SpellBookOwner` 改 `SpellBookOwnerId`（组件存 `SimulationId`），渲染侧改 id 比较。去掉 `War3HudMenuSystem → War3SceneStateViewSystem` 依赖，避免 CCD001 类环。
2. **HUD 脚本面板**：`_questStates`/`_defeatConditionStates`/`_timedTextStates` 进 `War3HudScriptPanels` + `War3HudScriptPanelSystem`。
3. **相机**：`War3CameraState` 承接 `Bounds`/`Margins`/`Target`/`Position`/`SmoothedTarget`/`ShakeOffset`/`FieldOfView`/`NearZ`/`FarZ`/水平·垂直·滚转角/距离/`ZOffset`/局部俯仰·偏航/距离倍率/平滑因子/`FieldTransitions`；`War3Camera` 只留控制器、平移、噪声、震屏计时等每帧过程状态与推导。
4. **在建集合**：`Ui.cs` 的 `_constructingUnits` 进 `War3PresentationView.ConstructingUnits`，`War3GameScene` 的 `Ui`/`Presentation` 分片不再有实例字段。
5. **HUD 帧状态**：新建 `War3HudFrameState`（`[ComponentOf(typeof(Scene))]`）+ `War3HudFrameSystem`，承接食物用量、游戏内时间、单位信息面板可见性、镶边可见性；`GameHudScreen` 删掉 `_gold`/`_lumber`/`_food`/`_foodCap`/`_timeOfDay` 五个字段（其中三个只写不读），维持费用提示与时间视图改读组件。

6. **地图选择界面**：`MapSelectionScreen` 的 `PageIndex`/`SelectedMap`/`SelectedRacePreference` 迁入 `UIMapSelectComponent`（`[ComponentOf(typeof(UI))]`），视图只经 `EntityRef<UIMapSelectComponent>` 读写，`AttachState` 在组件 `Awake` 里注入。

剩余：

- `GameHudScreen` 的控件缓存（`UiContainer` 子类实例、按钮/提示串、`SlotEntryResolver` 等委托）属于 HUD 渲染层：这些字段全是构造期注入的渲染节点与查询委托，没有游戏状态可下沉。
- 四个 HUD 帧类已核查：`TopBarFrame`/`AboutDialogFrame`/`UnitInfoPanelFrame`/`MinimapFrame` 的实例字段除 `TopBarFrame` 的 7 个每帧计数器（FPS 4 个、时钟 2 个、`_classicOffsetX`）外全部是 `readonly` 的 `ButtonFrame`/`StringFrame`/`TextureFrame`/`ITexture` 引用。没有游戏状态可抽，迁移形态只能是随 FDF 插件整体搬出游戏程序集，不做组件化。
- `War3GameScene` 分片：`Lifecycle` 的 `_exiting`/`_back`、`Players` 的 `EntityRef<PlayerSlot>[24]`，属场景生命周期胶水，最后收。

验收同 §6：每切一刀 build 0 Error + BootyBay 冒烟，HUD/相机相关再看截图（`SmokeShot`）。

**建造链路（本轮顺带修）**

- `JassConstructionSystem` 落位失败补 `Hint` 回执；`War3GameScene.SendBuildQuery`/`War3SceneCommandSystem.SendBuildQuery` 发送前确认 `ProcessInnerSender` 与发送委托可用，避免"UI 等回执、包没发出去"的假死；冒烟侧对 3 秒无回执换点重试。
- 冒烟加建造阻塞判定：建筑计划未完成时，专职建造农民连续 5 秒无推进（不移动、工地剩余不减、无新建筑）即打印 `[SMOKE] 建造阻塞` 并退出，不再跑满 `--run-seconds`。

## 5. 保留项（2026-12-12 复查）

复查原则：War3 游戏逻辑必须 ECS 化或转插件；只有第三方/引擎边界、协议结构、必须与原生内存布局对齐的数据镜像才留在这里。原判据「字段全 readonly，所以是静态数据」不再成立——类型里只要有 `Layout`/`Update`/`Draw` 或可变状态，就是逻辑。

### 5.1 保留（有边界理由）

| 项 | 规模 | 依据 | 归属 |
| --- | --- | --- | --- |
| MemoryPack 消息 DTO（`War3AbilityCooldownInfo` 等 5 个） | `War3UnitMessages.cs` | 协议结构，改 struct 会破 §7 的 message 边界 | Share 协议层 |
| `War3ArchiveLease`、`War3ResourceManager` | 585 行 | MPQ/文件 IO 与租约，`IDisposable` 生命周期跟引擎走，不含战斗/经济规则 | 资源层，可整包转插件（§5.3） |
| `BTInput`/`BTOutput` | 40 行 | 行为树编辑器特性类型，不进运行时 | Editor |
| NativeMirror 的 struct 部分 | 见 5.2 | 带 `+0x??` 偏移的布局镜像，改字段会破原生对齐 | 数据镜像 |

### 5.2 撤销的「保留」（原判断有误，纳入迁移）

| 项 | 规模 | 原判断 | 复查结论 |
| --- | --- | --- | --- |
| `TopBarFrame`/`AboutDialogFrame`/`UnitInfoPanelFrame`/`MinimapFrame` | 227/630/636/573 行 | 「静态只读表」 | 四个都是 `UiContainer` 子类，有构造、`Layout`、`Update`、`Draw`、点击/拖拽实现，是 War3 HUD 渲染逻辑 → 转 FDF 插件或按 ECS 化 |
| NativeMirror 的 33 个 class | 112 文件 / 9,762 行 | 「按 §7 边界保留」 | struct 镜像是数据；class 里的寻路/移动逻辑要迁系统，先做「脱镜像基类」决策（`CLrPath`/`CPrCluster`/`MovementGroup` 不再继承 `CAgentWar3`） |
| `War3GameplayConfig`（ModelView 同名 class） | 飘字样式表 | 「静态数据常量」 | 与 Share 的 `struct War3GameplayConfig` 同名不同物，容易误判；飘字样式属表现数据，应并进飘字组件或改名 |
| `FrostArmorConstants`、`CommandStrings` | — | 列入保留 | 已不存在（只剩资源名 `Units\CommandStrings.txt`），记录删除 |
| `[EnableClass]` 76 个 | — | 统计数字 | 现在 97 个，随 5.2/5.3 迁移递减 |

### 5.3 复查新增的迁移目标

- **HUD 帧类**：四个 `*Frame` 共 2,066 行。ECS 路线是先建 `War3HudFrameState`（可见性/布局矩形/选中项/按钮缓存），帧类退化为布局绘制；插件路线是随 FDF 插件整体搬出 Game 程序集。两条路都要求帧类不再直接持有游戏状态。
- **资源层插件化**：`War3ResourceManager` + `War3ArchiveLease` + `MpqArchive` 调用面整体搬出游戏程序集，P5 收口后评估。
- **原生镜像拆分**：`NativeMirror` 的 struct 只留布局，行为迁 `PathingSystem` 系列，依赖「脱镜像基类」决策。

## 6. 验收

- `dotnet build Launcher.csproj` 0 Error（分析器全开；`-p:RunAnalyzers=false` 只用于诊断，不作为提交依据）。
- 冒烟按 `测试流程.md` 第二段，固定 BootyBay：

```bash
cd /Volumes/Data/Work/WorldEditor/Launcher
pkill -f "smoke --run-seconds"
/Applications/Godot_mono.app/Contents/MacOS/Godot --path . -- \
  --play '(2)BootyBay.gmap' --race 1 --players 1 --time 2 \
  --smoke --run-seconds 600 > /tmp/smoke.log 2>&1
grep -E "\[SMOKE\] 阶段|经济|状态|野怪" /tmp/smoke.log
```

- 通过标准同 `测试流程.md`：经济行金/木增长、农民 ≥ 6、祭坛/兵营 `在建=False`、英雄 `hpal` 出现且参战、步兵 ≥ 2、野怪被击杀；`grep -ciE "exception|unhandled"` 为 0。冒烟脚本在英雄到 2 级后 10 秒自动退出，`--run-seconds 600` 是兜底。

## 7. 边界

- 不改 `test/ET/Packages`（ET 框架原实现）与 `MemoryPack` 第三方包。
- 不改 FDF 引擎与新增插件（第三方打包管理）。
- 不改 JASS 镜像运行时与 `War3UnitMessages` 的 message 结构。
- `COrder` 家族（含嵌套 `PlayerHarvestOrder`、`PlayerRepairOrder`）与路径镜像按原布局保留。
