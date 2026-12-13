# War3Sim 的 OOP 残余（Launcher）

> 接手先读 **§9 工作交接**（当前指标、已交付提交、架构约束、待决项、每批固定操作）。

## 0. 每轮固定流程

1. 扫描候选（在 `Launcher/` 下执行）：

```bash
python3 - <<'PY'
import os,re
root='Packages/Model/Server/War3Sim/GameCore/L3_Simulation/Simulation/Configuration'
for f in sorted(os.listdir(root)):
    if not f.endswith('.cs'): continue
    s=open(os.path.join(root,f),encoding='utf-8').read()
    for m in re.finditer(r'class\s+(\w+)\b[^{]*\{',s):
        name=m.group(1); start=m.end(); depth=1; i=start
        while i<len(s) and depth:
            if s[i]=='{': depth+=1
            elif s[i]=='}': depth-=1
            i+=1
        body=s[start:i]
        fields=re.findall(r'^\s+(?!readonly)(?:float|int|bool|double|string|List<[^>]+>|Dictionary<[^>]+>|Vector\w*)\s+(_\w+)(?:\s*[=;])',body,re.M)
        if fields: print(f'{f}: {name}: '+', '.join(fields))
PY
```

2. 选类前先 `grep` 外部引用与 Tick 分派，确认状态是单实例还是可叠加。
3. 组件放 `Packages/Model/Server/War3Sim/Src/Units/Components/Unit*State.cs`；可叠加状态用 `Dictionary<Ability, ...>` 或 `HashSet<Ability>` 按 Buff/Ability 实例键控，单实例才用标量。
4. 系统放 `.../Simulation/Configuration/*System.cs`：把 `OnBuffAdd`/`OnBuffRemove`/`Refresh`/`Tick` 从类里搬进去，系统内统一 `Owner?.EcsUnit?.GetComponent<>() ?? AddComponent<>()`。
5. 类里只留只读构造值、名称/驱散开关、转发方法；构造参数改 `readonly`；`protected` 基类成员用 `internal` 包装。
6. 构建并只看汇总行：`dotnet build Launcher.csproj -v q 2>&1 | grep -E "error|Error\(s\)"`，必须是 `0 Error(s)`。
7. 提交两笔：Launcher 代码一笔；本文件一笔。
8. 每 10 轮刷新 `OOP备份`（命令见第 6 节）并跑一次 BootyBay 冒烟；其余 9 轮只保证构建 0 error。

### 已知坑

- `State` 是引用计数的：同一单位多个同类 Buff 实例时，每个实例的 `Add`/`Remove` 必须配对，否则状态清不干净；这类一律按实例键控，不要用单位级 bool。
- Buff 是 `internal` 时系统也要 `internal`，否则 `CS0051`；组件里若用 `Dictionary<internal 类型, ...>` 会报 `CS0052`，键统一用 `Ability`。
- 新建组件前先 `grep "class UnitXxxState"`，避免覆盖既有的同名状态组件。
- `AbilityDispatch` 里内联的 Tick 逻辑要整段搬进系统，保留原有 `return`/到期调用差异（如 LiquidFire 不在 Tick 末尾调 `TickExpiration`）。
- 构建验证不能只 `grep "error CS"`：`ET0111` 等分析器错误不带该前缀，统一看 `0 Error(s)`。
- 组件里的结构体副本要注意回写：从 `Dictionary.Value` 取出后改动，必须赋回；外部回调可能再次写入时，用 `ref` 参数把一次 Tick 内的修改集中在末尾 `Store`。

## 1. 判断标准

只按形状判断：

- **已 ECS**：`Entity`/`Component`（`[ComponentOf]`，挂在 `WorldEntity`/`Unit`/`Scene` 上）、`AEvent`/`EventSystem`、`enum`、`struct`（数据载体）、`static class` 扩展方法（行为）、`readonly` 数据常量（`[StaticField]`）。
- **OOP 残余**：普通 `class`，尤其是带继承链、用 `new` 构造、用字段保存状态、方法直接改自身状态的类型。
- War3 游戏逻辑最终必须 ECS 化或转插件；只有引擎/第三方边界、协议结构、原生内存布局镜像可以保留。

行为落在 `[EntitySystemOf]` 系统、`[Event]` 处理器或扩展方法；`Entity` 上只放字段。分析器强制：`ET0006`、`ET0007`/`ET0010`、`ET0011`、`ET0014`、`ET0024`、`ET0032`、`ET0204`（record 为 error）、`CCD001`（禁止声明 class）。

## 2. Launcher 现状

**仿真层**

- `WorldEntity`：41 个 `[ComponentOf(typeof(WorldEntity))]` 组件承接世界状态（事件订阅、特效池、采集认领、物品放置、午夜/时钟、目标/排斥/集结点成员、英雄选择序、掉落表、对话/定时文字/作弊/建筑掩码缓存、路径工作队列、`CLrPathingSys`/`CLrPathingAcc`、`PathingMap`、`Terrain`、`War3GameplayConfig`、脚本环境、金矿通道等）。
- `World.cs`：620 行，只剩组件转发属性与少量真逻辑入口（`AttachScene`、`Publish`、`BindCreatedUnit`、`NotifySpellManaPaid`、`PrimaryWorkersOf`/`TrackPrimaryWorkerSpawn`、`ApplyExternalUnitStates`）。分片行为在 `WorldSpatialSystem`、`WorldTargetingSystem`、`WorldRelationMemberSystem`、`WorldMechanismMemberSystem`、`WorldDamageMemberSystem`、`WorldRepulseCandidateSystem`、`WorldUnitLookupSystem`、`WorldUiMemberSystem`、`WorldHeroSelectionOrderSystem`、`WorldSpatialFlushSystem`、`WorldOrderTargetNotificationSystem`、`WorldRallySystem`、`WorldEntityAccessSystem`。
- `UnitLegacy`：组件容器 + 门面属性，状态在 `Src/Units/Components/` 的 211 个 `[ComponentOf(typeof(Unit))]` 组件里；`*Fallback` 双轨字段已清零；`UnitFactory.Create` 的 bind 钩子和 `World.BindCreatedUnit` 保证实体先于类型初始化存在。
- 能力：`AbilityAspect`（`[ChildOf(typeof(Unit))]`）是每个能力挂在自己单位下的实体，承接 `Level`/`SourceItem`/`Cooldown`/`CooldownRemaining`/`ManaCost`/`ScriptHideCount`/`CommandInstanceId`/`AttachmentVersion`/`LastTickStep`，以及光环的 `AuraRadius`/`AuraTargets`。`Ability` 仍是抽象 class，`AbilityContainer` 内部存 `List<EntityRef<AbilityAspect>>`，`AbilityAspect.Runtime` 直连对应 `Ability`，`Items` 返回按版本缓存的 `Ability[]` 投影；Aspect 销毁时清空 `Runtime`，避免实体池复用串引用。
- 技能模板化路线：可变状态进 `Unit*State` 组件（按 Buff/Ability 实例键控），生命周期/逐帧行为进 `*System`，`Runtime*Ability`/`Buff` 只留只读构造值、等级快照与转发。`Simulation/Configuration` 当前有 134 个 `*System.cs`。
- 已模板化的代表族：隐身/幽灵/无敌/虚无/蝗虫/魔法免疫、风步、放逐、嗜血、净化、沉默、灵魂燃烧、雷霆一击、霜冻新星、毒矛、冰箭/火箭、暗影突袭、燃灰、醉酒云雾、酸弹、诅咒、迷雾、咆哮、地震、精灵之火、法力耀斑、睡眠、汲取加成、物品范围、飓风、瘟疫、妖术、变形、液体火焰、诱捕、腐尸甲虫、末日、黑暗之箭、死亡腐朽、邪恶狂热、抓树、穿刺、腐蚀吐息、吃树、腐蚀之球、相位转移、凤凰火、物品回复、庇护、灵魂链、幻象、暴风雪 DoT、献祭、云雾、防御、尖刺外壳、法球伤害、枯萎生长、苦战、醉拳宗师、工程升级、永久献祭、怪物诱饵、宁静回复、龙卷风、定时生命、金矿采空、传送、季风汲取、暴风雪引导、通用引导、流星雨、野兽奔腾、镜像、法术书、口袋工厂、元素狂怒。
- 光环数值统一走 `GetLevelFloat`/`GetLevelInt` 快照，半径与目标掩码统一进 `AbilityAspect`，升级钩子由 `AbilityDispatchSystem` 分派。
- 生命周期、攻击、逐技能 Tick 已全部收进 `AbilityDispatch*` 类型分派，`OnTick` 虚方法与覆写表都已删除；`Buff` 到期与 `AuraBuff` 衰减也走系统回退。
- 配置：读表仍是 class（`War3ObjectData`/`War3TypeData` 家族），运行时数值已改为快照：`AbilityAspect.LevelNumbers` 存“字段 + 数据指针 → 当级数值”；`AbilityDataSystem.GetLevelFloat` 的读取顺序是运行时改数 → 等级快照 → 配置表。`RuntimeAbilityNumbers.Read*` 直读已按族开始改走 `GetLevelFloat/GetLevelInt` 快照（当前剩 525 处），按技能族逐个推进。
- 事件/容器：`EventContext` 只有字段 + `EventContextSystem`；`War3EventSubscriptions` 是 `WorldEntity` 组件；组件内只放 `List<EntityRef<T>>`，`World` 只存标量缓存。
- Jass 门面：服务端 3 个 partial / 260 行，行为在 68 个 `*System.cs`（9,388 行）。`JassGameNatives.cs`（55）只剩 4 个转发成员和资源扣减方法；`Harvest.cs`（141）只剩嵌套 `PlayerHarvestOrder`；`OrdersAndItems.cs`（64）只剩静态表。Share 侧 `JassGameNatives.Models.cs`（612）仍是外层普通 class 的 partial，计入残余。

**客户端**

- 场景：`War3GameScene` 的 36 个 partial 共 8,230 行；核心 `Lifecycle` 只保留 `ClientScene`、`_stateView` 与 `_back` 等生命周期胶水，游戏状态都在 `War3SceneStateView`（`Entity`）及其系统里；`[ComponentOf(typeof(Scene))]` 组件 132 个。
- 单位：`Unit`（视图）与 `EcsUnit`（镜像实体）都是 `Entity`；`UnitVisualComponent`/`UnitAnimationComponent`/`UnitShadowComponent` 按职责拆组件。
- 相机/HUD/输入/地面物品/浮动文字/特效/建筑放置/拖拽预览：均已实体化为 `Entity` + 组件 + 系统。`War3Camera` 的平移/插入键/朝向/软跟随状态进 `War3CameraState`；`War3CommandInteractionComponent` 的待选命令、物品槽、自动施法点击时间进 `War3CommandInteractionState`；相机/音频状态上报计时进 `War3SceneSettingsComponent`。
- UI：`GameHudScreen`、`*Frame` 等仍是 `Control` 子类，按 Godot 节点生命周期保留；HUD 菜单、脚本面板、帧状态、相机状态已进 Scene 组件，`TopBarFrame` 的 FPS/时钟计数器进 `War3HudFrameState`，`MinimapFrame` 的视口/单位/雾/标记/滤镜/拖拽状态进 `War3MinimapState`，`UnitInfoPanelFrame` 的显示标志/面板位置/buff 缓存进 `War3UnitInfoPanelState`。
- `War3GameScene.Smoke.cs`（1,062 行）是测试驱动胶水，不是游戏规则，等冒烟脚本独立后再收。

**规约**

- 不写注释；名字表达功能。
- 不用 `record`、不用 static 辅助类（用扩展方法/静态系统）、不用 `[EnableAccessEntiyChild]`/`[AllowEntityMember]` 绕过分析器。
- 每次改动：`dotnet build Launcher.csproj` 0 Error → 检查点轮次按 `测试流程.md` 冒烟。

## 3. 剩余 OOP 规模

`OOP备份/` 保存尚未实体化的 War3 逻辑当前快照（只收普通 class，不收 enum/static class/struct/Entity）。同步数据见其 `README.md`：**351 个文件 / 43,698 行**（Round 378）。

| 区域 | 文件 | 行数 |
| --- | ---: | ---: |
| 运行时技能装配（Simulation/Configuration） | 187 | 16,070 |
| 视图层（ModelView/Client/GameView） | 54 | 13,348 |
| 路径镜像（Src/Core/Pathing） | 35 | 7,652 |
| Jass 门面（JassEconomy） | 3 | 809 |
| 技能与 Buff（Src/Skills） | 26 | 1,368 |
| 能力（Src/Abilities） | 18 | 1,937 |
| 单位（UnitLegacy 分片） | 11 | 730 |
| 资源（Src/Resources） | 2 | 659 |
| 世界门面（World.cs） | 1 | 620 |
| 订单族（Src/Orders） | 9 | 500 |
| 其它 | 5 | 211 |

最大文件：`GameHudScreen.cs` 1,228、`MovementExecution.cs` 1,214、`CProximityMap.cs` 1,142、`War3GameScene.Smoke.cs` 1,062、`War3Camera.cs` 1,004、`Presentation.cs` 970。

### 下一步候补

- 已删除无外部引用的死代码 `ThunderBolt`/`ThunderClap`/`SlowBuff`（`OOP备份` 文件数 361→358）。
- 字段级扫描已基本清零：`Src` 只剩 2 个命中，1 个是 `War3ResourceManager._disposed`（IDisposable 边界，保留），1 个是 `RuntimeConfigCache` 内嵌 `Tokens.Enumerator` 的游标（struct 误报）。`ModelView` 只剩控件设置与 Godot 节点引用（见第 5 节）。
- P3 值域层面的第一步已完成：`CPriorityQSlim` 已是 struct；`PointAttackExecution` 的运行时状态进 `UnitPointAttackState`；`MovementRequest`/`CPathingFootprint`/`CProximityMap`/`CLrPath`/`CLrPathingSys`/`CLrPathingAcc`/`CPrCluster` 的散落簿记已收拢为内部数据载体结构；`COrder`/`CastOrder` 的订单载荷、`Ability` 的挂载前状态也收拢为结构。
- 剩余是结构性 OOP，不再是字段级：路径引擎的 `MovementGroup`/`CPrCluster`/`CLrPath`/`MovementRequest` 已全部退化为句柄 struct，订单族仍是带虚方法的类，视图 `*Frame` 与 `War3GameScene` 生命周期分片仍在。下一步把这些行为按系统拆分或随 P3 引擎重写整体替换。
- P4 剩余同样是结构性的：`Ability` 基类约 460 行、`Runtime*Ability`/`Buff` 的 `PrepareAttack`/`OnEffect`/`ModifyIncomingDamage` 行为链，按族收进系统；`RuntimeAbilityFactory`/`RuntimeAbilityConstructorTable` 随模板化收缩。
- 注意：类内状态搬进组件/结构后，类本身会多出转发属性与结构声明，`OOP备份` 行数可能上升；判断进度看「类内散落可变字段」、组件/系统数量与冒烟结果，不只看行数。


**P3 组存储回收（已完成）**

`MovementGroupStorage` 已按 `Core/CoroutineLock` 的队列节点模式回收：`MovementGroupRegistry`（`Scene` 组件）按组 Id 懒建子实体，`COrder` 持有组 Id 时 `Retain`、离开当前/队列时 `Release`，计数归零即 `Dispose` 并由 `Destroy` 系统清空字段。`CPrCluster.GroupRegistry` 已删除，`GroupById` 直接查注册表。当前不再有"每条编队命令一个常驻实体"的增长。请求存储同样改走 `MovementRequestRegistry`（懒建 + `Dispose` 回收），手写池已删除。`War3IndependentRequestHost` 的既有泄漏也已修复：宿主销毁时一并释放其路由实体与节点 `CPrClusterStorage`/`CPrClusterState`，退役列表同样处理；探针显示路由数与宿主数同步（6–13 波动，不再单调增长）。

## 4. 长期路线

**P3 门面收缩**

- 路径引擎的形状改造从纯算法容器开始：`CPriorityQSlim` 已是 struct；`MovementGroup`/`CPrCluster` 已改为“Id + `EntityRef<XxxStorage>`”的无状态句柄 struct，数据全部落在各自 Storage；下一步把 `PointAttackExecution` 的运行时状态划归 Entity/组件，再进入 P4 的能力数值快照。

- `World`、`JassGameNatives` 已完成门面收缩，后续只做收尾。
- 路径镜像：`CPathingFootprint` 已无 `CAgentWar3` 继承；`CTask`、`CAbility`、`CUnit`、`COrder` 已依次脱基类并内联代理字段，`CAgentWar3` 空壳已删除，当前工程没有 `CAgentWar3` 类型。
- 订单族：`COrderPoint2` 已并入 `COrderPoint`；`MovementExecution` 改为组合；`COrderTarget` 改为持有 `COrderPoint PointData` 视图，行为方法迁到 `COrderTargetSystem`。
- 这两项是 `Src/Core/Pathing` 12,651 行和 `MovementExecution` 的前置条件。

**P4 Ability/Buff**

- 虚钩子已收口到 `AbilityDispatch`/`AbilityDispatchSystem`，`OnTick` 虚方法与 `AbilityTickOverrideTable` 已删除。
- 周期/引导/光环类 Tick 已按族分派：`PeriodicDamageBuffSystem`、`BuffExpirySystem`、`ChannelAbilitySystem`、`PlagueAuraSystem`、`ImmolationSystem`、`CloudOfFogSystem`、`WhirlWindCasterBuffSystem`、`AutonomousAbilitySystem`、`LocustSwarmAgentSystem`、`AlternateFormSystem`、`ShadowMeldSystem`。
- 容器与回指：`AbilityContainer` 内部已是 `List<EntityRef<AbilityAspect>>`，`AbilityAspect.Runtime` 直连 `Ability`，不再有 `Id → Ability` 注册表，`Items` 用版本缓存投影维持现有 API。
- 后续按技能族继续模板化：状态进 `Unit*State`、行为进系统、类只剩类型标识与只读快照；注册表随模板化逐族收缩。
- 约 860 处 `RuntimeAbilityNumbers.Read*` 直读按技能族改为快照读取。

**P5 视图**

- 场景状态、HUD 菜单/脚本面板/帧状态、相机状态、地图选择已组件化。
- `TopBarFrame`/`MinimapFrame`/`UnitInfoPanelFrame` 的实例状态已分别进 `War3HudFrameState`/`War3MinimapState`/`War3UnitInfoPanelState`。剩余 `AboutDialogFrame` 的设置为控件状态，随 FDF 插件整体搬出游戏程序集；`GameHudScreen` 的控件缓存属于渲染层，不组件化。
- `SelectionGroupFrame` 的高亮槽、`QueueIconRowFrame` 的建造标志、`IdlePeonFrame` 的轮换索引/点击时间/缓存数已进 `War3SelectionGroupState`/`War3QueueIconState`/`War3IdlePeonState`（`[ComponentOf(typeof(Scene))]`）。
- `War3GameScene` 的 `Lifecycle`/`Players` 分片属场景生命周期胶水，最后收。


### P5 第一批（可执行方案）

按"状态进 `[ComponentOf(typeof(Scene))]` 组件、行为进系统、`Control` 只留节点接线"的顺序，先做两个文件：

1. `UI/AllianceDialogFrame.cs`（已完成）：`_open`/`_victoryState`/`_snapshot` 与 12 个槽位的 `AllyState/VisionState/UnitsState/GoldPending/LumberPending/Enabled/Original` 已迁入 `War3AllianceDialogState`（`Scene` 组件，`Slots` 固定 12 槽），`Control` 只留控件树、布局常量、生命周期与转发；`IsOpen => State.Open`。类行数 493→496（`ref` 槽位访问器与 `State` 转发带来的少量行），该类仍是 `Control` 子类不会消失，收益是"散落可变字段归零 + 状态可被系统读写"。
2. `UI/ChatFrame.cs`（已完成）：`_inputActive`/`_alliesOnly`/`_createdRows` 迁入 `War3ChatFrameState`（`Scene` 组件），`GameHudScreen` 构造时传入；类只留控件与转发。
3. `Camera/War3Camera.cs`（已完成）：全部行为（构造期 `SnapToPreset`、控制器/平移/缩放/字段过渡/姿态/震动、逐帧 `Update`）已外迁到 `War3CameraSystem`，类 **1,003→453 行**，只剩字段、属性与 Godot 节点桥接；构造改为 `War3CameraSystem.Create(...)`，避免类→系统的回边（`CCD001`）。

验收同前：`dotnet build` 0 Error + BootyBay 冒烟（`EXIT=0`、`冒烟结束`×2、异常 0），并确认 `OOP备份` 中对应文件行数下降。

## 5. 保留项

| 项 | 依据 | 归属 |
| --- | --- | --- |
| MemoryPack 消息 DTO（`War3AbilityCooldownInfo` 等） | 协议结构 | Share 协议层 |
| `War3ArchiveLease`、`War3ResourceManager`、`MpqArchive` | MPQ/文件 IO 与租约，`IDisposable` 跟引擎走，不含战斗/经济规则 | 资源层，可整包转插件 |
| `BTInput`/`BTOutput` | 行为树编辑器特性类型，不进运行时 | Editor |
| NativeMirror 的 `struct` | 带原生偏移的布局镜像 | 数据镜像 |
| `COrder` 家族（含嵌套 `PlayerHarvestOrder`、`PlayerRepairOrder`） | 原生订单布局 | 数据镜像，待 P3 重写 |
| Godot `Control`/`Node` 子类（`GameHudScreen`、`*Frame`） | 节点生命周期由引擎驱动 | 视图层，随 FDF 插件迁出 |
| `War3GameScene.Smoke.cs` | 冒烟测试驱动，不是游戏规则 | 测试胶水 |
| `Ability` 的 `_rawcode`/`_levelFallback` 等 | 能力挂到 `AbilityAspect` 之前必须可读的身份/等级回退值 | 能力装配边界 |
| `CPriorityQSlim`、`CProximityMap`、`CPathingFootprint` 的 freelist/jobId/reach cache | 路径引擎内部算法容器与惰性缓存，不承载单位/世界规则 | P3 引擎重写时整体替换 |
| `*Frame` 的字体缩放/标题文本/打开标志 | 纯控件设置，随 FDF 插件迁出 | 视图层 |

## 6. 验收

- `dotnet build Launcher.csproj` 0 Error（分析器全开；`-p:RunAnalyzers=false` 只用于诊断）。
- 冒烟固定 BootyBay：

```bash
cd /Volumes/Data/Work/WorldEditor/Launcher
pkill -f "smoke --run-seconds"
/Applications/Godot_mono.app/Contents/MacOS/Godot --path . -- \
  --play '(2)BootyBay.gmap' --race 1 --players 1 --time 2 \
  --smoke --run-seconds 600 > /tmp/smoke.log 2>&1
grep -E "\[SMOKE\] 阶段|经济|状态|野怪" /tmp/smoke.log
```

- 通过标准同 `测试流程.md`：金/木增长、农民 = 8、祭坛/兵营 `在建=False`、英雄 `hpal` 出现且参战、步兵/火枪手齐、野怪被击杀、掉落入包；`grep -ciE "exception|unhandled"` 为 0。

## 7. 边界

- 不改 `test/ET/Packages` 与 `MemoryPack` 第三方包。
- 不改 FDF 引擎与新增插件（第三方打包管理）。
- 不改 JASS 镜像运行时与 `War3UnitMessages` 的 message 结构。
- `COrder` 家族与路径镜像按原布局保留，直到 P3 的脱镜像/订单重写落地。

## 8. CLrPath 收口方案（可执行三步）

CLrPath 的状态已经在 `UnitPathState`/`PathCursorState` 组件里，剩下的是算法本体。它不适合继续按方法批量外迁，按下面三步做，每步都保持现有 API 与行为：

1. **抽纯函数系统**：新建 `CLrPathRoutingSystem`（静态、无字段），把 `RunCoarseSearch`、`RefineSegment`、`TryAheadCoarse`、`ArcLengthScanFine`、`SamePathingCell` 这些不依赖创建句柄的算法搬过去，参数显式传 `ref PathCursorState cursor` + 输入值，返回值保持现有枚举/结构。`CLrPath` 只留转发。
2. **收句柄**：把 `Coarse`/`Fine`/`MapRef`/`PathingWorkOwner` 等构造期句柄从 `CLrPath` 字段收敛成 `PathCursorState` 内的一个 `PathEngineHandles` 结构，`CLrPath` 只剩 `ref Cursor` 访问器与外部步进入口。
3. **替换入口**：`UpdateCore`/`AdvanceNormalContact` 逐步改为调用 1 中的系统；`CLrPath` 只剩**句柄 + 转发**后去掉 `[EnableClass]`，退化为持 `EntityRef<UnitPathState>` 的 struct（已完成）。

验收：每步 `dotnet build` 0 Error + BootyBay 冒烟（`EXIT=0`、`冒烟结束`×2、异常 0）；第 3 步完成后 `OOP备份` 中 `CLrPath.cs` 条目删除。

### 8.1 第③步（删类）的落地方式

`CLrPath` 已退化为 `readonly struct` 句柄（`CLrPathHandle.cs`），只持 `EntityRef<UnitPathState>`，所有游标读写走 `ref PathState.Cursor`；`CLrPath.cs` 条目已从 `OOP备份` 删除。

落地关键点：

- **绑定提前**：单位建立 ECS 单位时即 `BindPath(UnitPathState)` 并初始化 `Cursor`（`PathCursorState.CreateDefault`）；`MovementExecution.AcquireInitialCursor` 改为按单位状态重新初始化游标，不再有“未绑定暂存态”。
- **逐游标杂项归位**：`LocalCollisionBlocker`/`FinePathHasConnectors`/`LastNativeEarlyReturnWithoutWaypointWrite`/`LocalCollisionCheckSerial`/`LastLocalCheckClean`/`QueryCacheVersion` 进 `UnitPathState`。
- **空游标语义**：`CLrPath` 重载 `==`/`!=`，`PathState == null` 即“无游标”；`MovementExecution._cursor` 用 `default` 表示未建路径，`DebugCursor` 返回 `CLrPath?`，读取方一律先判空。
- **删除死路径**：`_recycledCursor`/`SetRecycledCursor`/`CursorIdentity`/`unit.Path` 无调用方，已移除。

## 9. 工作交接（Round 378）

### 9.1 当前指标（复算方式附后）

| 项 | 当前值 |
| --- | --- |
| `OOP备份` | **351 个普通类文件 / 43,698 行**（Round 378，普通类 543 个，119 个文件含多类） |
| 视图层 `ModelView/Client/GameView` | 54 个 / 13,348 行 |
| 运行时技能装配 `Simulation/Configuration` | 187 个 / 15,915 行 |
| 路径镜像 `Src/Core/Pathing` | 35 个 / 7,652 行 |
| `RuntimeAbilityNumbers.Read*` 直读 | **525 处** |

```bash
# 直读计数
grep -rn "RuntimeAbilityNumbers.Read" --include=*.cs Launcher/Packages/Model/Server/War3Sim | wc -l
# 快照数字（README 由同步脚本生成，见 9.6）
head -8 OOP备份/README.md
```

### 9.2 已交付（按类别，提交号均为 Launcher 仓库）

**P3 路径引擎句柄化（4 个普通类已删除）**

- `MovementGroup` → `{GroupId, EntityRef<MovementGroupStorage>, Members}` 句柄 struct（`d1921a0e`）
- `CPrCluster` → `{ClusterId, EntityRef<CPrClusterStorage>}`，链/计数/池/标志全部进 Storage（`fb576944`）
  - 补充修正：struct 化后 `ReferenceEquals` 恒假，组身份比较统一改 `ClusterId`（`4d4e1408`）
- `CLrPath` → 只持 `EntityRef<UnitPathState>`，绑定提前到单位建 ECS 时（`19e9585b`、`2df8813d`）
- `MovementRequest` → 只持 `EntityRef<MovementRequestStorage>`，`_route` 用 `ref` 访问器保留原写法（`22960b72`）

**P3 实体生命周期（按 `Core/CoroutineLock` 的队列节点模式）**

- 组存储：`MovementGroupRegistry` + 订单 `Retain/Release`，计数归零 `Dispose`（`162f86be`）
- 请求存储：`MovementRequestRegistry` 懒建 + `Dispose`，删除手写池（`397b101b`）
- 独立请求宿主：销毁时一并释放路由与节点 `CPrClusterStorage`/`CPrClusterState`（`40474f26`）

**P4 能力数值快照（855 → 525，共 8 批）**

`b2cc9d7f`(3) → `1706d4e3`(36) → `bd538235`(50) → `d440ca28`(44) → `71de9943`(43) → `bcae625e`(38) → `2a9ca742`(55) → `0c0afc17`(61)

**P5 视图层（3 个文件）**

- `AllianceDialogFrame` 槽位/开合态 → `War3AllianceDialogState`（`6dd21432`）
- `War3Camera` 全量行为 → `War3CameraSystem`，类 1,003→453 行（`c73b75b9`、`c548c8de`）
- `ChatFrame` 输入态/阵营态/行计数 → `War3ChatFrameState`（`0c5cfdd0`）

### 9.3 现行架构约定（新人必须遵守，否则会踩同一批坑）

1. **句柄 struct 模式**：普通类要消失时，改为 `readonly struct` 只持 `Id + EntityRef<Storage>`，数据放 `[ChildOf(typeof(Scene))] XxxStorage`；所有属性转发到 Storage；重载 `==`/`!=` 把 `Storage == null` 视为空；`Equals/GetHashCode` 用 Id。
2. **`CCD001` 是类型级环检测**（`Packages/Analyzer/ClassCircularDependencyAnalyzer.cs`）：A 类型调 B、B 又调 A 就报错。因此：
   - 普通类可以把行为整体搬进系统，**前提是类不再调用系统**（`War3Camera` 用 `War3CameraSystem.Create(...)` 绕开构造期调用）。
   - **Godot 节点类（`War3GameScene` 的 36 个 partial、`*Frame`、`GameHudScreen`）不能这么做**：节点必须调用自己的行为。这类只做"状态进组件"，行为留在节点。
3. **实体池复用要清字段**：可回收的 Storage 实现 `IDestroy` + `Destroy` 系统逐字段清空（`MovementGroupStorage`、`MovementRequestStorage`、`CPrClusterStorage` 已做）。
4. **`ReferenceEquals` 不可用于 struct**：会装箱后恒假。身份比较一律用 Id。
5. **不并发跑冒烟**：同一时间只跑一个 BootyBay；结束前不要 `pkill -f "smoke --run-seconds"`（会误杀正在跑的实例，导致假异常）。
6. **P4 改造必须带双读对照**：临时在 `AbilityDataSystem.GetLevelFloat/GetLevelInt` 挂新旧对读探针，冒烟确认 `[NUMPROBE] compared≥7000` 且 `NUMDIFF=0`，再删探针重跑正式冒烟。

### 9.4 未完成与优先级

| 优先级 | 工作 | 体量 | 位置 |
| --- | --- | --- | --- |
| 1 | P4 剩余数值直读 → `GetLevelFloat/GetLevelInt` | 525 处 | `GameCore/L3_Simulation/Simulation/Configuration/*.cs` |
| 2 | P5 状态组件化（方案 A） | 视图层 54 / 13,348 行 | `ModelView/Client/GameView/**` |
| 3 | `MovementExecution`（1,210 行）/ `CProximityMap`（1,142 行）继续瘦身 | 路径镜像 | `Src/Core/Pathing/**` |
| 4 | `War3ObjectData`（955 行）读表类族 | 配置 | `Model/Share/War3Sim/.../Configuration` |

### 9.5 待决项（需要决策后才有意义）

P5 的 Godot 节点类只能二选一：

- **A（当前默认，已在执行）**：行为留在节点，可变态搬进 `Scene` 组件。已做 `AllianceDialog`/`ChatFrame`，收益是状态可被系统读写，行数下降慢。
- **B**：把节点也变成纯转发，Godot 引用与行为整体搬进视图实体/系统。等于重写视图层（`War3GameScene` 36 个 partial、`GameHudScreen`、全部 `*Frame`），需要单独立项与独立验收。

未收到改为 B 的指示前，按 A 继续。

### 9.6 每批固定操作（可直接照抄）

```bash
# 1) 构建
cd /Volumes/Data/Work/WorldEditor/Launcher
dotnet build Launcher.csproj -v q 2>&1 | grep -E "error|Error\(s\)"   # 必须 0 Error(s)

# 2) 冒烟（同一时间只跑一个）
/Applications/Godot_mono.app/Contents/MacOS/Godot --path . -- \
  --play '(2)BootyBay.gmap' --race 1 --players 1 --time 2 --smoke --run-seconds 600 \
  > /tmp/smoke_xxx.log 2>&1
echo "EXIT=$?"
grep -c 冒烟结束 /tmp/smoke_xxx.log          # 期望 2
grep -ciE "exception|unhandled" /tmp/smoke_xxx.log   # 期望 0
grep -ciE "NullReference" /tmp/smoke_xxx.log         # 期望 0
grep -E "\[SMOKE\] (经济|状态)" /tmp/smoke_xxx.log | tail -2   # 金木/建筑/部队/英雄

# 3) 同步 OOP备份（Round 号 +1，只刷新清单内已有文件）
#    清单见 OOP备份/README.md；同步脚本会重算每个条目行数、各分区汇总、"最大 12 个文件"
python3 - <<'PY'
import os, shutil, re, io
root='OOP备份'; launcher='Launcher'; sizes={}
for dp,_,fs in os.walk(root):
    for n in fs:
        if not n.endswith('.cs'): continue
        src=os.path.join(dp,n); rel=os.path.relpath(src,root); dst=os.path.join(launcher,rel)
        if not os.path.exists(dst): continue
        shutil.copyfile(dst,src); sizes[rel]=sum(1 for _ in open(src,encoding='utf-8'))
files=len(sizes); total=sum(sizes.values())
# 普通类个数 / 多类文件数
classes=0; multi=0
for rel in sizes:
    txt=io.open(os.path.join(root,rel),encoding='utf-8',errors='replace').read()
    c=len(re.findall(r'(?m)^\s*(?:public |internal |private |sealed |abstract |partial )*class \w+',txt))
    classes+=c
    if c>1: multi+=1
readme=os.path.join(root,'README.md'); lines=io.open(readme,encoding='utf-8').read().split('\n')
out=[]; si=None; cnt=0; sm=0; pat=re.compile(r'^- `([^`]+)` — (\d+) 行$')
for line in lines:
    m=pat.match(line)
    if m:
        rel=m.group(1)
        if rel in sizes: line=f'- `{rel}` — {sizes[rel]} 行'; cnt+=1; sm+=sizes[rel]
        if rel in sizes: out.append(line)
        continue
    if line.startswith('### ') or line.startswith('## '):
        if si is not None and cnt: out[si]=re.sub(r'（\d+ 个，[\d,]+ 行）', f'（{cnt} 个，{sm:,} 行）', out[si])
        si=len(out); cnt=0; sm=0
    out.append(line)
if si is not None and cnt: out[si]=re.sub(r'（\d+ 个，[\d,]+ 行）', f'（{cnt} 个，{sm:,} 行）', out[si])
text='\n'.join(out)
text=re.sub(r'文件 \d+ 个、总行数 [\d,]+ 行', f'文件 {files} 个、总行数 {total:,} 行', text)
text=re.sub(r'（Round \d+）', '（Round NNN）', text)
text=re.sub(r'其中普通类 \d+ 个（\d+ 个文件含多个类）', f'其中普通类 {classes} 个（{multi} 个文件含多个类）', text)
top=sorted(sizes.items(), key=lambda kv:(-kv[1],kv[0]))[:12]
block='\n'.join(f'- `{p}` — {n:,} 行' for p,n in top)
text=re.sub(r'(## 最大的 12 个文件\n\n)(?:- `[^\n]*\n)+', r'\1'+block+'\n', text)
io.open(readme,'w',encoding='utf-8').write(text)
print('files',files,'lines',total,'classes',classes,'multi',multi)
PY

# 4) 两笔提交：Launcher 代码一笔；根仓库（OOP备份 + 本文件）一笔
```

### 9.7 已知遗留（接手时不要当成新坑）

- `War3Camera.cs` 主体已迁出，但类里仍有 11 个 `_` 字段（`_view`/`_camState`/`_modelCamera`/`_cinematicRoot`/`_terrainHeight` 等结构性引用），属性转发仍在；如需进一步瘦身，把这 11 个字段搬进 `War3CameraState`。
- `MovementGroupStorage` 在组命令结束时会 `Dispose` 并由 ET 实体池复用，**不要**再给它加"按 active 状态推断回收"的逻辑（会与订单 `Retain/Release` 冲突）。
- `OOP备份/README.md` 的分区清单里仍可能残留已删除文件的条目：同步脚本现在会丢弃"源文件不存在"的条目，跑一次即可清理。
- `War3GameScene.Smoke.cs`（1,062 行）是冒烟驱动胶水，按文档 §5 属保留项，不做组件化。
