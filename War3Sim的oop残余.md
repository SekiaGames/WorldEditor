# War3Sim 的 OOP 残余（Launcher）

本文只记录**还没做完**的 ECS 收口任务；已完成的批次（数值单一来源、场景状态拆分、视图实体化、EventBus 划界、FDF 抽包）已从列表移除。

## 1. 判断标准

1. **状态**必须是字段。Entity 只放数据，系统放在 `Hotfix`/`HotfixView` 等松耦合包，用 `[EntitySystemOf]` 挂载。
2. **行为**必须是静态方法。Entity 上不写成员方法，用 `_System` 类放逻辑，调用方写 `UnitSystem.Move(unit, p,d)` 或 `unit.Move(p,d)`（World 包静态扩展 + `[EntitySystemOf]`）。
3. **消息和服务**按 ET：消息用 `using ET;` 接口 + `MemoryPackObject`；服务走 `[EntitySystemOf]` 声明周期。
4. 客户端固定 ClientServer 模式，只保留 TCP、状态同步、Gate；不使用 Router/ActorLocation/Bson。

## 2. 豁免分类

| 分类 | 处理 | 说明 |
| --- | --- | --- |
| JASS 镜像（引擎名/字段，`ab_speed`、`HeroSkill`、`hpea` 等） | 豁免 | 保证 `.gmap`、`.slk/.w3a`/`war3map.j` 内部一致性 |
| JASS 运行时（`war3map.j` 执行、native 调度） | 豁免 | 玩家地图脚本语义不可改写 |
| 第三方插件（ET 框架 `test/ET/Packages`、FDF、Core 框架、ET 行为树） | **不动** | 用户明确：偏向第三方插件，不改 ET 原有内容 |
| message 结构（`M2C_*`、`C2M_*`、`war3API.d.ts`） | 豁免 | 协议结构，OOP 形状是 DLL 兼容要求 |
| 吹特效自由气球（`NOW`/`NEXT`/`AttackType` 等） | 豁免 | 与计时器/运行时频率耦合，无状态 |

## 3. 基线（2026-12-11 实测）

| 指标 | 数值 |
| --- | --- |
| `[EnableClass]` 类型 | 100（War3Sim 44 / ModelView 表现 19 / UI 18 / Fdf 5 / DTO 5 / Core 3 / 其它 3） |
| `[EntitySystemOf]` 文件 | 205（Hotfix 95、ModelView 73、Model 22、HotfixView 9、Core 6） |
| `[StaticField]` | 393 |
| `EventBus.Fire/On` 引用 | 73 |
| `War3UnitBridge.Find(` / `FindUnit(` | 1 / 0 |
| `.Find(` | 29（Hotfix 1、Model 14、ModelView 14） |
| 客户端 `Unit` | 649 行三段 partial、16 个行为方法、2 处 `new Unit`、51 处 `unit.` 调用 |
| 分析器 | CCD001 全量开（仅 `[Packages/Model/**/War3Sim/**]` 豁免）；ET0010/ET0011/ET0014/ET0015/ET0024 逐次构建全开；无 `[AllowEntityMember]`/`[EnableAccessEntiyChild]`/文件级豁免 |

## 4. 当前状态（2026-12-11 17:12）

War3 逻辑相关 OOP 文件已整体迁出到 `/Volumes/Data/Work/WorldEditor/OOP备份/`（1075 个 `.cs`，目录镜像 `Packages/` 路径，`README.md` 为清单）：

| 迁出目录/文件 | 文件数 |
| --- | --- |
| `Packages/Model/Server/War3Sim` | 895 |
| `Packages/Model/Share/War3Sim` | 97 |
| `Packages/Model/Share/War3Unit` | 47 |
| `Packages/ModelView/Client/GameView/Scenes/War3GameScene` | 36 |
| ModelView 其余 OOP 单文件（`Unit.cs`、`UnitSceneComponent.cs`、`War3Camera.cs`、`ItemView.cs`、UI 对话框等） | 24 |

`Launcher/.editorconfig` 现在只剩 `root = true`，CCD001 的 War3Sim 豁免已删除。Launcher 当前 `dotnet build` 有 326 个编译错误（预期内，用户已确认接受短期失败）：主要集中在 `Packages/Model/Share/War3Server`（WorldHostBridge 等）、`Packages/ModelView` 的 ECS 系统对 `War3Sim`/`War3Unit` 类型的引用。

迁回顺序（按依赖倒序，每步迁移后修正引用再进下一步）：

1. `Model/Share/War3Unit`（消息/DTO，无行为依赖）；
2. `Model/Share/War3Sim/GameCore`（配置表：`War3ObjectData`、`War3CustomObjectData`、`TerrainGrid`、`EventContext`）；
3. `Model/Server/War3Sim/Src/Core`（路径/战斗镜像：`World`、`CPoPos`、`Pyramid`、`UnitMotion` 等）；
4. `Model/Server/War3Sim/Src/{Units,Orders,Abilities,Resources,JassEconomy}`（按依赖逐个迁）；
5. ModelView 视图层（`Unit`、`War3GameScene` 等按 T1–T5 的 ECS 范式重写，不再原样迁回）。

## 5. 任务列表（剩余）

### T1 `War3GameScene` 三个宿主接口拆分（最高优先）

`Packages/ModelView/Client/GameView/Scenes/War3GameScene/Lifecycle.cs:23` 仍是 `[EnableClass] public sealed partial class War3GameScene : ET.Client.ILoadingHost, ET.Client.IGameHudHost, ET.Client.ILauncherGameView`，只带 1 个实例字段 `public ET.EntityRef<ET.Scene> ClientScene`，其余是 `State.X` 转发方法。

- 目标：删三个接口，宿主能力改为 `War3SceneStateViewSystem` 上的静态挂载点；`War3GameScene` 字段归零后取消 `[EnableClass]` 并删除该类（36 个 partial）。
- 验收：`grep -rn "ILoadingHost\|IGameHudHost\|ILauncherGameView" Packages` 只剩定义处；build 0 error；冒烟通过。

### T2 `UnitSceneComponent` 并回 `UnitVisualComponent`

`Packages/ModelView/Client/GameView/Presentation/UnitSceneComponent.cs:11` 字段只剩 `Owner` + 三个 `EntityRef`（`_visualRef`、`ModelEvents`、`Ribbons`），行为全转发。

- 目标：`Owner` 与三个 `EntityRef` 迁进 `UnitVisualComponent`，`Unit.View` 调用点直接走 `UnitVisualComponent`，删除 `UnitSceneComponent` 与 `[EnableClass]`。
- 验收：`grep -rn "UnitSceneComponent" Packages` 为 0；build 0 error；冒烟通过。

### T3 客户端 `Unit` 本体实体化（大项，T1/T2 之后单独立项）

量化见 §3。换 `Entity` 要同时做：

1. 16 个行为方法（`DistanceTo`、`Is(Classification)`、`HasSharedVisionWith`、`IsDetectedByPlayer`、`ApplyAnimationProperties`、`HasState` 及状态快捷属性）迁 `UnitSystem`；
2. `Vitals` 兜底属性族（`Armor`、`PanelAttackType`、`Carry*`、`Gold` 等）改字段 + 同步，否则 `Vitals != null` 分支全部失效；
3. `War3UnitBridge.AddUnit` 改 `AddChild`，视图销毁时统一回收。

- 预估 3–5 天；`Unit` 被 HUD、选择、命令、镜头跟随同时读取，冒烟回归面最大。
- 验收：`grep -rn "\[EnableClass\]" Packages/ModelView/Client/GameView/Presentation/Unit.cs` 为 0；build 0 error；160 秒冒烟经济/训练/英雄线与改造前一致。

### T4 消息 DTO 的 `[EnableClass]` 清理（小）

`Packages/Model/Share/War3Unit/Unit/War3UnitMessages.cs` 的 5 个：`War3AbilityCooldownInfo`、`War3BuffStateInfo`、`War3UnitDetailInfo`、`War3UnitSpawnInfo`、`War3UnitVisualEffectInfo`。

- 目标：改为 `struct` 或字段直接暴露，去掉 `[EnableClass]`。
- 验收：该文件 `[EnableClass]` 为 0；build 0 error；冒烟通过。

### T5 表现/场景层 `[EnableClass]` 逐个复核

`Packages/ModelView/Client/GameView` 下 19 个（`Unit`、`UnitSceneComponent`、`War3Camera`、`Item`、`UnitInventory`、`TreeState`、`War3UnitType`、`War3GameScene` 等，T1–T3 会吃掉其中一部分）。

- 处理：能变成 Entity 的按 T2 范式迁；纯数据/配置类直接去掉 `[EnableClass]`；剩下的在本文列出保留理由。
- 验收：该目录 `[EnableClass]` 数量下降，且每个保留项在 §5 有理由。

## 6. 保留项（复核后补充）

（T5 执行时填写每个剩余 `[EnableClass]` 的保留理由。）

## 7. 验收

- `dotnet build Launcher.csproj` 0 Warning / 0 Error；分析器全开。`-p:RunAnalyzers=false` 仅作诊断用，不作为提交依据。
- 冒烟按 `测试流程.md` §二两段：`--smoke --run-seconds 160`（BootyBay）。通过标准：经济行金/木持续增长、农民 ≥ 6、祭坛/兵营在建 False、英雄 `hpal` 出现且参战、世界单位数下降。
- 无脚本错误：`grep -iE "error|exception"` 无未屏蔽异常；无泄漏：`grep -i "leaked"` 为空。

## 8. 边界

- 不改 `test/ET/Packages`（ET 框架原实现）。
- 不改 FDF 引擎与新增插件（按第三方打包与管理）。
- 不改 JASS 镜像、运行时与 message 结构（见 §2）。
