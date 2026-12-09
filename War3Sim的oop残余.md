# War3Sim OOP 残余与 ECS 化计划

适用范围：`Launcher/Packages/Model/Server/War3Sim`（含 Share 侧组件）与其 Hotfix 系统。按 ET/ECS 风格逐批迁移：数据进 Entity/组件，行为进 `[EntitySystemOf]` 系统，跨模块通知走 `EventSystem.Publish + AEvent`。每批保持 `dotnet build Launcher.csproj` 0 错误、`--headless --quit-after 600` 冒烟 0 异常。

## 当前度量（2026-12-08，第 84 轮后）

| 指标 | 现值 | 口径 |
| --- | --- | --- |
| `[EnableClass]` | 116 | 两个 War3Sim 根目录源码文本计数 |
| class | 651 | 正则匹配 class 声明行 |
| record | 269 | 同上 |
| Action/Func 委托 | 464 | `Action<`/`Func<` 出现次数，跳过注释行 |
| CCD001 真实环 | 1 | 快照/查询池 ↔ World ↔ Jass/修理长链 |

## 终态

EnableClass 0、record 0、Action/Func 0、接口只保留 Ports（外部契约）、静态委托 0；删除 `UnitLegacy`/`COrder`/`Ability` 继承体系与 `.editorconfig` 的 CCD001 抑制段。`Ports` 明确纳入待清零范围。

## G1 剩余项路线

- **class → record/struct/组件**：纯数据类优先 record；带可变字段或继承的转 struct/组件。当前剩余集中在 `Src/Core/Pathing`（PathCursor、SearchEngine、CPrCluster、MovementGroup、CLrPath、Pyramid 等大行为类，风险高，最后处理）。
- **行为类 → 系统**：`[EnableClass]` 静态服务类逐步搬进 `[EntitySystemOf]` 系统；委托字段（构造注入的回调）一律内联为直接调用，能进组件的进组件。
- **能力/Buff 状态**：`Ability`/`Buff` 子类状态改为 Unit 组件（已迁：CargoHold、AttackExecution、Buffs、Cooldowns、Ability.Numbers、VisualEffects、AttackView）。
- **静态可变状态**：静态字典/计数器进组件（已迁单位注册表 `War3SimUnitComponent.Units/Legacies`）。

## G2 记录（record）清理

- record 剩余 271，集中在 Pathing 的 `NativeMirror` 上下文/状态结构与 `GameCore` 传输结构。
- 转换前先查相等性比较与反射使用；`CellRecordTable.Record`/`Ability`/`Buff` 继承族不能转 record。

## G3 CCD001 现状

4 条真实环（第 216 轮清单）：MpqArchive 环已断；剩余 Locust、Meld、AutoCast、Archive 四条。逐条断环后删除 `.editorconfig` 抑制段。

## 已说明的豁免

- `CellRecordTable.Record` 派生类、`Ability`/`Buff` 子系统、`Component` 派生类：C# record 不能继承普通类，保持 class。
- `NativeAngularState`/`StepGate`/`NeighborBucket`：可变且自链，保留 class（不集体）。
- `Transform` 等大工具类：`[EnableClass]` 按“行为类归系统”处理，暂不 record 化。

## 待办：Effect 族（第 291 轮勘察，4 批计划）

1. `SpecialEffect` → Scene 组件 `War3SpecialEffect` + `War3SpecialEffectSystem`（Step 进系统，`Visual*` 属性→渲染映射），`World.AddEffect(new SpecialEffect(...))` 改为挂组件，保留 `SpecialEffectView` 适配旧渲染调用后删除。
2. 弹道族（`AbilityMissileEffect/AbilityLineMissileEffect/Projectile/RuntimeLavaBirthMissile/RuntimeStampedeMissile/RuntimeDarkSummoningTransit/ChainLightningBeamEffect`）→ 组件 + `War3MissileSystem`，插值状态（`CapturePreviousState/RenderPos`）进组件。
3. `World.Effects` 的 `List<Effect>` → Scene 组件下属实体列表，删每帧 `Step` 循环。
4. 删 `Effect`/`MissileEffect` 基类与 `[EnableClass]`；注意 `SpecialEffect` 的 Japi 矩阵、动画 seek（D-FX-02/03）、`SafeDelete` 语义逐字段搬运不改行为。

## 第 293 轮：SpecialEffect 试点撞上 ET0014（结论）

- 尝试：`War3SpecialEffectState` 结构 + `War3SpecialEffectView : Entity`（Scene 组件）+ `SpecialEffect` 改薄适配器，在 `World.AddEffect` 里挂组件。
- 结论：**适配器路线不可行**。`SpecialEffect` 不是 Entity，也不在 `[EntitySystemOf]` 系统里，`scene.GetComponent/AddComponent` 直接被 ET0014（“禁止在 Entity 类中直接调用 Child/Component”）拦下；把调用搬进 `War3SpecialEffectOps` 静态类、搬进 `SpecialEffect.Bind` 都一样报错。
- 可行路线：由 `World.AddEffect` 只发事件（`War3SpecialEffectAttach { Effect }`），Hotfix 侧 `[EntitySystemOf(typeof(Scene))]` 系统 `[Event]` 处理器负责建组件并把 `EntityRef` 回填给 `SpecialEffect`。这要求渲染/Step 改为读组件，下轮按此执行。
- 本轮无净改动提交（试点代码已回退，build 保持 0 错误）。

## 最近完成批次
## 第 289 轮：PyramidCellRecordSource 视图转 struct

- `PyramidCellRecordSource`（Pyramid 的只读视图 + 记录读写）从 class 改为 `readonly struct`，去掉 `[EnableClass]`；`PathCursor.LocalRecords` 保持可空，两处取值点补 `.Value`。
- 验收：build 0 错误；autostart 600 帧 0 异常；EnableClass 55→54。

## 第 288 轮：金矿队列状态 → Unit 组件

- `JassGameNatives` 里的 `Dictionary<int, HarvestMineClock> _mineQueues` + `HarvestMineClock` 类整体删除，换成矿车实体上的 `UnitMineQueue` 组件（`Active/Waiting/OwnerPlayer/ClaimReleaseDue/Slots/ServiceSeconds/OwnSeconds`）与 `UnitMineQueueOps`（`Ensure/TryClaim/Release/Snapshot`，`_linkedControl` 委托改为 `World.PlayerAdvancedControlQuery`）。
- Host 只保留 `MineQueue(mine)` 取组件；`Harvest.cs` 两处调用点改为 `Ops.TryClaim/Release`。矿被销毁时组件随之销毁，不再需要按 `SimulationId` 清理的字典。
- 验收：build 0 错误；autostart 600 帧 0 异常；EnableClass 56→55。

## 第 293 轮：record struct 收尾

- 收掉最后 5 个：`NativeAgentSpatialQuery.Entry`、`RelationSignalMessage`（常量保留）、`NativePlacementSearchInput`（`Prepare` 原样）、`UnitStorageProfile`、`UiNativeCommandAction`。
- `War3Sim` + `Fdf` 范围内 `record struct` 归零。
- 验收：build 0 错误；autostart 600 帧 0 异常；EnableClass 56 / 静态委托 0。

## 第 292 轮：Mirror/推挤/仲裁等 10 个 record struct 去 record

- 先落下第 290 轮遗留的 4 处（`NativeCommonTargetScore.Inputs`、`NativeComputerTargetScore.Inputs`、`FootprintProbe.CellProbeRecord`、`NativeMemberCompletion.Result`），再收 `CPoSeparate.Profile`、`NativeAbilityQuery`、`LocalRouteCostResult`、`NativeRelationEventProducer.Event`、`PointAgentBinding.HandlePair`、`TransportPickupArbitration.Candidate`。
- `Profile` 原用 `new()` 装默认档，转 struct 后补无参构造 `Profile() : this(0,0,0,0,0)` 保持数组初始化语义。
- 验收：build 0 错误；autostart 600 帧 0 异常；`record struct` 15→5；EnableClass 79 / 静态委托 0。

## 第 289 轮：技能数值 / 上下文 6 个 record struct 去 record

- `RuntimeShadowStrikeAbility.Payload`（10 字段）、`RuntimeIncinerateStats`（6 字段 + `Merge`）、`RuntimeLavaMissileSettings`（含 `Read` 工厂）改 struct。
- `PermanentItemEffectContext`（8 字段）、`CommandCollectionContext`（18 字段，含 7 个 `Func`/`Predicate` 注入字段，普通结构体允许）、`AbilityDataInitializer`（`Type`/`Action`/`Predicate`）改 struct。
- 验收：build 0 错误；真实地图 autostart 600 帧 0 异常；`record struct` 21→15；EnableClass 79 / 静态委托 0。

## 第 288 轮：物品/地图/战斗快照 8 个 record struct 去 record

- `ItemBonus`（11 字段，`IsEmpty => this == default`，补 `IEquatable` + `operator ==/!=`，`HashCode.Combine` 分组嵌套规避 8 参数上限）、`BuffVisualDataCache.VisualData`、`TerrainData.Corner`、`War3ObjectFieldKey`、`MeleeStatus`、`MinimapPing`、`SoundFadeParams`、`DamageScalingSnapshot`（`WithEventTypes` 方法保留）。
- `TerrainData.Corner` 在 `MapWorldBuilder.Cliffs.cs:294` 有 `with { TextureFlags }`，展开成 `new TerrainData.Corner(...)`。
- 验收：build 0 错误；真实地图 autostart 600 帧 0 异常；`record struct` 29→21；EnableClass 79 / 静态委托 0。

## 第 287 轮：句柄槽 / 寻路几何 10 个 record struct 去 record

- 三个泛型句柄槽：`NativeAgentReferences.Slot`、`AbilityAgentHandleTable.Slot`、`TaskOwnerRegistry.Slot` 改 struct（`T? Context`/`AbilityOwnerContext?`/`TaskOwner?` 字段保留）。
- 几何/放置：`NativePresenceRect`、`NativeWorldRectangle`、`CantPathRelationArea`、`CantPathRelationExtent`、`CantPathProximityDescriptor`、`CantPathPlacementTypeFields`、`CantPathAbilityEntry` 改 struct；`NativeWorldRectangle` 在 `NativeAgentSpatialQuery.cs:229` 参与 `==`，补 `IEquatable` + `operator ==/!=`。
- 验收：build 0 错误；真实地图 autostart 600 帧 0 异常；`record struct` 39→29；EnableClass 79 / 静态委托 0。

## 第 286 轮：寻路/战斗/事件 10 个 record struct 去 record

- `NativeSpellTargetRules.Profile`、`AttackSplashProfile`、`CPriorityQ.Entry`、`CPaWarp.ConnectorStamp`、`NativeCellQueryResult`、`NativeAttackDataTiming.Values`、`NativeAttackValidation.Weapon`、`NativeRelationClock.Cache`、`EventReceivers.Entry<T>`、`CantPathFogSpan` 改 struct。
- `ConnectorStamp` 在 `CPaWarp.cs:80` 有 `==` 比较，补 `IEquatable` + `operator ==/!=`。
- 验收：build 0 错误；真实地图 autostart 600 帧 0 异常；`record struct` 49→39；EnableClass 79 / 静态委托 0。

## 第 285 轮：采集/物品/命令身份等 8 个 record struct 去 record

- `HarvestSpec`（含 `SwingsPerTrip/TripSeconds` 方法体）、`HarvestMineTiming`、`HarvestTiming.Entry`、`DestructableSeed`、`NativeAvailabilityResult`、`NativeBookCostChild`、`NativeStandardAdmissionRecipe` 改 struct，构造 + 原方法原样保留。
- `CommandIdentity`（`NativeCommandCard.cs`）是字典键候选，改 struct 时补 `IEquatable` + `Equals/GetHashCode`，值语义不变。
- 验收：build 0 错误；真实地图 autostart 600 帧 0 异常；`record struct` 57→49；EnableClass 79 / 静态委托 0。

## 第 284 轮：地图装饰/命令准入/雾圈几何去 record（7 个）

- `War3MapDoodads.cs`：`MapDoodad`（12 字段 + `SkinId {get;init;}`）与 `MapTerrainDoodad` 改 struct；`MapDoodad` 的 `SkinId` 默认值 `TypeId` 改在显式构造里赋值。
- `NativeSpellOrderAdmission.cs`：`NativeSpellOrderQueries`（14 字段）、`NativeSpellCastAdmission`（7 字段）改 struct。
- `NativeSelectionCommandPolicy.cs`：`NativeSelectionQueries`、`NativeSelectionPolicy` 改 struct，`FlagsFor`/`SingleRecipient`/`SubgroupOnly` 方法原样保留（文件按原内容整体重写，避免结构体花括号残骸）。
- `FogOfWar.CircleGeometry` 改 struct；`FogOfWar.cs:518` 有 `==` 比较，手写 `IEquatable` + `Equals/GetHashCode` + `operator ==/!=`，与原 record 值语义一致。
- 验收：build 0 错误；真实地图 autostart 600 帧 0 异常；`record struct` 63→57；EnableClass 79 / 静态委托 0。

## 第 283 轮：UI 命令载体 / 资源归档结构去 record（`with` 收尾）

- `Packages/Core/Fdf/Client/UI/UiCommand.cs` 的 `UiCommand`（`readonly record struct`）改 `readonly struct` + 显式构造。
- `CommandCardBuilder.CommandSlot`（22 个字段的 `readonly record struct`）改 `readonly struct` + 全字段构造。
- 两处 `with` 展开：`CommandCardBuilder.Abilities.cs:154`（技能命令投影：`Identity/NativeFlags/PairedAction/PairedFlags/Primary+SecondaryReference/Disabled/RegistrationQueries`）与 `CommandCardBuilder.cs:312`（`Presentation` 的 `Disabled/Command.NativeBinding/NativeColor/Cooldown/CooldownIdentity/NumberText`），后者把内层 `UiCommand` 一起重建。
- `War3ResourceManager.ResourceArchive`：`sealed record` 改 `sealed class` + 构造（ET0032 要求非 Object 类标 `[EnableClass]`，已标；改 struct 会破坏既有 `!= null` 判定，故保留类），两处 `with { Name/Prefix }` 展开。
- 验收：build 0 错误；真实地图 autostart 600 帧 0 异常；`Packages/Model/Server/War3Sim` 的 `with` 表达式 5→0；`record struct` 64→63；EnableClass 79（ResourceArchive 新增 1）/ 静态委托 0。

## 第 282 轮：物品使用请求 / 移动计划结构去 record（2 个 + 展开 with）

- `ItemUseRequest`（`JassGameNatives.ItemUseRequests.cs`，`readonly record struct`，含 `Action beforeConsume`）改 `readonly struct`，`ItemUsePlacement.cs` 的 `with { point = point }` 展开成完整构造。
- `MovementVelocityPlan`（`Transform.cs`，`internal readonly record struct`）改 `readonly struct`；`Transform.cs` 的 `with { SettlementPosition }` 和 `CPrCluster.cs:1501` 的 `with { Result = Suppressed }` 各加一个显式构造 helper（`WithSettlementPosition` / `WithSuppressedResult`），语义不变。
- 验收：build 0 错误；真实地图 autostart 600 帧 0 异常；`record struct` 66→64；`Packages/Model/Server/War3Sim` 的 `with` 表达式 8→5；EnableClass 78 / 静态委托 0。

## 第 281 轮：目标排除表 / TerrainGrid / CProximityMap 结构去 record（5 个）

- `NativeTargetExclusion.Entry` 改 `readonly struct`；两处 `entries[i] = entries[i] with { Index=Max, Serial=Max }` 展开成 `new Entry(uint.MaxValue, uint.MaxValue, entries[i].Metadata)`（`Metadata` 保留）。
- `TerrainGrid`：`PathingDirtyRegion`、`OverlayContribution` 改 struct（`IsValid` 计算属性保留）。
- `CProximityMap`：`PresenceRegistration`、`StaticFootprintProfile` 改 struct。
- 验收：build 0 错误；真实地图 autostart 600 帧 0 异常；`record struct` 71→66；`with` 表达式 10→8；EnableClass 78 / 静态委托 0。

## 第 280 轮：PathResult / MoveRouter / CPrCluster 结构去 record（8 个）

- `PathResult` 改 `readonly struct`；`CLrPath.cs`、`MovementExecution.cs` 两处 `with { Points = ... }` 展开成完整构造（语义等价，`PathResult.Empty` 保留）。
- `MoveRouter`：`RelationSnapshot`、`Emitted` 改 struct（`Emitted.Target/Relation` 改可写字段，原 `init` 只写一次，行为不变）；`Inputs` 由 `record struct` 改 `struct`（字段本来就是可变字段，含 `Func` 注入字段，普通结构体允许）。
- `CPrCluster`：`InstalledVelocity`/`SuppressionCandidate`/`ProjectionEntry` 改 struct；`SettlementKey` 是 `Dictionary` 键，改 struct 时手写 `IEquatable<SettlementKey>` + `HashCode.Combine`（引用字段用 `RuntimeHelpers.GetHashCode`），保持原来的哈希/相等语义，避免值类型默认反射比较拖慢热路径。
- 验收：build 0 错误；真实地图 autostart 600 帧 0 异常；`record struct` 79→71；EnableClass 78 / 静态委托 0；`Packages/Model/Server/War3Sim` 的 `with` 表达式 12→10。

## 第 279 轮：寻路/Melee 的 record struct → 普通 struct（7 个）

- `PathingTypes.cs`：`PathSpecialEdge`；`PathResult` 保留（`CLrPath.cs:1228` 有 `r with { Points = ... }`，先不动）。
- `TargetInstallRouter.cs`：`Inputs`、`Result`；`CantPathCandidateSelect.cs`：`CantPathAdroResources`、`CantPathCandidatePoint3`；`MeleeSetup.cs`：`PlayerStart`、`MeleeCameraFocus`。
- 都改成显式 `readonly struct` + 位置构造，字段名保持不变；这批没有 `with`/`==` 依赖，转换后调用点零改动。
- 验收：build 0 错误；真实地图 autostart 600 帧 0 异常；`record struct` 总量 86→79；EnableClass 78 / 静态委托 0。

## 第 278 轮：地图单位加载/指令卡/武器参数 的 record struct → 普通 struct（9 个）

- `War3MapUnits.cs`：`MapUnitInventoryItem`/`MapItemDrop`/`MapItemDropSet`/`MapUnitAbilityModification` 改显式 `readonly struct` + 位置构造。
- `NativeGenericCommandProvider.cs`：`NativeAbilityCommandQueries`/`NativeGenericCommand`/`NativeGenericCommandDefinition` 同改（internal）。
- `Weapon.cs`：`AttackMissileProfile`/`AttackTiming` 同改。
- 无 `with` 表达式引用这批类型，转换不影响语义；`MapItemDropSet` 仍共享 `IReadOnlyList<MapItemDrop>` 引用。
- 验收：build 0 错误；真实地图 autostart 600 帧 0 异常；`record struct` 总量 95→86；EnableClass 78 / 静态委托 0。

## 第 277 轮：Jass 视图 record struct → 普通 readonly struct（8 个）

- `Packages/Model/Share/War3Sim/JassEconomy/JassGameNatives.Models.cs` 里 8 个 `readonly record struct`（`GroundItemView`/`MinimapIconView`/`MinimapPingView`/`SpatialEventView`/`TimedTextView`/`UbersplatView`/`LightningView`/`TerrainFogView`）改成显式 `readonly struct` + 位置构造；`TimedTextView.MessageId` 保留 `{ get; init; }`，`Ui.cs` 里唯一的 `with` 表达式改成显式构造 + 对象初始化。
- 保留 `StockItemView`/`InventoryItemView` 两个引用型 `sealed record`（带 `object Identity`、被 UI 当作身份对象传递，本轮不动）。
- 验收：build 0 错误；真实地图 autostart 600 帧 0 异常；record class 计数 107 不变（这 8 个是 `record struct`，计数器按 `record class` 口径统计），`record struct` 总量 103→95；EnableClass 78；静态委托 0。

## 第 276 轮：Melee 判定状态 → Scene 组件

- `War3ServerMeleeWorld` 的 3 个 `[StaticField]`（`Defeated`/`_ended`/`_timer`）→ Scene 组件 `War3MeleeResultState`（`Defeated/Ended/Timer`），`Step` 内部 `Ensure`，`Reset(Scene)` 直接 `RemoveComponent`；调用点 `Lifecycle.Reset(serverScene)`。
- 本轮顺带评估了 `War3ServerSimStateWriter`：它的 `_heightAt` 是客户端 `MapHeightAt` 闭包（`Func<float,float,float>`），ET0010 禁止实体持有委托字段，且 `ViewPlayer` 在 Fog/Path/Visual/Notice 四处被静态读取，单轮改不动，故留下并在文档记了“需要先给高度源找到非委托载体”。
- 验收：build 0 错误；真实地图 autostart 600 帧 0 异常；EnableClass 78 / record 107 / 静态委托 0；`Packages/Model` 的 `[StaticField]` 201→198；class 654。

## 第 275 轮：事件队列/退订表/可破坏物 Jass 引用 → Scene 组件

- `War3ServerEventWorld` 的 3 个 `[StaticField]`（`_pending` 队列、`_detach` 退订 Action、`_destructableJass`）删除；新增 Scene 组件 `War3GameEventQueue`（`World/Pending/Unsubscribers/DestructableJass`），9 个 `EventBus.On` 改为捕获组件实例的 lambda，退订 Action 存组件 `Unsubscribers`，`Attach(Scene, World)` / `Detach(Scene)` / `Reset(Scene)` / `Step(Scene)` 全部按 Scene 取组件，`RemoveComponent` 即归还。
- 可破坏物死亡 `DestructableDied` 是普通 `Action<int>`，ET0010 禁止实体持有委托字段，改成捕获队列的 lambda 订阅；`Detach` 只把 `DestructableJass` 置空不撤销订阅，处理器用 `queue.IsDisposed` 早退挡住拆卸后回调（这是本轮唯一的行为差异点，已记录）。
- 调用点：`War3ServerStartWorld.cs`（Attach/Forward）、`War3ServerTreeWorld.cs`（TreeChopped 带 server）、`Lifecycle.cs` 的 `Reset(serverScene)`。
- 验收：build 0 错误；真实地图 autostart 600 帧 0 异常；EnableClass 78 / record 107 / 静态委托 0；`Packages/Model` 的 `[StaticField]` 204→201；class 654。

## 第 274 轮：可破坏物 fourCC→文件名缓存 → Scene 组件

- `RuntimeGrabTreeAbility` 的 `[StaticField] DestructableIdCache`（static `Dictionary<int,string>`，跨地图残留的 memoize）删除；新增 `Packages/Model/Server/War3Sim/Src/Core/War3DestructableTypeNames.cs`：组件 `War3DestructableNameTable`（`Dictionary<int,string> Names`）+ `Ops.Name(scene, fourCC)`，能力里改调 `War3DestructableTypeNames.Name(Owner.World.SceneRef.Entity, tree.TypeId)`。
- 缓存语义不变（每类 fourCC 只拼一次），但生命周期跟随 Scene；Scene 为空时退化为直接拼串，不再有全局表。
- 验收：build 0 错误；真实地图 autostart 600 帧 0 异常；EnableClass 78 / record 107 / 静态委托 0；`Packages/Model` 的 `[StaticField]` 205→204；class 653→654（新增组件）。

## 第 273 轮：砍树任务表 → Scene 组件

- `War3ServerTreeWorld`（`Packages/Model/Share/War3Server/Server/World/War3ServerTreeWorld.cs`）的 `_jobs`/`_logBudget` 两个 `[StaticField]` 改成 Scene 组件 `War3TreeChopQueue`（`Jobs` + `LogBudget`）；`Track/CancelSelected/Step` 改为接收 `Scene` 的操作，`Reset(world)` 直接 `Dispose` 组件。
- `TreeJob` 内嵌类改 `struct Job`（避免 ET0032 对 Model 内非 Object 类的限制），`Step` 用 `CollectionsMarshal.AsSpan` 取 `ref` 就地修改 `Timer`，保持原“逐个倒序处理、逐项写回”的语义。
- 调用点：`War3ServerCommandWorld`（砍树跟踪、取消选择）、`War3ServerInteractWorld`、`Lifecycle.Reset` 全部改成带 `server`/`EtUnitWorld`。
- 验收：build 0 错误；真实地图 autostart 600 帧 0 异常；class 653 / record 107 / EnableClass 78 / 静态委托 0；`Packages/Model` 的 `[StaticField]` 207→205。

## 第 272 轮：视觉同步的全局静态表 → Scene 组件

- `War3ServerVisualWorld`（`Packages/Model/Share/War3Server/Server/World/War3ServerVisualWorld.cs`）的 6 个 `[StaticField]`（`Ids`/`Sources`/`Alive`/`SentEffects`/`FullSent`/`nextId`）是跨地图残留的“效果 id 表 + 增量发送缓存”。改为 Scene 组件 `War3VisualSyncState`：`Ensure(server)` 取或建，`Step/Expire` 读组件，`Reset(world)` 直接 `Dispose` 组件。
- 同步把 `ShouldSend`/`Acquire`/`Prune` 改成显式接收 `War3VisualSyncState` 的纯函数式操作，序列化比较的临时 `byte[]` 改名 `payload` 避免与组件局部变量同名遮挡。
- `Lifecycle.cs` 的 `Reset()` 调用点改传 `EtUnitWorld`，与 `War3ServerPlayerWorld/War3ServerCommandCardWorld` 一致。
- 验收：build 0 错误；真实地图 autostart 600 帧 0 异常；class 653 / record 107 / EnableClass 78 / 静态委托 0；`Packages/Model` 的 `[StaticField]` 计数见下轮口径（本轮 -6）。

## 第 271 轮：命令卡全局静态状态 → Scene 组件

- `War3ServerCommandCardWorld`（`Packages/Model/Share/War3Server/Server/World/War3ServerCommandCardWorld.cs`）原有 5 个 `[StaticField]`（`_view`/`_menuMode`/`_refresh`/`_spellBookId`/`_contextPlayer`）——跨地图残留的全局状态。改为 Scene 组件 `War3CommandCardContextState`（字段 `View/MenuMode/Refresh/SpellBookId/ContextPlayer`），`Ensure(server)` 取或建；`SetContext(server, ...)` 写组件；`Step` 读组件；`Reset` 直接 `Dispose` 状态组件。
- `BuildSlots` 保持纯函数（改为内部可见，`view` 由调用方传入），静态类里不再有可变状态。
- 调用点：`War3CommandInput.cs` 的 `C2M_War3CommandCardContextHandler` 传 `root`；`War3ServerMovementTimer` 的 `Step(server)` 不变；`Lifecycle.Reset` 不变。
- 验收：build 0 错误；真实地图 autostart 600 帧 0 异常；class 653 / record 107 / EnableClass 78 / 静态委托 0；`[StaticField]` 177 处（本轮 -5）。

## 第 270 轮：探照/照明弹 Effect → Scene 组件

- 新增 `Packages/Model/Server/War3Sim/Src/Core/War3FogFlare.cs`（`[ComponentOf(typeof(Scene))]`）+ `Packages/Hotfix/Server/War3Unit/Fog/War3FogFlareSystem.cs`；接线 `War3ServerUnitEcsWorld.cs`（紧随 `War3BurningOilAreaOps.Step`）。
- `Ops.Begin` 复刻原 Effect 的“延迟 → 激活 → 作用半径内单位探测”三阶段：延迟期只递减 `Remaining`；激活时 `AddPlayerReveal`；`Detect` 开启后按半径维护 `Detected` 集合并 `AddAbilityDetection/RemoveAbilityDetection`；`Life<=0` 后移除组件。原 `RuntimeFlareEffect` 删除，能力 `OnEffect` 改调 `War3FogFlareOps.Begin`。
- 验收：build 0 错误；真实地图 autostart 600 帧 0 异常；class 653 / record 107 / EnableClass 78 / 静态委托 0。

## 第 269 轮：StartPlan struct 化；TerrainData 结构化的玩家侧代价确认

- `MeleeRules.StartPlan`（`Packages/Model/Share/War3Sim/JassEconomy/MeleeRules.cs`）由 `[EnableClass] sealed class` 改 `struct`：显式无参构造初始化 `Units`/`HallId`，`Plan/Hall/Worker` 内部的 `plan.Units.Add` 语义不变；`Units` 作为引用列表随副本共享——`Plan()` 返回后不再有调用方修改它，语义与原来一致。EnableClass 79→78；class 654→653。
- 本轮先把 `TerrainAppend` 侧（`TerrainData` struct）试到底：`TerrainParser.Parse` 返回 `TerrainData?` 后，服务端 `War3ServerMapTerrain`/`War3ServerStartWorld` 很快收口，但客户端 `MapSource.Terrain`、`MapWorldBuilder.Terrain`、`IWar3GameHost.GetTerrain()`、`CameraFollowTrack`、`AudioBridge`、`GroundItemViewSystem`、`Lifecycle` 等 8+ 个 API 都会被空链穿透——需要一次客户端 `TerrainData?` 全量参数化（约 20 处签名），单轮内做不干净。已回退，留作独立批次（与 `GameplayConfig` 的“先建可空视图”手法同型，但要跨 ModelView 先收口）。
- 验收：build 0 错误；真实地图 autostart 600 帧 0 异常；class 653 / record 107 / EnableClass 78 / 静态委托 0。

## 第 268 轮：GameplayConfig struct 化（专项收口）

- `War3GameplayConfig` 由 `[EnableClass] sealed class` 改 `struct`：保留显式无参构造（`_etherealDamageBonus` 数组初始化沿用）；`Default/RocDefault/ForEdition/Load` 语义不变。EnableClass 80→79。
- 新增 `World.GameplayConfigOrNull`（`GameplayConfigState?.Config ?? _gameplayConfig`，无 `ForEdition` 兜底），把 27 处 `GameplayConfig?.成员 ?? 默认值` 原样改读这个可空视图——空安全语义（World 为空时回退）完全保留。
- `War3GameplayConfigState.Config`、`World._gameplayConfig`、客户端 `War3SceneStateView.GameplayConfig` 全部改可空；`World.GameplayConfig` 仍是“永不返回 null”的 struct 属性，客户端 `Commands.cs` 的 `??=` 改为可空字段后类型自然收敛。
- 连带适配：`GameplayConstants` 5 个辅助函数参数改 `War3GameplayConfig?` + 内部 `cfg` 局部；`JassGameNatives.OrdersAndItems.AdjustGold` 同样；`NativeMovementSpeed.Limit`/`NativeHeroBuildTime` 删掉了对非空参数的 `??=`；`Stats`/`AuraAbility`/`DevotionAuraBuff`/`World.Targeting`/`World` 的空链与死兜底一并收敛。
- 验收：build 0 错误；600 帧 0 异常（真实地图 autostart，208 单位）；class 654 / record 107 / EnableClass 79 / 静态委托 0。

## 第 267 轮：战斗提示串去类

- `War3CombatTooltipStrings`（`L4_Composition/Game/Configuration`）由 `[EnableClass] sealed class` 改 `struct`：两个只读字段 `_edition/_lookup`（后者是查表委托），无字段初始化器、无需额外构造；`ArmorTooltip/DamageTooltip/NamedDisplay/索引映射` 语义不变。
- 客户端 `GameHudScreen._combatText` 改 `War3CombatTooltipStrings?`（默认值表示未初始化，`?.…?? ""` 保持原空安全）。
- 验收：build 0 错误；600 帧 0 异常；class 655 / record 107 / EnableClass 80 / 静态委托 0。

## 第 266 轮：删除 GameplayConfig 的死兜底（26 处）

- `World.GameplayConfig` 的 getter 本来就永不返回 null（`War3GameplayConfigState.Config ?? _gameplayConfig ?? ForEdition`），所以 `.GameplayConfig ?? War3GameplayConfig.Default` 全是死分支。用负向前瞻批量删掉 26 处（19 个文件：Hotfix/Model/ModelView），保留 `Owner.World?.GameplayConfig?.X` 这类“World 可能为 null”的真实空链。
- 为 struct 化扫路：剩余 `GameplayConfig?.` 空链 26 处（`owner.World.GameplayConfig?.X` 8 处、`Owner.World?.GameplayConfig?.X` 等），这些是下一轮 struct 化的前置；客户端 `Commands.cs:13` 的 `State.GameplayConfig ??= LoadGameplayConfig()` 需要把字段改 `War3GameplayConfig?`。
- 验收：build 0 错误；600 帧 0 异常；class 656 / record 107 / EnableClass 81 / 静态委托 0。

## 第 265 轮：寻路数据去类

- `War3Formats.PathingData`（`War3Pathing.cs`）由 `[EnableClass] sealed class` 改为 `struct`：字段 `Version/Width/Height/Cells`，显式无参构造给 `Cells=Array.Empty<byte>()`；`Parse` 返回 `PathingData?`（原 `null` 表示数据缺失）。
- 调用点适配：`War3ServerMapTerrain` 用 `PathingData? pathing` + `pathing.Value`（缺失时仍回退 640×640 平地）；`MapSource.Pathing` 改可空；客户端 `Lifecycle` 用 `.Value`。
- 说明：`War3GameplayConfig` 的 struct 化这轮试了两处就退回了——它被 10+ 处 `?? Default`、`?.成员` 当可空类用，且客户端也直接 `??=`，一次改影响面过大；正确顺序是先把那些兜底收敛到 `World.GameplayConfig` 的“永不返回 null”语义，再转 struct（文档已记）。
- 验收：build 0 错误；600 帧 0 异常；class 656 / record 107 / EnableClass 81 / 静态委托 0。

## 第 264 轮：浮动文字样式去类 + 样式哨兵字段

- `War3FloatingTextStyle`（`Src/Configuration`，服务端用）由 `[EnableClass] sealed class` 改 `struct`：显式无参构造初始化 `Color/Alpha/Velocity/Lifetime/FadeStart/Height`，`Read` 语义不变；`FloatingText.Style` 由 `null` 判断改为显式 `HasStyle` 标记（赋值点统一置 true），`Alpha` 按标记走样式淡出/线性淡出。EnableClass 83→82。
- 移除 `Style==null` 哨兵语义：浮字捕获时显式携带 `HasStyle`，换图/换配置后不再依赖引用比较。
- 备注：`Packages/ModelView/Client/GameView/Presentation/FloatingTexts.cs` 仍有一份同名的 `[EnableClass] War3FloatingTextStyle`（用 Godot `Color`），属于客户端重复声明，后续随 `War3FloatingTextStyle` 合并（把 Share 侧改为颜色分量，渲染端转换）。
- 验收：build 0 错误；600 帧 0 异常；class 657 / record 107 / EnableClass 82 / 静态委托 0。

## 第 263 轮：死亡配置数据化 + Scene 组件托管

- `War3DeathConfig` 由 `[EnableClass] sealed class` 改为 `struct`（显式无参构造初始化 `_units/DecayTime/BoneDecayTime`，`Load/FromObjectData/Apply` 语义不变），EnableClass 84→83。
- 新增 `Src/Components/War3DeathRules.cs`（`[ComponentOf(typeof(Scene))]`，字段 `War3DeathConfig? Config` + `War3DeathRulesSystem`）：死亡配置改为 Scene 组件持有。
- `World.DeathConfig` 改为转发属性：get 先读 `War3DeathRules.Config`、再退 `_deathConfigFallback`；set 同时写 fallback 与组件；`AttachScene` 里 `deathRules.Config ??= _deathConfigFallback`，这样 `JassRuntimeHost` 在 `AttachScene` 之前赋值也不会丢。
- `UnitSpawnPrep.AfterSpawn` 适配可空 struct（`config.Value.Apply(unit)`）。
- 验收：build 0 错误；600 帧 0 异常；class 658 / record 107 / EnableClass 83 / 静态委托 0。

## 第 262 轮：剩余 EnableClass 审计 + CircleTemplate 去类

- `FogOfWar.CircleTemplate` 由 `[EnableClass] sealed class` 改为 `struct`：模板本就是纯数组数据，`GetTemplate` 的空判断从 `null` 改为 `Length==0`（`_templates`/`War3FogTemplateCache.Templates` 默认元素直接可用），删除类内 `Read` 外的行为；EnableClass 85→84。
- 剩余 84 个按性质分类（写回文档，作为后续批次依据）：
  - **JASS 句柄（保留/长期豁免）**：`TimerRef/StockEntry/TextTagRef/LightningRef/QuestItemRef/DefeatConditionRef/UbersplatRef/ImageRef/SoundRef/ItemRef/MinimapIconRef/CameraSetupRef/QuestRef/DestructableRef`——身份语义决定必须是引用类型，替换方式只有“整体句柄表实体化”，不在本轮。
  - **原生镜像状态（Pathing/NativeMirror，最大头）**：`CAgent/CLrPath/CMoveReq/CPoPos/CPrCluster/CPrClusterGroup/CBaseMap/CellRecordTable/Record/Pyramid/PyramidCellRecordSource/SearchEngine/SimWorld/PathCursor/MotionHost/TurnIntegrator/NativeRelationClock/NativeRelationEventProducer/NativeAgentSpatialQuery/NativeAgentHandleTable/CPathingFootprint/PathingWorkScheduler/MovementGroup/CLrPathingSys/CLrPathingAcc/CAbilityAttack/CAbilitySleepAlways/CLrPathingAcc` 等——迁移目标是把状态搬进 Scene 组件（`War3PathingState` 模式），逐族进行。
  - **世界/单位/订单执行体（待删继承体系）**：`World/UnitLegacy/Ability/Effect/Weapon/OrderQueue/COrderPoint/COrderPoint2/COrderTarget/PointAttackExecution/TargetAttackExecution/CAbilityMove/GameSession/OrderedDamageMembers/WorldUnitCollection/Trigger/EventReceivers/Sub`。
  - **配置/数据解析（数据化候选）**：`War3GameplayConfig/War3DeathConfig/War3ObjectData/War3TypeData/PathingData/TerrainData/TerrainGrid/MapInfo/War3FloatingTextStyle/War3CombatTooltipStrings/PlacementItemOrder/PlayerState/HarvestMineClock/StartPlan`。
  - **资源/平台适配（IDisposable 生命周期类）**：`MpqArchive/War3ResourceManager/War3ArchiveLease/GameDataSource/CampaignMapJsonContext`。
- 验收：build 0 错误；600 帧 0 异常；class 659 / record 107 / EnableClass 84 / 静态委托 0。

## 第 261 轮：凤凰变蛋/孵化 Effect → Scene 组件

- 新增 `Src/Core/War3Phoenix.cs`：`War3Phoenix` 组件（`Phase` 0=变蛋过渡、1=孵化倒计时；对象库/能力/单位/剩余时间）+ `Ops.BeginTransition/BeginHatch/Step`，复刻两个原 Effect：
  - 过渡：下一个 Step 调 `ability.CompleteEggTransition(unit)`；
  - 孵化：蛋消失/移除/死亡/类型不符即终止，倒计时后 `UnitFactory.ReplaceType` + `Life=MaxLife` + `AttachTo` 重挂被动。
- 两个 Effect（`RuntimePhoenixEggTransitionEffect`、`RuntimePhoenixHatchEffect`）删除，`Action/Func` 两个回调参数随类消失；`TryInterceptNativeDeath`/`CompleteEggTransition` 改 `Ops.BeginTransition/BeginHatch`；世界步进 + 系统。
- **里程碑**：行为型 `Effect` 子类清零。仅剩表现载体：`MissileEffect`（基类）、`SpecialEffect`、`ChainLightningBeamEffect`。
- 验收：build 0 错误；600 帧 0 异常；class 659 / record 107 / EnableClass 88 / 静态委托 0。

## 第 260 轮：骷髅雨 Effect → Scene 组件

- 新增 `Src/Core/War3RainOfChaos.cs`：`War3RainOfChaos` 组件（源/能力/中心/半径/间隔/美术/剩余次数/下一拍时刻/取消位）+ `Ops.Begin/Step/Cancel`，逐行复刻 `RuntimeRainOfChaosEffect`：`Begin` 立即脉冲一次、`NextAt += max(TickSeconds, interval)`、`now+0.000001` 容差、`Sqrt(Rng)` 均匀圆内落点、每次 2s 美术。
- `RuntimeRainOfChaosEffect` 删除；`RuntimeRainOfChaosAbility._activeRain` 改 `EntityRef<War3RainOfChaos>`，`ClearRain` 走 `Ops.Cancel`；世界步进 + 系统。
- 验收：build 0 错误；600 帧 0 异常；class 660 / record 107 / EnableClass 88 / 静态委托 0。

## 第 259 轮：法力燃烧延迟命中 Effect → Scene 组件

- 新增 `Src/Core/War3ManaBurnImpact.cs`：`War3ManaBurnImpact` 组件（源/目标/上限/剩余时间）+ `Ops.Begin/Apply/Step`，复刻 `RuntimeDelayedImpactEffect` 的“延迟到点一次结算”：`Mana-=min(Mana,max)`、Magic 伤害、`FloatingText.ShowManaBurn`；`Begin` 在 `delay<=0` 时立即 `Apply` 并 `Dispose`，避免 Step 二次结算。
- `RuntimeDelayedImpactEffect` 删除；`RuntimeManaBurnAbility.OnEffect` 改 `Ops.Begin(castWorld,source,target,maximum,LaunchDelay)`；世界步进 + 系统。
- 该 Effect 原本是“通用延迟回调”包装，改成具体组件后 `Action<World,UnitLegacy>` 也随类消失。
- 验收：build 0 错误；600 帧 0 异常；class 660 / record 107 / EnableClass 88 / 静态委托 0。

## 第 258 轮：集束火箭 Effect → Scene 组件

- 新增 `Src/Core/War3ClusterRockets.cs`：`War3ClusterRockets` 组件（对象库/能力/中心/半径/旗标/伤害/间隔/上限/建筑系数/时长/双眩晕/Buff/波次计数/取消位）+ `Ops.Begin/Step/Cancel`，逐行复刻 `RuntimeClusterRocketsEffect`（`guard<16` 多波、`MaximumDamage / candidates` 均摊、Magic 伤害、移除旧 `StunBuff` 再挂新、`ObjectDataBuff` 复用）。
- `Action<RuntimeClusterRocketsEffect> completed` 回调删除：`Ops` 完成时直接调 `ability.EffectCompleted(组件)`；`RuntimeClusterRocketsAbility._activeEffect` 改 `EntityRef<War3ClusterRockets>`，`ClearActiveEffect`/`OnCastFinished`/`OnRemove` 走 `Ops.Cancel`。
- 原 Effect 删除；世界步进 + 系统。
- 边界：区域模型 `_areaArt`（`SpecialEffect`）仍由能力持有并在 `ClearActiveEffect` 销毁，属于表现资源句柄而非 OOP 类。
- 验收：build 0 错误；600 帧 0 异常；class 660 / record 107 / EnableClass 88 / 静态委托 0。

## 第 257 轮：地狱火落地 Effect → Scene 组件

- 新增 `Src/Core/War3InfernoImpact.cs`：`War3InfernoImpact` 组件（对象库/能力/中心/半径/目标旗标/伤害/延迟/双眩晕时长/召唤者单位/Buff/美术/`Remaining/Landed/MeteorSpawned/PauseApplied`）+ `Ops.Begin/Prepare/Step`，逐行复刻 `RuntimeInfernoImpactEffect`：隐藏+`InternalPause`、陨石在下落阶段播、`0.5s` 容差、Force 伤害、`BPSE` 复用/刷新、召唤者 `TargetArt` 附加。
- `RuntimeInfernoImpactEffect` 删除；`QueueImpact` 改 `War3InfernoImpactOps.Begin` + `Prepare(unit)`；`Ability.Objects/AllowedTargets` 暴露；世界步进 + 系统。
- 已知边界：`RuntimeAbilityFactory.SpawnSummoned(..., Action<UnitLegacy> initialize, ...)` 仍是工厂级回调（多个召唤技能共用），组件只作为初始化目标，不算类内委托；这条记为工厂 API 的已知例外，待召唤族整体迁移时再收。
- 验收：build 0 错误；600 帧 0 异常；class 660 / record 107 / EnableClass 88 / 静态委托 0。

## 第 256 轮：烈焰风暴 Effect → Scene 组件（最后一类行为 Effect）

- 新增 `Src/Core/War3FlameStrike.cs`：`War3FlameStrike` 组件（对象库/施法者/能力/中心/半径/目标旗标/两阶段伤害与间隔/建筑系数/单波伤害上限/总时长/全伤时长/视觉 Buff/余烬美术/计时）+ `Ops.Begin/Step`，逐行复刻 `RuntimeFlameStrikeEffect`（`Elapsed>Duration+0.5s` 结束、`<=FullDuration+0.5s` 全伤阶段、`guard<16` 多波结算、`MaxPerWave` 上限、建筑 `DataE`、`DamageType.Fire`、`RefreshVisualBuff` 复用/新建、0.33s×10 个余烬）。
- `RuntimeFlameStrikeEffect` 删除；`OnEffect` 改 `War3FlameStrikeOps.Begin(Owner.World,this,point)`；`Ability.Objects`/`EmberArt` 暴露只读属性给 Ops，`War3ObjectData` 入参不再经能力内部字段传递。
- 至此 `: Effect` 子类只剩表现载体：`MissileEffect`（基类）、`SpecialEffect`、`ChainLightningBeamEffect`；行为型 Effect 全部清零（`Collision`/`Volcano`/`BurningOil`/`FlameStrike` 均已组件化）。
- 验收：build 0 错误；600 帧 0 异常；class 660 / record 107 / EnableClass 88 / 静态委托 0。

## 第 255 轮：燃油燃烧区 Effect → Scene 组件

- 新增 `Src/Core/War3BurningOilArea.cs`：组件字段与原 `RuntimeBurningOilArea` 一一对应（含 `Inside/Eligible/Scratch` 三个集合与 `Ability` 轻量类引用）+ `Ops.Begin/Step`，逐行复刻“过期后清场、新进入按 `Illusion/IsBuilding` 因子挂 `Bbof`、已存在走 `EnterBurningOil` 刷新剩余时长”。
- `RuntimeBurningOilArea` 删除；`War3OilLanding_CreateArea` 改 `War3BurningOilAreaOps.Begin(...)`；步进接线 + 系统。
- 说明：`Ability` 本身是轻量类（不是 ET Entity），组件里可直接持引用；这也是最终要删的 `Ability` 继承体系的一部分，迁移路径是“字段进组件 + 逻辑进 Ops”，最后整体删除。
- 验收：build 0 错误；600 帧 0 异常；class 660 / record 107 / EnableClass 88 / 静态委托 0。

## 第 254 轮：不稳定化合物 Collision Effect → Scene 组件

- 新增 `Src/Core/War3UnstableConcoction.cs`：组件字段与原 `Collision` 一一对应 + `War3UnstableConcoctionOps.Begin/Step`，逐行复刻（先打主目标、再按 `SimulationId` 收集溅射、`LimitSplash` 上限均摊、`SpecialArts` 特效、`Restore()` 后 `Death.Die`）。
- 回调删除：`Func matches` → `RuntimeUnstableConcoctionAbility.Matches`（新增 internal 包装）；`Action clearInFlight` → `Ability.ClearInFlight()`；`Func limitSplash` → Ops 内静态方法。
- `Collision` 嵌套 Effect 删除；`OnEffect` 改 `Ops.Begin`；世界步进接线 + `War3UnstableConcoctionSystem`。
- 验收：build 0 错误；600 帧 0 异常；class 660 / record 107 / EnableClass 88 / 静态委托 0。

## 第 253 轮：火山 Effect → Scene 组件（含销毁句柄与导弹回调）

- 新增 `Src/Core/War3Volcano.cs`：`[ComponentOf(typeof(Scene))] War3Volcano`（能力/模板/源单位/中心/伤害/建筑与边缘系数/眩晕时长/参数/波点与乱序索引/计数器/节奏/`JassGameNatives.DestructableRef` 句柄/`SpecialEffect` 渲染）+ `War3VolcanoOps.Begin/Stop/Tick/Impact/Step/Done`，逐行复刻原 `RuntimeVolcanoEffect`（`Age+0.0001f` 阈值、首波立即出一发、`NextShot` 间隔按 `world.Rng`、`Bravo` 的 `Damage` 累积标记、英雄/普通眩晕、`BPSE`、建筑减伤、两段 `War3DamageDestructablesInRange`）。
- `JassGameNatives.CreateVolcanoDestructable` 的 `Action` 闭包换成 `CreateVolcanoDestructableHandle` 返回 `DestructableRef` + `RemoveVolcanoDestructable(参考)`；`World` 暴露两方法；调用方 `War3VolcanoOps.Stop` 用句柄销毁。
- `RuntimeVolcanoMissile` 的 `Action<World> impact` 闭包改成持 `War3Volcano` 引用，命中直接 `Ops.Impact`；`RuntimeVolcanoWavePattern.Create` 去掉两个 `Func` 参数，改收 `World` 用 `world.Rng`。
- `RuntimeVolcanoAbility._volcano` 改 `EntityRef<War3Volcano>`；`Volcano` 返回实体；`OnEffect/OnTick/OnCastFinished` 走 `Ops`。`RuntimeVolcanoEffect` 删除。
- ET 约束：`DestructableRef` 是 `JassGameNatives` 的嵌套类型，字段要写全名 `JassGameNatives.DestructableRef`；`MissileEffect` 的抽象成员（Pos/TravelProgress/ArcOffset/…）必须逐项实现，不能只写 `Step`。
- 剩余 `Effect` 子类仅表现载体：`MissileEffect`（基类）、`SpecialEffect`、`ChainLightningBeamEffect`、`Collision`（ArmyTemplate 的两单位碰撞执行体）。
- 验收：build 0 错误；600 帧 0 异常；class 660 / record 107 / EnableClass 88 / 静态委托 0。

## 第 252 轮：远视揭示 Effect → Scene 组件 + 系统

- 新增 `Src/Core/War3FarSightReveal.cs`：`[ComponentOf(typeof(Scene))] War3FarSightReveal`（`World/Source/Fog/ExpiryTick/Mode/Detected/Removals`）+ `Ops.Begin/Step`；`Begin` 里 `Fog.AddPlayerReveal(source)`，`Step` 保留“先移除后添加”的 `Detected` 维护与 `AddAbilityDetection/RemoveAbilityDetection`、到期 `RemovePlayerReveal`。
- `FarSightRevealEffect` 删除；`RuntimeFarSightBuff.OnBuffAdd` 改 `War3FarSightRevealOps.Begin(...)`；世界步进接线 + `War3FarSightRevealSystem`。
- 该效果是纯计时器 + 集合维护（无回调、无能力耦合），改动面最小，验证了“组件 + Ops + Step 循环”模板对简单 Effect 也适用。
- 验收：build 0 错误；600 帧 0 异常；class 660 / record 107 / EnableClass 88 / 静态委托 0。

## 第 251 轮：黑暗之门开启 + 岩浆分裂计时 Effect → Scene 组件

- `War3DarkPortalOpening`（`Src/Core/War3DarkPortalOpening.cs`）：`World/Ability/Point/StartedTick/Due/Active`；`Ops.Begin/Cancel/Step` 保留 `w.Tick<=_started` 守卫与 `.000001` 容差；到期调 `ability.DeliverSummons(world,point)`（原 `Action<World,Vec2> deliver` 回调参数删除，逻辑回到能力内部方法）。
- `RuntimeDarkPortalAbility._opening` 改 `EntityRef<War3DarkPortalOpening>`；`OnEffect` `Ops.Cancel` + `Ops.Begin`，`OnRemove` `Ops.Cancel`；`Deliver` 改名 `DeliverSummons`（internal）。
- `War3LavaSpawnSplitTimer`（`Src/Core/War3LavaSpawnSplitTimer.cs`）：`World/Ability/Phase/NextTick`；`Ops.Begin/Step` 逐行复刻 `SplitEffect` 的三段相位（`InternalPause`+`PauseTimedLife`+`MovementBatch.Cancel` → 0.5s 等待 → `PendingComplete=true`）、眩晕/睡眠时 `NextTick++` 暂停语义；`FirstPhaseDuration` 改 internal。
- `SplitEffect`、`PortalOpening` 两个嵌套 Effect 删除；世界步进接线。
- 验收：build 0 错误；600 帧 0 异常；class 660 / record 107 / EnableClass 88 / 静态委托 0。

## 第 250 轮：暴风雪 Effect → Scene 组件 + 系统

- 新增 `Src/Core/War3Blizzard.cs`：`[ComponentOf(typeof(Scene))] War3Blizzard`（`World/Ability/Objects/Source/Point/Start/Interval/Radius/Damage/Maximum/Building/Waves/Shards/Art/Targets/Rate/Duration/HeroDuration/DotId/MarkerId/Level/Started/Completed/Stopped`）+ `Ops.Begin/Stop/Tick/Step/Done`。
- `Tick` 原样保留 `visual`/`impact` 双时钟循环（`RuntimeBlizzardAbility.ShardImpactDelay=.9`），`SpawnWave` 弹片、`ApplyWave` 的 `BHbd` DoT + `BHbz` 标记 + 建筑减伤 + `Cold` 伤害全部逐行保留；`Completed` 通过 `ability.SetCompletedWaves` 回写，`CompletedWaves` 行为不变。
- `_activeEffect` 改成 `EntityRef<War3Blizzard>`（`OnCastFinished/OnRemove` → `Ops.Stop(_activeEffect.Entity)`）；`BlizzardWaveEffect` 删除。
- 验收：build 0 错误；600 帧 0 异常；class 660 / record 107 / EnableClass 88 / 静态委托 0。

## 第 249 轮：闪电链 Effect → Scene 组件 + 系统

- 新增 `Src/Core/War3ChainLightning.cs`：`[ComponentOf(typeof(Scene))] War3ChainLightning`（`Caster/Previous/Current/Damage/Decay/Range/JumpsLeft/MissileArt/MissileSpeed/Targets/LightningEffects?/TargetArts?/TargetAttachments?/Snapshot/JumpTimer/NeedsNextTarget/Hit`）+ `Ops.Begin/Tick/Step`，`JumpDelay` 常量保留 0.25s。
- `FindNextTarget` 保留池化写法：`RentEnemiesInRange` + 单次 for 手算“最近、同分保留先遇到（SimulationId 升序）”，过滤 `Hit/Untargetable/NativeSpellTargetRules.Matches(Snapshot)/CanBeTargetedBy`；`ReturnEnemiesInRange` 在 finally。
- `targetStatePredicate:Func<UnitLegacy,bool>` 参数删除，改传 `SpellTargetSnapshot` 值（`ChainLightning.OnEffect` 的 `ToSpellTargetSnapshot()`），判断在 Ops 里做；`ChainLightningEffect` 类删除，`ChainLightningBeamEffect`/`SpellLightningVisuals` 保留（纯表现载体）。
- `ChainLightning.OnEffect` 改 `Ops.Begin(...)`；世界步进接线。
- 验收：build 0 错误；600 帧 0 异常；class 660 / record 107 / EnableClass 88 / 静态委托 0。

## 第 248 轮：治疗波 Effect → Scene 组件 + 系统

- 新增 `Src/Core/War3HealingWave.cs`：`[ComponentOf(typeof(Scene))] War3HealingWave`（`Caster/Previous/Current/Healing/Decay/Range/JumpsLeft/Targets/MissileArt/MissileSpeed/LightningEffects?/TargetArts?/TargetAttachments?/Timer/NeedsNextTarget/Hit`）+ `War3HealingWaveOps.Begin/Tick/Step`。
- `Tick` 逐行复刻：`Timer-=dt` → 需要下一跳时在 `Previous.Pos` 周围 `Range` 内查“未命中且可治疗者”，按 `MaxLife-Life` 降序、`SimulationId` 升序取首；`SpellLightningVisuals.Spawn`（首跳 beam 0，后续 1）；`AbilityMissileEffect` 表现；`Ethereal` 时乘 `GameplayConfig.EtherealHealBonus`；`Heal(amount)` 后 `Healing*=Decay`、`Timer=.25f`、置空当前并等下一跳。
- `CanHealTarget` 的 `Func` 参数不再需要：过滤条件搬进 `Ops.CanHeal`（`Alive && !Removed && Life<MaxLife && CanBeTargetedBy(useHeroSpellRules:true)`）。
- `RuntimeHealingWaveAbility.OnEffect` 改 `Ops.Begin(...)`；`RuntimeHealingWaveEffect` 删除；`War3ServerUnitEcsWorld` 接线。
- 验收：build 0 错误；600 帧 0 异常；class 660 / record 107 / EnableClass 88 / 静态委托 0。

## 第 247 轮：穿刺波 Effect → Scene 组件 + 事件

- 新增 `Src/Core/War3ImpaleWave.cs`：`[ComponentOf(typeof(Scene))] War3ImpaleWave`（几何/节奏/伤害/眩晕参数 + `HitUnits` 去重集合）+ `War3ImpaleWavePulse` 快照结构 + `War3ImpaleWaveOps.Begin/Tick/Step/Done`；`Tick` 保留原 `_elapsed/_next/PulsesCompleted` 循环，脉冲改为 `Publish(War3ImpaleWavePulse)`。
- `War3ImpaleWaveOps.ApplyPulse` 复刻原闭包：`RuntimeSpatialUnitQuery.Around(...).Where(!hit && Alive && !Removed && !Hidden && !MagicImmune && CanBeTargetedBy(...)).OrderBy(SimulationId)`；命中后 `RuntimeImpaleBuff(damage,airTime,duration)` + `BindBuffObjectData/BindObjectData` 兜底 + `Duration+=AirTime` + `Permanent` + `AddAbility`。
- `RuntimeImpaleAbility.OnEffect`：建组件→同步 `Tick(wave,0)` 发首波→仍有脉冲则留在 Scene 组件上，由 `War3ServerUnitEcsWorld` 每步 `Step` 驱动；`AbilityLineMissileEffect` 表现载体保留（`onSweep:null`）。
- `AutoCastSchedulerTick` 原 `world.AddEffect(wave)` 删除；`RuntimeImpaleWaveEffect` 类删除。
- 事件处理器放 Hotfix（`AEvent<Scene, War3ImpaleWavePulse>`），伤害/眩晕逻辑在 Model `Ops.ApplyPulse`——`RuntimeImpaleBuff` 是 internal，Hotfix 不可见，延续“internal 逻辑落 Model”。
- 验收：build 0 错误；600 帧 0 异常；class 660 / record 107 / EnableClass 88 / 静态委托 0。

## 第 246 轮：火焰雨 Effect → Scene 组件 + 系统

- 新增 `Src/Core/War3RainOfFire.cs`：`[ComponentOf(typeof(Scene))] War3RainOfFire`（波次全部参数 + `StartSeconds/Interval/Count/Launched/Completed/Stopped`，`Done` 计算属性）+ `War3RainOfFireOps`：`Begin`（创建组件并把 `Launched=1` 先发第一波）、`Stop`、`Launch`（弹片 `AddSpecialEffect`）、`Impact`（`Publish(War3RainOfFireWaveLanded)`）、`Tick`（原样保留 `launch/impact` 双时钟循环）、`Step(Scene)`。
- 实体类内不能有方法（ET0006），因此 `Launch/Impact/Tick` 全部落在 `Ops` 静态方法；`RuntimeRainOfFireAbility` 的字段改为 `EntityRef<War3RainOfFire> _rain` + `Rain=>_rain.Entity`（组件类型字段必须 `EntityRef`），`CompletedWaves/OnTick/OnCastFinished` 走 `Rain`。
- `ApplyWave`（不经过 Effect 的直接落波）删掉 `RainWaveSpec` 调用，改为直接 `Publish(War3RainOfFireWaveLanded)`；`RainWaveSpec`/`RainEffect` 删除。
- `War3ServerUnitEcsWorld` 接线；`War3RainOfFireSystem` 只声明系统与转发。
- 验收：build 0 错误；600 帧 0 异常；class 660 / record 107 / EnableClass 88 / 静态委托 0。

## 第 245 轮：复活 Effect → Scene 组件 + 系统

- 新增 `Src/Core/War3Reincarnation.cs`：`[ComponentOf(typeof(Scene))] War3Reincarnation`（`World/Unit/DueAt/ReviveLife?/ReviveMana?`）+ `War3ReincarnationOps.Schedule`；`Step(Scene)` 完整复刻原 Effect：`FullyRemoved/World` 校验→`Death.EndRevival`→`ResolveUnitPositionBeforeRevive`→`Flags &= ~Dead`→`BumpUnitVersion`→`ResetDeathState`→按 `ReviveLife?/ReviveMana?` 恢复（`MaxLife/MaxMana` 兜底）→`CancelOrders`→`SuspendDecay(false)`→`PathingEnabled=true`→`ResetPathingMasks`→`RestoreUnitSpatialAfterRevive`→`EventBus.Fire(UnitRevived)`。
- `Packages/Hotfix/Server/War3Server/World/War3ReincarnationSystem.cs` 只声明 `[EntitySystemOf]` 与 `Step` 转发；逻辑在 Model 侧 `War3ReincarnationOps.Step`（因为 `UnitLegacy.FullyRemoved`、`Death.EndRevival` 是 Model 内部可访问、Hotfix 不可见）。
- `RuntimeReincarnationAbility.OnDeath` 改 `War3ReincarnationOps.Schedule(...)`；删除 `RuntimeReincarnationEffect`（Effect 子类，`EffectArts` 不再消费——`VisualModelPath` 只有 `SpecialEffect` 分支被客户端渲染，普通 Effect 子类的该属性本就无人读）。
- `War3ServerUnitEcsWorld` 接线。
- 验收：build 0 错误；600 帧 0 异常；class 660 / record 107 / EnableClass 88 / 静态委托 0。

## 第 244 轮：践踏爆炸 Effect → Scene 组件 + 系统

- 新增 `Src/Core/War3StampedeBlast.cs`：`[ComponentOf(typeof(Scene))] War3StampedeBlast`（`World/Source/Point/Radius/Damage/Remaining/Targets`）+ `War3StampedeBlastOps.Schedule/Apply`；`Apply` 保留“`radius + MaximumCollisionRadiusForQuery` 粗筛 + `radius + unit.CollisionSize` 精判 + `DamageType.Universal`”。
- 新增 `Packages/Hotfix/Server/War3Server/World/War3StampedeBlastSystem.cs`：`Step(Scene)` 倒计时，到期执行并 `Dispose`。
- `RuntimeStampedeMissile.Step`：`new RuntimeStampedeExplosion(...)` + 立即 `Step(world, 帧内余量)` 改为 `War3StampedeBlastOps.Schedule(world, source, point, radius, damage, delay - 帧内余量, targets)`，保留“碰撞发生时刻快照 delay”的原版语义；删除 `RuntimeStampedeExplosion`（Effect 子类）。
- `War3ServerUnitEcsWorld` 接线。
- 冒烟口径修正：把“退出期 `1 resources still in use at exit`（AudioStreamMP3 Human1.mp3）”与异常分开统计；本轮 scripts/异常均为 0。该音频泄漏留待后续轮次单独处理（退出停 BGM）。
- 验收：build 0 错误；600 帧 0 异常；class 660 / record 107 / EnableClass 88 / 静态委托 0。

## 第 243 轮：焚化死亡爆炸 Effect → Scene 组件 + 系统

- 新增 `Src/Core/War3DelayedBlast.cs`：`[ComponentOf(typeof(Scene))] War3DelayedBlast : Entity, IAwake`（`World/DueTick/Position/Caster/RuntimeIncinerateStats Stats/Targets`）+ `War3DelayedBlastOps.Schedule/Apply`；`Apply` 内做 `RuntimeSpatialUnitQuery.Around` 半径伤害（`Math.Max(FullRadius,OuterRadius)`、内外圈两档、`DamageType.Magic`、按 `SimulationId` 排序）。
- 新增 `Packages/Hotfix/Server/War3Server/World/War3DelayedBlastSystem.cs`：`Step(Scene)` 遍历 `server.Components.Values`，`world.Tick >= DueTick` 时执行并 `Dispose`。
- `RuntimeIncinerateAbility.OnDeath`：`new Explosion(...)` 删除，`Delay<=0` 直接 `Apply`，否则 `Schedule`；删除 `Explosion`（Effect 子类）。
- `War3ServerUnitEcsWorld` 接线。
- 验收：build 0 错误；真实开局 600 帧 0 异常（首跑偶发退出期音频资源告警，复跑 0）；class 660 / record 107 / EnableClass 88 / 静态委托 0。

## 第 242 轮：物品显形 Effect → Scene 组件 + 系统

- 新增 `Src/Core/War3ItemReveals.cs`：`[ComponentOf(typeof(Scene))] War3ItemReveal : Entity, IAwake`（`World/Source/Remaining/Detect/List<int> Detected`）+ `War3ItemRevealsOps.Begin(world, scene, source, duration, detect)`（`FogOfWar.AddPlayerReveal` + `scene.AddComponent<War3ItemReveal>()`，同型组件可多实例）。
- 新增 `Packages/Hotfix/Server/War3Server/World/War3ItemRevealsSystem.cs`：`Step(Scene)` 遍历 `server.Components.Values` 取 `War3ItemReveal`，每帧维护 `Detect` 集合（`RuntimeSpatialUnitQuery.Around` + 距离过滤），到期 `RemovePlayerReveal` 并 `Dispose`。
- `RuntimeItemRevealAbility.OnEffect`：不再 `World.AddEffect(new RuntimeItemRevealEffect(...))`，改 `War3ItemRevealsOps.Begin(...)`；删除 `RuntimeItemRevealEffect`（Effect 子类）。
- `War3ServerUnitEcsWorld.Step` 接线 `War3ItemRevealsSystem.Step(server)`。
- 教训：`Entity.Components` 是 `Dictionary<long, Entity>`，取列表要 `.Values`；`Scene` 上没有 `GetComponents<T>()`。
- 验收：build 0 错误；真实开局 600 帧 0 异常（复跑；一次退出期音频资源告警）；class 660 / record 107 / EnableClass 88 / 静态委托 0（Effect 继承豁免，计数持平）。

## 第 241 轮：昼夜时刻覆盖 Effect → 场景组件 + 系统

- 新增 `Src/Core/War3TimeOfDayOverride.cs`（`[ComponentOf(typeof(Scene))]`，`IAwake, IDestroy`）：`World`、`Value`、`Previous`、`Remaining`；同文件 `War3TimeOfDayOverrideOps.Begin(world, scene, value, duration)`（首次记录 `Previous`、写 `world.TimeOfDayOverride`）。
- 新增 `Packages/Hotfix/Server/War3Server/World/War3TimeOfDayOverrideSystem.cs`：`Step(Scene)` 倒计时、到期恢复 `Previous` 并 `Dispose`。
- `RuntimeItemChangeTimeOfDayAbility.OnEffect` 改为 `War3TimeOfDayOverrideOps.Begin`；删除 `RuntimeTimeOfDayOverrideEffect`（Effect 子类）。
- `War3ServerUnitEcsWorld.Step` 接线。
- 验收：build 0 错误；真实开局 600 帧 0 异常（一次退出期 `1 resources still in use at exit` 为音频流告警，复跑 0）；EnableClass 88 / record 107 / 静态委托 0（Effect 子类继承豁免，计数持平）。

## 第 240 轮：树顶哨兵视野锚点 → 组件 + 系统

- 新增 `Src/Units/Components/UnitSentinelSight.cs`（`[ComponentOf(typeof(Unit))]`，`IAwake, IDestroy`）：`Objects`、`OwnerId`、`Position`、`Remaining`、`RevealTimer`、`SightRadius`、`DetectionType`、`AnchorId`、`Revealed`。
- 新增 `Packages/Hotfix/Server/War3Server/Units/UnitSentinelSightSystem.cs`：`Step(Scene)` 遍历 `War3SimUnitComponent.UnitsWithSentinelSight`，做倒计时、锚点单位创建/同步（`UnitFactory.Create(...,"nowl",...)`、`Spawn`）、0.5s 侦测刷新（`StateModType.Detect`）、`ReleaseRevealed`/`DestroyAnchor`；`Destroy` 时从 `UnitsWithSentinelSight` 退订并清理锚点。
- `War3SimUnitComponent` 增加 `UnitsWithSentinelSight` 集合并初始化；`War3ServerUnitEcsWorld.Step` 增加 `UnitSentinelSightSystem.Step(server)`。
- `RuntimeSentinelAbility.OnEffectDestructable` 不再 `World.AddEffect(new RuntimeSentinelSightAnchor(...))`，改为给施法者单位 `AddComponent<UnitSentinelSight>()` 并填字段；删除 `RuntimeSentinelSightAnchor.cs`（原 `Effect` 子类）。
- 验收：build 0 错误；真实开局 600 帧 0 异常；class 660 / record 107 / EnableClass 88 / 静态委托 0（该类原为标记基类子类，不计入 EnableClass，净计数持平）。

## 第 239 轮：拆除未装配的步进门/占位登记死路径

- 证据链：`new OccupancySystem(` 全仓库 0 处；`new StepGate` 0 处；`SearchEngine.Occupancy` 无写入者。即 `PathCursor.Gate` 恒 null、`SearchEngine` 的占位查询分支从未执行。
- 删除 `StepGate`（record）与 `OccupancySystem`（`[EnableClass]`，含 `Register/Relocate/Unregister/Attach/BlockerAt/Footprint` 等约 180 行），保留 `OccupancyRecord`（仍在 `PathCursor`/`PyramidCellRecordSource` 里做类型判定）。
- `PathCursor`：删 `Gate` 字段；`FinePending` 分支去掉 `if (Gate == null)` 外壳保留原 null 分支体；删除无 `LocalRecords` 的 `Gate.CanStep` 步进支；`CorridorScan`/`TryConnectorLanding`/`ExecuteCoarseStep` 的 gate 分支删除，落地直接写 `Host.PosX/Y`。
- `SearchEngine`：删 `Occupancy`/`OccupancyStamp` 字段，`BaseCellBlocked` 去掉 `CellBlocked(...)` 子句（原恒 `false`）。
- `LocalRouteCost`：构造函数去掉 `OccupancySystem` 参数与两处赋值。
- 验收：build 0 错误；真实开局 600 帧 0 异常；class 661→660、EnableClass 89→88、record 108→107、静态委托 0。

## 第 238 轮：清死壳三处（非标记类）+ 剩余 EnableClass 可删面普查

- 删除全仓库零引用的死类：`PositionRead`（`Execution/Integrators.cs`，只包一层 `RlAgent`→关系流读数）、`TaskLinkage`（`Orders/TaskLinkage.cs` 的静态工序，`TaskOwner` 保留）、`PathingTextureDecoder`（`Formats/War3Pathing.cs` 的 TGA 解码，Extract 侧只有注释提到它；实际解码走 `Extract` 的 codegen）。三处均为 `static class`/无标记类，EnableClass 计数不变。
- 普查结论（按"`[EnableClass]` 紧邻类声明"精确关联后）：**已无零引用的标记类**。剩余 89 个全部有真实引用，且集中在 native-mirror 身份对象（`CPrCluster` 2154 行、`CLrPath` 1839 行、`MovementGroup` 1082 行、`SearchEngine`/`PathCursor`/`Pyramid`/`CProximityMap` 系）、带 null 语义的配置/解析类（`PathingData.Parse` 可返 null）、以及 ET 组件之外的单例（`War3ResourceManager` 等）。
- 因此下一批不再"删壳"，改为拆继承/拆单例：优先 `OccupancySystem`（构造点为零、仅被 `SearchEngine.Occupancy` 与 `LocalRouteCost` 引用，可先删字段再删类），随后 `Pyramid`（先拆 `PyramidLevel`/`PyramidCtx` 的宿主）。
- 验收：build 0 错误；真实开局 600 帧 0 异常；class 661、EnableClass 89、record 108、静态委托 0（计数持平，本轮是死代码清理）。

## 第 237 轮：删除 Pathing 侧死壳 AbilityContainer

- `CAbility.cs` 里的 `AbilityContainer`（包一层 `List<CAbility>`，`Add/Contains/Count`）全仓库无写入者——`CUnit.Abilities` 声明后没人 `Add`，唯一读者 `AbilityLookup.FindCore` 只取 `.Items`。直接删类，`CUnit.Abilities` 改 `List<CAbility>`，读者改直读列表。
- 同步补 `CUnit.cs` 的 `ET.StandalonePathing.Abilities` using。
- 这一轮没有硬上 `CLrPathingAcc`（1653 行/109 成员/19 个实例字段）：它不是"调用方很少的世界对象"，A* 引擎的 `_map/_open/_nodes/_blockMemo/_best*` 被上百个内部方法交错读写，静态化必须同时重写 109 个方法签名和内部调用链，硬塞一轮必然出假迁移或行为回归。按目标文档口径记为"下一批判定":先拆 `Pyramid` 与 `SearchEngine` 的宿主，再谈 `CLrPathingAcc`。
- 验收：build 0 错误；真实开局 600 帧 0 异常；class 662→661、EnableClass 90→89、record 108、静态委托 0。

## 第 236 轮：EventBus 静态化 + 订阅表进场景组件

- 新增场景组件 `War3EventBusState`（`Src/Events/War3EventBusState.cs`，`[ComponentOf(typeof(Scene))]`：`Subs`/`Triggers`/`RegistrationSequence`）；`EventBus` 改 `static class`，方法签名全部加 `World` 首参（`HasListeners/On/Register/Fire/FireScoped`），状态经 `world.Scene.GetComponent<War3EventBusState>()` 按需创建。
- `World.Events` 字段删除；61 处 `X.Events.Method(` 批量改写为 `EventBus.Method(X, `（含 `(u).World.Events`、`World?.Events` 等边角，逐个人工校对）。
- `Trigger._bus` 删除（只写不读的死字段）；`War3ServerEventWorld.Attach(EventBus)` 改 `Attach(World)`，`War3ServerStartWorld` 传 `host.World`；Hotfix 的派发点加 `ET.OpenWC3.` 限定。
- `EventBus.Sub` 由 record 改普通类（引用相等语义不变）并标 `[EnableClass]`：EnableClass 净 0（EventBus −1 / Sub +1），record −1。
- 验收：build 0 错误；真实开局 600 帧 0 异常；class 661→662、EnableClass 90、record 109→108、静态委托 0。

## 第 235 轮：CPaWarp 静态化（EnableClass −1）

- `CPaWarp` 从实例类改 `static class` 并摘 `[EnableClass]`：`ConnectorStamp` 改为公开嵌套 readonly record struct；新增 `St(CProximityMap map) => map.World.PathingState`；`Register/Unregister/UpdateStamp/IdAt/TryGetActive/MakeStamp/Fill/HasActiveConnectors` 全部静态化并显式接收 `CProximityMap`。
- 世界级状态搬进 `War3PathingState`：`WarpUnits[256]`、`WarpAbilities[256]`、`WarpStamps`。
- 删除 `CProximityMap._warp`、`AttachWarp`；`CProximityMap` 的转发方法改 `CPaWarp.Xxx(this, ...)`；`World.cs` 的 `PathingMap.AttachWarp(new CPaWarp(...))` 装配行删除。
- 验收：build 0 错误；真实开局 600 帧 0 异常；class 662→661、EnableClass 91→90、record 109、静态委托 0。

## 第 234 轮：CPoSeparate 静态化（EnableClass −1）

- `War3PathingState` 新增分离力世界级字段：`SeparateNearbyUnits/SeparateNearbySeen/SeparateNeighbors/SeparatePhase/SeparateNativePhase/SeparateNativeOrder/SeparateNativeRegistered/SeparateRegistrationCandidates/SeparateRegisteredLastTick/SeparateSuccessfulSubmissions`。
- `CPoSeparate` 从实例类改为 `static class`，摘掉 `[EnableClass]`：所有实例字段删除，读写走 `S(world)=world.PathingState`；`MovementEvent/Tick/TickUnit/ForgetUnit/RandomUnitDirection/Recurrence/ComputeFullOverlapResolution` 全部静态化并显式传 `World`；`World.PoSeparate` 属性、`_poSeparateFallback`、`War3PathingState.PoSeparate` 字段删除，调用点改为 `CPoSeparate.Xxx(this, ...)`；`World.PathingState` 改 internal。
- 行为不变：登记/奇数相位/冷却 7/提交门/递推/实验分支都原样，只换了状态宿主与调用形态。
- 验收：build 0 错误；真实开局 600 帧 0 异常；class 662、EnableClass 92→91、record 109、静态委托 0。

## 第 233 轮：CPoSeparate 逐单位状态进组件

- 新增组件 `UnitRepulse`（`Src/Units/Components/UnitRepulse.cs`，`[ComponentOf(typeof(Unit))]`：`Vec2 Sepv; int Cooldown; int LastLogTick;`），`CPoSeparate` 的 `Dictionary<UnitLegacy, State>` 删除；`TickUnit`/`LogSeparate`/`ForgetUnit` 的状态读写改走 `War3UnitBridge.FindUnit(unit).GetComponent<UnitRepulse>()`（首次按需创建），`ResetSeparate` 只在组件已存在时清零。
- `CPoSeparate` 类本身尚未静态化：世界级登记表/拓邻缓存仍在实例字段里，下一轮搬进 `War3PathingState` 再摘 `[EnableClass]`。
- 验收：build 0 错误；真实开局 600 帧 0 异常；class 662、EnableClass 92、record 109、静态委托 0。

## 第 232 轮：零伤害波次判定数据化

- `RuntimeCarrionSwarmAbility.AppliesOnZeroDamage` 由虚属性改为 `{ get; protected set; }` 数据字段；`RuntimeFrostBreathAbility` 的覆写删除，改为在 `RefreshFrostBreathData()` 里 `AppliesOnZeroDamage=DamagePerSecond>0`。
- 顺带复核：全 Model 的“单覆写虚成员”只剩 `CAbilitySleepAlways` 原生镜像的 `HandleD01bf/d5/d6` 三个（日/夜唤醒事件），暂不动——那是原生镜像分发，改成事件会改变睡眠/creep 唤醒时序。
- 验收：build 0 错误；真实开局 600 帧 0 异常；class 662、EnableClass 92、record 109、静态委托 0。

## 第 231 轮：冲击波薄子类折叠进配置

- 删除 `RuntimeShockwaveAbility` 及 `Ansh`/`Aos2`/`AOsh` 三个注册对应的子类；改为 `new RuntimeCarrionSwarmAbility { LogTagName="shockwave", SharedLifeBudget=true, CarvesGround=true, WaveDamageType=Sonic }`。
- `RuntimeCarrionSwarmAbility` 的 `LogTag`、`UsesSharedLifeDamageBudget` 虚成员替换为 `LogTagName`、`SharedLifeBudget` 数据；`CarveGround(...)` 从子类搬入基类；`RuntimeBreathOfFireAbility`/`RuntimeFrostBreathAbility` 的 LogTag 覆写改为注册时 `LogTagName` 初始化。波次地面事件处理器改按 `{ CarvesGround: true }` 分发。
- 验收：build 0 错误；真实开局 600 帧 0 异常；class 663→662、EnableClass 92、record 109、静态委托 0。

## 第 230 轮：波次伤害类型数据化 + 光环 buff 匹配去虚

- `RuntimeCarrionSwarmAbility.WaveDamageType` 由虚属性改为 `internal set` 数据字段：构造时按“精确类型 = 尸虫群”置 Sonic，`RuntimeShockwaveAbility` 构造置 Sonic，其余子类保持 Magic；删掉 Shockwave 的覆写。
- `AuraAbility.IsBuffCurrent(...)` 虚方法删除；`RefreshExistingBuff` 改走 `War3UnitBridge.IsAuraBuffCurrent(this, buff)`（默认 true，`RuntimeCommandAuraAbility.BuffMatches` 判定伤害/近远程/固定值）。
- 验收：build 0 错误；真实开局 600 帧 0 异常；class 663、EnableClass 92、record 109、静态委托 0。

## 第 229 轮：即时订单校验与波次伤害捕获去虚

- `Ability.CheckImmediateOrder(int)` 虚方法删除；`RuntimeAncestralSpiritAbility` 改为非虚 `AllowsImmediateOrder(...)`；JASS 即时订单路径改走 `War3UnitBridge.AllowsImmediateOrder(ability, orderId)`（默认放行，祖先之灵按尸体搜索判定）。
- `RuntimeCarrionSwarmAbility.CaptureWaveDamage()` 虚方法删除；基类伤害捕获改 `CaptureBaseWaveDamage()`，`RuntimeBreathOfFireAbility` 的覆写改 `CaptureBreathOfFireDamage()`（酒雾增伤闭包保持），统一由 `War3UnitBridge.CaptureWaveDamage(ability)` 分发。
- 验收：build 0 错误；真实开局 600 帧 0 异常；class 663、EnableClass 92、record 109、静态委托 0。

## 第 228 轮：排队订单丢弃钩子并入 War3OrderDropped 事件

- `COrder.OnDroppedFromQueue(UnitLegacy)` 虚方法删除；`BuildOrder` 的覆写改为非虚 `RefundIfNotFounded(...)`（未开工才退款）。
- Hotfix 处理器 `War3OrderDropped_OnDropped` 直接按 `args.Order is BuildOrder` 分发，不再经虚调用。
- 验收：build 0 错误；真实开局 600 帧 0 异常；class 663、EnableClass 92、record 109、静态委托 0。

## 第 227 轮：Buff 自动驱散判定去虚

- `Buff.CanAutoDispelBy(...)` 虚方法删除；判定统一走 `War3UnitBridge.CanAutoDispel(buff, caster)`：默认 `Magic && AutoDispel`，`RuntimeBanishBuff` 改为非虚 `CanAutoDispelByCaster(...)`（对施法者的阵营/共享法书关系查询）。
- 两个调用点（`RuntimeTierThreeUnitAbilities` 的驱散扫描与控制类自动施法）改用桥接函数。
- 顺带核对：单覆写虚成员清单只剩 `CaptureWaveDamage`、`CheckImmediateOrder`、`HandleD01bf/d5/d6`、`IsBuffCurrent`、`OnDroppedFromQueue` 等个位数项。
- 验收：build 0 错误；真实开局 600 帧 0 异常、退出期本轮无资源告警；class 663、EnableClass 92、record 109、静态委托 0。

## 第 226 轮：凤凰死亡拦截与法力支付钩子去虚

- `Ability.TryInterceptNativeDeath()`、`Ability.NativeDeathInterceptionPriority` 虚成员删除；`RuntimePhoenixEggBuff.TryInterceptNativeDeath()` 改非虚；`Death.ResolveLifeDepleted` 不再按优先级遍历全部技能，改为 `War3UnitBridge.FindDeathInterceptor(Owner)` 扫描 PhoenixEggBuff 并调用。
- `Ability.ChargeMana()` 虚方法删除；支付统一走 `War3UnitBridge.ChargeMana(ability)`，默认扣 `ManaCost`，`RuntimeControlMagicAbility` 的覆写改为非虚 `ChargeControlMagicCost()`（按目标动态成本重算）。
- 验收：build 0 错误；真实开局 600 帧 0 运行时异常；退出期仍有 1 resource 音乐告警；class 663、EnableClass 92、record 109、静态委托 0。

## 第 225 轮：饰品球钩子收进 UnitOrb 组件

- 新增组件 `UnitOrb { RuntimeItemOrbAbility Orb }`（挂在 `Unit` 上，`[ComponentOf(typeof(Unit))]`）。
- 删除 `Ability.EnablesWeaponTarget(...)`、`Ability.TryGetAttackMissile(...)` 两个虚方法；`RuntimeItemOrbAbility` 的覆写改为非虚 `EnablesWeaponTargetFor(...)`、`TryGetAttackMissileFor(...)`。
- `UnitLegacy.CanUseWeaponOn`/`TryGetAttackMissile` 不再遍历技能列表调虚方法，改读 `War3UnitBridge.OrbOf(this)`（首次查询扫描并缓存到 `UnitOrb`）；`RemoveAbility` 时 `War3UnitBridge.ClearOrb` 清引用。行为保持“首个合格球优先”。
- 验收：build 0 错误；真实开局 900 帧 0 运行时异常；退出期仍是 `Human1.mp3` 的 1 resource 告警（既有音乐退出泄漏，与本轮无关）；class 663、EnableClass 92、record 109、静态委托 0。

## 第 224 轮：Blink 去掉绑定钩子改实时读数据

- `Ability.OnObjectDataBound()` 虚方法删除（全工程只有 `Blink` 覆写）。
- `Blink.MinimumRange/MaximumRange` 由字段改为属性，实时 `GetLevelFloat("DataA"/"DataB", fallback:0)`，删除绑定/升级/降级三处 `RefreshBlinkData` 覆写；缺数据语义与原来一致（0 → 不拒绝近点/不钳制远点）。
- 验收：build 0 错误；真实开局 900 帧 0 运行时异常；退出期仍是 `Human1.mp3` 的 1 resource 告警（音乐流未随场景释放，独立于本轮改动）；class 663、EnableClass 92、record 109、静态委托 0。

## 第 223 轮：波次地面变形钩子改事件

- 新增事件 `War3WaveGroundSweep { World, Ability, Origin, Direction, FromDistance, ToDistance, TotalDistance }`。
- `RuntimeCarrionSwarmAbility.OnWaveSweepGround(...)` 虚方法删除，扫掠每帧改为 `EventSystem.Publish`；`RuntimeShockwaveAbility` 的覆写改为非虚 `CarveGround(...)`，Hotfix 处理器 `War3WaveGroundSweep_Apply` 按类型分发。
- 与上一轮同一模式：事件同步执行，槽沟仍按“区间中点打坑”生成，帧率无关性保持。
- 验收：build 0 错误；真实开局 900 帧 0 异常（退出期各有 1 resource / 2 ObjectDB 泄漏告警）；class 663、EnableClass 92、record 109、静态委托 0。

## 第 222 轮：波次命中钩子改事件

- 新增事件 `War3WaveUnitHit { World, Ability, Target, ConfiguredDamage, Dealt }`（`Src/Events/War3WaveHitEvents.cs`）。
- `RuntimeCarrionSwarmAbility` 的 `protected virtual void AfterUnitHit(...)` 删除，扫掠命中处改为 `EventSystem.Publish`；火息/霜息的命中后行为从 `override AfterUnitHit` 改成非虚方法 `ApplyFrostBreathOnHit(target)` / `ApplyBurnOnHit(target)`。
- 新增 Hotfix 处理器 `War3WaveUnitHit_Apply`（`Packages/Hotfix/Server/War3Server/War3WaveHitHandlers.cs`）：按技能类型分发到上述方法，保持事件内同步执行顺序。
- 验收：build 0 错误；真实开局 900 帧 0 异常；class 663、EnableClass 92、record 109、静态委托 0。

## 第 221 轮：球体技能去类化（组件 + 事件）

- 新增事件 `War3AbilitiesPreparing { Unit, Source }`（`Src/Events/War3AbilityPreparingEvents.cs`）；`UnitLegacy.NotifyAbilitiesPreparing` 不再遍历 `Abilities.Snapshot()` 调虚方法 `OnOwnerAbilityPreparing`，改为 `EventSystem.Publish`；`Ability.OnOwnerAbilityPreparing` 虚方法删除（唯一重写者就是球体）。
- 删除 `RuntimeSphereAbility`（`GameCore/L3_Simulation/Simulation/Configuration/RuntimeSphereAbility.cs`）：构造函数表 `"Asph"` 改用 `new RuntimeStaticNameAbility("球体", AbilityTargetMode.None)`；消耗/恢复逻辑搬到 `Packages/Hotfix/Server/War3Server/War3SphereHandlers.cs`：
  - `War3AbilitiesPreparing_Sphere`：同 owner + 非替换形态 + `NativeSpellTargetRules.IsMagicalEffect` + 施法校验后，从 `UnitSphereState` 逆序取槽消耗；
  - `War3AttackLaunched_Sphere`（由 `War3AttackLaunched_Models.cs` 迁入统一文件）；
  - `War3SphereRecovery_Step`：在 `War3UnitStepCompleted` 里按 `world.Now` 逐单位恢复槽位。
- 删除球体判断残留：`War3UnitBridge` 直接读 `UnitSphereState.Consumed`（上一轮），本轮 `IsSpriteConsumed` 随类一起消失。
- 验收：build 0 错误；真实开局 1200 帧 0 异常、`[SIM] started`；class 664→663、EnableClass 92、record 109、静态委托 0。

## 第 220 轮：池化与自动施法选择去 World 依赖（残余 SCC 重新分层）

- `Snapshot` 不再依赖 `World.ScratchPoolForQuery`：`War3UnitListPool` 改成静态类（`[StaticField] Stack<List<UnitLegacy>> Free`，Rent/Return 上限 16），`World` 的 `_scratchPool` 字段删除，`Snapshot.Dispose` 直接还静态池——`Snapshot ↔ World` 边消失。
- `UnitAutoCastScheduler` 改成纯数据输入：`AutoCastContext`（Current/Now/CastPoint/CastBackswing/Alive/HasTransport/Paused/Stunned/Sleeping/Channeling/Silenced/DisableAutoCast）+ 返回 `AutoCastDecision{Ability,Target,Point,Preempt}`；`UnitLegacy.StepPrelude` 组装 ctx、构造 `CastOrder` 并自行 `ForceIssue`/`TryPreemptWith`。调度器不再调用 `UnitLegacy` 任何方法/属性。
- `War3UnitBridge.SyncVisualEffects` 直接读 `UnitSphereState.Consumed`，不再调 `RuntimeSphereAbility.IsSpriteConsumed`（该方法已无引用）。
- `Transform.SettlePathingPosition` 不再直接调 `World.OnUnitPositionCommitted`，改为置 `PositionCommitPending/PositionCommitPrevious`，由同 tick 的 `World.FlushSpatialPositions` 统一提交。
- `TerrainGrid.MarkPathingChanged` 直接 `EventSystem.Publish(War3TerrainPathingChanged)`（经 `World.SceneRef.Entity`），`World.NotifyTerrainPathingChanged` 删除。
- 环测量（临时 `CCD001.severity=warning` 全量重建）：每次断掉一环后都会露出同一大 SCC 的另一条最短环（依次 Sphere→Autocast→Transform 位置提交→CollisionSystem/TerrainGrid→…），最终仍报 1 条——这些类同属一个 SCC，单点拆边只会换最短路径。清零需按“位置提交/地形变更/技能 tick 三分”结构性搬移，留待后续轮次。
- 验收：build 0 错误；真实开局 1200 帧 0 异常、`[SIM] started`；退出期偶发 `1 resources still in use at exit`（Godot 退出告警，400 帧 verbose 不复现）。EnableClass 92、record 109、class 664、静态委托 0。

## 第 219 轮：断掉 Archive 环（租约引用计数归租约自己）

- `War3ArchiveLease` 不再持有 `War3ResourceManager`：`Dispose` 改为对 `SharedArchive.References` 做 `Interlocked.Decrement`，归零时自己关 `MpqArchive`/`Stream`；`War3ResourceManager.ReleaseArchive` 删除，`AcquireArchive` 只在 `References>0` 时复用共享条目、`Interlocked.Increment` 计数，`Dispose` 里清 `_archives`。
- 环测量：重建后 CCD001 2 → 1 条。Archive 环消失；新露出的是 `Snapshot.Dispose ↔ World.ReturnUnitList ↔ World.CreateVolcanoDestructable ↔ JassGameNatives ↔ RuntimeRepairAbility ↔ RuntimeSpatialUnitQuery ↔ Snapshot..ctor`（快照/查询池与 Jass 火山、修理函数形成的长链，之前被 Archive 环遮挡）。
- 验收：build 0 错误；真实开局 900 帧 0 异常、`[SIM] started`，本轮未再出现退出期资源告警。

## 第 218 轮：断掉 Meld 环，MeldOrder 独立成顶层类

- `MeldOrder` 从 `RuntimeShadowMeldAbility` 的嵌套类提升为同文件顶层 `internal sealed class`；它不再调用能力：`OnStart/Execute/OnEnd` 全部改成读写 `UnitShadowMeld` 组件（新增 `ManualOrder`、`ManualReturned` 字段），`DisableAutoAttack`/`Invisible` 状态由订单直接增删。
- 能力侧 `_manualOrder` 字段换成 `State().ManualOrder` 访问器；`OnTick` 里 `ManualReturned` 一次性消费并重设 `RetryDue=Now+ActionRetrySeconds`（等价于原 `EndManual→InterruptFade` 的重试计时）。
- 环测量：重建后 CCD001 3 → 2 条，剩 `CPoSeparate ↔ CPrCluster ↔ Transform ↔ World`（位置提交长链，之前被 Meld 环遮挡）与 `War3MapResourceAliases ↔ War3ArchiveLease ↔ War3ResourceManager`。
- 验收：build 0 错误；真实开局 900 帧第一次出现收尾 `1 resources still in use at exit`（Godot 退出告警，非游戏异常），立即复跑第二次 0 异常、`[SIM] started`。

## 第 217 轮：断掉 Locust 环

- `LocustAttackOrder` 不再持 `RuntimeLocustSwarmAgent`：构造时捕获 `owner/casterPos/tetherArea`，束缚判定内联为自身的 `WithinTether`；`LocustReturnOrder` 只捕获 `caster`，到达判定后返回 null，由 `RuntimeLocustSwarmAgent.OnTick` 在 `Returning && Owner.Current==null` 时调 `DeliverReturn`（原 `SourceUsable` 判断改为 `caster.Alive && !caster.Removed`，能力失效仍由 agent tick 里原有分支处理死亡）。
- 重建后 CCD001：4 → 3 条，剩 `MeldOrder ↔ RuntimeShadowMeldAbility`、`MovementRequestDistance ↔ Footprint ↔ TerrainGrid ↔ World ↔ CPrCluster ↔ MovementGroup`（链较长，之前被 Locust 环遮挡）、`War3MapResourceAliases ↔ War3ArchiveLease ↔ War3ResourceManager`。
- 验收：build 0 错误；真实开局 900 帧 0 异常、`[SIM] started`。计数不变（EnableClass 92、record 109、class 664）。

## 第 216 轮：真实 CCD 环测量 + 断掉 MpqArchive 环

- 把 `.editorconfig` 的 CCD001 临时置 warning 全量重建，得到真实环 5 条（此前文档只记了 1 条）：
  1. `GmapPckReader.CreateArchive → MpqArchive..ctor` / `MpqArchive.Open → GmapPckReader.Open`（本轮已断）
  2. `LocustAttackOrder.Execute → RuntimeLocustSwarmAgent.WithinAttackTether` / `RuntimeLocustSwarmAgent.OnTick → LocustAttackOrder..ctor`（另有 Return 变体）
  3. `MeldOrder.OnStart → RuntimeShadowMeldAbility.BeginManual` / `RuntimeShadowMeldAbility.CreateBehavior → MeldOrder..ctor`
  4. `UnitAutoCastScheduler.Advance → UnitLegacy.ForceIssue` / `UnitLegacy.StepPrelude → UnitAutoCastScheduler.Advance`
  5. `War3MapResourceAliases.Load → War3ArchiveLease.Own` / `War3ArchiveLease.Dispose → War3ResourceManager.ReleaseArchive` / `War3ResourceManager.Exists → War3MapResourceAliases.TryResolve`
- 断环 1：把 Godot PCK 读取与 `Open(Stream)` 整体搬进 `MpqArchive`（`ReadGmapFiles`/`Normalize` 私有实现），`GmapPckReader` 只保留 `ReadMapFiles`，`MpqArchive` 不再引用 `GmapPckReader`。重建后 CCD001 剩 4 条。
- 验收：build 0 错误；真实开局 900 帧 0 异常、`[SIM] started`；`[EnableClass]` 92、`record` 109、`class` 664。

## 第 215 轮：技能 tick 按数据裁剪 + 去掉每帧委托

- 采样显示 test.gmap 218 单位每 tick 有 ~614 次 `Ability.OnTick`，其中 `ObjectDataAbility`、`RuntimeMagicImmunityAbility`、`RuntimeInvulnerableAbility` 等被动类完全没有重写 `OnTick`，只是在跑基类的空实现。
- `Ability` 新增数据字段 `FrameTickOverridden`，注册时用 `GetMethod(nameof(OnTick)).DeclaringType != typeof(Ability)` 判定一次；`AbilityContainer.StepBatch.Tick` 对未重写的类只推进冷却（`TickCooldown`），不再虚调用空 `OnTick`。实测每 tick 跳过 ~282 次虚调用（约 46%）。
- 同一处把 `RegistrationBatch` 里的 `Func<Ability,long,bool> _isCurrent` 换成直接调用容器方法，去掉每单位每帧一个委托分配。
- 验收：build 0 错误；真实开局 900 帧 0 异常、日志 `[SIM] started`；`[EnableClass]` 92、`record` 109、`class` 664。

## 第 214 轮：修真实开局崩溃 + 性能采样

- 发现并修复第 208 轮碰撞迁移留下的真实 bug：`World` 构造里把未挂场景的 `War3CollisionState` 隐式转成 `EntityRef`，`EntityRef` 构造要求 `InstanceId != 0`，真实开局时 `World..ctor`（`World.cs:550`）直接抛 `entity is disposed, instanceid == 0!`，服务器世界起不来。
- 修法：删掉 `_collisionFallback`/`CollisionFallbackEntity` 与 attach 时的迁移块；`CollisionSystem.CollisionState(this World)` 改为在场景存在时 `GetComponent ?? AddComponent`，场景未 attach 时返回 null（地图单位都在 attach 之后生成）。`ConfigurePathing` 只重置已挂载组件。
- **验证口径纠正**：此前的 600 帧冒烟只停在选图界面，`test.gmap` 根本没开局；从现在起冒烟必须用 `OPENWC3_AUTOSTART_MAP=/Volumes/Data/Work/WorldEditor/test/map_gmap/test.gmap`（绝对路径，相对路径会被拼到 gmap 目录）并确认日志出现 `[SIM] started`。
- 真实开局 1200 帧、0 异常；性能采样（test.gmap 218 单位、300 个模拟 tick）：单位 Step 218 次/帧、技能 tick ≈ 614 次/帧、无战斗时伤害 0 次。技能 tick 是最大热点，后续批次优先从这里拿数据。
- 计数不变：`[EnableClass]` 92、`record` 109、`class` 664。

## 第 213 轮：死代码清理

- 删除 `SpellProjectile`（`Packages/Model/Server/War3Sim/Src/Skills/SpellProjectile.cs`，全仓 0 处 `new`，是一条带 `Action<UnitLegacy,UnitLegacy>` 回调的旧投射物实现）。
- 删除 `RectRef`（`JassGameNatives.Models.cs`）与唯一使用它的 `RentUnitsInRect`（`JassGameNatives.SpatialEvents.cs`，0 调用点）。
- 验收：build 0 错误；600 帧冒烟 0 异常；`[EnableClass]` 93→92、`class` 664、`record` 109。

## 第 212 轮：单位集合进 Scene 组件

- `War3SimUnitComponent`（`Packages/Model/Server/War3Sim/Src/Units/War3SimUnitComponent.cs`）新增字段 `WorldUnitCollection UnitCollection`，把 `World.Units` 这个带顺序索引的单位集合挂到场景组件上。
- `World` 删除 `public readonly WorldUnitCollection Units` 字段，改为访问器：场景组件在时懒绑定回退实例，attach 前仍用回退；`_unitsFallback` 在构造期创建，`AttachScene` 后自动迁入组件字段。
- 验收：build 0 错误；600 帧冒烟 0 异常；`[EnableClass]` 93、`record` 109、`class` 666。

## 第 211 轮：飘字池进组件 + FloatingText 去 record

- 新增 `[ComponentOf(typeof(Scene))] War3FloatingTextPool`（`Packages/Model/Server/War3Sim/Src/Components/War3FloatingTextPool.cs`），承载伤害/治疗飘字列表；`World.Floats` 改为场景组件优先、attach 前回退，`AttachScene` 迁移回退内容。
- `FloatingText`（`Packages/Model/Server/War3Sim/Src/Core/FloatingText.cs`）从 `sealed record` 改 `struct`（补显式无参 ctor），`World.Step` 的按索引老化改成取出→改→写回的 struct 语义。
- 验收：build 0 错误；600 帧冒烟 0 异常；`record` 110→109、`class` 666（两个新组件）、`[EnableClass]` 93。

## 第 210 轮：时限效果池进 Scene 组件

- 新增 `[ComponentOf(typeof(Scene))] War3EffectPool`（`Packages/Model/Server/War3Sim/Src/Components/War3EffectPool.cs`，字段 `readonly List<Effect> Items`），承载逐帧推进的 `Effect`/`MissileEffect` 池。
- `World` 删除 `public readonly List<Effect> Effects` 字段，改为 `Effects` 访问器（场景组件优先、attach 前回退列表）；`AttachScene` 创建组件并把回退里已产生的效果迁入；`AddEffect`、`Step` 的效果推进循环走同一访问器。
- 验收：build 0 错误；600 帧冒烟 0 异常；`[EnableClass]` 93、`record` 110、`class` 664（Effect 本身仍是抽象行为类，待下一步改定时实体/事件）。

## 第 209 轮：命令上下文 record → struct

- `PlayerCommandContext`（`Packages/Model/Server/War3Sim/GameCore/L4_Composition/Game/Input/PlayerCommandProcessor.cs`）从 `internal sealed record` 改成 `internal struct`：字段 `World`、`EntityRef<War3PlayerSelection> Selection`、`Func<bool> FormationMovementEnabled`、`Action<Vec2> CommandIssued`、`Func<Ability,bool> AbilityAvailable`、`Action<bool> OrderAck`，`ctx.FormationMovementEnabled()` 调用点同步；`GameSession.ConfigureCommands` 用对象初始化器构造，`OrderAck` 属性直接读写字段。
- 保留的 4 个委托是 UI/网络回传通道（客户端选择 UI 与 War3Server 的 OrderAck 消息），不属于 sim 内部逻辑；要转 ET 事件需连同客户端 UI 与服务器消息层一起改，已写进文档待办。
- 验收：build 0 错误；600 帧冒烟 0 异常；`record` 111→110、`class` 664、`[EnableClass]` 93。

## 第 208 轮：CollisionSystem 状态进组件

- `War3CollisionState`（`Packages/Model/Share/War3Sim/Src/Components/War3CollisionState.cs`）改为承载全部碰撞状态：`Terrain`、`_records`、四层 `_*` 列表与 `_*Set`、`_*Cells`、`_emptyCellPool`、`_nextOrder`、`_queryId`、嵌套 `CollisionRecord`（补 `[EnableClass]`）；删除壳字段 `Collision`。
- `CollisionSystem`（`Packages/Model/Server/War3Sim/Src/Core/CollisionSystem.cs`）改为无状态静态类 + `this War3CollisionState` 扩展方法：`AddUnit/RemoveUnit/OnUnitMoved/OnUnitShapeChanged/IntersectsAt/BlockingUnitAt/BlockingUnitAlong/CheckCollisionLayer/FindCollisionInLayer/FindSweptCollision/TryMove/ResolveStuck/ContainsUnit/RegisteredUnits`；新增 `EnsureCells/ResetForTerrain/CollisionState(this World)`；常量移到 `War3CollisionState.MaxCollisionRadius/MinCollisionRadius`；`LegalPositionDiagnostic` 监测委托删除。
- `World`：`Collision` 属性改为 `CollisionState()` 扩展入口 + `EntityRef<War3CollisionState> _collisionFallback`（场景 attach 前的回退），`AttachScene` 把回退里已登记的单位迁移进组件，`ConfigurePathing` 用 `ResetForTerrain` 重建；`World.Collision` 的 16 处调用点统一改成 `CollisionState()`。
- 验收：build 0 错误；600 帧冒烟 0 异常；`[EnableClass]` 93、`record` 111、`class` 664、Unit 组件不变。

- 第 199 轮：尝试把 `Positive`/`SpellStealable` 的 `=>false` 重写批量改为构造函数赋值（34 个类），因多数 Buff 子类是**主构造函数**（`class X(params) : Buff`），插入 ctor 触发 CS8862/CS0506，整批回退（工作树已 `git checkout` 恢复）；随后按“基类链同值”规则再筛，未找到可安全删除的候选。本轮无代码净变更，`EnableClass` 96。结论：`Buff` 子类要数据化标志位，必须先逐个把主构造函数拆成显式 ctor，不能批量脚本化。
- 第 198 轮：删除与基类默认值等价的冗余重写（只处理直接继承 `Buff` 的类）：`Positive/Magic/AutoDispel/SpellStealable => true`、`Physical/TimedLife/ExpirationRunsWhilePaused => false` 共 6 处；`EnableClass` 96 不变，重写点相应减少。
- 第 197 轮：`Buff.TimedLife` / `Buff.ExpirationRunsWhilePaused` 从表达式体虚属性改为可写虚属性（`get => _field; protected set`），5 个 Buff 子类（`RuntimeTimedLifeAbility`、`RuntimeSentryWardBuff`、`RuntimeCycloneBuff`、`RuntimeSleepBuff`/`RuntimeSleepProtectionBuff`、`RuntimeImpaleBuff`、`AbilityDisplayBuff`）的重写改成构造函数赋值，重写点 6→3；`Physical` 因 `RuntimeEnsnareBuff`（主构造参数派生）与主构造类插入 ctor 触发 CS8862/CS0506，整批回退，保留虚属性。
- 第 196 轮：`Buff.Aura` 从 `virtual bool => false` 改为 `public bool Aura { get; protected set; }`，`AuraBuff`（唯一重写者）改在构造函数里 `Aura = true;`，删除该 override；`EnableClass` 96 不变（这是继承体→字段的一步）。
- 第 195 轮：`War3CustomObject` / `War3CustomObjectTable`（`Packages/Model/Share/War3Sim/GameCore/L3_Simulation/Simulation/Configuration/War3CustomObjectData.cs`，对象数据解析产物，`init` 属性 + 列表）从 `[EnableClass] sealed class` 改为 `struct` 并补显式无参构造函数（CS8983），`EnableClass` 98→96；解析与消费点（`Parse` 返回、`Objects` 枚举）零改动。CMoveReq 转 struct 因 `War3PathingState.MoveReq` 的 `??=` 可空契约受阻，已回退。
- 第 194 轮：`BinaryTableSource`（`Packages/Model/Share/War3Sim/Adapters/BinaryTableSource.cs`，静态 `Instance` + 单字段适配器）与 `DictionaryMapFileSource`（同目录，`IMapFileSource` 适配）从 `[EnableClass] sealed class` 改成 `struct`，`EnableClass` 100→98；两处安装点（`War3GameScene/Commands.cs:21-22`、`WorldHostBridge.cs:75-76`）零改动。
- 第 193 轮：新建 `OrderQueueOps`（`static partial class`），先把 `HasPublicStartNotification`（订单类型判定，行为而非数据）从 `OrderQueue` struct 挪出；`OrderQueue` 内保留一层转调。`EnableClass` 仍为 100（本轮不刷计数，`OrderQueue` 整批方法迁移留待专门一轮）。
- 第 192 轮：`CGroup`（无实例成员的分组下发工具，144 行）从 `[EnableClass] public static class` 改成 `public struct`，`EnableClass` 101→100；所有静态调用点（`CGroup.IssueMove(...)` 等）零改动，`World.Movement` 字段类型随之变成空结构体。
- 第 191 轮：`WeaponSystem.DeliverAttack`（约 140 行的命中结算：闪避/伤害包/出伤事件/命中事件/暴击文本/结束后处理）整体迁到 `WeaponSystemOps` 的 `this ref WeaponSystem` 扩展（`WeaponSystem.Ops.Deliver.cs`），`WeaponSystem` 现在是纯数据 struct（0 个实例方法）；唯一的外部调用点 `War3CargoLifecycle_Handlers.cs:189` 加了 `using ET.OpenWC3;`。
- 第 190 轮：`WeaponSystem` 的 `UpdateAttackDisable`/`Clear`/`AddMeleeWeapon`/`AddRangedWeapon`/`SelectWeapon` 迁到 `WeaponSystemOps` 的 `this ref`/`this in` 扩展方法（配合上一轮的 `ApplyTypeTemplateDelta`），`_meleeDisabled` 等三个计数改 `internal` 供扩展写；安装侧调用点（`unit.Weapons.AddMeleeWeapon(...)`）因 `Weapons` 是 `ref` 属性保持零改动。
- 第 189 轮：行为外移第一刀——`WeaponSystem.ApplyTypeTemplateDelta`（含 `FindTypeSlot`）从 `partial struct WeaponSystem` 移到 `static class WeaponSystemOps` 的扩展方法（`this WeaponSystem`），调用点不变；`Ai`/`OrderQueue` 的写操作（`SpawnInitialize`/`PollAcquisition`/`Advance`/`CancelAll`/`CancelPending`/`InterruptCurrentCast`）改走 `AiStorage`/`OrdersStorage` 的 `ref` 取址，修掉「属性返回值上直接调 mutating 方法」丢写的问题。
- 第 188 轮：`UnitLegacy.Ai` 落 `UnitAiState.Data`（复用已存在的 Ai 状态组件，只加 `Ai Data` 字段，原 `IdleTicks/HasOrder/...` 镜像字段保留），`UnitLegacy.Orders` 落 `UnitOrderQueueState.Data`。`AiRaw/OrdersRaw` 提供不创建的读取，`AiStorage` 提供 `ref` 写回，`EnsureAi/EnsureOrders` 懒创建只在绑定/兜底一侧；`AddUnit` 挂两个组件并拷贝兜底。
- 第 187 轮：`UnitLegacy.Weapons`（`WeaponSystem`，`partial struct`）落 `UnitWeaponData.Data`——`ref WeaponSystem` 属性在「组件优先 + 兜底」间切换，`EnsureWeapons` 只对绑定/兜底之一做懒创建（修掉了先写出的 `ref Weapons` 自递归导致的 Stack overflow）；`WeaponSystemRaw` 提供不创建读取，`SetWeapons` 供类型模板换装；`AddUnit` 挂组件并 `BindWeapons` 拷贝。
- 第 186 轮：`UnitLegacy.Path`（`CLrPath` 路径句柄）落 `UnitPathState.Data`——字段改成「组件优先 + 兜底」属性，`BindPath` 在 `AddUnit` 拷贝；`Path` 的读写在单位生命周期内统一走属性，寻路结果不再挂在 `UnitLegacy` 字段上。
- 第 185 轮：`UnitLegacy.Abilities` 落 `UnitAbilityData.Data`——`AbilityContainer`（技能槽 + `List<Ability>`）改由组件持有，`UnitLegacy` 用兜底 + `ref` 属性，`BindAbilities` 在 `AddUnit` 拷贝；`_abilities = new AbilityContainer{Owner=this}` 构造期写入走兜底。
- 第 184 轮：`UnitLegacy.Death` 真正落 `UnitDeathState.Death`——用 181 轮的「兜底结构体 + `ref` 属性」模式：未绑定时读写 `_deathFallback`，`BindDeath` 在 `AddUnit` 一次拷贝；`Death = new Death{Owner=this}` 在构造期照常走属性。第 175 轮的 NRE（`InitializeTypeTransform` 在注册前写 `DeathAnimTime`）被兜底路径解决，autostart 900 帧 0 异常。
- 第 183 轮：`UnitLegacy.Transform`（位置/朝向/空间脏标记/行进停滞窗口）落 `UnitTransform.Data`——组件改成持有 `Transform Data`，保留 `Position`/`Facing` 便捷属性（`Data.Pos`/`Data.SetFacing`）让 Hotfix 调用点零改动；`UnitLegacy` 用兜底结构体 + `ref` 属性，`BindTransform` 一次拷贝。
- 第 182 轮：`UnitLegacy.Health`（`Health` 结构体：生命/伤害事件/护甲减伤入口）落 `UnitHealthData` 组件，沿用 181 轮的 `ref` 兜底模式（未绑定时读 `_healthFallback`，`BindHealth` 一次拷贝）；`War3UnitBridge.AddUnit` 挂组件并绑定。autostart 冒烟 3 次中 1 次退出时出现 Godot 的「1 resources still in use at exit」警告（与改动无关的退出期噪声，另 2 次 0）。
- 第 181 轮：`UnitLegacy.State`（`State` 结构体：眩晕/沉默/隐身/暂停等）落 `UnitStateData` 组件——`UnitLegacy` 的 `ref State` 改成「绑定组件则 `ref` 组件 `Data`，未绑定用兜底结构体」；`War3UnitBridge.AddUnit` 挂组件并 `BindState`（把构造期写入的兜底结构体拷进组件）。这是「注册前写入」缓冲模式的第一个落地样本：`ref` 属性在绑定前后都能用，绑定只做一次拷贝。
- 第 180 轮：随机源落 Scene 组件——新增 `War3SimRandomState`（`Random Rng`、`NativeScriptRandom ScriptRandom`、6 个 `NativeRng`），`World` 的 `readonly` 字段改兜底字段 + 只读属性（get 组件 → 兜底），`AttachScene` 里 `??=` 刷入组件；所有 `world.Rng/SpellBookRng/...` 调用点不变。
- 第 179 轮：`World.PathingWork`（`PathingWorkScheduler` 槽位调度）落 `War3PathingState.Work`——组件加字段，World 改兜底字段 + 双写属性（get 组件→兜底），构造时 `PathingWork = _pathingWorkFallback`；`MovementExecution`/`World.MovementEvents` 的调用点全部走属性。
- 第 178 轮：英雄创建计数不再散在 `World`——新增 `War3HeroCreationCountsState`（Scene 组件，`Dictionary<string,int> Counts`），`World._heroTypeCreationCounts` 改兜底字段，`HeroTypeCreationCounts` 属性按「Scene 组件 → 兜底字典」懒查（`EntityRef` 缓存），三处读写点改走属性。
  - 失败尝试（已 revert）：曾想把 `UnitIdentity` 组件改成持有 `Identity` 结构体（`Data` + 委托属性）。事实：`Identity` 只有 Owner/Name/TypeId/Team/PlayerId/TeamColorIndex/TypeTeamColorIndex/HasCustomTeamColor/UserData/TargetType/Classifications，而组件里的 SimulationId/Alive/Level/IsBuilding/Removed/Illusion/AnimatedDead/HeroSelectionAge/CommandHeroLike 并不属于它，两套数据不能合并。结论：`UnitIdentity` 是「单位身份镜像」，`Identity` 是「能力判定用的分类/目标上下文」，要迁移得先划清字段归属。
- 第 177 轮：`World._fogTerrain` 落 `War3FogState.Terrain`——`War3FogState` 加 `TerrainGrid Terrain` 字段；`World` 字段改 `_fogTerrainFallback`，新增双写属性 `FogTerrain` 与 `EntityRef<War3FogState> _fogStateRef` 懒查找；`AttachScene` 里 `state.Terrain ??= _fogTerrainFallback` 刷入；`EnsureFogTexture` 改读 `FogTerrain`。build 0、600 帧 0、进图 900 帧 0。
- 第 176 轮：`World.GameplayConfig` 落 Scene 组件——新增 `War3GameplayConfigState`（`[ComponentOf(typeof(Scene))]`，`War3GameplayConfig Config`），`World.AttachScene` 里挂组件并写入当前配置；`World.GameplayConfig` getter 先读组件、再读 `_gameplayConfig` 兜底、最后 `ForEdition` 默认，setter 双写；`_gameplayConfigState` 用 `EntityRef<War3GameplayConfigState>` + `SceneRef.Entity.GetComponent<>()` 懒查找。`Death` 迁移仍未做，原因见第 175 轮（注册前 `DeathAnimTime` 写入需要挂起缓冲）。
- 第 175 轮：`Death` 对象挂 Unit Entity——新增 `UnitDeathState`（`[ComponentOf(typeof(Unit))]`，`Death Death`），`War3UnitBridge.AddUnit` 里挂组件并绑定 `UnitLegacy.DeathValue`；死亡生命周期对象可由单位实体直接取到。
  - 失败尝试（已完整 revert）：把 `Death` 直接改成 `Entity` 组件 + `DeathSystem` 扩展方法。两处硬伤：`UnitFactory.InitializeTypeTransform` 在注册前就写 `DeathAnimTime`，组件此时还不存在（`UnitLegacy.Facade.cs:173` NRE）；`UnitLegacy.Death` 字段引用 Entity 触发 ET0111，需要 `EntityRef<Death>` 且 Hotfix 侧要加 `using ET.OpenWC3;` 才能解析扩展方法。结论：死亡这类类要迁移，必须先解决「注册前状态」的挂起队列。
- 第 174 轮：碰撞系统落 Entity——新增 `War3CollisionState`（`[ComponentOf(typeof(Scene))]`，`CollisionSystem Collision`）；`World.Collision` 公开字段改 `_collisionFallback` + 双写属性，`AttachScene` 刷入；`CollisionSystem` 仍按地形网格构建，语义不变。
- 第 173 轮：地形网格落 Entity——新增 `War3TerrainState`（`[ComponentOf(typeof(Scene))]`，`TerrainGrid Terrain`）；`World.Terrain` 由公开字段改为 `_terrainFallback` + 双写属性（getter 优先组件），`AttachScene` 挂载时刷入。`Death` 结构体的「组件+系统」拆分评估后放弃：脚本化改写会打乱成员边界，需人工逐方法迁移，留待专门批次。
- 第 172 轮：守卫计时器落 Entity——新增 `War3GuardTimerState`（`[ComponentOf(typeof(Scene))]`，`NativeRelationClock Clock`）与 Hotfix `War3GuardTimerStateSystem`（`Awake` 建时钟）；`World` 的 `_guardTimerClock` 单例改为 `_guardTimerClockFallback` + 读写 `GuardTimerClock` 双写属性（优先组件），`AttachScene` 挂载时把 fallback 刷进组件，`Step` 改读属性。
- 第 171 轮：`CGroup` 无状态服务类→静态类（免 `[EnableClass]`）：`Src/Core/Pathing/Group/CGroup.cs` 全方法 `static`；删 `World.Movement` 双写属性、`World` 的 `_movement` 字段与构造赋值、`War3PathingState.Movement` 字段；`PlayerCommandProcessor`、`War3ServerPatrolWorld`、`JassGameNatives.Harvest` 共 10 处调用改 `CGroup.*`。`OrderQueue` 组件化尝试因 ET0006/ET0111（500 行实例方法结构体）已 revert，未留残余。
- 第 170 轮：`CRallyPoint`（[EnableClass] 类，每单位一份集结记录）拆掉：数据落 `UnitRallyPoint`（`[ComponentOf(typeof(Unit))]`，字段 Target24/Flags3C/X2C/Y34/HasDescriptor），原 native 分支策略搬进无状态 `RallyPointPolicy` 静态类（TryGetPoint/ReactTargetHidden/ReactTargetOwnerChanged/HandleTargetNotification/SetPoint/SetUnit/SetCapturedWidget 等，全部显式传 record+owner），`UnitLegacy.RallyRecord` 改为按 `War3UnitBridge.FindUnit(this)` 取组件，两个 Hotfix 事件处理器改调策略函数。EnableClass 102→101。build 0、两个冒烟 0 异常。
- 第 169 轮：`War3ArchiveLease` 的进程级静态 `Sync`/`Archives` 字典删除，归档共享缓存改由 `War3ResourceManager` 实例持有（实例字段 `_archiveSync`/`_archives` + `OpenArchiveFile`/`ReleaseArchive`），租约持 manager 引用在 `Dispose` 时回交引用计数；`War3MapResourceAliases` 改用 `War3ArchiveLease.Own`（自己开流、自己关）；`ArchiveKey` 改 record（避免 ET0032）。build 0、两个冒烟 0 异常。
- 第 168 轮：`EventContext` 里的进程级静态 `_nextDamageVersion`（`[StaticField] static long`）去掉，改成实例字段——`HasActiveDamageDispatch` 只在本实例内比较版本，不需要全局唯一。静态字段 179→178。build 0、两个冒烟 0 异常。
- 第 167 轮：把 `World` 的六个寻路单例 `PathingMap`/`CLrPathingSys`/`CLrPathingAcc`/`MoveReq`/`MovementBatch`/`Movement` 一并交给 `War3PathingState` 持有：World 改为“fallback 字段 + 双写属性”（getter 优先 Scene 组件、setter 同时写组件），`AttachScene` 把构造期已建实例刷入组件，`ConfigurePathing` 里的赋值经 setter 自动进组件。build 0 错误、标准冒烟 0 异常、进图冒烟 0 异常。
- 第 166 轮：`World.PoSeparate`（per-world 分离执行对象）改由 `War3PathingState`（`[ComponentOf(typeof(Scene))]`，字段 `CPoSeparate PoSeparate`）持有；World 保留 `_poSeparateFallback`，属性 `PoSeparate => SceneRef.Entity.GetComponent<War3PathingState>()?.PoSeparate ?? _poSeparateFallback`，`AttachScene` 把已建实例挂进组件（同时修正 `AttachScene` 里雾早退导致路径组件不建的问题：路径组件必须在雾判空之前创建）。build 0 错误、标准冒烟 0 异常、进图冒烟 0 异常。
- 第 165 轮：把 autostart 进图当成真实冒烟，并给 ECS 每 tick 入口加只读探针（`OPENWC3_ECSPROBE=1` 时按 tick 统计单位/参战/带订单/中毒/减速/燃烧数量）。**发现事件处理器没生效的根因**：ET 的 `AEvent` 必须在类上标 `[Event(SceneType.War3Server)]` 才会被 `EventSystem.Awake` 注册，只标 `[EnableClass]` 不会注册——第 163 轮的 tick 入口此前因此一直静默不执行；补上 `[Event]` 命名空间放 `ET.Server` 后探针开始出数（t=30..180，units=218，ordered=218/tick，engaged=0）。标准冒烟和进图冒烟均 0 异常。
- 第 164 轮：用 `OPENWC3_AUTOSTART_MAP=<map>` 开发钩子（`UIMapSelectComponentSystem.Awake`，仅 env 触发）真正进入地图做冒烟，发现并修掉三个启动期 NRE：`UnitLegacy` 构造里 `Death = new Death()` 与 `_health = new Health()` 都没设 `Owner`，导致 `MeleeSetup.ClearExcess`→`Death.SetRemoved`、`World.StepCore`→`Health.RequiresTick` 空引用（改为 `new Death { Owner = this }` / `new Health { Owner = this }`）；`Ability.CompleteCast` 传入 `candidates=null` 的 `TryBlockIncomingSpell` 补空集合保护。修复后 autostart 冒烟：208 单位、900 帧、无 C# 异常（仅引擎退出 “1 resources still in use” 提示）。标准 600 帧冒烟同样 0 异常。
- 第 163 轮：**接通 ECS 每 tick 入口**（此前 `War3ServerUnitEcsWorld.Step(scene)` 全仓零调用，所有 `Unit.Step()`/Buff 组件系统在真实流程里从未执行）。新增事件 `ET.OpenWC3.War3SimTickEnded { World World }`；`GameSession.Step` 在 `World.Step()`+`jass.Tick(delta)` 之后发布；Hotfix `War3SimTickEnded_EcsStep : AEvent<Scene, War3SimTickEnded>`（`[EnableClass]`，`async ETTask Run`，ET `AEvent` 必须 ETTask）调用 `War3ServerUnitEcsWorld.Step(scene)`。build 0 错误、headless 600 帧 0 异常。副作用待观察：`Unit.Step()` 里的攻击节奏/反击/索敌此前未跑，现在每 tick 执行。
- 第 162 轮：`World.FogOfWar`（per-world 全局对象）改为挂在 `War3FogState`（`[ComponentOf(typeof(Scene))]`，字段 `FogOfWar Fog`）上；World 里保留 `_fogFallback` 兜底，`FogOfWar` 改成属性，getter 先取本地、再取 `SceneRef.Entity.GetComponent<War3FogState>().Fog`，setter 同步写组件；`AttachScene` 把已有实例刷进组件。新增 Hotfix `War3FogStateSystem` 空 Awake。build 0 错误、headless 600 帧 0 异常；class 657→658、record 110、EnableClass 103。
- 第 160 轮：删 `CProximityMap.CoarseSnapshot.cs`——`CaptureCoarseInput` 是给探针用的“粗搜输入快照”，全仓零调用、返回匿名诊断对象；整个 partial 文件删除，EnableClass 104→103。审计结论一并记录：扫描到的“类型名全仓仅一次”与“所有方法无人调用”不能作为删除依据（`UnitRallySystem` 等是 ET 反射调用的系统；`HarvestTiming` 是仍被引用的静态工具；`CAbilityAttack.Data240/248` 字段在别处使用）。
- 第 159 轮：`NativeSearchQuota` 是“世界共享搜索配额账本”，`PathCursor.Quota` 从未被赋值（全仓无 `Quota =` 写入），因此 `Quota?.Release/TryAcquire/Account` 五个调用点恒为空操作。删除 `NativeSearchQuota` 类型、`Quota` 字段与这些空操作分支（严格行为等价，配额从未启用）；record 112→110。
- 第 158 轮：`MapDoodad`/`MapTerrainDoodad`/`MapItemDropSet`（地图加载 DTO，构造后只读）与 `SoundFadeParams`（字典值快照，改显式构造去字段初始化器）转 record struct。record 115→112。`OrderPointData`（引用计数+`OnZeroReferences` 回调）、`NativeCommandSlotView`（ModelView 有空值判断）保持不变。
- 第 157 轮：`TargetInstallRouter`（Inputs/Result）与 `MoveRouter`（RelationSnapshot/Emitted/Inputs）的 record 转 record struct——均是路由分支的结果快照/输入装配，无 `with`、无引用相等依赖；`Emitted` 的 `init` 属性与元组返回保持。record 119→115。
- 第 156 轮：删除未接线的原生读档子系统 `GameCore/L1_Adapter/Formats/SaveGame/`（29 个文件：`War3NativeSavedGameReader`、`War3NativeLoadEnvelope`、`War3NativeGameStore`、`War3NativeJassVmState`、`War3NativeObjectPassState`、`War3NativeTimerQueries` 等整条解析链）。全仓无外部引用、构建与冒烟均通过。record 264→119、EnableClass 109→104、class 662→657。
- 第 155 轮：`FogOfWar` 的可见/探索写入改走组件存储——`SetVisibleAndExplored`、`MarkVisibleIndex` 经 `EntityRef<War3FogBitmap>` 写 `War3FogBitmap.Visible/Explored/Black`（位图归属组件，`FogOfWar` 只是写入者）；无组件路径回退旧字段。教训：ET0001 系统必须在 Hotfix，Model 不能直接调用 Hotfix 扩展方法，因此本轮把“数据访问”放 Model、系统仅做 Awake，行为迁移需通过 `[EntitySystemOf]` 调度而不是直调。
- 第 154 轮：`FogOfWar` 的 `_explored/_black/_visible` 位图由新组件 `War3FogBitmap`（Scene，Hotfix Awake）托管：`UpdateCore` 开头 `AdoptBitmap()` 把位图引用挂到组件并带 `Width/Height`，`FogOfWar` 仍以字段访问（热路径不改）。新增 1 组件 + 1 系统。
- 第 153 轮：`FogOfWar` 的遮挡缓存（`_occluderLevels/_occluderKnown/_occluderVersion`）迁入新组件 `War3FogOccluderCache`（Scene 组件 + Hotfix Awake）；`UpdateCore` 与 `SelfOccludesAtIndex` 走组件，取不到时退回本地数组。新增 1 组件 + 1 系统。
- 第 152 轮：`FogOfWar` 的圆模板缓存（`_templates`/`_largeTemplate`/`_largeRadius`）与揭示占位缓冲 `_occ` 迁入新组件 `War3FogTemplateCache`（`[ComponentOf(typeof(Scene))]`，Hotfix `[EntitySystemOf]` Awake，`Packages/Hotfix/Server/War3Unit/Fog/War3FogTemplateCacheSystem.cs`）；`FogOfWar` 增加 `World` 引用（`World.ConfigurePathing` 传入），`EnsureTemplateCache()` 惰性取/建组件，取不到时退回本地缓存。`FogOfWar.CircleTemplate` 改 public 供组件持有。
- 第 151 轮：删除 `SaveGame/War3NativeTimerQueue.cs`（原生读档计时器队列：`record War3NativeTimerQueue` + `Clock/Timer/Request` 三个 EnableClass，全仓零引用、无装配点）。记录 record 265→264、EnableClass 112→109。
- 第 150 轮：`MpqEntry`（MPQ 条目 DTO）与 `MapHeader`（HM3W 头）从 class 转 struct；`MpqEntry` 补显式无参构造以保留 `FileName=""` 初始化。EnableClass 113→112，class 664→662。
- 第 149 轮：删除全仓无引用的 `LobbyConfiguration` record；`LobbySlotConfiguration` record→readonly struct（显式字段+构造，保留默认 `AiDifficulty`）。record 267→265。
- 第 148 轮：`MapPlayerInfo` 转 struct（`MapInfoParser` 索引回写；`War3ServerStartWorld.StartPoint` 用 `MapPlayerInfo?`+`is {}` 保默认席位；`MapLobbySettings` 的 `?.` 改 `Select((int?)…).FirstOrDefault() ??`；`JassGameNatives` 删 `== null` 判断；`War3GameScene.Lifecycle.SimStartMap` 用 `MapPlayerInfo?`）。EnableClass 114→113。
- 第 147 轮：`MapForceInfo` 转 struct（`MapInfoParser` 的 `foreach` 改成索引回写；`JassGameNatives` 用 `Cast<MapForceInfo?>().FirstOrDefault()` 保住“找不到=null”语义；`MapLobbySettings` 同步）。EnableClass 114→113。
- 第 146 轮：**静态委托清零**——删除最后一个 `[StaticField] static Func<UnitLegacy,int,bool>`：`FogOfWar.DetectedByPlayerHook`（全仓无安装点，恒为 null，`?.Invoke==false` 分支永远不成立）。试转 `MapPlayerInfo`/`MapForceInfo` 为 struct 均因 nullable 语义（`??`/`==null`/`foreach` 改成员）失败并回滚。`[StaticField]` 194→193，静态 `Action/Func` 0。
- 第 145 轮：删除 `UnitBrain` 的全局可变轨迹表 `Traces`（`List<Trace>` 只增不清、全仓无读取）与 `Trace` record、`Reset()`；删除死代码 `Entropy` 回退熵源之外的无效尝试（`Entropy` 仍被 `FootprintExecution:312` 的 `?? Entropy.Next()` 使用，保留）。record 268→267，`[StaticField]` 195→194。
- 第 144 轮：`MovementExecution` 的静态已访问格戳 `s_visitedStamps/s_visitedStampWidth/s_visitedStampHeight/s_nextVisitedId` 搬进新组件 `War3PathVisitStamps : Entity, IAwake`（Scene 组件，Hotfix Awake），`MarkVisitedProgressCell`/`EnsureInitialized` 改按世界取组件；scene 缺失时退回每单 `HashSet`。`[StaticField]` 197→195。
- 第 143 轮：`PlayerHarvestOrder` 的全局静态 `WispTreeClaims`（跨世界树权属）搬进新组件 `War3HarvestClaims : Entity, IAwake`（Scene 组件，Hotfix Awake），4 处访问改走 `WispClaims(_owner)`；删除 `MovementExecution` 的 4 个只写不读静态诊断计数（`RouteHoldAppliedCount` 等）。`[StaticField]` 202→199。
- 第 142 轮：`TerrainDeformationTrigger` 的全局静态 `_pending`（`Dictionary<TerrainGrid,List<AutoDeformation>>`，跨世界泄漏）搬进新组件 `War3TerrainDeformations : Entity, IAwake`（`[ComponentOf(typeof(Scene))]`，Hotfix 系统里初始化），`AutoDeformation` record→struct，删除 `PendingWorldCount` 诊断属性。`[StaticField]` 206→202。
- 第 141 轮：删除 `War3EcsQueries` 静态委托缝（7 个 `[StaticField]` 自定义 delegate 字段 + `TryGet*` 包装）——全仓无任何安装点，JASS 原生函数实际一直走 fallback；`JassGameNatives.Units.cs`/`.Heroes.cs` 的 11 处 `TryGet*` 分支删除，直接读 `UnitLegacy`。修正此前“静态委托已清零”的口径：grep 只统计了 `Action<`/`Func<`，漏掉自定义 delegate 字段。
- 第 140 轮：`AbilityContainer` 改 `struct`（`Owner` + 构造里 `_snapshot=Empty`），`OnSpawn` 改 `SpawnInitialize` 由 `UnitLegacy.OnSpawn` 显式调用；`Ability.AttachedContainer` 改 `AbilityContainer?`，身份比较从 `ReferenceEquals` 改为比较其 `Owner`；`Abilities != null`/`Abilities?.` 调用点改为 `HasAllocatedStorage` 或显式判空。**删除 `Component` 基类**（`Src/Components/Component.cs`，含 `AttachOptional`），`UnitLegacy._allComponents` 移除——War3Sim 已无 `Component` 子类。EnableClass 116→115。
- 第 139 轮：`OrderQueue` 改 `struct`（`Owner` + 显式构造），`UnitLegacy.Orders` 改 `ref` 属性（`EnsureOrders` 返回 `ref`），`HasOrders` 取代 `_orders != null`；`OnRemove` 重写删除，移除路径改为显式 `CancelAll()`。`COrder` 的队列绑定从存队列副本改为存 `UnitLegacy`（`_ownerQueueUnit`），`NotifyTargetChanged` 经 `Owner.Orders` ref 调用，避免结构体副本丢状态；`RuntimeWanderAbility` 去掉缓存的队列副本，Hotfix 订单处理器改 `ref` 局部。`Component` 子类 2→1。
- 第 138 轮：`State` 改 `struct`（`Owner` + 显式构造），`UnitLegacy.State` 改 `ref` 属性并移出 `_allComponents`；状态计数表 `_counts` 保持惰性创建。`Component` 子类 4→2。
- 第 137 轮：`Health`（6 个 partial 文件）改 `struct`，`Owner` + 显式构造初始化 `_evasionSources`；`OnTick` 改 `TickHealth`（由 `UnitLegacy.Step` 显式调用），`UnitLegacy.Health` 改 `ref` 属性并移出 `_allComponents`。`Component` 子类 4→3。
- 第 136 轮：`Transform` 改 `struct`（`Owner` + `Transform(Vec2)` 构造保留），`UnitLegacy.Transform` 改 `ref` 属性并移出 `_allComponents`。`Pos` 的 dirty 标记、朝向、march 进度都走引用语义，无拷贝。`Component` 子类 5→4。
- 第 135 轮：`Death` 改 `struct`（`Owner` + 显式构造），`UnitLegacy.Death` 改 `ref` 属性并移出 `_allComponents`；`War3DeathPump`、`War3DeathStateResetRequest` 载荷 `Death` → `UnitLegacy`。`Component` 子类 6→5。
- 第 134 轮：`Ai` 改 `struct`（自带 `Owner`，`OnSpawn` 改 `SpawnInitialize`，由 `EnsureAi`/`OnSpawn` 显式调用），`UnitLegacy.Ai` 改 `ref` 属性并新增 `HasAi`；`AiOrNull` 改 `Ai?`；`War3AiCallForHelp` 事件载荷 `Ai` → `UnitLegacy`。`UnitLegacy.Step` 里对 `Ai.OnTick` 的空调用（基类空实现）删除。`Component` 子类 7→6。
- 第 133 轮：`State` 的两个静态委托钩子 `SpatialVisibilityChanged`/`LifeStateChanged`（`[StaticField] static Action<UnitLegacy>`）换成 ET 事件 `War3UnitSpatialVisibilityChanged`/`War3UnitLifeStateChanged`；`World` 构造里的装配赋值删除，hotfix 新增两个 `AEvent` handler（`World.RefreshUnitSpatialVisibility`/`OnUnitLifeStateChanged` 改 public）。`static Action<UnitLegacy>` 清零。
- 第 132 轮：`Identity` 改 `struct`（自带 `Owner`，保留字段式事件 `UiClassificationMembershipChanged`），`UnitLegacy.Identity` 改 `ref` 属性；`Identity` 移出 `_allComponents` 生命周期数组（原本没有任何生命周期重写）。`Component` 子类 6→5。
- 第 131 轮：`WeaponSystem` 改 `struct`（去 `Component` 基类，`Owner` 字段+显式构造，`Weapons` 列表构造时分配），`UnitLegacy.Weapons` 改 `ref` 属性直通 `_weapons`；`War3WeaponDeliverAttack` 事件载荷由 `System: WeaponSystem` 改为 `Unit: UnitLegacy`（handler 改 `args.Unit?.Weapons.DeliverAttack`），解除事件对组件类型的依赖。`Component` 子类 6→5。
- 第 130 轮：`Stats` 改 `struct` + 显式无参构造（把字段初始化器搬进构造），`UnitLegacy.Stats` 用 `ref` 属性直通 `UnitStatsHolder.Stats`（未注册时用 `_pendingStats` 缓存，`AddUnit` 时整值拷贝进 holder）。记录也清零了（record 270→269），`Stats` 只剩“结构体数据 + 方法”形态；玩法读写在 `ref` 引用下保持共享语义。
- 第 129 轮：`Stats` 改 `sealed partial record`（去掉 `[EnableClass]` 与 Component 继承，方法保留）。EnableClass 117→116、record 269→270。结论：record 允许方法、且不被 ET0032 检查，是“带方法的数据类”的临时容器；要让 record 也清零，必须先做调用面重构（`unit.Stats` 属性 → `EntityRef`/桥接方法）。
- 第 128 轮（受阻，已回滚）：把 `Stats` 升级为 `Entity` + 方法拆到 `UnitStatsOps` 扩展的完整尝试被 `ET0111` 挡住——`UnitLegacy` 是普通类，属性/字段类型不能是 `Entity`（`Stats`）。可行路径只剩两条：`EntityRef<Stats>`（调用点全改）或把取用收口成桥接方法 `War3UnitBridge.GetStats(unit)`（属性删掉）。本轮无净变更。
- 第 127 轮：`Stats` 脱离 `Component` 基类，改为 `[EnableClass]` 普通数据类（自带 `Owner` 字段），`Component` 子类从 7 → 6。行为方法保留在类内没问题（非 Entity 不受 ET0006 限制）；下一步是把方法拆成扩展方法后才能升级成 Entity。
- 第 126 轮：G4 第一刀——`Stats` 数据搬进组件 `UnitStatsHolder`（`[ComponentOf(typeof(Unit))]`，持有 `Stats` 实例），`UnitLegacy.Stats` 改为经 `War3UnitBridge.FindUnit(...).GetComponent<UnitStatsHolder>()` 取；构造期写入用 `_pendingStats` 缓存、`AddUnit` 时把同一实例挂进 holder；`Stats` 从 `_allComponents` 与 `Component` 驱动列表移除。
- 试过把 `Stats` 直接改成 `Entity`（`UnitStats`）失败：ET0006「实体类不能在类内部声明方法」——它带 `AddNonStack/RemoveNonStack/AddValue/RemoveValue/RollEvasion/ApplyItemBonus` 等方法。下一刀是把这些方法拆成静态系统/扩展方法，再升级 holder 内的 `Stats`。
- 第 124 轮：`RuntimeLocustSwarmAbility._lastSpawnedUnits` → 复用已有 `UnitLocustSwarm.LastSpawned`；`RuntimeLavaMonsterAbility._lastCreatedUnits` → 新组件 `UnitLavaMonster.LastCreated`。`RuntimeSentinelSightAnchor` 属 `Effect`（单次效果对象），列表按效果持有，不动。
- 第 123 轮：`RuntimeElementalFuryAbility._elements` → `UnitElementalFury.Elements`；`RuntimeMirrorImageAbility._lastCreatedImages` → `UnitMirrorImages.LastCreated`。
- 第 122 轮：`RuntimePocketFactoryAbility._children/_returning` → 组件 `UnitPocketFactory { Children, Returning }`（口袋工厂召唤物归属与回撤集合）。
- 事故记录：误把仓库里已有的 `UnitBurningOil.cs`（真正的组件定义）当成待建文件覆盖后删除，靠 `git status` 发现是 tracked 文件并用 `git checkout` 恢复；教训——新建组件前先 `git ls-files`/grep 同名类。
- 第 121 轮：`UnitLegacy` 最后 7 个简单状态字段全部搬进组件 `UnitStateFlags`（Untargetable/RescueConfigured/SpawnStarted/RemovalStarted/AutoAttackDefault/CanFleeDefault/AcquisitionRangeDefault）；`UnitLegacy*.cs` 里已无 `bool/int/float/... _field` 形态的普通状态字段。
- 第 120 轮：`UnitLegacy` 的 `_addedUnitTypes/_removedUnitTypes/_sharedVisionPlayers/AllianceVisionMask`（Jass 单位类型扩展、共享视野、替代图标位掩码）→ 组件 `UnitTypeModifiers`；`UnitLegacy` 与 `UnitLegacy.FogVision` 的读写全走转发属性。
- 第 119 轮：`RuntimeBigBadVoodooAbility._rangeMembers` → `UnitVoodooField.RangeMembers`。
- 探路失败记录：尝试把 `CastOrder` 的前摇/通道字段搬进 `[ComponentOf(typeof(CastOrder))]` 组件，编译证明 `COrder : CAgentWar3` 不是 ET `Entity`（无 `AddComponent/GetComponent`），订单根本无法挂组件——订单即实体必须先把 `COrder` 这层 native 镜像改成 Entity 子类，属于 G4 大动作，先不碰。
- 第 118 轮：`RuntimeHideAbility` 的 `Active/_suppressed` → 组件 `UnitHideState { Active, Suppressed }`；删掉从未被构造的死订单 `HideOrder`（含 `Action<bool>`/`Func<bool>` 回调）。
- 第 117 轮：订单回调委托清零——`MeldOrder(Action<COrder>,Action,Func<UnitLegacy,bool>)` 改为无参订单，OnStart/OnEnd 内 `unit.GetAbility<RuntimeShadowMeldAbility>()` 查表调用（`BeginManual/EndManual` 提为 internal）；`LocustAttackOrder` 的 `Func<UnitLegacy,bool> withinTether` 改为持 `RuntimeLocustSwarmAgent` 直调 `WithinAttackTether`；`LocustReturnOrder` 的 `Action deliverReturn` 改为 `agent.DeliverReturn()`。
- 第 116 轮：`RuntimeMassTeleportAbility`（`_destination/_remaining/_destinationLocked`）→ `UnitMassTeleport`；`RuntimePossessionAbility`（`_target/_remaining/_targetInvulnerable/_targetMagicImmune/_targetStunned`）→ `UnitPossession`（属性改名为 CastTarget/CastRemaining/AppliedInvulnerable/AppliedMagicImmune/AppliedStunned，避免与物编配置属性 `TargetInvulnerable/TargetMagicImmune` 重名）。
- 第 115 轮：`RuntimeBigBadVoodooAbility`（`_remaining/_scanRemaining/_refreshRemaining`）→ `UnitVoodooField`；`RuntimeEarthquakeAbility`（`_point/_remaining/_tickRemaining`）→ `UnitEarthquakeChannel`。通道计时改由组件持有，逻辑不变。
- 第 114 轮：`RuntimeShadowMeldAbility` 的 7 个状态字段（`_melded/_lastPosition/_wasDay/_wasBusy/_retryDue/_fadeDue/_manualSuppressed`）→ 组件 `UnitShadowMeld`；逻辑零改动（属性 get/set 转发组件，懒建）。
- 第 113 轮：静态委托字段清零——`SkillRegistry` 的 `static readonly Dictionary<string,Func<Ability>> Map`（21 条工厂）换成 `CreateByCode(string)` switch 表达式；`MpqArchive.OpenFactory`（Share→Server 装配缝）删除，`MpqArchive.Open` 直接调 `GmapPckReader.Open`（同一 ET.Model 程序集），`WorldHostBridge` 里的 `??=` 装配行一并删除。`grep -E "static (Action|Func)<"` 为 0。
- 第 112 轮：`RuntimeManaFlareAbility._reactionReadyAt` → `UnitManaFlare.ReactionReadyAt`；`RuntimeAttributeModSkillAbility._appliedAgility/_appliedIntelligence/_appliedStrength` → `UnitAttributeMods`（Agility/Intelligence/Strength 三字段，Apply 时按组件旧值算增量）。
- 第 112 轮：`RuntimeManaFlareAbility._reactionReadyAt` → `UnitManaFlare.ReactionReadyAt`；`RuntimeAttributeModSkillAbility._appliedAgility/_appliedIntelligence/_appliedStrength` → `UnitAttributeMods`（Agility/Intelligence/Strength 三字段，Apply 时按组件旧值算增量）。
- 第 111 轮：两个能力实例状态搬进组件：`RuntimeChemicalRageAbility._rageLocks` → `UnitChemicalRage.Locks`；`RuntimeDeathSpawnAbility._spawned` → `UnitDeathSpawned.Done`（OnTick 里 Ensure 一次，保证组件存在）。
- 第 110 轮：`RuntimeDemolishAbility._procAttempts` 搬进组件 `UnitDemolishProc`（PRD 尝试计数）。另发现：Pathing 里把 `record` 改成 `class` 会触发 ET0032（分析器只认 `ClassDeclarationSyntax`），这类 `record` 本身就是“绕分析器的空壳”，改回 class 必须补 `[EnableClass]`，净指标反而更差；因此 record 清零要连同语义一起搬（Entity/组件/静态数据），不能只换关键字。
- 第 109 轮：最后 9 处 `ModifyOutgoingDamage`（Bash/Cleave/Feedback/Demolish/PoisonArrow/BlackArrow/FlamingArrow/Incinerate/LavaSplit）迁完；删除 `Ability.ModifyOutgoingDamage` 两个虚方法、`IsAttackDamageStatModifier`、`WeaponSystem` 的 fallback 直调与 `War3UnitBridge` 的 stat-modifier 循环——出伤链路 100% 走 `War3OutgoingAbilityDamage` 事件。
- 第 108 轮：再迁 5 处出伤重写（Wind Walk/Item Illusion/Cloud of Fog/Drunken Haze 的 Buff 类 + Drunken Brawler 能力）→ `ApplyOutgoingDamage`，Hotfix 分派补齐 10 类；确认一个规律：`ModifyOutgoingDamage` 的重写大多挂在 `Buff` 子类上（Buff 也是 Ability，随能力表遍历），迁事件时必须按 Buff 类型匹配。
- 第 107 轮：5 个 `ModifyOutgoingDamage` 重写（Battle Roar/Command Aura/Inner Fire/Silence/Soul Burn，实际定义在各自的 **Buff** 类上）改名为 `ApplyOutgoingDamage` 并进 Hotfix `War3OutgoingDamage_Abilities` 分派；`WeaponSystem` 的逐能力出伤事件已覆盖。踩坑：重命名脚本按方法名全文件替换，实际命中的是两个类文件里的 Buff 类，Hotfix 里误写成 Ability 类型导致 CS1061；用元数据扫描确认类型后修正。
- 第 106 轮：新增按能力逐个发布的出伤事件 `War3OutgoingAbilityDamage { Ability, Target, DamageCallbackBox }`；`WeaponSystem` 的出伤循环改为“按能力发布→回写 `d`”（无场景时回退直接虚调用），`CriticalStrike` 删除两个 `ModifyOutgoingDamage` 重写、逻辑进 Hotfix `War3OutgoingDamage_Critical`（暴击判定 + 目标重载的 ForcePunch 段）。逐能力发布顺序与旧循环一致，后续重写可逐个删掉。
- 第 105 轮：致命一击的伪随机计数 `_procAttempts` 搬进组件 `UnitCriticalStrike`（`ProcAttempts`），`TryRoll`/命中重置/失败递增改读写组件；`ModifyOutgoingDamage` 的两处重写仍在（伤害包是 by-ref 结构，事件化需要可变载体，单独排期）。class 650→651。
- 第 104 轮：删除 `Ability.OnAttackHit`（两个重载）与 `Health.DamageEvents` 里的命中派发循环；删除 `Ability.OnAttackLaunched` 与 `CAbilityAttack` 的派发循环；球体消耗改 `War3AttackLaunched_Sphere`（调 `RuntimeSphereAbility.ConsumeSphere()`），粉碎（Awar）改 `War3AttackLaunched_Pulverize`（调 `RuntimePulverizeAbility.TryLaunchPulverize`）。
- 第 103 轮：`Ability.OnAttackHit` 重写清零。吃树 `RuntimeGrabTreeBuff` 的攻击次数搬进组件 `UnitGrabTree`（首次播种 MaximumAttacks），命中段进 Hotfix `War3AttackHit_GrabTree`；炎魔分裂的命中计数进 Hotfix `War3AttackHit_LavaSplit`，能力只保留 `RequiredHits` 与 `StartSplit()`。class 649→650。
- 第 102 轮：吸血鬼球（`VampiricOrb`）与吸血光环 buff（`VampiricAuraBuff`）的命中段删除重写，进 Hotfix `War3AttackHit_VampiricOrb` / `War3AttackHit_VampiricAura`（近战/反应抑制/机械/敌对/魔免/幻象开关/致命截断判定保留，NativeMultiply + NativeSoftFloat 计算不变）。`OnAttackHit` 重写剩 2（GrabTree、LavaSpawnSplit）。
- 第 101 轮：附魔球（ItemOrb）命中段删除两个重写，进 Hotfix `War3AttackHit_ItemOrb`（按 `RuntimeItemOrbAbility.Select` 选中的球、非幻象、攻击且无攻击上下文才应用）；重击（Bash）命中段删除重写，`_bashPending/_bashRanged` 搬进组件 `UnitBashPending`，进 Hotfix `War3AttackHit_Bash` 调 `BeforeAttackDamage`。class 648→649；`OnAttackHit` 重写剩 4（GrabTree/LavaSpawnSplit/VampiricOrb/CampaignAndAuraSkills）。
- 第 100 轮：分裂攻击的命中段从 `RuntimeCleavingAttackAbility.OnAttackHit` 搬进 Hotfix `War3AttackHit_Cleaving`（读 `UnitCleaveProc.Pending`、清标记后调能力的 `ApplyCleaveHit`），`OnAttackHit` 重写数降到 7 个（GrabTree/LavaSpawnSplit/ItemOrb×2/Bash/VampiricOrb/CampaignAndAuraSkills）。
- 第 99 轮：炎魔分裂的 `RuntimeLavaSpawnSplit` 实例状态（attached/paused/pendingComplete/eligibleTarget/HitCount/剩余代数/splitting）搬进组件 `UnitLavaSplit`（`GenerationsLeft`，OnSpawn 播种代数）；能力改用组件属性，`SplitEffect` 读同一组件。class 647→648。
- 第 98 轮：高射炮/烈焰冲击（Aflk/Afsh）删除 `RuntimeFlakCannonAbility`，命中行为搬进 Hotfix `War3AttackHit_FlakCannon`（三圈半径/伤害、只对非副手攻击、无视生命状态的目标校验、按 SimulationId 排序结算），构造表改注册 `RuntimePassiveFallbackAbility`。class 648→647。
- 第 97 轮：毒箭的命中行为从 `RuntimePoisonAttackAbility.OnAttackHit`（两个重写）搬进 Hotfix `War3AttackHit_Poison`；`War3AttackHit` 新增 `HasAttackContext`（发布点用 `DamageData.AttackContext != null` 填充，避免 Hotfix 访问 internal 字段），处理器按 item-orb 排除与上下文条件过滤后调 `ApplyPoisonHit`。
- 第 96 轮：蝗虫群吸血累加从 `RuntimeLocustSwarmAgent.OnAttackHit` 重写搬进 Hotfix `War3AttackHit_LocustSwarm`（按 `RuntimeLocustSwarmAgent` 类型匹配，读 `HealingFactor`，写 `UnitLocustSwarm.StoredHealing`，保留 NativeSoftFloat/NativeMultiply 运算）。
- 第 95 轮：掠夺（Asal）的命中行为从 `RuntimePillageAbility.OnAttackHit` 重写搬进 Hotfix `War3AttackHit_Pillage`（读 `War3AttackHit`）；两个资源余数 `_goldRemainder/_lumberRemainder` 搬进组件 `UnitPillageRemainder`，能力类只剩 `UnitData(typeId)` 取数。class 647→648。
- 第 94 轮：新增事件 `War3AttackHit`（攻击者/目标/实际伤害/`DamageData`），在 `Health.DamageEvents.NotifyDamageSource` 与旧 `OnAttackHit` 虚方法同点发布；腐蚀吐息的命中行为从 `RuntimeCorrosiveBreathAbility.OnAttackHit` 重写搬进 Hotfix 处理器 `War3AttackHit_CorrosiveBreath`（Acor 校验、建筑/敌对判定、旧 buff 移除、`BindBuffObjectData`/`BindObjectData` 绑定、时长重设），能力类只保留数据与 `BuffData` 取数。
- 第 93 轮：分裂攻击的命中挂起标记 `_pendingCleave` 搬进组件 `UnitCleaveProc`（`[ComponentOf(typeof(Unit))]`，`Pending`），`ModifyOutgoingDamage` 写、`OnAttackHit` 读并清零。class 646→647。
- 第 92 轮：蝗虫群代理的吸血累计 `StoredHealing` 从能力实例字段搬进组件 `UnitLocustSwarm`（`[ComponentOf(typeof(Unit))]`），属性读写组件，攻击命中累加/返回投递逻辑不变。class 645→646。
- 第 91 轮：`RuntimePulverizeAbility` 的 PRD 失败计数 `_procAttempts` 搬进组件 `UnitPulverizeProc`（`[ComponentOf(typeof(Unit))]`，字段 `Attempts`），能力 `ProcAttempts`/掷骰分支改读写组件。class 644→645。
- 第 90 轮：`RuntimeLightningAttackAbility` 删除，攻击绑定的闪电光束逻辑搬进 Hotfix 处理器 `War3AttackLaunched_LightningBeam`（复用事件 `War3AttackLaunched`），死亡/移除清理搬进 `War3UnitFullyRemoved_LightningBeam`；构造表 `Alit` 改注册新通用 `RuntimePassiveFallbackAbility`（不覆盖 Name，保持物编名称）。class 644 不变。
- 第 89 轮：新增事件 `War3AttackLaunched`（攻击者/目标/武器/掷伤害），`CAbilityAttack` 发射时发布；`RuntimeBarrageAbility` 删除，弹幕逻辑整体搬进 Hotfix 事件处理器 `War3AttackLaunched_Barrage`，构造表 `Aroc` 改注册 `RuntimeStaticNameAbility("弹幕攻击", None)`。class 645→644。
- 第 88 轮：`RuntimeDrainAbility` 的引导状态（目标/双视觉 buff/奖励 buff/光束/剩余时长/间隔计时）整体进组件 `UnitDrainChannel`（`[ComponentOf(typeof(Unit))]`），能力只保留配置派生数值。class 644→645（新组件）。
- 第 87 轮：`RuntimeSphereAbility` 的球体消耗状态（`HashSet<int> _consumed`、恢复计时）搬进组件 `UnitSphereState`（`[ComponentOf(typeof(Unit))]`），能力读写组件、`IsSpriteConsumed` 也改读组件。class 643→644（新组件）。
- 第 86 轮：`UnitAutoCastScheduler.Advance` 去掉 `Action<CastOrder> forceIssue`，直接 `unit.ForceIssue(order)`；雷电攻击的光束句柄从能力实例字段搬进组件 `UnitAttackBeam`（`[ComponentOf(typeof(Unit))]`，`War3UnitBridge.Find` 取/加组件），`RuntimeLightningAttackAbility` 的创建/清理均读写组件。func 465→464，class 642→643（新组件）。
- 第 85 轮：删除零调用方的 native 镜像死代码 `NativeCombatTargetInstallation`（13 个必需委托）与 `CUnit.AbilityNotification` + `NativeAgentReferences.AbilityNotifications`（2 个委托），class 643→642、record 271→269；`TransportPickupArbitration.Admit` 的 `Action<int> evict` 改为回填 `List<int> evicted` 由调用方处理。func 479→465。

- 第 70–74 轮：删视觉特效/冷却/Buff/技能数值四类子实体，改组件 + 列表；`AbilityTargetNotificationServices` → struct。
- 第 75–80 轮：删死 record（ClusterView、CantPathMotionState）与死字段 `RlAgent.Owner`；货仓乘客并组件；3 个服务 record → struct；`UnitAttackExecution` 子实体 → 组件并删静态捕获字段。
- 第 81 轮：单位注册表（SimulationId → Unit/UnitLegacy）从静态字典移入 `War3SimUnitComponent`。
- 第 82 轮：删 6 个无赋值死委托（进场观察者、诊断日志回调）。
- 第 83 轮：内联构造注入委托（CPaWarp 传送源、CPoSeparate 随机方向、NativeAttackTimers 投递）。
- 第 84 轮：`ItemTargetDeliveryOrder` 6 个 Func 回调内联为直接调用。

## 验证方式（固定）

- 构建：`cd Launcher && dotnet build Launcher.csproj`（全量，勿用 `-p:BuildProjectReferences=false`）。
- 冒烟：`"/Applications/Godot_mono.app/Contents/MacOS/Godot" --headless --path Launcher --quit-after 600 "res://test/map_gmap/test.gmap"`，`Exception|ERROR` 计数为 0。
- 行为探针：临时 env 开关 + `War3SimWorldStarted`/`World.StepCore` 钩子，跑完即删。

## G4 设计：`Component` 基类层（执行前规划）
`Src/Components/Component.cs` 是自研基类（`[EnableClass] abstract class Component { public UnitLegacy Owner; virtual OnTick/OnSpawn/OnRemove }`），9 个子类，全部挂在 `UnitLegacy._allComponents` 上由 legay 驱动。它们不是 ET `Entity/Component`，是“巨型类 + 继承虚方法”的最后据点。按 Owner 依赖量排序：

| 类 | 行数 | `Owner.` 引用 | 迁移判断 |
|---|---|---|---|
| `AbilityContainer` | 92+4 partials | 0（partial 内有） | 先做：几乎纯数据 + 查表，最大风险在 `Batch`/`AttachedContainer` 反指 |
| `Stats` | 178 | 1 | 纯数据（无 OnTick/OnSpawn/OnRemove），但 `UnitLegacy` 构造期就写字段，需解决“实体尚未注册”的句柄问题 |
| `WeaponSystem` | 161 | 21 | 中；武器列表+选择逻辑，可拆“数据组件 + 选择系统” |
| `Health` | 243+5 partials | 23 | 中高；伤害管线与 Owner 强耦合，partial 多 |
| `Death` | 288 | 46 | 高 |
| `Ai` | 272 | 47 | 高 |
| `Transform` | 491 | 30 | 高；含空间索引/接触泵 |
| `OrderQueue` | 462 | 19 | 最高；订单执行语义全在这里，且 `COrder` 本身不是 Entity |
| `State` | 161 | 待测 | 中 |

迁移顺序建议：`Stats`（纯数据，先解决句柄）→ `AbilityContainer` → `WeaponSystem` → `State` → `Health` → `Death`/`Ai` → `OrderQueue`/`Transform`。
统一模式：组件类改 `[ComponentOf(typeof(Unit))]`；`UnitLegacy` 暴露 `UnitXxx` 转发属性（懒建 + 本地缓存，兼容“构造期未注册”）；`[EntitySystemOf]`/`IUpdate` 承载每帧推进；跨单位通知走 `EventSystem.Publish`；`_allComponents` 驱动列表逐个缩短直到删除 `Component` 基类本身。
风险：1) 构造期字段写入（`Stats`/`Health`）需要 pending-cache 或把配置延后到 `UnitAdded`；2) `Owner` 反指在 ET 里要换成 `SimulationId`+`War3UnitBridge.Find`；3) 生命周期 `OnSpawn/OnRemove` 需要与 ET 的 `Awake/Destroy` 对齐，避免双重初始化。

## 第 207 轮：Tokens 数据壳转 readonly struct + COrderPoint 家族核查

- `RuntimeConfigCache.Tokens` 由 `sealed class : IReadOnlyList<string>` 改 `readonly struct`，删 `[EnableClass]`；它只包 `string[]`、无身份语义，字典键依赖引用相等（数组引用）不变。
- `COrderPoint` 家族核查结论：`COrderPoint` 被 `MovementExecution`（约 1400 行的移动执行体）继承，`COrderPoint2` 由 `NativePatrolInitialization.CreateCycle` 产出、经 `Orders.Issue` 入队并被 `p.Point54` 等读取，二者都是**可变、按引用身份使用**的对象，不能直接转 struct/组件；要迁移必须先拆掉 `MovementExecution : COrderPoint` 的继承（把 COrderPoint 数据字段搬进 MovementExecution 或组件），列入 G4 后续批次。
- build 0 错误；600 帧冒烟 0 异常；`[EnableClass]` 94→93。

## 第 206 轮：两个比较器转 readonly struct

- `NativeRelationClock.TimerPriorityComparer`（`IComparer<(float,uint)>`）与 `War3CustomObjectData.FieldKeyComparer`（`IEqualityComparer<War3ObjectFieldKey>`）由 `sealed class` 改 `readonly struct`，删除两处 `[EnableClass]` 标记——两者无状态，不需要类语义。
- build 0 错误；`[EnableClass]` 94（−2）。

## 第 205 轮：迷雾覆盖缓存组件化

- 新增 `[ComponentOf(typeof(Unit))] UnitFogCoverage`（`Src/Units/Components/UnitFogCoverage.cs`）：持 `Owner` 与 `FogOfWar.CircleCoverage`，字段 `internal`（`CircleCoverage` 本身 internal）。
- `UnitLegacy` 删除 `_fogCoverageOwner`/`_fogCoverage` 两个字段，改 `public EntityRef<UnitFogCoverage> FogCoverage`；`GetFogCoverage(owner)` 走 `War3UnitBridge.GetOrAddFogCoverage`，owner 变化时换新 Coverage。
- build 0 错误；600 帧冒烟 0 异常；`[ComponentOf(typeof(Unit))]` 组件 81；`[EnableClass]` 96（未变化）。

## 第 204 轮：主构造函数 Buff 转显式 ctor（续）

- 逐个转显式 ctor 并用构建验证：`RuntimeChemicalRageBuff`、`RuntimeDoomBuff`、`RuntimeManaFlareBuff`、`RuntimeEnsnareBuff`、`RuntimeMetamorphosisBuff`、`RuntimeCommandAuraBuff`、`RuntimeSanctuaryBuff`、`MilitiaLifetime`、`RuntimeSoulGemPrison`、`RuntimeSleepBuff`/`RuntimeVenomSpearBuff`/`RuntimeCarrionBeetleBuff` 的 `Magic=>false` 一并改 ctor 赋值。
- 修 `RuntimeDoomBuff` 参数与既有 `_summonPlayer/_summonTeam` 字段撞名（新增 `_summonPlayerOverride/_summonTeamOverride` 存参，`OnBuffAdd` 用 override 兜底）；`RuntimeSanctuaryBuff._healing/_delay` 去 readonly（`_delay` 在 OnTick 里递减）。
- 修 `conv` 脚本两处：基类无参时写 `: base()`、声明尾部 `{` 不重复。
- 剩余 9 处重写为动态表达式（`Magic=>alternateMode`、`Positive=>damageFactor>=0` 等），按设计保留。
- build 0 错误；600 帧冒烟 0 异常；EnableClass 96；静态委托 0。

## 第 203 轮：Magic/Physical 背衬 + 常量判据

- `Buff.Magic`/`Buff.Physical` 增加 `_magic`/`_physical` 背衬字段。
- 18 处常量 `MagIC/Physical/... => false/true` 改为 ctor 赋值并删重写（Avatar/Stun 手改；其余为显式 ctor 类）。
- 另有 8 个主构造函数类（ChemicalRage/CommandAura/Doom/Ensnare/ItemActiveAbilities/ManaFlare/Metamorphosis/Militia/Sleep/VenomSpear/CarrionBeetle）本轮尝试失败（添加无参 ctor 触发 CS8862；二次脚本产生语法破坏），已整批 `git checkout` 回退，留待按 201/202 的显式 ctor 流程处理。
- 剩余此类重写 22 处；build 0；600 帧冒烟 0 异常；EnableClass 96。

## 第 202 轮：标志位改 ctor 数据化

- 11 个 Buff 子类把 `Positive/SpellStealable/TimedLife/ExpirationRunsWhilePaused => x` 改成 ctor 内 `_positive/_spellStealable/TimedLife/ExpirationRunsWhilePaused=x` 赋值并删重写（含 `AvatarBuff`、`SlowBuff`、`StunBuff` 之外的 Sleep/CarrionBeetle/Impale/FreezingBreath/IllusionModifier 等）。
- 8 个无显式 ctor 的类补 `public XxxBuff() { _positive=false; }` / `protected ...()`（Volcano/Tornado/StunTemplate/LightningShield/Immolation/Blizzard 基类）。
- `RuntimeCargoCrashBuff` 主构造函数改为显式 ctor + `: base(...)`，保留参数字段。
- 剩余 `Positive/SpellStealable/TimedLife/ExpirationRunsWhilePaused` 重写 10 处（多为 `Magic=>false`/`Physical=>true` 这类需要额外背衬字段的，下轮处理）。
- build 0 错误；600 帧冒烟 0 异常；`EnableClass` 96、静态委托 0。

## 第 201 轮：Buff 主构造函数拆分

- 19 个 `[Positive/SpellStealable] => false` 的 Buff 子类从主构造函数改成显式 ctor：字段 + ctor 赋值，标志位改 `_positive=false` / `_spellStealable=false`（`Buff.SpellStealable` 增加 `_spellStealable` 背衬）。
- 保留原声明前缀与基类列表（含 `IMovementSpeedLimits` 等接口），修掉 3 处引用参数字段的属性初始化器（`DamagePerSecond`/`RepairAllowed`/`_reduction` 等移入 ctor）。
- build 0 错误；600 帧冒烟 0 异常；`EnableClass` 96、`record` 111、静态委托 0。
- 教训：批量正则拆分必须只替换参数段、保留 `public sealed`/`sealed`/接口基列表；主构造函数的参数字段被属性初始化器引用时必须一并搬进 ctor。

## 200 轮验收（第 200 轮）

- 构建：`dotnet build Launcher.csproj` 0 错误。
- 冒烟：标准 600 帧 0 异常；`OPENWC3_AUTOSTART_MAP=test.gmap` 900 帧 0 异常。
- 计数：`[EnableClass]` **96**、`record` **111**、`class` 667、War3Sim 内 `interface` **10**、静态 `Action/Func` 字段 **0**、`ComponentOf(typeof(Unit))` 组件文件 80。
- 已达到：静态委托字段 0；UnitLegacy 数据面全部转为组件（无裸字段）；WeaponSystem/Ai/OrderQueue/Abilities/Path/Transform/Health/State 等改为组件；`CGroup` 等无状态工具类改为 struct；`WeaponSystem` 纯数据化、命中结算进 `WeaponSystemOps`。
- 未达到终态：`EnableClass` 96（Buff/Ability/Effect/COrder/NativeMirror 等）、`record` 111、Ports 保留、`Ability`/`COrder`/`UnitLegacy` 继承体系仍在、`.editorconfig` 的 CCD001 抑制段未清。
- 结论：目标**未完成**，保持 active；下一阶段先从主构造函数 Buff 子类拆显式 ctor 开始做标志位数据化。
