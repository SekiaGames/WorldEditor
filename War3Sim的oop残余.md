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

备份目录保存「尚未实体化」的 War3 逻辑快照，每轮同步一次，用于评估工作量：**363 个文件 / 61,892 行**（只收普通 class，enum 与 static class 不收），分组与逐文件行数见其 `README.md`。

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
- `JassGameNatives`：6 个 partial 文件 / 3,479 行仍是 `public sealed partial class`。已迁 40 个分片的行为到静态扩展系统（`JassPlayerResourceSystem`、`JassUnitRaceSystem`、`JassUnitMorphSystem`、`JassPermanentItemStatSystem`、`JassUnsummonSystem`、`JassPlayerScoreSystem`、`JassSoundPlaybackSystem`、`JassIllusionInventorySystem`、`JassPlayerNameSystem`、`JassRuntimeUtilsSystem`、`JassPermanentItemProgressSystem`、`JassAllianceControlSystem`、`JassHeroDeathFeedbackSystem`、`JassChatSystem`、`JassFoodEventSystem`、`JassInteractionContactSystem`、`JassHeroAwakeningSystem`、`JassOrderRequestSystem`、`JassPermanentItemWorldSystem`、`JassUnitEnumerationSystem`、`JassOrderFormSystem`、`JassOrderImmediateSystem`、`JassPermanentItemEffectSystem`、`JassEnvironmentQuerySystem`、`JassFoodSystem`、`JassHarvestMineTimingSystem`、`JassDestructableBlightSystem`）；嵌套 `HarvestTiming`/`HarvestMineTiming` 已提到顶层为 `JassHarvestTiming`/`HarvestMineTiming`；嵌套 `ItemUseRequest` 已提顶层；`JassUnitQuerySystem`、`JassItemUseRequestSystem`、`JassInventoryViewSystem`、`JassPermanentItemAttributeSystem`、`JassHeroExperienceSystem`、`JassObjectRuleSystem`、`JassPillageSystem`、`JassIdleWorkerSystem`、`JassMeleeSystem`、`JassTreeMemberSystem`、`JassTimerEventSystem`、`JassItemEntitySystem`、`JassOrderTargetSystem`、`JassOrderControlSystem`、`JassFourCc`、`JassTechSystem`、`JassSoundSystem`（全部声音/音乐 API，走 `self.AudioScene`）、`JassHeroStateSystem`（单位状态/类型、等级经验、三围、技能点、buff 计数与移除、技能等级）、`JassStockSystem`（商店库存/槽位/购买、需求判定，库存状态挪到 World 组件 `War3StockRuntimeState`）、`JassProductionSystem`（训练/研究/升级队列、复活英雄、建筑替换、拾取木材与采集派遣，melee 送装备计数挪到 `War3MeleeState.TwinkedHeroes`）（接管 `Get/SetPlayerTechLevel`、`RefreshUnitTech*`、`RefreshAbilityAvailability`、升级效果推导与单位类型替换）为近期新增（`JassItemEntitySystem` 接管物品实体增删与背包格子，`TryUseRuntimeItemAbility`/`UseScriptItemCarrier` 并入 `JassItemUseRequestSystem`，物品施法列表移到类内 `ActiveItemCasts` 字段；`JassOrderTargetSystem` 接管 `IssueOrder`/单位与点目标订单/`SubmitJassOrder`/`FindAbility`/`UnresolvedOrder`，`JassOrderControlSystem` 接管自动施法与取消建造的订单分发，`WorkerCanBuild` 因扩展方法调用提为 internal；`JassFourCc` 接管 `FourCC`/`ToFourCC`/`OrderId`/`ItemTypeId`/`Rgba`，`MeleeStatus` 提为顶层 `readonly struct`）；树的成员索引已挪到 World 侧组件 `War3TreeMemberState` + `WorldTreeMemberSystem`；melee 结算状态已挪到 World 组件 `War3MeleeState`，`JassMeleeSystem` 直接读写组件；`ClockScale`/`PillageResourceTenths` 作为跨分片状态改 internal 字段留在类内；`JassPermanentItemEffectSystem`/`JassInventoryViewSystem` 已接管物品效果与背包视图；嵌套 `ref struct JassOrderRequest` 已提到顶层，类内剩余调用点改 `this.Xxx(...)`，Hotfix/Model 外部调用点补 `using ET.OpenWC3.Game;`。迁移时踩到的两类硬阻塞已定位：① 实例事件：`ScriptChatMessage`/`PlayerFoodObserved` 已确认全工程零订阅者，直接删除事件并迁方法（剩余带事件的类需同样先查订阅者）；② 私有嵌套类型（`PermanentItemEffectResult`/`PermanentItemEffectContext`）已提为顶层 internal 类型，`SoundRef`/`PlayerHarvestOrder` 这类公共嵌套类型要按 `JassGameNatives.Xxx` 限定引用。③ private 成员从扩展方法不可达，用到就提 internal（`CreateItem`/`RemoveItem`/`SetScriptHeroLevel`/`FireHeroLevel`/`ChatPlayerColors` 已提）；④ 纯静态工具方法（`FourCC`/`Rgba`/`OrderId`）留在类的 `JassGameNatives.Codec.cs`，等整类实体化时再搬。下一步按分片从小到大推，事件类分片留到最后。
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
  --smoke --run-seconds 160 > /tmp/smoke.log 2>&1
grep -E "\[SMOKE\] 阶段|经济|状态|野怪" /tmp/smoke.log
```

- 通过标准同 `测试流程.md`：经济行金/木增长、农民 ≥ 6、祭坛/兵营 `在建=False`、英雄 `hpal` 出现且参战、步兵 ≥ 2、野怪被击杀；`grep -ciE "exception|unhandled"` 为 0。

## 7. 边界

- 不改 `test/ET/Packages`（ET 框架原实现）与 `MemoryPack` 第三方包。
- 不改 FDF 引擎与新增插件（第三方打包管理）。
- 不改 JASS 镜像运行时与 `War3UnitMessages` 的 message 结构。
