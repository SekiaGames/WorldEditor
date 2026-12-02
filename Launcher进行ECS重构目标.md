# Launcher ET/ECS 与状态同步（StateSync）渐进式改造分析

## 1. 现状盘点与架构定位

### 1.1 Launcher 当前架构基线

| 层级 | 目录 / 程序集 | 现状特征 | 状态同步改造的核心缺口 |
| :--- | :--- | :--- | :--- |
| **Sim 模拟层** | `Launcher/Sim/` (`Launcher.Sim`) | 纯 C#（`net8.0`，零 Godot 依赖），包含 `ClientSrc`（`World`、`Unit`、`GameSession`、`TerrainGrid`、`CollisionSystem`、`CProximityMap`、`FogOfWar`）、`JassEconomy`（66 个 partial 文件）、`Ports`/`Adapters`。可通过 `Sim/Runner/Program.cs` 无头运行。 | 1. 当前直接被客户端 `War3GameScene` 同进程直调，缺少网络协议边界与状态变更收集（Dirty/Delta Snapshot）输出口。<br>2. `World.TickSeconds = 0.05f`（20Hz），在状态同步下应作为**服务端权威模拟频率**，而不是客户端本地独享步进。 |
| **Godot 表现层** | `Launcher/GameCore/` (`Launcher`) | `War3GameScene`（33 个 partial 文件）通过 `WorldHostBridge` 直接持有 `SimWorld`、`GameSession` 与 `JassGameNatives`。`SceneSimPresentation` 每帧直接读取 `world.Units` 同步 `UnitSceneComponent`。 | 1. **输入与状态直连**：`Input.cs`/`Commands.cs`/`Ui.cs` 直接调用 `Session.Move`、`Jass.IssuePlayerTrain` 等修改 Sim，且命令卡/HUD/选中框直接读取 `OpenWC3.Unit` 内部对象引用。<br>2. **没有 C/S 边界**：客户端与模拟层共享内存对象，无法拆分到远端 Server。 |
| **ET 框架底座** | `Launcher/Packages/` & `Init.cs` | 已引入 `ET.Core`、`ET.Model`、`ET.Hotfix`、`ET.ModelView`、`ET.HotfixView`、`ET.Loader`、`Mathematics`、`MemoryPack`、`SourceGenerator`，以及状态同步配套包 `cn.etetet.statesync`、`cn.etetet.aoi`、`cn.etetet.move`、`cn.etetet.unit`、`cn.etetet.spell`、`cn.etetet.numeric` 等。<br>`Packages/Directory.Build.props` 已明确设定：**`客户端代码固定ClientServer模式，玩家可以本地单机、好友联机(房主扮演服务端)、云服务器联机`**。 | 1. `Init.cs` 的 `BootEt()` 启动了 `ET.World` 和 `FiberManager`，但未接入 `War3GameScene`。<br>2. `ET.Model.csproj` 与 `ET.Hotfix.csproj` 目前用 `Exclude="...*/Scripts/Model/Server/**/*.cs"` 排除了 Server 代码，**`ClientServer` 模式的 Server Fiber 尚未真正启用**。 |

### 1.2 参考工程可复用经验（`test/ET` & `test/SekiaWorld`）

1. **ET 状态同步（StateSync）与 ClientServer 双端一体架构**：
   - **权威在 Server，表现和输入在 Client**：Client 不运行权威逻辑，只将玩家输入通过网络/进程内通道发送给 Server（`C2M_*`）；Server 执行权威逻辑后，通过状态同步协议与事件下发给 Client（`M2C_*`）。
   - **三模式统一（`ClientServer`）**：
     - **本地单机**：同一进程内同时启动 `Client Fiber` 与 `Server Fiber`，通过 ET `FiberManager` 进程内消息直投通信，逻辑与联机完全一致。
     - **好友联机（房主扮演服务端）**：房主本地启动 `Client Fiber + Server Fiber`（开放网络监听），其他玩家仅启动 `Client Fiber` 连入房主。
     - **云服务器联机**：云端独立部署无渲染的 Server 进程（`Launcher.Sim` 本身零 Godot 依赖，天然可直接运行在纯 .NET 服务端进程中），所有玩家仅启动 `Client Fiber`。
   - **AOI 与按需同步（`cn.etetet.aoi`、`cn.etetet.move`）**：Server 维护完整的实体与视野状态，仅向各个 Client 同步其可见区域/有权限感知的单位状态与移动轨迹，从架构上杜绝客户端透视战争迷雾或内存改数据作弊。
2. **`test/SekiaWorld` 的 Godot + ET 工程化落地**：
   - **分层与节点反向注入**：`Core -> Loader -> Model/ModelView -> Hotfix/HotfixView`；`Init._Ready()` 通过 `GlobalComponent.RootNode = this` 将 Godot 根节点注入 `Loader` 层，避免底层程序集反向引用顶层工程。
   - **NativeAOT 兼容**：`Launcher.csproj` 与 `SekiaWorld.csproj` 均已启用 `PublishAot=true`，ET 的 `SourceGenerator` 与 `MemoryPack.Generator` 在编译期生成代码，新增协议与组件需严格遵循编译期生成规范。

---

## 2. 状态同步下的核心架构设计

### 2.1 核心定位：Server 托管 `Sim`，Client 只做输入与镜像表现

与帧同步不同，**状态同步无需引入 `cn.etetet.lockstep` / `lsentity` / `truesync`，也无需强求跨端浮点确定性与状态回滚**。核心职责划分如下：

- **Server 端（ET Server Fiber + `Launcher.Sim`）**：
  - 保留 `Sim/ClientSrc` 与 `Open-Warcraft3` 的源码对齐资产，**不把 `Sim` 内部拆碎**，而是将 `SimWorld` + `JassGameNatives` + `GameSession`（按 `PlayerId` 隔离多玩家）封装为 Server `Map` 场景的核心仿真驱动器。
  - 以固定 **20Hz（50ms/tick）** 推进 `SimWorld.Step()`，消费从各 Client 收到的输入指令。
  - 每次步进后，提取本帧产生的**状态增量（单位增删、位置/朝向/HP/MP/状态位/动画/变形、玩家资源/人口、建造/训练进度）**与**瞬态事件（特效、弹道发射/命中、伤害飘字、音效、聊天/胜负）**，按玩家视野（`FogOfWar`）过滤后打包为 `M2C_*` 消息下发给对应 Client。
- **Client 端（ET Client Fiber + Godot `GameCore`）**：
  - **不再运行 `SimWorld.Step()`**，也不持有 `JassGameNatives`。
  - **仅保留只读静态数据**：地图地形几何（`TerrainData`）、物编表（`War3ObjectData` / `SlkTables`）留在客户端，用于本地渲染地形、单位模型加载、建造放置网格预览、鼠标射线拾取与命令卡图标/文本查表。
  - **输入上行 + 本地轻反馈**：玩家点击地面移动、攻击、施法、训练时，Client 立即播放本地点击音效/地面指示圈（`CommandMarkerRenderer`）保证操作跟手，同时发送 `C2M_*` 指令给 Server，等待 Server 下发权威状态后驱动单位真正移动/扣血/出兵。
  - **镜像实体与平滑插值**：Client 维护轻量级的镜像实体（`ClientUnit` / `LSUnitView` 对应现有的 `Unit` 表现层数据 + `UnitSceneComponent`），在 Godot `_Process(delta)` 中对 Server 20Hz 下发的位置、朝向、飞行高度做**插值平滑与延迟纠偏**。

### 2.2 必须遵守的项目约束（`AGENTS.md`）

1. **保住 `Sim/ClientSrc` 与客户端对齐**：所有对战逻辑（寻路、碰撞、技能、伤害、采集、建造、JASS 经济）继续留在 `Sim` 内并保持与 `Open-Warcraft3` 同名同逻辑；ET 负责外层的网络通信、房间/场景生命周期、状态同步分发与客户端表现层 ECS 组织。
2. **单一数据源**：配置表（`Generated/Tables`、`War3ObjectData`）与核心枚举由 `Sim` / `Extract` 导出提供唯一定义，Client 表现层只引用、不复制。
3. **渐进式演进**：每个阶段都必须保持 `RunLauncher.command` 可进图运行、`Sim/Runner` 可无头回归验证。

---

## 3. 渐进式改造四阶段路线

### 阶段 0：启用 ET `ClientServer` 模式与双 Fiber 基础设施

- **目标**：打通 `Launcher` 进程内“Client Fiber + Server Fiber”的通信链路，为后续将 `Sim` 迁入 Server Fiber 铺平道路。
- **具体动作**：
  1. **放开 Server 代码编译**：修改 `Launcher/Packages/ET.Model.csproj` 与 `ET.Hotfix.csproj`，按 `ClientServer` 模式（参考 `SekiaWorld/Scripts/Hotfix/Hotfix.csproj` 的条件编译方式）纳入必要的 `Server` 层框架代码，支撑同进程内嵌服务端。
  2. **接入 `GlobalComponent` 与场景 Fiber**：参考 `SekiaWorld`，在 `Init._Ready()` 中完成 `GlobalComponent.RootNode` 注入，由 ET 场景管理器创建 `Client` Fiber 与（单机/房主模式下的）`Server` Fiber，使 `War3GameScene` 的加载与销毁受 ET `Scene` 生命周期管理。
  3. **定义基础对战协议（`Proto`）**：使用 `[MemoryPackable]` 定义初始握手与帧状态同步消息骨架（如 `C2M_PlayerCommand`、`M2C_WorldSnapshot`、`M2C_UnitDelta`、`M2C_GameEvents`）。
- **验收标准**：`Launcher` 在 Debug 与 `ExportRelease`（NativeAOT）下均能正常编译启动，`Client Fiber` 与 `Server Fiber` 可在进程内完成异步 RPC/消息收发。

---

### 阶段 1：输入上行与服务端驱动闭环（切断直连）

- **目标**：把 `War3GameScene` 对 `Sim` 的所有**写操作**改为 `C2M` 消息发送给 Server Fiber；`SimWorld` 仅在 Server Fiber 中运行，并通过镜像同步驱动客户端表现。
- **具体动作**：
  1. **封装玩家输入指令（`C2M_PlayerCommand`）**：
     - 梳理 `War3GameScene/Input.cs`、`Commands.cs`、`QuickCast.cs`、`ShopBuyer.cs`、`Ui.cs` 中所有修改 Sim 的入口，收口为强类型指令（仅携带 `PlayerId`、命令类型、`SimulationId` 列表、目标点 `Vec2`、目标 `SimulationId`、Rawcode）：
       - 移动/攻击移动/巡逻/停止/保持位置/智能右键
       - 施放技能（无目标/点目标/单位目标）、切换自动施法
       - 建造建筑、训练单位、取消队列、购买/使用/丢弃物品、设置集结点
       - 联盟/共享视野/资源转移、聊天指令与秘籍
     - **选区（Selection）分层**：本地框选/点击选区、编队（`Ctrl+1..9`）可先保留在客户端本地（仅用于客户端 UI 与决定发包时携带哪些 `SimulationId`），大幅减少无意义的网络交互与延迟感；仅在 `C2M` 指令中附带选中的 `SimulationId[]` 交由 Server 校验控制权（`CanControl(unit, playerId)`）。
  2. **将 `WorldHostBridge` 迁入 Server Fiber**：
     - `SimWorld` 与 `JassGameNatives` 仅由 Server Fiber 持有和初始化，Server Fiber 以固定 `50ms`（20Hz）定时器驱动 `World.Step()` + `Jass.Tick()`。
     - Server Fiber 收到 `C2M_PlayerCommand` 后，校验该玩家对目标单位的控制权与资源/合法性，再调用 `GameSession` / `JassGameNatives` 执行。
  3. **建立初始状态同步通道（`M2C_StateSync`）**：
     - 阶段 1 先实现**轻量全量/全活跃列表镜像同步**（验证链路优先）：Server 每次 `Step()` 后，将变化单位的快照数据（`SimulationId`、TypeId、Team、Pos、Facing、FlyHeight、Life/MaxLife、Mana/MaxMana、Alive、AnimationTag、BuildingProgress 等）与本帧事件（特效、弹道、飘字、死亡、音效）打包下发给 Client。
     - Client 的 `SceneSimPresentation` 不再直接引用 `OpenWC3.Unit`，改为消费 `M2C_StateSync` 数据包来驱动 `UnitSceneComponent` 和 HUD。
- **验收标准**：
  - 客户端 `GameCore` 中不再出现对 `OpenWC3.World`、`GameSession`、`JassGameNatives` 的直接写调用。
  - 单机模式下通过 `Client Fiber -> Server Fiber -> Client Fiber` 闭环可完整游玩一局对战。

---

### 阶段 2：ET ECS 表现层拆解与客户端平滑插值

- **目标**：参考 `SekiaWorld` 的 `ModelView`/`HotfixView` 架构拆解 `War3GameScene`，并解决状态同步下的“20Hz 移动顿挫”与“本地交互依赖 Sim 对象”问题。
- **具体动作**：
  1. **拆解 `War3GameScene` 为 ET Client View 组件**：
     - 将 33 个 partial 文件按职责拆分为挂载在 Client `Scene` 下的 ET 组件：
       - `ClientUnitManagerComponent` + `ClientUnit`（替代 `_allUnits` 与 `_simUnitByPresentation`，作为客户端纯数据镜像实体）
       - `UnitViewComponent`（包装 `UnitSceneComponent`，负责模型、动画、血条、选择圈）
       - `FogViewComponent`（接收 Server 下发的迷雾掩码字节数组并喂给 `FogOfWarRenderer`）
       - `HudViewComponent`（接收 Server 下发的资源、人口、英雄状态、命令卡可用性/CD 快照）
       - `InputViewComponent` / `CameraViewComponent` / `AudioViewComponent`
  2. **客户端插值与本地预表现**：
     - **移动与旋转插值**：`ClientUnit` 缓存最近两次收到的 Server 状态（`PrevPos`/`TargetPos`、`PrevFacing`/`TargetFacing`），在 Godot `_Process` 中做平滑插值；若与服务器偏差过大（如传送 `TeleportVersion` 变化）则瞬移对齐。
     - **本地即时反馈**：点击移动/攻击时，Client 不等待 Server 回包即刻在本地播放地面指令光圈与单位确认语音（`AckSound`），消除操作粘滞感。
  3. **切断 UI/拾取对 `OpenWC3.Unit` 的只读依赖**：
     - 把命令卡构建（`BuildCommandEntries`）、背包展示、建造进度等所需字段全部纳入 `ClientUnit` 同步镜像，使客户端彻底脱离 `Launcher.Sim` 的运行时实例（仅保留静态表/数据结构引用）。
- **验收标准**：`War3GameScene` 瘦身为极薄的 Godot 宿主入口；客户端表现层完全运行在 ET `ModelView`/`HotfixView` 体系下；60/144fps 下单位移动、转身、飞行视觉平滑。

---

### 阶段 3：增量同步（Delta）、AOI 视野过滤与带宽优化

- **目标**：将阶段 1 的“全量镜像同步”优化为生产级状态同步，支持多玩家低带宽联机并防止透视作弊。
- **具体动作**：
  1. **脏标记与增量压缩（Delta Sync）**：
     - 利用 `Sim` 现有的 `UnitVersion`、`UnitCollectionVersion`、`TeleportVersion` 等版本号机制，仅在单位位置移动、血蓝变化、订单/动画切换时才将该字段打包进 `M2C_UnitDelta`。
     - 低频数据（玩家金木/人口、科技升级、联盟关系、命令卡冷却、英雄经验/等级）改为**事件驱动推送**，不随高频位置包每帧重复发送。
  2. **基于战争迷雾的 AOI 视野过滤（防作弊）**：
     - Server 端在打包 `M2C` 同步数据时，查询 `World.FogOfWar` 对目标玩家 `playerId` 的可见性：
       - 对该玩家处于**战争迷雾不可见**的敌方单位，**不向该 Client 下发其位置与实时状态**（建筑仅在首次探明时下发一次静态记忆快照，单位离开视野则通知 Client 进雾冻结或隐藏）。
       - 敌方技能特效、地面提示仅在目标点对该玩家可见时下发。
  3. **合并与限流**：高频弹道（`Projectile`）可由 Server 仅下发“发射事件（起点、目标/方向、速度、弹道模型）”与“命中事件”，由 Client 本地插值飞行轨迹，大幅降低包体大小。
- **验收标准**：双人/多人对局下单向同步带宽可控；抓包/内存检查确认敌方未进入视野的单位坐标不会下发到客户端。

---

### 阶段 4：独立 Server 部署与三模式联机验证

- **目标**：打通“本地单机 / 好友联机（房主）/ 云服务器联机”三种运行模式。
- **具体动作**：
  1. **房主联机（Host-Client）**：房主启动内嵌 `Server Fiber` 并监听 KCP/WebSocket 端口，其他玩家通过 IP/房间号以纯 `Client Fiber` 连入。
  2. **独立云端 Server 进程**：利用 `Launcher.Sim` 零 Godot 依赖的特性，构建纯 .NET 控制台 Server 入口（可复用 `Sim/Runner` 的无头加载逻辑解析 `.gmap`、初始化 `TerrainGrid` 与 `War3ObjectData`），在无图形界面环境下托管多局对战。
  3. **断线重连**：状态同步天然支持断线重连——Client 重连后，Server 直接下发当前 `SimWorld` 的全量快照（仅包含该玩家可见单位 + 己方状态 + 已探索迷雾掩码），无需像帧同步那样从第 0 帧快进追帧。
- **验收标准**：同一套游戏逻辑与协议可无缝运行于单机、房主局域网联机、独立云服三种模式，断线重连后画面与状态瞬间恢复一致。

---

## 4. 关键风险与规避建议

| 风险点 | 具体表现 | 规避策略 |
| :--- | :--- | :--- |
| **命令卡与 UI 深度依赖 `Sim` 内部状态** | `War3GameScene/Ui.cs` 与 `EconomyBridge.cs` 目前直接查询 `JassGameNatives` 与 `OpenWC3.Unit.Abilities` 生成命令卡和提示文本，直接剥离会导致 UI 大面积失效。 | 在阶段 1–2 采用**客户端镜像 + 本地静态查表**：Server 只同步精简的状态位（技能等级、当前 CD 截止时间戳、可用性掩码、资源/人口数值），客户端用本地 `War3ObjectData` 拼装图标与 Tooltip。 |
| **状态同步下的“输入延迟感”** | RTS 高频右键点击若每次都等 RTT 往返才给反馈，玩家会觉得卡顿。 | 区分**表现反馈**与**权威状态**：点击地面光圈、选中框切换、单位确认语音（`Ack`）在 Client 本地即刻触发；移动/攻击等权威行为等待 Server 下发状态并配合短时插值。 |
| **NativeAOT 裁剪导致网络协议/System 丢失** | `Launcher.csproj` 开启了 `PublishAot=true`，新增协议与 ET 组件若未被 SourceGenerator 扫描或被 Trimmer 裁掉，Release 导出会运行时报错。 | 所有跨端协议（`C2M_*`/`M2C_*`）统一放在 `ET.Model` 下并标注 `[MemoryPackable]`，在 `Launcher.csproj` 的 `TrimmerRootAssembly` 保留相关程序集。 |
| **在状态同步下误做冗余确定性改造** | 投入大量精力去把 `Sim/ClientSrc` 的 `float` 改成 `TrueSync.FP` 或写全量世界回滚，收益极低且破坏客户端源码对齐。 | 明确放弃帧同步回滚与定点数改造，将精力集中在 **Server 权威校验、AOI/迷雾过滤下发、增量协议设计与客户端插值** 上。 |
