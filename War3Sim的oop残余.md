# War3Sim OOP 残余与 ECS 化计划

适用范围：`Launcher/Packages/Model/Server/War3Sim` 与 `Launcher/Packages/Model/Share/War3Sim`（含 Hotfix 系统）。

迁移规则：
- 数据类 → ET `Entity/Component`（`[ComponentOf(...)]`，字段进组件，构造期状态用 fallback + `AttachScene` 刷入）。
- 行为类 → `[EntitySystemOf]` 系统；跨模块通知 → `EventSystem.Publish + AEvent`（Hotfix `[Event]`）。
- 每批必须"新增 Entity/Component/Event 并改旧代码"，不允许只改旧代码或空跑计数。
- 每批保持：`dotnet build Launcher.csproj` 0 错误；headless 600 帧 0 异常。

## 当前度量（2026-12-09 实测）

- `[EnableClass]`：**51**（Server/War3Sim 42 + Share/War3Sim 9）。
  口径：`grep -rn "\[EnableClass\]" Packages/Model/Server/War3Sim Packages/Model/Share/War3Sim --include=*.cs | wc -l`
- `record` 声明：**109**。
  口径：逐行匹配 `record (struct|class)? 名称`，跳过注释行。
- 静态 `Action/Func` 字段：**0**（已达成；`War3UnitBridge.CaptureWaveDamage` 是返回 `Func` 的静态方法，不计）。
- `Ports`：**3 目录 11 文件**（`Share/War3Server/Server/Ports` 4、`Share/War3Sim/Ports` 5、`Share/War3Sim/Src/Ports` 2）。
- CCD001：`.editorconfig` 仍 `severity = none`；真实环 **4** 条（Locust/Meld/AutoCast/Archive，MpqArchive 环已断）。

## 终态

`[EnableClass]` 0、`record` 0、`Ports` 0、静态委托字段 0；`Ability`/`COrder`/`UnitLegacy` 继承体系拆除；删除 `.editorconfig` 的 CCD001 抑制段。普通行为类不要求清空，但不得再挂 `[EnableClass]` 逃生口。

## 已完成（不再列入本计划）

- Effect 行为族组件化：第 238–288 轮把 30+ 个 `Effect` 子类改为 Scene 组件 + 系统/事件；`World.Effects` 仅剩表现载体 `SpecialEffect`/`MissileEffect` 族。
- G4 `Component` 基类层：9 个自研子类全部转 ET 组件，`Src/Components/Component.cs` 与 `_allComponents` 驱动已删。
- 静态委托字段清零；`UnitLegacy` 数据面全部组件化；Pathing 记录类多批转 `readonly struct`；Jass 句柄全部实体化（最后一批 `ItemRef` 于第 306 轮完成）。
- 第 85–293 轮流水账已从本文件移除，需要细节时查 git log。
- 第 294 轮：`World.DamageMembers.cs` 的 `OrderedDamageMembers` 转 Scene 组件 `War3DamageMembers` + `War3DamageMembersOps`。
- 第 295 轮：事件层订阅表转 Scene 组件 `War3EventSubscriptions` + `War3EventSubscriptionsOps`（`List<War3EventSubscription>` 单表 + 缓存快照，按注册序号保序派发）；删除 `EventReceivers.cs`、`Trigger.cs`、`War3EventBusState.cs` 与 `EventBus.Register`，`EventBus` 仅剩 4 个转发方法。
- 第 296 轮：`NativeCommandCardView` 的槽位/菜单状态转 Scene 组件 `War3CommandCardViewState` + `War3CommandCardViewOps`，`War3CommandCardContextState.View` 字段删除，重置时一并 Dispose。
- 第 297 轮：`PlayerState` 转 Scene 子实体（`[ChildOf(typeof(Scene))] Entity, IAwake<int>`，`Player(int)` 用 `Scene.GetChild`/`AddChildWithId` 寻址，`Awake` 进 `PlayerStateSystem`）；`Number` 取代 `Entity.Id` 冲突的玩家号；`_playerStates` 字典消除，玩家状态随 Scene 生命周期清理。
- 第 298 轮：`TextTagRef` 转实体（`[ChildOf(typeof(War3TextTagRegistry))] Entity, IAwake`），新增 Scene 组件 `War3TextTagRegistry` + `War3TextTagOps`（Create/Destroy/Collect，寿命推进从 `Environment.GetTextTags` 移入）；`_textTags` 列表删除。注意该句柄当前无创建调用方（JASS 侧未接），仅编译期验证。
- 第 299 轮：`MinimapIconRef` 转实体（`War3MinimapIconRegistry` + `War3MinimapIconOps`，按环境 id 寻址），`_minimapIcons` 字典删除。
- 第 300 轮：`DestructableRef` 转实体（`[ChildOf(typeof(War3DestructableRegistry))]`，`AddChildWithId(creationNumber+1)` 按键寻址），新增 `War3DestructableRegistry` + `War3DestructableOps`（Create/Find/All/Clear）；`_destructableRefs`/`_destructableRefsById` 删除，`InitializeDestructables`/火山句柄/树成员注册改走注册表。`_rejectedTrees` 改存 creationNumber，`War3Volcano.Destructable` 改 `EntityRef`。实景 1093 棵树全部实体化，play 10 秒无异常。
- 第 301 轮：`LightningRef`/`UbersplatRef`/`ImageRef`/`CameraSetupRef` 转实体（`[ChildOf(typeof(War3EnvironmentHandleRegistry))] Entity, IAwake`），`Id`→`Number`；新增 `War3EnvironmentHandleRegistry` + `War3EnvironmentHandleOps`（Create/Find/All/Destroy）；`_lightnings`/`_ubersplats`/`_images` 删除，创建/销毁/视图遍历改走注册表；`CreateCameraSetup` 改走 Ops。`EnableClass` 71→67。
- 第 302 轮：`QuestRef`/`QuestItemRef`/`DefeatConditionRef` 转实体（Quest/Defeat 挂 `War3QuestRegistry`，QuestItem 挂 QuestRef 作子实体，`Quest` 由 `Parent` 派生）；新增 `War3QuestRegistry` + `War3QuestOps`；`QuestRef.Items` 列表删除，任务项走 `Children.Values.OfType<QuestItemRef>().OrderBy(Id)`；`_quests`/`_defeatConditions` 删除。
- 第 303 轮：`TimerRef` 转实体（`[ChildOf(typeof(War3TimerRegistry))] Entity, IAwake`，回调不放实体，改由 `War3TimerRegistry.Callbacks` 按 timer.Id 存 `Delegate`，避免 ET0010 禁止实体类委托字段）；`_timers` 列表删除，`ActiveTimerCount`/`CreateTimer`/`DestroyTimer`/`ResumeTimer`/`AdvanceTimers` 全部走 `War3TimerOps`，`ExpiredTimer` 改 `EntityRef<TimerRef>` 字段。
- 第 304 轮：`SoundRef` 转实体（`[ChildOf(typeof(War3SoundRegistry))] Entity, IAwake`），新增 `War3SoundRegistry` + `War3SoundOps`（Create/SetFade/TryGetFade/All/Destroy）；`_sounds` 列表与 `_soundFade`（`Dictionary<SoundRef,...>`）删除，淡入淡出参数改由注册表按 `sound.Id` 存 `SoundFadeParams`；创建/停止/销毁/`StepSoundPlayback` 全走 Ops。build 0、smoke 0 异常、play 10 秒 11 次 SIM-CAST。
- 第 305 轮：`StockEntry` 转实体（`[ChildOf(typeof(War3StockRegistry))] Entity, IAwake`，去掉带参构造）；新增 `War3StockRegistry` + `War3StockOps`（Create/UnitStocks/ItemStocks/UnitTypeSlots/ItemTypeSlots/SetAll*/RemoveShop/Clear），持四张 `Dictionary<int, EntityRef<StockEntry>>` 表和槽位表；`_unitStocks`/`_itemStocks`/`_unitTypeSlots`/`_itemTypeSlots`/`_all*TypeSlots` 与两个未使用的全局表删除，`AddConfiguredStock`/`VisibleItemStock`/`ConsumeStock`/`PurchaseUnit`/`PurchaseStock`/`StepStocks`/`GetStockView`/`SellInventorySlotToShop`/`ReleaseUnitHandles` 全部改走 Ops；build 0、smoke 0 异常、play 10 秒 11 次 SIM-CAST。
- 第 306 轮：`ItemRef` 转实体（`[ChildOf(typeof(War3ItemRegistry))] Entity, IAwake`，`Id`→`ItemId`，删除 `IEquatable`/`GetHashCode`/`ToString`）；新增 `War3ItemRegistry` + `War3ItemOps`（Create/Register/Deregister/Find/ItemEntities/Inventory/SetSlot/Trim/HasInventory/MarkConsuming 等），注册表持 `Dictionary<int, EntityRef<ItemRef>> ById`、`Dictionary<UnitLegacy, List<EntityRef<ItemRef>>> Inventories`、`HashSet<long> Consuming`；`_itemRefsById`/`_inventories`/`_consumingItems` 删除，`Inventory` 改为 Ops 快照 + `Trim`/`SetSlot` 写入，订单类与 `ItemUseRequest` 的 `ItemRef` 字段改 `EntityRef<ItemRef>`，`ItemView.Ref` 同步；build 0、smoke 0 异常、play 10 秒 11 次 SIM-CAST。JASS 句柄族清零。
- 第 307 轮：`CollisionRecord` 转实体（`[ChildOf(typeof(War3CollisionState))] Entity, IAwake`，字段保持可变）；四张 cell 数组与空桶池改为 `List<EntityRef<CollisionRecord>>`，`_records` 改 `Dictionary<UnitLegacy, EntityRef<CollisionRecord>>`；`AddUnit`/`RemoveUnit`/`OnUnitShapeChanged`/`OnUnitMoved`/`BeginQuery`/`FindCollisionInLayer`/`FindSweptCollision` 全改走 `EntityRef`，移除单位时 `Dispose` 记录实体。build 0、smoke 0 异常、play 10 秒 11 次 SIM-CAST。
- 第 312 轮：`PlacementItemOrder`（`JassGameNatives.ItemUsePlacement.cs` 里私有嵌套 `COrder`，持有 `Func<ItemRef,float>`/`Func<UnitLegacy,ItemRef,bool>` 委托）改组件+系统——新增 `[ComponentOf(typeof(Scene))] War3ItemPlacementState` 与 `[ChildOf(typeof(War3ItemPlacementState))] War3ItemPlacementJob : Entity`（`Owner/Unit/EntityRef<ItemRef>/Point/Range/Move/Started`，不再持委托），`War3ItemPlacementOps.Enqueue` 取代 `unit.ForceIssue(new PlacementItemOrder(...))`，`World.StepCore` 末尾调 `War3ItemPlacementOps.Tick` 逐帧驱动 `MovementExecution`（取消条件：物品移除/换主/单位死亡/被网/不可移动/冷却中；到达判定复用原式 `max(0, dist - CollisionSize) <= range`；成功/中断分别 `OnEnd(false/true)`）。build 0、Godot headless 600 帧 exit 0/0 异常、`--play test.gmap --run-seconds 10` exit 0/0 异常/11 次 SIM-CAST。该路径未被现有对局触发，语义按原 `Execute` 逐条保留。
- 第 311 轮：清理不可达 OOP 壳——`TurnIntegrator`（实例状态+`Tick`，除自身静态表外无实例化）改为 `static class TurnRateTable`（原 64 项速率表与阈值原样保留，`NativeAngularState` 的引用同步改名）；`NativeRelationEventProducer` 删除，`Event` 结构与 `SignalEventId/QueueEventId` 常量内联进 `NativeRelationClock`，`ApplyEvent(in Event, ...)`。build 0、Godot headless `--play test.gmap --run-seconds 10` exit 0、0 异常、11 次 SIM-CAST。本批为纯死壳清理、无新增 Entity/Component，剩余类均受创建时序/继承链阻塞（`FogOfWar` 在 `ConfigurePathing` 先于 Scene 创建、`NativeRelationClock` 被按单位 `new`、`Weapon`/`War3ObjectData` 有 62/293 处引用、`MovementExecution` 依赖 `COrderPoint` 订单链）。
- 第 310 轮：`GameSession` 由门面类改 `[ComponentOf(typeof(Scene))]` 实体组件（`GameSession`），所有选择/指令/推进方法迁到 `[EntitySystemOf(typeof(GameSession))] GameSessionSystem` 扩展方法，`WorldHostBridge.Session` 改为 `EntityRef<GameSession>` 并在 `AttachSession`（`War3ServerSimWorld.Create` 里 `AttachScene` 之后）创建；实体不能持有委托，`JassFactory/SelectionChanged/SelectionAck/OrderAck` 收进 `GameSessionSinks` struct；`GameSessionCommandArt.DisabledArt` 作为 UI 侧公开门面替换原静态方法，4 个 ModelView 调用点改用它。build 0、smoke 0 异常、play 10 秒 11 次 SIM-CAST。
- 第 309 轮：`MapInfo` 由 class 改可变 struct（`MapInfo()` 构造初始化 `Players`/`Forces`/`FogHeight`/`FogColor`/`WaterVertexColor`），`MapHeader`、`OrderQueue` 去掉多余 `[EnableClass]`；所有 `MapInfo` 空值语义改为 `MapInfo?`（`ParseMapInfo`、`MapSource.Info`、`FogSettings.FromW3i`、`War3WaterConfig.MapBaseColor`、`WeatherSystem`、`MapCompatibilityNotice`、`MapSelectionScreen.ApplyMapVersion` 等），`ResolveTrigStrings` 改为 struct 副本回写。build 0、smoke 0 异常、play 10 秒 11 次 SIM-CAST。
- 第 308 轮：`WorldUnitCollection` 转 Scene 组件 `War3WorldUnits`（`[ComponentOf(typeof(Scene))] Entity, IAwake { List<UnitLegacy> Items }`），`War3SimUnitComponent.WorldUnits` 改 `EntityRef<War3WorldUnits>`；`World.Units` 返回 `List<UnitLegacy>`，附加场景前用 `_unitsFallback` 承接、`AttachScene` 迁入组件；删 `War3DamageMembers.ExperienceOrderVersion`、`World.RepulseMembers` 的 OrderVersion 比较，排序改用 `Units.IndexOf`。build 0、smoke 0 异常、play 10 秒 11 次 SIM-CAST。

## G1 剩余 EnableClass（54，按风险排序）

| 批次 | 范围（类名） | 数 | 做法 |
| --- | --- | --- | --- |
| G1-E 事件层（收尾） | `EventContext` | 1 | 订阅表已实体化（第 295 轮）：`War3EventSubscriptions` 组件持 `List<War3EventSubscription>`，`EventBus` 只转发；`Trigger` 零调用方已删。剩余 `EventContext`：`MemberwiseClone` 快照、`_damageDispatch=this` 自引用与 `Health` 伤害派发里真实的 `Rent/Recycle` 租借使 struct 化不可行，需按 JASS 事件线程一起迁（entity 化），暂缓 |
| G1-M 地图/配置/资源 | `TerrainData`、`TerrainGrid`、`War3ObjectData`、`War3TypeData`、`GameDataSource`、`MpqArchive`、`War3ArchiveLease`、`War3ResourceManager`、`ResourceArchive`、`CampaignMapJsonContext` | 10 | 地图会话/资源加载改为 Scene 组件 + 系统；`TerrainData` struct 化代价已探明（约 20 处签名），先拆 `IWar3GameHost`/`MapSource` 的 Terrain 传递再 struct |
| G1-F 雾 | `FogOfWar`、`CircleCoverage` | 2 | `FogOfWar` → Scene 组件（已有 `War3FogState`），`CircleCoverage` → struct |
| G1-S 单例/门面/数据 | `PlacementItemOrder`、`JassGameNatives`、`Weapon` | 3 | 门面拆进 Scene 组件；`Weapon` 数据进 Unit 组件 |
| G1-O 订单/技能继承族 | `Ability`、`TargetAttackExecution`、`CAbilityMove`、`PointAttackExecution`、`CAbilityAttack`、`CAbilitySleepAlways`、`COrderPoint`、`COrderPoint2`、`COrderTarget`、`UnitLegacy` | 10 | 先拆 `MovementExecution : COrderPoint`；`Ability`/`OrderQueue` 数据面进 Unit 组件、执行进系统；`UnitLegacy` 最终降为纯门面（转发到组件） |
| G1-P Pathing/NativeMirror（最后） | `CMoveReq`、`CPathingFootprint`、`PathingWorkScheduler`、`CPrClusterGroup`、`CPrCluster`、`MovementGroup`、`CBaseMap`、`CLrPath`、`CPoPos`、`NativeAgentSpatialQuery`、`Pyramid`、`CellRecordTable`、`CellRecordTable.Record`、`PathCursor`、`TurnIntegrator`、`PrRelation`、`NativeRelationClock`、`NativeRelationEventProducer`、`MotionHost`、`TaskOwner`、`SearchEngine`、`SimWorld`、`CAgent`、`NativeAgentHandleTable<T>`、`CLrPathingAcc`、`CLrPathingSys`、`World`（MovementEvents partial） | 27 | 大行为类，逐个子系统搬进 Scene 组件的 `[EntitySystemOf]` 系统；`CellRecordTable.Record` 因继承保持 class，待记录表改值结构后处理 |
| G1-X Effect 基类 | `Effect` | 1 | 见下方 Effect 族 4 批，迁完删 `Effect`/`MissileEffect` 基类 |

## 待办：Effect 族（4 批）

1. `SpecialEffect` → Scene 组件 `War3SpecialEffect` + `War3SpecialEffectSystem`（Step 进系统，`Visual*` 属性→渲染映射）。
2. 弹道族（`AbilityMissileEffect`/`AbilityLineMissileEffect`/`Projectile`/`RuntimeLavaBirthMissile`/`RuntimeStampedeMissile`/`RuntimeDarkSummoningTransit`/`ChainLightningBeamEffect`）→ 组件 + `War3MissileSystem`，插值状态（`CapturePreviousState`/`RenderPos`）进组件。
3. `World.Effects` 的 `List<Effect>` → Scene 组件下属实体列表，删每帧 `Step` 循环。
4. 删 `Effect`/`MissileEffect` 基类与 `[EnableClass]`；`SpecialEffect` 的 Japi 矩阵、动画 seek（D-FX-02/03）、`SafeDelete` 语义逐字段搬运不改行为。

**SpecialEffect 试点结论（第 293 轮）**：适配器路线不可行。`SpecialEffect` 不是 Entity 且不在 `[EntitySystemOf]` 系统里，`scene.GetComponent/AddComponent` 被 ET0014 拦下；可行路线是 `World.AddEffect` 只发 `War3SpecialEffectAttach { Effect }`，Hotfix 侧 `[EntitySystemOf(typeof(Scene))]` 的 `[Event]` 处理器建组件并回填 `EntityRef`。

## G2 record 清理（109 条声明）

- 热点：`CollisionSystem.cs` 64、`World.Spatial.cs` 38、`RallyPointPolicy.cs` 35、`NativeAgentSpatialQuery.cs` 20、`Pyramid.cs` 14、`NativeUnitSpatialRegistration.cs` 12、`NativeCellQuery.cs` 10。
- 转换前先查相等性比较、字典键与反射使用；`CellRecordTable.Record`、`Ability`/`Buff` 继承族不能转 record。
- 有显式构造/`IEquatable` 先例可直接改 `readonly struct`（`PathResult`、`SettlementKey`、`NativeCommandSlotView`、`PyramidCellRecordSource`）。

## G3 CCD001（4 条真实环）

1. `LocustAttackOrder.Execute ↔ RuntimeLocustSwarmAgent`（含 Return 变体）。
2. `MeldOrder.OnStart ↔ RuntimeShadowMeldAbility`。
3. `UnitAutoCastScheduler.Advance ↔ UnitLegacy.ForceIssue/StepPrelude`。
4. Archive 长链（`MpqArchive` 环已断，剩余 `War3ArchiveLease`/`War3ResourceManager` 部分）。
逐条断环后把 `.editorconfig` 的 `CCD001.severity = none` 删除。

## 迁移约束与先例（务必先读）

- `COrderPoint` 被 `MovementExecution`（约 1400 行）继承；`COrderPoint2` 经 `NativePatrolInitialization.CreateCycle` 产出、按引用使用。必须先拆继承才能迁移。
- `TerrainData` struct 化需跨客户端约 20 处签名（`MapSource.Terrain`、`MapWorldBuilder.Terrain`、`IWar3GameHost.GetTerrain()` 等），单轮做不干净。
- Buff 子类是主构造函数时不能批量插显式 ctor（CS8862/CS0506），第 199/203 轮的整批脚本已回退。
- `Stats`/`Health`/`Death` 在单位注册前就被写入字段（`UnitFactory.InitializeTypeTransform` 等），转组件前需要"注册前挂起队列"或延后到 `UnitAdded`。
- `UnitIdentity`（模拟身份镜像）与 `Identity`（能力判定分类/目标上下文）字段不重合，不能合并。
- `Trigger`/`TimerRef` 等 JASS 可见对象必须保留引用身份与句柄 id，只能整体句柄表实体化，不能改 struct。

## ET 机制要点（test/ET/Book 3.3/3.4/4.1/5.6 摘要）

- 一切皆 Entity：数据挂 Entity/组件，Entity 可挂 Component、Component 可挂 Component；逻辑写在 Hotfix 的 `[EntitySystemOf]` 扩展方法里，Entity 类本身保持无方法（数据与逻辑分离）。
- 组件生命周期：`Awake`（创建后一次）→ `Start`（首次 Update 前）→ `Update`（每帧）→ `Destroy`（Dispose）；`Change` 需手动触发。对象池复用靠 `InstanceId` 判断异步回调是否失效。
- 事件：组件生命周期事件 + 普通 `AEvent`（`EventSystem.Publish`，可多次订阅），用于模块解耦（如血量变化→头像/UI 各自订阅）。我们迁移跨模块通知时用 `AEvent`，替换自研 `EventBus` 订阅表。
- 数值：不要为每个属性写 `X/XBase/XAdd/XPct` 字段，用 `Dictionary<int,int>` 按 `NumericType` KeyValue 存值，公式统一 `(Base+Add)*(100+Pct)/100`；`Weapon`/`Stats` 这类数值组件按此设计。
- 组件可热插拔：数据只在需要时挂（如 `ItemsComponent` 只挂有背包的单位），对应我们把 `OrderedDamageMembers`/`War3FogState` 等按 Scene/Unit 挂载。

## 验证方式（固定）

- 构建：`cd Launcher && dotnet build Launcher.csproj`（全量，勿用 `-p:BuildProjectReferences=false`）。
- 冒烟：`"/Applications/Godot_mono.app/Contents/MacOS/Godot" --headless --path Launcher --quit-after 600 "res://test/map_gmap/test.gmap"`，`Exception|ERROR` 计数为 0。
- 行为探针：临时 env 开关 + `War3SimWorldStarted`/`World.StepCore` 钩子，跑完即删。
- 计数写回本文件：每批结束更新"当前度量"与对应批次剩余数。
