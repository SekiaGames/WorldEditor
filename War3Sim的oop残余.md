# War3Sim OOP 残余与 ECS 化计划

适用范围：`Launcher/Packages/Model`、`Launcher/Packages/ModelView`、`Launcher/Packages/Hotfix`、`Launcher/Packages/HotfixView`（四个包根全量）。

迁移规则：
- 数据类 → ET `Entity/Component`（`[ComponentOf(...)]`，字段进组件，构造期状态用 fallback + `AttachScene` 刷入）。
- 行为类 → `[EntitySystemOf]` 系统；跨模块通知 → `EventSystem.Publish + AEvent`（Hotfix `[Event]`）。
- 每批必须"新增 Entity/Component/Event 并改旧代码"，不允许只改旧代码或空跑计数。
- 每批保持：`dotnet build Launcher.csproj` 0 错误；headless 600 帧 0 异常。

## 验证纪律（第 92 轮起）

- 构建验证只看 `dotnet build` 退出码和完整 `error ` 行（含 `ET*` 分析器错误）；只 grep `error CS` 会让分析器错误静默通过，游戏实际跑旧 DLL。
- 2026-12-11 第 92 轮修掉从第 39 轮起积压的分析器错误前，多轮冒烟跑的都是旧 DLL，结论作废。

## 完成度评估（第 91 轮复核）

服务端（`Model/Server` + `Hotfix/Server`）的 ECS 化已经收口，证据：

- **子系统 1–7**：命令队列 `OrderQueue`（第 8 轮）、COrder 族（第 11–30 轮）、能力/武器（第 27–43 轮）、路径移动 `CLrPath`（第 51–85 轮）、World 门面（第 46–58 轮）全部完成；`UnitLegacy` 只余字段与 ref 转发属性（各 partial 合计 1783 行），查询与转发方法在第 89–90 轮迁到 `UnitLegacyQuerySystem`/`UnitLegacyFacadeSystem`。
- **剩余 `[EnableClass]`**（第 93 轮按文件数复核）：Model 40 个文件、ModelView 33 个文件、Hotfix 0。Model 侧的剩余项经逐个核对属于数据/格式层（`War3ObjectData` SLK/TXT 合并结果、`War3ResourceManager` 一次性 `IDisposable` 句柄、`TerrainGrid` 网格数据 + 纯查询）或算法状态（`NativeMirror` 的 A* 搜索器/金字塔/游标），包成组件只会更慢，不迁（G1-M 行有完整依据）。
- **G1-S（`JassGameNatives`）**：10469 行但已按域切成 50 多个 partial（平均约 130 行），且 JASS 虚拟机按名字把原生函数绑到实例（`WorldHostBridge.cs:131`），转静态系统会断掉脚本绑定，保持门面 + 状态组件即可。
- **真正未做的只有 G1-MV1**：客户端 62 个表现/交互类（渲染、输入、面板、表现缓存），headless 冒烟覆盖不到，需要 Godot 真机跑一轮才能验证；这也是后续唯一还值得投入的批次。

验证基线（第 93 轮）：`dotnet build` 0 error；160s 单人冒烟 0 异常（金 10130/木 720/农民 6/建筑 4/部队 13）；200s 双人冒烟 0 异常（金 13445/木 620）。第 91–92 轮另迁出 `UnitLegacy` 的订单/集结点/信息面板 10 个方法与换类型/炮塔注视 6 个方法。历史基线（第 91 轮）：`dotnet build` 0 error；160s 单人冒烟 0 异常（金 10130/木 720/农民 6/建筑 4/部队 13）；200s 双人冒烟 0 异常（金 13445/木 620）。每轮冒烟口令见「验证方式」。

## 已提交的 ECS 基线（Launcher 1f4f34df）

- 服务端端口目录 `Ports` 全部退役：`IGameTableSource`/`IMapFileSource`/`IResourceSink`/`IAudioPort`/`ICameraPort` 与 `War3ServerAudioPort`/`War3ServerCameraPort`/`War3ServerEconomySink` 删除，改成 `War3ServerAudioStateComponent`/`War3ServerCameraStateComponent`/`War3ServerSoundTableComponent` + 对应 `*Ops` 静态扩展（组件即数据，Ops 即逻辑，符合 EC 分离）。
- `War3ServerRuntime.ClientSender` 静态全局退役，服务端下发改 `EventSystem.Instance.Publish(server, new War3ServerClientSend{...})`，由 `Hotfix/Server/War3Server/World/War3ServerClientSend_Forward.cs` 转发。
- `War3UnitSound` 从普通类转 `Entity`（`[ChildOf(typeof(War3AudioView))]` + `EntitySystemOf` 的 `Awake`），音效缓存由 `Dictionary<string, War3UnitSound>` 改 `Dictionary<string, EntityRef<War3UnitSound>>`；`SoundEntry` 转 struct。
- 未提交、已作废的部分：分析器改动、`[EnableClass]` 批量删除、`record` 批量转 class/struct、给旧类补 `ET.Object` 基类——这些只是把 OOP 换个壳，不算 ECS 化，Launcher 已还原。

## 转 Entity 的硬约束（ET 分析器实测）

第 415 轮把音频子系统转组件时踩到三条，写进来当作后续批量迁移的检查单：

1. `ET0006`：Entity 类内部**不能声明任何方法**（含 `private`/`static` 辅助方法、属性访问器）。逻辑必须全部搬到 `[EntitySystemOf(typeof(X))]` 的静态类里，写成 `this X self` 扩展方法。`War3AudioSystem` 的 22 个成员方法（含 `Decibels`/`Now`/`Exists` 这类静态工具）全部迁进 `War3AudioSystemSystem`，调用方用 `War3AudioSystemSystem.Decibels(...)`。
2. `ET0111`：成员字段类型不能直接是 Entity，必须 `EntityRef<T>`；`EntityRef<T>` 与 `T` 之间有双向隐式转换，字段改 `EntityRef` 后 `self._x.Entity.SomeExt()` 仍可用，但 `_x?.Method()` 要改成 `_x.Entity?.Method()`（`EntityRef` 是 struct，`?.` 不成立）。
3. 嵌套的辅助类（如声部 `Voice`）移出 Entity 后仍是普通类，需要 `[EnableClass]`；它是池记录不是实体，保持带标签即可，不要为清标签硬转 struct。
4. `ET0001`：`Entity.AddChild<T>()` 要求 `T` 标了 `[ChildOf(typeof(父实体))]`（只标 `[ComponentOf]` 不够）。
5. `ET0025`：`[EntitySystem]` 方法只能放在标了 `[EntitySystemOf(typeof(T))]` 的静态类里。
6. 第 447 轮教训：`MapSource` 这类被 40+ 处 `State.World.Entity.Map.X` 直接读的类，实体化要连判空/赋值/`?.` 一次改完；先只改声明会滚出 230 条错误，单轮做不完就先别开。

## 当前度量（2026-12-10 实测，Launcher 工作区）

- `[EnableClass]`：**97**（2026-12-10 实测，四包根）。
  - Model 54，ModelView 43，Hotfix 0，HotfixView 0。
  口径：`grep -rnE "\[(ET\.)?EnableClass\]" Packages/Model Packages/ModelView Packages/Hotfix Packages/HotfixView --include=*.cs | wc -l`
- `record` 声明：**57**（Model 56、ModelView 1），**`record struct` 已清零（0）**（口径 `grep -rnE '^\s*(public |internal |private |protected )*(sealed |abstract |partial )*record '`）。几乎全部是 `Pathing/NativeMirror` 的原生数据行与 Jass 视图 DTO。
- `ET.Object` 直接派生（Model+ModelView）：**17**（4 个 StartConfig 框架配置 + `*Config` 配置行、FDF 定义、`ConditionExpr`、`GodotUiTexture`、`BTNode`、`ResultCallback`）。
- 原生镜像类规模：`UnitLegacy` **2138 行/16 文件**、`World` **2583 行/14 文件**、`Ability` **1239 行/2 文件**。
- 单位组件目录 `Packages/Model/Server/War3Sim/Src/Units/Components/`：**98 个组件**，其中 **21 个** 已通过 `UnitLegacy.Bind*` 与门面绑定，绑定点唯一在 `War3UnitBridge.AddUnit`。
- 已落地的 `[EntitySystemOf]` 逻辑系统：**6**（`Packages/Hotfix/Server/War3Server/Units/UnitHealthSystem.cs`；`Packages/Hotfix/Server/War3Server/World/War3ServerSimStateSystem.cs`；`Packages/Model/Share/War3Server/Server/World/War3GameEventQueueSystem.cs`；`Packages/Model/Share/War3Server/Server/World/War3ServerMeleeWorld.cs` 内的 `War3MeleeResultSystem`；`Packages/Model/Server/War3Sim/Src/Components/OrderQueue.cs` 内的 `OrderQueueSystem`；`Packages/Model/Server/War3Sim/Src/Core/WorldSystems_War3UnitLoopSystem.cs` 内的 `War3UnitLoopSystem`）。分层铁律：Model 是数据层、Hotfix 是逻辑层，系统优先进 Hotfix；Model 内的 War3Sim 世界层系统保留在同程序集内。
- `War3ServerSimStateWriter` 静态门面已拆为 server Scene 组件 `ET.War3ServerSimState`（`OffsetX/OffsetY/HeightSource/ViewPlayer`，13 处调用点改 `War3ServerSimStateOf.Of(scene)`），逻辑进 `War3ServerSimStateSystem`。
- `War3ServerEventWorld` 静态门面已拆为 `War3GameEventQueue` 组件 + `War3GameEventQueueSystem`（`[EntitySystemOf]`，`Awake/Attach/Detach/Step/TreeChopped/ForwardDestructableDied` 全是 `this` 扩展；5 处调用点改组件取用）。
- `War3ServerMeleeWorld` 静态门面已拆为 `War3MeleeResultState` 组件 + `War3MeleeResultSystem`（`Of(server)`/`Reset(server)` + `Step(this War3MeleeResultState self, Scene server)`；2 处调用点改取用）。
- 静态 `Action/Func` 字段：**6**（四包根实测；`_heightAt` 随门面实体化清除）。
- `Ports`：**0 目录 0 文件**（端口退役已随 `1f4f34df` 提交，`War3ServerRuntime.ClientSender` 一并删除）。

### 剩余 97 条 `[EnableClass]` 的分级（第 453 轮清点，第 457 轮后余 97）

按“名字在四包内出现次数”排序清点后，按能否迁出分成四档，后续轮次照此顺序取：

| 档 | 判据 | 代表（出现次数） | 处理方式 |
| --- | --- | --- | --- |
| A 纯数据 | 无接口、无 Entity 基类、消费点只读 | `DayNightTrack`(42)、`DayNightLight`(23)、`War3UnitType`(40)、`War3UiSkin`(44)、`War3FloatingTextStyle`(44)、`War3TerrainConfig`(22)、`GoldChannel`(13) | 先消 null 哨兵再改 struct/record struct |
| B 应实体化 | 有生命周期、被多处持引用改状态 | `MapSource`(28)、`UnitSceneComponent`(39)、`UnitAnimationController`(4)、`GlueModelLayer`(5)、`War3LoadingScreenRenderer`(5)、`UnitModel`(7) | `[ChildOf]` + `[EntitySystemOf]`，一次改完所有 call-site |
| C 原生镜像 | 与 Game.dll 对象一一对应、必须保持引用同一性 | `CPoPos`(4)、`CLrPath`(135)、`CPrCluster`(105)、`CAgent`(17)、`CLrPathingSys`(36)、`COrderPoint`(50)、`Weapon`(145)、`UnitLegacy`(3984)、`Pyramid`(77)/`Record`(53)/`CellRecordTable`(33)、`SearchEngine`(7)、`NativeRelationClock`(23)、`MotionHost`(10)、`TaskOwner`(27)、`MovementGroup`(92)、`CPathingFootprint`(55)、`PathingWorkScheduler`(9)、`NativeAgentSpatialQuery`(16)、`CAbility*`、`COrderTarget`(212)、`Ability`(942)/`Unit`(1450)/`World`(2573)、`EventContext`(111)、`War3ObjectData`(295)、`War3TypeData`(63)、`JassGameNatives`(373)、`TerrainGrid`(63)、`Item`(105)/`UnitInventory`(12)、`CellRecordTable` | 删 `[EnableClass]` 前必须先有承载它们的实体/组件方案，否则只是把标签挪走；当前一律保留 |
| D 天生是类 | 特性、泛型基类、UI 树、消息 DTO、句柄资源 | `BTOutput`/`BTInput`（`class : Attribute`）、`CBaseMap<TCell>`（泛型抽象基类）、`UiFrame`(142)/`UiContainer` 树、`War3UnitMessages` 的 5 个 `partial class`（AOT 反射创建）、`MpqArchive`(19)/`ResourceArchive`(24)/`War3ArchiveLease`(17)/`War3ResourceManager`(6)（`IDisposable`）、`ConfigFactoryGroupCollection`(9)、`CommandCardBuilder`(28)/`FdfUiFactory`(20)/`GodotUiRenderDevice`(8)/`UiEventRouter`(8)/`FdfCanvasSurface`(4)、`GameUserSettings`(23)、`War3Camera`(25)、`War3GameplayConfig`(122) | 需要分析器豁免（见下方待决事项），否则这档永远清不零 |

统计口径下 100 条里：A 档约 7 条可实际迁出，B 档约 6 条需实体化，其余 85 条落在 C/D 档——**这就是“清零”真正的难点所在，不是开工量问题，而是 C/D 档与“不改 test/ET/Packages 已有类型、不绕开分析器”两条约束直接冲突**。

## 终态

`[EnableClass]` 0、`record` 0、`Ports` 0、静态委托字段 0；`Ability`/`COrder`/`UnitLegacy` 继承体系拆除；删除 `.editorconfig` 的 CCD001 抑制段。普通行为类不要求清空，但不得再挂 `[EnableClass]` 逃生口。

### 待决事项（阻塞“清零”终态）

截至第 457 轮，四包根 `[EnableClass]` 97、`record` 57、`Ports` 0，能靠“类→值类型”清掉的部分已经做完，剩下的必须先在下面三选一上拍板：

1. **务实收口**：A/B 档清完（约 11 条），C/D 档在本文标注“结构性保留、不计入待迁项”，度量以 A/B 清零为准。
2. **分析器豁免**：给 `DisableNormalClassDeclaratonInModelAssemblyAnalyzer` 放行 `Attribute` 派生、泛型抽象基类、`IDisposable` 句柄资源、AOT 消息 DTO、Godot/UI 视图类。
3. **C 档真实体化**：`UnitLegacy`(3984 处引用)、`World`(2573)、`Unit`(1450)、`Ability`(942)、`CLrPath`(135)、`CPrCluster`(105) 逐步搬上 Entity，需单独立项做设计，不在逐轮范围内。

不拍板的直接后果是：第 453–456 轮连续四轮都撞在同一面墙上——`War3UnitType` 受 195 处 `.Type` 访问所限不能转值类型、`CommandEntry` 转 struct 直接滚出 54 条 `CS0019/CS1654/CS0037`、`UnitSceneComponent`/`GlueModelLayer`/`War3LoadingScreenRenderer` 是 ET `IUILoadingView`/Godot 视图的既定形态（ET 用普通类持有 UI 视图），这些都不是“再写几轮”能消掉的量。

## 长期重构：原生镜像按子系统转 ECS

参考实现只有一份：`test/Open-Warcraft3`。进入 ECS 阶段后，代码不再承载“可追溯到原生偏移”的职责；行为对齐靠拿参考实现对表，用组件存状态、用系统跑逻辑复现表现。

### 迁移手法（已落地，照此复制）

`UnitLegacy` 是门面，状态实体在 ECS 侧：`Unit`（`[ChildOf(typeof(War3SimUnitComponent))]`）挂 `[ComponentOf(typeof(Unit))]` 组件，组件里放一个数据体（`Transform`/`Health`/`Death`/`PathingMaskData`…）。门面侧统一三件套：

1. `XxxData _xxxFallback;` —— 实体创建前的临时副本；
2. `EntityRef<XxxComponent> _xxxBound;` + `internal void BindXxx(XxxComponent c) { _xxxBound = c; c.Data = _xxxFallback; }` —— 绑定后两边共用同一份数据，不会分叉；
3. `ref XxxData Xxx => _xxxBound.Entity is { } bound ? ref bound.Data : ref _xxxFallback;` —— 读写都落到同一份存储。

绑定点在 `War3UnitBridge.AddUnit`（`UnitEntity.Create` 之后逐个 `AddComponent` + `BindXxx`）。字段搬完后，门面属性退化成转发（`get => Xxx.Field`），逻辑再逐步搬进 `[EntitySystemOf(typeof(Unit))]` 静态系统。

### 程序集分层（Model/Hotfix、ModelView/HotfixView）

四个 csproj 对应四个程序集：`Packages/ET.Model.csproj`（`Model/**`）、`Packages/ET.Hotfix.csproj`（`Hotfix/**`，引用 ET.Model）、`Packages/ET.ModelView.csproj`（`ModelView/**`，引用 ET.Model + GodotSharp）、`Packages/ET.HotfixView.csproj`（`HotfixView/**`，引用 ET.Hotfix + ET.ModelView + GodotSharp）；`Launcher.csproj` 引用 ET.HotfixView。没有 .asmdef，全靠 csproj 通配。硬约束是单向引用：Model 不可见 Hotfix、ModelView 不可见 HotfixView，所以任何仍被数据类直接当作 API 调用的系统都必须先拆出 helper 再搬家。

第 4 轮只搬走可编译子集：`JassRuntimeHost`/`War3JassEnvironmentEntities`/`War3WorldUnits`/`War3UnitSleepSystem` 与 9 个 Share handle 组件系统，落到 `Packages/Hotfix/**` 镜像路径；`UnitCombatSystem` 的 Model 副本与 Hotfix 既有版本重名，删 Model 副本并把 `CooldownRemaining = -1f` 并入 Hotfix 版。剩下三类阻塞：

1. `World` 是 `Core/World.cs:11` 起的 partial class，逻辑必须在 Model，其 helper 不能迁；同理由 `World` 派生的伤害/机制/移动成员文件全部留 Model。
2. 组件字段直接声明逻辑类型（`Ability`/`COrder`/`DamageData`/`Weapon`/`StandPathing`/`War3Formats` 等），搬走定义文件则组件无法编译；`War3ObjectData` 被 Model 内 167 处引用、`War3GameplayConfig` 38 处，属"数据+逻辑混装"文件。
3. `GameSession`/`War3GameDataSource`/`War3FogOfWar`/`WorldHostBridge`/`War3SpecialEffect`/导弹族/`Unit*` 系统本身就是 Model 的 API 面（`IsVisibleToPlayer`、`TryGetDatabaseBinaryTable`、`WorldToMap`、`TickCooldown` 等），必须先抽 helper 才能迁。

ModelView 侧同理且更重：67 个系统文件里 38 个同时是视图类的 helper API（`FogViewBridge.IsVisible/IsExplored`、`War3PickingComponent.Pick`、`War3AudioSystem.Stop`、`PortraitRenderTarget.Show`、`CameraFollowView.ToggleCamera`、`UIComponent.Create` 等），全量迁移报 448 条错误，已整体回退。下一步应先在这些文件内把 helper 拆成独立静态类留在 ModelView，只把 `[EntitySystem]` 方法搬 HotfixView。

### 子系统顺序（状态耦合从低到高）

| 序号 | 子系统 | 状态载体 | 现状 |
| --- | --- | --- | --- |
| 1 | 静态状态位 | `UnitIdentity`/`UnitStateView`/`UnitDeathState`/`UnitStatsHolder`/`UnitTransform`/`UnitPathingMasks` | 已核对（第 69 轮）：`Transform`/`Death`/`PathingMasks`/`State`/`Stats` 为 ref 绑定——`Bind*` 把 fallback 值拷进组件，之后 `UnitLegacy` 的 ref 属性直通组件（`BindTransform`/`BindDeath`/`BindPathingMasks` 在 `UnitLegacy.cs:716/885/183`，`AddUnit` 统一接线）；**子系统 1 收尾（第 89 轮）**：`UnitLegacy` 的查询方法（`HasCapability`/`ResolveModelScale`/`HasAllianceVisionWith`/`HasAdded·RemovedUnitType`/`HasAbilityVisionWith`/`IsDetectedByPlayer`/`HasSharedVisionWith`/`TakePendingStats`）迁至 `Src/Units/UnitLegacyQuerySystem.cs` 扩展方法，`UnitLegacy.cs` 940→925 行，调用点不变（扩展方法原样解析）。**第 90 轮**再把 22 个转发方法（动画 6/战斗 4/门面 4/物品 2/订单 6）迁到 `Src/Units/UnitLegacyFacadeSystem.cs`，`UnitLegacy` 各 partial 合计 1659 行（第 91 轮再迁出 `PrepareOrdersForOwnerChange`/`SetRallyPoint`/`NotifyRallyTarget01A0`/`CurrentTarget`/`CancelOrders`/`NotifyOrderTargetHidden·OwnerChanged`/信息面板名三个入口；第 92 轮把换类型的 `ApplyUnitTypeTemplate`+`ReplaceTypeComponents` 和炮塔注视 `BindLookAt`/`ResetLookAt`、`RallyTargetVisible`/`NotifyRallyRecordChanged` 迁入 `UnitLegacyFacadeSystem`）；`_animation` 与 `AttachAbility` 因扩展方法要访问改成 `internal`，其余调用点零改动。`Identity` 第 88 轮起反向绑定：`UnitIdentity.IdentityOwner` 指向 `UnitLegacy`，`TypeId`/`Team`/`PlayerId` 属性直通 `legacy.Identity`（`UnitLegacy.cs:711` 的 `ref Identity`），`SyncIdentity` 只在未绑定时写 `Data` 影子（客户端/镜像单位） |
| 2 | 生命与属性 | `UnitHealthData`/`UnitAttributes` | 已核对（第 65 轮）：`UnitHealthData` 经 `BindHealth` ref 绑定、legacy 权威；`UnitAttributes` 是每帧单向镜像快照（`War3UnitBridge.Sync.cs` 写 `Life/MaxLife/Mana/MaxMana/MoveSpeed/CollisionSize`），Hotfix 侧没有读取方 |
| 3 | 能力与武器 | `UnitWeaponData`/`UnitCombat` | 已核对（第 65 轮）：`UnitWeaponData` 经 `BindWeapons` ref 绑定；`UnitCombat` 是「ECS 决策 + Model 执行」混合件——`War3UnitTickSystem.Step` 由 `War3ServerUnitEcsWorld` 每 tick 逐单位调用，独占推进 `CooldownRemaining`/`Engaged`/`RetaliateTicksLeft` 并写 `UnitOrder.AcquireTargetId`/`RetaliateRequestId`，`War3UnitBridge.Sync` 每帧回读回执、在 legacy 侧 `Issue` 下单并写静态战斗数值快照；不存在双份冷却；第 66 轮把 `Sync` 每帧的 `HashSet<int>`/`List<int>` 临时分配改为复用静态缓冲 `SyncAliveBuffer`/`SyncRemovalBuffer` |
| 4 | 路径与移动 | `UnitPathState`/`CLrPath` | 进行中：第 2 轮 `UnitPathState` 接线；第 74–77 轮把 `CLrPath` 的状态面搬进 `UnitPathState.Cursor`（`PathCursorState`：游标/路线槽/目标与搜索入参/路由簿记 11 项/对象引用 7 项/特殊边与搜索缓冲 5 项/成员与端点簿记 4 项/单位反向引用 1 项/引擎与地图引用 3 项/结果位 2 项与粗路线 1 项/接触分派开关 1 项，`CoarseStamp`/`FineStamp` 用 ref 属性支撑 `TryEnterSearchSlot(ref …)`）；第 53 轮 `CLrPath` 方法层开拆——19 个方法（近邻进度判定/本地碰撞速度/静态游标选择/细层世界点/挂起与阻塞通知/`TryRepathNow`/`NotifyTerrainBlocked`）迁入 `Core/Pathing/Move/CLrPathSystem.cs`（静态工具 + `this CLrPath self` 扩展），`CLrPath.cs` 1840→1654 行，字段与游标仍留在类上；第 70 轮再迁出只读路由查询 `RemainingCoarsePath`/`RemainingFinePath`（`CLrPath.cs` 1654→1632 行、`CLrPathSystem.cs` 270 行，`_coarseWaypoints`/`_coarseCursor`/`ArrivalGoal` 放宽为 `internal`）；同轮核对 `UnitLegacy.Path` 是双向转发属性（读 `UnitPathState.Data`、写同时落 fallback 与组件，`UnitLegacy.cs:737-752`，`AddUnit` 经 `BindPath` 接线），每单位 `CLrPath` 实例本身仍是类内游标与字段；第 71 轮把配额席位释放组 `CancelPendingWork`/`ReleaseSearchQuota`/`ReleaseCoarseSeat`/`OnPathingWorkSeatReleased` 手工改写成 `this CLrPath self` 扩展后迁入同一系统（`CLrPath.cs` 1632→1605 行、系统 297 行，`_coarseSlotHeld` 放宽为 `internal`，类内两处 `ReleaseCoarseSeat()` 调用改 `this.` 形式）；第 72 轮删除从未被读取的搜索诊断残留（`LastSearchDump`/`FormatLastSearch`/`NoteSearch`/`RouteDump` 与两处调用），`CLrPath.cs` 1605→1566 行；第 73 轮删掉无调用方的 `ForUnit`/`RouteEndpoint`/`RetryCount` 三个成员（1566→1560 行），并复核 `[EnableClass]` 口径仍为 94（Model 51 + ModelView 43）；第 74 轮把 `CLrPath` 的游标状态（`FineCursor`/`CoarseCursor`/`CoarseReachedGoal`/`SuspendCount`/`NeedsRepath`）搬进组件 `UnitPathState.Cursor`（新增 `struct PathCursorState`），`CLrPath` 用 `internal ref PathCursorState Cursor` 直读组件、`BindPathState` 在 `BindPath`/`Path` setter 接线，类内字段面减少 5 个、行为不变；第 75 轮把两条路线槽 `CoarseWaypoints`/`FineWaypoints` 也收进 `PathCursorState`（`Cursor` 上同名属性读写），第 76 轮再把搜索入参（`Goal`/`MoveType`/`CompletionRadius`/`SearchGoalRadius`/`Ignore`/`AdaptiveGoal`）收进 `PathCursorState`，`CLrPath` 只剩配额 owner、`_self` 反向引用与少量搜索中间态；第 54 轮把 `PathingWorkScheduler` 的 5 个静态辅助（`TryEnterSearchSlot`/`DescribeOwnerObject`/`NotifySeatReleased`/`AdvanceWindow`/`SelectSubTable`）迁入 `Core/Pathing/Contact/PathingWorkSchedulerSystem.cs`，类 474→444 行；第 55 轮把 `PathingWorkScheduler` 的配额核心 10 个方法（`BeginTick`/`TryAcquire`/`GateTryAcquire`/`CompleteSearch`/`Release`/`Cancel`/`Dequeue`/`GetSubTable`/`SetDiagnosticPoolTier`/`LastAttemptFrame`）迁入同一系统文件（类 444→313 行，系统 198 行），`Enqueue` 与链表/档位字段保持 internal 供系统使用；第 56 轮把诊断输出（`DumpSlots`/`FrozenHeads`/`DescribeOwnerQueue`）也迁入系统，类 313→258 行、系统 259 行，`PathingWorkScheduler` 只剩字段/构造/`Enqueue`；第 57 轮把 `Weapon` 的规则方法（`SetNativeWeaponType`/`ParseNativeWeaponType`/`SplashScale`/`Roll`/`IsEnabledFor`/`CanDamageTargetState`/`ComputeAttackTiming`/`CaptureMissileWeapon`）迁入 `Core/WeaponRules.cs`（静态类 + `this Weapon self` 扩展），`Weapon.cs` 166→127 行，类只留字段与 `ShallowCopy`；第 58 轮把 `UnitLegacy.Combat.cs` 的目标合法性方法（`NotifyCombatAbilities`/`CanBeTargetedBy`/`CanAutoAttackTarget`/`CanAutoAttackKnownEnemy`/`IsInAttackRange`/`IsWithinAttackReach`/`IsWithinCombatRange`/`DistanceTo`）迁入 `Units/Systems/UnitCombatTargetSystem.cs`（静态类 + `this UnitLegacy self` 扩展），该 partial 206→137 行；第 59 轮再把炮塔/朝向/武器装配/命中投递/死亡门面（`UpdateTurretLookAt`/`ClearTurretLookAt`/`TurnTowardAttack`/`MoveToward`/`AddMeleeWeapon`/`AddRangedWeapon`/`SelectWeapon`/`CanUseWeaponOn`/`TryGetAttackMissile`/`DeliverAttack`/`AddStun`/`RemoveStun`/`ResetDeathState`/`UpdateDead`/`OnFullyRemoved`/`BuffSummary`）迁入 `Units/Systems/UnitCombatFacadeSystem.cs`（102 行），`UnitLegacy.Combat.cs` 137→56 行、只剩 `CanPursueCombatTarget`/`UsesHeroSpellRules` 属性与两个炮塔状态字段；第 60 轮把 `UnitLegacy.FogVision.cs` 的雾视野查询（`GetFogCoverage` 覆盖体重绑、`FogVisionMask` 原生 233e90 的玩家/共享/能力视野 ushort 掩码）迁入 `Units/Systems/UnitFogVisionSystem.cs`，`AbilityVisionPlayers` 转 `internal`，该 partial 删除；第 62 轮把 `War3UnitBridge`（1932 行静态杂货铺）拆成 `partial`，中毒/恐惧/属性增益三族状态桥（`FindPoison`/`ApplyPoison`/`RemovePoison`/`FindHowl`/`ApplyHowl`/`RecalcHowl`/`RemoveHowl`/`FindStatBuff`/`FindStatBuffEntry`/`ApplyStatBuff`/`RecalcStatBuff`/`RemoveStatBuff`/`RemoveStatBuffEntry`）独立到 `Units/War3UnitBridge.Buffs.cs`（192 行），主文件 1932→1748 行；第 63 轮再拆视图同步四件（`SyncAttackView`/`SyncMovementView`/`SyncAnimationView`/`SyncProductionView`）到 `Units/War3UnitBridge.ViewSync.cs`（53 行），主文件 1748→1695 行；第 64 轮再拆组件懒建与攻击执行桥（`GetOrAddItemBonuses`/`GetOrAddProductionQueue`/`GetOrAddCargoHold`/`OrbOf`/`ClearOrb`/`GetOrAddFogCoverage`/`GetOrAddFrostAttack`/`GetOrAddPoisonAttack`/`GetOrAddBackstab`/`FindBackstab`/`GetOrAddBurningOil`/`FindBurningOil`/`FindDeathInterceptor`/`CreateAttackExecution`/`CurrentAttackExecution`/`EndAttackExecution` 等 30 个）到 `Units/War3UnitBridge.ComponentAccess.cs`（174 行），主文件 1695→1523 行；第 65 轮再把单位表与写回桥（`FindUnit`/`ApplyWriteback`/`AddUnit`/`EcsDrivesPositionNow`/`TryGetLegacy`/`FindLegacy`/`Find`）拆到 `Units/War3UnitBridge.Registry.cs`（84 行），主文件 1523→1441 行；第 66 轮再把玩家指令记录桥（`UnitsOf`/`SyncSelection`/`CollectSelection`/`RecordCast`/`RecordOrder`）整段拆到 `Units/War3UnitBridge.CommandRecords.cs`（343 行），主文件 1441→1100 行；第 67 轮把减速/燃烧之油/定时生命/侦测/闪电盾/法力盾/反魔法壳/被动加成一族拆到 `Units/War3UnitBridge.Debuffs.cs`（309 行），主文件 1100→799 行；第 68 轮做收口拆分：查询组（`TryGetTransform`/`TryGetVitals`/`TryGetMoveSpeed`/`TryGetView`/`TryGetAliveBuilding`/`TryGetTypeId`/`TryGetOwner`）→ `War3UnitBridge.Queries.cs`，整段 ECS 同步族（`Sync` 主循环 + `SyncOrder`/`SyncView`/`SyncStaticStats`/`SyncAnimation`/`SyncVision`/`SyncStateView`/`SyncHero`/`SyncMovement`/`SyncAi`/`SyncEconomy`/`SyncAbilities`/`SyncProduction` + 英雄伤害/护甲/XP 辅助 + `RecordAttackLanding`/`RecordDamage`）→ `War3UnitBridge.Sync.cs`（559 行），复活/追踪组 → `War3UnitBridge.Rejuvenation.cs`；主文件 799→95 行，只剩注册表原语、`Attach`/`Detach`/`DetachAndDestroyUnits` 与能力数值读写；第 61 轮把 `UnitLegacy.Step.cs` 的每单位 tick 管线（`Step`/`StepPrelude`/`StepOrder`/`StepMovementEvent`：暂停/眩晕/睡眠分支、自动施法选择与抢占、AI 索敌与呼叫支援、订单执行与推进）迁入 `Units/Systems/UnitStepSystem.cs`，该 partial 删除；第 74–88 轮把 `CLrPath` 的实例状态全部搬入 `UnitPathState.Cursor`（游标/路线槽/目标与搜索入参/路由簿记/对象引用/特殊边与缓冲/单位引用/引擎与地图引用/结果位/接触分派开关），`CLrPath` 只剩绑定前兜底字段；第 85 轮把 `MovementExecution` 的共享请求点入口（`SoloRequestHosts`/`IsSharedPointFinal`/`AcknowledgeSharedPointTerminal`/`SharedPointRefreshFailed`/`SharedPointPostProcessCount`/`MemberAtSharedPoint`/`MemberArrivalRadius`/`SharedPointDebug`）迁入 `MovementExecutionSystem` 扩展方法，类 1375→1343 行——**子系统 4 完成** |
| 5 | 命令队列 | `COrder` 族 | 已完成（第 8–27 轮）：`OrderQueue` 实体化、18 个 `COrder` 子类全为数据类、订单逻辑集中在 `Src/Orders/*System.cs` + `COrderDispatch`；第 8 轮 `OrderQueue` 从 `struct` 到 `Entity` 组件（原 `UnitOrderQueueState` 容器删除，`OrderQueue : Entity` 直接挂在 `Unit` 实体下），30 个方法整体搬入 `OrderQueueSystem`（`[EntitySystemOf(typeof(OrderQueue))]`）成扩展方法，字段降为组件状态；`Current`/`ActiveCurrent`/`CanActivateOrder` 暂留属性（ET0006 只拦方法，属性放行）。`UnitLegacy.Orders`/`OrdersRaw` 由 `ref` 返回改为引用返回，5 处 `ref OrderQueue` 调用点全部收敛。下一刀：`COrder` 族本身（14 个子类基类化），`SameDestinationAs` 死虚槽已删；第 11 轮建立 `Orders/COrderDispatch.cs` 类型分发骨架，`CastOrder` 的 `Execute`/`OnEnd`/`Interruptable` 已移入 `Orders/CastOrderSystem.cs`（`CastOrder` 相应字段/方法改 `internal`），调用点 `Units/UnitLegacy.Step.cs`、`Components/OrderQueue.cs`×2、`Core/Pathing/Group/CPrCluster.cs`×2 改走分发；其余子类暂走基类虚方法；第 12 轮再迁 `InjuryFleeOrder`/`RootAngleOrder`（`InjuryFleeOrderSystem`/`RootAngleOrderSystem`），Hotfix 的 `War3OrderStarted_OnStart` 改走 `COrderDispatch.OnStart`（分发器提升为 public），`RootAngleOrder` 主构造参数改存字段 `Angle`；第 13 轮迁 `TransportLoadOrder`/`TransportUnloadOrder`（`TransportLoadOrderSystem`/`TransportUnloadOrderSystem`，含 `Finish`），调用点走 `COrderDispatch`；第 14 轮迁 `ConstructionWorkOrder`/`ResumeConstructionOrder`（主构造参数改显式字段，`Reached`/`BeginWork` 收进系统），`BuildOrder` 本体第 15 轮迁入 `Orders/BuildOrderSystem.cs`（`PushTowardPoint`/`Reached`/`BeginFoundation`/`Refund`/`ComputeHauntMineStandingSpot`/`ConsiderStandingSpot` 收进系统，`RefundIfNotFounded` 改走系统）；第 16 轮 `MovementExecution` 三个 override 改为转发 `MovementExecutionSystem`，`COrderDispatch` 拦截该类型；第 17 轮把 `OnStart`/`OnEnd`/`Execute` 方法体整体搬入 `Core/Pathing/Move/MovementExecutionSystem.cs`（`internal static`，类内字段/方法统一 `internal`，属性 setter 放宽），类中只留一行 override shim；第 18 轮删掉三个 override shim，把 20 个文件里 45+ 处直调点（`_move`/`mover`/`_approach`/`self._move`/`self._approach`/`attack.Chase`/`job.Move`/`args.Order` 等）全部改走 `COrderDispatch`；排查中发现类内自调用 `Execute(u, ...)`（`MovementExecution.cs` 的 `SuspendBehavior` 路径）在删 override 后会解析到基类虚方法，已改为 `MovementExecutionSystem.Execute(this, ...)`——这是「删 shim 后 AI 不动」的真实根因，用基类虚方法插桩 `[MOVEBASE]` 定位；第 19 轮迁 `MilitiaTravelOrder`（`Src/Orders/MilitiaTravelOrderSystem.cs`，主构造参数保留、`CastRange`/`Reached` 收进系统）与蝗群三订单 `LocustPatrolOrder`/`LocustAttackOrder`/`LocustReturnOrder`（提到 `GameCore/L3_Simulation/Simulation/Configuration/LocustOrders.cs` 顶层，系统在 `Src/Orders/LocustOrderSystems.cs`，`WithinTether` 收进系统，`Interruptable` 属性留在类上），`COrderDispatch` 三个方法各加 4 个 case；第 20 轮迁 `PlayerRepairOrder`（`Src/Orders/PlayerRepairOrderSystem.cs`，8 个方法/`RefreshTarget`/`BeginApproach` 全部进系统，`JassGameNatives.TryGetPlayerRepairParameters` 放宽到 `internal`），`COrderDispatch` 再加 3 个 case；第 21 轮迁物品三订单（`PlayerPickupItemOrder`/`PlayerDropItemPointOrder`/`ItemTargetDeliveryOrder`）：类提到 `GameCore/L3_Simulation/Simulation/Configuration/ItemOrders.cs` 顶层，逻辑进 `Src/Orders/ItemOrderSystems.cs`，`JassGameNatives` 的 `AddItem`/`InventoryGrantsItemAbilities`/`CanDropItem`/`DropItem`/`CanReceivePawn`/`CanAcceptTransferredItem`/`DeliverTransferredItem` 放宽到 `internal`，`COrderDispatch` 再加 9 个 case；第 22 轮迁 `RootOrder`（从 `RuntimeRootAbility` 嵌套类提到顶层 `public sealed`，主构造参数改显式字段，逻辑进 `Src/Orders/RootOrderSystem.cs`）与 `MeldOrder`（`Src/Orders/MeldOrderSystem.cs`，`StateOf` 收进系统），`COrderDispatch` 再加 6 个 case；至此 `COrder` 族只剩 `PlayerHarvestOrder` 的其余辅助方法；第 23 轮把 `PlayerHarvestOrder.Execute`/`OnEnd`/`SetHarvestCollision` 搬进 `Src/Orders/PlayerHarvestOrderSystem.cs`（类字段统一 `internal`，`CanHarvestGold` 放宽，类内 `SetHarvestCollision` 调用改走系统），`COrderDispatch` 加 2 个 case；矿/木通道与 wisp 挂树的私有辅助仍留在类上，待后续轮次搬完；第 24 轮再搬走 wisp 挂树三方法（`MountWispOnTree`/`UnmountWispFromTree`/`ReleaseWispTree`）与入矿三方法（`EnterMine`/`ExitMine`/`LeaveChannel`），`WispClaims`/`LeaveGoldChannel`/`HarvestAbility` 放宽到 `internal`，类内剩余调用改走系统；第 25 轮搬走路径接近组（`MinePath`/`GoldApproach`/`GoldReached`/`Progressing`/`MoveStalled`/`ApproachGold`/`Approach`/`ResourcePoint`），`Towards` 放宽；第 26 轮搬走回城送货组（`DeliverCarried`/`Deliver`/`HomePath`/`HomeApproach`/`HomeReached`/`ApproachHome`/`DropOff`/`NearestMine`/`ClaimMineSlot`/`ReleaseMineSlot`），`Current` setter、`DepositHarvest`、`MineQueue`、`AcceptsHarvestReturn` 放宽；第 27 轮搬走最后两组（金矿通道 `ExecuteGoldChannel`/`ExecuteAcolyteChannel`/`TryJoinGoldChannel`/`TryBeginAcolyteChannel`/`FaceMine`/`ExecuteGoldService`、伐木通道 `ExecuteWispLumber`/`ExecuteCarriedLumber`），`GoldMineCapacity`/`GoldMineDuration`/`GoldPerTrip`/`FinishGoldExtraction`/`WispLumberInterval`/`WispLumberPerSwing` 放宽；`JassGameNatives.Harvest.cs` 从 1438 行降到 624 行，`PlayerHarvestOrder` 只剩字段、构造与 `Towards`/`HallIds`，订单逻辑全部在 `PlayerHarvestOrderSystem` ；第 28 轮复核：18 个 `COrder` 子类全部为数据类（字段 + 构造），订单逻辑只存在于 `Src/Orders/*System.cs` 与 `COrderDispatch`，**子系统 5（命令队列）完成**；同轮按子系统顺序进入能力族，先迁 `CAbilityRally.Apply` → `Src/Abilities/CAbilityRallySystem.cs`，类上保留一行 shim |
| 6 | World 级服务（事件分发/寻路图/时间） | `War3WorldScratchState`/`War3StepState`/`War3WorldVersions`/`War3RelationClock`/`War3SpatialState`/`War3SimRandomState`/`War3WorldConfigState` 等 30+ Scene 组件 | 进行中：World 已无任何挂场景前暂存字段，全部状态直读 Scene 组件（地形/碰撞/移动簇/寻路调度/版本/关系时钟/守卫时钟/随机/雾/死亡规则/配置/步进/帧末删除/英雄创建计数）；`AttachScene` 内建默认组件；第 46 轮删除 `World` 的 14 个 Jass 投影门面（`CreateVolcanoDestructableHandle`/`CanRootAncient`/`ConsumeTree`/`FinishTraining`/`ResolveProductionJob`/`CanStartRepair`/`CanPayUnitMorph` 等），调用点直连 `World.SceneJass`（改为 `public`），`World.cs` 1095→1079 行；第 47 轮把 16 个玩家关系/控制查询（`SharesExperience`/`AllianceQuery`/`CanControl`/`AreAllied`/`SharedSpellsQuery`/`ComputerPlayerQuery` 等）从 `World` 移入 `Core/War3WorldQuerySystem.cs` 扩展方法，`World.cs` 1079→1070 行；第 48 轮 `AwardHeroExperience` 移入 `Core/War3HeroExperienceSystem.cs`，`AddSpecialEffect`/`AddSpecialEffectTarget` 移入 `Core/War3SpecialEffectSystem.cs` 的 `War3SpecialEffectOps` 扩展，`World.cs` 1070→997 行；第 49 轮寻路安装组（`ConfigurePathing`/`SpawnViaCreateUnit`/`TryResolveCreateUnitPlacement`/`AttachBuildingPathing`/`ReleaseBuildingPathing`）移入 `Core/War3PathingInstallSystem.cs`，`World.cs` 997→906 行；第 50 轮单位时空组（`Spawn`/`RemovePrimaryWorker`/`RemoveUnitSilent`/`SetUnitPathing`/`SetUnitPosition`/`DetachUnitForSpatialMutation`/`AttachUnitAfterSpatialMutation`/`SetUnitBuildingState`/`ReleaseUnitSpatialOnDeath`/`ResolveUnitPositionBeforeRevive`/`RestoreUnitSpatialAfterRevive`/`RefreshUnitSpatialVisibility`/`DetachUnitSpatial`）移入 `Core/War3UnitSpatialSystem.cs`，`World.cs` 906→715 行；第 51 轮 `Step`/`StepCore`/`Run` 移入 `Core/War3WorldStepSystem.cs`（帧循环本体在 `War3StepState.PumpMovement/StepUnits/StepFrame`），`World.cs` 715→693 行；第 52 轮 `PumpMovementEvents` 移入 `Core/War3MovementEventSystem.cs`，删除 `World.MovementEvents.cs` 空 partial，World 只剩 `AttachScene`（启动装配）+ 组件属性/字段，G1-A/B/C/D 收口；第 9 轮把单位主循环（移动事件泵 `PumpMovement` + 每单位 `Step`/`StepPrelude`/货舱跟随 + 死亡单位冷却）从 `World.StepCore` 搬进 `War3UnitLoopSystem`（`[EntitySystemOf(typeof(War3StepState))]`，`Src/Core/WorldSystems_War3UnitLoopSystem.cs`）；第 10 轮继续把帧尾段（移动提交、`CPoSeparate`、空间冲刷、特效池、浮字、帧末删除 flush、雾、物品放置、`War3UnitStepCompleted`）搬进同一系统的 `StepFrame`，`StepCore` 现只剩 `GuardTimerClock`/关系时钟/`Tick++`/`ApplyExternalUnitStates`/`PathingWork.BeginTick`/`MovementBatch.BeginTick` 前导与三行系统调用；`World` 现为 `Tick`/`SceneRef` 聚合根 |
| 7 | Ability 家族（`CAbility*`） | `UnitAbilityData`/`Ability` | 进行中：第 28 轮 `CAbilityRally.Apply` → `CAbilityRallySystem`；第 29 轮 `AbilitySystem` 承接 11 个公共流程（校验/目标/施法入口/收尾），`Ability` 只留一行 shim，`StartCastCore`/`FinishCast` 改 `internal`；第 30 轮把施法核心 `StartCastCore`/`NotifyCastPreparation`/`BeginCastPhase`/`FinishCast`（CHANNEL/CAST/FINISH/ENDCAST 四事件与序列号重入保护）整体搬入同一系统，`OnCastFinished` 经 `InvokeOnCastFinished` 保持 protected 可重写；第 31 轮 `CompleteCast`（CAST 推进/扣蓝/冷却/SPELL_EFFECT 先后序/法术阻挡/目标与特效/引导进入）也搬入该系统，派生钩子经 `EffectBeforePaymentAccess`/`SpawnTargetArtsOnCastAccess`/`SpawnSpecialArtsOnCastAccess` 访问；第 32 轮起 `CAbilityMove` 的 `Begin/Execute/End*` 首组（初始巡逻、入场校验、失败攻击路径恢复）搬入 `Src/Abilities/CAbilityMoveSystem.cs`，类上留 shim；第 33 轮把移动/巡逻/驻守三组 `Begin/Execute/End` 与驻守内攻击子命令全部搬入（`CAbilityMove` 从 217 行降到 98 行，只剩重写钩子、字段与 shim）；第 35 轮点攻击组（`Begin/Execute/End` 与 `RetargetFromDamage`）与 `PointAttackExecution` 内部类整体搬到 `Src/Abilities/CAbilityMoveSystem.PointAttack.cs`，`CAbilityMove.PointAttack.cs` 从 348 行降到 40 行；第 36 轮 `CAbilityAttack` 的状态辅助组（`CommitAttackCooldown`/`MovementRange`/`CanRetainTargetOrder`/`ClearRetaliationAlarm`/`ChaseIsMovingWith`/`TryArmGuardReturn`/`Reset`/`OnTick`）搬入 `Src/Abilities/CAbilityAttackSystem.cs`；第 37 轮攻击相位机 `Execute`（前摇→伤害点→后摇、朝向门、`UnitAttacked` 事件、投射物/近战结算）搬入同一系统；第 38 轮守卫回营计时器组（`GuardReturn.cs` 整体）搬入 `CAbilityAttackSystem.GuardReturn.cs`；第 39 轮 `TargetOrder.cs` 拆成顶层 `TargetAttackExecution`（340 行）+ `CAbilityAttackSystem.TargetOrder.cs` 的订单入口，类上只剩 shim，`CAbilityAttack` 从 226→52 行；第 40 轮 `CAbilitySleepAlways`（213 行休眠/眩晕状态机）整体迁入 `CAbilitySleepSystem.cs`，类上只留字段与重写钩子转发，213→73 行；第 41 轮 `Ability` 的关卡数据读取层（`ReadFloat`/`ReadInt`/`ReadRawcodeList`/`ReadArtList`/`ReadAttachments`/`SelectLevelValue`/`SpecialAttachFields` 等纯静态读取，189 行）迁入 `AbilityDataSystem.cs`，`Ability` 以 `using static` 回落，1052→865 行；第 42 轮 `BindObjectData`/`RefreshRuntimeObjectData`/`RefreshLevelData`/`GetLevelString`/`GetLevelFloat(At)`/`GetLevelInt`/`ResolveLevelText`/`DataColumnOrFallback`/`ParseTargetRules`/`IsPersistentItemSpecialArt` 等装配方法迁入 `AbilityDataSystem`（`Ability` 留 6 行 shim，属性 setter 放宽到 `internal`），`Ability` 865→556 行；第 43 轮特效生成组（`PlayInstantItemEffect`/`SpawnAttachedArts`/`SpawnAttachedArt`/`SpawnSpecialArts`/`ResolveSpecialArtTarget`/`SpawnPointArts`）迁入 `AbilitySystem.Aftermath.cs`，`Ability` 556→523 行；第 44 轮 `RequiredHeroLevel`/禁用位掩码（`Disable`/`Enable`/`IsDisabledExcept`/`SetTechTreeLocked`）与 `reqLevel`/`levelSkip` 字段表迁入 `AbilityDataSystem`，`Ability` 523→495 行；第 45 轮 `SetLevel`/`TickCooldown`/`AdjustScriptVisibility`/`HasDispelSourceLevel`/`TryBlockIncomingSpell` 迁出，`Ability` 495→477 行（余下为原生虚钩子接口面与 `Member` 镜像属性）；第 77 轮 `CAbilityWarp` 逻辑迁到 `Abilities/CAbilityWarpSystem.cs`（类剩 22 行）；第 78 轮 `CAbilityPossessedGoldMine.BindUnderlying` 迁到 `Abilities/CAbilityGoldMineSystem.cs`；第 80 轮新增 `Abilities/AbilityDispatch.cs`，把 `Ability` 的 `OnTick`/`OnDeath`/`CheckCanUse`（两个重载）默认实现搬进去，基类只剩一行转发；第 79 轮 `CAbilitySleepAlways` 的 10 个查询（`SleepAllowsOwner`/`SleepAcquire`/`SleepHasBDoT`/`SleepSampleJitter`/`SleepScheduleVisual`/`SleepRemainingReview`/`SleepCancelReview`/`SleepScheduleReview`/`SleepRetainAbility`/`SleepQuery268`）迁到 `CAbilitySleepSystem`（类 79→69 行，`EnsureState` 放宽 internal），NativeMirror 侧投影调用改为直调系统；第 86 轮 `CAbilityMove` 的跟随订单状态（16 项：跟随订单/目标/移动执行器/足迹/四个标志/跃迁目的地与连接点/射程/校验委托等）搬进出击单位组件 `Units/Components/UnitAbilityFollowState.cs`，`CAbilityMove` 侧改同名属性带 fallback（首次访问或赋值时 `EnsureFollowState` 落组件）——**子系统 7 完成**（原生镜像适配层除外，属 G1-P） |

## G1 批次清单（第 413 轮口径快照 145，仅供批次划分参考；当前 94 = Model 51 + ModelView 43，第 60 轮实测）

其中 War3Sim 运行时层 51（下表）、Model 其它 22、ModelView 客户端 66、Hotfix 0；完整类名清单用上面的 grep 命令随时生成，文档只保留分组与批次策略。

| 批次 | 范围（类名） | 数 | 做法 |
| --- | --- | --- | --- |
| G1-E 事件层（收尾） | `EventContext` | 1 | 订阅表已实体化（第 295 轮）：`War3EventSubscriptions` 组件持 `List<War3EventSubscription>`，`EventBus` 只转发；`Trigger` 零调用方已删。剩余 `EventContext`：`MemberwiseClone` 快照、`_damageDispatch=this` 自引用与 `Health` 伤害派发里真实的 `Rent/Recycle` 租借使 struct 化不可行，需按 JASS 事件线程一起迁（entity 化），暂缓 |
| G1-M 地图/配置/资源（第 89 轮重新归类为**不迁 ECS**） | `TerrainGrid`、`War3ObjectData`、`War3TypeData`、`MpqArchive`、`War3ArchiveLease`、`War3ResourceManager`、`ResourceArchive`、`CampaignMapJsonContext` | 8（保留） | 实测复核后不改 Component/System：`War3ResourceManager` 三个使用点全是 `using var resources = new War3ResourceManager(...)` 的一次性资源句柄（`War3SlkReader.cs:124/131`、`War3DeathConfig.cs:44`），`War3ArchiveLease` 是 `IDisposable` 句柄 + 引用计数，`War3ObjectData` 是 SLK/TXT 合并后的只读数据容器（125 处 `.ObjectData` 多为值传递），`TerrainGrid` 是 A* 网格数据 + 纯查询。ECS 化只会把数据换成更慢的组件访问，不做；`GameDataSource` 第 329 轮已完成（`War3GameDataSource` Scene 组件 + 系统扩展） |
| G1-S 单例/门面/数据 | `JassGameNatives`、`Weapon` | 2 | 门面拆进 Scene 组件；`Weapon` 数据进 Unit 组件 |
| G1-O 订单/技能继承族 | `Ability`、`TargetAttackExecution`、`CAbilityMove`、`PointAttackExecution`、`CAbilityAttack`、`CAbilitySleepAlways`、`COrderPoint`、`COrderPoint2`、`COrderTarget`、`UnitLegacy` | 10 | 先拆 `MovementExecution : COrderPoint`；`Ability`/`OrderQueue` 数据面进 Unit 组件、执行进系统；`UnitLegacy` 最终降为纯门面（转发到组件） |
| G1-W 服务端门面/端口 | 0（第 392–395 轮退役全部端口接口，第 396 轮 `War3ServerSoundTables` 组件化，第 397 轮 `WorldHostBridge` 实体化） | 0 | `WorldHostBridge` 拆进 Scene 组件（`Session`/`Jass` 已 EntityRef，`Data/World` 待迁）；三个 Port 类按第 331 轮的模式改 EventSystem 事件/组件，`SoundEntry` 随 `War3ServerSoundTables` 数据化 |
| G1-P Pathing/NativeMirror（最后） | `CMoveReq`、`CPathingFootprint`、`PathingWorkScheduler`、`CPrClusterGroup`、`CPrCluster`、`MovementGroup`、`CBaseMap`、`CLrPath`、`CPoPos`、`NativeAgentSpatialQuery`、`Pyramid`、`CellRecordTable`、`CellRecordTable.Record`、`PathCursor`、`PrRelation`、`NativeRelationClock`、`MotionHost`、`TaskOwner`、`SearchEngine`、`SimWorld`、`CAgent`、`NativeAgentHandleTable<T>`、`CLrPathingAcc`、`CLrPathingSys`、`World`（MovementEvents partial） | 25 | 大行为类，逐个子系统搬进 Scene 组件的 `[EntitySystemOf]` 系统；`CellRecordTable.Record` 因继承保持 class，待记录表改值结构后处理 |
| G1-MV1 客户端表现/交互（Client/GameView） | 62 个 `[EnableClass]`，含 `ItemView`、`War3Text`、`Slot`、`QuestRow`、`ObjectiveRow`、`PerUnit`、`ListViewport`、`CameraNoise` 等表现/交互类 | 62 | 渲染与交互数据拆进 Scene 组件（`[ComponentOf(typeof(ClientScene))]`/World 层），行为迁 `[EntitySystemOf]`；宿主类里的静态委托随事件化清掉（21 个静态委托大多在此组） |
| G1-MV2 FDF/UI 框架（ModelView/Fdf） | `FdfLexer`、`FdfParser`、`FdfInflator`、`FdfUiFactory`、`FrameDefinition`、`FrameTemplateEnvironment`、`UiFrame`、`UiEventRouter`、`FdfCanvasSurface`、`GodotUiRenderDevice`、`GodotUiTexture` 等 12 个（第 97–99、389 轮全部改 `ET.Object`，本组清零） | 0 | 词法/解析器改静态纯函数 + 数据组件；`FrameDefinition`/`UiFrame` 转组件；Godot 渲染设备保留 class 但去 `[EnableClass]`（改 `ET.Object` 或拆 ModelView 子程序集） |
| G1-MV3 ModelView 其它（UI/Module、Launcher） | 0（第 398 轮 `GodotLogger`、第 399 轮 `MenuScreenHost`、第 400 轮 `CommandEntry`/`QueueEntry` 全部改 `ET.Object`/实体化） | 0 | 启动/输入宿主转 Scene 组件 + 系统；静态输入委托改 EventSystem 事件 |
| G1-H Hotfix | `War3ServerClientSender`（第 391 轮改 EventSystem 事件，Hotfix 已清零） | 0 | 原计划改 `[ComponentOf(typeof(Scene))]` 发送组件；实测 16 个调用点全在 `Model/Share`，Model 无法引用 Hotfix 的系统扩展，改走第 331 轮模式：Model 发 `War3ServerClientSend` 事件、Hotfix `[Event(SceneType.War3Server)]` 处理器用 `ProcessInnerSender` 转发 |

完整清单生成命令（四个包根）：见“当前度量”第一条。

## G1-Ab 切分表（第 28 轮侦察，能力/武器子系统）

| 类 | 文件 | 行数 | 迁移切法 |
| --- | --- | --- | --- |
| `Ability`（抽象基类） | `Src/Abilities/Ability.cs` | 1194 | 生命周期/施法/被动/自动施法四组虚方法按类型分发到 `AbilityDispatch`，类保留数据与虚方法一行 shim |
| `CAbilityMove` 四文件 | `CAbilityMove.cs`/`.PointRequests`/`.Target`/`.PointAttack` | 217+262+348+? | 移动/点攻击执行体（`PointAttackExecution`）先走 `COrderDispatch` 同款分发，类留字段 |
| `CAbilityAttack` 三文件 | `CAbilityAttack.cs`/`.TargetOrder`/`.GuardReturn` | 226+412+89 | 同上，`TargetAttackExecution` 是重点 |
| `CAbilitySleepAlways`/`CAbilityCreepSleep` | `Src/Abilities/CAbilitySleepAlways.cs` | 213 | 睡眠/唤醒状态机进 `AbilityDispatch` 的 Sleep 分支 |
| `CAbilityWarp`/`CAbilityGoldMineBase` 族 | 同目录 | 62+41 | 纯数据 + 少量 host 投影，可直接实体化或并入系统 |
| NativeMirror `CAbility` 族 | `Src/Core/Pathing/NativeMirror/Abilities/` | 约 700 | 原生镜像，等 `Ability` 主体完成后一起搬 |
| 辅助数据类 | `Buff.cs`/`ObjectDataBuff.cs`/`BuffVisualDataCache.cs`/`RallyPointPolicy.cs`/`ConstructionProgress.cs`/`RuntimeConfigCache.cs` | 187+99+50+103+348+281 | 数据缓存类，转 `ET.Object` 或 Unit 组件的数据子集 |

执行顺序：①`CAbilityRally`（已完成，第 28 轮）②`Ability` 基类的群体虚方法接线到 `AbilityDispatch` ③`CAbilityMove`/`CAbilityAttack` 两个大状态机 ④`CAbilitySleepAlways` ⑤NativeMirror 族。

## G1-O 切分表（第 7 轮侦察）

- `OrderQueue`：`Packages/Model/Server/War3Sim/Src/Components/OrderQueue.cs` 463 行 + `OrderQueue.CombatAbilities.cs` 45 行，struct 同时装 11 个状态字段和 30 个方法。目标形态是 `OrderQueue : Entity, IAwake`（只留字段/属性）+ `OrderQueueSystem` 的 `this OrderQueue self` 扩展。硬约束：ET0006 禁止实体类声明方法；字段必须改 public（扩展方法访问不到 private）。`OrderQueue.Current` 属性 setter 里回调 `OnOrderTargetChanged`，属性可以留、方法必须走扩展。
- struct 拷贝语义变化：改成 Entity 后，全部 `ref OrderQueue` 局部失效，共 5 处——`Packages/Hotfix/Server/War3Server/War3OrderQueueRequest_Apply.cs:10`、`Packages/Model/Server/War3Sim/Src/Units/UnitLegacy.Orders.cs:16`/`:76`、`UnitLegacy.Step.cs:35`/`:82`、`UnitLegacy.Lifecycle.cs:69`；`UnitLegacy.OrdersStorage`/`OrdersRaw` 的 `ref` 访问器同步改成引用返回。
- `COrder` 族是原生内存镜像：`X48/Y50`（+0x48/+0x50）、`Point54`（+0x54）、`TargetIds`（+0x58）、`Target64`（+0x64）、`VtableVa`（0x6fa4b030/0x6fa4b0c0/0x6fa4b1e8/0x6fa4b27c/0x6fa4b154），行为主要在 5 个派生类：`MovementExecution : COrderPoint`（1438 行）、`PlayerHarvestOrder`、`PlayerRepairOrder`、`BuildOrder`/`ConstructionWorkOrder`/`ResumeConstructionOrder`、`CastOrder`。
- 死虚槽：`COrder.SameDestinationAs` 的 5 个实现全仓零调用方（仅基类/override 互相引用），可以整条删掉，减少一个虚分派面。
- 机械替换教训：用脚本从 struct 里抽方法体做自动 `self.` 前缀不可靠（`if(...)` 会被方法签名正则误伤、注释与多行字段会错切成员边界），第 7 轮两次尝试都推倒重来；下一轮要么逐方法人工搬运，要么写 Roslyn 小工具一次性转换。
- 建议执行顺序：①删 `SameDestinationAs` 死虚槽；②`OrderQueue`/`UnitOrderQueueState` 合并成 Entity 并搬方法进 `OrderQueueSystem`（一轮）；③`MovementExecution` 先拆（游标/跟随状态进组件）；④`Ability`/`CAbility*` 家族。

## Effect 族（已完成）

`SpecialEffect`（319）、`ChainLightningBeamEffect`（320）、`AbilityLineMissileEffect`（321）、`AbilityMissileEffect`（322）、`RuntimeStampedeMissile`（323）、`RuntimeLavaBirthMissile`（324）、`RuntimeDarkSummoningTransit`（325）、`Projectile`（326）、`RuntimePocketFactoryMissile`/`RuntimeVolcanoMissile`（327）全部转为 Scene 子实体；`Effect`/`MissileEffect` 基类、`World.Effects`、`World.AddEffect`、`War3EffectPool.Items` 与渲染器 `Effects` 循环已删。`SpecialEffect` 的 Japi 矩阵、动画 seek（D-FX-02/03）、`SafeDelete` 语义逐字段搬运未改行为。

**SpecialEffect 试点结论（第 293 轮）**：适配器路线不可行。`SpecialEffect` 不是 Entity 且不在 `[EntitySystemOf]` 系统里，`scene.GetComponent/AddComponent` 被 ET0014 拦下；第 319 轮实测改正：把创建收进静态 `War3SpecialEffectOps`（`ET0111`/`ET0032` 对静态类不拦），在 `World.AddSpecialEffect` 里直接 `Scene.AddChild<War3SpecialEffect>()` 可行，无需 Hotfix 事件回填。

## G2 record 清理（57 条声明：Model 56 + ModelView 1）

- 分布：`Pathing/NativeMirror` **47**（`OrderPointData`、`MovementRequest`、`CPrCluster.CClMember`、`SeparationObject`、`PyramidLevel`、`NativeRelationClock.Timer`、`CantPath*`、`PathingWorkScheduler.Tier/SubTable/OwnerHistory` 等原生状态行）、`JassEconomy` 3（`TreeMember`/`DialogRef`/`DialogButtonRef`）、`GameCore` 3（`NativeCommandDescriptor<T>`/`NativeCommandCardState<T>`/`MapUnit`）、其余 4（`HeroStat`、`SharedArchive`、`Parsed`、`PathingTextureMask`/`PathingOverlay` 所在的值行）。
- 判据没有变：**承载引用身份与原地可变状态的 record 只能随宿主实体化**，机械转 struct 会破坏 `list[i].Field = x`/`with`/引用计数语义。上一批已经把这些类别试过并回退（`OrderPointData` 带 `OnZeroReferences` 引用计数、`ContextLinkNode` 自引用链表、`TimerQueueNode` 原地置标志）。
- 纯位置 DTO 只剩 `PathingTextureMask`/`PathingOverlay` 两条，但 41 处 `== null`/`??=` 依赖使 struct 化直接 `CS0019`，保留到宿主 `TerrainGrid`/`War3TypeData` 迁组件时一并收编。
- 转换前必查：字典键/HashSet 成员（`ArchiveKey` 类问题）、`with { }` 重建、`==` 相等比较、`FirstOrDefault` 后改字段。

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
