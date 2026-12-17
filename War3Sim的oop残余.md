# War3Sim 的 OOP 残余（Launcher）

War3 游戏逻辑最终全部 ECS 化，或以插件形式隔离；本文件只记录当前形状与剩余工作。

## 1. 判断标准

只按形状判断：

- **已 ECS**：`Entity`/`Component`（`[ComponentOf]`，挂在 `WorldEntity`/`Unit`/`Scene` 上）、`AEvent`/`EventSystem`、`enum`、`struct`（数据载体）、`static class` 扩展方法（行为）、`readonly` 数据常量（`[StaticField]`）。
- **OOP 残余**：普通 `class`，尤其是带继承链、用 `new` 构造、用字段保存状态、方法直接改自身状态的类型。
- 行为落在 `[EntitySystemOf]` 系统、`[Event]` 处理器或扩展方法；`Entity` 上只放字段。

分析器强制：`ET0006`、`ET0007`/`ET0010`、`ET0011`、`ET0014`、`ET0024`、`ET0032`、`ET0204`（record 为 error）、`CCD001`（禁止声明 class）。

## 2. Launcher 现状

**仿真层**

- `WorldEntity`：41 个 `[ComponentOf(typeof(WorldEntity))]` 组件承接世界状态（事件订阅、特效池、采集认领、物品放置、午夜/时钟、目标/排斥/集结点成员、英雄选择序、掉落表、对话/定时文字/作弊/建筑掩码缓存、路径工作队列、`CLrPathingSys`/`CLrPathingAcc`、`PathingMap`、`Terrain`、`War3GameplayConfig`、脚本环境、金矿通道等）。
- `World.cs`：590 行，只剩组件转发属性与少量真逻辑入口（`AttachScene`、`Publish`、`BindCreatedUnit`、`NotifySpellManaPaid`、`PrimaryWorkersOf`/`TrackPrimaryWorkerSpawn`、`ApplyExternalUnitStates`）。分片行为在 `WorldSpatialSystem`、`WorldTargetingSystem`、`WorldRelationMemberSystem`、`WorldMechanismMemberSystem`、`WorldDamageMemberSystem`、`WorldRepulseCandidateSystem`、`WorldUnitLookupSystem`、`WorldUiMemberSystem`、`WorldHeroSelectionOrderSystem`、`WorldSpatialFlushSystem`、`WorldOrderTargetNotificationSystem`、`WorldRallySystem`、`WorldEntityAccessSystem`。
- `UnitLegacy`：组件容器 + 门面属性，状态在 `Src/Units/Components/` 的 211 个 `[ComponentOf(typeof(Unit))]` 组件里；`UnitFactory.Create` 的 bind 钩子和 `World.BindCreatedUnit` 保证实体先于类型初始化存在。
- 能力：`AbilityAspect`（`[ChildOf(typeof(Unit))]`）是每个能力挂在自己单位下的实体，承接 `Level`/`SourceItem`/`Cooldown`/`CooldownRemaining`/`ManaCost`/`ScriptHideCount`/`CommandInstanceId`/`AttachmentVersion`/`LastTickStep`、等级数值/目标规则快照，以及光环的 `AuraRadius`/`AuraTargets`；施法期状态在 `AbilityAspect.Cast`、Buff 特征在 `AbilityAspect.Buff`（两个 struct）；技能施放效果（`OnEffect`，159 个覆写）、出生（`OnSpawn`，20 个）、升级/降级（`OnLevelUp`/`OnLevelDown`，66 个）、挂接/移除（`OnAdd`/`OnRemove`，140 个）与入射伤害修改（`ModifyIncomingDamage`）均已收进 `AbilityDispatchSystem` 类型分派；挂接/移除行为已并入各 `*System`（101 个），仅 `Buff`/`AuraBuff` 等 14 个因依赖抽象 `OnBuffAdd`/`OnBuffRemove` 或私有 partial 字段保留类上非虚 `ApplyOnAdd`/`ApplyOnRemove`，`Ability` 上不再有该虚方法，`ApplyIncomingDamage` 非虚，`Ability`/`Buff` 只在未挂接时各持一份 detached struct，挂接/摘除整块拷贝一次，不再逐字段双写。`Ability` / `ObjectDataAbility` 已改为接口契约，`ObjectDataBuff` 已合并为 `IsBuffKind` 标记；`ObjectDataAbilityFactorySystem` 直接创建未挂接 `AbilityAspect` 实体，`AbilityAspect` 实现 `ObjectDataAbility` 并持有 `AbilityUnattachedState Unattached`，挂接时复用自身实体，`CastState`/`BuffState` 等状态经 `AbilityFacadeSystem` 扩展成员转发；`AbilityContainer` 内部存 `List<EntityRef<AbilityAspect>>`，`Items` 直接返回按版本缓存的 `Ability[]` 投影（`AbilityAspect` 即能力实体）；`AbilityAspect.Runtime` 已删除，生产队列/物品主动技能/怪物诱饵等运行期能力改由 `AbilityRuntimeKind` 与 `AbilityUnattachedState`/`AbilityAspect` 状态数据区分。
- 技能模板化：可变状态进 `Unit*State` 组件（按 Buff/Ability 实例键控），生命周期/逐帧行为进 `*System`；`Runtime*Ability` 普通类已全部移除，改为 `AbilityRuntimeKind` 与 `AbilityAspect`/`AbilityUnattachedState` 状态，`ProductionQueueJob`/`ProductionQueueJobKind` 仅作数据载体。`Simulation/Configuration` 当前有 288 个 `*System.cs`。
- 光环数值统一走 `GetLevelFloat`/`GetLevelInt` 快照，半径与目标掩码统一进 `AbilityAspect`，升级钩子由 `AbilityDispatchSystem` 分派。
- 生命周期、攻击、逐技能 Tick 已全部收进 `AbilityDispatch*` 类型分派，无 `OnTick` 虚方法与覆写表；`Buff` 到期与 `AuraBuff` 衰减也走系统回退。
- 配置：`War3ObjectData` 已是 `War3ObjectDataStorage` 实体 + 读句柄 struct；`War3TypeData`/`UnitTypeData`/`AbilityTypeData`/`BuffTypeData`/`ItemTypeData`/`DestructableTypeData`/`UpgradeTypeData` 读表条目已统一为 `War3TypeDataStorage` 实体 + 读句柄 struct，运行时数值已改为快照：`AbilityAspect.LevelNumbers` 存“字段 + 数据指针 → 当级数值”，`LevelTargets` 存“等级 → 目标掩码”；`AbilityDataSystem.GetLevelFloat/GetLevelString/GetLevelTargets` 的读取顺序是运行时改数 → 等级快照 → 配置表。`RuntimeAbilityNumbers.Read*` 直读仍有 **32 处**（数值 20、字符串 8、目标规则 3、helper 1），全部是从其他对象/固定等级读表，不再落在技能自身的运行时装配路径上。
- 事件/容器：`EventContext` 只有字段 + `EventContextSystem`；`War3EventSubscriptions` 是 `WorldEntity` 组件；组件内只放 `List<EntityRef<T>>`，`World` 只存标量缓存。
- Jass 门面：`JassGameNatives` 已改为 `WorldHostBridge` 的子 Entity（`[EnableMethod]` 保留 partial 行为），状态（`World`/`Objects`/`ViewPlayer`）在实体上，行为在 68 个 `*System.cs`（9,388 行）；嵌套订单 `PlayerHarvestOrder` 独立文件，`JassGameNatives.Models.cs`/`Compat.cs` 不再计入快照。

**客户端**

- 场景：`War3GameScene` 已改为 `[ChildOf(typeof(Scene))]` Entity（`[EnableMethod]` 保留 partial 行为），`Node`/`ClientScene`/`_stateView`/`Hooks` 与冒烟字段都在实体上，partial 文件不再计入快照；退出标志在 `War3GameSceneLifecycleState`（Scene 组件），游戏状态都在 `War3SceneStateView`（`Entity`）及其系统里；玩家槽注册表是 `War3SceneStateView.PlayerSlots`。
- 单位：`Unit`（视图）与 `EcsUnit`（镜像实体）都是 `Entity`；`UnitVisualComponent`/`UnitAnimationComponent`/`UnitShadowComponent` 按职责拆组件。
- 相机/HUD/输入/地面物品/浮动文字/特效/建筑放置/拖拽预览：均已实体化为 `Entity` + 组件 + 系统。`War3Camera` 的平移/插入键/朝向/软跟随状态进 `War3CameraState`；`War3CommandInteractionComponent` 的待选命令、物品槽、自动施法点击时间进 `War3CommandInteractionState`；相机/音频状态上报计时进 `War3SceneSettingsComponent`。
- UI：`GameHudScreen` 已改为 Scene 子 Entity，28 个外部注入回调收进 `GameHudScreenHooks`，控件/状态字段在实体上；`*Frame` 等仍是 `UiContainer`/`Control` 子类，按节点生命周期保留；HUD 菜单、脚本面板、帧状态、相机状态在 Scene 组件，`TopBarFrame` 的 FPS/时钟计数器进 `War3HudFrameState`，`MinimapFrame` 的视口/单位/雾/标记/滤镜/拖拽状态进 `War3MinimapState`，`UnitInfoPanelFrame` 的显示标志/面板位置/buff 缓存进 `War3UnitInfoPanelState`，`AllianceDialogFrame`/`ChatFrame`/`QuestDialogFrame`/`HeroBarFrame`/`CommandErrorFrame`/`PortraitFrame`/`InventoryFrame`/`TimedTextFrame`/`AboutDialogFrame`/`SelectionGroupFrame`/`QueueIconRowFrame`/`IdlePeonFrame` 的实例状态也各有 `War3*State` 组件；`MapSelectionScreen` 已拆成 `MapSelectionViewState` 实体 + 只读句柄 struct，地图列表/当前选择/分页/预览在 `UIMapSelectComponent`，控件接线在 `MapSelectionViewStateSystem`。
- `War3GameScene.Smoke.cs`（1,062 行）是测试驱动胶水，不是游戏规则。

**规约**

- 不写注释；名字表达功能。
- 不用 `record`、不用 static 辅助类（用扩展方法/静态系统）、不用 `[EnableAccessEntiyChild]`/`[AllowEntityMember]` 绕过分析器。
- 每次改动：`dotnet build Launcher.csproj` 0 Error → 检查点按 `测试流程.md` 冒烟。

## 3. 剩余规模

`OOP备份/` 目录已删除。War3Sim 非协议普通类已清零，仅保留 `Packages/Model/Share/War3Unit/Command/War3BuildQueryMessages.cs`（42 行）与 `War3PathMessages.cs`（35 行）中的 3 个 `MessageObject` 协议 DTO 作为协议边界。

剩余的结构性 OOP 集中在 `CProximityMap`、视图 `*Frame`、`ConstructionProgress` 的种子/回调已进 `War3ConstructionState`，剩余薄转发；`MovementExecution`、`War3Camera`、`UnitSceneComponent`、`War3CommandInteractionComponent`、`War3TerrainConfig`、`GameUserSettings`、`GlueModelLayer`、`War3UiTextureResolver` 已是句柄/数据 struct，不属于残余；`ChatFrame` 的聊天历史/帧池已进 `War3ChatFrameState`；`War3LoadingScreenRenderer` 已拆成 `War3LoadingScreenState` 实体 + 句柄 struct + 渲染系统；`MapWorldBuilder` 已拆成 `MapWorldBuilderState` 实体 + 句柄 struct + `MapWorldBuilderSystem` 扩展方法；`War3UnitType` 已改为 struct 配置数据；`CProximityMap` 已拆成 `CProximityMapStorage` 实体 + 句柄 struct，`CBaseMap` 抽象类已删除；`CLrPathingSys` 与 `CLrPathingAcc` 已改为 `War3PathingState` 子 Entity；`NativeAgentSpatialQuery` 已改为 `War3SpatialMirrorState` 子 Entity，`SearchEngine`/`PathCursor` 已改为 Entity，`NativeRelationClock` 已改为 Entity，`NativeRelationClockTimer` 独立文件；`NativeRng`/`NativeScriptRandom` 已改为 Entity，`Pyramid` 已改为 `War3SpatialMirrorState` 子 Entity，`PyramidCtx` 已改为 Entity，`PyramidLevel` 已改为 struct，`NativeFineSlotCursor` 已改为 Entity；`CAgent` 已改为 struct，`CellRecordTable` 已独立文件出 `Pyramid.cs`，`CTask`/`CTaskPoint` 已改为 struct，`TaskOwner` 已改为 Entity，`MotionHost` 已改为 struct，`IpseTypes` 的 `PoPoint`/`PoPointPool`/`PrRelation`/`RlAgent` 已改为 Entity，`CUnit` 与 `NativeRelationClockTimer` 已改为 Entity，原生镜像 `CAbilityAttack`/`CAbilitySleepAlways` 已删除，睡眠标志/计数器/视觉列表/订阅已迁入 `UnitSleepState`，`CAbilityAttack`/`CAbilityMove` 的可变字段迁入 `AbilityAspect` 的 `Attack`/`Move` 状态结构并在摘除时回存分离态，`Buff` 的 Caster/SourceAbility/视觉缓存与 `ObjectDataBuff` 增量已迁入 `AbilityAspect.Buff`，`CAbilityWarp`/`CAbilityRally`/`CAbilityGoldMineBase` 专用状态迁入 `AbilityAspect` 并在摘除时回存，清理 `RuntimeHarvestAbility` 未使用残留字段，删除 `AbilityDisplayBuff` 与 `RuntimePassiveFallbackAbility`（改为 `ObjectDataBuff` 展示标记与 `ObjectDataAbility` 分派），删除 `RuntimeInvulnerableAbility`/`RuntimeMaxLifeBonusAbility`/`RuntimeMaxManaBonusAbility`/`RuntimeMagicImmunityAbility`/`RuntimeLocustAbility`/`RuntimeEtherealAbility`/`RuntimeGhostAbility`/`RuntimePassiveDefenseAbility`/`RuntimePermanentInvisibilityAbility`/`RuntimeInvisibleGhostAbility`/`RuntimeFlareAbility`/`RuntimeRevengeAbility`/`RuntimePermanentAttributeAbility`（按 rawcode 由 `ObjectDataAbility` 分派），`OccupancyRecord` 字段已折入 `CellRecordTable.Record`，`Hero` 分离态进度已并入 `AbilityUnattachedState`；`Ability` 的字段/配置已全部并入 `AbilityUnattachedState` 结构，`PermanentReferenceCount`/`IsTechTreeLocked` 已迁入 `AbilityAspect`；`NativeAgentSpatialQueryContext`/`PathingOwnerHistory` 已改为 struct；`CargoHold.cs` 未使用的旧 `UnitCargoHoldDataAwakeSystem` 已删除；`TreeState` 已拆成 `TreeStateStorage` 实体 + 句柄 struct；`MeleeHudController` 已改为只读句柄 struct，宿主/命令源/命令路由/UiSounds 在 `War3HudScreenState`；`War3ObjectData` 已拆成 `War3ObjectDataStorage` 实体 + 句柄 struct，字典/元数据挂到 `War3GameDataSource` 子实体；`War3TypeData` 读表类族已统一为 `War3TypeDataStorage` 实体 + 句柄 struct，旧子类已删除；`MapSelectionScreen` 已拆成 `MapSelectionViewState` 实体 + 只读句柄 struct，自定义 FDF 控件移入 `MapSelectionWidgets.cs`；`War3GameScene` 45 个 partial 已整体改为 Entity，`SmokeBuildOrder` 独立文件；`GameHudScreen` 已改为 Entity，委托字段收进 `GameHudScreenHooks`；`TargetAttackExecution` 已改为 readonly struct；`AllianceDialogFrame`/`QuestDialogFrame`/`ChatFrame`/`RaceSelectionDialogFrame` 已拆成状态实体 + 只读句柄 struct，槽位/列表行/菱形控件与宿主帧移入 `MapSelectionWidgets.cs`。

### 非快照普通类审计

- 已清理 gameplay/命令卡普通类：`PointAttackExecution` 改为 `readonly struct`（运行态仍由 `PointAttackRuntime`/`UnitPointAttackState` 保存）、`AbilityCache` 改为 struct、`NativeCommandDescriptor<T>`/`NativeCommandCardState<T>` 改为 struct（命令卡状态以字典为单一数据源，写入通过显式方法回写）、删除无创建点的 `PointAgentBinding` 及 `CTaskPoint.TakePointReference`/`BindPointToMover`。
- 剩余非快照普通类均为明确边界，不属于 ECS gameplay 规则：
  - 协议 DTO：`War3BuildQueryMessages.cs`/`War3PathMessages.cs` 的 3 个 `MessageObject` 与 `War3UnitMessages` 的协议数据类（ET ProtoMessageAnalyzer/MemoryPack 强制 `partial class`）。
  - 已值类型化数据/缓存：`PathingTextureMask`/`PathingOverlay` 改为 readonly struct（空值用 `Nullable`），`RuntimeConfigCache.Parsed` 改为 struct + `StrongBox<Parsed>` 弱键缓存（对外 API 不变）；`CantPathPlacementTypeRegistry`、`CantPathAbilityTypeRegistry`、`CantPathCandidateSearchInputs`、`CantPathVisibilityCacheEntry`、`NeighborBucket`、`PathingSingleton` 改为 struct；删除无引用的 `SeparationObject`。
  - NativeMirror 已实体化：`OrderPointData`、`ContextLinkNode` 改为 `Entity`，`COrderState.Point54`/`CTaskPoint.Point4c`/`TaskOwner.Link24`/`ChildrenHead78` 改用 `EntityRef` 或手动属性；移除未使用的 `OrderPointData.OnZeroReferences`。
  - `PlacementQuery` 已改为 `Entity`：委托回调收进 `PlacementQueryCallbacks` struct，`PathCursor.ArcQuery`/`SearchEngine.ArcQuery` 使用 `EntityRef` 手动属性，`CantPathRelationLongCellContext.Query` 使用 `EntityRef` 初始化。
  - `CAbility` 已改为 `Entity`（两个 partial 声明属于同一实体类型），`AbilityCache`/`CUnit.Abilities`/`CantPathAbilityEntry` 改由 `EntityRef<CAbility>` 持有；`AbilityOwnerContext`、`NativeAgentContext` 改为 struct，`NativeAgentHandleTable<T>` 约束改为 `where T:struct`。
  - NativeMirror 已无普通类边界；其余数据/注册表/雾面容器均已值类型化：`CantPathPlacementTypeRegistry`、`CantPathAbilityTypeRegistry`、`CantPathAbilityClass`、`CantPathRelatedClassLink`、`CantPathCandidateSearchInputs`、`CantPathVisibilityCacheEntry`、`CantPathRelationObjectPlane`、`CantPathRelationSpecialPlane`、`CantPathRelationLongCellContext`、`NeighborBucket`、`PathingSingleton`、`AbilityCache`；`OrderPointData`、`ContextLinkNode` 为 Entity；`SeparationObject` 已删除。
  - `EventContext` 已改为 `Entity`：保留池化与同步派发语义，`_damageDispatch` 改为 `EntityRef<EventContext>`，池改为 `Stack<EntityRef<EventContext>>`，`Snapshot()` 显式复制全部事件字段并生成独立实体身份；`War3WorldScratchState.CurrentDamageDispatch` 改用 `EntityRef<EventContext>` 手动属性，删除未使用的 `OrderQueue._orderContext`/`_orderContextInUse`。
  - `MpqArchive` 已改为 `Entity`：委托访问器收进 `MpqArchiveAccess` struct，覆写空 `Dispose()` 保持原资源语义，`War3ArchiveLeaseSystem.SharedArchiveState.Archive` 改用 `EntityRef<MpqArchive>` 手动属性。
  - 最终仅保留协议 DTO 普通类边界：`C2M_War3BuildQuery`/`M2C_War3BuildQuery`/`M2C_War3UnitPath` 由 ET `MessageObject` + MemoryPack 强制 `partial class`；非协议普通类边界已清零。
  - 已实体化数据网格：`TerrainGrid` 改为 `Entity` 实体（分离态构造），`War3TerrainState`/`War3FogState`/`War3CollisionState`/`War3SpatialMirrorState`/`War3BlightCacheState`/`CProximityMapStorage`/`FogOfWar`/`SimWar3Pathfinding`/`War3WorldView` 的地形字段改为 `EntityRef<TerrainGrid>` 或手动属性；`BlightApplied` 委托事件移除，改为经 `World.SceneJass` 直接通知。
  - `UnitLegacy`、`JassGameNatives`、`CLrPathingAcc` 等 partial 声明由其余 partial 继承 `Entity`，不是普通类。

## 4. 剩余路线与优先级

| 优先级 | 工作 | 体量 | 位置 |
| --- | --- | --- | --- |
| 0 | `UnitLegacy` 去 OOP 化：把门面属性/方法与状态迁入组件与系统 | 629 行 | `Src/Units/UnitLegacy.cs` |
| 1 | P5 状态组件化（方案 A） | 视图层 0 / 0 行 | `ModelView/Client/GameView/**` |
| 2 | `CProximityMap` 已句柄 struct 化；继续收薄路径镜像转发属性 | 路径镜像 | `Src/Core/Pathing/**` |
| 3 | `War3ObjectData`/`War3TypeData` 读表族已句柄 struct 化；继续清理其余配置类 | 配置 | `Model/Share/War3Sim/.../Configuration` |

- P0 `UnitLegacy`：当前仍保留大量门面属性与行为方法，作为 OOP 残余纳入后续 ECS 重构任务，优先拆出为 `Src/Units/Components/` 组件与会话系统。
- P4 能力/Buff：技能自身运行时装配已无 `RuntimeAbilityNumbers.Read*` 直读；剩余 32 处只在外部数据对象（物品/商店/JASS）按固定等级读表；`RuntimeAbilityConstructorTable` 随模板化逐族收缩。
- P5 视图：按方案 A 继续把节点上仍保存的可变实例状态迁入 `[ComponentOf(typeof(Scene))]` 组件，行为留在节点；
- P3 路径/订单：`MovementGroup`/`CPrCluster`/`CLrPath`/`MovementRequest`/`MovementExecution` 均为句柄 struct；`COrder` 已改为接口并由 `OrderEntity : Entity` 实现，点/目标/运输订单由 `COrderShape` 区分，点与运输数据直接落在 `COrderState`；剩余 `CProximityMap` 内部算法容器与 `MovementExecution` 薄转发属性按系统收薄。

## 5. 保留项

| 项 | 依据 | 归属 |
| --- | --- | --- |
| MemoryPack 消息 DTO（`War3AbilityCooldownInfo`、`C2M_War3BuildQuery`、`M2C_War3BuildQuery`、`M2C_War3UnitPath` 等） | 协议结构；ET `ProtoMessageAnalyzer` 强制 `partial class` + 继承 `MessageObject`，属于协议边界而非游戏规则 | Share 协议层 |
| `War3ArchiveLease`、`War3ResourceManager` | MPQ/文件 IO 与租约，`IDisposable` 跟引擎走，不含战斗/经济规则；`MpqArchive` 已改为 `Entity` 资源适配 | 资源层，可整包转插件 |
| `BTInput`/`BTOutput` | 行为树编辑器特性类型，不进运行时 | Editor |
| NativeMirror 的 `struct` | 带原生偏移的布局镜像 | 数据镜像 |
| `COrder` 家族（含嵌套 `PlayerHarvestOrder`、`PlayerRepairOrder`） | `COrder` 已是接口，由 `OrderEntity : Entity` 持有 `COrderState`；运输子类已并入 `COrderShape` | 订单实体边界 |
| `ObjectDataAbility` | 已改为接口，由 `AbilityAspect` 直接实现；运行期实体挂接与未挂接状态统一在 `AbilityAspect` | 能力装配接口边界 |
| `*Frame` 等 UI 帧类（`UiContainer`/`Control` 子类） | 节点生命周期由引擎驱动 | 视图层，随 FDF 插件迁出 |
| `War3GameScene.Smoke.cs` | 冒烟测试驱动，不是游戏规则 | 测试胶水 |
| `AbilityUnattachedState` 的 `_rawcode`/`_levelFallback` 等 | 能力挂到 `AbilityAspect` 之前必须可读的身份/等级回退值 | 能力装配边界 |
| 外部数据对象的等级读表（物品/商店/JASS 等 32 处） | 读取对象不是技能自身实例，无快照可挂 | 随对应系统改造 |
| `CPriorityQSlim`、`CProximityMap`、`CPathingFootprint` 的 freelist/jobId/reach cache | 路径引擎内部算法容器与惰性缓存，不承载单位/世界规则 | P3 引擎重写时整体替换 |
| `*Frame` 的字体缩放/标题文本/打开标志 | 纯控件设置，随 FDF 插件迁出 | 视图层 |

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
- P4 改造必须带双读对照：临时在 `AbilityDataSystem.GetLevelFloat/GetLevelInt` 挂新旧对读探针，冒烟确认 `[NUMPROBE] compared≥7000` 且 `NUMDIFF=0`，再删探针重跑正式冒烟。

## 7. 边界

- 不改 `test/ET/Packages` 与 `MemoryPack` 第三方包。
- 不改 FDF 引擎与新增插件（第三方打包管理）。
- 不改 JASS 镜像运行时与 `War3UnitMessages` 的 message 结构。
- `COrder` 家族与路径镜像按原布局保留，直到 P3 的脱镜像/订单重写落地。

## 8. 改造约束

1. **句柄 struct 模式**：普通类要消失时，改为 `readonly struct` 只持 `Id + EntityRef<Storage>`，数据放 `[ChildOf(typeof(Scene))] XxxStorage`；所有属性转发到 Storage；重载 `==`/`!=` 把 `Storage == null` 视为空；`Equals/GetHashCode` 用 Id。
2. **`CCD001` 是类型级环检测**（`Packages/Analyzer/ClassCircularDependencyAnalyzer.cs`）：A 类型调 B、B 又调 A 就报错。普通类可以把行为整体搬进系统，前提是类不再调用系统；`*Frame` 等 UI 帧类不能这么做，只做“状态进组件”，行为留在节点；`War3GameScene` 已改为 Entity 并用 `[EnableMethod]` 保留 partial 行为。
   - 分析器规则保持原样，不用 `[IgnoreCircularDependency]` 绕过。`Launcher/.editorconfig` 当前剩余 **1 个文件** 的 `CCD001` 精确抑制；此前已拆分 NativeMirror、War3GameplayConfig、War3ArchiveLease、CPrCluster、CProximityMap、AbilityTargetModeTable/Channel、Jass 订单、单位桥接等外层循环，并清理句柄构造/取值、单位武器初始化、动画视图同步、Jass 资源读写、关系游标工厂、联盟控制、粮食事件、枯化通知、集结点扩展与目标规则等耦合；此前拆掉 `AbilityContainer`/`RegistrationBatch`、`COrderDataSystem`/`OrderEntity` 、`HeroAbilityStateSystem` 包装层、`JassGameNatives.Tick` 调度、`War3*Ops` 组件逻辑内联与战斗目标/门面系统合并、Buff 工厂属性读取内联、订单行为分发合并、Buff/能力扩展门面合并、技能订单分发合并、物品使用/背包/物品转移系统合并、商店库存/生产/建造/背包物品/集群选择/速度/群组订单/季风迷雾/光环加成/暴击能力门面/黑暗之门暴雪/凤凰蛋不稳定转化/民兵虫群/德鲁伊施法AI与通道技能/单位空间/运输舱操作/施法订单与订单分发/物品法球门面/采金伐木订单分发/战斗/单位门面与订单分发/能力特征/战役光环与技能分派/对象能力门面/路径行为加速/凤凰蛋不稳定转化与通道技能/路径工作调度与集群速度/暴雪黑暗之门与通道技能/季风迷雾与虫群民兵/技能调度与能力分派/通道技能与能力门面/Jass生产建造与技能分派/虫群民兵迷雾与能力门面/集群速度/能力工厂静态辅助与能力分派/单位门面与能力门面/路径搜索工具与加速系统/单位桥接分片/路径运行柄与邻近图文件/单位桥接/技能分派与能力门面同文件合并/路径加速定义并入能力门面文件循环。剩余强连通分量仍集中在技能分派、订单分派、单位桥接与路径系统，按系统逐个解耦。
3. **实体池复用要清字段**：可回收的 Storage 实现 `IDestroy` + `Destroy` 系统逐字段清空。
4. **`ReferenceEquals` 不可用于 struct**：身份比较一律用 Id。
5. **不并发跑冒烟**：同一时间只跑一个 BootyBay；结束前不要 `pkill -f "smoke --run-seconds"`。
6. **P5 只按方案 A 推进**：行为留在 Godot 节点，可变态搬进 `Scene` 组件；把节点变成纯转发属于重写视图层，需单独立项。
