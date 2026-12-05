# 项目长期约定

## 协作方式（用户明确要求，务必遵守）

- Agent用人类语言回复客户，不要机械套话。
- 用可验证的数据定位问题（读文件、加日志、跑工具），不要靠猜。
- 不记录历史变更，不记录坑，不做回退兼容。
- 不在代码中写注释，方法/变量名要能直接表现功能特征。
    新增/改写代码不写注释，原样复制保留客户端内容。
- 执行代码修改前先汇报本轮修改的任务目标，阶段性进展（阶段1/2/3...）。

## 参考资源

- 客户端侧-用于作为权威参考：/test/Open-Warcraft3
    主要目的是通过挖掘客户端源码，更好的在Extract工程转换Godot资源，更好的在Wiki工程用Godot版资源还原效果。
    如果效果不对，就需要深挖本工程的数据加载，Extract工程从数据层面和本工程对齐。
- ET框架，使用Unity做的ECS网络游戏框架实现：/test/ET
- SekiaWorld，基于ET框架的Godot实现：/test/SekiaWorld
- test目录：用于存放参考项目或临时资源

## 项目目标

- 制作一款基于Godot的War3编辑器Editor和启动器Launcher
- 每个项目都有独立的Git管理
- Extract工程：将暴雪资源解压为Godot资源，直接写入Editor/extract目录
    1. 尽可能的将资源拆的细碎，便于灵活组装。
    2. 导出内容：shader、glb模型、.tscn、贴图、材质、动画、动画库、状态机、粒子特效
    3. 暂时代管生成.gmap地图文件的任务，文件中也需要将暴雪资源转换为Godot资源。
    4. 仅保留对战资源：不导出主菜单/战役 Glue、加载屏战役背景、战役专用单位与过场装饰物、战役对话、WorldEditUI、非对战音乐、菜单/BNet 音效与未使用字体。
- Editor工程：是地图编辑器，依赖于Editor/extract目录
    可以打开.gmap文件进行编辑、保存
    保存.gmap时只写地图数据；资源包 extract.pck 由 extract.command 输出到 test/map_gmap，与 gmap 放在一起交给 Launcher。
    单位/可破坏物/技能/效果编辑界面能提供文本形式资源预览的功能。
- Launcher工程：是Godot启动器，是客户端侧的”Godot+对战“删减版。
    1. 加载.gmap地图文件运行游戏。
    gmap 文件只含地图数据；加载界面、游戏界面的资源在同目录的 extract.pck（缺省 test/map_gmap/extract.pck），Launcher 加载 gmap 时一并挂载。
    首屏（选择地图）资源在 Launcher/res（res://res），只含海面、天空与首屏 UI。
    gmap地图文件有问题时需要修改Extract工程，重新导出资源后由Editor重新保存gmap。
    2. 与客户端侧的配合
    逻辑应与客户端侧趋同，尽量用一样的文件名、类名、方法名、逻辑，仅在”Godot+对战“相关表现出差异。
        加载流程，既先做什么后做什么应一致。
        UI、动作、特效、相机参数等画面表现应与客户端侧一致。
        对战逻辑与客户端侧表现一致，不接入电脑玩家只支持纯手动操作。
    3. 每次提交前都要先检查改动内容是否否和工程的定义、参照客户端侧没有原创内容、文件与客户端侧一一对应。
    4. 注意，客户端侧同路径存在同名代码文件时，要根据代码与客户端侧内容对比写首行注释：
            //重构情况：原样复制
            //重构情况：同名同路径修改
    5. Bug修复相关
        先定位Bug，找到与客户端直接的实现差异，向客户端靠齐。
        与美术资源相关的问题要先修改Extract工程代码重新导出。
    6. 功能测试
        增加测试用途的gmap和秘籍
    7. 一阶段重构目标(已完成)：Godot层只负责渲染表现，Sim层负责逻辑。
        Godot层：渲染数据（包括UI）、Godot对象 → GameCore
    8. 二阶段重构目标：对Launcher进行ECS改造，参考ET框架和SekiaWorld   
        状态同步
        表格数据直接读C#
        Godot原生UI

## 执行脚本
    extract.command 用于生成Editor/extract资源与test/map_gmap/extract.pck资源包
    RunEditor.command 运行Editor
    RunLauncher.command 运行Launcher

## Launcher的ECS构架
- 基本特色
    客户端代码固定ClientServer模式，玩家可以本地单机、好友联机(房主扮演服务端)、云服务器联机
    仅TCP、无Router、状态同步、仅Gate、无ActorLocation、无Bson/数据库
    不用分布式的方式做分线功能(cn.etetet.mapmanager)，可以用多纤程的方式做。
- 联机方式 - 邀请制（未实现）
    玩家A在本地创建一个房间，生成房间邀请码，好友通过邀请码进入房间。
    无账号登录流程。
- 云服务器模式（未实现）
    可能需要一个第三方的工具来帮助玩家之间联机、执行云端的Launcher开房间。
- 包引用机制
    Packages目录下根据功能划分了很多包，参考ET的包管理机制设计。
    Packages/package.json描述所有包之间的引用关系。
- 表格导出和加载机制（下一阶段目标）
    表格的字段定义和数据都在gmap文件里，由Editor维护字段
- 寻路
- 日志
- 已移除ET的DOTNET分支：Launcher统一客户端语义（帧定时器0ms、无.NET日志插值重载）
    云端/Headless 需固定tick或限帧，避免0ms帧定时器随无限帧率空转
- 项目中实际有业务意义的宏：DEBUG
- 删除了很多ET-Unity的编辑器扩展，比如行为树的编辑器，需要另外实现。
- 删除了Sim的诊断构建中的逐单位详细日志
- 删掉OPENWC3_RUNTIME_DIAGNOSTICS，很多方法带该宏调试编译，用于现场排障/压力分析。

- 目标：做UI类组件
    UI和UIComponent，个别UI界面的数据和逻辑
    UILayer UI的挂点
    UIType 每个UI的身份标记
    UIGlobalComponent 管理UI
    UIEvent UI事件

    加载界面-游戏界面的UI-所有UI界面先下沉到模块
    Fdf相关机制迁移到View层

- Extract不再出extract.pck，直接将资源导入到Editor目录；资源包由 Editor 的 extract 预设导出到 test/map_gmap。
    删除Extract的调试代码

- 逻辑怎么迁移到gmap
    无代码方式，节点化

- 声音编辑器 剔除
  改成在对应单位、技能等出直接听声音（待实现）

- 这台Mac上存在多个.Net版本可能干预打包，或许可以考虑统一升级到.Net11

- FDF（Frame Definition File）是暴雪的声明式 UI 模板格式（布局/命中运行时内核）
- Module - GameHud - 主界面UI和交互系统

- 坏帧-启动游戏和加载完进游戏可能有坏帧

- 从单例的角度 单例更容易替代。或者UI这种非ECS驱动的模块。
    - 寻路
    - 一直做纯客户端侧逻辑，等全部打通再分离C/S

- 删除ET中的旧Config体系。

- 通过Server侧读Sim的计算结果-转发给Client的方式模拟
    不改变计算方式

- 用目标模式

## Launcher的 ET/ECS/状态同步 过渡方案

- 终态：Sim 只在 Server 侧运行（唯一权威计算），Client 只做输入上行与表现。输入走 C2M，状态走 M2C 快照；单机、好友联机、云服三种模式共用同一套协议，只是 Fiber 部署方式不同。
- 过渡期不搬 Sim：Sim 仍留在客户端进程里单机跑，Server 侧只"读"它的计算结果写成 ET 组件，再由状态同步发给 Client。不改变任何计算方式，也不提前把 SimWorld 挪进 Server Fiber。
- 按数据域一块一块搬，一次只搬一块（生命/魔法 → 生产队列 → 技能冷却 → Buff → 命令卡 → 玩家资源 …），每块固定三步：
    1. Server 采集：读 Sim 状态写入 ET 组件（Packages/War3Unit 下的 War3Unit*Component），Server/Client 各持一份镜像 Unit。
    2. 快照转发：Server 每 50ms 把被跟踪单位的组件打包成 M2C_War3UnitSnapshot，Client 侧 Handler 写回同名组件。
    3. 表现改读：GameCore 优先读 ET 组件，读不到才回退 Sim，两边都没有才算空。
- 一块数据域"搬完"的判定：该域的读取点全部只读 ET，GameCore 里不再出现对应的 OpenWC3.* 取值。
- 读写分工：`unit.Hp/Alive/Level/Carry/IsUnderConstruction` 是 ET 镜像值，只给表现用；任何**判定**（能否下令、能否采集、是否跟随、是否上英雄栏）一律用 `unit.SimHp/SimAlive/SimLevel/SimCarry/SimConstructing` 读 Sim 真值，不要拿 50ms 前的镜像做决定。
- 全部搬完后，把 SimWorld / JassGameNatives 真正挪进 Server Fiber、输入改成 C2M 消息，表现层不用再改第二遍——这就是过渡方案的意义。
- 分工边界：快照只带表现需要的数值（rawcode/等级/剩余时间/进度/是否显示进度条），图标、文本、贴图仍由 Client 用本地表（War3ObjectData）解析；Godot 层不写逻辑；UI、寻路这类非 ECS 驱动的模块可以先按单例留着。

62. Launcher 根目录只剩入口：`Init.cs` 是 30 行壳（`_Ready` 建 `ET.Client.War3LauncherRuntime`，`_Process` 转 `Frame`，关窗转 `Shutdown`），启动逻辑在 `Packages/GameCore/Scripts/HotfixView/Client/Launcher/War3LauncherRuntime.cs`（CLI 参数、`BootEt`、`MapSelectHost` 实现、开局、截图/限时退出）；`GlobalUsings.cs` 已删，`GodotLogger` 从 `Packages/Loader` 挪到同目录。**Godot 主场景脚本必须留在 Launcher 程序集**：放进包工程会报 `Cannot instantiate C# script because the associated class could not be found`，只能下沉逻辑、不能下沉入口壳。

## 工作交接

### 现状
Sim 是唯一计算方，运行在 Server Scene 的 `War3ServerSimComponent.Host` 里，由 Server 的 50ms tick 驱动（`War3ServerMovementTimer`），每 50ms 把结果写进服务端 ET 组件并发 M2C 快照；Client 只发 C2M、只读 ET，已无任何 `WorldHostBridge`/`OpenWC3.Unit` 引用（第 52 条）。数据域全部搬完：单位身份、生命/魔法、生产队列、技能冷却、Buff、增删（spawn/despawn）、玩家状态（资源/人口/玩家名/同盟/科技）、命令卡、一次性事件、视野裁剪、选择/编队、物品与物品栏、可展示技能与技能系数、技能美术、面板、迷雾、视觉特效、脚本面板、商店范围、胜负、建造预览、树/跟随/运输。输入域全部消息化：下令/选择/编队/物品/目标阶段/右键交互/命令卡/吃树与攻击树/跟随/运输卸货/对话按钮/同盟/聊天/秘籍/建造预览查询/命令卡上下文/相机与音频状态回传均走 C2M。
服务端逻辑已在 `Packages/War3Server`（Model/Share 放有状态的世界类，Hotfix/Server 放 handler 与计时器），Sim 在 `Packages/War3Sim/Scripts/Model/{Server,Share}`（Server 是模拟运行时 654 个文件，Share 是两端共用的数据/端口/格式 101 个文件）、编进 ET.Model（第 60 条）；Godot 表现层整体在 `Packages/GameCore` 与 `Packages/Platform`（编进 ET.HotfixView，收原 `GameCore/`、`Platform/` 与 `Generated/Fdf|Lighting`），`Launcher/` 根只剩 30 行的 `Init.cs`（Godot 入口壳）、`Init.tscn`、`res/`、`project.godot`（启动逻辑在 `Packages/GameCore/Scripts/HotfixView/Client/Launcher/War3LauncherRuntime.cs`，第 61/62 条）。服务端结构与数据下沉点见「同步链路」1–17 与第 18–52 条。要点：开局、地形、可破坏物、Jass、音频/相机端口都在 Server（`War3ServerStartWorld`）；`JassGameNatives` 由 `WorldHostBridge.StartJass` 构造并只由 Server 使用；`WorldHostBridge.Frame` 是 Server 侧的步进回调，Client 不再绑它，改由客户端 `_PhysicsProcess` 自己跑 `SceneSimPresentation.Frame()`（只遍历客户端 ET 单位）。客户端 `GameplayConfig` 从 gmap 自己加载（`GmapPckReader.ReadMapFiles` + `GameDataSource` + `War3GameplayConfig.Load`），不再读 Server World。


### 同步链路（照这个顺序读代码）
1. 采集：`Launcher/Packages/War3Server/Scripts/Model/Share/Server/World/War3ServerSimStateWriter.cs` 的 `Step`，由 `War3ServerMovementTimer` 每 50ms 驱动；先 `War3ServerSimWorld.Step()` 推进完整 Sim，再由写入器把位置/朝向/生命/队列/冷却/Buff/可见性写进服务端 ET（含建删跟踪）。
2. 转发：`Launcher/Packages/War3Unit/Scripts/Hotfix/Server/Unit/War3UnitStateSyncComponentSystem.cs`。`Track/Untrack` 维护 `SpawnedIds`/`PendingDespawnIds`，`Update` 固定顺序 despawn → spawn → 快照。
3. 客户端写回：`Launcher/Packages/War3Unit/Scripts/HotfixView/Client/Unit/M2C_War3Unit*Handler.cs`。
4. 生命周期：服务端 `War3ServerSimStateWriter.Step` 按完整 Sim 建/删服务端 Unit 并 `Track/Untrack`；客户端镜像只由 Spawn/Despawn 消息建删，两边不要互相代劳。
5. 门面：`Launcher/Packages/GameCore/Scripts/HotfixView/Client/L4_Composition/Game/Presentation/Unit.cs`。`EtVitals`/`EtBuffs` 是 `EntityRef`，单位销毁后自动失效，不用手动清。
6. 玩家状态：`War3ServerPlayerWorld.Step` 采样（直接用 `HostOf(server).Jass`）→ `Hotfix/Server/Player/War3PlayerStateSyncComponentSystem.Update` 发 `M2C_War3PlayerSnapshot` → `HotfixView/Client/Player/M2C_War3PlayerSnapshotHandler.cs`。表现层 `GoldOf/LumberOf/FoodUsedOf/FoodCapOf/PlayerName/PlayerTechLevel/PlayerAlliance` 都只读 ET（`PlayerName` 回落到 w3i 名字表、`PlayerAlliance` 回落到本地缓存位图）；`AreAllied` 是对局层判定（同队/野怪/中立），用 w3i forces + 大厅队伍算出的本地位图，不看 ET。资源转移量与同盟动作已改走 `C2M_War3Alliance`。
7. 命令卡：`War3ServerCommandCardWorld.Step` 用独立 `NativeCommandCardView` 产出 12 槽 → `Hotfix/Server/CommandCard/War3CommandCardSyncComponentSystem.Update` 发 `M2C_War3CommandCard` → `HotfixView/Client/CommandCard/M2C_War3CommandCardHandler.cs`。`BuildCommandEntries` 在 owner/菜单/法术书/刷新模式/选中列表匹配时读 ET，否则调 `War3ServerCommandCardWorld.BuildSlots` 同步产出（客户端不再持有 `NativeCommandCardView` 生产者）；图标/文本/绑定仍由客户端解析。
8. 事件域：`War3ServerEventWorld.Attach` 订阅客户端 Sim `UnitDies/HeroLevel/UnitConstructFinish/UnitTrainFinish/SpellCast/SpellEffect/UnitDamaged/UnitAttacked/UnitRevived`，50ms tick 批量发 `M2C_War3GameEvents` → `HotfixView/Client/Event/M2C_War3GameEventsHandler.cs` → `War3ClientEventHost.Sink`。表现层死亡/完工/训练完成由 ET 事件驱动；逐帧死亡检测与 EventBus 直订已移除。研究完成、建筑升级由服务端 `War3ServerProductionOutcome` 转成 `M2C_War3Notice{ResearchCompleted/BuildingUpgraded}`。
9. 输入域：基础下令 `IssueMove/Patrol/AttackMove/Attack/Stop/Hold` 发 `C2M_War3Command`（11509，带 `UnitIds/TargetCreatureId`）→ `C2M_War3CommandHandler` → `War3ServerCommandWorld.ExecuteCommand` 直接操作 Server 组件的 `Session/Jass`。命令卡 `ActivateWorld` 分两类：`ServerKind`（ClearSelection/RecallControlGroup/SetControlGroup/LearnSkill/Stop/Hold/CancelConstruction/Train/ReviveHero/UpgradeBuilding/Research/CancelTraining/ReturnResources）只发 `C2M_War3GameCommand`（11510，带 `SelectedUnitId/Slot/Payload`）→ `War3ServerCommandWorld.ExecuteGame` 在 Server 上执行，本地不执行；其余纯 UI 指令（Back/SelectUnit/OpenBuild/OpenLearnSkills/CancelTargeting/PassiveAbility/cheat）本地处理。UseItem/PawnItem/PurchaseStock/ToggleAutoCast 在各自处理函数里单独发 `C2M_War3GameCommand`；无目标技能与 Rally 走 `C2M_War3TargetCommand`。目标阶段/物品/选择分别走 `C2M_War3TargetCommand`/`C2M_War3ItemCommand`/`C2M_War3Selection`（见 11/13/16）。`ServerKind` 分支发出前先 `CancelPending()`，否则点过有目标指令后又按停止/训练会把待定格留到下一次左键。客户端发送失败不再本地执行，也不再回退本地施放。
10. 视野裁剪：不用 ET AOI 包（其 `IsCanSee` 恒 true，是 MMO 格子模型，不是 War3 迷雾）。Server 50ms tick 用 Sim `NativeOrderTargetVisibility.CanSee(world, ViewPlayer, unit)` + `FogOfWar.IsVisibleForTargeting` + `unit.Hidden` 标记 `VisibleIds`，中立被动建筑额外按 `FogOfWar.IsExplored` 当地标；同步只 spawn/快照可见单位，离开视野只 despawn 保留 `UnitIds`，重新进入再 spawn。客户端 `M2C_War3UnitSpawnHandler` → `War3ClientUnitSpawnHost.Sink` → `HandleEtUnitSpawned` 建表现并重绑 `EtVitals/EtBuffs`；ET despawn 只删客户端镜像，表现保留给迷雾冻结/隐藏。
11. 目标指令：`C2M_War3TargetCommand`（11511）承载 Ability/Build/UseItem/Rally/EntangleGoldMine 的 `SourceUnitId/TargetUnitId/TargetCreatureId/TargetPoint/Payload/Slot`；Handler 直接交 `War3ServerCommandWorld.ExecuteTarget` 在 Server 组件上执行（Ability/Build/UseItem/Rally/EntangleGoldMine），无回退路径。Rally 的 widget 用 `jass.FindDestructable(TargetCreatureId)` 取树、否则 `Unit` 或空点，统一走 `session.SetRallyPoint`。目标拾取仍在客户端完成。
12. 右键世界交互：客户端 `OrderAt` → `ExecuteOrderAt` 只做拾取（`PickUnit` + 落点半径校验、`PickTree`、`PickGroundItem`、`TryGroundPoint`），然后发一条 `C2M_War3Interact`（11524，`TargetX/Y/Z/TargetUnitId/TargetCreatureId/TargetItemId/Queue/PlayerId`）；分支判断全部在 Server 的 `War3ServerInteractWorld.ExecuteInteract`：集结点（`CanSetRally` 单位）→ 自己建筑（交资源 → 继续建造 `CanResumeConstructionQuery` → 修理 `CanStartRepairQuery`）→ 金矿（`Agld/Abgm/Aegm` + `CanPlayerHarvest`）→ 单位（敌对 `Session.Attack`、友方 `TransportSmart` 回落 `Follow`）→ 树（`Aeat` 施法 → `CanAttackDestructable` 的采集/`War3ServerTreeWorld.Track`）→ 地面物品（`IssuePlayerPickupItem`）→ 空地 `MoveUnits`；每条分支处理掉一部分单位后，剩下的用 `MoveRest` 走向目标或落点。客户端原来的 `IssueReturnResources/IssueResumeConstruction/IssueRepairBuilding/IssueGatherGold/IssueChopLumber/MoveUnhandled` 与 `_simHost` 判定已全部删除。
13. 物品拖拽/拾取：`C2M_War3ItemCommand`（11513）承载 GiveItem/DropItem/SellItem/Pickup 的 `SourceUnitId/TargetUnitId/Slot/TargetPoint/TargetItemId/Queue`；Handler → `War3ServerCommandWorld.ExecuteItem` 用 Server 的 Jass 执行。
14. Sim 宿主：`War3ServerSimComponent`（Packages/War3Server，挂在 Server Scene）持有 `WorldHostBridge Host` 与 `StepAllowed`，是 Host 的唯一持有者（`War3ServerSimWorld` 不再存静态副本，取用走 `HostOf(serverScene)`）；`Create(serverScene,gmapPath)/Step(component)/Dispose(serverScene)` 只做门面，`Create` 只由 `War3ServerStartWorld.Start` 调用。`War3ServerMovementTimer` 在 `Host == null` 或 `CanStep` 为 false 时整帧返回。`War3ServerMovementTimer` 直接从 Server Scene 取组件，把 `Scene` 依次交给 StateWriter、Item、Fog、Player、Card、Event（这几个 `Step` 都只收 `Scene`，不再持客户端的 `War3UnitWorldComponent`）。客户端 `_PhysicsProcess` 不再 `_simHost.Step`，只在加载阶段手动步进一次。
15. 表现状态：`War3UnitVitalsComponent`/`War3UnitStateInfo` 带 `WorkAnimation/Hidden/Invisible/DetectedToViewer/StateFlags`；写入器从 Sim 采集（检测按 `ViewPlayer`），`StateFlags` 用 `War3UnitStateFlags`（采集动画字段见第 15 条与「现状」）（Stunned/Snared/Silenced/Disarmed/Ethereal/Invulnerable/Invisible/Channeling）。表现层 `PresentationHidden/PresentationInvisible/PresentationDetectedToViewer/WorkAnimation/Invulnerable/Silenced/Stunned/Ethereal/Flags` 读 ET，`IsDetectedByPlayer`、`Hidden`、`State.Invisible`、`CanMove/CanAttack` 的输入判定仍读 Sim。
16. 选择/控制组：`C2M_War3Selection`（11514）承载 Clicked/Rect/Single/FromGroup/Clear/SetGroup/AddToGroup/RecallGroup/Remove 的 SimId 列表与 additive/mouseChannel/group；Handler → `War3ServerCommandWorld.ExecuteSelection` 应用到 Server 的 `Session`。选择状态仍由 Sim `GameSession.Selection` 维护，`OnSelectionChanged` 再投影到 `_selected`；控制组回中选择的相机聚焦用 `_pendingRecallCenter` 在选中变化后补。
17. 选择排序：`War3UnitVitalsComponent`/快照带 `HeroSelectionAge/OccupiedSlots/InventoryCapacity/IsIllusion/IsAnimatedDead/CommandHeroLike`（`HeroSelectionAge` 是英雄获得新旧度，不是 War3 属性）；`Presentation/SelectionOrder` 按 `NativeSelectionOrder` 同规则计算 `Score/Before/SameCommandSubgroup/CommandHeroLike`，`SelectionGroupFrame` 不再用 Sim 排序。选择应用本身仍由 Sim `PlayerSelectionController` 排序。
18. 资源类型：快照带 `MineKind`（Agld/Abgm/Aegm → 普通/闹鬼/缠绕），写入器从 Sim 技能采集；`MinimapUnitView.Classify` 读 `Unit.MineKind`，不再遍历 Sim 技能。
19. 物品状态：`WorldHostBridge.Jass` 暴露给服务端；`War3ServerItemWorld.Step` 每 50ms 枚举 `Jass.ItemEntities`（id/TypeCode/地图坐标/owner/slot/charges/life/cooldown/visible），发 `M2C_War3Items`（11515，带 `Tick` 供冷却兜底）→ `M2C_War3ItemsHandler` → 客户端 `War3ItemWorldComponent.Items/Tick`。表现层 `Item` 增加 DTO（`State`）模式，位置/持有者/槽位/充能/生命/冷却优先读 ET；`SyncItemViews` 改读客户端组件管理地面节点与消失清理，`Ref` 只作执行句柄。`UnitInventory` 的槽位/容量/数量/空闲格/IndexOf 也优先读 ET；容量用独立 `ItemCapacity`（Jass 实际容量），与选择排序的 `InventoryCapacity`（World 查询，Launcher 恒 0）分开。物品增删/拖拽动作由 `War3ServerCommandWorld.ExecuteItem` 在 Server 上执行。
20. 物品加成数值：快照带 `DamageBonus/Armor`（来自 Sim `sim.DamageBonus/sim.Armor`），`Ui.DescribeUnit` 的攻击/护甲显示读 ET；单位详情面板的详细分解见 24，也不再接收 Sim 单位。
21. 可展示技能列表：快照带 `War3AbilityStateInfo`（Rawcode/Name/Level/Learnable/Passive），过滤口径与 `Ui.AbilityText` 一致；客户端 `War3UnitAbilityListComponent` 由 Handler 写入，`Ui.AbilityText` 读 ET（未收到快照时回退 Sim）。
22. 技能美术：快照带 `War3UnitVisualEffectInfo`（Kind/Key/ModelPath/Attachment/Art/AttachmentIndex/Age），写入器采集 Buff 视觉与技能常驻美术；客户端 `War3UnitVisualEffectComponent` 由 Handler 写入，表现层用 `string.Intern` 稳定 key 绘制；`CollectBuffVisuals/CollectPersistentArts` 只读 ET，不再遍历 Sim 技能。
23. 空闲/幻象：快照带 `IdleOrder`（当前订单为空或 Stop），`IdlePeonFrame` 读 ET；`IllusionPresentation.AllianceQuery` 由场景注入 `AreAllied`，不再读 Sim World 的 `PlayerAllianceQuery`。
24. 单位详情面板：快照带面板显示值 `PanelAttackMin/Max/Bonus/PanelHasWeapon/PanelAttackType/PanelDefenseType/PanelArmorValue/PanelArmorBonus/PanelHeroXpRatio/PanelHeroMaxLevel/PanelHeroPrimary/ItemStrength/ItemAgility/ItemIntelligence/PanelResourceAmount/PanelShowGold/PanelInfoPanelNamed`；`War3ServerSimStateWriter.WritePanelStats` 用与旧面板相同的 Sim 公式算好攻击/护甲（含英雄主属性、物品、攻击修正器），客户端 `UnitInfoPanelFrame.Update(Unit,War3UiSkin,techLevel)` 只读 ET 与 `TechTree` 表数据渲染，Buff 图标/提示也只读 ET；攻击/护甲 Tooltip 改走 `War3CombatTooltipStrings` 的索引+`NamedDisplay` 重载。
25. 战争迷雾：`War3ServerFogWorld.Step` 每 50ms 用 `FogOfWar.BuildPlayerFogBits` 取观察者的可见/已探索位图（1 bit/格）发 `M2C_War3FogSnapshot`（11516）→ `M2C_War3FogSnapshotHandler` → 客户端 `War3FogComponent`；`FogViewBridge` 不再持有 `OpenWC3.FogOfWar`，由 ET 位图做 `IsVisible/IsExplored/BuildTargetData`（渲染用的 255/128/0 由本地开关合成），场景每物理帧 `SyncFogFromEt`。`FogOfWar.BuildPlayerFogBits` 是本工程新增的导出接口。

26. 通告通道：服务器执行指令失败时的中文提示与错误音效走 `War3ServerNoticeWorld.Hint/Sound/Purchase` → `M2C_War3Notice`（11517，`Kind/Text/Payload/SubjectId/Amount/Lumber/Level/TargetId`，Kind 有 Hint/Sound/Purchase/GameEnded/ScriptPanels/ResourceFloating/ResearchCompleted/BuildingUpgraded/ScriptChat）→ `M2C_War3NoticeHandler` → `War3ClientNoticeHost.Sink`（类型已改为 `Action<M2C_War3Notice>`，场景按字段读；`ResourceFloating` 由 `War3ServerEconomySink` 发，`ResearchCompleted`/`BuildingUpgraded` 由 `War3ServerProductionOutcome` 发） → 场景 `HandleServerNotice`；`Hint` 进 `_hud.SetHint`，`Sound` 进 `PlayUiSound`，`Purchase` 按 `SubjectId` 找回商店表现单位后走 `ShowPurchaseResult(shop,Payload,Text)`，文案与错误音仍由客户端用本地 `UnitFactory/ItemCatalog` 生成。已接通告的失败点：生产（含 `InterfaceError` 错误音与「已在 x/y 个建筑开始」汇总）、取消生产、取消建造（金矿占住另行提示）、复活英雄、学技能（没有技能点 / 需要英雄等级）、施法、建造、物品用/丢/卖、商店购买。商店购买由 `War3ServerCommandWorld.PurchaseStock` 以 `GetStockView` 的 `IsUnit` 为唯一依据选择 `PurchaseUnit`/`PurchaseStock`，买方用 `requester`（`message.PlayerId`，缺省回落 `session.LocalPlayerId`），receiver 传 null 由 Sim 自己找。
27. 请求方身份：五个 C2M 消息都带 `PlayerId`（缺省 -1，客户端填 `ViewPlayer`），服务端 `Requester(session,message.PlayerId)` 得到请求方；源单位一律过 `World.CanControl(unit,requester)`（`FindControlled`/`CommandUnits`），命令卡指令另过 `CanControl(...,advanced:true)`，`IssuePlayerTrain/Research/Upgrade/ReviveHero` 的第一个参数传 `requester` 而不是建筑主人。选择类消息不过控制检查（要能点敌人看）。

28. 树与跟随：右键树走 `InteractionsBridge.StartSimTreeAction`（客户端按 `unit.Sim.GetAbility("Aeat")` 或 `Jass.CanAttackDestructable` 过滤，无可接单单位就回落到地面移动）发 `C2M_War3Command{Kind=TreeAction(13),TargetCreatureId}`；Server 在 `War3ServerCommandWorld` 里对 `Aeat` 单位直接 `IssuePlayerCastDestructable`，其余可用武器打树的单位（`weapon.CanTargetTrees`，如投石车/绞肉车/角鹰）交给 `War3ServerTreeWorld.Track` 跟踪，`Step` 每 50ms 用 `Session.MoveUnits` 走到距树 72 的接近点、进入 `max(90,AttackRange+30)` 后按 `AttackInterval` 调 `DamageDestructable`，树倒时发 `M2C_War3GameEvents{Kind=TreeChopped(4)}` → `War3GameEventBridge` 的 `OnTreeChopped` 播挥击与伐木声。跟随走 `C2M_War3Command{Kind=FollowUnit}`（无 `UnitIds` 时 Server 用已同步的选择集跑 `Session.Follow`，带 `UnitIds` 时走 `FollowUnits`）；卸货走 `UnloadCargo`（`UnitIds[0]` 是运输单位、`TargetUnitId` 是乘客，Server 调 `CargoHold.UnloadAt`）。这三个动作与 `TransportUnit` 一样，服务端执行前先 `War3ServerTreeWorld.CancelSelected` 清掉被下令单位的树作业，等价于原来的客户端 `CancelSimTreeOverSelection`。

29. 选择移除与对话框：把单位从选择里摘掉（伤亡/进运输/离开地图）走 `C2M_War3Selection{Kind=Remove(8)}`，Server 调 `session.RemoveFromSelection`，客户端 `_selected` 由 `OnSelectionChanged` 投影，不再本地删。对话框按钮 `IGameHudHost.SelectDialogButton` 发 `C2M_War3GameCommand{Kind=DialogButton,Payload="dialogId:buttonId"}`，Server `jass.SelectDialogButton(requester,...)` 成功后回 `M2C_War3Notice{ScriptPanels}` 让客户端 `UpdateScriptPanels`，胜负判定成立时再回 `GameEnded` 让场景 `Back()`。本轮同时删掉了客户端残留的经济/物品执行器：`StartSimGather`（集结应用改为发 HarvestUnit/HarvestTree）、`PlaceSimBuildingAt`/`AttachSimBuilders`/`StartSimRepair`，以及 `ItemsBridge` 的 `ApplyDropItem/ApplyGiveItem/ApplySellItem/AddSimItemTo/TakeItem/UseSimItem`（物品动作早已走 C2M）。

30. 开局：`War3ServerStartWorld.Start(server, C2M_War3GameStart)` 在 Server 上按地图 `war3mapInfo`（w3i）与 `war3mapUnits.doo` 建世界：`jass.InitializePlayerConfiguration` + `SetPlayerAlliedVictory` + `SetPlayerResources`、逐单位 `host.Spawn`+`jass.ApplyPlacedUnitState`（跳过 `sloc` 与物品占位 `iDNR`/`War3Tables.ItemData()` 命中项）、无单位兜底 `hfoo`、`MeleeSetup.Start` 生成城镇与相机焦点；随后 `M2C_War3GameStartInfo` 把 `Spawned/Starts/Cleared` 与各玩家相机焦点回给客户端。`War3ServerMovementTimer` 的 `CanStep` 为 false 时整个 tick 直接返回（否则写入器会在 Sim 尚未 Step 时先建 ET 单位并发出 spawn，客户端因 `_simById` 为空全部丢弃，且 `SpawnedIds` 不会重发——这是本轮踩过的坑）。树的种子由服务端自己从 gmap 的 `war3map.doo` 生成（`War3ServerStartWorld.BuildDestructableSeeds`：`OpenWC3.Game.War3MapDoodads.Load(host.GmapPath)` 过滤 `State` 后再用 `UnitsDestructableData` 表的 `DestructableID` 命中），`jass.InitializeDestructables(...)` 在 `Start` 一开始调用（日志 `[SIM] destructables=1093`）；客户端不再上传种子，也不再初始化可破坏物。同一循环里物品占位调 `host.CreateItem`（`WorldHostBridge.CreateItem` → `Jass.CreateItemEntity`），地面节点由 `M2C_War3Items` 的 `SyncItemViews` 建；`host.World.ConsumeTree` 也在这里挂成 `jass.ConsumeDestructable`，客户端不再设置这两个钩子。客户端 `LoadSimUnits` 已删掉 spawn/MeleeSetup/物品生成，只保留 `Item.MirrorAvailable=false`、`Item.Views.Clear()` 与 `SendGameStart()`。

地形也已下沉：`War3ServerMapTerrain.Build(host.MapFiles)` 用 `war3map.w3e`/`war3map.wpm`/`war3map.doo` 在 Server 上重建 `TerrainGrid`（格子 flags、`SetHeight`、`SetTerrainData`、`SetAuthoredWpmCell` 与 `DoodadPathingOverlays` 全部照客户端 `BuildSimTerrain` 的算法），`Start` 里 `host.ConfigureTerrain(terrain)` + `host.SetWorldOffsets(...)`；Sim 的寻路/碰撞从此只用 Server 自己的网格。客户端的 `BuildSimTerrain` 仍保留，但只赋给 `_clientTerrain` 供迷雾渲染、放置检查与遮挡移除使用，不再传给 Sim。

31. 相机端口：`War3ServerCameraPort`（GameCore）实现 `ICameraPort`：查询（`Target/Position/Bounds/Margins/ScriptedTargetSet/SmoothingFactor/GetField`）读 Server Scene 上的 `War3ServerCameraStateComponent`，命令（`SetShake/SetNoise/SetTargetFromScript/SetQuickPosition/SetBounds/Stop/ResetToGameCamera/PanTo/SetField/SetTargetController/SetOrientController/SetCinematicCamera/SmoothingFactor`）发 `M2C_War3CameraOp`（11520，`Kind/X/Y/Z/W/Field/UnitId/Flag/Payload`）→ 客户端 `M2C_War3CameraOpHandler` → `War3ClientCameraHost.Sink` → `CameraBridge.HandleServerCameraOp` 转给 `SceneCameraPort` 执行；`SetTargetController` 传 Sim `SimulationId`，客户端用 `SimById` 找回表现单位。客户端每 0.2s 发 `C2M_War3CameraState`（11521）把当前 Target/Position/Bounds/Margins/ScriptedTargetSet/SmoothingFactor 与 0..9 号 Field 回传，Server `War3ServerCameraPort.ApplyState` 写缓存，因此读取有 0.2s 延迟。`StartJass` 的 camera 参数已换成 `War3ServerCameraPort`，`Lifecycle` 里 `_serverCameraPort` 与 `_cameraPort` 并存。

32. 音频端口：`War3ServerAudioPort`（GameCore）实现 `IAudioPort`：`Start` 自己分配 `uint` 句柄并记 handle→resource，`Stop/FadeOut/SetVolume/SetPitch/SetPosition/Seek/音乐/主题曲/通道音量/StackedSound/Cone/Velocity/Preload` 全部发 `M2C_War3AudioOp`（11522，`Kind/Handle/Payload/X/Y/Z/W/Volume/Pitch/MinDistance/MaxDistance/CutoffDistance/Channel/Milliseconds/Rate/Looping/Positional/Flag/Bytes`）→ 客户端 `M2C_War3AudioOpHandler` → `War3ClientAudioHost.Sink` → `AudioBridge.HandleServerAudioOp` 调 `AudioPortBridge`（客户端只保留执行，不再被传进 `StartJass`）；`IsPlaying/GetDuration` 读 `War3ServerAudioStateComponent`，客户端每 0.5s 把 `AudioPortBridge.CollectStates` 收集的 `Handles/Playing/Durations` 经 `C2M_War3AudioState`（11523）回传。`TryGetSoundParams/ResolveSoundLabel/ResolveSoundChannel` 直接在 Server 用 `War3SoundTables`（ET 表数据，服务端同样加载）回答，`ResolveMidiLabel` 恒 null 与客户端一致。`AudioPortBridge` 的 `PlayMusic/StopMusic/FadeOut` 等走 `IAudioPort` 的默认实现（原本就是 noop/Stop），音频桥按接口调用以保持行为一致。

33. 音效事件转发：`War3ServerEventWorld` 订阅 Sim 的 `SpellCast/SpellEffect/UnitDamaged/UnitAttacked/UnitRevived`，填进 `War3GameEventInfo`（新增字段 `AbilityRawcode/AbilityName/MissileArt/MissileArc/MissileSpeed/IsAttack/Amount/DamageType/PointX/PointY` 与五组 arts/attachments 列表：`CasterArts/CasterAttachments/TargetArts/TargetAttachments/SpecialArts/SpecialAttachments/EffectArts/EffectAttachments/AreaEffectArts`），客户端 `War3GameEventBridge` 分派给 `OnServerSpellCast/OnServerSpellEffect/OnServerUnitDamaged/OnServerUnitAttacked/OnServerUnitRevived`；`EffectsBridge.QueueEventAbilityArts` 用消息里的 arts 列表建特效，`Presentation.OnAbilityMissileFired` 改为接收 `abilityName/abilityRawcode/missileArt/missileArc/missileSpeed` 参数。客户端不再订阅 `_simHost.Events`。

35. 视觉快照：`War3ServerVisualWorld.Step` 每 50ms 收集 `host.World.Effects` 里的 `SpecialEffect`（Kind=5）、`AbilityLineMissileEffect`（Kind=6）与 `ChainLightningBeamEffect`（Kind=7）与 `jass.GetTextTags()` 的文字标签（Kind=8，`Text/Fadepoint/Visible/Suspended` 及 `X/Y/Height/Scale/Age/LifeSpan/Color*`：`ModelPath` 存 `LightningId`，`X/Y` 存 Start、`LaunchX/LaunchY` 存 End、`LaunchHeight/ImpactHeight` 存两端高度、`TravelProgress` 存 `NormalizedAge`），用 `Dictionary<object,int>` 分配稳定 `EffectId`，打包 `M2C_War3WorldEffects`（11525，`List<War3WorldEffectInfo>`：`Kind/EffectId/ModelPath/TargetUnitId/Attachment/X/Y/Height/Scale/Age/Death/Color*/TeamColor/StandAfterBirth/AnimationName/AnimationProperties/Yaw/LaunchHeight/ImpactHeight/TravelProgress/ArcOffset/LaunchX/LaunchY/TargetX/TargetY/Team/LifeSpan`）→ 客户端 `M2C_War3WorldEffectsHandler` → `War3ClientWorldEffectHost.Sink` → `HandleServerWorldEffects` 写 `War3VisualWorldComponent`；`Presentation.CollectWorldEffectVisuals/CollectWorldLineMissileVisuals` 改读该组件；服务端收集时按观察者视野裁剪（`VisibleToObserver` 用 `FogOfWar.IsVisibleToPlayer(ViewPlayer,…)`，特效与文字标签各按自身坐标判，视野外直接跳过），`VisualEffectKey` 增加 `long Id` 维度，弹道俯仰由客户端用 Launch/Impact 高度与 TravelProgress/ArcOffset 本地算。旧逻辑「非循环特效播完调 `SpecialEffect.Expire`」改成客户端发现播完发 `C2M_War3ExpireEffect`（11526）→ Server `War3ServerVisualWorld.Expire`（`_expiredEffectIds` 去重）。

38. 选择状态与指令反馈：Server 的 `War3ServerSelectionWorld.Attach(server)` 在开局时挂 `session.SelectionChanged/SelectionAck/OrderAck` 与 `ConfigureCommands(() => host.FormationMovementEnabled, point => SendMarker)`，选择变化发 `M2C_War3SelectionState{Primary,Units}`（11527，客户端 `HandleServerSelectionState` 重建 `_selected` 并记 `_selectionPrimaryId`）、选择音发 `M2C_War3SelectionVoice`（11528）、下令确认发 `M2C_War3OrderAck`（11529）、绿色指令标记发 `M2C_War3CommandMarker`（11530）；子组循环 `C2M_War3Selection{Kind=CycleSubgroup(9)}`、编队移动开关 `C2M_War3Formation{Enabled}`（11531）。`Commands.Session` 只剩就绪判空，`ReplaceInSelection` 由服务端 `War3ServerProductionOutcome` 在建筑升级时调用，`LocalPlayerId` 由开局服务端设置。

37. 迷雾与移除的执行器：Sim 的 `FogOfWar.FogEnabled/MaskAllVisible/MaskedAreasPartiallyVisible` 改由 `C2M_War3GameStart.FogEnabled`（MemoryPackOrder 9）在 `War3ServerStartWorld.Start` 里设置，客户端不再改 Sim 迷雾开关；`ConfigureComputerPlayers` 与 `War3GameScene.IsComputerPlayer` 的接线已删（不支持电脑玩家）。同时删掉无调用者的 `ItemsBridge.ApplySimItem/ReleaseSimItem/_simItemsByUnit/SimItemEvent/ForgetSimItems/FireItemAcquired`、`SimLiveControlled/SimMovableControlled`；`PresentedLiveControlled/PresentedMovableControlled` 改读客户端 `_selected`（`SimAlive`/`CanMove` 过滤），`GameplayConfig` 改为首次读取时缓存。

39. 商店与胜负：`War3UnitVitalsComponent.PurchaseRange` 由写入器从 `Aneu/Aall` 能力的 `DataA` 采集（非商店 0），`ShopBuyer.ShopBuyerRange`、`Production.ShopPurchaseRange` 读 ET（0 时回落 600）；`War3ServerMeleeWorld.Step` 每 2 秒 `jass.CheckMeleeResults(Host.ActiveSeats)`，判负发 `Hint`、终局发 `MeleeEnded`（`Text` 胜者、`Level=1` 本地玩家胜），客户端 `NoticeBridge` 播 `PlayEnding` 与提示。

43. 可破坏物事件与枯化：`War3GameEventKind.DestructableDied=10`（`War3GameEventInfo.TargetCreatureId` 存 CreationNumber），`War3ServerEventWorld.ForwardDestructableDied(jass)` 在 `War3ServerStartWorld.Start` 里挂 `jass.DestructableDied`（`Detach` 时退订，按 Jass 实例去重），客户端 `War3GameEventBridge` 收到后调 `OnDestructableDied(cn)` 做 `RemoveSimTreePathing` + `PlayDeath`，`Lifecycle.HandleGameStartInfo` 里不再订阅 `Jass.DestructableDied`。枯化标记改由 `M2C_War3GameStartInfo.BlightedTrees`（MemoryPackOrder 6，Server 从 `jass.DestructableRefs` 里 `Blighted` 的项收集）下发，客户端开局对 `FindDestructable(cn)?.SetBlighted(true)`，`SyncTreeBlight` 与 `Jass.IsDestructableBlighted` 的读取已删。验证：`WAR3_PROBE_DESTR` 在开局把第一棵活树 `DamageDestructable(100000)`，服务端 `[PROBE-DESTR] kill cn=397 LTlt`，客户端 `[PROBE-DESTR-CLIENT] cn=397 tree=LTlt`；`WAR3_PROBE_BLIGHT` 在 `Send` 前把一棵树标记 `Blighted=true`，客户端 `[PROBE-BLIGHT-CLIENT] ids=1 applied=1`、开局日志 `枯化=1`，探针已删。

42. 物品能力语义：`War3ItemStateInfo` 增加 `Usable/UnitTarget/PointTarget/ItemTarget/BuildingTarget/BuildRawcode`（MemoryPackOrder 15..20），`War3ServerItemWorld.Step` 对持有者非空的物品用 `jass.InventoryItemUsable/InventoryItemRequires*`/`TryGetInventoryItemBuildRawcode` 现算；客户端 `Item` 加同名只读属性，`War3CommandInteractionComponent.ActivateUseItemFor/IssueUseItemAt` 与 `QuickCast.ItemTooltip` 全部改读 `Item`（不再 `_runtime.Jass.Inventory*`），`FindSimItemSpellBook` 仍按 Sim 能力列表判断法术书。验证：`WAR3_PROBE_ITEM` 在服务端开局时生成一个 `Hpal` 并塞入 `phea`，服务端日志 `[PROBE-ITEM] phea slot=0 usable=True unit=False point=False`，客户端 `[PROBE-ITEM-CLIENT] phea slot=0 usable=True cooldown=0`，探针已删。客户端剩余 `Jass` 读取点：`Ui.RefreshScriptPanels`（任务/失败条件/定时文字/对话框）、`Ui`/`Production` 的建造与金矿放置查询（`UnitConsumesMine/TryFindConstructionMineSite/TryGet*BuildPlacement`）、`War3CommandInteractionComponent.Inventory` 的 `FindSimItemSpellBook`（读 Sim 能力），以及 `InteractionsBridge.StartSimTreeAction` 的 `GetAbility("Aeat")/CanAttackDestructable` 过滤。

44. 脚本面板：`M2C_War3Notice{ScriptPanels}` 现在带结构化字段 `Quests/DefeatConditions/TimedTexts/Dialog`（MemoryPackOrder 8..11；`War3QuestInfo`/`War3TimedTextInfo`/`War3DialogInfo` 在 `Packages/War3Unit/Scripts/Model/Share/Command/War3ScriptPanelMessages.cs`，任务目标与对话框按钮压成 `"完成标志|文本"`、`"按钮id|热键|退出标志|文本"` 字符串行以避开 MemoryPack 嵌套列表限制），`War3ServerNoticeWorld.ScriptPanels` 用 `Send(..., fill: FillScriptPanels)` 在发送前填 `jass.GetQuestViews/GetDefeatConditionViews/GetTimedTexts(观察者)/GetVisibleDialog(观察者)`。客户端 `Ui.ApplyServerScriptPanels` 把 DTO 还原成 Sim 的 view record（`QuestView.Identity` 用 `string.Intern(Title)` 保证比较稳定），只在收到通告时重建；`Ui.UpdateScriptPanels()` 每帧只做本地计时（`Remaining` 减去 `Time.GetTicksMsec()` 差值）后喂 HUD，不再读 `Jass`。验证：`WAR3_PROBE_PANELS` 在开局造一个任务（标题/描述/目标）、一条定时文字与一个带「确定」按钮的对话框后直接调 `ScriptPanels`，客户端 `[PROBE-PANELS-CLIENT] quests=1 defeats=0 timed=1 dialog=探测对话框 buttons=1`，探针已删。注意 `M2C_War3Notice` 的 `[MemoryPackable]` 已去掉（与 `C2M_War3GameStart` 一样只留 `[Message]`），否则 MemoryPack 源生成器会校验每个成员。

45. 建造放置预览：`C2M_War3BuildQuery`（11536，`QueryId/Rawcode/X/Y/Z/SourceUnitId/ItemBuild/FindNearest/PlayerId`）→ `War3ServerBuildWorld.Query` 在 Server 的 Sim 上算：金矿类建筑先 `TryFindConstructionMineSite`，再 `TryGetPlayerBuildPlacement`/`TryGetItemBuildPlacement` 取吸附点，无效且 `FindNearest` 时按 `UnitFootprintRadius` 做环搜索；回 `M2C_War3BuildQuery`（11537，`QueryId/Rawcode/HasPoint/Valid/X/Y/Z`）。客户端 `Ui` 用最近一次同 `QueryId` 的回复画幽灵与判定，只在 rawcode/工人/`ItemBuild` 变化、落点移动超过 8 世界单位、或 250ms 没回复时重发；点地面但预览还没吸附时 `RequestBuildTap` 记下意图，回复到达后由 `War3CommandInteractionComponent.SubmitPendingBuildTap` 发 `GameUiCommandKind.Build` 并 `CancelPending`。真正的建造仍由 Server `IssuePlayerBuild` 权威吸附与校验。删掉了客户端 `SnapBuildWorld/ProbeBuildPlacement/TryFindNearestBuildPlacement/TryFindNearestBuildPlacement(Sim)/AskSimPlacement/TryResolveBuildingSite` 与 `Production.cs` 里的金矿落点查询，`_jass`/`JassHost` 适配也清了。验证：`WAR3_PROBE_BUILD` 用 `hpea` 造 `hhou`，服务端 `[PROBE-BUILD] q=1 src=hpea valid=True snapped=(-32,224)`、客户端 `[PROBE-BUILD-CLIENT] q=1 raw=hhou valid=True at=(-32,224)`、4 秒后 `[PROBE-BUILD] placed hhou count=1`，探针已删。注意 `hfoo` 在这张图的物编里 `UnitIsBuilding` 为 false（农场的可用 rawcode 是 `hhou`）。

46. 客户端已无 `Jass` 读取点：`Animation.cs` 的采集动画改读 `unit.EtVitals.Entity?.HarvestBundle`（`War3ServerSimStateWriter` 早已写入该字段）；`TreeState` 加 `public bool Dead => _deathStarted;`，`TreeAlive` 改成 `tree != null && !tree.Dead`（初始死亡由种子 `HoldDeathPose` 置位、死亡由 `M2C_War3GameEvents{DestructableDied}` 置位）；`War3UnitVitalsComponent`/快照加 `CanSetRally`（写入器用 `JassGameNatives.CanSetRally(source, host.Jass.Objects)` 算），`Rally.CanSetRally(Unit)` 与集结过滤读 ET；`UnitInventory` 改成纯 ET（`AtSlot`/`Capacity = Owner.ItemCapacity`/`IndexOf` 按 id），删掉 `Host/Simulation/Slots/Jass/Sim` 回退与 `Item.From`、`SceneUnits.NewItem`、`Unit.OwnerJass`；`Item.Apply(info)` 不再收 `Jass`，`Ref` 字段保留但客户端已无生产者（恒 null，旧句柄回退路径只作 null 容错）；命令卡 `BuildSlots` 的 `Objects` 改由服务端 `jass.Objects` 兜底，客户端 `ProvideCommandCardInput` 传 `null`；`EconomyBridge.Jass` 与 `War3GameScene` 的 `Jass` 属性已删。验证：`WAR3_PROBE_INV` 在服务端给 `Hpal` 塞 `phea`，客户端 `[PROBE-INV-CLIENT] item=phea owner=60 slot=0 view=Hpal cap=6 count=1 idx=0`，探针已删；12 秒实跑 0 异常、截图 `/tmp/r44_view.png`。注意 `Rally` 的集结判定现在要求单位已收到 ET 快照（视野外的己方单位不参与集结过滤）。

47. 命令卡输入改由 Server 生产：`C2M_War3CommandCardContext`（11538，`MenuMode/Refresh/SpellBookId/PlayerId`）由客户端 `Ui.SyncCommandCardContext` 在学菜单/建造菜单/法术书/放置/目标模式变化时上行（`_PhysicsProcess` 里 `HudAlive` 后调用，缓存 `_sentMenuMode/_sentRefresh/_sentSpellBookId` 去重）；Server `C2M_War3CommandCardContextHandler` 写 `War3ServerCommandCardWorld.SetContext`。`War3ServerCommandCardWorld.Step` 不再调用客户端 delegate（`Initialize`/`_source` 已删），改为用 `HostOf(server).Session.Primary/Selection` 组 `War3CommandCardInput`：`SpellBook` 按 `_spellBookId` 扫 `primary.Abilities.Items` 的 `RuntimeSpellBookAbility.Rawcode` 找，`MenuMode` 有法术书时强制 Normal，`LocalPlayerId/SlotId` 用上行 `PlayerId`（缺省 `Session.LocalPlayerId`），`ShopPrimary` 用 Sim 能力 `Aneu`/`Aall` 判定。客户端 `ProvideCommandCardInput` 与 `Lifecycle` 里的 `Initialize(ProvideCommandCardInput)` 已删；本地 `BuildCommandCardInput(primary)` 仍保留给 `BuildCommandEntries` 的本地渲染，但其产物只用于「ET 卡不匹配时的兜底」，不再喂给 Server。验证：`WAR3_PROBE_CARD` 开局在 Server `SelectSingle` 一个 `hpea`，服务端 `[PROBE-CARD] owner=48 slots=9 menu=0 refresh=0`，客户端 `[PROBE-CARD-CLIENT] owner=48 slots=9`；人为上行 `menu=1 refresh=2 book=AHhb` 后服务端 `[PROBE-CARD-RECV] menu=1 refresh=2 book=AHhb`，证明上下文消息链路通。探针已删，12 秒实跑 0 异常、截图 `/tmp/r45_view.png`。注意：`Session.Primary` 为空时（开局未选择）`Step` 直接 `card.Clear()`，所以开局命令卡是空的，与客户端本地渲染行为一致。

50. 客户端判定值改读 ET，Sim 只剩「表现取值器」：`Unit.SimAlive/SimHp/SimMaxHp/SimLevel/SimCarry/SimConstructing` 直接返回镜像字段（`Alive/Hp/MaxHp/Level/Carry/IsUnderConstruction`），`CanMove/CanAttack` 只看 `Type` 与 ET `State`；`WorldHostBridge.Frame` 改成无参 `Action`，客户端 `SimUnitMirror`（按 `world.Units` 建表现）与 `PresentationUnits` 删除，`SceneSimPresentation.Frame()` 只遍历客户端 ET 单位。`Environment.SightOf` 读快照新增的 `SightRadius/SightRadiusNight`（`War3UnitStateInfo` MemoryPackOrder 68/69，写入器取 `source.Stats`），`IsDetectedByViewer` 读 `PresentationDetectedToViewer`。视野裁剪的 `SetVisibilityQuery` 从客户端删掉，写入器用 `VisibleToViewPlayer(host, source)` 在 Server 侧就地判（`Hidden`/中立被动建筑 `IsExplored`/`NativeOrderTargetVisibility.CanSee(host.World, _viewPlayer, source)`）。训练完成与集结点改成按 `SimulationId` 键：`_pendingTrained:HashSet<int>`、`_pendingRally:Dictionary<int,(Unit Mine,TreeState Tree)>`，`OnEtTrained(int,Unit)`/`NotifyTrainedPresentation(int,Unit)` 由 `HandleEtUnitSpawned` 触发；`ApplyPendingRally(int,Unit)` 发 HarvestUnit/HarvestTree。建筑升级换表现改成 `ReplacePresentationBuilding(previousId,replacementId,targetId)`（只用表现单位与 `EtUnitWorld.ClientUnit` 的 identity/position，`SyncSimRally` 补集结点），相机 `TargetController/OrientController` 改传表现 `Unit`（`SceneCameraPort` 增加对应重载），`Item.Viewer`、`AudioBridge.PresentationOf(SimUnit)`、`SpawnSimPresentation`、`_simUnitByPresentation`/`_presentationBySimUnit` 两张表全部删除。`Unit.Sim` 字段保留，只在 `HandleEtUnitSpawned`/`ReplacePresentationBuilding` 里按 `SimulationId` 解析一次，供 `Facing/State/动画属性` 这类纯表现取值；`Frame` 不再用它做位置兜底（位置只读 ET）。验证：全量构建 0 warning 0 error，14 秒实跑 0 异常，截图 `/tmp/r48_view2.png` 单位/迷雾/命令卡正常。

49. 技能可用性/目标模式进快照：`War3AbilityStateInfo` 加 `SpellBook/TargetMode/Harvest/AutoCast/BaseCode`（MemoryPackOrder 5..9），写入器填 `ability is RuntimeSpellBookAbility`、`(int)ability.TargetMode`、`NativeCommandExecution.IsHarvestAbility(ability)`、`ability.SupportsAutoCast`、`RuntimeAbilityFactory.ResolveBaseCode(ability.ObjectData)`。客户端 `Ui.EtAbilityOf(Unit,rawcode)` 查 `AcquiredAbilities`（不再 `SimOf(selected)?.GetAbility`），`ActivateAbility`/`IssueAbilityAt`/`ActivateToggleAutoCast`/`TryIssueUnitTarget`/命令分派里的法术书判断全部改读它；客户端删掉 `ResolveSimAbility`、`IsActiveToggle`（切换类技能由 Server 的冷却/魔法校验兜住）与 `CheckConfiguredTarget/CheckTarget` 预校验，施放失败由 Server 的「当前无法对该目标施放技能。」提示。`ShopSelectionCode` 用 `BaseCode` 找 `Aneu/Ane2/Aall`，`EntangleGoldMine` 的拾取用 `unit.MineKind == 1`（Agld），`TryFollowTarget` 去掉 `SimOf(target)` 判空（Server 负责），`Item.Simulator` 与 `Item.Owner` 的 Sim 回退删除（`Owner` setter 不再写 Ref），客户端 `SimOf` 定义与全部调用点清零。验证：`WAR3_PROBE_ABIL` 开局在 Server 生成 `Hpal` 并选中，服务端 `[PROBE-ABIL] AHhb base=AHhb mode=1`、`AHds/AHre mode=0`、`AInv mode=-1`，截图 `/tmp/r47_view.png` 右下角命令卡显示 3 个英雄技能按钮（全部来自快照），探针已删，全量构建 0 warning 0 error、12 秒实跑 0 异常。

48. 客户端命令卡渲染只读 ET：删掉 `Ui.BuildCommandCardInput`、`FindSimSpellBook`、`ResolveCommandSlots(War3CommandCardInput)`；`BuildCommandEntries` 直接用 `TryEtCommandSlots(primary)`（匹配条件全部来自客户端展示态：`primary.SimulationId`、`_selected` 的 id 列表、`CurrentMenuMode()/CurrentRefresh()/CurrentSpellBookId()`），不匹配就返回空槽。`EtCommandCardMatches` 改成实例方法读这四样；`AddShopBuyerCommand` 去掉 `simShop` 参数（只做 `shop?.Type == null` 判空），商店标记改用 `primary.EtVitals.Entity?.PurchaseRange > 0f`；`ApplyEtCooldowns(Unit,List<CommandEntry>)` 用 `primary.SimulationId` 取 `War3UnitAbilityComponent`。顺带删掉 `AbilityText` 的 Sim 回退（ET 列表为空直接 `"-"`）、无调用者的 `QueueLength`、`UpdateSimQueueSlots` 的 Sim 队列回退（ET 队列为 null 就空列表）。验证：`WAR3_PROBE_CARD` 开局服务端 `SelectSingle(hpea)`，截图 `/tmp/r46_view.png` 里右下角命令卡 9 格完整（全部来自 `M2C_War3CommandCard`），12 秒实跑 0 异常、全量构建 0 error。

41. 物品栏换格：`C2M_War3ItemCommand{Kind=MoveSlot(4),Slot,TargetSlot}` 由客户端 `MoveInventorySlot`（`Ui.cs`，拖拽换格与 `ActivateUseItemMove` 热键换格共用）发出，Server `War3ServerCommandWorld.ExecuteItem` 直接改 `jass.Inventory(unit)` 的槽位并同步 `ItemRef.Slot`，目标格物品 `Droppable=false` 时回 `M2C_War3Notice{Hint}`；客户端 `UnitInventory` 的索引器不再提供 setter，`Add/RemoveSlot` 与 `ItemsBridge` 里未被调用的 `HealSim/RestoreSim/ManaSim/AddSimAttributes/AddSimMaxLife/AddSimExperience/ItemRawcodeOf` 一并删除，货物/换格全部走消息。

40. 秘籍：`C2M_War3Cheat`（11534，`Action/CenterX/CenterY/PlayerId`）→ `War3ServerCheatWorld.Execute` 在 Server 上执行全部秘籍（加钱/加木、英雄升级/属性、无限蓝、给物品、召唤阿克蒙德、复制单位、建造加速、加人口、全图视野、传送选中单位），提示走 `M2C_War3Notice{Hint}`；客户端 `Cheats.cs` 只剩 `ToggleCheatDialog`、`ApplyCheat` 发消息与相机中心换算，`JassHost` 在客户端已无读取点。

51. 客户端 `Unit.Sim` 字段删除，表现取值全部读 ET：快照新增 `Facing/HasStatusBar/HeroAcquisitionOrdinal/ResourceAmount/AnimationProperties/MoveSpeedBase/VisionMask/IsBuilding`（MemoryPackOrder 80..89；`SightRadius/SightRadiusNight` 因与 68/69 冲突改到 80/81，新字段从 82 起），写入器从 `source.Facing/Untargetable+HeroAcquisitionOrdinal/ResourceAmount/AnimationPropertiesOrEmpty(Space 连接)/MoveSpeedBase/(1<<Player)|AllianceVisionMask/IsBuilding` 采集；客户端 `Unit` 的 `HasStatusBar/HeroSelectionAge/OccupiedItemSlots/InventoryCapacity/IsAnimatedDead/CommandHeroLike/DamageBonus/Armor/IdleOrder/IsBuilding/Carry/Gold/Level/Xp/SkillPoints/Strength/Agility/Intelligence/Mana/MoveSpeedBase/Hidden/AnimationProperties` 全部只读 Vitals（无 Sim 回退），`State` 属性删除，判定改用 `Stunned/Snared/Disarmed/Ethereal/HasState`，`PresentationInvisible` 直读 `Vitals.Invisible`，`HasSharedVisionWith` 用 `VisionMask`，`IsDetectedByPlayer(player)` 对 ViewPlayer 用 `DetectedToViewer`、其余用共享视野，`AnimationProperties` 由 `ApplyAnimationProperties(Vitals.AnimationProperties)`（`SyncSimPresentation` 每帧调用，字符串不变则不重建）。`UnitAuthorityBridge`/`EconomyBridge` 的 `view.Sim = SimBySimulationId(id)` 与该方法删除，`War3CommandInteractionComponent` 的 `ActivateSelectUnit` 改扫 `_allUnits` 比 `SimulationId`。注意同一条字段要在三处同步：`War3ServerSimStateWriter`（写组件）→ `War3UnitStateSyncComponentSystem`（打包 `War3UnitStateInfo`）→ `M2C_War3UnitSnapshotHandler`（写回客户端组件），漏掉中间那处会表现为客户端恒 0/false（本轮踩过：`HasStatusBar/MoveSpeedBase` 一度恒 false/0）。验证：`WAR3_PROBE_ETVAL` 让一个 `hpea` 走 `SendOrder(Move)`，日志 `start pos=(-134,129) facing=1.57 speed=190 bar=True` → `pos=(-62,142) facing=0.02 speed=190 bar=True`，证明位置/朝向/速度/状态栏都来自快照；探针已删，全量构建 0 Warning、14 秒实跑 0 异常、截图 `/tmp/r49_final.png`。

52. 客户端与 Server 彻底解耦：`War3GameScene.Host`、`Commands.Session`、`_simHost`、`HostOf` 在 GameCore 中清零（只剩 Server 自己的 `War3Server*` 文件用 `HostOf(server)`），Client 不再有 `WorldHostBridge` 引用。`Host.Frame` 不再由客户端绑定（`HandleGameStartInfo` 里那行已删），客户端 `_PhysicsProcess` 在 `HudAlive` 后自己调 `_simPresentation?.Frame()` 同步表现；`Session == null` 的就绪判空全部换成 `GameStartReady`（`Lifecycle` 内部的 `_gameStart` 只读属性）。`GameplayConfig` 改由 Client 从 gmap 自行加载：`LoadGameplayConfig()` 用 `GmapPckReader.ReadMapFiles(_gmapPath)` + `GameDataSource(BinaryTableSource.Instance, DictionaryMapFileSource, TheFrozenThrone)` + `War3GameplayConfig.Load(source)`，首次读取时缓存，读不到才回落 `Default`。验证：构建 0 error；12 秒实跑开局 `units=208 starts=12`、0 异常、截图 `/tmp/r50_view.png`（3916674 字节）画面与上一轮一致。

54. 建造放置与长连接：`C2M_War3BuildQuery` 的 `X/Z` 是 Godot 世界坐标，`War3ServerBuildWorld.Query` 必须 `host.WorldToMap(...)` 后再算，回包用新增的 `WorldHostBridge.MapToWorld(...)` 转回世界坐标（此前直接把世界坐标当地图坐标查，格子越界恒判不可建造）；客户端只有 rawcode/工人/`FindNearest` 变化、或落点移动超过 48 且距上次查询超过 120ms 才重发，回包落点距当前指针超过 64 视为过期。跨进程时客户端 `War3ClientNet.Connect` 发 `C2M_War3KeepAlive`（11539）并在开局前每 2s 重发，避免服务端 `SessionAcceptTimeoutComponent` 在 5s 把连接删掉；`War3ClientNetComponent` 的 `SessionId` 由 `War3ClientNetComponentAwakeSystem` 写入（ET 实体类内不能写方法），`SessionOf` 用子实体遍历取会话。

55. 状态同步只发变化：`M2C_War3FogSnapshot` 改成首次发全量（`Full=true`），之后逐字节比较缓存，无变化直接不发，有变化只带变化字节（`VisibleChangedIndices/Values`、`ExploredChangedIndices/Values`），缓存放在 `War3FogSyncComponent`；客户端 `M2C_War3FogSnapshotHandler` 按 `Full` 重建、否则按字节下标写回。`M2C_War3UnitSnapshot` 在 `War3UnitStateSyncComponentSystem.SendSnapshot` 里对每个单位把 `War3UnitStateInfo` 用 MemoryPack 序列化后与 `War3UnitStateSyncComponent.SentStates` 的上一份比较，相同就跳过、不塞进消息；despawn 时同步删除缓存，组件 `Awake` 清空。实测（单进程、空输入）：迷雾 `sent=1、skipped≈400`；单位快照从每 tick 168 个减到约 26 个。探针已删。

56. 单位快照拆明细：`War3UnitStateInfo` 只保留位置/朝向/生命/魔法/状态/面板这类高频标量，`Queue/Cooldowns/Buffs/Abilities/VisualEffects` 五个列表移到新消息 `M2C_War3UnitDetail`（11540，`List<War3UnitDetailInfo>`：`Id` + 五个列表），`War3UnitStateSyncComponentSystem.SendDetails` 每 50ms 为每个已 spawn 单位建一份 `War3UnitDetailInfo`，`Remaining/Duration/TimedLifeRemaining/Age` 先量化到 0.25s 再比 `SentDetails` 的上一份序列化字节，相同就跳过；客户端 `M2C_War3UnitDetailHandler` 写回 `War3UnitQueueComponent/War3UnitAbilityComponent/War3UnitBuffComponent/War3UnitAbilityListComponent/War3UnitVisualEffectComponent`，`M2C_War3UnitSnapshotHandler` 不再碰这五个组件。`Hp/Mana/Xp` 在快照里量化到 0.25，`DamageBonus` 的 `MemoryPackOrder` 从重复的 37 改为 90。实测（空输入 40 秒）：快照与明细每 tick 都从 168 掉到 0–12 个。明细只在变化时发，单位创建后能力/队列/Buff 图标要等第一条明细到达才显示。新增高频消息都要在 `Init.BootEt` 的 `ET.LogMsg.Instance.AddIgnore(...)` 表里登记（`M2C_War3UnitDetail/Path/WorldEffects/CameraOp/AudioOp`、`C2M_War3CameraState/AudioState/Interact/SimGate/KeepAlive/CommandCardContext/BuildQuery` 已加），否则 DEBUG 日志会被每条消息刷屏。

57. 物品快照差分：`M2C_War3Items` 加 `Removed`（`List<int>`）与 `Full`，服务端 `War3ItemSyncComponent` 记 `FullSent` 与 `SentItems`（`Dictionary<int,byte[]>`，物品 id 到 `War3ItemStateInfo` 的 MemoryPack 字节）；`War3ServerItemWorld.Step` 首次发全量（`Full=true`）、之后只把字节变了的物品塞进消息，消失的物品从 `SentItems` 里删掉并入 `Removed`，三者都空就不发。客户端 `War3ItemWorldComponentSystem.Apply` 改成「全量先清空、否则合并、再按 `Removed` 删」，不再按「本次列表里没出现」推断消失（否则差分会把所有未变化的物品误删）。验证：临时在开局 `host.CreateItem("ratc"/"phea")` 造两个地面物品，日志只有一条 `[ITEMDIFF] full=True items=2`，之后 28 秒零发送；探针已删。

58. 特效快照差分与本地计时：`M2C_War3WorldEffects` 加 `Removed`（`List<long>`）与 `Full`；`War3ServerVisualWorld` 存 `SentEffects`（eid → `War3WorldEffectInfo` 的 MemoryPack 字节，比较时把 `Age/TravelProgress` 置 0，只比其余字段）与 `FullSent`，首次全量、之后只发新增或字段变化的特效，消失的进 `Removed`；`LineMissile/ChainLightning`（Kind 6/7）每 tick 照发（短命、要每帧插值）。没有任何新增/变化/消失且不是首帧时直接 `return`，不再发空包。客户端 `War3VisualWorldComponent` 改存 `Items/AgeBases/AgeClocks`，`WorldEffectBridge` 按 `Full` 清空、合并变化项、按 `Removed` 删除，`AdvanceWorldEffectAges`（每帧由 `SceneSimPresentation.Frame` 调用链路触发）用本地时钟推进 `Age`，所以静态特效只在创建时收一次。`War3ServerVisualWorld.Reset()` 在 `_ExitTree` 与 `War3ServerTreeWorld.Reset()` 一起调用。实测（单进程 26 秒）：空输入时特效消息从每 50ms 一条（约 328 条）降到 17 条，且都是「出现 3 个 / 消失 3 个」这种真实变化。

59. 移动路径事件（已默认开启）：`M2C_War3UnitPath`（11541，`Paths` 里 `War3UnitPathInfo{UnitId,Speed,Points}` 只放单位当前 world X/Z 两个 float，`Finished` 是到达列表）由 `War3ServerPathWorld.Step` 每 50ms 发：对每个 `PlayerId==ViewPlayer && Alive` 且 `unit.Abilities.Move?.ActiveMoverFor(unit.Current)` 有剩余路径的单位发一条位置样本，路径消失连续 8 tick（0.4 秒）才发 `Finished`，静止单位零发送。`War3PathSyncComponent` 的 `Signatures` 现在只当「正在移动」集合用，`Missing` 记连续无路径 tick。`Packages/War3Sim/Scripts/Model/Server/Src/Core/Pathing/Move/CLrPath.cs` 与 `MovementExecution.cs` 首行已标「同名同路径修改」（`RemainingFinePath()` 仍保留但不再用于发送）。客户端 `M2C_War3UnitPathHandler` 每次样本把 `War3UnitPathPlayback` 的 `From=上一样本、To=当前样本、时间=now` 平移一位；`War3GameScene.PathPlayback.cs` 的 `AdvanceUnitPaths` 用 `now-120ms` 在两点间线性插值写 `unit.Position`，`Finished` 后等插值追上最后样本才移除回放。服务端 `War3UnitStateSyncComponentSystem.SendSnapshot` 用 `War3UnitStateSyncComponent.LastPositions` 冻结移动单位的快照位置（第一次进入移动时记下当时位置），所以移动期间位置快照不再发、单位停下后的第一帧快照把真实位置纠回来。实测：一次 Move 客户端 5.2s 到 12.2s 从 26 平滑走到 892（约 125/s），停下时回放移除、位置只回纠 9 世界单位；全量构建 0 Warning、14 秒实跑 exit=0、0 异常、截图 `/tmp/r9.png`。

### 动手前先确认
- `Packages/War3Sim/Scripts/Model/Server/Src` 自 ET 状态同步以来只改过 `Src/Core/NativeOrderTargetVisibility.cs`（玩家级 `CanSee(World,int,Unit)` 提取，Unit 重载转调）、`Src/Core/FogOfWar.cs`（新增 `BuildPlayerFogBits` 导出观察者位图）与 `GameCore/.../War3CombatTooltipStrings.cs`（攻击/护甲 Tooltip 增加「索引 + NamedDisplay」重载，原 Unit 重载转调），首行均已标「同名同路径修改」。其余 Sim 改动只是 `Alive/IsUnderConstruction` 改为 `SimAlive/SimConstructing` 的判定口径。
- 服务端写入的数据组件（`War3Unit*`/`War3Player*`/`War3CommandCard*`/`War3FogSyncComponent`）已在 `Model/Share` 且命名空间为 `ET`；`War3UnitWorldComponent`、`War3ClientUnitSpawnHost`、`War3ClientEventHost`、`War3FogComponent` 仍在 `ET.Client`（ModelView）。
- `SceneSimPresentation.Frame`（`Lifecycle.cs`）已不再遍历 `OpenWC3.World.Units`：它遍历客户端 `UnitComponent` 的 ET 单位同步表现，不再读 `world.Units`；服务端移除单位时 `M2C_War3UnitDespawn.RemovedIds` 会带出被移除的 id，客户端 `HandleEtUnitDespawned` 负责释放表现（视野丢失的 despawn 不带 id，表现保留给迷雾）。单位创建在 `HandleEtUnitSpawned`，服务端 ET 单位由 `War3ServerSimStateWriter` 建删。客户端 `GameCore` 已无 `OpenWC3.Unit` 字段与 `SimOf`，表现渲染全部读 ET。

53. 跨进程部署：`War3Server*` 可跑在独立 OS 进程。开关在 `Packages/War3Unit/Scripts/Model/Share/Net/War3NetMode.cs`（`--war3-server[=端口]`、`--war3-connect=host:port`，静态字段必须 `[StaticField]`）。路由在 `Packages/Core/Model/Share/Actor/FiberRemoteRouter.cs`（`FiberInstanceId → EntityRef<Session>`），`ProcessInnerSenderSystem.SendInner` 命中路由改走 `Session.Send`，因此所有既有 `ProcessInnerSender.Send(...)` 调用点不用改；单机模式路由表为空、行为不变。服务端进程在 `Init.PlayServer` 建 `SceneType.War3Server` 主 Fiber，`FiberInit_War3Server` 在 `War3NetMode.Server` 时挂 `NetComponent(0.0.0.0, port)`；客户端 `War3ClientNet.Connect` 建 `NetComponent(AddressFamily.InterNetwork)` 与 `Session` 并绑定占位 War3Server Fiber 的路由。收到消息的入口是 `NetComponentOnReadInvoker_War3Server`（服务端：`War3ServerNetHost.EnsureClient(session)` 按 `session.Id` 挂七个同步组件并 `FiberRemoteRouter.Bind`，再 `MessageDispatcher.Instance.HandleAsync(session.Root(), 0, message)`）与 `NetComponentOnReadInvoker_Client`（客户端同一个 dispatcher）。客户端仍建一个本地占位 War3Server Fiber 只为 `world.ServerScene`/`Fiber.Id`（`!War3NetMode.RemoteClient` 才挂同步组件）；计时器与状态写入器初始化改在服务端 `War3ServerStartWorld.Start` 里做（`Lifecycle.LoadSimUnits` 的 tick 创建也加了远端判断）。`PacketParser.OuterPacketSizeLength` 改成 4（208 单位快照远超 64KB）。客户端不再有 SimWorld，`TechTree.Source` 必须由客户端自己 `War3ObjectData.Load(GameDataSource)`（`LoadSimUnits` 里），否则 `UnitFactory.Get` 全空、表现单位建不出来。验证：服务端 `Godot --headless --path Launcher -- --war3-server=39999 --run-seconds=40`，客户端 `Godot --path Launcher -- --war3-connect=127.0.0.1:39999 --play=<gmap> --run-seconds=20 --shot=/tmp/x.png@17`；两端日志分别出现 `[NET] 服务端监听`/`[NET] 已连接`，服务端 `Recv: {"CanStep"}`、`tracked=220`，客户端 168 个表现单位、选择/移动下令后 `pea` 位置变化，截图 `/tmp/netF.png`。限制：一个服务端进程目前只承载一个世界（第二个客户端 GameStart 会复用同一 `host`）；多房间/多客户端要按 `session` 分 `WorldHostBridge` 与 SimWorld。

60. 服务端搬进 Packages（2026-12-05）：`Sim/` 目录整体消失，全部 756 个文件进 `Packages/War3Sim/Scripts/Model/`，由 ET.Model 的 `*/Scripts/Model/**` glob 直接编译（不单独建工程），命名空间仍是 `OpenWC3`，不再用 `InternalsVisibleTo`（`War3CombatTooltipStrings` 已改 public，`AssemblyInfo.cs` 删除）；目录按执行方分成 `Server/`（654 个：`Src/{Units,Abilities,Skills,Orders,Events,Items,Components,Resources,Core}` 运行时、`GameCore/L3_Simulation`、`GameCore/L4_Composition`、`JassEconomy`、`Local`）与 `Share/`（101 个：`Adapters`、`Ports`、`Src/Ports`、`Src/Configuration`、`Src/Core` 里的 Vec2/DamageType/TerrainGrid/FogOfWar 等数据与查询、`GameCore/L1_Adapter`、`GameCore/L2_Core`、`L3_Simulation/Simulation/Configuration` 的 War3ObjectData/UnitFactory 等、`GameUiCommand`、`War3CombatTooltipStrings`、`MeleeRules`、`JassGameNatives.Models`），Client 为空（Sim 没有被客户端独占的代码）；ET.Model 的 `NoWarn` 继承原 Sim 的警告集（CS0162/CS0414/CS8632 等），这批文件在 `Launcher/.editorconfig` 里单独关掉 ET0032（Model 禁止普通类）与 CCD001（类循环依赖）两条分析器规则；服务端 30 个文件进 `Packages/War3Server/`，按 ET 分析器约束分层：`Scripts/Model/Share/Server/`（`War3Server*World` 有状态类，static 字段一律 `[StaticField]`、非 static 类 `[EnableClass]`；`WorldHostBridge`、端口、组件、`DoodadPathingOverlays`、`War3ServerTerrainHeight`、`War3ServerSoundTables`、`War3ServerHarvestAbility`、`War3RallyTreeWidget`）、`Scripts/Hotfix/Server/`（15 个 C2M handler 与 `War3ServerMovementTimer`，无字段）。`Packages/package.json` 新增 `War3Server`（level 5，deps Core/Fdf/War3Sim/War3Unit）与 `War3Sim`（level 4，deps Core/Fdf），不再有独立程序集引用。
条 60 的关键约束：ET0004 禁止 Hotfix 程序集里任何非 const 字段（含属性）→ 世界类的静态状态只能放 Model/Share；ET0006 禁止实体类内声明方法；ET0032/ET0015 要求 Model 里的普通类标 `[EnableClass]`、静态字段标 `[StaticField]`；`Send`/`[EntitySystem]` 扩展只在 Hotfix 里，所以 Model 侧发消息改走 `War3ServerRuntime.ClientSender`（`Scripts/Model/Share/Server/War3ServerRuntime.cs`，`IWar3ServerClientSender.Send(Scene,in FiberInstanceId,IMessage)`），Hotfix 的 `War3ServerClientSender` 在 `C2M_War3GameStartHandler` 里安装。
加载分工：服务端自己读 gmap——`WorldHostBridge.Start` 里 `War3Net.IO.Mpq.MpqArchive.OpenFactory ??= OpenWC3.GmapPckReader.Open`（.gmap 是 Godot PCK），`War3ServerStartWorld.BuildDestructableSeeds` 用 `OpenWC3.Game.War3MapDoodads.Load(host.GmapPath)` + `UnitsDestructableData` 表筛可破坏物并 `jass.InitializeDestructables`；`C2M_War3GameStart` 删掉 `Destructables`（MemoryPackOrder 8 留空），客户端 `Lifecycle`/`InteractionsBridge` 的 `BuildDestructableSeeds` 已删，只剩 `GmapPath` 作为「开哪张图」的传输。pck 仍只在客户端 `Platform/Godot/Assets/Assets.cs` 挂载。
验证：`dotnet build Launcher.csproj` 0 error；单机 10 秒 `destructables=1093`、`units=208 starts=12`、0 异常、截图 `/tmp/refactor_shot.png`；跨进程 `--war3-server=39999` + `--war3-connect` 同样 `destructables=1093` 且客户端正常进游戏。

61. Godot 表现层整体搬进 Packages（2026-12-05）：`Launcher/GameCore/`、`Launcher/Generated/`、`Launcher/Platform/` 三个目录消失，`Launcher/` 根只剩 `GlobalUsings.cs`、`Init.cs`、`res/`、`project.godot` 与工程文件。源码按 `*/Scripts/HotfixView/**` 的 glob 直接编进 ET.HotfixView（**不新建工程**）：`Packages/GameCore/Scripts/HotfixView/Client/{L1_Adapter,L2_Core,L3_Simulation,L4_Composition,Net,Generated}`（Generated 含原 `Generated/Fdf|Lighting`），`Packages/Platform/Scripts/HotfixView/Client/Godot`（资源/格式适配）。两个 `AssemblyInfo.cs` 都已删除：`MenuScreenHost`、`FdfBindGen`、`War3CombatTooltipStrings` 改成 public，不再需要 `InternalsVisibleTo`；`MainPackage.txt` 也删了（只有 `.FrameWork` 的 ET.Config/Proto2CS 读它，Launcher 构建与运行都不读，缺失时工具自行跳过）。`Generated/PathingTextureMasks.g.cs` 移到 `Packages/War3Sim/Scripts/Model/Share/Generated/`。`Packages/package.json` 的 `GameCore`（level 5，deps Core/Fdf/War3Sim/War3Unit）与 `Platform`（level 1，deps Core）条目保留，只用于依赖校验。`War3TablesSingleton` 从 ET.Loader 挪到 `Packages/GameCore/Scripts/HotfixView/Client/L1_Adapter/Formats/Tables/`，`Init.cs` 的 CodeTypes 种子改用 `typeof(ET.LogInvoker_Godot).Assembly`；客户端上行 `Send` 走 `Packages/GameCore/Scripts/HotfixView/Client/Net/War3ClientSend.cs` 的 `[StaticField]` 静态委托（在 `Init.BootEt` 里安装，因为 `Send` 扩展在 Hotfix）。**关键坑**：ET.HotfixView.csproj 必须用 `Godot.NET.Sdk/4.7.2`（删掉 `GodotSharp` PackageReference）；用 `Microsoft.NET.Sdk + GodotSharp` 时 Godot 源生成器不参与编译，`_Ready/_PhysicsProcess/_Notification` 全部静默不触发，表现为 HUD 不建、`SendSimGate` 不发、单位不动（ET.GameCore 上一版就栽在这里）。`.editorconfig` 对 `Packages/GameCore/**`、`Packages/Platform/**` 关 ET0032（Model 禁普通类）、CCD001（类循环依赖）、ET0004（Hotfix 禁非 const 字段）、ET0005（Hotfix 只能 static/[EnableClass]）、ET0033（Hotfix 禁 struct）；不要关 ET0015，Hotfix 里的静态字段仍需 `[StaticField]`。验证：`dotnet build Launcher.csproj --no-incremental` 0 Error；单机 10 秒 208 单位、`[HUD] FDF 界面已启用`、截图 `/tmp/hotfixview_shot2.png` 正常（英雄栏/资源栏/命令卡/单位血条齐全）；跨进程 39999 两端各 208 单位、0 异常。

### 下一步（一次只搬一块）
0. 跨进程已通（第 53 条）：下一步按 `session` 分世界支持多客户端/多房间，再考虑把 `War3Server*` 从 Godot 里抽成纯 headless 进程（现在服务端进程仍是 Godot headless）。
1. 移动路径事件已默认开启（第 59 条）：客户端按服务端每 50ms 的位置样本插值（延迟 120ms），移动期间快照位置冻结、停下后一帧纠偏；下一步是把 `M2C_War3UnitPath` 与 `M2C_War3UnitSnapshot` 合并成一条「单位移动样本」，减少每 tick 两条消息的开销。
2. Client 与 Bridge 已无引用（第 52 条）：`Host`/`Session`/`_simHost`/`HostOf` 在 GameCore 归零，`Host.Frame` 由客户端每帧自己跑，`GameplayConfig` 客户端从 gmap 自加载。
3. `M2C_War3UnitSnapshot` 已按单位指纹去重（第 55 条），剩余频繁变化的是回蓝与 Buff/冷却剩余时间（已量化到 0.25s）。

### 验证手法
- 编译：`dotnet build Launcher/Launcher.csproj`；收尾时用 `--no-incremental` 全量过一遍。
- 运行：`RunLauncher.command`，或 `~/Applications/Godot_mono.app/Contents/MacOS/Godot --path Launcher -- --play=<gmap> --run-seconds=N --shot=/tmp/x.png`（`--shot` 不要带 `@秒数`，不会出图；macOS 没有 `timeout` 命令）。用户参数必须放在 `--` 之后。
- 跨进程：先起 `Godot --headless --path Launcher -- --war3-server=39999 --run-seconds=40`，再起 `Godot --path Launcher -- --war3-connect=127.0.0.1:39999 --play=<gmap> --run-seconds=20 --shot=/tmp/x.png@17`；服务端要等客户端发来 `C2M_War3SimGate{CanStep:true}` 才开始步进。
- 搬一块数据域时挂一个临时环境变量开关的探针，日志打「镜像值 vs Sim 值」的 mismatch 计数，再加一次人为扰动（改血量、挂 Buff、删单位）确认镜像真的跟着变，验完删掉探针。只看「0 条 mismatch」不够——镜像可能压根没建，全靠回退 Sim 也能打平。
