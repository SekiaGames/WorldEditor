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
    保存.gmap时将Editor/extract的导出产物（含.godot导入/导出缓存）嵌入，生成可直接交给Launcher运行的完整包。
    单位/可破坏物/技能/效果编辑界面能提供文本形式资源预览的功能。
- Launcher工程：是Godot启动器，是客户端侧的”Godot+对战“删减版。
    1. 加载.gmap地图文件运行游戏。
    gmap文件中包含加载界面、游戏界面的所有资源。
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
    extract.command 用于生成Editor/extract资源与Editor/.godot/extract.pck打包缓存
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

- Extract不再出extract.pck，直接将资源导入到Editor目录。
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

## 工作交接

### 现状
Sim 仍是唯一计算方，由 Server Fiber 的 50ms tick 驱动；每 50ms 读它的结果写进 ET 组件，打包成 M2C 快照发给 Client，表现层读 ET。已搬完的数据域：单位身份、生命/魔法、生产队列、技能冷却、Buff、单位增删（spawn/despawn）、玩家状态（资源/人口/玩家名/同盟关系）、命令卡（单位/建筑按钮槽）、一次性事件（死亡/升级/建造完成/训练完成）、视野裁剪（只同步当前可见单位）。输入域已全部消息化：基础下令/选择/编队/物品/目标阶段/右键世界交互/命令卡都由 C2M 进入 Server 模块执行，客户端不再回调场景（`GameApplier`/`TargetApplier`/`ApplyRemoteGameCommand`/`ApplyRemoteTargetCommand`/`ExecuteGameCommand` 已删除）。命令卡的 Train/Research/Upgrade/Cancel/Revive/Learn/ToggleAutoCast/UseItem/Pawn/Purchase/Stop/Hold/ReturnResources 全部由 `War3ServerCommandWorld.ExecuteGame` 在 Server 的 `Session/Jass` 上执行，Rally 由 `ExecuteTarget` 执行；执行失败的中文提示与错误音改走 `M2C_War3Notice`（11517）。Sim 宿主已落到 Server Scene 的 `War3ServerSimComponent`。剩余：`JassGameNatives` 创建与音频/相机端口仍在客户端构造；客户端 `_simHost` 读取（加载初始化、Jass 查询、音频/闪电/表现辅助）与右键吃树/攻击树、运输/跟随的少量直接 Sim 写入。

### 同步链路（照这个顺序读代码）
1. 采集：`Launcher/GameCore/L4_Composition/Game/Scenes/War3GameScene/War3ServerSimStateWriter.cs` 的 `Step`，由 `War3ServerMovementTick` 每 50ms 驱动；先 `War3ServerSimWorld.Step()` 推进完整 Sim，再由写入器把位置/朝向/生命/队列/冷却/Buff/可见性写进服务端 ET（含建删跟踪）。
2. 转发：`Launcher/Packages/War3Unit/Scripts/Hotfix/Server/Unit/War3UnitStateSyncComponentSystem.cs`。`Track/Untrack` 维护 `SpawnedIds`/`PendingDespawnIds`，`Update` 固定顺序 despawn → spawn → 快照。
3. 客户端写回：`Launcher/Packages/War3Unit/Scripts/HotfixView/Client/Unit/M2C_War3Unit*Handler.cs`。
4. 生命周期：服务端 `War3ServerSimStateWriter.Step` 按完整 Sim 建/删服务端 Unit 并 `Track/Untrack`；客户端镜像只由 Spawn/Despawn 消息建删，两边不要互相代劳。
5. 门面：`Launcher/GameCore/L4_Composition/Game/Presentation/Unit.cs`。`EtVitals`/`EtBuffs` 是 `EntityRef`，单位销毁后自动失效，不用手动清。
6. 玩家状态：`War3ServerPlayerWorld.Step` 采样 → `Hotfix/Server/Player/War3PlayerStateSyncComponentSystem.Update` 发 `M2C_War3PlayerSnapshot` → `HotfixView/Client/Player/M2C_War3PlayerSnapshotHandler.cs`。表现层 `GoldOf/LumberOf/FoodUsedOf/FoodCapOf/PlayerName` 与同盟对话框读 ET，`AreAllied/PlayerAlliance` 与资源转移量仍读 Sim 真值。
7. 命令卡：`War3ServerCommandCardWorld.Step` 用独立 `NativeCommandCardView` 产出 12 槽 → `Hotfix/Server/CommandCard/War3CommandCardSyncComponentSystem.Update` 发 `M2C_War3CommandCard` → `HotfixView/Client/CommandCard/M2C_War3CommandCardHandler.cs`。`BuildCommandEntries` 在 owner/菜单/法术书/刷新模式/选中列表匹配时读 ET，否则调 `War3ServerCommandCardWorld.BuildSlots` 同步产出（客户端不再持有 `NativeCommandCardView` 生产者）；图标/文本/绑定仍由客户端解析。
8. 事件域：`War3ServerEventWorld.Attach` 订阅客户端 Sim `UnitDies/HeroLevel/UnitConstructFinish/UnitTrainFinish`，50ms tick 批量发 `M2C_War3GameEvents` → `HotfixView/Client/Event/M2C_War3GameEventsHandler.cs` → `War3ClientEventHost.Sink`。表现层死亡/完工/训练完成由 ET 事件驱动；逐帧死亡检测与 EventBus 直订已移除。研究完成、建筑升级仍走 `IProductionOutcome`。
9. 输入域：基础下令 `IssueMove/Patrol/AttackMove/Attack/Stop/Hold` 发 `C2M_War3Command`（11509，带 `UnitIds/TargetCreatureId`）→ `C2M_War3CommandHandler` → `War3ServerCommandWorld.ExecuteCommand` 直接操作 Server 组件的 `Session/Jass`。命令卡 `ActivateWorld` 分两类：`ServerKind`（ClearSelection/RecallControlGroup/SetControlGroup/LearnSkill/Stop/Hold/CancelConstruction/Train/ReviveHero/UpgradeBuilding/Research/CancelTraining/ReturnResources）只发 `C2M_War3GameCommand`（11510，带 `SelectedUnitId/Slot/Payload`）→ `War3ServerCommandWorld.ExecuteGame` 在 Server 上执行，本地不执行；其余纯 UI 指令（Back/SelectUnit/OpenBuild/OpenLearnSkills/CancelTargeting/PassiveAbility/cheat）本地处理。UseItem/PawnItem/PurchaseStock/ToggleAutoCast 在各自处理函数里单独发 `C2M_War3GameCommand`；无目标技能与 Rally 走 `C2M_War3TargetCommand`。目标阶段/物品/选择分别走 `C2M_War3TargetCommand`/`C2M_War3ItemCommand`/`C2M_War3Selection`（见 11/13/16）。`ServerKind` 分支发出前先 `CancelPending()`，否则点过有目标指令后又按停止/训练会把待定格留到下一次左键。客户端发送失败不再本地执行，也不再回退本地施放。
10. 视野裁剪：不用 ET AOI 包（其 `IsCanSee` 恒 true，是 MMO 格子模型，不是 War3 迷雾）。Server 50ms tick 用 Sim `NativeOrderTargetVisibility.CanSee(world, ViewPlayer, unit)` + `FogOfWar.IsVisibleForTargeting` + `unit.Hidden` 标记 `VisibleIds`，中立被动建筑额外按 `FogOfWar.IsExplored` 当地标；同步只 spawn/快照可见单位，离开视野只 despawn 保留 `UnitIds`，重新进入再 spawn。客户端 `M2C_War3UnitSpawnHandler` → `War3ClientUnitSpawnHost.Sink` → `HandleEtUnitSpawned` 建表现并重绑 `EtVitals/EtBuffs`；ET despawn 只删客户端镜像，表现保留给迷雾冻结/隐藏。
11. 目标指令：`C2M_War3TargetCommand`（11511）承载 Ability/Build/UseItem/Rally/EntangleGoldMine 的 `SourceUnitId/TargetUnitId/TargetCreatureId/TargetPoint/Payload/Slot`；Handler 直接交 `War3ServerCommandWorld.ExecuteTarget` 在 Server 组件上执行（Ability/Build/UseItem/Rally/EntangleGoldMine），无回退路径。Rally 的 widget 用 `jass.FindDestructable(TargetCreatureId)` 取树、否则 `Unit` 或空点，统一走 `session.SetRallyPoint`。目标拾取仍在客户端完成。
12. 右键世界交互：客户端 `OrderAt` → `ExecuteOrderAt` 完成拾取与分支判断后拆成显式 `C2M_War3Command`（Move/AttackUnit/Transport/Follow/Return/Resume/Repair/HarvestUnit/HarvestTree），`C2M_War3WorldOrder` 已删除。吃树/攻击树仍走客户端 `StartSimTreeAction`。
13. 物品拖拽/拾取：`C2M_War3ItemCommand`（11513）承载 GiveItem/DropItem/SellItem/Pickup 的 `SourceUnitId/TargetUnitId/Slot/TargetPoint/TargetItemId/Queue`；Handler → `War3ServerCommandWorld.ExecuteItem` 用 Server 的 Jass 执行。
14. Sim 宿主：`War3ServerSimComponent`（GameCore，挂在 Server Scene）持有 `WorldHostBridge Host` 与 `CanStep`，是 Host 的唯一持有者（`War3ServerSimWorld` 不再存静态副本，取用走 `HostOf(serverScene)`）；`Create(serverScene,gmapPath)/SetStepGate/Step(component)/Dispose(serverScene)` 只做门面。`War3ServerMovementTimer` 直接从 Server Scene 取组件，把 `Scene` 依次交给 StateWriter、Item、Fog、Player、Card、Event（这几个 `Step` 都只收 `Scene`，不再持客户端的 `War3UnitWorldComponent`）。客户端 `_PhysicsProcess` 不再 `_simHost.Step`，只在加载阶段手动步进一次。
15. 表现状态：`War3UnitVitalsComponent`/`War3UnitStateInfo` 带 `WorkAnimation/Hidden/Invisible/DetectedToViewer/StateFlags`；写入器从 Sim 采集（检测按 `ViewPlayer`），`StateFlags` 用 `War3UnitStateFlags`（Stunned/Snared/Silenced/Disarmed/Ethereal/Invulnerable/Invisible/Channeling）。表现层 `PresentationHidden/PresentationInvisible/PresentationDetectedToViewer/WorkAnimation/Invulnerable/Silenced/Stunned/Ethereal/Flags` 读 ET，`IsDetectedByPlayer`、`Hidden`、`State.Invisible`、`CanMove/CanAttack` 的输入判定仍读 Sim。
16. 选择/控制组：`C2M_War3Selection`（11514）承载 Clicked/Rect/Single/FromGroup/Clear/SetGroup/AddToGroup/RecallGroup 的 SimId 列表与 additive/mouseChannel/group；Handler → `War3ServerCommandWorld.ExecuteSelection` 应用到 Server 的 `Session`。选择状态仍由 Sim `GameSession.Selection` 维护，`OnSelectionChanged` 再投影到 `_selected`；控制组回中选择的相机聚焦用 `_pendingRecallCenter` 在选中变化后补。
17. 选择排序：`War3UnitVitalsComponent`/快照带 `HeroSelectionAge/OccupiedSlots/InventoryCapacity/IsIllusion/IsAnimatedDead/CommandHeroLike`（`HeroSelectionAge` 是英雄获得新旧度，不是 War3 属性）；`Presentation/SelectionOrder` 按 `NativeSelectionOrder` 同规则计算 `Score/Before/SameCommandSubgroup/CommandHeroLike`，`SelectionGroupFrame` 不再用 Sim 排序。选择应用本身仍由 Sim `PlayerSelectionController` 排序。
18. 资源类型：快照带 `MineKind`（Agld/Abgm/Aegm → 普通/闹鬼/缠绕），写入器从 Sim 技能采集；`MinimapUnitView.Classify` 读 `Unit.MineKind`，不再遍历 Sim 技能。
19. 物品状态：`WorldHostBridge.Jass` 暴露给服务端；`War3ServerItemWorld.Step` 每 50ms 枚举 `Jass.ItemEntities`（id/TypeCode/地图坐标/owner/slot/charges/life/cooldown/visible），发 `M2C_War3Items`（11515）→ `M2C_War3ItemsHandler` → 客户端 `War3ItemWorldComponent.Items`。表现层 `Item` 增加 DTO（`State`）模式，位置/持有者/槽位/充能/生命/冷却优先读 ET；`SyncItemViews` 改读客户端组件管理地面节点与消失清理，`Ref` 只作执行句柄。`UnitInventory` 的槽位/容量/数量/空闲格/IndexOf 也优先读 ET；容量用独立 `ItemCapacity`（Jass 实际容量），与选择排序的 `InventoryCapacity`（World 查询，Launcher 恒 0）分开。物品增删/拖拽动作由 `War3ServerCommandWorld.ExecuteItem` 在 Server 上执行。
20. 物品加成数值：快照带 `DamageBonus/Armor`（来自 Sim `sim.DamageBonus/sim.Armor`），`Ui.DescribeUnit` 的攻击/护甲显示读 ET；单位详情面板的详细分解见 24，也不再接收 Sim 单位。
21. 可展示技能列表：快照带 `War3AbilityStateInfo`（Rawcode/Name/Level/Learnable/Passive），过滤口径与 `Ui.AbilityText` 一致；客户端 `War3UnitAbilityListComponent` 由 Handler 写入，`Ui.AbilityText` 读 ET（未收到快照时回退 Sim）。
22. 技能美术：快照带 `War3UnitVisualEffectInfo`（Kind/Key/ModelPath/Attachment/Art/AttachmentIndex/Age），写入器采集 Buff 视觉与技能常驻美术；客户端 `War3UnitVisualEffectComponent` 由 Handler 写入，表现层用 `string.Intern` 稳定 key 绘制；`CollectBuffVisuals/CollectPersistentArts` 只读 ET，不再遍历 Sim 技能。
23. 空闲/幻象：快照带 `IdleOrder`（当前订单为空或 Stop），`IdlePeonFrame` 读 ET；`IllusionPresentation.AllianceQuery` 由场景注入 `AreAllied`，不再读 Sim World 的 `PlayerAllianceQuery`。
24. 单位详情面板：快照带面板显示值 `PanelAttackMin/Max/Bonus/PanelHasWeapon/PanelAttackType/PanelDefenseType/PanelArmorValue/PanelArmorBonus/PanelHeroXpRatio/PanelHeroMaxLevel/PanelHeroPrimary/ItemStrength/ItemAgility/ItemIntelligence/PanelResourceAmount/PanelShowGold/PanelInfoPanelNamed`；`War3ServerSimStateWriter.WritePanelStats` 用与旧面板相同的 Sim 公式算好攻击/护甲（含英雄主属性、物品、攻击修正器），客户端 `UnitInfoPanelFrame.Update(Unit,War3UiSkin,techLevel)` 只读 ET 与 `TechTree` 表数据渲染，Buff 图标/提示也只读 ET；攻击/护甲 Tooltip 改走 `War3CombatTooltipStrings` 的索引+`NamedDisplay` 重载。
25. 战争迷雾：`War3ServerFogWorld.Step` 每 50ms 用 `FogOfWar.BuildPlayerFogBits` 取观察者的可见/已探索位图（1 bit/格）发 `M2C_War3FogSnapshot`（11516）→ `M2C_War3FogSnapshotHandler` → 客户端 `War3FogComponent`；`FogViewBridge` 不再持有 `OpenWC3.FogOfWar`，由 ET 位图做 `IsVisible/IsExplored/BuildTargetData`（渲染用的 255/128/0 由本地开关合成），场景每物理帧 `SyncFogFromEt`。`FogOfWar.BuildPlayerFogBits` 是本工程新增的导出接口。

26. 通告通道：服务器执行指令失败时的中文提示与错误音效走 `War3ServerNoticeWorld.Hint/Sound/Purchase` → `M2C_War3Notice`（11517，`Kind/Text/Payload/SubjectId`）→ `M2C_War3NoticeHandler` → `War3ClientNoticeHost.Sink` → 场景 `HandleServerNotice`；`Hint` 进 `_hud.SetHint`，`Sound` 进 `PlayUiSound`，`Purchase` 按 `SubjectId` 找回商店表现单位后走 `ShowPurchaseResult(shop,Payload,Text)`，文案与错误音仍由客户端用本地 `UnitFactory/ItemCatalog` 生成。已接通告的失败点：生产（含 `InterfaceError` 错误音与「已在 x/y 个建筑开始」汇总）、取消生产、取消建造（金矿占住另行提示）、复活英雄、学技能（没有技能点 / 需要英雄等级）、施法、建造、物品用/丢/卖、商店购买。商店购买由 `War3ServerCommandWorld.PurchaseStock` 以 `GetStockView` 的 `IsUnit` 为唯一依据选择 `PurchaseUnit`/`PurchaseStock`，买方用 `requester`（`message.PlayerId`，缺省回落 `session.LocalPlayerId`），receiver 传 null 由 Sim 自己找。
27. 请求方身份：五个 C2M 消息都带 `PlayerId`（缺省 -1，客户端填 `ViewPlayer`），服务端 `Requester(session,message.PlayerId)` 得到请求方；源单位一律过 `World.CanControl(unit,requester)`（`FindControlled`/`CommandUnits`），命令卡指令另过 `CanControl(...,advanced:true)`，`IssuePlayerTrain/Research/Upgrade/ReviveHero` 的第一个参数传 `requester` 而不是建筑主人。选择类消息不过控制检查（要能点敌人看）。

### 动手前先确认
- `Sim/ClientSrc` 自 ET 状态同步以来只改过 `Src/Core/NativeOrderTargetVisibility.cs`（玩家级 `CanSee(World,int,Unit)` 提取，Unit 重载转调）、`Src/Core/FogOfWar.cs`（新增 `BuildPlayerFogBits` 导出观察者位图）与 `GameCore/.../War3CombatTooltipStrings.cs`（攻击/护甲 Tooltip 增加「索引 + NamedDisplay」重载，原 Unit 重载转调），首行均已标「同名同路径修改」。其余 Sim 改动只是 `Alive/IsUnderConstruction` 改为 `SimAlive/SimConstructing` 的判定口径。
- 服务端写入的数据组件（`War3Unit*`/`War3Player*`/`War3CommandCard*`/`War3FogSyncComponent`）已在 `Model/Share` 且命名空间为 `ET`；`War3UnitWorldComponent`、`War3ClientUnitSpawnHost`、`War3ClientEventHost`、`War3FogComponent` 仍在 `ET.Client`（ModelView）。
- `SceneSimPresentation.Frame`（`Lifecycle.cs`）已不再建单位：只遍历 `OpenWC3.World.Units` 维护 `_simById`、同步已有表现、删除消失单位。单位创建在 `HandleEtUnitSpawned`，服务端 ET 单位由 `War3ServerSimStateWriter` 建删。剩余 client Sim 读取点只在下令/经济/商店/交互等动作执行桥（`SimOf/_simUnitByPresentation`），表现渲染已无直接 Sim 读取。

### 下一步（一次只搬一块）
1. 把右键吃树/攻击树、运输、跟随剩下的客户端 Sim 写入改成 C2M 订单：`InteractionsBridge.cs` 的 `StartSimTreeAction`/`ApproachSimTree`/`TryIssueSimTransport`/`StartSimFollow`、`War3CommandInteractionComponent.cs:332` 的 `Session.Follow`。树动作要新增订单种类，接近点由 Server 用 `SimUnit.Pos` 与树的 `Vec2` 自算。
2. 把 `JassGameNatives` 创建与音频/相机端口移入 Server。注意 `IAudioPort.Start` 返回句柄、`IsPlaying/GetDuration/TryGetSoundParams` 与 `ICameraPort.Target/Position/Bounds/Margins/GetField` 是同步查询，不能直接换成 M2C：Server 侧先自己分配句柄并缓存查询值，把 `Start/Stop/SetVolume/SetPosition/PlayMusic/PlayUiSound/SetShake/PanTo` 这类单向调用改成 M2C，客户端 `AudioPortBridge`/`SceneCameraPort` 退化为执行端。
3. 客户端 `_simHost` 只剩加载初始化与 Jass 查询，逐步改为 Server 初始化消息 + ET 查询。

### 验证手法
- 编译：`dotnet build Launcher/Launcher.csproj`；收尾时用 `--no-incremental` 全量过一遍。
- 运行：`RunLauncher.command`，或 `Godot --path Launcher -- --play=<gmap> --run-seconds=N --shot=/tmp/x.png@秒数`。用户参数必须放在 `--` 之后。
- 搬一块数据域时挂一个临时环境变量开关的探针，日志打「镜像值 vs Sim 值」的 mismatch 计数，再加一次人为扰动（改血量、挂 Buff、删单位）确认镜像真的跟着变，验完删掉探针。只看「0 条 mismatch」不够——镜像可能压根没建，全靠回退 Sim 也能打平。
