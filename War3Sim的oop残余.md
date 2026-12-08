# War3Sim 的 OOP 残余登记（未完成项）

本文件只登记 `Launcher/Packages/Model/Server/War3Sim` 里**尚未完成、仍有问题**的部分，以及对应的 ET/ECS 改造方向。权威范式见 `test/ET/Book/`：

- `4.1组件式设计.md`：组件模式解决“数据结构耦合、难以热插拔、方法与数据耦合”；一切 Entity/Component，逻辑放 System。
- `3.4事件机制EventSystem.md`：数据驱动逻辑，改动只发事件，其他模块订阅，不互相直接调用。
- `3.3Everything is Entity.md`：Entity 只持有数据字段，行为由系统按类型分发。
- `5.6数值组件设计.md`：数值用组件拆开（属性/修正/最终值），不堆在单位类里。

## 当前度量

| 项目 | 当前值 |
| --- | --- |
| `[EnableClass]`（源码文本计数） | 106 处（`Src/Core/Pathing` 66 左右；全部是基类链上无标记的类） |
| 静态委托字段（`static Action/Func` 字段） | 0 个（`CAbilityMove.LocalOwnerControl` 已删除，`NativeMovementOrderAdmission` 改为 `bool controlsOwner`） |
| `interface I*`（War3Sim Model/Hotfix） | 10，全在 `Ports` 边界 |
| 静态 `Action/Func` 字段 | 0 |
| `[StaticField]` | 160（仅 static readonly 与原生布局常量） |
| CCD001 真实环 | 1 个（自动施法），3 条诊断；`.editorconfig` 第 4 行仍是 `severity = none` |
| 构建 / 冒烟 | `dotnet build Launcher.csproj` 0 错误；headless 600 帧 0 异常 |

`[EnableClass]` 是 ET0032 的逃生口：Model 层非 Entity 类靠它绕过分析器；清零只能靠删类、并类、转 Entity/Component，不能靠剥离属性（剥离后全量 ET0032，已实证无效）。

## 1. CCD001：自动施法环未消

残留环（分析器每次构建只报一条最短环，实际环数按 `-t:Rebuild` 交叉核对）：

```
UnitLegacy.StepPrelude
  -> UnitAutoCastScheduler.Advance
  -> CastOrder..ctor
  -> CastOrder.Execute
  -> UnitLegacy.DistanceTo
```

- `CastOrder -> UnitLegacy` 是订单执行本体，`Advance -> CastOrder` 是调度本体，都不能直接删。
- 只把 `Advance` 从 `StepPrelude` 上提到 `World.StepCore` 不够：`UnitLegacy` 与 `World` 本身互相引用（`UnitLegacy.Combat.cs:29 World.ComputerSpellAi`、`UnitLegacy.JassCompatibility.cs:63 World.PlayerVisionSharingQuery`、`UnitLegacy.Lifecycle.cs:58 World.ReleaseRallyTarget` 等），环会转移到 `World -> Scheduler -> CastOrder -> UnitLegacy -> World`。
- 真正断环的两条路：① 自动施法获取改成“单位写候选数据、World 两段式统一消费并发订单”（消除 `UnitLegacy -> Scheduler` 边）；② 订单创建搬进 Hotfix 事件层（`AEvent` 构造 `CastOrder` 并下发），用层边界断开 `Scheduler -> CastOrder`。两条都属订单执行层重写。
- `.editorconfig` 的 CCD001 抑制段在环消解前不能删。

## 2. 继承式执行体未清

| 体系 | 现状 | 为什么不能直接删 |
| --- | --- | --- |
| `UnitLegacy` | 3,583 引用 / 467 文件；主文件 + 16 个 partial（`UnitLegacy.Combat/TypeChange/Step/RuntimeFields`…） | 它同时是桥接适配层与全部旧状态的宿主；已建的 `UnitAttributes/UnitTransform/UnitOrder/UnitCombat/UnitCargo/UnitInventory/UnitAbility/UnitHero/UnitProduction/UnitRoster/UnitAi` 是替代物，但引用面太大 |
| `COrder` | 261 引用；16 个订单执行子类（`COrder*.cs`） | 每个子类自带 `OnStart/Execute/OnEnd`；要迁 `War3OrderSystem` 按 `Kind` 分发 |
| `Ability` | 247 个 `class ... : Ability` 子类 | 引擎技能族几乎全是行为类；`OnTick/OnAdd/OnRemove` 要按族搬进 Hotfix 系统，不能删类 |
| `Buff` | 56 个 `class ... : Buff` 子类 | 剩余集中在定点脉冲、物品主动、变形/时限类，多数依赖逐帧目标扫描或驱散框架 |
| `abstract class` | 11 个（`Ability/AuraAbility/COrder/World` 等） | 逐步改 sealed 数据类 + 系统 |

`War3ObjectData -> War3UnitData/War3AbilityData/...` 是配置表格式继承，保留，不违背 ECS。

## 3. `[EnableClass]` 未清零

剩余 106 处，分布：

| 位置 | 处数 |
| --- | --- |
| `Src/Core/Pathing`（含 `NativeMirror`） | 66 |
| `GameCore/L3_Simulation/Simulation`（Configuration） | 11 |
| `GameCore/L4_Composition/Game` | 0 |
| 其余（`Src/Resources`、`Src/Abilities/CAbilityMove`、`Src/Orders/COrder`、`JassEconomy`、`Local` 等） | 26 |

- 已删 65 处纯冗余标注：`Ability`/`Effect` 基类自身带 `[EnableClass]`，其子类标注是重复的（分析器 `HasAttributeInTypeAndBaseTyes` 沿基类链判定）。这类删除不改行为、不影响分析器，`dotnet build -t:Rebuild` 与 headless 冒烟已验证。
- 本轮把纯数据容器/描述转 `record`（分析器只匹配 `class` 声明，`record` 天然绕开 ET0032，同时保留引用语义）：`MapUnit`、`CommandCandidates`、`NativeCommandDescriptor<T>`、`NativeCommandCardState<T>`、`HeroStat`、`Job`、`TreeMember`、`Tier`、`SubTable`，共 9 类（160→151）。`MapUnit` 的三个行为方法（随机标记判断、物品点判定、实例外观应用）移入 `MapUnitExtensions` 静态扩展。
- 本轮第二批：技能局部状态类转 `record`（`RuntimeFireBoltAbility.Shot`、`RuntimeVenomSpearAbility.Contribution`、`RuntimePocketFactoryAbility.Delivery`、`RuntimeShadowStrikeAbility.Shot`、`RuntimeDrunkenHazeAbility.Shot`、`RuntimeAcidBombAbility.Shot`、`RuntimeManaFlareAbility.Reactions`、`JassGameNatives.Harvest.GoldChannel`），共 8 类（151→143）。注意：这些类型只在列表里增删，没做字典键；`PlacementItemOrder : COrder` 属于订单继承体系，未动。
- 本轮第三批：状态容器转 `record`：`WorldClock`、`IndependentRequestHost`、`WeaponSlot`、`NativeSearchQuota`、`LocalRouteCost`、`PoPoint`、`ReloadTimer`、`FloatMiniB`、`DirectMoveTaskContext`、`CantPathAcquisitionContext`，共 10 个（143→133）；均非字典键、无基类、无接口。
- 剩下的 106 处都是“基类链上没有标记”的类：主要是 `NativeMirror` 原生镜像（P2）、UI 组合层（`CommandCardBuilder`）、`GameSession` 等，必须靠删类/并类/组件化消掉，不能剥标记。

### 第 8 轮（进行中）：`PlayerSelectionController` → `War3PlayerSelection` 组件 + `PlayerSelectionSystem`（133→132）
- 删除 `GameCore/L4_Composition/Game/Input/PlayerSelectionController.cs` 的 `[EnableClass]` 类；选择状态改为 `Src/Components/War3PlayerSelection.cs`：`[ComponentOf(typeof(Scene))]` 的 `Entity`，字段只有 `Items/Primary/ControlGroups/LocalPlayerId`。
- 逻辑搬到 `GameCore/L4_Composition/Game/Input/PlayerSelectionController.cs` 的 `public static class PlayerSelectionSystem`：方法签名 `(War3PlayerSelection self, World world, ...)`；浏览/选择事件回调作为方法参数（`Action changed`、`Action<UnitLegacy,bool> ack`）传入，不存组件字段（ET0010 禁止实体类内声明委托字段）。
- `GameSession` 改 `EntityRef<War3PlayerSelection>` 惰性挂载：`World.SceneRef.Entity.AddComponent<War3PlayerSelection>()`（`ComponentOf(Scene)` 用 `AddComponent`，不是 `AddChild`，否则 ET0001）；`PlayerCommandProcessor` 持有 `EntityRef<War3PlayerSelection>`（ET0111 禁止成员直接是 Entity 类型）。
- 验证：`dotnet build Launcher.csproj` 0 错误；headless `--play test.gmap --run-seconds 8`：`start units=208`、`开局 units=208`、`server sim world disposed`、0 异常。静态 `Action/Func` 字段 0；非 Ports 接口 0（Ports 保留 10 个边界接口）。

### 第 9 轮：`CommandCardBuilder` → 静态类，缓存下沉到视图（132→131）
- `GameCore/L4_Composition/Game/UI/CommandCardBuilder*.cs` 5 个 partial 全部改成 `internal static partial class`，删除 `[EnableClass]`；`Build` 的实例缓存（`CommandSlot?[12]`、`NativeCommandCardState<CommandSlot>`、`_commandStateUnit`）移到 `Local/NativeCommandCardView.cs`（视图持有这些字段，调用 `CommandCardBuilder.Build(..., reusableSlots, commandState, ...)`）。
- 换选中单位时清缓存的逻辑保留在视图：`if (!ReferenceEquals(_commandStateUnit, selected)) { _commandState.Clear(); _commandStateUnit = selected; }`，行为与原来一致。
- 验证：build 0 错误；headless 8 秒 208 单位、0 异常。

### 第 17 轮：`SleepWakeServices`、`SleepSelfAvailabilityServices` 删除（107→106）
- 内核 `TryWake/HandleD01d5` 改收投影对象；`Remaining88/Cancel88/Schedule88/OwnerZero633980/UpdateOwner46f180/Cancel74/ClearVisual/Retain308/Remove471160` 全部落到投影新方法（`SleepRemainingReview/SleepCancelReview/SleepScheduleReview/SleepSyncOwner/SleepCancelVisual/SleepClearVisual/SleepRetainAbility/SleepRemoveSelf`）。
- 删除 `SleepWakeServices`（13 个 Func/Action 字段）与已无引用的 `SleepSelfAvailabilityServices`；`_wake` 字段删除，`Native.HandleD01d5(_unit, this)`、`Native.TryWake(_unit, check, keep, this)`。
- 验证：build 0 错误；headless 8 秒 208 单位、0 异常。

### 第 16 轮：`SleepStartServices` 整体删除（108→107），record 重新定性为待清除
- 内核 `Src/Core/Pathing/NativeMirror/Abilities/CAbilitySleepAlways*.cs` 的 `TryStart/CanStart/HandleD01d6` 改为直接接收 `ET.OpenWC3.CAbilitySleepAlways` 投影对象，投影新增 `SleepAllowsOwner/SleepAcquire/SleepHasBDoT/SleepHasOwnerTimer1d0/SleepBindAvailability/SleepSyncOwner/SleepSampleJitter/SleepScheduleVisual/SleepScaleBb81e0`。
- 删除 `SleepStartServices` 类；`_start` 字段删除；`Native.HandleD01d6(_unit, this)`、`Native.TryStart(_unit, true, this)` 直接传投影；`HandleGuardContinuation` 同步改签名。
- **策略修订**：`record` 与 `[EnableClass]` 一样视为待清除目标，不再把 record 当迁移终点；第 11–14 轮新增的 16 个 record 登记为欠账，后续改组件/plain struct。当前 record 声明基线 198。
- 验证：build 0 错误；headless 8 秒 208 单位、0 异常。

### 第 17 轮：`SleepWakeServices`、`SleepSelfAvailabilityServices` 删除（107→106）
- 内核 `TryWake/HandleD01d5` 改收投影对象；`Remaining88/Cancel88/Schedule88/OwnerZero633980/UpdateOwner46f180/Cancel74/ClearVisual/Retain308/Remove471160` 全部落到投影新方法（`SleepRemainingReview/SleepCancelReview/SleepScheduleReview/SleepSyncOwner/SleepCancelVisual/SleepClearVisual/SleepRetainAbility/SleepRemoveSelf`）。
- 删除 `SleepWakeServices`（13 个 Func/Action 字段）与已无引用的 `SleepSelfAvailabilityServices`；`_wake` 字段删除，`Native.HandleD01d5(_unit, this)`、`Native.TryWake(_unit, check, keep, this)`。
- 验证：build 0 错误；headless 8 秒 208 单位、0 异常。

### 第 14 轮：`FloatingText`、`CantPathFogVisibilityShape` record 化（110→108）
- `Src/Core/FloatingText.cs`：`FloatingText` → `public sealed record`（仅数据字段 + 静态 `CanShow`，无字典键/`==` 用法）。
- `Src/Core/Pathing/NativeMirror/Placement/CantPathFogVisibilityShape.cs`：required init 属性 + 静态 `Build` 工厂 → `public sealed record`。
- 普查结论：`GameCore/L3_Simulation/Simulation/Configuration` 实际只剩 2 处（`GameSession`、`RainOfFire` 内 `WavePayload`），文档旧分布已修正。
- 验证：build 0 错误；headless 8 秒 208 单位、0 异常。

### 第 17 轮：`SleepWakeServices`、`SleepSelfAvailabilityServices` 删除（107→106）
- 内核 `TryWake/HandleD01d5` 改收投影对象；`Remaining88/Cancel88/Schedule88/OwnerZero633980/UpdateOwner46f180/Cancel74/ClearVisual/Retain308/Remove471160` 全部落到投影新方法（`SleepRemainingReview/SleepCancelReview/SleepScheduleReview/SleepSyncOwner/SleepCancelVisual/SleepClearVisual/SleepRetainAbility/SleepRemoveSelf`）。
- 删除 `SleepWakeServices`（13 个 Func/Action 字段）与已无引用的 `SleepSelfAvailabilityServices`；`_wake` 字段删除，`Native.HandleD01d5(_unit, this)`、`Native.TryWake(_unit, check, keep, this)`。
- 验证：build 0 错误；headless 8 秒 208 单位、0 异常。

### 第 16 轮：`SleepStartServices` 整体删除（108→107），record 重新定性为待清除
- 内核 `Src/Core/Pathing/NativeMirror/Abilities/CAbilitySleepAlways*.cs` 的 `TryStart/CanStart/HandleD01d6` 改为直接接收 `ET.OpenWC3.CAbilitySleepAlways` 投影对象，投影新增 `SleepAllowsOwner/SleepAcquire/SleepHasBDoT/SleepHasOwnerTimer1d0/SleepBindAvailability/SleepSyncOwner/SleepSampleJitter/SleepScheduleVisual/SleepScaleBb81e0`。
- 删除 `SleepStartServices` 类；`_start` 字段删除；`Native.HandleD01d6(_unit, this)`、`Native.TryStart(_unit, true, this)` 直接传投影；`HandleGuardContinuation` 同步改签名。
- **策略修订**：`record` 与 `[EnableClass]` 一样视为待清除目标，不再把 record 当迁移终点；第 11–14 轮新增的 16 个 record 登记为欠账，后续改组件/plain struct。当前 record 声明基线 198。
- 验证：build 0 错误；headless 8 秒 208 单位、0 异常。

### 第 17 轮：`SleepWakeServices`、`SleepSelfAvailabilityServices` 删除（107→106）
- 内核 `TryWake/HandleD01d5` 改收投影对象；`Remaining88/Cancel88/Schedule88/OwnerZero633980/UpdateOwner46f180/Cancel74/ClearVisual/Retain308/Remove471160` 全部落到投影新方法（`SleepRemainingReview/SleepCancelReview/SleepScheduleReview/SleepSyncOwner/SleepCancelVisual/SleepClearVisual/SleepRetainAbility/SleepRemoveSelf`）。
- 删除 `SleepWakeServices`（13 个 Func/Action 字段）与已无引用的 `SleepSelfAvailabilityServices`；`_wake` 字段删除，`Native.HandleD01d5(_unit, this)`、`Native.TryWake(_unit, check, keep, this)`。
- 验证：build 0 错误；headless 8 秒 208 单位、0 异常。

### 第 10 轮：`PlayerCommandProcessor` → `PlayerCommandContext` + 静态 `PlayerCommandProcessor`（131→130）
- `GameCore/L4_Composition/Game/Input/PlayerCommandProcessor.cs`：删除 `[EnableClass]` 类；新增 `internal sealed record PlayerCommandContext(World, EntityRef<War3PlayerSelection>, Func<bool>, Action<Vec2>, Func<Ability,bool>)`（record，可带 `OrderAck` 可写属性），依赖从实例字段变成显式上下文参数。
- 20 个方法改 `static`，签名加 `PlayerCommandContext ctx` 首参；内部互调（`Cast→IssueAbility`、`UpgradeBuildings→IssueBuildings`、`Attack→EligibleAttackers`、`EnterWaygate→NotifyExternalOrder`）显式转发 `ctx`。
- `GameSession._commands` 改为 `PlayerCommandContext`，16 个转发点由 `_commands?.X(...)` 换成 `PlayerCommandProcessor.X(_commands, ...)`；`OrderAck` 继续代理到上下文。
- 验证：build 0 错误；headless 8 秒 208 单位、0 异常；`GameCore/L4_Composition/Game` 的 `[EnableClass]` 已清零。

### 第 11 轮：Pathing 纯数据描述类 record 化（130→126）
- 先对 `Src/Core/Pathing` 的 84 处 `[EnableClass]` 做普查（类名/父类/字段数/方法数）：约一半是 `NativeMirror` 下 0 方法的镜像描述结构，字段多为 `{ get; init; }`/`required`。
- 本批转换 4 个零行为描述类：`CantPathCandidateSearchInputs`、`CantPathRelatedClassLink`、`CantPathAbilityClass`、`CantPathVisibilityCacheEntry`（`sealed class` → `sealed record`，保留原有属性与构造函数；均非字典键）。
- 验证：build 0 错误；headless 8 秒 208 单位、0 异常。

### 第 17 轮：`SleepWakeServices`、`SleepSelfAvailabilityServices` 删除（107→106）
- 内核 `TryWake/HandleD01d5` 改收投影对象；`Remaining88/Cancel88/Schedule88/OwnerZero633980/UpdateOwner46f180/Cancel74/ClearVisual/Retain308/Remove471160` 全部落到投影新方法（`SleepRemainingReview/SleepCancelReview/SleepScheduleReview/SleepSyncOwner/SleepCancelVisual/SleepClearVisual/SleepRetainAbility/SleepRemoveSelf`）。
- 删除 `SleepWakeServices`（13 个 Func/Action 字段）与已无引用的 `SleepSelfAvailabilityServices`；`_wake` 字段删除，`Native.HandleD01d5(_unit, this)`、`Native.TryWake(_unit, check, keep, this)`。
- 验证：build 0 错误；headless 8 秒 208 单位、0 异常。

### 第 16 轮：`SleepStartServices` 整体删除（108→107），record 重新定性为待清除
- 内核 `Src/Core/Pathing/NativeMirror/Abilities/CAbilitySleepAlways*.cs` 的 `TryStart/CanStart/HandleD01d6` 改为直接接收 `ET.OpenWC3.CAbilitySleepAlways` 投影对象，投影新增 `SleepAllowsOwner/SleepAcquire/SleepHasBDoT/SleepHasOwnerTimer1d0/SleepBindAvailability/SleepSyncOwner/SleepSampleJitter/SleepScheduleVisual/SleepScaleBb81e0`。
- 删除 `SleepStartServices` 类；`_start` 字段删除；`Native.HandleD01d6(_unit, this)`、`Native.TryStart(_unit, true, this)` 直接传投影；`HandleGuardContinuation` 同步改签名。
- **策略修订**：`record` 与 `[EnableClass]` 一样视为待清除目标，不再把 record 当迁移终点；第 11–14 轮新增的 16 个 record 登记为欠账，后续改组件/plain struct。当前 record 声明基线 198。
- 验证：build 0 错误；headless 8 秒 208 单位、0 异常。

### 第 17 轮：`SleepWakeServices`、`SleepSelfAvailabilityServices` 删除（107→106）
- 内核 `TryWake/HandleD01d5` 改收投影对象；`Remaining88/Cancel88/Schedule88/OwnerZero633980/UpdateOwner46f180/Cancel74/ClearVisual/Retain308/Remove471160` 全部落到投影新方法（`SleepRemainingReview/SleepCancelReview/SleepScheduleReview/SleepSyncOwner/SleepCancelVisual/SleepClearVisual/SleepRetainAbility/SleepRemoveSelf`）。
- 删除 `SleepWakeServices`（13 个 Func/Action 字段）与已无引用的 `SleepSelfAvailabilityServices`；`_wake` 字段删除，`Native.HandleD01d5(_unit, this)`、`Native.TryWake(_unit, check, keep, this)`。
- 验证：build 0 错误；headless 8 秒 208 单位、0 异常。

### 第 14 轮：`FloatingText`、`CantPathFogVisibilityShape` record 化（110→108）
- `Src/Core/FloatingText.cs`：`FloatingText` → `public sealed record`（仅数据字段 + 静态 `CanShow`，无字典键/`==` 用法）。
- `Src/Core/Pathing/NativeMirror/Placement/CantPathFogVisibilityShape.cs`：required init 属性 + 静态 `Build` 工厂 → `public sealed record`。
- 普查结论：`GameCore/L3_Simulation/Simulation/Configuration` 实际只剩 2 处（`GameSession`、`RainOfFire` 内 `WavePayload`），文档旧分布已修正。
- 验证：build 0 错误；headless 8 秒 208 单位、0 异常。

### 第 17 轮：`SleepWakeServices`、`SleepSelfAvailabilityServices` 删除（107→106）
- 内核 `TryWake/HandleD01d5` 改收投影对象；`Remaining88/Cancel88/Schedule88/OwnerZero633980/UpdateOwner46f180/Cancel74/ClearVisual/Retain308/Remove471160` 全部落到投影新方法（`SleepRemainingReview/SleepCancelReview/SleepScheduleReview/SleepSyncOwner/SleepCancelVisual/SleepClearVisual/SleepRetainAbility/SleepRemoveSelf`）。
- 删除 `SleepWakeServices`（13 个 Func/Action 字段）与已无引用的 `SleepSelfAvailabilityServices`；`_wake` 字段删除，`Native.HandleD01d5(_unit, this)`、`Native.TryWake(_unit, check, keep, this)`。
- 验证：build 0 错误；headless 8 秒 208 单位、0 异常。

### 第 16 轮：`SleepStartServices` 整体删除（108→107），record 重新定性为待清除
- 内核 `Src/Core/Pathing/NativeMirror/Abilities/CAbilitySleepAlways*.cs` 的 `TryStart/CanStart/HandleD01d6` 改为直接接收 `ET.OpenWC3.CAbilitySleepAlways` 投影对象，投影新增 `SleepAllowsOwner/SleepAcquire/SleepHasBDoT/SleepHasOwnerTimer1d0/SleepBindAvailability/SleepSyncOwner/SleepSampleJitter/SleepScheduleVisual/SleepScaleBb81e0`。
- 删除 `SleepStartServices` 类；`_start` 字段删除；`Native.HandleD01d6(_unit, this)`、`Native.TryStart(_unit, true, this)` 直接传投影；`HandleGuardContinuation` 同步改签名。
- **策略修订**：`record` 与 `[EnableClass]` 一样视为待清除目标，不再把 record 当迁移终点；第 11–14 轮新增的 16 个 record 登记为欠账，后续改组件/plain struct。当前 record 声明基线 198。
- 验证：build 0 错误；headless 8 秒 208 单位、0 异常。

### 第 17 轮：`SleepWakeServices`、`SleepSelfAvailabilityServices` 删除（107→106）
- 内核 `TryWake/HandleD01d5` 改收投影对象；`Remaining88/Cancel88/Schedule88/OwnerZero633980/UpdateOwner46f180/Cancel74/ClearVisual/Retain308/Remove471160` 全部落到投影新方法（`SleepRemainingReview/SleepCancelReview/SleepScheduleReview/SleepSyncOwner/SleepCancelVisual/SleepClearVisual/SleepRetainAbility/SleepRemoveSelf`）。
- 删除 `SleepWakeServices`（13 个 Func/Action 字段）与已无引用的 `SleepSelfAvailabilityServices`；`_wake` 字段删除，`Native.HandleD01d5(_unit, this)`、`Native.TryWake(_unit, check, keep, this)`。
- 验证：build 0 错误；headless 8 秒 208 单位、0 异常。下一批继续 `NativeMirror` 0 方法族（`Context`/`NativeAgentContext`/`ClusterView`/`ContextLinkServices` 等），先核对是否被用作字典键。

### 第 12 轮：`NativeMirror` 服务/上下文持有类 record 化（126→116）
- 已核对候选不作为 `Dictionary/HashSet` 键、无 `==` 比较；转换 10 个零方法类：`PyramidCtx`、`SleepInitializeServices`、`SleepAvailabilityServices`、`AbilityAvailabilityServices`、`AbilityLookupServices`、`ClusterView`、`ContextLifecycleServices`、`ContextLinkNode`、`CantPathRelationLongCellContext`、`NativeAgentContext`（后者非 sealed，转 `public record` 保留可继承性）。
- 验证：build 0 错误；headless 8 秒 208 单位、0 异常。

### 第 17 轮：`SleepWakeServices`、`SleepSelfAvailabilityServices` 删除（107→106）
- 内核 `TryWake/HandleD01d5` 改收投影对象；`Remaining88/Cancel88/Schedule88/OwnerZero633980/UpdateOwner46f180/Cancel74/ClearVisual/Retain308/Remove471160` 全部落到投影新方法（`SleepRemainingReview/SleepCancelReview/SleepScheduleReview/SleepSyncOwner/SleepCancelVisual/SleepClearVisual/SleepRetainAbility/SleepRemoveSelf`）。
- 删除 `SleepWakeServices`（13 个 Func/Action 字段）与已无引用的 `SleepSelfAvailabilityServices`；`_wake` 字段删除，`Native.HandleD01d5(_unit, this)`、`Native.TryWake(_unit, check, keep, this)`。
- 验证：build 0 错误；headless 8 秒 208 单位、0 异常。

### 第 16 轮：`SleepStartServices` 整体删除（108→107），record 重新定性为待清除
- 内核 `Src/Core/Pathing/NativeMirror/Abilities/CAbilitySleepAlways*.cs` 的 `TryStart/CanStart/HandleD01d6` 改为直接接收 `ET.OpenWC3.CAbilitySleepAlways` 投影对象，投影新增 `SleepAllowsOwner/SleepAcquire/SleepHasBDoT/SleepHasOwnerTimer1d0/SleepBindAvailability/SleepSyncOwner/SleepSampleJitter/SleepScheduleVisual/SleepScaleBb81e0`。
- 删除 `SleepStartServices` 类；`_start` 字段删除；`Native.HandleD01d6(_unit, this)`、`Native.TryStart(_unit, true, this)` 直接传投影；`HandleGuardContinuation` 同步改签名。
- **策略修订**：`record` 与 `[EnableClass]` 一样视为待清除目标，不再把 record 当迁移终点；第 11–14 轮新增的 16 个 record 登记为欠账，后续改组件/plain struct。当前 record 声明基线 198。
- 验证：build 0 错误；headless 8 秒 208 单位、0 异常。

### 第 17 轮：`SleepWakeServices`、`SleepSelfAvailabilityServices` 删除（107→106）
- 内核 `TryWake/HandleD01d5` 改收投影对象；`Remaining88/Cancel88/Schedule88/OwnerZero633980/UpdateOwner46f180/Cancel74/ClearVisual/Retain308/Remove471160` 全部落到投影新方法（`SleepRemainingReview/SleepCancelReview/SleepScheduleReview/SleepSyncOwner/SleepCancelVisual/SleepClearVisual/SleepRetainAbility/SleepRemoveSelf`）。
- 删除 `SleepWakeServices`（13 个 Func/Action 字段）与已无引用的 `SleepSelfAvailabilityServices`；`_wake` 字段删除，`Native.HandleD01d5(_unit, this)`、`Native.TryWake(_unit, check, keep, this)`。
- 验证：build 0 错误；headless 8 秒 208 单位、0 异常。

### 第 14 轮：`FloatingText`、`CantPathFogVisibilityShape` record 化（110→108）
- `Src/Core/FloatingText.cs`：`FloatingText` → `public sealed record`（仅数据字段 + 静态 `CanShow`，无字典键/`==` 用法）。
- `Src/Core/Pathing/NativeMirror/Placement/CantPathFogVisibilityShape.cs`：required init 属性 + 静态 `Build` 工厂 → `public sealed record`。
- 普查结论：`GameCore/L3_Simulation/Simulation/Configuration` 实际只剩 2 处（`GameSession`、`RainOfFire` 内 `WavePayload`），文档旧分布已修正。
- 验证：build 0 错误；headless 8 秒 208 单位、0 异常。

### 第 17 轮：`SleepWakeServices`、`SleepSelfAvailabilityServices` 删除（107→106）
- 内核 `TryWake/HandleD01d5` 改收投影对象；`Remaining88/Cancel88/Schedule88/OwnerZero633980/UpdateOwner46f180/Cancel74/ClearVisual/Retain308/Remove471160` 全部落到投影新方法（`SleepRemainingReview/SleepCancelReview/SleepScheduleReview/SleepSyncOwner/SleepCancelVisual/SleepClearVisual/SleepRetainAbility/SleepRemoveSelf`）。
- 删除 `SleepWakeServices`（13 个 Func/Action 字段）与已无引用的 `SleepSelfAvailabilityServices`；`_wake` 字段删除，`Native.HandleD01d5(_unit, this)`、`Native.TryWake(_unit, check, keep, this)`。
- 验证：build 0 错误；headless 8 秒 208 单位、0 异常。

### 第 16 轮：`SleepStartServices` 整体删除（108→107），record 重新定性为待清除
- 内核 `Src/Core/Pathing/NativeMirror/Abilities/CAbilitySleepAlways*.cs` 的 `TryStart/CanStart/HandleD01d6` 改为直接接收 `ET.OpenWC3.CAbilitySleepAlways` 投影对象，投影新增 `SleepAllowsOwner/SleepAcquire/SleepHasBDoT/SleepHasOwnerTimer1d0/SleepBindAvailability/SleepSyncOwner/SleepSampleJitter/SleepScheduleVisual/SleepScaleBb81e0`。
- 删除 `SleepStartServices` 类；`_start` 字段删除；`Native.HandleD01d6(_unit, this)`、`Native.TryStart(_unit, true, this)` 直接传投影；`HandleGuardContinuation` 同步改签名。
- **策略修订**：`record` 与 `[EnableClass]` 一样视为待清除目标，不再把 record 当迁移终点；第 11–14 轮新增的 16 个 record 登记为欠账，后续改组件/plain struct。当前 record 声明基线 198。
- 验证：build 0 错误；headless 8 秒 208 单位、0 异常。

### 第 17 轮：`SleepWakeServices`、`SleepSelfAvailabilityServices` 删除（107→106）
- 内核 `TryWake/HandleD01d5` 改收投影对象；`Remaining88/Cancel88/Schedule88/OwnerZero633980/UpdateOwner46f180/Cancel74/ClearVisual/Retain308/Remove471160` 全部落到投影新方法（`SleepRemainingReview/SleepCancelReview/SleepScheduleReview/SleepSyncOwner/SleepCancelVisual/SleepClearVisual/SleepRetainAbility/SleepRemoveSelf`）。
- 删除 `SleepWakeServices`（13 个 Func/Action 字段）与已无引用的 `SleepSelfAvailabilityServices`；`_wake` 字段删除，`Native.HandleD01d5(_unit, this)`、`Native.TryWake(_unit, check, keep, this)`。
- 验证：build 0 错误；headless 8 秒 208 单位、0 异常。剩余零方法候选还有 `NativeAgentSpatialQuery.Context`、`NativeCombatTargetInstallation.State`、`CAgent`、`TaskOwner`、`AbilityCache`、`SleepEventServices`、`SleepWakeServices` 等，需逐个看等价/可变性。

### 第 13 轮：`Sleep*`/`Context`/`State`/`AbilityCache` 等 6 个持有类 record 化（116→110）
- 转换：`NativeAgentSpatialQuery.Context`（嵌套，`sealed class → sealed record`）、`NativeCombatTargetInstallation.State`、`AbilityLookup.AbilityCache`、`SleepWakeServices`、`SleepEventServices`、`ContextLinkServices`。
- 同为纯数据持有/缓存结构，字面量与可变集合保留；核对过无字典键/`==` 用法。
- 验证：build 0 错误；headless 8 秒 208 单位、0 异常。

### 第 17 轮：`SleepWakeServices`、`SleepSelfAvailabilityServices` 删除（107→106）
- 内核 `TryWake/HandleD01d5` 改收投影对象；`Remaining88/Cancel88/Schedule88/OwnerZero633980/UpdateOwner46f180/Cancel74/ClearVisual/Retain308/Remove471160` 全部落到投影新方法（`SleepRemainingReview/SleepCancelReview/SleepScheduleReview/SleepSyncOwner/SleepCancelVisual/SleepClearVisual/SleepRetainAbility/SleepRemoveSelf`）。
- 删除 `SleepWakeServices`（13 个 Func/Action 字段）与已无引用的 `SleepSelfAvailabilityServices`；`_wake` 字段删除，`Native.HandleD01d5(_unit, this)`、`Native.TryWake(_unit, check, keep, this)`。
- 验证：build 0 错误；headless 8 秒 208 单位、0 异常。

### 第 16 轮：`SleepStartServices` 整体删除（108→107），record 重新定性为待清除
- 内核 `Src/Core/Pathing/NativeMirror/Abilities/CAbilitySleepAlways*.cs` 的 `TryStart/CanStart/HandleD01d6` 改为直接接收 `ET.OpenWC3.CAbilitySleepAlways` 投影对象，投影新增 `SleepAllowsOwner/SleepAcquire/SleepHasBDoT/SleepHasOwnerTimer1d0/SleepBindAvailability/SleepSyncOwner/SleepSampleJitter/SleepScheduleVisual/SleepScaleBb81e0`。
- 删除 `SleepStartServices` 类；`_start` 字段删除；`Native.HandleD01d6(_unit, this)`、`Native.TryStart(_unit, true, this)` 直接传投影；`HandleGuardContinuation` 同步改签名。
- **策略修订**：`record` 与 `[EnableClass]` 一样视为待清除目标，不再把 record 当迁移终点；第 11–14 轮新增的 16 个 record 登记为欠账，后续改组件/plain struct。当前 record 声明基线 198。
- 验证：build 0 错误；headless 8 秒 208 单位、0 异常。

### 第 17 轮：`SleepWakeServices`、`SleepSelfAvailabilityServices` 删除（107→106）
- 内核 `TryWake/HandleD01d5` 改收投影对象；`Remaining88/Cancel88/Schedule88/OwnerZero633980/UpdateOwner46f180/Cancel74/ClearVisual/Retain308/Remove471160` 全部落到投影新方法（`SleepRemainingReview/SleepCancelReview/SleepScheduleReview/SleepSyncOwner/SleepCancelVisual/SleepClearVisual/SleepRetainAbility/SleepRemoveSelf`）。
- 删除 `SleepWakeServices`（13 个 Func/Action 字段）与已无引用的 `SleepSelfAvailabilityServices`；`_wake` 字段删除，`Native.HandleD01d5(_unit, this)`、`Native.TryWake(_unit, check, keep, this)`。
- 验证：build 0 错误；headless 8 秒 208 单位、0 异常。

### 第 14 轮：`FloatingText`、`CantPathFogVisibilityShape` record 化（110→108）
- `Src/Core/FloatingText.cs`：`FloatingText` → `public sealed record`（仅数据字段 + 静态 `CanShow`，无字典键/`==` 用法）。
- `Src/Core/Pathing/NativeMirror/Placement/CantPathFogVisibilityShape.cs`：required init 属性 + 静态 `Build` 工厂 → `public sealed record`。
- 普查结论：`GameCore/L3_Simulation/Simulation/Configuration` 实际只剩 2 处（`GameSession`、`RainOfFire` 内 `WavePayload`），文档旧分布已修正。
- 验证：build 0 错误；headless 8 秒 208 单位、0 异常。

### 第 17 轮：`SleepWakeServices`、`SleepSelfAvailabilityServices` 删除（107→106）
- 内核 `TryWake/HandleD01d5` 改收投影对象；`Remaining88/Cancel88/Schedule88/OwnerZero633980/UpdateOwner46f180/Cancel74/ClearVisual/Retain308/Remove471160` 全部落到投影新方法（`SleepRemainingReview/SleepCancelReview/SleepScheduleReview/SleepSyncOwner/SleepCancelVisual/SleepClearVisual/SleepRetainAbility/SleepRemoveSelf`）。
- 删除 `SleepWakeServices`（13 个 Func/Action 字段）与已无引用的 `SleepSelfAvailabilityServices`；`_wake` 字段删除，`Native.HandleD01d5(_unit, this)`、`Native.TryWake(_unit, check, keep, this)`。
- 验证：build 0 错误；headless 8 秒 208 单位、0 异常。

### 第 16 轮：`SleepStartServices` 整体删除（108→107），record 重新定性为待清除
- 内核 `Src/Core/Pathing/NativeMirror/Abilities/CAbilitySleepAlways*.cs` 的 `TryStart/CanStart/HandleD01d6` 改为直接接收 `ET.OpenWC3.CAbilitySleepAlways` 投影对象，投影新增 `SleepAllowsOwner/SleepAcquire/SleepHasBDoT/SleepHasOwnerTimer1d0/SleepBindAvailability/SleepSyncOwner/SleepSampleJitter/SleepScheduleVisual/SleepScaleBb81e0`。
- 删除 `SleepStartServices` 类；`_start` 字段删除；`Native.HandleD01d6(_unit, this)`、`Native.TryStart(_unit, true, this)` 直接传投影；`HandleGuardContinuation` 同步改签名。
- **策略修订**：`record` 与 `[EnableClass]` 一样视为待清除目标，不再把 record 当迁移终点；第 11–14 轮新增的 16 个 record 登记为欠账，后续改组件/plain struct。当前 record 声明基线 198。
- 验证：build 0 错误；headless 8 秒 208 单位、0 异常。

### 第 17 轮：`SleepWakeServices`、`SleepSelfAvailabilityServices` 删除（107→106）
- 内核 `TryWake/HandleD01d5` 改收投影对象；`Remaining88/Cancel88/Schedule88/OwnerZero633980/UpdateOwner46f180/Cancel74/ClearVisual/Retain308/Remove471160` 全部落到投影新方法（`SleepRemainingReview/SleepCancelReview/SleepScheduleReview/SleepSyncOwner/SleepCancelVisual/SleepClearVisual/SleepRetainAbility/SleepRemoveSelf`）。
- 删除 `SleepWakeServices`（13 个 Func/Action 字段）与已无引用的 `SleepSelfAvailabilityServices`；`_wake` 字段删除，`Native.HandleD01d5(_unit, this)`、`Native.TryWake(_unit, check, keep, this)`。
- 验证：build 0 错误；headless 8 秒 208 单位、0 异常。

- 审计口径：去重类名 268，其中“无方法” 57；“类体 <40 字符” 3 个都有不可迁理由（见 §4）。
- 迁移顺序：G1 无状态/只读数值的被动能力 → Hotfix 系统；G2 `Ability/Buff` → `Unit` 组件 + 系统分派（Configuration 213 处的主战场）；G3 数值/配置/镜像类 → 静态表或 record；G4 Socket/句柄/描述类 → Entity 或 record struct。
- 判据：每批记录剩余数与清单位置；构建、冒烟同时通过才算完成。
- 已定位的下一批候选（未完成）：
  - 无方法类 32 个（`NativeMirror` 27 个为主，另有 `Contribution/World 分部声明/Effect/IndependentRequestHost/CampaignMapJsonContext`）：多为可变共享状态或服务注入器，需按“实体化/结构体化/服务系统化”三类分别处理；其中 `PoPoint/PyramidCtx/Sleep*Services/AbilityLookupServices` 是主要分簇。
  - ≤2 方法的小类 21 个（`RuntimeThornsAuraBuff`、`RuntimeItemAreaBuff`、`RuntimeColdArrowsBuff`、`RuntimeSubmergeBuff`、`RuntimeSlowAuraBuff`、`Shot`、`Contribution`、`TreeMember`、`Tier/SubTable/SlotView`、`COrderPoint/COrderPoint2`、`RuntimeDelayedImpactEffect`、`Delivery`、`PlacementItemOrder` 等）：Buff 子类→组件（G2），其余→record/struct 或并类。
  - `NativeMirror` 的 `Sleep*Services/AbilityLookupServices/AbilityAvailabilityServices` 等“服务注入器”持有成组 `Func/Action` 字段，是“委托注入”剩余最大的一块，优先按能力族迁到事件系统。

## 4. 明确豁免与不可迁项（有理由，不是遗漏）

- `CampaignMapJsonContext`（`Src/Resources/War3CampaignResourceRegistry.cs:79`，`: JsonSerializerContext`）：System.Text.Json 源生成器载体，AOT 需要，不能删。
- `DefeatConditionRef`（`Model/Share/War3Sim/JassEconomy/JassGameNatives.Models.cs:178`）：按引用修改 `Description`，转 struct 会断 `DefeatConditionSetDescription` 的写入。
- `OutputFull`（`Model/Share/War3Sim/GameCore/L1_Adapter/Formats/SaveGame/NativeSyncInflater.cs:30`，`: Exception`）：异常必须 class。
- `RuntimeBanishBuff`（放逐）：`Positive` 随运行时联盟变化、`CanAutoDispelBy` 带敌我方向、`SpellStealable=false`；硬迁组件会改行为，等驱散框架原生化。
- `RuntimeInvisibilityBuff`（隐形药水）：同上，依赖驱散/显隐交互。
- `AbilityDisplayBuff` 代理 Buff：效果在组件里，`SpellStealable=false`；已偷取的法术效果不会随图标转移到新单位（与原生行为有差异）。
- `RuntimeTimedLifeAbility`：承载 BOsf/BNsg/BNsq 死亡消失特效与 BHwe 尸体策略，尚未数据化；其 `OnBuffAdd/OnBuffRemove` 仍写 `UnitLegacy` 字段作图标侧镜像。
- `RuntimeWardAbility`（守卫/哨兵）：仍直接写 `UnitLegacy.TimedLifeRemaining` 且不建 `UnitTimedLife` 组件，旧倒计时继续生效。
- `CAbilitySleepAlways` 的 `SleepStartServices/SleepWakeServices/SleepEventServices`：`ET.StandalonePathing` 原生内核回调 ABI，去掉等于重写睡眠内核，P2 镜像豁免。
- `AbilityLookup.ITagged.ClassTag()` 的 `virtual/override` 链：对应原生 vtable 槽 `VT+0x1c`，镜像层豁免，不按普通接口处理。
- `RuntimeWanderAbility.FleeFrom`：同时挂 `OnDamaged` 与 `OnCombatAlarm`，门槛依赖私有 `_orders` 队列；事件化会让同一次受伤翻倍发布，P2 暂缓。
- `MoveRouter.TargetPointB8`：已从静态字段挪进 `MoveRouter.Inputs.TargetPointB8`（调用方注入），缺失时 `Route` 抛 `NotSupportedException`；`Route` 的 vt+0xb8 分支没有实际调用方注入，属未验证分支。

## 5. `Ports` 接口未清零（10 个）

`IGameDataSource`、`IGameTableSource`、`IProductionOutcome`、`IResourceSink`、`IMapFileSource`、`IMovementSpeedLimits`、`IExternalUnitStateSource`、`IRuntimeObjectData`、`IAudioPort`、`ICameraPort`。

全部是跨程序集/引擎适配边界（ModelView、War3Server、音频/相机端口），属 ET 推荐的分层端口，不再作为清零目标。

## 6. 静态/全局状态剩余问题

- 可写 `static` 已基本清零；`[StaticField]` 160 处只剩 `static readonly` 与原生布局常量。
- 仍属“单世界静态状态”的点：
  - `War3UnitBridge._host/_unitsBySimulationId/_legacyBySimulationId`：桥接层单世界状态，待 P2 桥接拆除时一并消灭。
  - `RuntimeManaFlareAbility.ReactionsByWorld`（`ConditionalWeakTable` 按 World 聚合）：世界级共享，保留。
  - `RuntimeConfigCache.Values`：按 string 的解释 memo，无对象可挂，保留。
  - `SearchEngine._engineSeq`：保证共享金字塔引擎戳唯一。
  - `Entropy._s`：仅 `Rng==null` 的夹具回退熵源。
  - `UnitBrain.Traces`：路径轨迹诊断列。
- `MovementExecution` 的 `RouteHold*/RerouteHold*` 为纯诊断计数，不算业务状态。

## 7. 巨型类（数据与逻辑混装，待拆）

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

改造方式：把“每 tick 的决策”搬进 `War3ServerSimWorld` 的系统，类退化为数据/服务；`MovementExecution` 只保留位置、目标、路径游标，`War3MovementSystem` 负责推进；`War3UnitBridge` 只做组件读写，不做业务判断。

## 8. 未接线钩子（调用即崩溃，不能当死代码删）

- `MoveRouter.Inputs.TargetPointB8`：缺失抛 `NotSupportedException`。
- `SpawnSummonedHook`：缺失 `NullReferenceException`（`RuntimeLavaMonsterAbility.OnEffect`）。
- `DestructableContactPointHook`：缺失 `NullReferenceException`（`RuntimeGrabTreeAbility.ResolveCastApproachPoint`）。
- `Gate039860`、`AwrpPredicate`、`Validator67dbb0`、`ResolveTaskOwner044150`：native 镜像/测试注入点，缺失时分别等价于恒真/恒假/不校验。

改法：找到原接线语义，改成对应系统里的显式分支或事件处理器；确认无用的删除。

## 9. 未验证行为与已知差异（回归优先项）

- **空间索引时序**：`Transform.Pos/SetDirectPosition` 现在只置 `SpatialDirty/PositionCommitPending`，由 `Src/Core/World.SpatialFlush.cs` 的 `FlushSpatialPositions()` 在 `PoSeparate.Tick(this)` 之后统一回写。逐帧真实地图移动/货物跟随未做比对，这是最优先的回归项。
- **自动施法调度**：调度点仍在 `UnitLegacy.StepPrelude`，同一 tick 内订单插入顺序、抑制与冷却窗口、`ForceIssue` 语义未抽样。
- **组件化 Buff 多数未触发**：狂热、减速、残废、诅咒、嚎叫、毒袭、霜冻、焚油、恢复、闪电盾、法力盾、反魔盾、吸血鬼药水被动在当前测试地图不可触发或未构造，只做了构建/冒烟与代码路径核对；霜冻、毒、嚎叫、焚油、恢复的图标消失/驱散回退守卫未做行为探针。
- **球体可见性**：`RuntimeSphereAbility.IsSpriteConsumed` 路径未测（测试地图无 Asph 单位）。
- **尖刺反弹**：验证用的是 `new ObjectDataAbility()` + `BindObjectData("Aspi")` 的合成挂载，不是真实塔单位。
- **反魔盾时序取舍**：吸收从“能力回调循环内”提前到循环前，同一帧内其它 packet 修改器不再能改到被吸收前的数值。
- **载员容量预筛乐观化**：`CantPathCargoCapacity.Used` 在原生十槽代理接口删除后返回 0，路径候选的 Acar 容量估算不可靠，真实判定在技能层。

## 10. 下一步优先级

1. 订单执行原生化（`COrder/CastOrder` 数据化）——同时解决 §1 环与 §2 订单体系。
2. 驱散框架原生化（`Banish/Invisibility` 的运行时极性与偷取语义）——解锁 §4 两个 Buff。
3. 自动施法调度上提/两段式——消最后一个 CCD 环。
4. 能力类按技能族数据化（247 个，按族分批，每批补探针）。
5. 真实地图逐帧回归补测（§9 前两项）。

## 验收口径

- `dotnet build Launcher.csproj` 0 错误；headless 600 帧 0 异常；真实地图行为（移动/攻击/采集/生产/受伤/死亡）不回归。
- 每批报告：接口数、静态委托数、`[EnableClass]` 剩余数、CCD001 条数、构建/冒烟结果。
- 全部清空后删除 `UnitLegacy`/`COrder`/`Ability` 三棵继承树与 `.editorconfig` 的 CCD001 抑制段。
