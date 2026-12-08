# War3Sim OOP 残余与 ECS 化计划

适用范围：`Launcher/Packages/Model/Server/War3Sim`（含 Share 侧组件）与其 Hotfix 系统。按 ET/ECS 风格逐批迁移，每批保持 `dotnet build Launcher.csproj` 0 错误、`--headless --quit-after 300` 冒烟 0 异常。

## 当前度量（2026-12-08，第 20 轮后）

| 指标 | 现值 |
| --- | --- |
| `[EnableClass]` 附着在 `class` 上的残留 | 122 处（Pathing 39、Configuration 10、其余 73） |
| `record` 声明（垫脚石，终态清零） | 304 处（Pathing 81、Configuration 33、其余 190） |
| OOP 残余合计（class + record） | 426 |
| 接口（含 Ports） | 10 个 Ports，也属待清零；路线见 G2b |
| 静态 `Action/Func` 字段 | 0 |
| 非 Ports `interface` | 0（Ports 保留 10 个边界接口） |
| 真实 CCD001 环 | 1（自动施法环） |
| 构建 / 冒烟 | 0 错误 / 300 帧 0 异常 |

Ports 清单：`IWar3ClientCommandPort`、`IWar3EventPipelinePort`、`IWar3JassRuntimePort`、`IPathingPort`、`IRelationPort`、`ITerrainPort`、`IWar3WorldClockPort`、`INativeContactPort`、`IWar3FogPort`、`IWar3SceneStatePort`。

## 目标

1. **G1**：`[EnableClass]` 清零——数据类→Entity/组件/静态数据/`record`，行为类→`[EntitySystemOf]` 系统或 `EventSystem` 事件。
1b. **G1b（本节新增）**：`record` 不是终态，只是改造中间态；按“纯值数据→`readonly struct`/静态只读表、有身份/生命周期→Entity 组件、多态→系统”继续清，逐轮计入。
2. **G2**：不写新接口/静态委托。Ports 不是终态（用户确认 Ports 亦不属于 ET/ECS）：G2b——把 Ports 从 `interface + 适配器` 改成 `Scene 组件 + 静态系统 + EventSystem 事件`，逐轮清零。
3. **G3**：消灭 CCD001 真实环（自动施法）。
4. **G4**：`record` 仅用于纯数据（无 flag、无基类、无须改字段）；虚成员不强制数据化（值语义不确定）；禁止为消分析器改语义。

## G1 剩余 122 个 class + 304 个 record 的路线

- **Pathing 39**：`NativeMirror` 原生镜像多为输入/输出上下文，按“结构体内聚 + 删类”处理；大行为类（`SearchEngine`/`PathCursor`/`CPrCluster`/`MovementGroup`/`CLrPath`/`Pyramid`）按调用链迁到系统或收敛为静态函数。
- **Configuration 11**：`RuntimeAbilityNumbers` 等配置读取器→`record` 数据表或静态只读结构。
- **其余 26**：`Src/Abilities/CAbilityMove`、`Src/Orders/COrder`、`JassEconomy`、`Local` 等，同样按“数据→组件/record、行为→系统”拆。
- 纪律：先跑探针/行为对比再删；每批 `dotnet build` + 300 帧冒烟。

## 最近完成批次

- **第 14–17 轮**：record 化与结构残渣清理——`FloatingText`、`CantPathFogVisibilityShape`、`MapUnit`、`NativeCommandDescriptor<T>`、`HeroStat`、`Job`、`TargetRequest`、`OwnerBinding`、`AgentAssociation`、驯兽系 buff 状态表等；`CLrPath.s_byUnit`→`UnitLegacy.Path`、`CastShapeCache`→`AbilityTypeData`、`BuffVisualDataCache`→`War3TypeData.BuffVisuals`。
- **第 18 轮**：`UnitAdded`/`UnitStepCompleted` 改 `World` 事件（✅）；Pathing `SearchEngine`/`CLrPath` 大动作延后（风险高）。
- **第 19 轮（✅ 已验证）**：`CargoTransport` 状态类（239 行）→ `UnitCargoHoldData` 组件 + `UnitCargoHoldOps` 静态系统，删除旧文件；真实探针验证载具装载→跟随→卸载全链路（同轮修了 `Detach` 的 EntityRef 比较回归）。
- **第 24 轮**：删 2 个零引用 record（`AcarCapacityData`、`LobbyConfiguration`），`Delivery` 转普通 `struct`；`Landing`/`Contribution` 因多态记录（`AttackImpactPayload`）/null 语义回退。record 306→304，合计 428→426。**Ports 明确纳入待清零范围**（见 G2b）。
- **第 23 轮**：14 个 Pathing 数据/工具类转 `record`（`Inputs<T>`、`PyramidLevel`、`PlacementQuery`、`NativeRng`、`NativeWpmGrid`、`AgentTimer`、`NativeFineSlotCursor`×2、`MovementRequest`、`PathingSingleton`、`NativeMemberRelationClock`、`CPriorityQSlim`、`Timer`、`CantPathRelationObjectPlane`；`AbilityContainer` 因 `: Component` 无法 record，回退）。class 136→122，record +14；合计仍 428。**从本轮起 record 计入每轮指标，清理目标同 class。**
- **第 22 轮**：10 个 Pathing 数据/工具类转 `record`（`NativeCombatTimer`、`NativeAttackTimers`、`NativeScriptRandom`、`NeighborBucket`、`CPoModifier`、`PointAgentBinding`、`AbilityAgentHandleTable`、`CantPathAbilityTypeRegistry`、`CantPathPlacementTypeRegistry`、`War3NativeTimerQueue`），并清除 18 个文件里 `record` 上方残留的 `[EnableClass]`；136（146→136）。
- **第 21 轮**：9 个 Pathing 纯数据类转 `record`（`CantPathCandidateRank`、`CantPathRelationSpecialPlane`、`NativeAgentReferences`、`NativeAngularState`、`PoPointPool`、`SeparationObject`、`StepGate`、`TaskOwnerRegistry`、`NodeHeap`），无继承、无相等性比较调用。
- **第 20 轮**：4 个 `Step(Scene)` 静态场景步进类（`UnitAttackAcquire`/`UnitRetaliate`/`UnitAttackCadence`/`UnitIdleAcquire`）并入 Hotfix 的 per-unit 系统 `War3UnitTickSystem`（`unit.Step()`），场景查询改用 `Unit.Parent` 世界；删除 4 个 Model 文件（约 194 行）。

## G3 CCD001 现状

唯一真实环：`UnitLegacy.Tick → CAbilityAutoCast.Tick → CAbility.Cast… → UnitLegacy.…`。第 20 轮把场景级步进改为 per-unit 后环仍在；下一步尝试把自动施法的选择与执行拆到不同的逐单位入口（先选中，再在下一 tick 执行），或对自动施法改事件驱动。

## 验证方式（固定）

- 构建：`cd Launcher && dotnet build Launcher.csproj`（必须全量，不要 `-p:BuildProjectReferences=false`）。
- 冒烟：`cd /Volumes/Data/Work/WorldEditor && "/Applications/Godot_mono.app/Contents/MacOS/Godot" --headless --path Launcher --quit-after 300 "res://test/map_gmap/test.gmap"`，统计 `Exception|ERROR` 为 0。
- 行为探针：临时加 env 开关 + `War3SimWorldStarted`/`World.StepCore` 钩子，跑完即删；不得把调试代码留库。
