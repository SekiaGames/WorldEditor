# War3Sim 的 OOP 残余登记

本文件登记 `Launcher/Packages/Model/Server/War3Sim` 里不符合 ET/ECS 精神的写法，并给出按 ET Book 的改造方式与优先级。对应的权威范式见 `test/ET/Book/`：

- `4.1组件式设计.md`：组件模式解决“数据结构耦合、难以热插拔、方法与数据耦合”；一切 Entity/Component，逻辑放 System。
- `3.4事件机制EventSystem.md`：数据驱动逻辑，改动只发事件，其他模块订阅，不互相直接调用。
- `3.3Everything is Entity.md`：Entity 只持有数据字段，行为由系统按类型分发。
- `5.6数值组件设计.md`：数值用组件拆开（属性/修正/最终值），不堆在单位类里。

## 统计总览（2026-12-08）

| 项目 | 数量 |
| --- | --- |
| `War3Sim` C# 文件 / 行数 | 748 / 93,924 |
| `interface I*`（Src、GameCore） | 46（其中单一实现 24 个） |
| `[StaticField]` 静态委托字段（Action/Func 声明） | 118（总出现约 555 处） |
| `[EnableClass]`（Model 层非实体类逃生口） | 1000 处 / 621 文件 |
| `:: Ability` 的技能执行子类 | 255 |
| `: COrder` 的订单执行子类 | 16 |
| `virtual`/`override` 出现次数 | 3,115 |
| `ModifyIncomingDamage` 重写 | 1（仅 `CAbilitySleepAlways`，依赖类内 `Wake(bool,bool)`） |
| `abstract class` | 11 |
| `UnitLegacy*.cs` 分部文件 | 16 |

## A. 接口（polymorphism 缝合）— 46 个

Book 4.1：接口同样把类“粘”上能力，无法运行时增删；ET 用“挂组件/有某组件”表达能力，而不是“实现了某接口”。

| 接口 | 引用 | 实现类 | 位置 |
| --- | --- | --- | --- |
> “实现类”为 `—` 表示该接口只作为原生镜像/端口使用，未在普通类声明中列出。

| `IAbilityTargetPoint` | 1 | — | `Src/Core/Pathing/NativeMirror/Abilities/CAbility.cs` |
| `IAttackPreDamageEffect` | 2 | — | `Src/Core/AttackLaunchContext.cs` |
| `IAbilityTargetPointWriter` | 2 | — | `Src/Core/Pathing/NativeMirror/Abilities/CAbility.cs` |
| `IAbilityCargoSlots` | 2 | — | `Src/Core/Pathing/NativeMirror/Abilities/CAbility.cs` |
| `IAbilityAcarCapacity` | 2 | — | `Src/Core/Pathing/NativeMirror/Sim/CantPathCargoCapacity.cs` |
| `IAbilityCargoCostOverride` | 2 | — | `Src/Core/Pathing/NativeMirror/Sim/CantPathCargoCapacity.cs` |
| `IProjectedUnitRef` | 3 | — | `Src/Core/Pathing/NativeMirror/Cluster/ClusterBuilder.cs` |
| `ICargoCostOverride` | 3 | — | `Src/Units/CargoTransport.cs` |
| `IPathRouteOwner` | 5 | — | `Src/Core/Pathing/NativeMirror/Cluster/ClusterBuilder.cs` |
| `IRallyPointWidget` | 5 | — | `Src/Abilities/CRallyPoint.cs` |
| `IAttackDamageStatModifier` | 7 | — | `Src/Abilities/IAttackDamageStatModifier.cs` |
| `IFormationTransferUnit` | 10 | — | `Src/Core/Pathing/NativeMirror/Cluster/ClusterBuilder.cs` |
| `IUnitFlagSink` | 10 | — | `Src/Core/Pathing/NativeMirror/Cluster/ClusterBuilder.cs` |
| `IWar3ArchiveSource` | 13 | — | `Src/Resources/War3ArchiveSourceRegistry.cs` |
| `IUnitRef` | 16 | — | `Src/Core/Pathing/NativeMirror/Cluster/ClusterTypes.cs` |
| `ICellRecordSource` | 3 | PyramidCellRecordSource | `Src/Core/Pathing/NativeMirror/Execution/FootprintProbe.cs` |
| `ICargoDeathEffect` | 3 | RuntimeCargoHoldDeathAbility | `Src/Units/CargoTransport.cs` |
| `IMovementReusable` | 4 | MovementExecution | `Src/Core/Pathing/IMovementReusable.cs` |
| `IRelationSignalSink` | 4 | PrRelation | `Src/Core/Pathing/NativeMirror/Execution/IpseTypes.cs` |
| `IActiveMoverQuery` | 5 | CAbilityMove | `Src/Abilities/IActiveMoverQuery.cs` |
| `IMovementOwnerSource` | 5 | CAbilityAttack | `Src/Skills/IMovementOwnerSource.cs` |
| `IPredictionQuery` | 6 | CPrCluster | `Src/Core/Pathing/Map/IPredictionQuery.cs` |
| `IAttackResettable` | 6 | CAbilityAttack | `Src/Abilities/IAttackResettable.cs` |
| `ICastOrderContinuation` | 6 | RuntimeCoupleAbility | `Src/Abilities/ICastOrderContinuation.cs` |
| `IPointRequestHost` | 6 | CAbilityMove | `Src/Orders/IPointRequestHost.cs` |
| `IRearmableCursor` | 8 | CLrPath | `Src/Core/Pathing/Move/IRearmableCursor.cs` |
| `IWarpDimensionSource` | 8 | CAbilityWarp | `Src/Skills/IWarpDimensionSource.cs` |
| `IWorldClock` | 9 | WorldClock | `Src/Core/Pathing/Move/CPoPos.cs` |
| `IMovementVelocitySource` | 9 | CPrCluster | `Src/Core/Pathing/Group/IMovementVelocitySource.cs` |
| `ITargetOrderOwner` | 9 | CAbilityAttack | `Src/Abilities/TargetRequests.cs` |
| `IManaFlareSource` | 10 | RuntimeManaFlareAbility | `Src/Skills/IManaFlareSource.cs` |
| `IAbilityInfo` | 10 | Ability | `Src/Skills/IAbilityInfo.cs` |
| `IAutoCastAbility` | 11 | Ability | `Src/Skills/IAutoCastUnit.cs` |
| `ITargetOrderHost` | 12 | CAbilityAttack | `Src/Abilities/ITargetOrderHost.cs` |
| `ISpellTargetSubject` | 12 | Ability | `Src/Skills/ISpellTargetSubject.cs` |
| `IPathingClusterHost` | 17 | CPrCluster | `Src/Core/Pathing/IPathingClusterHost.cs` |
| `IAutoCastUnit` | 20 | UnitLegacy | `Src/Skills/IAutoCastUnit.cs` |
| `IAttackExecutionHost` | 25 | CAbilityAttack | `Src/Abilities/CAbilityAttack.TargetOrder.cs` |
| `IUnitSpacing` | 25 | UnitLegacy | `Src/Skills/IUnitSpacing.cs` |
| `IPathingWorkOwner` | 4 | MovementExecution、Reservation | `Src/Core/Pathing/Contact/PathingWorkScheduler.cs` |
| `ITagged` | 4 | CAbilityAttack、CAbilitySleepAlways | `Src/Core/Pathing/NativeMirror/Abilities/AbilityLookup.cs` |
| `IPathingSeatHolder` | 7 | CLrPath、MovementExecution | `Src/Core/Pathing/Contact/PathingWorkScheduler.cs` |
| `IAttackImpactPayload` | 51 | ArrowPayload、Payload、Shot | `Src/Core/AttackLaunchContext.cs` |
| `ICastOrderTiming` | 20 | DarkConversion、RuntimeEatTreeAbility、RuntimeGrabTreeAbility、RuntimeIncinerateAbility、RuntimePoisonArrowsAbility | `Src/Abilities/ICastOrderTiming.cs` |
| `IAbilityOrderBehavior` | 19 | RuntimeBattleStationsAbility、RuntimeBlackArrowAbility、RuntimeCallToArmsAbility、RuntimeCargoDropAbility、RuntimeCargoHoldAbility、RuntimeCargoLoadAbility、RuntimeColdArrowsAbility、RuntimeFlamingArrowsAbility、RuntimeHideAbility、RuntimeMilitiaAbility、RuntimeOrbOfAnnihilationAbility、RuntimeRootAbility、RuntimeShadowMeldAbility、RuntimeStandDownAbility | `Src/Abilities/IAbilityOrderBehavior.cs` |
| `IAttackLaunchModifier` | 26 | CriticalStrike、RuntimeBashAbility、RuntimeBlackArrowAbility、RuntimeBurningOilAbility、RuntimeColdArrowsAbility、RuntimeDrunkenBrawlerAbility、RuntimeFeedbackAbility、RuntimeFlamingArrowsAbility、RuntimeFreezingBreathAbility、RuntimeFrostAttackAbility、RuntimeIncinerateAbility、RuntimeItemOrbAbility、RuntimeLiquidFireAbility、RuntimeOrbOfAnnihilationAbility、RuntimePlagueTossAbility、RuntimePoisonArrowsAbility、RuntimePoisonAttackAbility、RuntimeRoarBuff、RuntimeVenomSpearAbility | `Src/Core/AttackLaunchContext.cs` |

改造方式：

- 单一实现且只在本模块内使用 → 直接调用具体类（已按此清理 11 个：`IAbilityReset`、`IAuraSource`、`IQueuePreparable`、`ISleepRestart`、`ITargetableUnit`、`ISpellBlockCandidate`、`IAbilityMembershipSink`、`IRallyApplier`、`INearbyRequestHost`、`ISoloOrderRegistry`）。
- 需要“能力开关”的接口（`IAutoCastUnit`、`IMovementReusable`、`IUnitSpacing`）→ 改成组件：`UnitAbility` 上有对应数据即视为具备该能力，系统按组件分发。
- 纯查询接口（`IPredictionQuery`、`IActiveMoverQuery`、`IRearmableCursor`）→ 改成静态查询系统（`War3EcsQueries` 形式），直接读实体/组件。
- 端口接口（`IResourceSink`、`IProductionOutcome`、`IGameDataSource` 等 Hotfix 边界）→ 保留，它们是 ET 推荐的分层端口；不属于 OOP 残余。

## B. 静态委托钩子（Action/Func 字段）— 122 个

Book 3.4：跨模块通知应走 `EventSystem.Publish` + `AEvent`；Book 4.1 明确禁止“方法与数据耦合”，静态委托钩子本质是把调用方和目标方写死在字段里，且无法区分订阅者，比接口更难追踪。

| 钩子字段 | 引用 | 声明位置 |
| --- | --- | --- |
| `AreEnemiesHook` | 2 | `Src/Units/UnitLegacy.cs` |
| `AttachHook` | 2 | `Src/Units/UnitLegacy.TypeChange.cs` |
| `ClearRetaliationAlarmHook` | 2 | `Src/Abilities/CAbilityAttack.TargetOrder.cs` |
| `CombatContactHook` | 2 | `Src/Units/UnitLegacy.cs` |
| `DetachHook` | 2 | `Src/Units/UnitLegacy.TypeChange.cs` |
| `DispatchEndHook` | 2 | `Src/Components/OrderQueue.CombatAbilities.cs` |
| `FollowCheckHook` | 2 | `Src/Abilities/CAbilityMove.Target.cs` |
| `GuardReturnDeliveredHook` | 2 | `Src/Abilities/CAbilityAttack.TargetOrder.cs` |
| `HarvestAnimationTagQuery` | 2 | `Src/Units/War3UnitBridge.cs` |
| `Hook` | 2 | `Src/Core/Pathing/MoverQueries.cs` |
| `InventoryCooldownQuery` | 2 | `Src/Units/War3UnitBridge.cs` |
| `InventoryQuery` | 2 | `Src/Units/War3UnitBridge.cs` |
| `IsActivelyPathingHook` | 2 | `Src/Core/Pathing/Contact/CMoveReq.cs` |
| `MoverHook` | 2 | `Src/Core/Pathing/Contact/CMoveReq.cs` |
| `NativeRequestTerminalEligibleHook` | 2 | `Src/Core/Pathing/Move/MovementExecution.cs` |
| `OwnsGuardReturnHook` | 2 | `Src/Abilities/CAbilityAttack.TargetOrder.cs` |
| `RecordOrderKind` | 2 | `Src/Units/War3UnitBridge.cs` |
| `RemainingCoarsePathHook` | 2 | `Src/Core/Pathing/Move/MovementExecution.cs` |
| `RemainingFinePathHook` | 2 | `Src/Core/Pathing/Move/MovementExecution.cs` |
| `RescueMembershipHook` | 2 | `Src/Core/World.cs` |
| `ResetHook` | 2 | `Src/Abilities/CAbilityAttack.TargetOrder.cs` |
| `UnitBuildTimeQuery` | 2 | `Src/Units/War3UnitBridge.cs` |
| `UpdateTargetHook` | 2 | `Src/Core/Pathing/Move/MovementExecution.cs` |
| `AbilitySnapshotHook` | 3 | `Src/Abilities/Ability.cs` |
| `ActivateHook` | 3 | `Src/Core/Pathing/Move/MovementExecution.cs` |
| `AddKillExperienceHook` | 3 | `Src/Skills/Hero.cs` |
| `AiPollHook` | 3 | `Src/Units/UnitLegacy.Combat.cs` |
| `ApplyAttributeBonusHook` | 3 | `Src/Skills/Hero.cs` |
| `AttackCreator` | 3 | `Src/Units/UnitLegacy.cs` |
| `AutoCastAdvanceWithAbilitiesHook` | 3 | `Src/Units/UnitLegacy.cs` |
| `BeginExecutionHook` | 3 | `Src/Abilities/CAbilityAttack.TargetOrder.cs` |
| `BeginFollowHook` | 3 | `Src/Orders/COrder.Execution.cs` |
| `BeginHoldHook` | 3 | `Src/Orders/COrder.Execution.cs` |
| `BeginInitialPatrolHook` | 3 | `Src/Orders/COrder.Execution.cs` |
| `BeginMoveHook` | 3 | `Src/Orders/COrder.Execution.cs` |
| `BeginPatrolHook` | 3 | `Src/Orders/COrder.Execution.cs` |
| `BeginPointAttackHook` | 3 | `Src/Orders/COrder.Execution.cs` |
| `CallForHelpHook` | 3 | `Src/Components/Health.cs` |
| `CanMoveHook` | 3 | `Src/Units/UnitLegacy.RuntimeFields.cs` |
| `CanUseWeaponQuery` | 3 | `Src/Abilities/CAbilityAttack.cs` |
| `CancelPendingWorkHook` | 3 | `Src/Core/Pathing/Move/MovementExecution.cs` |
| `CastPreparationHook` | 3 | `Src/Abilities/Ability.cs` |
| `CreateMissileProjectileHook` | 3 | `Src/Abilities/CAbilityAttack.cs` |
| `CreateProjectileHook` | 3 | `Src/Abilities/CAbilityAttack.cs` |
| `DescribeOwnerHook` | 3 | `Src/Core/Pathing/Move/MovementExecution.cs` |
| `DistanceQuery` | 3 | `Src/Abilities/CAbilityAttack.cs` |
| `EndAttackAnimationHook` | 3 | `Src/Abilities/CAbilityAttack.cs` |
| `EndExecutionHook` | 3 | `Src/Abilities/CAbilityAttack.TargetOrder.cs` |
| `EndFollowHook` | 3 | `Src/Orders/COrder.Execution.cs` |
| `EndPointAttackHook` | 3 | `Src/Orders/COrder.Execution.cs` |
| `ExecuteTargetHook` | 3 | `Src/Abilities/CAbilityAttack.TargetOrder.cs` |
| `ExecutionFactory` | 3 | `Src/Abilities/CAbilityAttack.TargetOrder.cs` |
| `FollowAbilityHook` | 3 | `Src/Orders/COrder.Execution.cs` |
| `GroupMemberTargetQuery` | 3 | `Src/Core/Pathing/Move/MovementExecution.cs` |
| `GroupSharedDebugQuery` | 3 | `Src/Core/Pathing/Move/MovementExecution.cs` |
| `GroupSharedIdentityQuery` | 3 | `Src/Core/Pathing/Move/MovementExecution.cs` |
| `HoldRageLockHook` | 3 | `GameCore/L3_Simulation/Simulation/Configuration/RuntimeChemicalRageAbility.cs` |
| `IsMovingWithHook` | 3 | `Src/Abilities/CAbilityMove.PointAttack.cs` |
| `MilitiaIssueHook` | 3 | `GameCore/L3_Simulation/Simulation/Configuration/RuntimeMilitiaAbility.cs` |
| `NeutralMineCreateHook` | 3 | `GameCore/L3_Simulation/Simulation/Configuration/RuntimeGoldMineOverlayRestoration.cs` |
| `OrdinaryDamageTextHook` | 3 | `Src/Components/Health.DamageResolution.cs` |
| `PendingOrderIssuer` | 3 | `Src/Units/War3UnitBridge.cs` |
| `PollAcquisitionHook` | 3 | `Src/Abilities/CAbilityAttack.TargetOrder.cs` |
| `RecoverPathQuery` | 3 | `Src/Abilities/CAbilityAttack.cs` |
| `RegisterGroupedOrderHook` | 3 | `Src/Core/Pathing/Group/MovementGroup.cs` |
| `ReleaseRageLockHook` | 3 | `GameCore/L3_Simulation/Simulation/Configuration/RuntimeChemicalRageAbility.cs` |
| `ReplaceFormHook` | 3 | `GameCore/L3_Simulation/Simulation/Configuration/RuntimeAlternateFormAbility.cs` |
| `RestartAcquisitionHook` | 3 | `Src/Abilities/CAbilityAttack.TargetOrder.cs` |
| `RetargetFromDamageHook` | 3 | `Src/Abilities/CAbilityAttack.TargetOrder.cs` |
| `ReturnFireHook` | 3 | `Src/Components/Health.cs` |
| `SleepRestartLookup` | 3 | `Src/Units/UnitLegacy.cs` |
| `SoloAcknowledgeTerminalQuery` | 3 | `Src/Core/Pathing/Move/MovementExecution.cs` |
| `SoloConsumeGatedVelocityQuery` | 3 | `Src/Core/Pathing/Move/MovementExecution.cs` |
| `SoloInstalledVelocityQuery` | 3 | `Src/Core/Pathing/Move/MovementExecution.cs` |
| `SoloMemberAtPointQuery` | 3 | `Src/Core/Pathing/Move/MovementExecution.cs` |
| `SoloPostProcessCountQuery` | 3 | `Src/Core/Pathing/Move/MovementExecution.cs` |
| `SoloRefreshFailedQuery` | 3 | `Src/Core/Pathing/Move/MovementExecution.cs` |
| `SoloRequestConsumeFailedQuery` | 3 | `Src/Core/Pathing/Move/MovementExecution.cs` |
| `SoloResetPostProcessQuery` | 3 | `Src/Core/Pathing/Move/MovementExecution.cs` |
| `SoloSharedPointDebugQuery` | 3 | `Src/Core/Pathing/Move/MovementExecution.cs` |
| `SoloSharedPointFinalQuery` | 3 | `Src/Core/Pathing/Move/MovementExecution.cs` |
| `SpatialChanged` | 3 | `Src/Components/Transform.cs` |
| `TimedLifeHook` | 3 | `GameCore/L3_Simulation/Simulation/Configuration/RuntimePlagueTossAbility.cs` |
| `TransformFormHook` | 3 | `GameCore/L3_Simulation/Simulation/Configuration/RuntimeAlternateFormAbility.cs` |
| `TryFindHook` | 3 | `Src/Units/CargoTransport.cs` |
| `UnitCreateHook` | 3 | `GameCore/L3_Simulation/Simulation/Configuration/RuntimeAbilityFactory.cs` |
| `WarpAbilityQuery` | 3 | `Src/Core/World.cs` |
| `BeginAwaitReviveHook` | 4 | `Src/Skills/Hero.cs` |
| `CancelOrdersHook` | 4 | `Src/Units/UnitLegacy.RuntimeFields.cs` |
| `CastNotificationHook` | 4 | `Src/Abilities/Ability.cs` |
| `CreateAiHook` | 4 | `Src/Units/UnitLegacy.Combat.cs` |
| `DamageRecorded` | 4 | `Src/Components/Health.cs` |
| `DistanceHook` | 4 | `Src/Core/Pathing/Group/MovementGroup.cs` |
| `EcsDrivesPosition` | 4 | `Src/Units/War3UnitBridge.cs` |
| `FormationTargetHook` | 4 | `Src/Core/Pathing/Group/MovementGroup.cs` |
| `GroupLifetimeDescription` | 4 | `Src/Core/Pathing/Group/MovementRequest.cs` |
| `GroupMemberCountQuery` | 4 | `Src/Core/Pathing/Move/CLrPath.cs` |
| `NotifyCombatAbilitiesHook` | 4 | `Src/Components/Health.cs` |
| `ReachQuery` | 4 | `Src/Abilities/CAbilityAttack.cs` |
| `RemoveAbilityHook` | 4 | `Src/Abilities/Buff.cs` |
| `ResetDeathStateHook` | 4 | `Src/Units/UnitLegacy.RuntimeFields.cs` |
| `ResolveLifeDepletedHook` | 4 | `Src/Components/Death.cs` |
| `SoloEnqueueQuery` | 4 | `Src/Core/Pathing/Move/MovementExecution.cs` |
| `StaticBlockedHook` | 4 | `Src/Core/Pathing/Map/CProximityMap.cs` |
| `UnitMovedHook` | 4 | `Src/Core/Pathing/Map/CProximityMap.cs` |
| `UnwalkableRecordHook` | 4 | `Src/Core/Pathing/Map/CProximityMap.cs` |
| `AddEffectHook` | 5 | `GameCore/L3_Simulation/Simulation/Configuration/RuntimeInfernoAbility.cs` |
| `CreateLoadOrderHook` | 5 | `Src/Units/CargoTransport.cs` |
| `InventoryCapacityQuery` | 5 | `Src/Units/War3UnitBridge.cs` |
| `SelectWeaponQuery` | 5 | `Src/Abilities/CAbilityAttack.cs` |
| `TransformHook` | 5 | `GameCore/L3_Simulation/Simulation/Configuration/RuntimeMilitiaAbility.cs` |
| `AreAlliedQuery` | 6 | `Src/Components/Health.cs` |
| `PositionCommitted` | 6 | `Src/Components/Transform.cs` |
| `ReleaseRallyHook` | 6 | `Src/Core/World.cs` |
| `SoloTryGetSharedPointQuery` | 6 | `Src/Core/Pathing/Move/MovementExecution.cs` |
| `SummonHook` | 6 | `GameCore/L3_Simulation/Simulation/Configuration/RuntimeItemActiveAbilities.cs` |
| `ReplaceTypeHook` | 7 | `GameCore/L3_Simulation/Simulation/Configuration/RuntimePhoenixAbility.cs` |
| `SpecializeHook` | 8 | `GameCore/L3_Simulation/Simulation/Configuration/RuntimeAbilityFactory.cs` |
| `CreateHook` | 13 | `GameCore/L3_Simulation/Simulation/Configuration/RuntimePlagueTossAbility.cs` |
| `Lookup` | 21 | `JassEconomy/JassOrderIds.cs` |
| `SpawnHook` | 40 | `GameCore/L3_Simulation/Simulation/Configuration/RuntimeClassicSummonAndArmorAbilities.cs` |
| `installed` | 124 | `Src/Core/Pathing/PathingHooks.cs` |

分组结论：

- **应删**：只为绕 CCD001 而建、读点只有 1 处且语义是“Model 调 Hotfix”的钩子（`DispatchBeginHook`、`IndexedAbilityAddedHook`、`SpawnHook` 的若干副本、`UnitCreateHook` 等）。ET 做法是 `EventSystem.Publish(new War3XxxEllipsis)`，Hotfix 写 `AEvent` 处理。
- **应转组件**：`CanMoveHook`、`AreEnemiesHook`、`DistanceQuery`、`InventoryQuery` 等纯查询，改为直接读 `UnitLegacy` 已同步的 ECS 组件（`UnitAttributes`/`UnitRoster`/`UnitIdentity`），不要绕回调。
- **可保留**：`PathingHooks` 里的 `SpawnHook`/`CreateHook` 是路径引擎对技能系统的唯一实例化入口，若改成事件需要事件带返回值语义（`EventSystem.Publish` 无返回值），可改为 `War3Ioc` 形式的集中构造表（Book 4.1 的“组件工厂”），但优先级低。
- **应合一**：多个 `SpawnHook` 副本按“召唤/变身/复活”合并为 `War3SummonRequest` 事件 + 一个 `AEvent` 处理器。

## C. 继承式执行体

### C1. 技能执行体：`Ability` 及其 255 个子类

`Packages/Model/Server/War3Sim/Src/Abilities/Ability.cs` 是“数据 + 虚方法 + 钩子”的混合体：`Ability` 持有 `Rawcode/Owner/Level` 等数据，又声明 `cast/buff` 生命周期虚方法，所有 255 个技能重写这些方法。这正是 Book 4.1 所说“类里的方法越来越庞大、难以重构”。

改造方向（与 ET Book 对照）：

1. 数据进组件：`UnitAbility`（已建）持有 `AbilityId/Level/Cooldown/Charges/Autocast`，技能配置（数值）来自 `War3ObjectData` 表。
2. 行为进系统：每个技能族一个 `[EntitySystemOf(typeof(Unit))]` 系统（例如 `War3AbilityHealSystem`），按 `AbilityId` 查表分发；不再让 `RuntimeXxxAbility` 子类重写方法。
3. 事件化：施法、命中、Buff 结算发布 `War3SpellCast/War3SpellHit/War3BuffApplied`，UI/Hotfix 各自订阅。
4. 迁移顺序：先迁“无状态”技能（治疗、伤害、光环），再迁“有状态”技能（召唤、变身、持续施法）。

### C2. 订单执行体：`COrder` 及 16 个子类

`Packages/Model/Server/War3Sim/Src/Orders/COrder*.cs`：每个订单子类自带 `OnStart/Execute/OnEnd`，是“方法+数据”一体。ET 写法：订单是数据组件（`UnitOrder` 已有 `Kind/JassOrderId/TargetPoint/TargetUnitId/QueuedKinds`），执行在 `War3OrderSystem` 一个系统里按 `Kind` 分发；`JassGameNatives` 只写订单数据，不 new 执行器。

### C3. 巨型单位类：`UnitLegacy`（16 个 partial）

`UnitLegacy` 391 行主文件 + 16 个 partial（`UnitLegacy.Combat/TypeChange/Step/RuntimeFields`…），持有 HP/MP、攻击、移动、命令、货物、运输、经验、技能容器等全部状态。Book 3.3/4.1：一个 Entity 挂多个组件，而不是一个类扛全部。已建的 ECS 组件（`UnitAttributes/UnitTransform/UnitOrder/UnitCombat/UnitCargo/UnitInventory/UnitAbility/UnitHero/UnitProduction/UnitRoster/UnitAi`）就是替代物；迁移完成后 `UnitLegacy` 应只剩“桥接适配”职责，最后删除。

### C4. 其它继承

- `War3ObjectData` → `War3UnitData/War3AbilityData/...`（配置表结构）：保留，配置数据继承是数据表格式，不违背 ECS。
- `CObject` 子类（`UnitLegacy/Item/Destructable`）：数据类保留，但方法应全部搬进系统。
- `abstract class` 11 个（`Ability/AuraAbility/COrder/World?` 等）：逐步改成 sealed 数据类 + 系统。

## D. 巨型类（数据与逻辑混装）

| 文件 | 行数 |
| --- | --- |
| `Src/Core/Pathing/Group/CPrCluster.cs` | 2,191 |
| `Src/Core/Pathing/Move/CLrPath.cs` | 1,845 |
| `Src/Core/Pathing/Search/CLrPathingAcc.cs` | 1,654 |
| `Src/Core/Pathing/Move/MovementExecution.cs` | 1,505 |
| `Src/Units/War3UnitBridge.cs` | 1,218 |
| `Src/Core/Pathing/Map/CProximityMap.cs` | 1,197 |
| `Src/Abilities/Ability.cs` | 1,184 |
| `Src/Core/Pathing/Group/MovementGroup.cs` | 1,097 |
| `JassEconomy/JassGameNatives.Harvest.cs` | 1,078 |
| `GameCore/L3_Simulation/Simulation/Configuration/RuntimeAbilityFactory.cs` | 1,017 |

改造方式：这些类里“每 tick 的决策”搬进 `War3ServerSimWorld` 的系统，类本身退化为数据/服务；例如 `MovementExecution` 只保留位置、目标、路径游标数据，`War3MovementSystem` 负责推进；`War3UnitBridge` 只做组件读写，不做业务判断。

## E. 全局静态状态

- `[StaticField]` 本身是 ET 允许的（ET 的 `[StaticField]` 用于单例字段热重载），但 `War3Sim` 里有大量“可变静态状态 + 委托钩子”组合，等价于全局单例：
  - `UnitLegacy` 的 `SleepRestartLookup`、`AttackCreator`、`[StaticField] static World Current`（若有）等；
  - `MovementExecution.SoloEnqueueQuery`、`NativeRequestTerminalEligibleHook` 等路径钩子；
  - `War3UnitBridge` 的 `EcsDrivesPosition` 开关已迁到 `War3ServerSimComponent.EcsDrivesPosition`（方法 `EcsDrivesPositionNow()` 读取；ET0015 不允许静态属性，故用方法）。
- ET 写法：状态进 Entity 组件（`War3SimComponent` 挂在 Server Scene），需要按局重置；开关走组件字段而不是静态字段。`[StaticField]` 仅保留无状态单例（如 `War3Paths`）。

## F. 回调参数（`Action<...>` 传参）

- 典型：`RuntimeAbilityFactory.SpawnHook` 的 `Action<UnitLegacy> initialize` 参数、`HideOrder(Action<bool> setActive, Func<bool> isActive)`、`MeldOrder(Action<COrder> begin, Action end, ...)`。
- Book 4.1：这等于“把方法塞进数据”，订单对象一多就无法序列化/回放。ET 写法：订单数据只存 id/数值，行为由系统按 `Kind` 分发；需要回调的通知改 `EventSystem.Publish`。


## G. `[EnableClass]`（长期清零项）

`[EnableClass]` 是 ET0032 的逃生口：Model 层非 Entity 类靠它绕过分析器。按 Book 的“一切皆实体”，这类数据应变成 Entity/Component，行为变成 System/事件。分层推进：

- **P0 行为类**：类里有方法/状态迁移的先拆成“数据属性 + Hotfix 系统/处理器”，删 `[EnableClass]` 前清空方法。
- **P1 技能与 Buff**：`Ability`/`Buff` 及 300+ 子类挂到 `Unit` 实体成组件，施法/结算由 `[EntitySystemOf]` 分阶段系统驱动；`CastOrder`、`COrder` 执行体搬 Hotfix。
- **P2 数值/配置/镜像结构**：`DamageData`、`BuffTypeData`、路径镜像 `CUnit` 等改 ComponentWithId 或只读实体库。

判据：每批记录 `[EnableClass]` 剩余数与清单位置；该段清零前不得删除 `.editorconfig` 的 CCD001 抑制段。

P0 首批清单（按可拆分程度排序）：

| 类 | 位置 | 数据化对象 | 系统 |
| --- | --- | --- | --- |
| `CAbilitySleepAlways` | `Src/Abilities/CAbilitySleepAlways.cs` | 状态已迁 `UnitSleepState`（`Initialized/Applied/Detaching/PendingOrderWake/IsDay/SleepAnimationActive/Player/VisualAt/ReviewAt`）；`SyncSleepState` 逻辑已进 `War3UnitSleepSystem.SetApplied` | 剩余：`SleepStartServices/SleepWakeServices/SleepEventServices` 三张委托表与计时器/订单订阅仍在适配器里 |
| `RuntimeFrostArmorAbility` | `GameCore/.../RuntimeClassicSummonAndArmorAbilities.cs` | `CanReact` 的门槛字段 | 已可按 `RuntimeDruidSpellAi` 直接调用，待同批处理 |

说明：`CAbilitySleepAlways` 的 `SleepStartServices/SleepWakeServices/SleepEventServices` 是 `ET.StandalonePathing` 原生内核的回调 ABI（与镜像层的 `Native.TryStart/TryWake/Handle*` 同源），不是我们自己加的缝合接口；去掉它等于重写睡眠内核，登记为 P2 镜像豁免，不在 P0 内消化。

## H. 未接线的 Func 钩子（调用即崩溃，不能当死代码删）

- `TargetPointB8`：缺失抛 `NotSupportedException`（`MoveRouter`）。
- `SpawnSummonedHook`：缺失 `NullReferenceException`（`RuntimeLavaMonsterAbility.OnEffect`）。
- `DestructableContactPointHook`：缺失 `NullReferenceException`（`RuntimeGrabTreeAbility.ResolveCastApproachPoint`）。
- `Gate039860`、`AwrpPredicate`、`Validator67dbb0`、`ResolveTaskOwner044150`：native 镜像/测试注入点，缺失时分别等价于恒真/恒假/不校验。

改法：找到原接线语义，改成对应系统里的显式分支或事件处理器；确认无用的删除。

## I. 验收口径

- `dotnet build Launcher.csproj` 0 错误；headless 600 帧 0 异常；真实地图行为（移动/攻击/采集/生产/受伤/死亡）不回归。
- 每批报告：接口数、静态委托数、`[EnableClass]` 剩余数、CCD001 条数、构建/冒烟结果。
- 全部清空后删除 `UnitLegacy`/`COrder`/`Ability` 三棵继承树与 `.editorconfig` 的 CCD001 抑制段。
