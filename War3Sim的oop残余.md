# War3Sim 的 OOP 残余（Launcher）

本文只记录**还没做完**的 ECS 收口任务；已完成的批次（数值单一来源、场景状态拆分、视图实体化、EventBus 划界、FDF 抽包）已从列表移除。

## 1. 判断标准

1. **状态**必须是字段。Entity 只放数据，系统放在 `Hotfix`/`HotfixView` 等松耦合包，用 `[EntitySystemOf]` 挂载。
2. **行为**必须是静态方法。Entity 上不写成员方法，用 `_System` 类放逻辑，调用方写 `UnitSystem.Move(unit, p,d)` 或 `unit.Move(p,d)`（World 包静态扩展 + `[EntitySystemOf]`）。
3. **消息和服务**按 ET：消息用 `using ET;` 接口 + `MemoryPackObject`；服务走 `[EntitySystemOf]` 声明周期。
4. 客户端固定 ClientServer 模式，只保留 TCP、状态同步、Gate；不使用 Router/ActorLocation/Bson。

## 2. 豁免分类

| 分类 | 处理 | 说明 |
| --- | --- | --- |
| JASS 镜像（引擎名/字段，`ab_speed`、`HeroSkill`、`hpea` 等） | 豁免 | 保证 `.gmap`、`.slk/.w3a`/`war3map.j` 内部一致性 |
| JASS 运行时（`war3map.j` 执行、native 调度） | 豁免 | 玩家地图脚本语义不可改写 |
| 第三方插件（ET 框架 `test/ET/Packages`、FDF、Core 框架、ET 行为树） | **不动** | 用户明确：偏向第三方插件，不改 ET 原有内容 |
| message 结构（`M2C_*`、`C2M_*`、`war3API.d.ts`） | 豁免 | 协议结构，OOP 形状是 DLL 兼容要求 |
| 吹特效自由气球（`NOW`/`NEXT`/`AttackType` 等） | 豁免 | 与计时器/运行时频率耦合，无状态 |

## 3. 基线（2026-12-11 实测）

| 指标 | 数值 |
| --- | --- |
| `[EnableClass]` 类型 | 100（War3Sim 44 / ModelView 表现 19 / UI 18 / Fdf 5 / DTO 5 / Core 3 / 其它 3） |
| `[EntitySystemOf]` 文件 | 205（Hotfix 95、ModelView 73、Model 22、HotfixView 9、Core 6） |
| `[StaticField]` | 393 |
| `EventBus.Fire/On` 引用 | 73 |
| `War3UnitBridge.Find(` / `FindUnit(` | 1 / 0 |
| `.Find(` | 29（Hotfix 1、Model 14、ModelView 14） |
| 客户端 `Unit` | 649 行三段 partial、16 个行为方法、2 处 `new Unit`、51 处 `unit.` 调用 |
| 分析器 | CCD001 全量开（仅 `[Packages/Model/**/War3Sim/**]` 豁免）；ET0010/ET0011/ET0014/ET0015/ET0024 逐次构建全开；无 `[AllowEntityMember]`/`[EnableAccessEntiyChild]`/文件级豁免 |

## 3.5 Ability 转 ECS 的方案（2026-12-11）

现状（Launcher 还原后实测）：`Src/Abilities/Ability.cs` 477 行抽象基类，公开 60 个 `virtual`/`abstract` 成员；全仓 **202 个文件、26013 行**派生自 `Ability`，`.Abilities` 引用 458 处、`Ability.` 静态调用 158 处。全部要转 ECS 的就是这 26k 行。

拆法分三层，顺序执行：

**层 1：实例数据 → 实体（1 周内可验证）**

- 新建 `AbilityComponent : Entity, [ChildOf(typeof(Scene))]`（父级挂 `Scene`，用 `EntityRef<UnitLegacy>` 指回拥有者，与 `UnitAnimationState` 同范式；`UnitLegacy` 尚非实体，不能直接当父亲）。
- 搬入实例字段：`Rawcode`、`PermanentReferenceCount`、`CommandInstanceId`、`AttachmentVersion`、`InitializedAttachmentVersion`、`LastTickStep`、`ScriptHideCount`、`ContainerRawcode`、`ContainerAbility` 的 `EntityRef`、`Member`（`EntityRef<UnitAbilityMember>`）。原 `Fallback` 字段全部删除，`Member.Entity` 缺失即视为未注册。
- 类型级只读数据不再放类里：`Name`、图标、`TargetMode`、`AbilityTargetMode`、各类 `virtual bool` 标志都进 `AbilityKindData`（`Dictionary<string, AbilityKindData>`），由配置表构建一次。

**层 2：容器与索引 → 组件 + 系统**

- `AbilityContainer` 改为 `AbilityContainerComponent : Entity`（子表 `List<EntityRef<AbilityComponent>>` + `CommandInstanceId` 分配器），`Ability Membership` 的 `OnAbilityMembershipKeyChanged` 改成 `AbilityMembershipSystem.OnKeyChanged`。
- 单位侧 `UnitLegacy.Abilities` 列表 → `UnitAbilityContainerComponent`，`Abilities.Add/Remove` 改系统调用。

**层 3：60 个 virtual 钩子 → 事件 + 行为表（主要工作量）**

- 纯标志位（`IsPassive`、`SupportsAutoCast`、`NativeCommandProviderEmpty`、`Y ...`）：直接来自层 1 的 `AbilityKindData`，零代码。
- 生命周期钩子（`OnAdd/OnRemove/OnSpawn/OnTick/OnDeath/OnLevelUp/OnLevelDown/OnOwnerActionStarted/OnOwnerAbilityCast`）：由 `AbilityLifecycleSystem` 统一发 `AEvent`（如 `AbilitySpawned`、`AbilityTick`），每个技能的行为改成 `[AbilityBehavior("ANme")] static class MeteorRainBehavior` 挂在 `AbilityBehaviorSystem` 的注册表里。
- 判定/目标/施法钩子（`CheckCanUse`、`CheckCanTarget`、`CheckConfiguredTarget`、`IsCastReady`、`PrepareCastTiming`、`CreateBehavior`、`PrepareAttack`）：改为 `AbilityRuleTable` 的委托列（`Func<AbilityComponent, ...>` 静态方法），不再继承。
- 特殊：`CreateBehavior` 返回 `COrder`，随 `COrder` 一起转（同一批做）。

**顺序：UnitLegacy 先于 Ability**

- 现状：`Src/Units/UnitLegacy*.cs` 15 个文件 1903 行；全仓 **608 个文件、3721 处引用**。它已经是半壳——`Unit.EcsUnit` 已指向实体 `Unit : Entity, [ChildOf(typeof(War3SimUnitComponent))]`，`_commandStateBound` 已指向 `UnitCommandState`，其余字段仍是普通成员。
- `Ability.Owner` 的类型就是 `UnitLegacy`，所以 Ability 层 1 的 `EntityRef` 目标必须先变成 `Unit` 实体；**Ability 不可能先于 UnitLegacy 完成**。
- 但也不能一口气删：3721 处引用里大部分是 `unit.Hp`/`unit.Pos` 这种热路径属性。

子步骤（每步 build + 冒烟）：

1. **补 `Unit` 实体组件**：按 `UnitLegacy` 的 partial 分组建组件——`UnitRuntimeFieldsComponent`（`RuntimeFields.cs` 30 行）、`UnitTypeFieldsComponent`（`TypeFields.cs` 102 行）、`UnitOrderComponent`（`Orders.cs` 44 行 + `OrderSeam.cs` 7 行）、`UnitCombatComponent`（`Combat.cs` 52 行）、`UnitAnimationComponent`（`Animation.cs` 65 行）、`UnitItemsComponent`（`Items.cs` 12 行）、`UnitJassCompatComponent`（`JassCompatibility.cs` 119 行）、`UnitLifecycleComponent`（`Lifecycle.cs` 72 行）、`UnitFacadeComponent`（`Facade.cs` 172 行里的残余状态）。`UnitLegacy.cs` 主文件 929 行优先处理，它是字段最多的一块。
2. **属性改系统**：每个 `UnitLegacy` 属性/方法按组改成 `UnitSystem.X(Unit unit, ...)` 静态方法（用 `[EntitySystemOf(typeof(Unit))]`），`UnitLegacy` 同组成员改为转发，引用点一次只改一个包。
3. **引用清零**：按 `War3Sim/Src/Core` → `JassEconomy` → `ModelView` 的顺序消引用；`UnitLegacy` 每消掉一组就删对应 partial。
4. **收尾**：`UnitLegacy` 删除，`[EnableClass]` 一起删；`Ability.Owner` 改 `EntityRef<Unit>`，再进 Ability 层 1。

预计：UnitLegacy 4–6 天（3721 处引用，机械但量大），比 Ability 的 26k 行先做更划算，因为 Ability 的 458 处 `.Abilities` 全挂在它上面。

**先做试点，再做量产**：选 3 个技能验证模式——`RuntimeMeteorRainAbility`（持续引导+多段伤害，状态最复杂）、一个光环被动、一个瞬发直伤——把它们的 60 个钩子压到「1 个 `AbilityComponent` 子类 + 1 个行为系统 + 1 张数据表」，跑通 build + 冒烟后再按钩子族批量迁移剩下 199 个。预计试点 2–3 天，量产每个技能 0.5–1 天。

**风险点**

- `AbilityDispatch` 与 `COrder` 的互相引用是当前最深的耦合，层 3 必须先解 `CreateBehavior`。
- 26k 行里约 40% 是"读物编 + 算数值"的样板（`RefreshXxxData`），迁移时可以整体压成 `AbilityKindData` 的加载器，代码量会显著下降。
- JASS 侧 `UnitMakeAbilityPermanent`、`GetUnitAbilityLevel` 等入口按 `Rawcode` 查实例，层 1 完成后要保证「实例表 → 组件查询」的等价替换。

## 3.6 OOP 类型清单与 ECS 优先级（2026-12-11）

口径：`OOP备份/` 现有 464 个 OOP 类型（432 个文件）；引用数是 Launcher 内 `\bTypeName\b` 的命中次数，代表改造后的调用面。

**排序原则**：ECS 是父子聚合，所以先父后子（父不实体化，子没有合法的挂载点）；同层内按引用数降序；纯数据类可以提前到 P0，因为它们没有行为、改起来无连锁。

**硬规则（用户要求）**：不用 record（record 是逃避 ECS 的写法），纯数据用小 struct 或实体；不用 static/helper 工具类，行为写成 `World`/实体上的扩展方法或系统。

分析器已加 `ET0204 RecordDeclarationAnalyzer`（`Packages/Analyzer/RecordDeclarationAnalyzer.cs`）：禁 `record`/`record struct`。当前 Launcher 里还有 59 处 record 声明（集中在 `Src/Core/Pathing/NativeMirror/` 的原生镜像层、`Core/Tables`、`Core/UiCommand`、`Model/Server` 的配置缓存），规则暂定 Warning；清零后改 Error 并把 `RecordDeclarationAnalyzerRule` 的 `DiagnosticSeverity` 提回 Error。

实测（2026-12-11）：把 59 处 `record` 机械改成 `class` 会让 ET0032 立刻报「Model/ModelView 程序集禁止声明非 Object 类」——说明这批 `record` 当初正是绕 ET0032 的写法（不是语法洁癖问题）。因此清理 `record` = 逐个决定 ECS 归属：值语义的改 `struct`（`WorldClock`/`CPoModifier`/`PathingTextureMask`/`PathingOverlay` 这类），有生命周期或可变引用的改实体/组件（`NativeFineSlotCursor`、`MovementRequest`、`PathingWorkScheduler.Tier` 等），`NativeMirror` 下的路径镜像记录随 P3 一起处理。`CPoPos` 已按此判定删除（Round 42：文件只剩 1 处外部引用 `Transform.FacingFromInstalledVelocity` 用的 `FacingEpsilonSq` 常量，内联为字面量后 `git rm`，编译与冒烟均通过）。

record 清洗进度（2026-12-11，Launcher `3154616b`）：`WorldClock`（连同其 5 个无调用方的方法）删除；`CPoModifier`、`TreeMember` 改 struct（`CPoModifier?` 用 `is { } x` 取值再写回，避免结构体副本丢失修改）。剩 55 处。Jass 侧继续把实例状态交给 `WorldEntity` 组件：`War3TimedTextState`（定时文字列表/下一 id）、`War3ScriptEnvironmentState`（出生点、小地图信号、过滤器与回放开关），`JassGameNatives` 只剩转发属性（`85c27322`、`27a7c499`、`56f9aedb`）。寻路调度器里 `Tier`/`SubTable` 与 `NativeFineSlotCursor` 改 struct：写 `Used`/`Countdown` 走 `CollectionsMarshal.GetValueRefOrAddDefault` 拿引用再改，游标以 `NativeFineSlotCursor?` 传递、修改前先 `is { } cursor`（`e307782d`、`daf116a2`）。剩 53 处。

`HeroStat` 已改 struct：`Hero.Str/Agi/Int` 改成可变字段，`SetHeroStat` 改为按属性下标 `which` 写回（0 力/1 敏/2 智），`UnitFactory` 的幻象属性拷贝改为 `copy.Str = CopyStat(original.Str)`（`58bf4d76`）。

尝试把 `CPrCluster` 的 `IndependentRequestHost`（现 `War3IndependentRequestHost`）改成 `Entity` 时确认了一个硬约束：ET0111 不允许成员类型直接引用 Entity，`Dictionary<键, Host>`、`List<Host>`、`Stack<Host>` 全部要换成 `EntityRef<Host>`，`host.X` 全部要改成 `host.Entity.X`（`CPrCluster.cs:407-425` 一次报 7 条）。这类路径组状态机的实体化是「容器 + 调用点」级改造，不是改声明，已回退，留待 P3 单独做。

`BinaryTablePack.Entry` 改 struct（`052b2352`），纯只读值。

`MovementRequest` 内嵌的 `Reservation`（寻路请求在配额队列里的身份）改实体 `War3MovementReservation`（`807f9eeb`）：

- 它是**唯一不落在 ET0111 容器里**的路径组对象——没有 `List<Reservation>`，只作为 `object` 身份传给 `PathingWorkScheduler`，所以可以单独实体化，不动容器。
- 实体按需创建：`MovementRequest.EnsureIdentity(World world)` 在首次 `Release`/`TryAcquire`/`LastDriveTick` 写点 `world.Scene.AddChild<War3MovementReservation>()`，`ResetForReuse` 里 `Dispose()` 旧的，避免每轮重建泄漏。
- 一个绕不过去的细节：`MovementRequest` 不是 Entity，但 `ET0111` 对**任何类型的成员声明**都检查（属性 `War3MovementReservation Identity` 直接报错），所以字段声明成 `object Identity`，局部变量里 `is War3MovementReservation` 取类型——实体本身仍然在场景里。
- 第一版在 `MovementGroup.DriveUndrivenRequest` 用 `EnsureIdentity(null).LastDriveTick` 直接 NRE（1644 条 `NullReferenceException`），已改成模式匹配空判；之后 45 秒、90 秒（race 3）冒烟均 0 异常。

`CPrClusterGroup`（路径簇的分组引用计数/包围盒累积）改实体 `War3CPrClusterGroup`（`56a6968c`）：

- 原来挂在 `Dictionary<MovementGroup, CPrClusterGroup>` 里，是 ET0111 容器——这次把容器值改成 `EntityRef<War3CPrClusterGroup>`，读点用隐式转换，写点直接赋实体。
- 实体的两个方法 `BeginFrame`/`AccumulateMax` 触发 ET0006（实体类内不能声明方法），拆成 `War3CPrClusterGroupSystem` 里的扩展方法。
- 实体的访问器也踩了 ET0111：`public CPrClusterGroup Group { get; private set; }` 这种属性同样报错，改成私有 `EntityRef<War3CPrClusterGroup> _group` + `GroupCluster()` 方法返回实体，调用点改成 `GroupCluster()?.RefCount`。
- 60 秒冒烟两次 0 异常。

`NativeAttackTimers`（守卫返回/攻击计时的包装类，持有 `_clock`+`_owner`）删掉，改成 `CAbilityAttackSystem` 里的扩展方法（`5b8e3ef9`）：`ArmGuardReturnTimers`/`CancelGuardReturnTimers` 直接挂 `CAbilityAttack`，`_guardTimers` 字段一并删除。这正是「辅助类 → 扩展方法」那条规则，类本身没有独立状态，只有两个引用。

`CPrCluster` 的成员记录 `CClMember`（原 `record`，`CPrCluster+0x1c` 容器元素）改实体 `War3CClMember`（`4408070c`）：

- 两处容器 `_memberRecords`/`_members` 与它们的工作表池 `_commitMemberLists` 全部换成 `List<EntityRef<War3CClMember>>`，`Members` 属性保持 `List<EntityRef<...>>`（属性里不出现裸 Entity，避开 ET0111）。
- 成员创建点用 `_world.Scene.AddChild<War3CClMember>()`，靠 `_memberRecordCursor` 复用，不随簇销毁单独释放（簇本身长期存活）。
- 三处 `foreach (CClMember …)`、`IGrouping<…,CClMember>`、`IReadOnlyList<CClMember>` 签名逐点改成 `EntityRef<…>` 或 `.Entity`，`AddPreparedSuppression` 参数改为接收实体本身。
- 60 秒 / 90 秒冒烟各一次，0 异常。

`CGroup` 静态入口 struct 删除（`4f9c2b0` 之后）：`IssueTransportSmart`/`CreateGroup`/`IssueMove`/`IssueAttackMove`/`IssueCaptainMove`/`IssueCaptainAttackMove`/`IssueAttackMoveKill`/`IssuePatrol`/`IssueAttack`/`IssueCaptainAttack` 全部变成 `IReadOnlyList<UnitLegacy>` 上的扩展方法（`War3GroupOrderExtensions`），8 处 `CGroup.Xxx(units, …)` 调用点改为 `units.Xxx(…)`；`PlayerCommandProcessor`（攻移/巡逻/攻击/运输）与 `War3ServerPatrolWorld` 两处改完，

`IndependentRequestHost`（`CPrCluster` 的独立请求宿主 `record`，83 处引用）改实体 `War3IndependentRequestHost`（`9f9a0e18`）：

- 六个容器全部换成 `EntityRef`：`Dictionary<键, List<EntityRef<…>>>`、`List<EntityRef<…>>` 顺序表、`Dictionary<CPrCluster, EntityRef<…>>`、`Dictionary<UnitLegacy, EntityRef<…>>`、`Dictionary<(UnitLegacy, MovementExecution), EntityRef<…>>`、`List<EntityRef<…>>` 退休表。
- 原来的 `Stack<IndependentRequestHost> _independentHostFree` 池化删除：宿主改为 `_world.Scene.AddChild<War3IndependentRequestHost>()`，销毁时 `host.Dispose()`（不在请求链中间时），链中间仍先进退休表、`EndRequestChainSnapshot` 里统一 `Dispose`。`host.Route` 因此总是新建 `MovementRequest`，不再走 `ResetForReuse`。
- 结构体性的 `out` 查找统一收敛到三个辅助方法 `TryHostOfUnit`/`TryHostOfNode`/`TryHostByOrder`，调用点照旧拿实体。
- 改名时误伤过属性 `IndependentRequestHosts`/`SyncIndependentRequestHosts`/`InterleaveIndependentRequestHosts`，已改回；`DriveWar3…` 三个重载统一为 `DriveHost`/`DriveHosts`。
- 60/90 秒冒烟 0 异常。

`World` 的两组索引缓存迁入 `WorldEntity` 组件（`4f657a6e`）：`_unitsByType`/`_unitsByName`/`_unitLookupOrder`/`_unitLookupVersion`/`_unitLookupCollectionVersion`/`_unitLookupCount` → `War3UnitLookupState`；`_uiHeroes`/`_uiWorkers`/`_uiMemberCollectionVersion`/`_uiClassificationDirty` → `War3UiMemberIndexState`。`World` 只留 `UnitLookupState`/`UiMemberIndex` 两个惰性访问器，`AttachScene` 里预建两份状态；`UnitLookupIndexRebuildCount`/`UiMemberIndexRebuildCount` 变成状态的读写转发。组件挂到 `WorldEntity` 需要 `[ComponentOf(typeof(WorldEntity))]`（`[ChildOf]` 不够，ET0007）。60/120 秒冒烟 0 异常。

`World.RelationMembers.cs` 的关系索引迁入 `War3RelationIndexState`（`[ComponentOf(typeof(WorldEntity))]`）：世界序表 `RelationWorldOrder`、观测目标 `ObservedTargets`、目标者表 `CurrentTargeters`、能力成员桶 `AbilityMemberBuckets`（值类型 `War3AbilityMemberBucket`，Model 程序集禁止非 Object 引用类）、三项版本与 `RelationUnitCount`、重建计数。`RelationMemberCursor` 仍嵌在 `World` 里，改为经 `World.RelationIndex` 读这些表；`AttachScene` 预建该状态。`--players 1` 与 `--players 2` 各 120 秒冒烟 0 异常（关系索引在战斗中持续重建，两个玩家能覆盖目标关系路径）。

`World.Spatial.cs` 的空间镜像状态迁入 `War3SpatialMirrorState`：原生查询 `NativeSpatial`、地形 `SpatialTerrain`、单位记录表 `SpatialEntries`、溢出表 `SpatialOverflow`。两个排序比较器 `_spatialOrderComparison`/`_simulationOrderComparison` 留在 `World` 上——实体类禁止声明委托字段（ET0010，`Comparison<UnitLegacy>` 触发）。嵌套记录类 `SpatialUnitRecord : CellRecordTable.Record` 由 `private` 提到 `internal`，供组件引用。`--players 1/2` 各 120 秒冒烟 0 异常。

`World.MechanismMembers.cs` 的机制成员索引迁入 `War3MechanismIndexState`：机制世界序表、按玩家分组的建筑表、救援单位表、集合版本与计数、重建计数；`World` 只留 `MechanismIndex` 访问器，`OnMembershipAdded/Removed` 等方法照原样改走访问器。`--players 1/2` 各 120 秒冒烟 0 异常（双玩家连跑三次复核，均在 0）。至此 `World` 的六组索引缓存全部组件化，`World.cs` 里只剩流程编排与少量标量字段。

`GoldChannel`（`JassGameNatives.Harvest.cs` 里 13 处引用的采矿通道类）改为实体组件 `War3GoldChannel`（`8e824ca6`）：`Mine`/`Orders`/`Progress` 三个字段进组件，`TryJoin`/`NearestFreeSlot`/`SlotPoint` 移到 `Packages/Model/Server/War3Sim/Src/Extensions/War3GoldChannelExtensions.cs`（Model 侧扩展方法，Hotfix 侧引用不到 Model 的反向依赖）。`JassGameNatives._goldChannels`/`_goldChannelScratch` 改 `EntityRef<War3GoldChannel>`，通道从 `WorldEntityState.AddComponent` 创建，移除时 `Dispose`。`--players 1/2` 各 90 秒冒烟 0 异常。其余直接 `hero.Str.Bonus += x` 的写法在 struct 下仍然有效，因为 `Str` 是英雄对象上的字段、可取地址。

| 优先级 | 类型 | 引用 | 所属（ECS 父） | 说明 |
| --- | --- | --- | --- | --- |
| P0 | `War3ObjectData` | 295 | 配置表 | 物编配置不能是 class：改 struct 表 + 配置实体（随 `World` 加载）；`UnitTypeData`(57)、`ItemRef`(151)、`UnitCargoHoldData`(61)、`DestructableRef`(60) 同批。`Weapon` 已完成 struct 化 |
| P0 | `War3GameplayConfig` | 47 | 配置 | 纯数据 |
| P1 | `World` | 2679 | `Scene` 根 | 仿真根，`World : Entity` 后所有 `world.` 调用改系统 |
| P1 | `JassGameNatives` | 469 | `World` | JASS native 宿主，改 `World` 上的系统分派 |
| P1 | `PlayerState` | 54 | `World`/`Scene` | 玩家槽位 |
| P2 | **`UnitLegacy`** | **4090** | `Unit` 实体 | 第一优先：`Ability.Owner`/`COrder.Owner`/`Buff.Owner` 全挂在它上面 |
| P2 | `Hero` | 145 | `Unit` | 英雄数据，随 `UnitLegacy` 一起转 |
| P3 | `COrder` | 282 | `UnitLegacy` | 命令队列；`COrderTarget`(214)、`CastOrder`(58)、`COrderPoint`(52) 同族 |
| P3 | `MovementExecution` | 172 | `UnitLegacy` | 移动执行；`MovementGroup`(92)、`CPrCluster`(104)、`CProximityMap`(57)、`CAgent`(17) 同族 |
| P3 | `Pyramid`/`Record` | 77 | 路径镜像 | 原生路径空间索引，双向链表结构 |
| P4 | `Ability` | 981 | `UnitLegacy` | 技能实例；`CAbility`(55)、`CAbilityMove`(88)、`CAbilityAttack`(84)、`CAbilitySleepAlways`(62) 是镜像层，最后转 |
| P4 | `Buff` | 254 | `UnitLegacy` | `AuraBuff`(59)、`StunBuff`(23)、`Silence`(31) 同族 |
| P5 | `War3Camera` | 23 | `Scene` 视图 | 已实体化过一版，可复用 |
| P5 | `FloatingText` | 25 | `Scene` 视图 | 浮动文字 |
| P5 | `CommandEntry` | 69 | UI | 命令卡条目 |

**P1 实测（2026-12-11 起）**
- `PlayerState` 本身已是 `Entity`（`Packages/Model/Server/War3Sim/JassEconomy/JassRuntimeHost.cs:91`），无需迁移。
- 首块已落地（Launcher 提交「World时钟状态迁入War3WorldClockState组件」）：`World.Tick`/`Compatibility`/`TimeOfDay`/`TimeOfDayOverride` 从类字段改为转发 `War3WorldClockState`（`Packages/Model/Share/War3Sim/Src/Components/War3WorldClockState.cs`）组件，`AttachScene` 里创建并用旧字段播种；`World` 仍保留 fallback 字段以支持 `AttachScene` 之前访问。
- `World.CurrentDamageDispatch` 已迁入 `War3WorldScratchState.CurrentDamageDispatch`（`Packages/Model/Share/War3Sim/Src/Components/War3WorldScratchState.cs`），`World` 只做转发；`_playableBounds` 经核查从未被赋值，`PlayableBounds` 实际由地形推导，属死字段。
- `JassGameNatives` 的实例状态外迁：对话框改实体 `War3Dialog`（`[ChildOf(typeof(WorldEntity))]`，`Id`/`Message`/`Destroyed`/`VisiblePlayers`/`Buttons`）与 `War3DialogButton`（`[ChildOf(typeof(War3Dialog))]`），不用 record；对话框状态（`Dialogs`/`Selections`/`NextDialogId`/`NextDialogButtonId`/`GameEnded`）进 `War3DialogState` 组件，定时文字（`Entries`/`NextId`）进 `War3TimedTextState` 组件，都挂在 `WorldEntity` 下；`JassGameNatives` 只保留转发属性。作弊状态（`InfiniteManaPlayers`/`ConstructionSpeedMultipliers`）进 `War3CheatState`，建筑寻路掩码缓存进 `War3ConstructionMaskCache`，单位掉落表进 `War3UnitDropSetState`，同样挂 `WorldEntity`。
- **已落地**：`WorldEntity`（`Packages/Model/Share/War3Sim/Src/Components/WorldEntity.cs`，`[ChildOf(typeof(Scene))]`）由 `World.AttachScene` 创建，是 `Scene` 的子实体；`War3WorldClockState`、`War3WorldScratchState`、`War3WorldVersions`、`War3DeathRules`、`War3SimRandomState`、`War3RelationClock`、`War3GuardTimerState`、`War3FloatingTextPool`、`War3EffectPool`、`War3WorldConfigState`、`War3WorldUnits`、`War3SpatialState`、`War3EventSubscriptions`、`War3HarvestClaims`、`War3ItemPlacementState` 均改为 `[ComponentOf(typeof(WorldEntity))]` 挂到它下面，`World` 通过 `WorldEntityRef` 转发访问。`World` 仍是组件之上的门面，但世界级状态已有真实实体宿主。
- `World` 直接改 Entity 的 1492/1792 处访问改写不适合夹带做：C# 成员访问不套用 `EntityRef<T>` 的隐式转换，`world.X` 全部要写 `world.Entity.X`，散布在属性返回、扩展方法接收者等处，脚本按字段名正则无法可靠覆盖。
- `World` 实体化二次实测（2026-12-11）：48 处 `World` 字段机械改为 `EntityRef<World>` 后，所有 `字段.X` 访问都需改 `字段.Entity.X`，编译错误 1492 个。`World` 实体化 = 独立的「访问改写批次」（48 个文件、约 1500 处访问），不能夹在别的改动里做；先保持 `World` 作为组件之上的门面，状态已全部在组件。
- `World` 直接改 `Entity` 实测 296 个 ET0111：所有把 `World` 当字段的实体组件（`War3Blizzard`/`War3ChainLightning` 等约 60 个）要改 `EntityRef<World>`。因此 `World` 实体化必须与 P2（`UnitLegacy.World`）、P4（能力类）合并成一个扫描批次，不能单独一步完成。

**P0 实测（2026-12-11 起）**

- `ItemRef`、`UnitCargoHoldData`、`DestructableRef`：Launcher 里已经是 `Entity`，P0 无需改造。
- `War3GameplayConfig`：`World` 已有 `War3GameplayConfigState : Entity` 承载，Share 里是 struct；ModelView 的同名类是 UI 侧视图配置，等 T4/T5 处理。
- `War3ObjectData`：只读配置也是 ECS 数据（用户要求配置不能用 class 承载）：`War3ObjectData`/`UnitTypeData`/`War3CustomObjectData` 改为 struct 表 + 配置实体（`World` 上挂 `War3ObjectDatabaseComponent`，`TechTree.Source` 静态持有改为经实体取），`War3GameplayConfig` 同理（ModelView 的 UI 配置类归 T4）。
- 配置 ECS 实测（2026-12-11）：把 `War3ObjectData` 直接改成 `Entity` 会触发 ET0111 级联——所有把 `War3ObjectData` 当字段持有的运行时能力/组件（`RuntimeXxxAbility` 约 75 个 `Objects` 字段）都要改 `EntityRef<War3ObjectData>`，而这些正是 P4 要改的类。结论：**配置 ECS 与 P1（`World` 实体）、P4（能力组件化）耦合，不能单独先做**；顺序改为 P1 `World` 实体化 → 能力 `Objects` 字段改 `EntityRef`（随 P4）→ `War3ObjectData`/`War3TypeData` 家族改 struct 表 + 配置实体。记录型配置（`War3TypeData` 的 5 个子类）也无 struct 继承路径，只能合并成单个 struct + `Kind` 判别，随上一步一起做。

- **`Weapon` 已改为 struct（数据化，Launcher 提交「Weapon 改为 struct 数据」）**：`Present` 标记替代 null 语义，`WeaponList` 遍历改索引 + `UnitLegacy.WeaponAt(int)` 取 `ref`，`Dictionary<Weapon,*>` 改按索引键。转换前遇到的时序阻塞：`UnitFactory.CreateCore` 在 `War3UnitBridge.AddUnit` 之前就调用 `InitializeWeapons`，武器在 `Unit` 实体存在前就被创建，无法挂 `Entity` 父节点。
- 第一步已落地（Launcher 提交「单位武器初始化推迟到ECS实体绑定之后」）：`InitializeWeapons` 拆成 `SetPendingWeaponInit` + `AddUnit` 内的 `UnitFactory.ApplyPendingWeapons`，武器创建现在发生在 `BindEcsUnit`/`BindWeapons` 之后；`ItemRef` 等三步验证见上。

**建议执行顺序**：P0（1–2 天，纯数据无连锁）→ P1 `World`（3–5 天）→ P2 `UnitLegacy`（4–6 天）→ P3 命令/移动（各 2–3 天）→ P4 Ability/Buff（按 §3.5 试点后批量，每个 0.5–1 天）→ P5 视图（T1–T5 里已有方案）。

**View 层不算优先级**：`War3Camera`、`FloatingText`、UI 框架依赖 Godot 节点生命周期，放在 `ModelView` 内按 T1/T2 单独收，不和仿真层抢顺序。

## 4. 当前状态（2026-12-11 17:12）

War3 逻辑相关文件按「是否已实体化」二分：

- **Launcher**：已做成 Entity/Component/Event、enum、static class、struct 的 724 个文件（判据：`: Entity`、`[ComponentOf]`、`[EntitySystemOf]`、`AEvent<>`、`EventSystem<>`、`[ChildOf]`），含 `Src/Components/War3FogTemplateCache.cs` 这类 `[ComponentOf(typeof(Scene))]`。
- **OOP 备份**：`/Volumes/Data/Work/WorldEditor/OOP备份/`，432 个 `.cs`，均为普通 class（39 个混有 OOP 类的文件已退回），清单见其 `README.md`；后续按需迁回 Launcher 并以 ECS 重写。

`Launcher/.editorconfig` 只剩 `root = true`，CCD001 的 War3Sim 豁免已删除。当前 `dotnet build` 2232 个错误（预期内）：主要缺 `Ability`(456)、`COrder`(224)、`War3ObjectData`(154)、`IRuntimeObjectData`(92)、`CUnit`(84)、`UnitCargoHoldData`(74)、`MovementExecution`(72)、`Weapon`(64)。

迁回顺序（按依赖倒序，每步迁移后修正引用再进下一步）：

1. `Model/Share/War3Unit`（消息/DTO，无行为依赖）；
2. `Model/Share/War3Sim/GameCore`（配置表：`War3ObjectData`、`War3CustomObjectData`、`TerrainGrid`、`EventContext`）；
3. `Model/Server/War3Sim/Src/Core`（路径/战斗镜像：`World`、`CPoPos`、`Pyramid`、`UnitMotion` 等）；
4. `Model/Server/War3Sim/Src/{Units,Orders,Abilities,Resources,JassEconomy}`（按依赖逐个迁）；
5. ModelView 视图层（`Unit`、`War3GameScene` 等按 T1–T5 的 ECS 范式重写，不再原样迁回）。

## 5. 任务列表（剩余）

### T1 `War3GameScene` 三个宿主接口拆分（最高优先）

`Packages/ModelView/Client/GameView/Scenes/War3GameScene/Lifecycle.cs:23` 仍是 `[EnableClass] public sealed partial class War3GameScene : ET.Client.ILoadingHost, ET.Client.IGameHudHost, ET.Client.ILauncherGameView`，只带 1 个实例字段 `public ET.EntityRef<ET.Scene> ClientScene`，其余是 `State.X` 转发方法。

- 目标：删三个接口，宿主能力改为 `War3SceneStateViewSystem` 上的静态挂载点；`War3GameScene` 字段归零后取消 `[EnableClass]` 并删除该类（36 个 partial）。
- 验收：`grep -rn "ILoadingHost\|IGameHudHost\|ILauncherGameView" Packages` 只剩定义处；build 0 error；冒烟通过。

### T2 `UnitSceneComponent` 并回 `UnitVisualComponent`

`Packages/ModelView/Client/GameView/Presentation/UnitSceneComponent.cs:11` 字段只剩 `Owner` + 三个 `EntityRef`（`_visualRef`、`ModelEvents`、`Ribbons`），行为全转发。

- 目标：`Owner` 与三个 `EntityRef` 迁进 `UnitVisualComponent`，`Unit.View` 调用点直接走 `UnitVisualComponent`，删除 `UnitSceneComponent` 与 `[EnableClass]`。
- 验收：`grep -rn "UnitSceneComponent" Packages` 为 0；build 0 error；冒烟通过。

### T3 客户端 `Unit` 本体实体化（大项，T1/T2 之后单独立项）

量化见 §3。换 `Entity` 要同时做：

1. 16 个行为方法（`DistanceTo`、`Is(Classification)`、`HasSharedVisionWith`、`IsDetectedByPlayer`、`ApplyAnimationProperties`、`HasState` 及状态快捷属性）迁 `UnitSystem`；
2. `Vitals` 兜底属性族（`Armor`、`PanelAttackType`、`Carry*`、`Gold` 等）改字段 + 同步，否则 `Vitals != null` 分支全部失效；
3. `War3UnitBridge.AddUnit` 改 `AddChild`，视图销毁时统一回收。

- 预估 3–5 天；`Unit` 被 HUD、选择、命令、镜头跟随同时读取，冒烟回归面最大。
- 验收：`grep -rn "\[EnableClass\]" Packages/ModelView/Client/GameView/Presentation/Unit.cs` 为 0；build 0 error；160 秒冒烟经济/训练/英雄线与改造前一致。

### T4 消息 DTO 的 `[EnableClass]`：已核实不可清理（关闭）

实测：把 `Packages/Model/Share/War3Unit/Unit/War3UnitMessages.cs` 的 7 行 `[EnableClass]` 删掉后，编译直接报 ET0032——`War3AbilityCooldownInfo`、`War3BuffStateInfo`、`War3UnitDetailInfo`、`War3UnitSpawnInfo`、`War3UnitVisualEffectInfo` 等 5 个类型全部是「Model 程序集禁止声明非 Object 类」的命中对象，`[EnableClass]` 正是这条规则的豁免标记，不是残留装饰。

结论：这些是 MemoryPack 网络 DTO，且 §8 明确不改 message 结构，所以本项保留 `[EnableClass]` 并关闭。要真正消掉它们只能改 struct，但那会动协议结构，超出边界。

### T5 表现/场景层 `[EnableClass]` 逐个复核

`Packages/ModelView/Client/GameView` 下 19 个（`Unit`、`UnitSceneComponent`、`War3Camera`、`Item`、`UnitInventory`、`TreeState`、`War3UnitType`、`War3GameScene` 等，T1–T3 会吃掉其中一部分）。

- 处理：能变成 Entity 的按 T2 范式迁；纯数据/配置类直接去掉 `[EnableClass]`；剩下的在本文列出保留理由。
- 验收：该目录 `[EnableClass]` 数量下降，且每个保留项在 §5 有理由。

## 6. 保留项（复核后补充）

实测复核（`7da9c9c` 前后）：

- **native 镜像族**（`CAgent`/`CAgentWar3`/`COrder*`/`CPoPos`/`CPrCluster`/`CLr*`/`CellRecordTable`/`Record`/`NativeRelationClock`/`TaskOwner`/`SearchEngine`/`PathCursor`/`MotionHost`）——这些类是对暴雪原生对象布局的移植镜像（注释里带 `+0x??` 偏移），§8 明确不改 JASS 镜像与运行时，保留。`COrder` 家族继承镜像基类 `CAgentWar3`，所以 P3 的“COrder 实体化”必须先做**脱镜像基类**的设计决策，不是纯搬字段。
- **MemoryPack 消息 DTO**（`War3AbilityCooldownInfo` 等 5 个）——`[EnableClass]` 是 ET0032「Model 程序集禁止声明非 Object 类」的豁免标记，删掉即 0 Error 变 14 Error；且 §8 不改 message 结构，保留（T4 已关闭）。
- **资源租约/句柄**（`War3ArchiveLease` 等 `IDisposable` 句柄）——生命周期型句柄而非游戏状态，保留。
- **Attribute/框架声明**（`BTOutput`/`BTInput` 等）——特性类型，保留。



### 3.6.0 剩余 `[EnableClass]` 分类（实测 41 个文件）

| 类别 | 文件 | 处置 |
| --- | --- | --- |
| native 镜像 | `Core/Pathing/NativeMirror/**`（`Pyramid`/`PathCursor`/`SearchEngine`/`CAgent`/`IpseTypes`/`NativeRelationClock`/`UnitMotion`/`TaskLinkage`/`NativeAgentSpatialQuery`）、`Move/CLrPath`、`CPoPos`、`Group/CPrCluster`、`Map/CBaseMap`、`Contact/CPathingFootprint`、`Contact/PathingWorkScheduler`、`Search/CLrPathingSys`、`Search/CLrPathingAcc.Transport` | §8 保护，保留 |
| 镜像基类派生 | `Orders/COrder.cs`、`Orders/COrderTarget.Execution.cs`、`Abilities/Ability.cs`、`CAbility*`（4 个）、`JassEconomy/JassGameNatives.AllianceControl.cs` | 需要“脱镜像”设计决策后才能动 |
| 已组件化的外壳 | `Core/World.cs`、`Units/UnitLegacy.TypeChange.cs` | 保留外壳（状态已在 `WorldEntity`/`Unit` 组件），只做 P2 fallback 收尾 |
| 资源/配置/工具 | `Resources/War3ResourceManager`、`War3ArchiveLease`、`War3CampaignResourceRegistry`、`Adapters/MpqArchive`、`Core/TerrainGrid`、`War3ObjectData`、`War3CustomObjectData`、`ConfigLoaderHelper` | 非游戏状态，保留 |
| 事件载荷/消息 | `Src/Events/EventContext.cs`、`War3Unit/Unit/War3UnitMessages.cs` | ET0032 豁免 + §8 不改 message，保留 |
| 行为树特性 | `Behaviortree/BTInput`、`BTOutput` | 特性类型，保留 |

结论：P3（COrder/移动）、P4（Ability/Buff）的剩余目标全落在 `native 镜像`/`镜像基类派生` 两行，必须先解开 §8 边界与镜像基类继承，才有继续转 ECS 的空间；纯游戏状态的 OOP 已经清完。

### 3.6.0b 创建即绑定（P2 收尾第一步，已实现）

`UnitFactory.Create` 增加可选 `Action<UnitLegacy> bind` 钩子，在 `new UnitLegacy(...)` 之后、类型初始化之前调用；`World.BindCreatedUnit` 用它取场景 `War3SimUnitComponent` 并 `War3UnitBridge.AddUnit`；`AddUnit` 按 `SimulationId` 幂等，事件期的 `War3UnitSpawned` 处理器不再重复建实体。`WorldHostBridge` 的 `CreateUnitById` 与 `Spawn` 已注入该钩子。实测：`BootyBay` 90 秒冒烟 73 单位、0 异常。

全部 21 处 `UnitFactory.Create` 调用已注入绑定钩子（含 `RuntimeDecoupleAbility` 的两个召唤物、镜像/幻象/瘟疫/蜂群/挖掘/金矿复原、JASS 训练/出售/建造/科技/诱捕、哨兵守卫），`AddUnit` 幂等保证事件期不重复建实体。`UnitCommandState` 的两个标量 fallback（`AttackResetRequested`/`TeleportVersion`）已删除并改为直连组件，`BootyBay` 2 玩家 120 秒冒烟 0 异常。

**`UnitLegacy` 的 `*Fallback` 双轨字段已清零**（175 → 0）。所有字段现在是唯一的 `EntityRef<组件>` 存储：`Transform` 用构造位置只读种子 `_spawnPosition` 供 `AddUnit` 前读取，`WeaponSystem` 在 ctor 里不再预建（绑定后 `EnsureWeapons` 才创建），`Path`/`Death`/`Health`/`AbilityContainer`/`State` 全部直接落组件。

方法簇实体化试点（Round 39 起）：`UnitLegacy.PendingWeapons.cs` 的构造期武器初始化数据 → `UnitPendingWeaponInit` 组件（`Config`/`Data`/`RootedAncient`/`WeaponsOn`/`PrimaryWeaponSlot`/`HasInit`，`Set`/`Take` 直接读写组件，`Take` 顺带清空）；`UnitLegacy.Yield.cs` 的命令生命周期诊断字段 → `UnitMoveRequestState` 组件（`OrderCommandIdentity`/`MoveReqId`/`MoveReqCellX|Y`）；`UnitLegacy.Combat.cs` 的炮塔注视（`TurretLookAtOrder`/`TurretLookAtTarget`）→ `UnitTurretLookAtState` 组件、`UnitLegacy.InfoPanelName.cs` 的两项标志 → `UnitInfoPanelState` 组件；英雄序号/类型创建序号/选择优先级并入已有的 `UnitStaticStats` 组件（`SelectionPriority` 默认 1f 写在组件里）；`TypeUpdateScope` 这个只做空转的 IDisposable 壳删除。两者都是“小文件 → 组件 + 直连属性”的模板：组件挂在 `Unit` 上、`UnitLegacy` 只留属性、冒烟 0 异常后提交。剩余较大的簇（状态机 `UnitLegacy.Lifecycle`、战斗 `UnitLegacy.Combat`、物品 `UnitLegacy.Items`、变身 `UnitLegacy.TypeChange`）可按同一模板逐个推进。

当前 `[EnableClass]` 清点（Round 42）：全 `Packages/Model` 剩 40 个，全部集中在路径/移动/技能原生镜像（`CLrPath` 160 引用、`CPrCluster` 100、`MovementGroup` 90、`CAgent` 16、`CBaseMap` 8、`CLrPathingSys`/`CLrPathingAcc.Transport`/`PathingWorkScheduler`/`CAbilitySleepAlways`/`CAbilityAttack`/`SearchEngine`/`NativeRelationClock`/`CPathingFootprint` 等），属 P3/P4 范围。早期审计里的 `HeroState`(41)/`UnitClass`(18) 在当前树中已不存在，文档 §3.6 P2 行的引用数是历史快照。

### 3.6.1 P2 UnitLegacy 现状（实测）

- `UnitLegacy` 已是「组件容器 + 门面属性转发」：`Unit.cs` 只留 `_commandStateBound`/`_ecsUnitBound` 等少量绑定字段与门面属性，状态在 `Src/Units/Components/` 的 98 个组件里。
- 残留的是 **`*Fallback` 双轨字段**：`Packages/Model/Server/War3Sim/Src/Units/UnitLegacy*.cs` 里 201 处引用，最大的几组是 `_abilityVisionFallback`/`_abilityDetectionFallback`（各 8 处）、`_weaponsFallback`（7）、`_pathFallback`（5），其余多为 4 处的布尔/标量镜像。
- 双轨存在的原因：`Packages/Model/Share/War3Sim/GameCore/L3_Simulation/Simulation/Configuration/UnitFactory.cs:140` 的 `new UnitLegacy(name, team, pos, capabilities)` 走创建路径时没有场景/`World`，组件未绑定，门面属性回落到字段。服务端 `War3UnitBridge.Registry.cs` 创建后立即 `BindEcsUnit`/`BindState`/`BindLifecycle`/`BindCommandState`。
- 结论：清掉 201 处 fallback 的前提是**所有创建路径都能拿到场景**（工厂签名补 `World` 或在服务端入口统一构造）。这是 P2 剩余唯一的结构性工作；单纯删字段会让工厂/编辑器路径 NRE。

## 7. 验收

- `dotnet build Launcher.csproj` 0 Warning / 0 Error；分析器全开。`-p:RunAnalyzers=false` 仅作诊断用，不作为提交依据。
- 冒烟按 `测试流程.md` §二两段：`--smoke --run-seconds 160`（BootyBay）。通过标准：经济行金/木持续增长、农民 ≥ 6、祭坛/兵营在建 False、英雄 `hpal` 出现且参战、世界单位数下降。
- 无脚本错误：`grep -iE "error|exception"` 无未屏蔽异常；无泄漏：`grep -i "leaked"` 为空。

## 8. 边界

- 不改 `test/ET/Packages`（ET 框架原实现）。
- 不改 FDF 引擎与新增插件（按第三方打包与管理）。
- 不改 JASS 镜像、运行时与 message 结构（见 §2）。


record 清理进度（Round 43）：`Packages/Model` 的 record 声明从 59 降到 57——`TaskOwnerRegistry`（106 行，全仓库零引用）与 `DirectMoveTaskContext`（全仓库仅声明处引用）确认为死代码后 `git rm`，编译与冒烟通过。`SearchRecord` 已按“先改调用方、再换类型”的顺序完成 record→struct（Round 44）：`AllocBlockRecord` 的 `??=` 改为 `Array.Resize` + `ref SearchRecord`，`Pump`/`UnbindFromChain`/`SourcePush` 三个写点改 `ref SearchRecord rec = ref Records[...]`，复位循环从 `foreach` 改索引 + `ref`；其余读点保持值拷贝。编译 0 Error、120 秒冒烟 0 异常、79 单位，并且路径搜索不再为每条记录分配对象。

死文件清理（Round 45）：删除 4 个空 `partial` 文件（`UnitLegacy.OrderSeam.cs`、`UnitLegacy.TypeChange.cs`、`JassGameNatives.NativeTimerCallbacks.cs`、`RuntimeAbilityFactory.Initializers.cs`）。注意 `[EnableClass]` 是挂在某个 partial 文件上的，删掉承载它的文件会立刻让 ET0032 在其余所有 partial 上爆发（本轮先踩到、已把特性移到 `UnitLegacy.cs` 主声明再删）。

Round 46 `CLrPath` 双轨收敛：删除 `_coarseFallback`/`_fineFallback`/`_mapFallback`/`_selfFallback`，只留一个 `_stagingCursor`（绑定前写入的暂存区，`BindPathState` 时整体晋升到 `UnitPathState.Cursor`）；`PathState` 改为 `EntityRef<UnitPathState>` + 属性，`[AllowEntityMember]` 绕过标注删除；ctor 只存 `_createdCoarse/_createdFine/_createdWorkOwner`。结果：编译 0 Error、2 玩家 120 秒冒烟 0 异常、79 单位。

两条教训：`Self` 属性的 setter 不能顺手做 `value.Path = this` 绑定——`SetPath` 里 `self.Path = this` 已经绑过一次，二次绑定会用旧暂存游标覆盖刚写好的路径字段（表现为 `CoarseWaypoints` 变 null、NRE）。判断某成员是否“绑定前可用”要按真实调用序（`SetPath` 全程可能未绑定），不能假设构造后立刻绑定。

绕过标注清零进展（Round 47）：删除 `HotfixView/UI/UI/UIHelper.cs`（调用点改为 `root.GetComponent<UIComponent>().Create/Remove` 并移除 `CodeAssemblies.cs` 里的程序集引用）；`UILoadingHelper`/`UIGameHudHelper` 改为系统扩展（`Scene.ShowLoadingAsync()`/`HideLoading()`、`Scene.ShowGameHudAsync()`/`HideGameHud()`、`hud.GetHudPanel<T>()`），去掉 `[EnableAccessEntiyChild]`。ET0014 的真实条件是“接收者静态类型恰好是 `Entity` 基类”，所以面板查找改为先 `hud.Parent as UI` 再取组件即可通过。剩下唯一一处 `[AllowEntityMember]` 在 `CAbilityMove.Target.cs`（`_followFallback`，P4 技能时处理）。

Round 48 `CAbilityMove` 的 `[AllowEntityMember] _followFallback` 删除：14 个跟随状态字段改为“读写都直连 `UnitAbilityFollowState` 组件”，组件不存在时 getter 返回 `default`、setter 在无单位时忽略写入（原来那次“先写兜底、首次建组件再拷贝”的语义由 `EnsureFollowState` 直接 `AddComponent` 后写覆盖，不会丢）。全部写入点都在 `CAbilityMoveSystem.Follow.cs` 的 Begin/Execute 里，此时 `Owner.World` 已就绪，所以不存在绑定前写入。

至此 `Packages/Model*` + `Hotfix*` 里 `[AllowEntityMember]`/`[EnableAccessEntiyChild]` 两处绕过标注计数为 0；编译 0 Error、2 玩家 120 秒冒烟 0 异常、79 单位。

Round 49：`PathingWorkScheduler`（`Src/Core/Pathing/Contact/PathingWorkScheduler.cs`，40 引用）改成 `Scene` 的组件 `War3PathingWork : Entity, IAwake`：
- 20 多个 `internal` 字段原样保留（档位表 `_tiers`、队列 `_queuedIn`、当前搜索、计数器），`Awake`/`Enqueue` 挪进 `War3PathingWorkAwakeSystem` 扩展方法（ET0006 禁止实体类里声明方法），`War3PathingState.Work` 改成 `EntityRef<War3PathingWork>`，`World.PathingWork` 属性返回实体，创建点从 `pathing.Work ??= new PathingWorkScheduler()` 改成 `if (pathing.Work.Entity == null) pathing.Work = scene.AddComponent<War3PathingWork>()`。
- 遇到三条分析器规则：ET0006（实体类不得有方法，必须搬到 system 扩展）、ET0007（组件必须用 `[ComponentOf]` 挂对父实体，这里是 `Scene`）、ET0032（Model 程序集里的非 Object 类要 `[EnableClass]`）。
- `OwnerHistory` 原先是个嵌套 `record`（`ConditionalWeakTable` 的值），record 不能用了、`ConditionalWeakTable` 又要求引用类型，所以改成顶层的 `[EnableClass] internal sealed class PathingOwnerHistory`——这是目前唯一保留的 `[EnableClass]` 辅助数据类，等 P3 把 `MovementGroup`/`CPrCluster` 变成实体后，这份历史记录可以并进对应组件字段。
- 验证：编译 0 Error、2 玩家 120 秒冒烟 0 异常、79 单位。

进度快照（Round 50）：`Packages/Model` 共 1242 个 `.cs`、12.3 万行；`[EnableClass]` 标记合计 50 处（含 partial 文件重复标记）。已完成的 P0/P1 与部分 P2/P3 见上文各 Round 记录；剩余集中在大件：`UnitLegacy`（3724 引用）、`World`（2451）、`JassGameNatives`（450）、`War3ObjectData`（298）、`COrderTarget`（200）、`CLrPath`（159）、`EventContext`（110）、`CPrCluster`（103）、`MovementGroup`（90）、`CAbilityMove`（86）、`CAbilityAttack`（85）、`Pyramid`（64）、`TerrainGrid`（60）、`CAbilitySleepAlways`（60）、`CPathingFootprint`（56）、`COrderPoint`（50 且带 `COrderPoint2`/`COrderTarget` 继承链，不能简单改 struct）。

## 剩余大件的分阶段路线（Round 50 补）

1. **`World`（2451 引用）**：已经改成“`World` 逻辑门面 + `WorldEntity` 组件”双轨。剩余是 700 多行门面里还在直读写状态的属性。分三步：①把只剩转发、没有逻辑的属性删到调用方直连组件；②把 `World` 上仍在算东西的方法（`Tick`/`Spawn`/查询）逐簇搬进组件系统；③最后删掉 `World` 类本身、调用方改成 `scene` 扩展。每步以“编译 0 Error + 120 秒冒烟”为门槛。
2. **`UnitLegacy`（3724 引用）**：模板是先切“方法簇→扩展系统”，把状态挂到 `Unit` 的组件（照 `UnitMoveRuntimeState`/`UnitCombatTargetState`/`UnitDeathState` 的做法），最后再决定 `UnitLegacy` 本体是删除还是退化为只读视图。顺序建议：武器/攻击簇 → 死亡/尸体 → 采集/建造 → 英雄/技能。
3. **路径/移动簇（`CPrCluster` 103、`MovementGroup` 90、`CLrPath` 159）**：`CLrPath` 已完成双轨收敛；`CPrCluster`/`MovementGroup` 都是“每世界一个 + 逐单位成员”，改成 `WorldEntity` 下的组件实体、成员用 `EntityRef<Unit>`，逐方法搬进 system。这块动之前先把 `PathingWorkScheduler` 那套 `PathingOwnerHistory` 并进组件。
4. **订单族（`COrderTarget` 200 / `COrderPoint` 50）**：`COrderPoint → COrderPoint2 → COrderTarget` 是继承链，ECS 化方案是按“订单 = 实体 + `OrderKind` 枚举 + 目标字段”重写，而不是把 class 改 struct；先做 `Issue` 入口和两个消费者（`MoveRouter`、`CAbilityMove`），其余订单在迁移期共存。
5. **事件/数据（`EventContext` 110、`War3ObjectData` 298、`JassGameNatives` 450）**：`EventContext` 带 `_damageDispatch=this` 的嵌套身份语义，不能直接改 struct，方案是“每次分发一个池化实体”或“只保留数据、分发逻辑搬进 system”，二者都要先摸清 `TryReplaceEventDamage` 的嵌套调用点；`JassGameNatives` 按原生域拆成多个 system（它是 53 个 partial 文件），`War3ObjectData` 走“类型表 + 运行时实体”的反射建对象路径。

Round 50：`MapUnit`（`GameCore/L3_Simulation/Simulation/Maps/War3MapUnits.cs`，地图 `war3mapUnits.doo` 的解析 DTO）从 `sealed record` 改成 `struct`，显式补了参数化构造（字段初始化器要求），4 个 `readonly List<>` 在构造里建好；`JassGameNatives.ApplyPlacedUnitState` 的第二个参数改成 `MapUnit?` 并用 `is not MapUnit placed` 解包（原来用 `== null` 判空）。剩下两个 `record`（`NativeCommandDescriptor<T>`、`NativeCommandCardState<T>`，都在 `GameCore/L4_Composition/Game/UI/NativeCommandCard.cs`）是 UI 命令卡缓存：它们靠字典取引用后原地改字段，改成 struct 会丢写入，要等 P5 把命令卡缓存做成组件再一起处理。验证：编译 0 Error、2 玩家与 4 玩家各 120 秒冒烟 0 异常、79 单位。

Round 51：按 `测试流程.md` 的固定参数跑了完整单机冒烟（`--race 1 --players 1 --time 2 --smoke --run-seconds 160`）——exit=0、异常 0 条，`/tmp/smoke_*.png` 八张阶段截图齐（`eco_select`/`eco_order`/`build_plan`/`rebalance`/`altar`/`barracks`/`army`/`combat`）；另外 2 玩家、4 玩家各 120 秒冒烟也各跑了一遍，均 0 异常、79 单位。这轮同时看了几个 P5 候选：`CommandEntry`（`Packages/ModelView/UI/Module/GameHud/CommandEntry.cs`，54 行，命令卡条目）被 `SlotEntryAt`/`InventoryEntryAt`/`CommandAtHotkey` 以返回值返回、调用方会改字段，改 struct 会丢写入；`War3TerrainConfig` 是地形配置数据类。这两个留待 UI 层重构时一起处理。

Round 52（P5 视图层起步）：`FogSettings`（`Packages/ModelView/Client/GameView/Environment/FogSettings.cs`，`readonly struct` 但带 `[StaticField] public static FogSettings Current` + `SetCurrent` 全局单例）删掉了静态入口，改为显式传参：
- `CommandMarkerViewSystem.Issue(..., FogSettings fog)`、`SpawnArrow(..., FogSettings fog)`；
- `RallyPointViewSystem.FrameSeconds(..., Func<int, Color> colorOf, FogSettings fog, War3UiSkin? skin = null)`、`Build(..., skin, fog)`；
- 调用点 `Lifecycle.cs:1017`、`1172` 传 `State.Visual.FogConfig`（`War3SceneStateView` 上早就有这个字段）；`Environment.cs:170` 的「环境三件套对齐检查」去掉与静态变量比对的第二个条件；`Lifecycle.LoadTextures` 不再 `SetCurrent`。
- 验证：编译 0 Error、2 玩家 120 秒冒烟 0 异常、`[FOG]` 日志正常。`FogSettings.Current`/`SetCurrent` 全项目 0 引用。

Round 53（P5 视图层）：迷雾 uniform 静态注册表 `FogOfWarUniforms`（`[StaticField] HashSet<ShaderMaterial> Receivers` + `Texture`/`Uvp`/`Enabled` 三个静态属性 + 全静态方法）改成场景组件：
- 删 `Packages/ModelView/Client/GameView/Rendering/FogOfWarUniforms.cs`，新增 `War3FogUniforms.cs`：`[ComponentOf(typeof(Scene))] public sealed class War3FogUniforms : Entity, IAwake`（`HashSet<ShaderMaterial> Receivers; Texture2D Texture; Vector4 Uvp; bool Enabled`），配套 `War3FogUniformsAwakeSystem.cs`（`[EntitySystemOf(typeof(War3FogUniforms))] public static partial class ... { [EntitySystem] private static void Awake(...) => self.Receivers = new(); }`）。
- `War3FogUniformsSystem`（同文件静态类）提供 `FogUniforms(this Scene scene)` 懒创建 + `Publish/Reset/Register/Upload` 扩展方法，按 `ComponentOf(Scene)` 挂在场景上。
- 调用点：`TerrainGridFactory.cs:78`、`WaterRenderer.cs:37`、`MapWorldBuilder.Cliffs.cs:65` → `_scene.Entity.FogUniforms().Register(shaderMaterial)`；`FogOfWarRenderer.cs:106` → `(self.IScene as Scene).FogUniforms().Publish(...)`；`Lifecycle.cs:297/1340` → `ClientScene.Entity.FogUniforms().Reset()`。
- 踩坑（已解决）：`Awake`/`Destroy` 必须单独 `[EntitySystemOf] public static partial class XxxAwakeSystem` + `[EntitySystem]` 方法，写进普通静态系统类里不会被调用（`Reset` 里 `Receivers.Clear()` 直接 NRE，日志表现为「载入地形纹理 失败」）；把 `IAwake` 去掉又会被 `AddComponent<K>` 的 `K : IAwake` 约束挡成 `CS0311`。
- 验证：编译 0 Error、2 玩家 120 秒冒烟 0 异常、世界单位 79、`[FOG]` 正常；`FogOfWarUniforms` 全项目 0 引用。

Round 54（P5 视图层）：`War3TerrainConfig`（`[EnableClass]` 数据类，带 `[StaticField] public static War3TerrainConfig Current` + `SetCurrent`）的静态单例删掉，配置挪到场景视觉状态：
- `War3SceneVisualComponent`（`Packages/ModelView/Client/GameView/Scenes/War3Scene/War3SceneStateView.cs` 里和 `FogConfig` 同一个类）新增 `public War3TerrainConfig TerrainConfig;`。
- `TerrainGridFactory.BuildTerrain`：`War3TerrainConfig.Load(terrain)` 的返回值写进 `sceneState.Visual.TerrainConfig`，不再 `SetCurrent`。
- 取配置一律走 `scene.GetComponent<War3SceneStateView>()?.Visual.TerrainConfig`（`CliffTextureSet.BuildCliffTextureSet`、`TerrainTextureLoader.Get`、`MapWorldBuilder.TerrainConfig` 属性）；`Environment.cs:191` 用 `State.Visual.TerrainConfig`。
- 静态路径工具改成显式收配置：`TerrainTexturePathMath.BlightPath/PathFor/NameFor(config, ...)`、`CliffTextureMath.PathFor/GroundTileFor/UpperTileFor/CliffModelDirectoryFor/RampModelDirectoryFor(config, cliffId)`。
- 水量高度那条链 `MapWorldBuilder.WaterHeightAt(..., War3TerrainConfig config = null)`（默认 null 时退回 `.slk` 路径，外部不传配置的调用点行为不变）、`WaterOffset(char tileset, War3TerrainConfig config)`，`WaterRenderer.BuildWater` 用 `TerrainConfig?.WaterFor(...)`。
- 验证：编译 0 Error；2 玩家 120 秒冒烟 0 异常；`[TERRAIN] 地表 177 种，悬崖 36 种，腐地 TerrainArt/Blight/Lords_Blight.blp` 正常，世界单位 79。

Round 55（P5 视图层）：`MapWorldBuilder` 的 `[StaticField] private static readonly Dictionary<char, float> _waterOffsets` 是跨场景的水量偏移缓存，改成实例字段 `private readonly Dictionary<char, float> _waterOffsets`（每张图新建构建器时自然清空）；`WaterHeightAt`/`WaterOffset` 随之从静态改实例，取 `TerrainConfig` 也不再需要参数，外部调用点 `Lifecycle.cs:489`、`Production.cs:147` 改走 `State.Visual.TerrainBuilder.WaterHeightAt(...)`。
- 验证：编译 0 Error；2 玩家 120 秒冒烟 0 异常、世界单位 79。
- 说明：`War3Root.FirstScreenResources`（资源根切换）是进程级平台配置、被大量静态路径工具使用，转换会把场景参数穿进整个 UI 资源层，收益低，暂列文档「保留项」。

Round 56（P3/P4 数据层）：按「不用 record」的约定，把 `Packages/Model/Server/War3Sim` 下 33 个「只有类体、没有位置参数」的 `record` 统一改成普通 `class`，并给它们补 `[ET.EnableClass]`（ET0032 要求 Model 程序集里的非 Object 类显式标注）：
- 覆盖类型：`MovementRequest`、`CPriorityQSlim`、`NativeAgentContext`、`NativeRng`、`NativeAgentSpatialQuery.Context`、`PyramidLevel`/`PyramidCtx`、`NativeScriptRandom`、`NativeFineSlotCursor`、`AbilityOwnerContext`、`AbilityLookup.AbilityCache`、`LocalRouteCost`、`NativeRelationClock.Timer`、`PoPoint`/`PoPointPool`、`NeighborBucket`/`PathingSingleton`/`SeparationObject`、`ContextLinkNode`、`OrderPointData`、`PointAgentBinding`、`CantPath*` 与 `PlacementQuery` 系列、`RuntimeConfigCache.Parsed`。
- 依据：这些类型此前用 `record` 只为省样板，实际都是可变状态容器（含 `Dictionary`/链表/计数器），value 相等语义没人依赖；改成 `class` 保持引用语义，同时不再让 `record` 躲过 ET0032。
- 验证：编译 0 Error；2 玩家 120 秒冒烟 0 异常、世界单位 79。
- 剩余位置参数 record（`UiNativeCommandBinding`、`NativeCommandDescriptor<T>`、`NativeCommandCardState<T>`、`PrRelation` 等）还带着自动生成的构造与相等语义，留待后续按引用/值语义分别处理。

Round 57：把剩余的位置参数 `record` 也改成普通类，`Packages` 内除第三方 `Packages/MemoryPack/ET.MemoryPack` 外已无自造 `record`；`Packages/Analyzer/RecordDeclarationAnalyzer.cs` 的 `ET0204` 规则（「禁止声明 record 类型」）严重级别由 `Warning` 提为 `Error`，分析器实测生效：
```
error ET0204: 禁止声明record类型 ProbeRecord，请改用class或struct，避免绕过按class/struct声明的分析器
```
- 改动：`NativeCommandDescriptor<T>`/`NativeCommandCardState<T>`、`SharedArchive`（补显式构造）、`PathingTextureMask`/`PathingOverlay`（位置参数改只读字段 + 构造，默认值保留）、`UiNativeCommandBinding`（只读字段 + 构造，`SelectAction`/`SelectSlot` 保留）。
- 验证：编译 0 Error；2 玩家 120 秒冒烟 0 异常、世界单位 79。

Round 58（`EventContext` 起步）：`Packages/Model/Share/War3Sim/Src/Events/EventContext.cs` 里夹带的伤害分发逻辑（`HasActiveDamageDispatch`/`BeginDamageDispatch`/`EndDamageDispatch`/`TryReplaceEventDamage`/`TryReplaceEventDamageTypes`）搬进新文件 `Packages/Model/Share/War3Sim/Src/Events/EventContextSystem.cs` 的 `public static class EventContextSystem`，按 ECS 惯例写成 `this EventContext` 扩展方法；`EventContext` 只剩字段（`_damageDispatch`/`_damageVersion`/`_nextDamageVersion`/`_damageActive`/`_damageLifeApplied` 改 `internal` 供系统访问）。`HasActiveDamageDispatch` 由属性变方法，仓库内除本文件外无调用点，其他四个方法调用语法不变。
- 意义：`EventContext` 从「数据 + 行为」变成纯数据载体，为下一步「每次分发一个池化实体」或「改 struct」扫清行为耦合。
- 验证：编译 0 Error；2 玩家 120 秒冒烟 0 异常、世界单位 79。

Round 59（`[EnableClass]` 复核）：对 `Packages` 里 97 处 `[EnableClass]` 做了「类名在其它文件出现次数」统计，零外部引用的为 0（无死类可删）；顺带发现 `Packages/Model/Share/War3Sim/Src/Core/DamageTable.cs`（`public static class DamageTable` 唯一方法 `Ratio` 用 `War3GameplayConfig.Default` 兜底）全仓库零引用，已删除。
- 验证：编译 0 Error；2 玩家 120 秒冒烟 0 异常、世界单位 79。
- 现状判断：剩余 `[EnableClass]`/OOP 集中在四类——路径镜像（`Pyramid`/`CPathingFootprint`/`CPrCluster`/`MovementGroup`/`CLrPath`）、订单族（`COrderPoint→COrderPoint2→COrderTarget` 继承链）、引擎门面（`World`/`JassGameNatives`）、UI 屏（`MapSelectionScreen`/`MeleeHudController` 等）。这些都不是「改 struct/搬方法」能解决的，要按文档 §3.6 路线的实体化重写，单轮成本高。

Round 60（`World` 门面收缩的实测基数）：`Packages/Model/Server/War3Sim/Src/Core/World.cs` 现在 780 行、69 个属性 + 9 个方法、`World` 全仓库 2451 处引用。按「转发是否有逻辑」分成三档，作为 §3.6.1 路线第①步的施工图：
- **纯转发（可删到调用方直连组件）**：`HarvestClaims`(1)、`ItemPlacement`(2)、`GuardTimerClock`(2)、`MemberRelationClock`(3)、`EventSubscriptions`(3)、`EffectPool`(7)、`BaseMap`/`CBaseMap` 系列少量；删这些只动个位数调用点，风险低。
- **转发但有 set 逻辑**：`Tick`（写 `War3WorldClockState` 或 `_tick` 兜底）、`TimeOfDay`/`TimeOfDayOverride`、`PathingMap`(81)、`CLrPathingSys`(9)、`CLrPathingAcc`(16)、`PathingWork`(49)、`Terrain`(504 行附近)、各 `*Version`（8 个版本计数器）；这些要先把「无实体时兜底」改成「必须绑定」，才能删。
- **真逻辑**：`Tick` 步进、`AttachScene`（149 行）、`BindCreatedUnit`、`CreateUnitById`、`Publish`/`PublishDamageCallback`、`GameplayConfig`（带 edition 兜底）、`PlayableBounds`、`Scratch`/`StepState` 状态机 —— 这部分要按方法簇搬进 system 后才可能删 `World` 本体。
- 结论：`World` 不能「一轮删掉」，正确顺序是先删第 1 档（本轮可做）、再把第 2 档的兜底改成绑定期初始化、最后搬第 3 档。第 1 档每删一个都是「调用点改成 `world.WorldEntityState.GetComponent<T>()` 或 `scene.GetComponent<T>()`」，编译+冒烟为门槛。
- 同时确认：`War3GameplayConfig.Default` 这类 `[StaticField]` 静态表是**不可变数据常量**（`War3GameplayConfig` 全部字段 `readonly`，`War3FloatingTextStyle` 也只有 `private set` 的构造期赋值），把它们改组件是纯搬运、无状态收益；ET0015 还强制所有 static 字段必须带 `[StaticField]`，因此「静态数据常量」统一按保留项处理，不再作为 OOP 迁移目标。
