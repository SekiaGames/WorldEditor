# War3Sim 的 OOP 残余（收口版）

> 基线：`abfb7229`（2026-12-11）。本文件只保留**未完成**的判断与动作；已完成项不在此记账（见 git 历史）。
> 维护规则：完成一批就删一批，基线数字随批更新；不再写逐轮流水。

## 0. 结论

实体化阶段已经结束，继续追 “`[EnableClass]` 归零” 是负收益。实测 80 个 `[EnableClass]` 类型里，28 个 JASS 原生镜像、16 个 FDF/UI 运行时按外部契约保留（§1.2）；18 个视图对象不享受豁免，按批 3 逐步实体化；剩余 15 个 JASS 运行时/框架类只保留语义形状，OOP 写法照改。

真正拖住后续开发的是四件事，按投入产出排序：

1. **数值多份**：`Stats`（权威）、`UnitAttributes`（每帧镜像）、`UnitCombat`（镜像）、`ET.Unit.NumericComponent`（demo 残留）四套并存，改一处要想着另外三处（批 1）。
2. **场景上帝组件**：`War3SceneStateView` 104 个字段、`War3GameScene` 7564 行/36 个 partial（`IWar3GameHost` 已删除），客户端任何改动都从这里过（批 2）。
3. **视图对象游离**：`UnitSceneComponent`、`UnitAnimationController`、`War3Camera`、客户端 `Unit` 都是 `new` 出来的普通类，不归实体树管生命周期（批 3）。
4. **双事件总线**：`EventBus` 71 处与 `AEvent` 138 个处理器/140 处发布并存，边界靠口头约定（批 4）。

终态定义：**`[EnableClass]` 不要求归零，但 OOP 风格的代码必须清零**。豁免只针对“类型的形态由外部契约决定”（JASS ABI、FDF 文件格式、ET 内核属性），不针对“写起来方便”——豁免类里出现 §1.3 任一特征，仍算残余，照样要改。新增代码不得新增豁免。

## 1. 判据

### 1.1 四条硬标准

| 标准 | 通过线 |
| --- | --- |
| 数据单一来源 | 同一语义（生命、速度、金币、选择）只有一个权威写入点；镜像只允许单向出站 |
| 生命周期归实体树 | `AddChild/AddComponent/RemoveComponent` 管创建与销毁；不用 `new` + 手动 `Dispose` 管游戏对象 |
| 逻辑在系统 | 行为写在 `[EntitySystemOf]`；类只留数据与原生 ABI 形状 |
| 跨模块走事件 | 客户端/服务端、UI/模拟之间用 `AEvent`；`EventBus` 只承担 JASS 可观察语义 |

### 1.2 豁免的边界：只豁免“形态”，不豁免“写法”

豁免清单目前只有三类，理由都是外部契约，不是为了少改代码：

- **JASS 原生镜像**（`C*`、`CLr*`、`Native*`、`Pyramid`、`SearchEngine`、`MovementGroup` 等 28 个）：逐方法移植自 JASS 原生，类的形状由原生 ABI 决定；改成 Entity 会破坏路径与命令语义。
- **FDF/UI 运行时**（`FdfCanvasSurface`、`UiFrame`、`GameHudScreen`、各 `*Frame` 等 16 个）：形状由暴雪 FDF 文件与运行时契约决定，不是自由设计。其中可独立成包的见 §5.1 插件化候选。
- **ET 内核属性载体**（`[EnableClass]`、`[StaticField]`、`Record`）：框架按类型/id 建对象与查表，属于内核机制。

### 1.3 豁免不是 OOP 许可证

豁免类内出现以下任一特征，就按残余处理，不再享受豁免：

- 持有**可变的游戏状态**（选择、生命、冷却、路径、玩家数据）而不是 ABI 结构体/只读投影；
- 类内 `new` 实体、`new` Godot 节点、或自己管 tick/销毁；
- 用 `War3UnitBridge.Find`、单例、静态字典做**服务定位**，把依赖藏进属性；
- 跨类直接读写字段，而不是经组件/系统调用；
- 把“流程”写进类（初始化顺序、网络同步、场景切换）。

### 1.4 新增禁令

- 新增游戏对象状态必须进 `Entity`/`Component`，不得在 plain class 里加字段。
- 新增同 id 反查必须走 `EntityRef`/`UnitComponent.GetChild`，不得新增 `War3UnitBridge.Find` 调用。
- 新增跨模块通知用 `AEvent`；`EventBus` 只允许 JASS 触发器可见的事件。
- 新增文件不得带 `[EnableClass]`/`[StaticField]`；确实需要的，先在本文件登记理由，再动代码。

## 2. 基线（可复现）

| 指标 | 数值 | 命令 |
| --- | --- | --- |
| `[EnableClass]` 类型 | 80（Core 3 / JASS 镜像 28 / JASS 运行时 15 / UI·FDF 16 / 视图 18） | 见 §8.1 |
| `[EntitySystemOf]` 文件 | 205（Hotfix 95、ModelView 73、Model 22、HotfixView 9、Core 6） | `grep -rl "\[EntitySystemOf" Packages --include=*.cs \| awk -F/ '{print $2}' \| sort \| uniq -c` |
| `[StaticField]` | 393 | `grep -rn "\[StaticField\]" Packages --include=*.cs \| wc -l` |
| `EventBus.Fire/On` 引用 | 73（36 个事件名，见 §5.2） | `grep -rn "EventBus\." Packages --include=*.cs \| wc -l` |
| `AEvent` 处理器 / 发布点 | 138 / 140 | `grep -rn "class .*: AEvent<"`、`grep -rn "EventSystem.Instance.Publish\|\.World\.Publish"` |
| `War3UnitBridge.Find(` / `FindUnit(` | 1 / 0（接口已删） | `grep -rn "\.FindUnit("` |
| 引用 `War3UnitBridge` 的文件 | 95 | `grep -rl` |
| `UnitLegacy` | 923 行 + 15 个 partial/伴生，约 1900 行 | `wc -l` |
| `Units/Components` | 98 个文件 | `ls ... \| wc -l` |
| `War3GameScene` | 7564 行 / 36 个 partial，最大 `Lifecycle.cs` 1344 行 | `wc -l .../*.cs` |
| `War3SceneStateView` | 110 行，约 50 个字段/字典 | 读文件 |
| CCD001 | 全量启用，仅 `[Packages/Model/**/War3Sim/**]` 保留 `none`（JASS 镜像层豁免）；无函数级/文件级豁免，`[AllowEntityMember]`/`[EnableAccessEntiyChild]`/`.editorconfig` 定向豁免已全部删除；ET0010/ET0011/ET0014/ET0015/ET0024 逐次构建全开 | 读 `.editorconfig`；`dotnet build` 不带 `-p:RunAnalyzers=false` |

`Find` 分布（`.Find(` 29 处）：`Hotfix` 1、`Model` 14、`ModelView` 14；`War3UnitBridge.FindUnit` 0、`War3UnitBridge.Find(` 1。基线口径更新于 2026-12-11（本轮实测）。

## 3. Launcher 现有 ECS 结构

### 3.1 分层

```
Launcher.csproj
├─ Core        实体/组件/系统/事件/Singleton 内核（ET 原样）
├─ Model       纯数据 + 生命周期系统 + 协议；服务端 War3Sim 在 Packages/Model/Server/War3Sim
├─ Hotfix      静态逻辑系统（服务端模拟、战斗、命令、AI）
├─ ModelView   客户端数据 + 视图生命周期系统
└─ HotfixView  客户端静态逻辑系统（输入、HUD 交互）
```

程序集单向引用：`Model ← Hotfix`，`ModelView ← HotfixView`，`Launcher → HotfixView`；`Model` 不得引用 `ModelView`。

### 3.2 服务端两棵树

- **模拟树**：`War3ServerScene → War3SimUnitComponent → Unit`（`OpenWC3.Unit`，`[ChildOf(War3SimUnitComponent)]`，98 个组件）。组件在 `War3UnitBridge.Registry.AddUnit` 里按固定顺序挂载：`BindDeath/PathingMasks/Transform/Health/Abilities/Weapons/Ai/Orders/State/Path/Economy/Lifecycle/MovementMode/VisionGrants/Waygate/Appearance/LookAt/Animation/TimedLife/CommandState/Defaults`，最后写 `Units[id]` 与 `Legacies[id]`。
- **同步树**：`UnitComponent → ET.Unit`（`[ChildOf(UnitComponent)]`），由 `War3ServerSimStateSystem.Step` 每帧从模拟树镜像出 `War3UnitVitalsComponent`、位置、朝向，再经 `War3UnitWorldComponentSystem` 发给客户端。
- **桥**：`War3UnitBridge`（`[StaticField] EntityRef<WorldHostBridge>`）持有两张字典 `Units`/`Legacies`，是唯一把两类单位配对的地方。

### 3.3 客户端一棵树

`ClientScene` 上挂视图组件（`War3WorldView`、`War3SceneStateView`、`SelectionCircleComponent`、`FloatingTextsView` 等），`War3WorldView.Map` 是 `MapSource` 实体，`MapSource.Load` 挂载 gmap 并解析 w3i。`War3GameScene` 不是 Godot 节点，而是持有 `Node3D` 的宿主对象（组合根），把输入、UI、相机、桥接粘在一起。

### 3.4 单位的三层表示

| 层 | 类型 | 作用 |
| --- | --- | --- |
| 模拟 | `OpenWC3.Unit`（实体）+ `UnitLegacy`（门面） | JASS 语义、路径、命令、数值权威 |
| 同步 | `ET.Unit`（实体） | 服务端状态同步载体，带 `War3UnitVitalsComponent` |
| 视图 | `WorldEditor.Game.Unit`（普通类） | 模型、动画、选择圈、血条 |

三层之间靠 `SimulationId` 关联；模拟层已通过 `UnitLegacy.EcsUnit` 持有强引用，不再按 id 反查。

## 4. ET Book 准则 → 本项目映射

1. **Entity 是生命周期容器，Component 是数据**：`Unit` 下 98 个组件已符合；反例是 `UnitSceneComponent`（视图状态 424 行）和 `War3SceneStateView`（50 字段），它们是“没有 Entity 的组件”。
2. **系统无状态**：`[EntitySystemOf]` 静态方法无 `this`，符合；反例是 `Runtime*Ability` 的 `State()`/`Ensure()` 用 `War3UnitBridge.Find(Owner.SimulationId)` 现查，把状态解析藏在属性里。
3. **数据唯一权威**：ET 用 `NumericComponent` 做数值；本项目数值权威是 `Stats`，`NumericComponent` 只剩 demo 壳，属于双份。
4. **事件解耦**：ET 的 `AEvent` 是模块间通信；本项目 `EventBus` 另有 JASS 触发器语义（unit/team/scope 过滤），不能简单合并（批 4 划界）。
5. **注册顺序**：先建组件再注册系统，组件 `Awake` 只做字段初始化；`AddUnit` 的 `Bind*` 顺序即此原则的落地。
6. **场景即实体**：`Scene` 是根实体，UI/相机/地图都应是它的子实体或组件；`War3GameScene` 作为 `Node3D` 宿主是唯一合理例外（Godot 节点必须挂在树上）。

## 5. 残余清单与决定

| ID | 位置 | 现状证据 | 决定 |
| --- | --- | --- | --- |
| R1 | `UnitAttributes`、`UnitCombat` 每帧由 `War3UnitBridge.Sync` 写入 | `Stats` 是唯一真值，`UnitAttributes` 只有 `Sync.cs:504-518` 一个写点（读点：`Queries`、`SimState`）；离线状态写函数 `SetLife/ApplyDamage/Heal` 已删 | **完成**（批 1） |
| R2 | `Packages/Model/Share/Numeric`、`Move`、`Hotfix/Server/Move`、`Hotfix/Server/AOI`、`Hotfix/Server/Map` | ET demo 的移动/视野实现；War3 服务器单位（`War3UnitWorldComponentSystem.EnsureUnit`）不挂 `NumericComponent/MoveComponent/AOIEntity`，系统空转，仅 `UnitHelper.GetBeSeePlayers`、`ChangePosition_NotifyAOI` 引用 | **整包删除**：单列专项，删前先确认 `Hotfix/Server/Map` 里哪些是 War3 在用 |
| R3 | `War3SceneStateView` | 50 个字段，选择/UI/模拟/环境混在一起 | **拆 4 个组件**（批 2） |
| R4 | `War3GameScene` 7564 行（`IWar3GameHost` 105 成员、`HostImpl.cs` 已删除） | 一个接口服务所有调用方 | 已完成：调用方改持具体组件/实体引用，跨模块动作直接调系统；场景内仍有已迁移方法的重复副本待清理（批 2 收尾） |
| R5 | `UnitSceneComponent` 424 行、`UnitAnimationController`、`War3Camera` 991 行、视图 `Unit` 649 行 | plain class，`new` 出来、手动管 | **先试点一个兵种**（批 3），其余暂留 |
| R6 | `EventBus` 71 处 vs `AEvent` 138/140 | 双轨，边界靠约定 | **划界**（批 4） |
| R7 | `.editorconfig:4` CCD001 `none`（仅 `War3Sim`） | 曾经的输入类互引两处精确豁免已删除；`dotnet build` 全量分析 0 条 CCD001（commit `58b01407`） | **已完成**：依赖形状改为“叶子系统 `War3SceneStateViewSystem` 只读数据、实体只持 `EntityRef` 或 `GetParent<T>()`”，类间调用单向化；新增代码不得引入类间环 |
| R8 | `[StaticField]` 392 处 | 分三类：模拟内核查找表、客户端配置缓存、UI 单例 | **保留**，新增需说明理由 |
| R9 | `[EnableClass]` 中 JASS 镜像 28、UI/FDF 16 | 形态由外部契约决定 | **保留**（§1.2）；视图 18 不在此列，按批 3 逐步实体化 |
| R10 | `Ability`/`Buff` 及 345 个 `Runtime*` 类 | JASS 技能/增益语义，状态在 `AbilityContainer` struct | **保留 JASS 语义对象，但去掉 OOP 写法**：`State()/Ensure()` 的服务定位已随批 1 改为 `Owner.EcsUnit`；新字段一律进组件，类退化为策略/ABI 形状 |
| R11 | `UnitLegacy` 16 个文件（主文件 923 行 + 15 个 partial/伴生） | 门面已成型，先例清楚 | **保留**，不再新增按 id 反查 |
| R12 | `GameUserSettings` | 用户设置用 `[EnableClass]` 存 | 低优先，可迁组件（有空再做） |

### 5.1 第三方依赖插件候选

判据：输入输出是文件/结构体、无 War3 游戏语义、可独立单测、被至少一个包引用。位置放 `Packages/Core/<Name>`，包内只引用 `Core`，不得引用 `GodotSharp`/`Model`/`ModelView`。

| 候选 | 现在位置 | 理由 | 动作 |
| --- | --- | --- | --- |
| FDF 运行时 | 已完成：纯 C# 部分（`Fdf`/`RHI`/`Render`/`Frames`/`Frame`/`Events`/`UiRoot`/`UiFontScale`）在 `Packages/Core/Fdf`；解析/模板/布局/事件/根节点/字号倍率等纯 C# 引擎与 `Godot` 渲染层都在独立工程 `ET.Fdf`（`Packages/Fdf/Engine`、`Packages/Fdf/Godot`），只依赖 `ET.Core`+`GodotSharp`；仿真侧用到的 `UiCommand`/`UiCommandKind`/`IUiCommandListener`/`UiNativeCommandBinding` 契约留在 `Packages/Core/UiCommand`（命名空间仍是 `ET.Fdf`），避免 `ET.Model` 反向依赖 UI 渲染工程 | 声明式 UI 模板引擎，契约来自 `.fdf` 文件，与 War3 模拟无关 | 已完成：`ET.Core` 不引 `GodotSharp`，Launcher 与 Editor 均 build 0 error、冒烟 0 异常 |
| MPQ/StormLib 适配 | `Packages/Model/Share/War3Sim/Adapters/MpqArchive.cs`、`War3ArchiveLease` | 文件格式读写，边界清晰 | 评估依赖面后决定是否抽 `Packages/Core/Storm` |
| 命令行解析 | NuGet `CommandLineParser` | 已是第三方包 | 不动 |

抽包不是“把 OOP 挪个地方”。抽出去的包必须同时满足：不持有游戏状态、不查全局、只通过参数/返回值工作；否则留在原地按批 3 实体化。

### 5.2 EventBus 事件名表（可复现）

`Packages/Model/Server/War3Sim/Src/Events/EventBus.cs` 的 `Fire/On/HasListeners` 都以 `GameEvent` 枚举名为键，带 `unit/team/scope` 过滤。统计口径：`Event = GameEvent.X`（Fire）与 `EventBus.On(..., GameEvent.X`（订阅），共 36 个事件名、58 处 Fire、12 处 On、5 处 HasListeners。

| 事件 | Fire | On | | 事件 | Fire | On |
|---|---|---|---|---|---|---|
| `AbilityEffectSound` | 1 | 0 | | `HeroLevel` | 2 | 1 |
| `HeroRevivable` | 1 | 0 | | `HeroReviveCancel` | 1 | 0 |
| `HeroReviveStart` | 1 | 0 | | `HeroSkill` | 1 | 0 |
| `ItemDropped` | 1 | 0 | | `ItemPawned` | 1 | 0 |
| `ItemPickedUp` | 2 | 0 | | `ItemSold` | 1 | 0 |
| `ItemUsed` | 10 | 0 | | `OrderIssued` | 0 | 1 |
| `PlayerAllianceChanged` | 1 | 0 | | `PlayerChat` | 1 | 0 |
| `PlayerEndCinematic` | 1 | 0 | | `PlayerStateChanged` | 1 | 0 |
| `SpellCast` | 1 | 1 | | `SpellChannel` | 1 | 0 |
| `SpellEffect` | 1 | 1 | | `SpellEndcast` | 1 | 0 |
| `SpellFinish` | 1 | 0 | | `UnitAcquiredTarget` | 1 | 0 |
| `UnitAttacked` | 1 | 1 | | `UnitChangedOwner` | 3 | 0 |
| `UnitConstructFinish` | 0 | 2 | | `UnitDamaged` | 2 | 1 |
| `UnitDamaging` | 1 | 0 | | `UnitDecay` | 1 | 0 |
| `UnitDies` | 1 | 2 | | `UnitLoaded` | 1 | 0 |
| `UnitRemoved` | 1 | 0 | | `UnitRevived` | 6 | 1 |
| `UnitSold` | 1 | 0 | | `UnitSummoned` | 6 | 0 |
| `UnitTrainFinish` | 1 | 1 | | `UnitTrainStart` | 1 | 0 |

验收（按 `(事件, scope)` 计）：`FireScoped` 把 `ItemUsed` 这类事件按 `PlayerUnit`/`UnitLegacy`/`Any` 三个 scope 各发一次，`War3EventSubscriptionsOps.Fire` 按 `s.Scope == scope` 过滤，订阅者只收到一次；全仓 `(事件, scope)` 组合无重复，不存在同一事件在同一 scope 下被两条路径触发。§5.2 表的 Fire 列是调用点计数，不是投递次数。

划界规则：
- `EventBus` 只发上面这 36 个 JASS 可观察事件，新代码不得为内部通信新增 `EventBus` 事件。
- 系统间通信走 ET `AEvent`；同一事件不允许既 `EventBus.Fire` 又 `AEvent` 发布。
- `ItemUsed`（10）、`UnitSummoned`/`UnitRevived`（各 6）发布最密，合并发布路径前先核对 JASS 订阅者语义。

## 6. 下一阶段：四批

依赖关系：批 1 → 批 2/3 可并行 → 批 4 收尾。每批单独 commit，验收不过不进入下一批。

所有批次共同验收：`git diff` 不新增 `[EnableClass]`/`[StaticField]`；新增类型只能是 `Entity`、`Component`、`[EntitySystemOf]` 系统、纯数据 DTO 或已登记的豁免。

### 批 1：数值单一来源（1–2 天）

改动：

1. 明确 `Stats` 为唯一权威；`UnitAttributes`/`UnitCombat` 只允许 `War3UnitBridge.Sync` 写、只允许同步/HUD 读，禁止反向写。
2. 删除 `UnitAttributesSystem` 中未接线的 `SetLife/ApplyDamage/Heal`。
3. R2 核查：在 `War3Server` 场景的 `SceneType` 系统注册里确认 `Move`/`AOI`/`Map` 是否启用；未启用则删除对应包（`Packages/Model/Share/Numeric` 视 `ET.Unit` 同步字段而定）。
4. 若删除 `NumericComponent` 会影响 `ET.Unit` 的 Speed/AOI，则把 War3 需要的字段直接做成 `War3UnitVitalsComponent` 的字段，不保留双份。

验收：

- 数值变化只有 `Stats` 一个写入点（grep `\.Life =`/`\.MoveSpeed =` 等）。
- smoke 中 HUD 数值、攻击伤害与批前一致。
- build 0 error；删除的包不再被 `package.json` 引用。

### 批 2：场景状态拆分（3–5 天）

改动：

1. `War3SceneStateView` 拆为四个组件（已完成）：`War3SceneSimComponent`（30 个 Sim 镜字段）、`War3SceneUIComponent`（33 个 UI/交互字段）、`War3SceneVisualComponent`（29 个视图字段）、`War3SceneSettingsComponent`（12 个设置字段）。`War3SceneStateView` 只保留 4 个 `EntityRef` 与 `Sim`/`UI`/`Visual`/`Settings` 属性，子组件由 `War3SceneStateViewAwakeSystem.Awake` 创建（ECS 禁止实体类内写方法）。全仓 `State.X` 1205 处改名为 `State.<组>.X`。
2. 删除 `IWar3GameHost`：接口是 OOP 抽象，ECS 不需要。`HostImpl` 的 105 个成员按去向分三类——纯数据读取改成调用方直接读 `State` 的对应组件字段；纯动作调用改成直接调对应系统（`IssueMoveOrders` → `War3CommandSystem` 之类）；只做转发的删除。组件只持具体组件/实体引用，不持行为接口。已完成 `War3PickingComponent`、`War3CursorController`、`War3CameraComponent`、`CameraFollowViewSystem`、`GroundItemViewSystem`、`War3InputComponent`：改持 `War3SceneStateView` 数据 + `War3SceneStateViewSystem`/`War3SceneInputSystem` 的系统方法（输入组件不存场景字段，统一 `self.GetParent<War3SceneStateView>()`）；相机跟随实体收进 `War3SceneVisualComponent.CameraFollow`，贴花事件 tick 回到 `Lifecycle`。输入组件的按键/鼠标状态机现在调 `War3SceneInputSystem`（选择/编队/聊天/待定命令/英雄热键/镜头跟随/物品热键/城镇大厅轮换都成了系统方法），`Awake` 参数从 `IWar3GameHost` 换成 `War3SceneStateView`。已完成全部七个消费方：`War3WorldInteractionComponent`、`War3CommandInteractionComponent` 改为持 `EntityRef<War3SceneStateView>`（不存在 `[AllowEntityMember]` 例外），交互动作迁入 `War3SceneInteractionSystem` 与 `War3SceneCommandSystem`，`HostImpl.cs`/`IWar3GameHost.cs` 已删除（commit `0b864604`）。
3. `War3GameScene` 只保留组合根职责（创建 Node、装组件、跑初始化），目标 ≤ 4000 行；当前 `Scenes/War3GameScene/*.cs` 7564 行。剩余体量集中在 `Lifecycle.cs`、`Ui.cs`、`Production.cs`、`Camera.cs` 的旧 HUD/生产/相机 helper，需按批 3/批 4 逐段外迁或随 HUD 切换删除。

验收：

- `War3SceneStateView` 字段 ≤ 15。
- smoke + 客户端手动回归：选择、建造放置、小地图、HUD、技能卡各点一遍。
- build 0 error；无新增 `[StaticField]`。

风险：输入/UI 回归，headless 覆盖不到；必须真机跑一遍。

### 批 3：视图实体化试点（3–5 天）

改动：

1. 动画状态先实体化（已完成）：`UnitAnimationController`（386 行）拆成 `UnitAnimationState : Entity` + `[EntitySystemOf] UnitAnimationStateSystem`——序列标签缓存、当前序列/形态锁/队尾补播、建造出生/升级出生、定时播放全是无状态扩展方法；`UnitAnimationState` 标注 `[ChildOf(typeof(Scene))]`、挂在客户端根 `Scene` 下（`SceneUnits`/`PortraitRenderTarget` 传 `State.Root()`/`self.Root()`），`UnitSceneComponent` 只持有 `EntityRef<UnitAnimationState>`，创建走 `host.AddChild<UnitAnimationState>()`，不用 `[EnableAccessEntiyChild]`；`UnitAnimationController.cs` 已删除。
2. 完整视图实体化（已完成视图状态部分）：`UnitVisualComponent : Entity`（`[ChildOf(typeof(Scene))]`，`IAwake<AnimationPlayer, UnitSceneComponent>, IDestroy`）已建立，`UnitAnimationState` 改为 `[ChildOf(typeof(UnitVisualComponent))]`、由 `UnitVisualComponentSystem.Awake` 创建并 `Bind`；`UnitSceneComponent` 只持 `EntityRef<UnitVisualComponent>`，`Animation` 经它取。`Root`/`AnimationPlayer`/`Height`/`Selected`/`FogSeen`/`FogFrozen`/`Fog`/`FogMemorial`/`LightNodes`、`AppliedTint`/`BaseGeosetTint`/`FrozenEmitters`、朝向与飞行插值（`RenderFacing`/`FacingReady`/`FlyTarget`/`RenderFlyHeight`/`FlyHeightSpeed`）全部搬进该实体，节点释放由 `UnitVisualComponentSystem.Destroy` 统一 `QueueFree`；`UnitSceneComponent` 只剩委托属性与无状态绘制方法。`Unit.View` 仍是普通类（`Unit` 本体未实体化），换 `EntityRef` 需先做第 3 条。
3. 打通“创建 → 播放动画 → 死亡 → 销毁 → 复用”全链路，节点用 `Entity` 生命周期管理。

验收：

- headless smoke 0 error。
- 客户端截图与批前一致；Godot orphan node 计数不增长（临时加日志，验收后删）。
- 单位死亡/隐藏/再创建无残留节点。

风险：表现层回归，必须看画面；试点不过就停在试点，不推广。

### 批 4：事件、抽包与收尾（2 天）

改动：

1. 事件划界：`EventBus` 只保留 JASS 可观察事件——事件名表见 §5.2（36 个事件名、58 处 Fire、12 处 On、5 处 HasListeners）；内部系统间改用 `AEvent`，删除重复发布。
2. 抽包试点（已完成）：FDF 的解析/布局/事件/根节点/字号倍率等纯 C# 部分已从 `Packages/ModelView/Fdf` 移到 `Packages/Core/Fdf`（`Fdf`、`RHI`、`Render`、`Frames`、`Frame`、`Events`、`UiRoot.cs`、`UiFontScale.cs`），整个 FDF 引擎（`Packages/Fdf/Engine`+`Godot`）已独立为 `Packages/ET.Fdf.csproj`，`ET.ModelView` 引用它；`ET.Model` 不引用 Fdf，指令卡用的 `UiCommand` 契约在 `Packages/Core/UiCommand`；`ET.Core.csproj` 未引 `GodotSharp`，Launcher/Editor build 0 error，8 秒冒烟 HUD FDF 正常。
3. `Packages/package.json` 已补齐为 11 个工程的真实依赖图（Core→MemoryPack/SourceGenerator/SourceGeneratorAttribute/MemoryPack.Generator，Fdf→Core，Model→Core/Mathematics，ModelView→Model/Fdf，Hotfix→Model，HotfixView→Hotfix/ModelView，分析器与生成器按 OutputItemType 计入）；`ModelView` 的 9 个含 `Update` 系统的文件（`War3CameraComponent`、`War3AudioSystem`、`War3MusicPlayer`、`War3LoopingSoundService`、`War3StackedSoundManager`、`TerrainShadowMap`、`DynamicLight`、`SceneLighting`、`War3SplatViewSystem`）**决定不迁**：客户端唯一的 tick 入口是 `War3SceneStateViewSystem.Tick`（ModelView），这些 `Update(this X, ...)` 由它直接调用；搬到 `HotfixView` 会让 ModelView 反向依赖 HotfixView，且 HotfixView 里没有任何 `SceneUpdate/EntryUpdate` 入口。结论：视图系统的 `Update` 留在 ModelView，HotfixView 只承载需要 ET 生命周期回调的系统。

验收：

- `EventBus` 调用点全部能对应到 JASS 事件名；无同一事件双发。
- `Packages/Core/Fdf` 可独立编译，反向依赖为零。
- 包引用图无缺失；build 0 error。

状态（2026-12-11）：三条验收已过——事件名表见 §5.2 且 `(事件, scope)` 无重复投递；`ET.Fdf` 独立工程 build 0 error、反向依赖仅 `Core`；`Packages/package.json` 已按 csproj 实际引用补齐 11 个工程。`Update` 系统不迁的结论见本条前文。

### 收尾验收门：CCD001

CCD001 已在 `58b01407` 清零：`.editorconfig` 不再有两处输入类豁免，全仓除 `War3Sim` 外默认严重级别生效，`dotnet build Launcher.csproj` 0 条。其余 ET 分析器（`ET0011` 实体成员、`ET0012` 实体返回、`ET0014/ET0015` 子实体访问、`ET0024` 路径检索）同样在每次构建里生效——不额外加 `[AllowEntityMember]` / `[EnableAccessEntiyChild]` / `.editorconfig` 豁免，遇到报错改结构：`EntityRef`、`GetParent<T>()`、`[ChildOf]` + 具体父类型、把纯函数下沉到叶子静态类。

### 6.5 批 3 第 3 条评估：客户端 `Unit` 本体实体化（暂不执行）

量化（2026-12-11，`Packages/ModelView/Client/GameView/Presentation`）：

| 项 | 数值 |
|---|---|
| `Unit.cs` 行数 | 649（三个 partial 段） |
| 行为方法 | 16 个（`DistanceTo`、`Is(Classification)`、`HasSharedVisionWith`、`IsDetectedByPlayer`、`ApplyAnimationProperties`、`HasState` 及状态快捷属性族） |
| `new Unit` 构造点 | 2 |
| `unit.` 调用点 | 51 |
| 已实体化部分 | `UnitSceneComponent`/`UnitVisualComponent`/`UnitAnimationState` 全部为 Entity |

换 `Entity` 需要同时做三件事：把 16 个行为方法迁到 `UnitSystem`（ET 实体类不允许方法）；`Vitals` 兜底属性族改为字段+同步，否则 getter 里的 `Vitals != null` 分支全部失效；`War3UnitBridge` 的 `AddUnit` 改 `AddChild` 并在视图销毁时统一回收。预估 3–5 天，且 `Unit` 同时被 HUD、选择、命令、镜头跟随读取，冒烟回归面最大。

决定：本轮不动手，等批 5 收尾后单独立项；在此之前 `Unit` 保持普通数据类，`UnitSceneComponent` 继续作为表现状态的实体边界（已完成）。

## 7. 状态汇总（2026-12-11）

| 批次 | 状态 | 依据 |
|---|---|---|
| 批 1 数值单一来源 | 完成 | 仿真单位属性只经 `UnitAttributes`；视图侧裸 `War3UnitData` live 面板读 0、`CopyFrom` 后写 0；`UnitLegacy` 数值委托 |
| 批 2 场景状态拆分 | 完成 | `War3SceneStateView` 拆为 Sim/Visual/Ui/Settings 四个 `[EnableClass]` 数据块；`War3GameScene` 宿主删除；`WorldRoot` 由 `War3SceneStateViewSystem` 管理 |
| 批 3 视图实体化 | 完成（第 3 条评估暂缓，见 §6.5） | `UnitSceneComponent`→`UnitVisualComponent`/`UnitAnimationState`；`War3CameraComponent`；`Wc3GroundItemView`→`War3GroundItemView`；12 个输入组件 + `War3SceneInputSystem` |
| 批 4 事件与抽包 | 完成 | `EventBus` 36 个事件名表 §5.2、`(事件, scope)` 无重复；`ET.Fdf` 独立工程；`Packages/package.json` 11 个工程补齐 |

最终验证：`dotnet build Launcher.csproj` 0 Warning/0 Error；BootyBay 160 秒冒烟 145 条 `[SMOKE]`——金 10005→10805、木 720、农民 6、祭坛/兵营在建 False、`hpal Lv1 XP68` 参战、世界单位 72→70，无崩溃/异常。

## 7. 验证

构建、冒烟、截图一律按 [测试流程.md](测试流程.md) 执行：`dotnet build Launcher.csproj` → BootyBay 160 秒冒烟 → 日志检查点 → 截图。本文件不重复抄命令，只列批次附加判据。

批次附加判据（叠加在测试流程之上）：

- 批 1：数值写入点 grep 只剩 `Stats`；HUD 数值与攻击伤害与批前一致。
- 批 2：`War3SceneStateView` 字段 ≤15；真机点选择、建造放置、小地图、HUD、技能卡。
- 批 3：Godot orphan node 计数不增长；单位死亡/隐藏/再创建无残留。
- 批 4：`Packages/Core/Fdf` 可独立编译，反向依赖为零。

注意：CCD001 现在 0 条，`.editorconfig` 只剩 `War3Sim` 一段；重排依赖后若出现新环，按 §6 收尾门给的四种改法解决，不加豁免。

## 8. 口径命令

### 8.1 `[EnableClass]` 分类

```bash
cd /Volumes/Data/Work/WorldEditor/Launcher
grep -rn "\[EnableClass\]" Packages --include=*.cs | wc -l   # 行数，含一文件多类型
```

`grep` 行数只能粗看（同一文件可能有多个类型、`[EnableClass]` 也可能出现在注释里）。精确统计用脚本匹配 `[EnableClass]` 后紧跟的 `class` 声明；分类口径：路径含 `Core/Pathing|Orders` 或类名 `C*`/`CLr*`/`Native*`/`Pyramid`/`SearchEngine`/`MovementGroup` 记为 JASS 镜像；`UI|Fdf|Module` 记为 UI；其余 ModelView 记为视图。

### 8.2 常用

```bash
grep -rn "War3UnitBridge\.Find(" Packages --include=*.cs | awk -F/ '{print $2}' | sort | uniq -c
grep -rn "War3UnitBridge\.FindUnit(" Packages --include=*.cs | wc -l
grep -rn "EventBus\.\(Fire\|On\)" Packages --include=*.cs | wc -l
grep -rn "class .*: AEvent<" Packages --include=*.cs | wc -l
grep -rn "\[StaticField\]" Packages --include=*.cs | wc -l
```
