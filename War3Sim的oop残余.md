# War3Sim 的 OOP 残余（Launcher）

## 1. 判断标准

一个类型算「已 ECS」还是「OOP 残余」，只按形状判断：

- **已 ECS**：`Entity`/`Component`（`[ComponentOf]`、挂在 WorldEntity/Unit/Scene 上）、`AEvent`/`EventSystem`、`enum`、`struct`（数据载体）、`static class` 扩展方法（行为）、`readonly` 数据常量（`[StaticField]`）。
- **OOP 残余**：普通 `class`——尤其是带继承链、以 `new` 构造、用字段保存状态、方法直接改自身状态的类型。
- War3相关的游戏逻辑都需要ECS化或转插件（FDF已转插件），下文中的“保留项”需要复查。

行为只能落在 `[EntitySystemOf]` 系统、`[Event]` 处理器或扩展方法上；`Entity` 上只放字段。分析器强制：`ET0006`（实体上禁止方法）、`ET0007`/`ET0010`（组件归属）、`ET0011`（容器不得存 Entity）、`ET0014`（禁止 `[EnableAccessEntiyChild]`）、`ET0024`（禁止 `[AllowEntityMember]`）、`ET0032`（Model 程序集非 Object 类必须标 `[EnableClass]`）、`ET0204`（禁止 record，已提为 error）、`CCD001`（禁止声明 class）。

## 2. Launcher 现状（2026-12-12）

**仿真层**

- `WorldEntity`：每张地图一个，27 个 `[ComponentOf(typeof(WorldEntity))]` 组件承接世界状态（事件订阅、特效池、采集认领、物品放置、午夜色、目标/排斥/集结点成员、英雄选择序、掉落表、对话/定时文字/作弊/建筑掩码缓存、路径工作队列、CLrPathingSys/Acc、PathingMap、Terrain、`War3GameplayConfig` 相关、脚本环境、金矿通道等）。
- `UnitLegacy`：已长成「组件容器 + 门面属性」，状态在 `Src/Units/Components/` 102 个组件里；`*Fallback` 双轨字段已清零；创建即绑定（`UnitFactory.Create` 的 bind 钩子 + `World.BindCreatedUnit`）保证实体先于类型初始化存在。
- 配置：配置表仍是 class（`War3ObjectData`/`War3TypeData` 家族），P0 只完成了武器数据化与枚举化，配置实体化尚未动。
- 事件：`EventContext` 只剩字段 + `EventContextSystem` 扩展；`War3EventSubscriptions` 是 WorldEntity 组件；死事件（如原 `JassGameNatives.EnvironmentChanged`）已随迁移删除。
- 容器：组件内只放 `List<EntityRef<T>>`，不再放实体引用本身；`World` 上只存标量缓存（版本号、uch 上限、tick 等）。

**Jass 门面**

3 个 partial / 257 行，行为已迁到 68 个 `*System.cs`（9,352 行）。

- `JassGameNatives.cs`(55)：只剩 `ClockScale`/`ExpiredTimer`/`LocalPlayerId`/`TrackedInventoryOwners` 四个转发成员、资源扣减三方法；`ActiveItemCasts` 已删（只写不读的死列表）。字段袋已全部下沉：作弊与记账 → `War3CheatRuntimeState`，食物观测 → `War3FoodObservationState`，树枯萎缓存 → `War3BlightCacheState`，本地化/原始码/英雄死亡文案 → `War3ScriptStringState`，时钟缩放与过期计时器 → `War3TimerRuntimeState`。
- `JassGameNatives.Harvest.cs`(141)：只剩嵌套 `PlayerHarvestOrder`（`COrder` 家族，按 §7 边界保留）。
- `JassGameNatives.OrdersAndItems.cs`(64)：只剩嵌套静态表 `OrdersAndItems`/`HarvestSpec`/`Harvest`。
- 环境域：`War3ScriptEnvironmentState` 承接 19 个字段（开始点、小地图 ping/图标序号、过滤器状态、地图名/描述、日夜模型、天空、环境音、水色、玩家数、电影滤镜引用、过场文字、任务视图缓存），行为在 `JassScriptEnvironmentSystem`/`JassTextTagSystem`/`JassLightningSystem`/`JassQuestSystem`/`JassCinematicSystem`/`JassMinimapSystem`。
- 物品域：`JassInventorySystem`（栏位、冷却、目标需求、使用入口）、`JassItemTransferSystem`（拾取/丢弃/交易/卖给商店）、`JassItemDropTableSystem`（平衡掉落与随机物品表）、`JassPermanentItemSystem`（常驻物品能力）；掉落集进 `War3ItemDropState`，重置守卫进 `War3ItemTransferState`。
- 采集域：`JassHarvestSystem`（判定、查询、下单、结算）、`JassHarvestChannelSystem`（金矿通道，状态在 `War3HarvestChannelState`）。
- 订单域：`JassOrderIssueSystem`（`IssueOrder` 分派、`CurrentOrderId`）+ 既有 `JassOrderRequestSystem`/`JassOrderTargetSystem`/`JassOrderFormSystem`/`JassOrderControlSystem`/`JassOrderImmediateSystem`。
- 玩家与摆放：`JassPlayerSetupSystem`（队伍/颜色/控制器/槽位/种族/名字读写、联盟初始化、本地玩家解析，标记在 `War3PlayerSetupState`）、`JassMapPlacementSystem`（地图单位属性落位、句柄释放、雾效修饰）。

**客户端**

- 场景：`War3GameScene` 只留 1 个字段（`EntityRef<Scene>`），状态都在 `War3SceneStateView` 及其 `[EntitySystemOf]` 系统（30 个系统文件）。
- 单位：`Unit`（视图）与 `EcsUnit`（镜像实体）都是 Entity，`UnitVisualComponent`/`UnitAnimationComponent`/`UnitShadowComponent` 按职责拆组件。
- 相机/HUD/输入/地面物品/浮动文字/特效/建筑放置/拖拽预览：均已实体化为 Entity + 组件 + 系统。
- UI：`GameHudScreen` 等仍是 `Control` 子类（Godot 节点生命周期），按保留项处理。

**规约**

- 不写注释；名字表达功能。
- 不用 `record`、不用 static 辅助类（用扩展方法）、不用 `[EnableAccessEntiyChild]`/`[AllowEntityMember]` 绕过分析器。
- 每次改动：`dotnet build Launcher.csproj` 0 Error → 按 `测试流程.md` 冒烟。

## 3. 剩余 OOP 规模（`/Volumes/Data/Work/WorldEditor/OOP备份/`）

备份目录保存「尚未实体化」的 War3 逻辑快照，每轮同步一次，用于评估工作量：**360 个文件 / 58,591 行**（只收普通 class，enum 与 static class 不收），分组与逐文件行数见其 `README.md`。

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
| `ModelView/.../Camera/War3Camera.cs` | 991 |
| `ModelView/.../War3GameScene/Presentation.cs` | 970 |
| `ModelView/.../War3GameScene/Ui.cs` | 964 |
| `GameCore/.../Configuration/RuntimeTierThreeUnitAbilities.cs` | 794 |

## 4. 剩余路线（按已冻结的 P0→P5）

**P3 门面收缩（进行中）**

- `World`：已完成门面收缩。13 个分片里的行为全部迁成静态系统扩展方法（`WorldSpatialSystem`、`WorldTargetingSystem`、`WorldRelationMemberSystem`、`WorldMechanismMemberSystem`、`WorldDamageMemberSystem`、`WorldRepulseCandidateSystem`、`WorldUnitLookupSystem`、`WorldUiMemberSystem`、`WorldHeroSelectionOrderSystem`、`WorldSpatialFlushSystem`、`WorldOrderTargetNotificationSystem`、`WorldRallySystem`，加上此前的 `WorldEntityAccessSystem`），调用点语法不变。`World.cs` 只剩状态门面（组件转发属性）与 6 个真逻辑入口：`AttachScene`、`Publish`、`BindCreatedUnit`、`CreateUnitById`（委托）、`PrimaryWorkersOf`、`ApplyExternalUnitStates`。
- `JassGameNatives`：门面收缩已完成，1,583→57 行。三个 partial 里只剩嵌套 `PlayerHarvestOrder`、`OrdersAndItems`/`Harvest` 静态表（§7 边界）与 `ActiveItemCasts`（随 P4 一起处理）。
- 路径镜像：需要先做「脱镜像基类」设计决策（`COrder` 家族继承 `CAgentWar3`，`CLrPath`/`CPrCluster`/`MovementGroup`/`CPathingFootprint` 是原生布局镜像），否则实体化会破坏与原生的字段对齐。
- 订单族：`COrderPoint → COrderPoint2 → COrderTarget` 继承链要按「订单 = 实体 + 枚举 + 字段」重写，才能动 `MovementExecution`。

**P4 Ability/Buff（进行中）**

现状：`Ability` 是抽象类，虚钩子 `OnAdd`/`OnLevelUp`/`OnDisabledStateChanged`/`OnRemove`/`OnTick`/`PrepareAttack`/`ApplyOutgoing`，实例存在 `AbilityContainer.Items`（`List<Ability>`）；`Runtime*Ability` 187 个、`AuraAbility` 子类 14 个；伤害侧已有一半走 `War3OutgoingDamage_Abilities` 的类型 switch，攻击侧仍是 `AttackLaunchContext` 里的虚调用。

目标形状：能力 = 单位上的 `AbilityAspect` 组件（`Rawcode`/`Level`/`Cooldown`/`SourceItem`/`Member`）+ `[EntitySystemOf(typeof(AbilityAspect))]` 系统；容器存 `List<EntityRef<AbilityAspect>>`。

迁移顺序（每步可编译可冒烟）：

1. **已完成**：`AbilityDispatchSystem` 接管攻击侧 `PrepareAttack`，`AttackLaunchContext` 两处虚调用改成按类型分派；`CriticalStrike`(89→18) 的 `PrepareAttack`/`ApplyOutgoing`/`TryRoll`/`ApplyCrit`/`ForcePunch` 与 `NativeProcThreshold` 静态表迁 `CriticalStrikeSystem`，伤害事件处理器与 `RuntimeDemolishAbility`/`RuntimeDrunkenBrawlerAbility` 改调系统方法。
2. **已完成**：`Evasion`(29→15) 的 `_appliedEvasion` 进 `UnitEvasionState`，`RefreshEvasion`/`ClearEvasion` 迁 `EvasionSystem`；五个生命周期钩子已删，改由 `AbilityDispatchSystem.OnAdd/OnRemove/OnLevelUp/OnLevelDown/OnDisabledStateChanged` 分派（`AbilityContainer.Lifecycle` 3 处、`AbilityDataSystem` 5 处、`OnSpawn` 1 处共 9 处虚调用已收敛）。
3. **已完成**：14 个光环子类的 `CreateBuff` 全部进 `AuraBuffSystem`（按类型 switch，含 Devotion/Endurance 的 BuffID 合并语义），`Refresh*Data` 进 `AuraAbilityDataSystem`，`AuraAbility.CreateBuff` 虚方法删除；子类现在只剩 `CanAffect`/`FindExistingBuff`/`RefreshExistingBuff` 三个虚重写与数据字段。
3a. 光环剩余：`CanAffect`/`FindExistingBuff`/`RefreshExistingBuff` 三个虚方法、`AuraAbility.OnTick` 的扫描循环、`AuraBuff.SourceAura` 的 `AuraAbility` 类型引用，等 `AbilityAspect` 落地后一起换。
4. 生命周期事件化：9 处调用已收敛到 `AbilityDispatchSystem`（候选 seam），后续把 `AEvent` 处理器挂到 `WorldEntity`，再逐类删除 `Ability` 上的虚钩子。
5. 批量：`Runtime*Ability` 按 rawcode 前缀分批，每批一提交。

卡点：`AbilityContainer` 是 struct + `List<Ability>`，换成 `EntityRef` 会动 100+ 处 `unit.Abilities.Items` 调用点，放到 1–4 完成后再评估。

**P5 视图（起步）**

`War3Camera`(992)、`GameHudScreen`(1227)、`MeleeHudController`(197)、`MapSelectionScreen`(490)、`Presentation.cs`(970)、`Ui.cs`(964) 是 Godot `Control`/`Node` 或宿主类，生命周期由引擎驱动。按 T1/T2 范式逐个收，顺序与切片：

1. **已完成**：`GameHudScreen` 的 `_spellBookOwner`/`_spellBookId` 进 `War3HudMenuState`（`[ComponentOf(typeof(Scene))]`），读写走 `War3HudMenuSystem`；宿主只留 `OpenSpellBook`/`BackFromSpellBook` 两行转发，`SpellBookOwner` 属性改成 `SpellBookOwnerId`（组件存 `SimulationId`），渲染侧 `Ui.cs` 的引用比较改成 id 比较。`War3HudMenuSystem` 不再依赖 `War3SceneStateViewSystem`，避免 CCD001 类环。
2. **已完成（脚本面板）**：`_questStates`/`_defeatConditionStates`/`_timedTextStates` 进 `War3HudScriptPanels`（`[ComponentOf(typeof(Scene))]`）+ `War3HudScriptPanelSystem`，写入与两处读取都走组件；宿主少三个字段。
2a. 其余域：按钮缓存、提示串、对话框开关按同法逐个迁（`MeleeHudController` 的 `_hint`、`DetailProvider`、`SelectionSlotClicked` 三个只写不读的字段已删）。
2b. **已完成（相机）**：`War3Camera` 的 `Bounds`/`Margins` 进 `War3CameraState`（`[ComponentOf(typeof(War3SceneStateView))]`），`War3Camera` 只保留过渡/平滑推导。
2c. 相机剩余：`FieldOfView`/`NearZ`/`FarZ`/`Target`/`Position`/`_fieldTransitions` 与每帧姿态计算还在宿主里。
3. `War3Camera`：相机状态（target/距离/角度/边界）进 `War3CameraState`，`War3Camera` 只做 Godot 节点驱动与输入转发。
4. `MeleeHudController`：`Func`/`Action` 回调换成对系统的直接调用，类本身退化为轻转发或删除。
5. `MapSelectionScreen`、`Presentation.cs`、`Ui.cs` 按同法收。

验收同 §6：每切一刀 build 0 Error + BootyBay 冒烟，HUD/相机相关再看截图（`SmokeShot`）。

**建造链路（本轮顺带修）**

- `JassConstructionSystem` 落位失败补 `Hint` 回执；`War3GameScene.SendBuildQuery`/`War3SceneCommandSystem.SendBuildQuery` 发送前确认 `ProcessInnerSender` 与发送委托可用，避免"UI 等回执、包没发出去"的假死；冒烟侧对 3 秒无回执换点重试。祭坛卡死（工人停在待建）由此闭环。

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

- 通过标准同 `测试流程.md`：经济行金/木增长、农民 ≥ 6、祭坛/兵营 `在建=False`、英雄 `hpal` 出现且参战、步兵 ≥ 2、野怪被击杀；`grep -ciE "exception|unhandled"` 为 0。冒烟脚本在英雄到 2 级后 10 秒自动退出，`--run-seconds 600` 是兜底。

## 7. 边界

- 不改 `test/ET/Packages`（ET 框架原实现）与 `MemoryPack` 第三方包。
- 不改 FDF 引擎与新增插件（第三方打包管理）。
- 不改 JASS 镜像运行时与 `War3UnitMessages` 的 message 结构。
- `COrder` 家族（含嵌套 `PlayerHarvestOrder`、`PlayerRepairOrder`）与路径镜像按原布局保留。
