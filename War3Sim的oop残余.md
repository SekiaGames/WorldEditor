# War3Sim 的 OOP 残余（Launcher）

## 1. 判断标准

一个类型算「已 ECS」还是「OOP 残余」，只按形状判断：

- **已 ECS**：`Entity`/`Component`（`[ComponentOf]`、挂在 WorldEntity/Unit/Scene 上）、`AEvent`/`EventSystem`、`enum`、`struct`（数据载体）、`static class` 扩展方法（行为）、`readonly` 数据常量（`[StaticField]`）。
- **OOP 残余**：普通 `class`——尤其是带继承链、以 `new` 构造、用字段保存状态、方法直接改自身状态的类型。

行为只能落在 `[EntitySystemOf]` 系统、`[Event]` 处理器或扩展方法上；`Entity` 上只放字段。分析器强制：`ET0006`（实体上禁止方法）、`ET0007`/`ET0010`（组件归属）、`ET0011`（容器不得存 Entity）、`ET0014`（禁止 `[EnableAccessEntiyChild]`）、`ET0024`（禁止 `[AllowEntityMember]`）、`ET0032`（Model 程序集非 Object 类必须标 `[EnableClass]`）、`ET0204`（禁止 record，已提为 error）、`CCD001`（禁止声明 class）。

## 2. Launcher 现状（2026-12-12）

**仿真层**

- `WorldEntity`：每张地图一个，27 个 `[ComponentOf(typeof(WorldEntity))]` 组件承接世界状态（事件订阅、特效池、采集认领、物品放置、午夜色、目标/排斥/集结点成员、英雄选择序、掉落表、对话/定时文字/作弊/建筑掩码缓存、路径工作队列、CLrPathingSys/Acc、PathingMap、Terrain、`War3GameplayConfig` 相关等）。
- `UnitLegacy`：已长成「组件容器 + 门面属性」，状态在 `Src/Units/Components/` 102 个组件里；`*Fallback` 双轨字段已清零；创建即绑定（`UnitFactory.Create` 的 bind 钩子 + `World.BindCreatedUnit`）保证实体先于类型初始化存在。
- 配置：配置表仍是 class（`War3ObjectData`/`War3TypeData` 家族），P0 只完成了武器数据化与枚举化，配置实体化尚未动。
- 事件：`EventContext` 只剩字段 + `EventContextSystem` 扩展；`War3EventSubscriptions` 是 WorldEntity 组件。
- 容器：组件内只放 `List<EntityRef<T>>`，不再放实体引用本身；`World` 上只存标量缓存（版本号、uch 上限、tick 等）。

**客户端**

- 场景：`War3GameScene` 只留 1 个字段（`EntityRef<Scene>`），状态都在 `War3SceneStateView` 及其 `[EntitySystemOf]` 系统（30 个系统文件）。
- 单位：`Unit`（视图）与 `EcsUnit`（镜像实体）都是 Entity，`UnitVisualComponent`/`UnitAnimationComponent`/`UnitShadowComponent`/`UnitSceneComponent`(已并回) 按职责拆组件。
- 相机/HUD/输入/地面物品/浮动文字/特效/建筑放置/拖拽预览：均已实体化为 Entity + 组件 + 系统。
- UI：`GameHudScreen` 等仍是 `Control` 子类（Godot 节点生命周期），按保留项处理。

**规约**

- 不写注释；名字表达功能。
- 不用 `record`、不用 static 辅助类（用扩展方法）、不用 `[EnableAccessEntiyChild]`/`[AllowEntityMember]` 绕过分析器。
- 每次改动：`dotnet build Launcher.csproj` 0 Error → 按 `测试流程.md` 冒烟。

## 3. 剩余 OOP 规模（`/Volumes/Data/Work/WorldEditor/OOP备份/`）

备份目录保存「尚未实体化」的 War3 逻辑快照，每轮同步一次，用于评估工作量：**361 个文件 / 60,880 行**（只收普通 class，enum 与 static class 不收），分组与逐文件行数见其 `README.md`。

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
| `ModelView/.../Camera/War3Camera.cs` | 992 |
| `ModelView/.../War3GameScene/Presentation.cs` | 970 |
| `ModelView/.../War3GameScene/Ui.cs` | 964 |

按区域：运行时技能装配 187 个 / 23,273 行；视图层 54 个 / 14,356 行；路径镜像 42 个 / 13,821 行；`World` 1 个 / 764 行；Jass 引擎门面 18 个 / 6,919 行；技能/Buff 28 个 / 1,787 行；`Src/Abilities` 17 个 / 1,598 行；`UnitLegacy` 分片 11 个 / 731 行；资源 2 个 / 665 行；订单族 9 个 / 609 行。

## 4. 剩余路线（按已冻结的 P0→P5）

**P3 门面收缩（进行中）**

- `World`：已完成门面收缩。13 个分片里的行为全部迁成静态系统扩展方法（`WorldSpatialSystem`、`WorldTargetingSystem`、`WorldRelationMemberSystem`、`WorldMechanismMemberSystem`、`WorldDamageMemberSystem`、`WorldRepulseCandidateSystem`、`WorldUnitLookupSystem`、`WorldUiMemberSystem`、`WorldHeroSelectionOrderSystem`、`WorldSpatialFlushSystem`、`WorldOrderTargetNotificationSystem`、`WorldRallySystem`，加上此前的 `WorldEntityAccessSystem`），调用点语法不变。`World.cs` 620 行只剩状态门面（组件转发属性）与 6 个真逻辑入口：`AttachScene`、`Publish`、`BindCreatedUnit`、`CreateUnitById`（委托）、`PrimaryWorkersOf`、`ApplyExternalUnitStates`。状态字段全部下沉到 `WorldEntity`/`Scene` 组件（`War3ClockState` 家族、`War3HeroSelectionOrderState`、`War3RepulseCandidateState`、`War3SpatialPendingState` 等），`GuardTimerClock`/`MemberRelationClock` 已是扩展方法。游标结构体（`RelationMemberCursor`/`RescueUnitCursor`/`PlayerUnitCursor`/`SpatialUnitRecord`）提到顶层，类型名不变。
- `JassGameNatives`：4 个 partial 文件 / 2,467 行仍是 `public sealed partial class`。已迁 42 个分片的行为到 `public static class` 扩展系统，覆盖玩家资源/种族/变形/常驻属性/取消召唤/评分/声音/幻象背包/玩家名/运行工具/常驻物品进度/联盟控制/英雄死亡反馈/聊天/食物事件/交互接触/英雄苏醒/订单请求/常驻物品世界/单位枚举/订单形态/立即订单/常驻物品效果/环境查询/食物/采矿计时/可破坏物枯萎/单位查询/物品使用请求/背包视图/常驻物品属性书/英雄经验/对象规则/掠夺/闲置农民/近战/树木成员/计时器事件/物品实体/订单目标/订单控制/FourCC/科技/声音系统/英雄状态/商店/生产/可破坏物/建造。嵌套 `HarvestTiming`/`HarvestMineTiming`/`ItemUseRequest` 已提到顶层；`PlayerRepairOrder`、`PlayerHarvestOrder` 等 COrder 类型留在门面 partial。剩余 4 个大门面与下一步见 §8。
- 路径镜像：需要先做「脱镜像基类」设计决策（`COrder` 家族继承 `CAgentWar3`，`CLrPath`/`CPrCluster`/`MovementGroup`/`CPathingFootprint` 是原生布局镜像），否则实体化会破坏与原生的字段对齐。
- 订单族：`COrderPoint → COrderPoint2 → COrderTarget` 继承链要按「订单 = 实体 + 枚举 + 字段」重写，才能动 `MovementExecution`。

**P4 Ability/Buff**

`Runtime*Ability` 187 个文件是 `Ability` 子类，每个含 `OnCast`/`OnTick` 行为。统一路线已定：`Ability` 抽象 → `AbilityAspect` 组件 + `[EntitySystemOf]` 处理器，先做 2–3 个试点（攻击/移动/光环）再批量。

**P5 视图**

`War3Camera`、`GameHudScreen`、`MeleeHudController`、`MapSelectionScreen` 是 Godot `Control`/`Node` 子类，生命周期由引擎驱动；按 T1/T2 的「宿主字段归零 → 状态进场景组件 → 系统驱动」范式逐个收。

## 5. 保留项（已复核，不再作为迁移目标）

- **静态数据常量**：`War3GameplayConfig.Default`、`War3FloatingTextStyle`、`FrostArmorConstants`、`MiscData` 表、`CommandStrings`、`TopBarFrame`/`AboutDialogFrame`/`UnitInfoPanelFrame`/`MinimapFrame` 的静态只读表——字段全 `readonly`，无状态变更；`ET0015` 强制 static 字段带 `[StaticField]`，改组件是纯搬运。
- **MemoryPack 消息 DTO**：`War3AbilityCooldownInfo` 等 5 个 `[EnableClass]` 是 ET0032 的豁免标记，改 struct 会动 `War3UnitMessages` 协议结构（§7 边界），保留。
- **资源租约/句柄**：`War3ArchiveLease`、`War3ResourceManager` 等 `IDisposable` 生命周期对象，保留。
- **行为树特性/诊断类型**：`BTInput`/`BTOutput` 等特性类型，保留。
- **原生镜像**：`NativeMirror/**`、`CPoPos`、`PathCursor`、`SearchEngine`、`UnitMotion`、`TaskLinkage` 等带 `+0x??` 偏移注释的布局镜像，按 §7 边界保留；`[EnableClass]` 目前全仓库 76 个（Model 40 / ModelView 27）。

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

- 通过标准同 `测试流程.md`：经济行金/木增长、农民 ≥ 6、祭坛/兵营 `在建=False`、英雄 `hpal` 出现且参战、步兵 ≥ 2、野怪被击杀；`grep -ciE "exception|unhandled"` 为 0。

## 7. 边界

- 不改 `test/ET/Packages`（ET 框架原实现）与 `MemoryPack` 第三方包。
- 不改 FDF 引擎与新增插件（第三方打包管理）。
- 不改 JASS 镜像运行时与 `War3UnitMessages` 的 message 结构。

## 8. 交接信息（2026-12-12，Round 20 收尾）

### 8.1 当前进度

- 整体残余：**361 文件 / 60,880 行**（`OOP备份/README.md` 同步），已迁 Jass 门面 **42 个分片**。
- `JassGameNatives` 门面剩 **4 个 partial / 2,467 行**：`JassGameNatives.cs`(541，核心句柄/上下文，计划保留)、`JassGameNatives.Environment.cs`(801)、`JassGameNatives.Harvest.cs`(584)、`JassGameNatives.OrdersAndItems.cs`(541)。
- 最近提交：`1ac2eec0`（建造）、`cd639e6b`（可破坏物）。每轮一个提交，提交信息用中文。

### 8.2 迁移落点（接手先看这些）

- 组件统一放 `Launcher/Packages/Model/Share/War3Sim/Src/Components/`，命名 `War3*RuntimeState`/`War3*State`，`[ComponentOf(typeof(WorldEntity))]`，只放字段。
- 系统扩展方法放 `Launcher/Packages/Model/Server/War3Sim/JassEconomy/*System.cs`，`public static class`，实例方法形态为 `(this JassGameNatives self, ...)`，纯函数形态 `internal static`。
- 事件：`War3GameEventQueue` 在 `Attach` 里统一 `EventBus.On(world, GameEvent.X, ...)`；新增事件往 `GameEvent` 枚举末尾追加，`EventContext` 加字段。**不要在 Entity 上放 `class`/`Action`/event**（ET 分析器 ET0006/ET0010/ET0032 会拦）。
- 嵌套订单类型（`PlayerRepairOrder`、`PlayerHarvestOrder`）属于 COrder 行为对象，允许留在门面 partial；`COrder` 家族与路径镜像（`CAgentWar3`/`CLrPath`/`MovementGroup`）按 §7 边界暂不动。

### 8.3 已知坑（脚本迁移时踩过）

- 生成脚本识别方法定义时只认「行首 4 空格」的签名，否则续行上的同名调用会被插 `self` 参数，产生语法错。
- 兄弟方法前缀替换后要排除定义行本身（`(?!this JassGameNatives self)`），否则会生成 `static  Name(...)` 之类的坏行。
- 嵌套类型限定名只加在类型引用上，构造函数名不能加（否则 `public X.Y(` 语法错）。
- 跨文件调用（`TrySpendResources`/`RefundResources`/`Player`/`CanSpendResources`/`TryAutoEntangleGoldMine`）需要 `self.` 或 `JassXxxSystem.Y(self, ...)`；`World.TickSeconds` 是静态，用 `ET.OpenWC3.World.TickSeconds`。
- 外部文件补 `using ET.OpenWC3.Game;` 才能用扩展方法；Hotfix 侧文件命名空间是 `namespace ET.OpenWC3;`，using 要加在 namespace 之后。

### 8.4 验证流程（每轮固定）

```bash
cd /Volumes/Data/Work/WorldEditor/Launcher
dotnet build Launcher.csproj -v q --nologo | grep -E "Error\(s\)"
pkill -f "smoke --run-seconds"
/Applications/Godot_mono.app/Contents/MacOS/Godot --path . -- \
  --play '(2)BootyBay.gmap' --race 1 --players 1 --time 2 \
  --smoke --run-seconds 600 > /tmp/smokeN.log 2>&1
grep -ciE "exception|unhandled" /tmp/smokeN.log
grep -E "\[SMOKE\] (状态|经济|升级结果)" /tmp/smokeN.log | tail -3
```

- 冒烟脚本 `Launcher/Packages/ModelView/Client/.../War3GameScene.Smoke.cs` 已支持「英雄到 2 级后 5 秒自动退出」（`Client.RunControl.ExitRequested`），`--run-seconds 600` 只是兜底；验收看退出码 0 + exception 计数 0 + 经济/建筑/部队行正常。
- 当前基线（smoke69）：`0 exception`、`金 11805 / 木 1200`、`农民 8`、`建筑 8`、`部队 17`、英雄 `hpal Lv2`。

### 8.5 下一步（建议顺序）

1. `JassGameNatives.Environment.cs`(801)：过场计时 `_cinematicSceneRemaining` 进组件，`EnvironmentChanged` 事件改走 `EventBus`，其余按 `JassEnvironmentQuerySystem` 的方式拆。
2. `JassGameNatives.Harvest.cs`(584)：`_goldChannels`/`_goldChannelScratch` 进 `War3HarvestRuntimeState`；`PlayerHarvestOrder` 保留为门面内嵌套类型，构造函数里的 `Func` 委托收敛为对系统方法的直接引用。
3. `JassGameNatives.OrdersAndItems.cs`(541) 与核心 `JassGameNatives.cs`(541)：只拆业务域，核心保留 `World`/`Objects`/句柄存储。
4. P3 完成后进 P4：`Runtime*Ability` 先做攻击/移动/光环 3 个试点（`AbilityAspect` 组件 + `[EntitySystemOf]`），再批量。
5. 进行中待办：英雄与部队同时抵达怪点、复活后 XP 不清零（复活已实现待复核）、英雄滞后。

### 8.6 协作约定

- 每次改动先说明本轮目标与阶段；改完 build + 冒烟 + 更新 `War3Sim的oop残余.md` 与 `OOP备份/`（`OOP备份` 只收普通 class，enum/static class 不放）。
- 不写注释；不留历史变更说明；不回退兼容。
- 用户明确要求：ECS 里不用 `class`/`Action`，参考 `test/ET/Book/` 的事件机制。
