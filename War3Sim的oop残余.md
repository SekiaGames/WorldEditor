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
- 能力：`AbilityAspect`（`[ChildOf(typeof(Unit))]`）是每个能力挂在自己单位下的实体，承接 `Level`/`SourceItem`/`Cooldown`/`CooldownRemaining`/`ManaCost`/`ScriptHideCount`/`CommandInstanceId`/`AttachmentVersion`/`LastTickStep`、等级数值/目标规则快照，以及光环的 `AuraRadius`/`AuraTargets`；施法期状态在 `AbilityAspect.Cast`、Buff 特征在 `AbilityAspect.Buff`（两个 struct）；技能施放效果（`OnEffect`，159 个覆写）、出生（`OnSpawn`，20 个）、升级/降级（`OnLevelUp`/`OnLevelDown`，66 个）、挂接/移除（`OnAdd`/`OnRemove`，140 个）与入射伤害修改（`ModifyIncomingDamage`）均已收进 `AbilityDispatchSystem` 类型分派；挂接/移除行为已并入各 `*System`（101 个），仅 `Buff`/`AuraBuff` 等 14 个因依赖抽象 `OnBuffAdd`/`OnBuffRemove` 或私有 partial 字段保留类上非虚 `ApplyOnAdd`/`ApplyOnRemove`，`Ability` 上不再有该虚方法，`ApplyIncomingDamage` 非虚，`Ability`/`Buff` 只在未挂接时各持一份 detached struct，挂接/摘除整块拷贝一次，不再逐字段双写。`Ability` 仍是抽象 class，`AbilityContainer` 内部存 `List<EntityRef<AbilityAspect>>`，`AbilityAspect.Runtime` 直连对应 `Ability`，`Items` 返回按版本缓存的 `Ability[]` 投影；Aspect 销毁时清空 `Runtime`，避免实体池复用串引用。
- 技能模板化：可变状态进 `Unit*State` 组件（按 Buff/Ability 实例键控），生命周期/逐帧行为进 `*System`，`Runtime*Ability`/`Buff` 只留只读构造值、等级快照与转发。`Simulation/Configuration` 当前有 270 个 `*System.cs`。
- 光环数值统一走 `GetLevelFloat`/`GetLevelInt` 快照，半径与目标掩码统一进 `AbilityAspect`，升级钩子由 `AbilityDispatchSystem` 分派。
- 生命周期、攻击、逐技能 Tick 已全部收进 `AbilityDispatch*` 类型分派，无 `OnTick` 虚方法与覆写表；`Buff` 到期与 `AuraBuff` 衰减也走系统回退。
- 配置：读表仍是 class（`War3ObjectData`/`War3TypeData` 家族），运行时数值已改为快照：`AbilityAspect.LevelNumbers` 存“字段 + 数据指针 → 当级数值”，`LevelTargets` 存“等级 → 目标掩码”；`AbilityDataSystem.GetLevelFloat/GetLevelString/GetLevelTargets` 的读取顺序是运行时改数 → 等级快照 → 配置表。`RuntimeAbilityNumbers.Read*` 直读仍有 **32 处**（数值 20、字符串 8、目标规则 3、helper 1），全部是从其他对象/固定等级读表，不再落在技能自身的运行时装配路径上。
- 事件/容器：`EventContext` 只有字段 + `EventContextSystem`；`War3EventSubscriptions` 是 `WorldEntity` 组件；组件内只放 `List<EntityRef<T>>`，`World` 只存标量缓存。
- Jass 门面：服务端 3 个 partial / 260 行，行为在 68 个 `*System.cs`（9,388 行）。`JassGameNatives.cs`（55）只剩 4 个转发成员和资源扣减方法；`Harvest.cs`（141）只剩嵌套 `PlayerHarvestOrder`；`OrdersAndItems.cs`（64）只剩静态表。Share 侧 `JassGameNatives.Models.cs`（612）仍是外层普通 class 的 partial，计入残余。

**客户端**

- 场景：`War3GameScene` 的 50 个 partial 共 8,367 行；核心 `Lifecycle` 只保留 `ClientScene`、`_stateView` 与 `_back` 等生命周期胶水，退出标志在 `War3GameSceneLifecycleState`（Scene 组件），游戏状态都在 `War3SceneStateView`（`Entity`）及其系统里；玩家槽注册表是 `War3SceneStateView.PlayerSlots`，`[ComponentOf(typeof(Scene))]` 组件 150 个。
- 单位：`Unit`（视图）与 `EcsUnit`（镜像实体）都是 `Entity`；`UnitVisualComponent`/`UnitAnimationComponent`/`UnitShadowComponent` 按职责拆组件。
- 相机/HUD/输入/地面物品/浮动文字/特效/建筑放置/拖拽预览：均已实体化为 `Entity` + 组件 + 系统。`War3Camera` 的平移/插入键/朝向/软跟随状态进 `War3CameraState`；`War3CommandInteractionComponent` 的待选命令、物品槽、自动施法点击时间进 `War3CommandInteractionState`；相机/音频状态上报计时进 `War3SceneSettingsComponent`。
- UI：`GameHudScreen`、`*Frame` 等仍是 `Control` 子类，按 Godot 节点生命周期保留；HUD 菜单、脚本面板、帧状态、相机状态在 Scene 组件，`TopBarFrame` 的 FPS/时钟计数器进 `War3HudFrameState`，`MinimapFrame` 的视口/单位/雾/标记/滤镜/拖拽状态进 `War3MinimapState`，`UnitInfoPanelFrame` 的显示标志/面板位置/buff 缓存进 `War3UnitInfoPanelState`，`AllianceDialogFrame`/`ChatFrame`/`QuestDialogFrame`/`HeroBarFrame`/`CommandErrorFrame`/`PortraitFrame`/`InventoryFrame`/`TimedTextFrame`/`AboutDialogFrame`/`SelectionGroupFrame`/`QueueIconRowFrame`/`IdlePeonFrame` 的实例状态也各有 `War3*State` 组件；`MapSelectionScreen` 的地图列表/当前选择/分页在 `UIMapSelectComponent`。
- `War3GameScene.Smoke.cs`（1,062 行）是测试驱动胶水，不是游戏规则。

**规约**

- 不写注释；名字表达功能。
- 不用 `record`、不用 static 辅助类（用扩展方法/静态系统）、不用 `[EnableAccessEntiyChild]`/`[AllowEntityMember]` 绕过分析器。
- 每次改动：`dotnet build Launcher.csproj` 0 Error → 检查点按 `测试流程.md` 冒烟。

## 3. 剩余规模

`OOP备份/` 保存尚未实体化的 War3 逻辑当前快照（只收普通 class，不收 enum/static class/struct/Entity）。同步数据见其 `README.md`：**352 个文件 / 36,523 行**。

| 区域 | 文件 | 行数 |
| --- | ---: | ---: |
| 运行时技能装配（Simulation/Configuration） | 191 | 12,613 |
| 视图层（ModelView/Client/GameView） | 54 | 13,287 |
| 路径镜像（Src/Core/Pathing） | 32 | 4,468 |
| Jass 门面（JassEconomy） | 3 | 809 |
| 技能与 Buff（Src/Skills） | 26 | 1,335 |
| 能力（Src/Abilities） | 18 | 1,897 |
| 单位（UnitLegacy 分片） | 11 | 730 |
| 资源（Src/Resources） | 2 | 659 |
| 世界门面（World.cs） | 1 | 590 |
| 订单族（Src/Orders） | 9 | 503 |
| 其它 | 5 | 211 |

最大文件：`GameHudScreen.cs` 1,210、`War3GameScene.Smoke.cs` 1,062、`Presentation.cs` 972、`Ui.cs` 970、`JassGameNatives.Models.cs` 613、`World.cs` 590、`War3ResourceManager.cs` 585、`War3LoadingScreenRenderer.cs` 536、`MapSelectionScreen.cs` 518、`AllianceDialogFrame.cs` 497。

剩余是结构性 OOP：`Ability` 的行为虚方法链已全部改类型分派（`OnEffect`/`OnSpawn`/`OnLevelUp`/`OnLevelDown`/`OnAdd`/`OnRemove`/`CheckCanTarget`/`CheckCanUse`/`OnCastFinished`/`OnDisabledStateChanged`/`OnDeath`/`ModifyIncomingDamage`）；订单族动画入口也已改分派（`COrderWorkAnimation.Animation` 接管 `RootOrder`/`PlayerRepairOrder`/`PlayerHarvestOrder` 三个 `WorkAnimation` 覆写，`WorkAnimationRestartVersion`/`Followup`/`SecondaryTags` 退化为收窄类型上的普通属性；`COrder` 上四个虚属性删除；`VtableVa` 及其三处覆写无任何读取点，直接删除，`Src/Orders` 已无虚成员）；`RuntimeCarrionSwarmAbility.AppliesOnZeroDamage` 改为 `CarrionSwarmAbilitySystem.AppliesOnZeroDamage(self)` 分派（`RuntimeFrostBreathAbility` 一例），`Buff.AutoDispel` 已改 `BuffDispatch.AutoDispel(buff)` 类型分派（23 处覆写删除，`RuntimeEnsnareBuff => Magic`，其余 22 类 `false`，覆盖其子类），`Buff.ShowsDurationBar` 也改为 `BuffDispatch.ShowsDurationBar(buff)`（6 处 `=> true`，默认回落 `TimedLife`）；`Buff` 的 `Positive`/`Magic`/`SpellStealable`/`TimedLife`/`Physical`/`ExpirationRunsWhilePaused` 已全部去虚：`Magic`/`SpellStealable`/4 个 `Positive` 覆写改成构造期写入 `BuffState`（`AbilityDisplayBuff`/`Cyclone`/`SlowAura`/`CommandAura`/`MagicLeash`/`Purge`），只有动态联盟判定的 `RuntimeBanishBuff.Positive` 走 `BuffDispatch.Positive`；`Buff` 的 4 个 `Visual*` 也已收进 `AbilityBuffState`（`VisualModelPath`/`VisualAttachmentPoint`/`VisualAllowedWhileAirborne`/`VisualAgeSeconds` + `HasVisualAgeSeconds`）：六个覆写改成构造期写状态（WindWalk 模型、FrostArmor `chest`、Sleep `overhead`、两条泉水光环空中可见、`AuraBuff` 视觉年龄改走 `VisualAgeElapsed`），`Buff.cs` 现在零虚成员；`Ability.cs` 清掉 16 个零覆写虚成员（`NativeCommandProviderEmpty`/`HasPersistentTargetArts`/`AutoCastPreemptsOrders`/`ProvidesResistantSkin`/`UsesCastOrderTiming`/`IsCastReady`/`CanInterruptCastPoint`/`HasOrderBehavior`/`IsAttackLaunchModifier`/`AttackEffectPriority`/`StopsAttackEffectSelection`/`PrepareAttack`/`CreateBehavior`/`ResolveCastApproachPoint`/`ModifyNativeDamagePacket`/`ModifyFinalDamage`），剩 13 个有覆写的虚成员；`Name`(196) 与 `TargetMode`(191) 已数据化：`Name` 走 `AbilityNameTable`（196 条 `Type→读取器`，按类型链回落到 `ObjectData.GetString("Name",Rawcode)`），`TargetMode` 走 `AbilityTargetModeTable`（182 条常量表 + 9 个动态类型如 `Area`/`Rooted`/`entireMap` 在表前处理），两者都保留派生类先命中自身条目的语义；`CheckConfiguredTarget`(4)/`ResolveCastApproachTarget`(4) 进 `AbilityOrderDispatch`（默认口径抽成 `CheckConfiguredTargetDefault`），`OnDamaged`/`OnCombatAlarm`/`OnEffectDestructable`/`OnSetUnitType`（各 3）进 `AbilityDispatchSystem`（`OnEffectDestructable` 默认仍回落 `OnEffect`）；`SpawnTargetArtsOnCast`(6)/`SpawnSpecialArtsOnCast`(4)/`ObjectDataArtLifeSpan`(3) 去虚，表达式进 `AbilityValueDispatch`，`Ability` 上保留 `protected` 薄包装供 `*Access` 使用；`CheckCastOrder`(18)/`CheckBeforeQueue`(12 两参 + 2 三参) 去虚，覆写体改名 `AcceptsCastOrder`/`AllowsQueue`/`AllowsQueueWithOrder`，由 `AbilityOrderDispatch` 按类型转发（三参默认回落到两参，保持原虚链语义）；`TryAcquireAutoCastTarget`(21) 去虚，`Ability` 变薄包装走 `AbilityAutoCastDispatch`，21 个覆写体改名为 `SearchAutoCastTarget` 实例方法（行为体不动）；`ExpectedChannelDuration`(24)/`ResolveCastOrderId`(13)/`RuntimePreloadArts`(9)/`TickRunsWhilePaused`(8) 四个返回值型虚成员也已去虚，表达式搬进 `AbilityValueDispatch`，`Ability` 上的属性/方法变成薄包装；`SupportsAutoCast`(26 覆写)与 `IsPassive`(17 覆写)已去虚，改由 `AbilityTraitDispatch` 在 `RefreshLevelData` 时算进 `AbilityCastState.AutoCastSupported`/`PassiveKind`（`Native`/`Passive`/`Castable` 三态保留 `_nativePassive` 回落），43 处覆写删除；剩余为 `MovementExecution` 的转发壳（执行期状态已进 `MovementExecutionStorage` 实体；`Create(World,…)` 工厂在创建时挂 Storage，28 处 `new` 已切工厂；`RootOrder._approach` 与 `CastOrder._approach` 这两处无 World 的 detached 构造已改为拿到 Owner 后 `MovementExecution.Create(unit.World, …)` 懒创建，全仓已无 `new MovementExecution(…)` 与 `new(default)` 形态的执行体；`MovementExecutionDetachedState` 已由 struct 改为 `[EnableClass]` 引用类型，使后续 struct 化时按值拷贝能共享同一份 detached 状态（此前丢失写入的根因）；生命周期改为池化复用保留 Storage、未入池时 `Release`；类上剩转发属性；struct 化的真正前置于“执行必须创建即挂 Storage、状态只经实体改”，否则按值拷贝会丢写入（detached 副本写 `_detached` 不回流））、`CProximityMap`、`War3ObjectData` 读表类族、视图 `*Frame` 与 `War3GameScene` 生命周期分片；`ConstructionProgress` 的构造期标量（Style/StartLifeFraction/InitialWorker/BaseGold/BaseLumber）已进 `War3ConstructionState`，只剩委托注入留在能力对象上。

## 4. 剩余路线与优先级

| 优先级 | 工作 | 体量 | 位置 |
| --- | --- | --- | --- |
| 1 | P5 状态组件化（方案 A） | 视图层 54 / 13,287 行 | `ModelView/Client/GameView/**` |
| 2 | `MovementExecution`（339 行）/ `CProximityMap`（289 行）继续瘦身 | 路径镜像 | `Src/Core/Pathing/**` |
| 3 | `War3ObjectData`（139 行）数据容器，行为已在 `War3ObjectDataSystem` | 配置 | `Model/Share/War3Sim/.../Configuration` |

**P4 能力/Buff**

- 技能自身运行时装配已无 `RuntimeAbilityNumbers.Read*` 直读；剩余 32 处只在外部数据对象（物品/商店/JASS）按固定等级读表。
- 状态进 `Unit*State`、行为进系统、类只剩类型标识与只读快照。
- `RuntimeAbilityConstructorTable` 随模板化逐族收缩。

**P5 视图**

- 场景状态、HUD 菜单/脚本面板/帧状态、相机状态、地图选择已组件化；`War3GameScene` 的退出标志在 `War3GameSceneLifecycleState`。
- `_back` 是启动器回调，`ET0010` 禁止实体类持有委托字段/属性，因此保留在节点；加载阶段与暂停标志已在 `State.Settings.Stage`/`State.Sim.Paused`。
- `MapSelectionScreen` 不再持有地图列表，`Maps`/`SelectedMap`/`PageIndex`/`SelectedRacePreference` 统一在 `UIMapSelectComponent`；控件只保留 `_surface`、行按钮池与预览纹理。
- `AboutDialogFrame` 的帧率上限/渲染倍率迁入 `War3AboutDialogState`；其余滑杆值经构造回调写入 `GameUserSettings`，控件保留节点与布局。
- 继续按“状态进 `[ComponentOf(typeof(Scene))]` 组件、行为进系统、`Control` 只留节点接线”推进；`War3GameScene` 的 `Lifecycle` 分片属场景生命周期胶水，最后收。
**P3 路径/订单**

- `MovementGroup`/`CPrCluster`/`CLrPath`/`MovementRequest` 已是“Id + `EntityRef<Storage>`”句柄 struct，存储按 `MovementGroupRegistry`/`MovementRequestRegistry` 懒建回收。
- 进度/停滞/阻塞簿记（最近进展位置、最佳目标距离、进展 tick、阻塞帧、同 blocker 计数、物理重算节流、访问格标记）已在 `UnitPathState`，`MovementExecution` 只读写该组件。
- 初始寻路搜索簿记（是否已建基础路径、fine/coarse 槽位时间戳）也在 `UnitPathState`，每次路线初始化时重置。
- 共享请求簿记（最近发布点、是否有发布点、预算耗尽）在 `UnitPathState`，成员/宿主按单位状态判定。
- 初始路线安装结果（是否到达、预算耗尽、终点、点数、续接计数、尝试/拒签次数）在 `UnitPathState`。
- 最近航点、最近移动结果、地形阻塞次数/位置在 `UnitPathState`；`TerrainGiveUp` 仍按单条执行保留。
- `CommitMovement` 的进度/阻塞/地形判定已外迁到 `MovementCommitSystem`，`MovementExecution` 只留转发。
- 初始路径编排（`TryBuildInitialPath`、`BuildInitialPathImmediately`、`InstallInitialPath`、`AcquireInitialCursor`、`InitialPathIgnore`、`ResetInitialPathBuild`）已外迁到 `MovementInitialPathSystem`。
- 光标状态处理（`HandleCursorState`/`HandleArrivedState`/`HandleGivenUpState`）已外迁到 `MovementCursorStateSystem`。
- 到达/接触/初始化/停滞诊断（`TryFinishArrival`/`TryFinishPathTexContact`/`EnsureInitialized`/`MarkVisitedProgressCell`/`LogStallDiagnostic`）已外迁到 `MovementArrivalSystem`。
- 光标求值与共享请求刷新（`EvaluateCursor`/`RefreshSharedMovementState`/`ApplySharedRequestTarget`）已外迁到 `MovementDriveSystem`。
- 执行分派与请求路线保持判定（`ExecuteRegisteredMovementEvent`/`ExecuteCore`/`ShouldHoldForRequestRouteFailure`）已外迁到 `MovementExecuteSystem`。
- 目标重置/重建/更新与 PathTex 压实判定（`ResetForReuse`/`ResetForRebuild`/`UpdateTarget`/`ResolveMovementTarget`/`PathTexContactPressed`）已外迁到 `MovementTargetSystem`。
- 路径工作预留/座位释放/暂停恢复（`ReleasePathingWorkReservation`/`OnPathingWorkSeatReleased`/`SuspendBehavior`/`ResumeBehavior`/`RequestMoveReqReroute`/`InstallTaskCompletionRadius`）已外迁到 `MovementPathingWorkSystem`。
- `CProximityMap` 的 per-query 空闲链头与 JobId 已迁入 `War3PathingQueryState`（`[ComponentOf(typeof(Scene))]`），地图只留 `EntityRef` 句柄；节点池/格占用仍属路径引擎内部算法容器。
- 生产者/出生点放置（`ResolveCreatedBuildingPlacement`/`ResolveAltarRevive`/`ResolveStoredWorkerExit`/`ResolveHumanConstructionPosition`/`TryResolveSpawnPlacement`/`TryResolveProducedUnitPlacement`）已外迁到 `CProximityPlacementSystem`，`ProducerPlacement` partial 文件删除。
- Presence/PathTex 探测（`HarvestTargetRecordInRing`/`TryProbeNativePresenceCell`/`TryProbeNativePathTexCell`）已外迁到 `CProximityPresenceProbeSystem`，`NativePresenceProbe` partial 文件删除。
- 局部碰撞收集（`RentLocalCollisionList`/`ReturnLocalCollisionList`/`CollectLocalCollision`/`CollectLocalCollisionCells`/`NativePresenceCoversCell`）已外迁到 `CProximityLocalCollisionSystem`，`LocalCollision` partial 文件删除。
- footprint/静态占位查询（`IsStaticFootprintBlocked`/`IsDynamicFootprintBlocked`/`IsStaticAnchorFootprintBlocked`/`FootprintTouchesUnit`/`CreateStaticFootprintProfile`）已外迁到 `CProximityFootprintSystem`，`StaticFootprintProfile` 保留为地图公开数据类型。
- 沿线段/网格遍历查询（`IsBlockedAlong`/`IsDynamicBlockedAlongExact`/`IsStaticBlockedAlong`/`IsNativeStaticRopeBlockedAlong`/`IsNativeRopeBlockedAlong` 及 DDA/边探测辅助）已外迁到 `CProximityTraversalSystem`。
- 动态 Presence 注册/移动更新（`NativePresenceCellBounds`/`AddUnit`/`RemoveUnit`/`OnUnitMoved`/边界重挂/`ContainsUnit`/`RegisteredUnits`）与节点池/Job（`AllocNode`/`UnlinkNode`/`NewJob`/`JobId`/`NodeCount`/`TrackedUnitCount`）已外迁到 `CProximityPresenceRegistrationSystem`；地图仍持有注册字典与节点池字段。
- 环查询/遮挡掩码/占据诊断（`BlockMaskRing`/`ContactRecordInRing`/`PathTexRecordInRing`/`TryDescribeCell`/`DescribeCellBlockers`/`BlockingUnitsInRing`/`IsBlockedForCurrentJob`/`IsBlockedCore`）已外迁到 `CProximityRingQuerySystem`。
- 静态/遮挡/footprint 查询与最近合法点（`IsStaticPathable`/`IsBasePathable`/`TraceCell`/`IsBlocked`/`IsFootprintBlockedInclusive`/`FindNearestLegalPointInclusive`/`TryFindNearestLegalPointInclusive`/`IsFootprintBlocked`）已外迁到 `CProximityQuerySystem`。
- 邻近单位枚举（`EnumerateNearby`/`CollectNearby`）与 waygate 转发（`RefreshWaygateConnector`/`ConnectorIdAt`/`TryGetActiveConnector`）已外迁到 `CProximityQuerySystem`。
- 移动通道/查询掩码/占位谓词（`ChannelOf`/`DefaultPresenceMaskOf`/`DefaultQueryMaskOf`/`QueryMaskOf`/`UnitBlocksPathing`）已外迁到 `CProximityMaskSystem`。
- `PathCursor` 的粗搜索与节流（`RunCoarseSearch`/`RunCoarseSearchBody`/`CoarseThrottleTryStart`/`SearchThrottleTryStart`）已外迁到 `PathCursorCoarseSearchSystem`；细搜索/槽安装/消费（`RunFineSearch`/`RunFineSearchBody`/`AccountFineSearch`/`InstallRequestFineSlots`/`SyncNativeFineCursor`/`ConsumeFine`）已外迁到 `PathCursorFineSearchSystem`。
- 游标分支/阶梯/近重置（`FineBranch`/`StepOnce`/`CoarseBranch`/`FetchCoarse`/`NearReset`/`Ladder`/`Reset`/`RearmLadder`/`StepProbe`）已外迁到 `PathCursorBranchSystem`。
- 请求刷新/连接器落地/统计桶（`NeedsTargetRefresh`/`RequestReSearch`/`ResetForClusterRearm`/`SelectStatBucket`/`RunRequestSearch`/`ResetRequestFrontier`/`ConnectorEnabled`/`TryConnectorLanding`）已外迁到 `PathCursorRequestSystem`。
- `SearchEngine` 的单元格自由判定与叶子门控（`CellFree`/`Leaf420`/`Leaf1118f0`/`Leaf10f2d0`/`Leaf10fac0`/`Leaf520`/`Leaf111bc0`/`Leaf10fd00`/`Leaf1115a0`）已外迁到 `SearchCellGateSystem`；扩展下钻（`ExpandBlock`/`EdgeWalk`/`Corner`）已外迁到 `SearchExpandSystem`；松弛/正交探针/链解绑（`TryEnterRecord`/`Probe0N/E/S/W`/`Probe0Diag`/`UnbindFromChain`）已外迁到 `SearchRelaxSystem`；主循环（`Begin`/`Pump`/`Expand`/`TryEnter`）已外迁到 `SearchMainLoopSystem`。
- `Pyramid` 的层级解析（`ClimbCoarsest`/`ResolveCell`/`ResolveNativeTier`）已外迁到 `PyramidTierSystem`，金字塔数据仍留在 `Pyramid`。
- `CLrPathingSys.FindPath` 主搜索已外迁到 `CLrPathingSysSearchSystem`，搜索节点表/开放堆/结果缓冲仍由 `CLrPathingSys` 持有。
- `CLrPathingAcc` 的搜索入口（`FindPath`/`FindMovementPath`/`CanReach`）已外迁到 `CLrPathingAccEntrySystem`，细搜节点/金字塔/开放堆仍由 `CLrPathingAcc` 持有。
- `CLrPathingSys` 的节点扩展/松弛（`Expand8`/`IsNeighborPathable`/`Relax`）已外迁到 `CLrPathingSysNodeSystem`，节点表/开放堆仍由 `CLrPathingSys` 持有；节点分配/路径重建（`GetOrCreateNode`/`Reconstruct`/`PrepareResultBuffer`/`PushOpen`）也在 `CLrPathingSysNodeSystem`。
- `Pyramid` 的烘焙/基础探针（`ProbeBlocked`/`ProbeBasePassable`/`BakeL0`/`BakeAggregate`）已外迁到 `PyramidBakeSystem`。
- `CLrPathingAcc.MeasureWidgetDistance` 已外迁到 `CLrPathingAccEntrySystem`（该类不在 `OOP备份` 清单内，代码行数下降不计入快照）。
- `World` 的主工人列表与外部单位状态应用（`PrimaryWorkersOf`/`TrackPrimaryWorkerSpawn`/`ApplyExternalUnitStates`）已外迁到 `WorldUnitStateSystem`。
- `RuntimeDispelMagicAbility` 的刷新/自动施放/目标判定（`RefreshDispelData`/`WorthDispelling`/`TryAcquireComputerPoint`/`TryAcquireAutoCastTarget`）已外迁到 `DispelMagicAbilitySystem`；`RuntimeControlMagicAbility` 的刷新/代价/目标判定（`RefreshControlMagicData`/`DynamicCost`/`IsLegalTarget`/`ChargeControlMagicCost`）已外迁到 `ControlMagicAbilitySystem`。
- `RuntimeSpellStealAbility` 的刷新/可偷 Buff 选择/自动施放/受体查找已外迁到 `SpellStealAbilitySystem`。
- `_finishAfterCommit` 是单条执行适配器的结束标志，不迁入单位组件：同一单位可并存多条执行（移动/施法接近），共用会误停其它路线。
- 剩余：路径算法本体（`MovementExecution`、`CProximityMap`）按系统拆分，订单族虚方法收进 `*System`。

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
| `Ability` 的 `_rawcode`/`_levelFallback` 等 | 能力挂到 `AbilityAspect` 之前必须可读的身份/等级回退值 | 能力装配边界 |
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
2. **`CCD001` 是类型级环检测**（`Packages/Analyzer/ClassCircularDependencyAnalyzer.cs`）：A 类型调 B、B 又调 A 就报错。普通类可以把行为整体搬进系统，前提是类不再调用系统；Godot 节点类（`War3GameScene` 的 36 个 partial、`*Frame`、`GameHudScreen`）不能这么做，只做“状态进组件”，行为留在节点。
3. **实体池复用要清字段**：可回收的 Storage 实现 `IDestroy` + `Destroy` 系统逐字段清空。
4. **`ReferenceEquals` 不可用于 struct**：身份比较一律用 Id。
5. **不并发跑冒烟**：同一时间只跑一个 BootyBay；结束前不要 `pkill -f "smoke --run-seconds"`。
6. **P5 只按方案 A 推进**：行为留在 Godot 节点，可变态搬进 `Scene` 组件；把节点变成纯转发属于重写视图层，需单独立项。

## 9. 工作交接

### 9.1 当前状态

- `Launcher` HEAD `a2138457`、根仓库 `ac1eac8`，工作区干净。
- `dotnet build Launcher.csproj` 0 Error；BootyBay 冒烟通过（英雄到 2 级、`[SMOKE] 冒烟结束`、0 exception）。
- `OOP备份` 快照 **352 文件 / 36,523 行**（只收普通 class；enum/static class/struct/Entity 不进快照）。
- `Ability.cs` 虚成员 **0**，`Buff.cs` 虚成员 **0**，`Src/Orders` 虚成员 **0**；剩余虚成员只在视图层与 `NativeMirror`（保留项）。

### 9.2 剩余三块工作

| 块 | 现状 | 下一步 |
| --- | --- | --- |
| `MovementExecution` struct 化 | 前置已完成，运行期仍失败（见 9.3） | 先按 9.4 定位最后一个丢写点 |
| 视图层 54 文件 / 13,287 行 | 仅部分状态组件化 | 按 §8.6 方案 A 逐场景推进 |
| `War3ObjectData` 族 | `War3ObjectData.cs` 139 行 + `War3ObjectDataSystem.cs` 804 行，行为已外迁 | 数据容器化，最后做 |

### 9.3 `MovementExecution` struct 化：本轮实测结论

已完成并提交的两项前置（**保留**，不要回滚）：

1. 全仓不再有 detached 构造：`RootOrder._approach`、`CastOrder._approach` 改为拿到 Owner 后 `MovementExecution.Create(unit.World, …)`（`b08f944b`）。
2. `MovementExecutionDetachedState` 由 struct 改为 `[EnableClass]` 引用类型（`a2138457`），struct 副本可共享同一份 detached 状态。

本轮尝试把 `MovementExecution` 改成 `readonly struct`（未提交，已回滚）：

- 68 处空语义已按编译错误逐文件改完，**构建 0 Error**；
- 真正的隐藏 bug 已定位并修掉：`Attach(MovementExecution, World)` 原为按值传参，`self.Storage = storage` 写进副本 → 改 `Attach(ref MovementExecution, World)`，`Create` 传 `ref`，并删掉 `OnStart` 里的重复 `Attach`；
- 仍然运行期失败：农民站着不动、不采集（金 35 不涨）、`走向树` 反复打印同一距离（813/875/938/384）、英雄不练级；**0 exception**；
- 探针证据（`MovementExecutionSystem.Execute` 内，`hpea` 每 100 tick）：

```
[EXECDBG] valid=True pos=(-8081,2106) target=(-8048,2320) state=Stepping has=True susp=False
[EXECDBG] valid=True pos=(-8184,2179) target=(-8048,2320) state=Stepping has=True susp=False
```

`valid=True` 说明执行体已挂 Storage，`state=Stepping + has=True` 说明游标在推进，但单位坐标不变 —— 结论：**仍有某处状态写进了副本**，且不在 `Attach`。

已排除：`_activeOrders` 字典无 `dict[key].Field = …` 形式写入（唯一写入是整体赋值）；`_cursor`/`_target`/`_isActive` 等 37 个转发属性都读写 Storage，不是直接字段；`ExecuteCore` 的早退分支（`_finishAfterCommit`/`_behaviorSuspended`）也未命中。

剩余嫌疑（按可能性）：

1. `MovementExecutionSystem.Execute/OnEnd/Detach/Release` 等入口仍是按值参数，内部若写 `Storage`/`_detached` 会丢；
2. `CPrCluster` 把 `MovementExecution` 存进 `Dictionary<UnitLegacy, MovementExecution>` 后，取出的副本被当作“同一个执行体”继续调用，写 Storage 虽共享，但读回的状态可能来自不同副本（需确认是否有“先读出、再整体写回”的用法）；
3. 速度提交链（`InstalledMovementVelocity` / `NativeMemberVelocityCommit`）是否依赖 `MovementExecution` 的引用身份（`ReferenceEquals` 已禁止用于 struct）。

### 9.3.1 寻路/移动修复（已提交 a80c0fb8）

- **客户端选中回执延迟**：`SelectPresented`/`SelectPresentedRect`/`SelectPresentedSingle`/`SelectPresentedFromGroup` 改为乐观写 `SelectedIds`。此前选中后立刻右键时 `UI.Selected` 仍为空，指令被 `ExecuteOrderAt` 丢弃，表现为“第一条命令无效、下一条才生效”。
- **solo 结算桶不入链**：`CPrClusterCoreSystem` 单桶快路径里 `findable` 只看宿主节点 `Prev/Next`，而普通点移动的 solo 宿主往往不在节点链上，导致临时结算桶从不进 `PerRequestOrder`、`PlanMemberVelocity` 永不执行，速度不安装、单位不动且订单一直挂着。
- 实测：同帧选中+点地面后 `selAfter=1`、`[PLANDBG] speed=5.9375 worldSpeed=190`，单位坐标开始变化；A/B/全选/C 四条命令的选中数为 1/1/5/1（此前为 0/1/1/5）；到达的单位 `cur=-`（恢复空闲）。
- 冒烟：`[SMOKE] 英雄到2级` → `[SMOKE] 冒烟结束`，0 exception / 0 `[ERROR]`。

**残留（下次继续）**：部分单位长距离移动极慢。本轮探针结论：

- `[PC]`/`[STEP]` 逐 tick 追踪显示命令刚落地的前 10 多 tick 是正常的（190 速度、每 tick 前进约 5.5 单位、`settle=Moved`），所以提交频率不是主因。
- 变慢发生在单位被后续命令重新定向之后：`res=Moved` 但 `vel=(0,0)`，同时 `[ZERODBG] prevSpeed=0.000 heading=3.760 desired=5.825 turnCap=0.600 cmd=5.94 cap=5.9375`、`[FACEDBG] before=3.160 set=3.160`（朝向写入与读回一致，但朝向角与路径方向差约 2 rad 后不再变化）。
- 由此排除“桶漏提交/去重”，指向 `NativeMemberTurnGate` + 朝向写入链：要么 `desired` 与实际航向的坐标系不一致（朝向 3.16 vs 航点方向约 -0.46），要么 `speed` 被 `cap` 归零（`speedCap`/`Owner.Stats.MoveSpeed` 在某次重定向后为 0）。

下次直接在这两处加一次性日志：`PlanNativeMemberVelocity` 打印 `maxSpeed / Owner.Stats.MoveSpeed / speedCap / desired / heading`，以及 `NativeMemberWaypointDelta.FromWorldPoints` 的入参与输出，确认是坐标系还是限速。
进一步（本轮新增证据，已排除提交/朝向/限速）：

- `[CORE]`（世界 tick 口径）显示卡住时仍走 `branch=evaluate`、`cursor=True`、`st=Stepping`，说明执行与游标都活着；
- `[BEL2]`/`[EVT2]` 显示 tick ≤240 时单位在请求链里（`inFrame=True`、`belongs=True`），**tick 240 之后 EVT2 完全消失**，即该单位从 solo 请求宿主的 `Members` 里消失，而订单仍 `cur=COrderTarget`、mover `active=True`；
- 由此锁定：不是速度规划或提交频率，而是 **solo 请求宿主在运行中被摘链/清成员**（`CPrClusterTickSystem` 每 tick 的 `PruneEndedSoloOrders` 或 `UnregisterSoloOrder` 路径），之后没有任何代码为仍在执行的 mover 重新注册宿主。

下一步（直接可做）：在 `CPrClusterOrderSystem.UnregisterSoloOrder`、`CPrClusterGroupingSystem.PruneEndedSoloOrders`、`MovementExecutionSystem.OnEnd` 三处对 hpea 打一次性日志（谁、什么条件触发、`order.IsActive`、`Members.Count`），定位摘链源；修法是“订单仍活跃时不得销毁宿主”，或在检测到活跃 mover 无宿主时补注册。
补充排查（同一会话后续实测，全部已回滚，仓库保持 `a80c0fb8`）：

- `[STEPGATE]`（世界 tick 口径）：卡住时单位 `alive=True paused=False stunned=False sleeping=False phased=False transport=False orders=True cur=COrderTarget`，排除状态门禁；
- `[EMOVE]`：`ExecuteMove` 每 tick 都被调用，`same=True moveNull=False`，说明能力层仍在派发；
- `[EXEC]`：`MovementExecutionSystem.Execute` 每 tick 进入，但 `nativeEvents=True stepping=True inEvent=False`，此前直接 `return self`（单位不在 movement event 的成员集合里）；
- 把该分支改成“直接执行 `ExecuteCore`”以及“用 `BeginMovementEvent`/`CommitAfterNativeRequestPump` 包一层再执行”两种尝试，距离依旧冻结（`61:d=460 62:d=155` 不变），说明**不是单纯的 pump 缺失**；
- 早前 `[REG]` 里的 `host=False hosts=0` 只统计 solo 宿主（`_independentHostOrder`），而四步复现的单位是组订单（`[START] group=True moveReq=1`），所以该指标不能用来说明“丢宿主”。

结论：卡死单位处在“组订单 + 已进事件判定为 false”的组合里，真正原因在组请求宿主（`GroupRequestHosts[(group, moveReqId)]`）的成员集合或路径工作配额（`War3PathingWork.TryAcquire` 失败）上。

下一步（精确入口）：

1. 在 `CPrClusterCoreSystem.SnapshotRequestChainCore` 打印组宿主的 `(group, moveReqId)`、`grouped.Members.Count`、命中成员数，确认卡住单位是否已从 `grouped.Members` 掉出；
2. 给 `War3PathingWork.TryAcquire/TryComplete` 加计数（成功/失败/当前占用），确认是否存在配额泄漏导致后续 `TryBuildInitialPath`/`AcquireInitialCursor` 永远拿不到搜索名额；
3. 按上一步结论修：成员掉出则保证组成员在订单活跃期间不被移出；配额泄漏则在所有取消/结束路径补 `Release`。

### 9.4 重新尝试 struct 化的推荐步骤

1. 先只切“执行体内核”：保留 `MovementExecution` 为 class，但把所有 `MovementExecutionSystem` 入口改成 `ref MovementExecution`（`Execute/OnStart/OnEnd/Detach/Release/ResetState`），跑一次冒烟——这一步不改变语义，只是把“按值传参”的隐患显式化；
2. 在上一步基础上再改 struct，并把 `_detached` 从“懒建属性”改成“default 即空、全部访问走 `IsValid` 短路”，减少隐式懒建；
3. 加计数探针：在 `CPrCluster.InstalledMovementVelocity` 与速度提交处统计“每 tick 是否产生提交”，区分“未提交”与“提交后被覆盖”；
4. 每完成一个子系统（Orders → JassEconomy → Pathing/Group）跑一次 BootyBay，重点看金/木增长、农民数量、英雄升级三条线；
5. 若第 3 步仍无法定位，停止 struct 化，转视图层（13,287 行，收益更大）。

### 9.5 常用命令

```bash
# 构建
cd /Volumes/Data/Work/WorldEditor/Launcher && TMPDIR=/tmp dotnet build Launcher.csproj --no-incremental -v q

# 冒烟（同一时间只跑一个）
pkill -f "Godot.*BootyBay"
/Applications/Godot_mono.app/Contents/MacOS/Godot --path . -- \
  --play '(2)BootyBay.gmap' --race 1 --players 1 --time 2 --smoke --run-seconds 600 > /tmp/smoke.log 2>&1
grep -c "冒烟结束" /tmp/smoke.log; grep -ciE "exception|unhandled|\[ERROR\]" /tmp/smoke.log

# 快照同步（先拷改动文件再统计）
cd /Volumes/Data/Work/WorldEditor
for f in $(cd OOP备份 && find . -name '*.cs'); do cp "Launcher/${f#./}" "OOP备份/${f#./}"; done
python3 - <<'PY'
import os
b='OOP备份'; files=[]
for r,d,fs in os.walk(b):
    for f in fs:
        if f.endswith('.cs'):
            p=os.path.join(r,f); files.append(len(open(p,encoding='utf-8-sig',errors='ignore').read().splitlines()))
print(len(files), sum(files))
PY
```

### 9.6 已知坑

- **冒烟抖动**：约 1/4 概率 600s 超时（英雄绕路、队伍不集结、`野怪死亡=0`）。判定标准是 `冒烟结束` + `0 exception`；超时先重跑一次再下结论。
- **BOM**：项目文件多为 utf-8-sig；用 Python 批量改写会统一加 BOM，提交前对比 `git show HEAD:<file>` 首字节，把原本无 BOM 的文件还原。
- **静态类不进快照**：新增 `static class`（分派表/系统类）不复制进 `OOP备份`；快照只收普通 class。
- **`[EnableClass]`**：Model/ModelView 程序集禁止声明非 Object 普通类，新增普通类必须加该特性。
- **`ReferenceEquals` 不能用于 struct**：身份一律用 `Storage == other.Storage` 或 Id。
- **分派表生成**：`AbilityNameTable`/`AbilityTargetModeTable` 是由源码批量生成的 `Type → 值` 表，新增/删除覆写时要用同样的提取脚本重生成，不要手改单条。

### 9.3.2 寻路卡死：链头 `Next` 失效（本轮实测）

已提交状态 `a80c0fb8`（选中回执 + solo 结算桶入链），四步复现仍卡死，本轮用世界 tick 口径探针得到：

- `[GRP]`：卡死时 `grp=True members=5 inGroup=True moveReq=1 granted=0 refused=0 reason=granted` —— 组存储与成员都在、无路径配额拒绝，排除“组掉成员/配额泄漏”；
- `[MEMBER]`（tick 240）：61/62 `moveReq=1` 确实在被遍历的组成员里；
- `[CHAINALL]`：tick 240 之后完全不再打印 —— 链上已没有任何 hpea 成员；
- `[LINK]`：tick 270 起 `nextNull=True groupHosts=1` —— 头节点 `Next` 为空，而组宿主仍登记在 `GroupRequestHosts`（没有走 `UnregisterOrder`）；
- `[LINKIN]`：组宿主只在 tick 124 链接过一次，且日志 `head=(head == default) == True`（传入 head 疑似空簇句柄）；`[UNLINK]` 只有 solo 宿主被摘链，组宿主从未显式 Unlink。

结论：卡死是**请求链头指针失效**——组宿主挂在（或落到）一个非世界批次的空链上，头 `Next` 变 null 后所有组员不再被 pump（`inEvent=False`），订单一直挂着。

下一步：

1. 打印 `CPrCluster.Next/Prev` 与 `head` 的 `Storage.Entity.Id`，确认 tick 124 的 `LinkInto` 目标是否世界批次 storage；
2. 检查 `RegisterGroupedOrder` 的 `self` 是否在此时变成默认句柄（`War3PathingState.MovementBatch` 被重建）；
3. 修复：批次 storage 重建时迁移已登记宿主；或在快照前按 storage 身份重挂（盲目 `LinkInto` 的自愈在上一轮把模拟卡停，必须校验身份）。

### 9.3.3 寻路修复落地（`313704ce`）

- `CGroup.Issue`：普通 `OrderKind.Move` 不再挂共享 `MovementGroup`，改为逐单位执行（共享组链在成员被单令重定向后不再推进，是“走一半停住 + 订单不结束”的根源）。
- `CAbilityMove/System.ExecuteMove`：记录最后进展位置；目标 128 内停滞 >60 tick、或任意位置停滞 >240 tick 时结束订单，单位回到空闲。
- 四步复现（选中 A/B/全选/C 逐条点地面）：
  - 修复前：`61:d=460 62:d=155 64:d=142` 冻结、`cur=COrderTarget` 常驻；
  - 修复后：`61:d=68 62:d=90 63:d=39 64:d=44 65:d=62`，五单位全部 `cur=-`（空闲），`[MOVESETTLE]` 3 次收尾日志。
- BootyBay 冒烟：`[SMOKE] 英雄到2级` → `[SMOKE] 冒烟结束`，0 exception / 0 `[ERROR]`。
- 残留：多单位点同一点时会互相挤占，最终停在 39–90 距离（约 1.2–2.8 格），属正常拥挤；如需更贴合原点，可再加“目标点周围挤占时微调站位”。

### 9.3.4 农民进矿播放死亡动画（`9ab8b800`）

- 现象：派遣农民采矿，到达金矿后先播 Death，再播“背金包行走”。
- 原因：`War3ServerSimStateSystem.VisibleToViewPlayer` 对 `Hidden` 单位一律返回 false（不下发状态）；客户端把“单位从快照消失”当成阵亡 → 播 Death；出矿重新下发 → 复活并播搬运行走。
- 修复：己方单位 `Hidden` 时仍下发状态，客户端按 `vitals.Hidden` 隐藏模型（`Environment.cs` 已有该分支）。
- 实测：采矿循环 `hidden=True/False` 正常切换、金币 500→6000、`[DEATHANIM]` 计数 0；冒烟通过。

### 9.3.5 长距离移动越过目标持续滑行（`7bd2fa74`）

- 复现：A 右键远处（1100），随后 B 右键近处（300）；B 先到，A 穿过目标点后不停止，沿直线继续滑行且无视地形。
- 探针：A 的订单从未 `OnEnd`（游标 `st=Stepping`、`hasPath=True`、`target` 与 `cmdPt` 不一致），单位每 tick 以固定速度直行越过目标。
- 修复：`CAbilityMoveSystem.ExecuteMove` 增加按距离的到达与越过判定：距目标 ≤40 直接结束订单；记录最小距离，接近目标（≤160）后距离反弹 >40 判定越过并结束订单。
- 实测：A 停在 dA≈133（客户端坐标）后保持不变，不再滑行；冒烟通过，`[MOVEOVERSHOOT]` 在冒烟中 0 次。
