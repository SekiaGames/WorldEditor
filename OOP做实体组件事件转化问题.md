# OOP 做实体/组件/事件转化：现状与卡点

## 一、这是在做什么

工程：`/Volumes/Data/Work/WorldEditor`，其中 `Launcher` 是「Godot + ET 框架」的 War3 客户端（ClientServer 本地单机/联机）。

目标是把 War3 模拟层和表现层从 OOP 迁到 ET 的 Entity / Component / Event：

- 四包根 `Packages/Model`（服务端模拟）、`Packages/ModelView`（客户端表现）、`Packages/Hotfix`、`Packages/HotfixView` 里不再有 `[EnableClass]`（项目自定义的“允许普通 class”逃生标签）
- 不再有 `record`
- 不再有手写的 Port 桥接类
- `Ability` / `COrder` / `UnitLegacy` 的继承体系拆掉
- 每轮保持 `dotnet build` 0 错误、headless 跑 600 帧 0 业务异常

硬约束（甲方明确要求）：

1. 不为了绕开分析器而回避 ECS（例如用 `ET.Object` 基类让分析器闭嘴，或加豁免）
2. 不改 `test/ET/Packages` 里已经存在的框架类型
3. 新增/改写代码不写注释

## 二、当前度量（2026-12-10 实测，Launcher 工作区）

| 口径 | 命令 | 数值 |
| --- | --- | --- |
| `[EnableClass]` | `grep -rnE '\[(ET\.)?EnableClass\]' Packages/{Model,ModelView,Hotfix,HotfixView} --include=*.cs \| wc -l` | **97**（Model 54 + ModelView 43） |
| `record` 声明合计 | `grep -rnE '^\s*(public\|internal)?\s*(sealed\s+)?record\s' ... \| wc -l` | **69**（`record class` 67 + `record struct` 2） |
| Ports | 手写桥接类 | **0** |
| `ET.Object` 用法 | 剩余的“异常基类”实例 | 17 |

> 注意：`record` 的历史数字（66）与现在（69）不一致，原因是口径没定死——之前的计数把已经改成 `record struct` 的也算进去、或者反过来。**验收前必须先定死一个命令**，否则清零无从判断。

起点（本轮计划开跑时）：`[EnableClass]` 约 149、`record` 约 110、Ports 4（3 个目录 8 个文件的手写桥接）。也就是说本轮计划已经把 A 档（能靠“类 → 值类型”清掉的）基本扫净；约 458 轮下来净变化约 -52 条 `[EnableClass]`、-41 条 `record`。

### 2.1 `[EnableClass]` 是什么

`Launcher/Packages/Analyzer/DisableNormalClassDeclaratonInModelAssemblyAnalyzer.cs` 会拦 `Packages/Model`、`Packages/ModelView` 里声明的普通 `class`（`Hotfix` 归另一条规则管）。放行只有两条路：类型自身或基类链上带 `[EnableClass]`，或者是 `static class`。所以「97」这个数字的意思不是“97 个写错的地方”，而是“97 个被显式打上‘我暂时是 OOP’标签的类型”。清零就是把这些标签全摘掉。

顺带说明：`ET.Object` 基类（`Packages/Core/Object/Object.cs:4`）自带 `[EnableClass]`，所以 `: ET.Object` 是这条分析器的天然逃生口——项目约定明确禁止用它来凑数。

## 三、已经跑通的四套改法（都有先例可抄）

### 3.1 类 → 只读值类型（消除 `[EnableClass]`）

适用于“纯数据 + 无引用同一性要求”的类。做法：加 `public T() { }` 显式无参构造（有字段初始化器时必须），把 `return null` 的出口升级为 `T?`。

先例：`UnitModel`（`Packages/ModelView/Client/GameView/Platform/UnitMeshLibrary.cs:10`）、`War3UiSkin`（`Packages/ModelView/Client/GameView/Configuration/War3UiSkin.cs`）、`War3FloatingTextStyle`、`CPrCluster` 的若干子结构。

踩过的两个坑：

- `skin ?? default` 得到“字段全 null 的 struct”，`?.Method()` 照样进方法体然后 NRE——和 null 短路语义不同。要连 `??` 一起审查。
- 只读字段上的 struct 调用改自身状态的方法，会静默操作副本（`UnitMotion.cs:21` 的 `readonly NativeAngularState Angular`）。

### 3.2 类 → Entity（消除 `[EnableClass]`，且方法多）

做法：`[ChildOf(typeof(Owner))] public sealed class X : Entity, IAwake`；实例方法搬进 `[EntitySystemOf(typeof(X))] public static partial class XSystem` 当扩展方法，调用点写法不变，方法体补 `self.`。持有方字段换成 `EntityRef<X>`。

先例（本计划最近一轮）：`MapSource`（`Packages/ModelView/Client/GameView/Simulation/Maps/MapSource.cs`，原 28 处引用）、`AudioPortBridge`、`SceneCameraPort`、`FogOfWarRenderer`、`WeatherRenderer`、`FdfParser`、`War3TimedText`、`War3CineFilter`。

两个关键机制点：

- 自定义方法名**不能**加 `[EntitySystem]`，否则生成器去找不存在的 `LoadSystem<T>` 基类，报 `CS0246`。只有 `Awake`/`Update`/`Destroy` 这类生命周期名能用。
- 字段里存 Entity 会触 `ET0111: 成员类型 'X' 引用了 Entity；直接使用不被允许，请使用 EntityRef`；`EntityRef` 是 struct，所以 `map?.Info` 这类 `?.` 会编译失败——反而能把所有隐式解引用点逼出来。

### 3.3 委托字段 → 事件 / 静态回调 / 可空扩展方法

`ET0010` 禁止 Entity 类里有委托字段。先例：`AudioPortBridge` 的 `Func<int,Unit>` / `Action` 参数改成方法参数；`SceneCameraPort` 的 `CameraPresentation` 委托移到静态辅助类。

### 3.4 运行期“就地改”的数据 → 内部态移进 static（避开 record）

`record` 不能改字段值语义（`CS1654`/`CS0191`）。做法是把字典/列表这类内部容器整体搬到 `static` 类里，实例只留 key。

## 四、剩余 97 条的四个档位

| 档 | 条数 | 代表 | 引用数 | 为什么卡 |
| --- | --- | --- | --- | --- |
| A 纯数据本可转值类型 | ~5 | `DayNightTrack`/`DayNightLight`/`War3UnitType`/`War3TerrainConfig`/`GoldChannel` | 10~195 | 见 5.1、5.2 |
| B 应实体化 | 3 | `UnitSceneComponent`(39)、`UnitAnimationController`(4)、`GlueModelLayer`(5) | — | 见 5.3 |
| C 原生对象逐字段镜像 | ~85 | `UnitLegacy`(3984)、`World`(2573)、`Unit`(1450)、`Ability`(942)、`COrderTarget`(212)、`CPrCluster`(105)、`CLrPath`(135)、`War3ObjectData`(295)、`JassGameNatives`(373) | — | 见 5.4 |
| D 天生是 class | ~7 | `BTOutput`/`BTInput : Attribute`、`CBaseMap<TCell>` 泛型抽象基类、`UiFrame`(142) UI 树、`MpqArchive`/`War3ArchiveLease` 等 `IDisposable` 句柄、`War3UnitMessages` 的 AOT 消息 DTO、`IUILoadingView` 实现 | — | 见 5.5 |

### 2.3 “原生镜像类”到底指什么

C 档那 85 条不是普通业务类，而是照着 `Game.dll` 行为逐字段复刻的对象，形状来自参考实现 `test/Open-Warcraft3` 的 `Src/Core/Pathing/NativeMirror/`（同一个目录名就说明了性质）。**这里的“参考实现”指的是 `test/Open-Warcraft3` 这套 OOP 代码，不是留在我们代码里的注释**：迁移到 ECS 之后，代码层面不保留可追溯标记，行为对齐靠拿参考实现对照表现，而不是靠读注释回溯。

三个硬伤决定了本轮三种手段都用不上：

- **就地修改**：`unit.Life -= dmg`、`World` 指针、订单队列到处都是写操作，值类型要保证写回得把所有持有处改成字段或 `ref`。
- **按引用共享**：同一对象被 `World`、`CorpseCarrier`、计时器、事件参数多方持有；值类型一拷贝就是两份状态，而且不报编译错误（`NativeAngularState` 已实测过静默丢状态）。
- **null 表示“没有”**：`World?.Publish`、`template == null` 遍布代码；值类型化要全改成 `?? default`，而 `?? default` 又是静默错误源。

转 Entity 同样不行：ET 要求 Entity 只放字段、逻辑进 `[EntitySystemOf]` 静态扩展方法，还有分析器硬拦（`ET0006` 禁方法、`ET0010` 禁委托字段、`ET0111` 禁裸 Entity 字段，源码 `Launcher/Packages/Analyzer/EntityMethodDeclarationAnalyzer.cs`、`EntityMemberAnalyzer.cs`）。对着 1672 行的 `UnitLegacy`、2781 行的 `World`、1192 行的 `Ability`，就是上千个方法改扩展方法；且地图里几百个单位每帧读位置/生命/朝向，字段访问会变成组件查找，是热路径性能倒退。

**但这条路已经在走**，不是设计上不能动：

- `Packages/Model/Server/War3Sim/Src/Units/Unit.cs`（全文 12 行）已是 `[ChildOf(typeof(War3SimUnitComponent))] public sealed partial class Unit : Entity`；
- `UnitLegacy` 里已有 12 个 `EntityRef<>` 字段指向组件（`Cargo`→`UnitCargoHoldData`、`FogCoverage`→`UnitFogCoverage`），并用 `War3UnitBridge.Find(SimulationId)?.GetComponent<UnitStateFlags>()` 取状态位；
- `Packages/Model/Server/War3Sim/Src/Units/Components/` 下已有 87 个组件文件。

所以准确说法是：这 85 条**不是“结构上不可能清”，而是“还没按 ECS 重写”**。把它们清掉的唯一方式是拿 `test/Open-Warcraft3` 的对应实现对表，按子系统把 `CUnit`/`CWorld`/`CAbility` 的行为重写成“组件存状态、系统跑逻辑”，然后删掉镜像类；那是一个独立立项的量级，不在本轮“类→值类型 / 类→Entity / 删类”三种手段能覆盖的范围内。

这条原则对整份计划都成立：**Godot 迁移阶段可以保留 OOP 逻辑，进入 ECS 阶段之后只剩“拿参考实现对照、用 ECS 复现表现”这一条路**，代码里不再承载可追溯信息。

## 五、五个可复现的卡点

### 5.1 `War3UnitType`：转 struct 后每次访问都拷贝 40 字段

`UnitLegacy.Type` 上有 195 处 `.Type.xxx` 访问。`War3UnitType` 有约 40 个字段；转成 struct 后 `unit.Type.AttackType` 每次都是一次 40 字段的结构体拷贝，性能语义都不对。而 ET 不允许把 `War3UnitType` 做成 `Component` 挂在 `UnitLegacy` 上——`UnitLegacy` 自己就是那 85 条 C 档镜像类之一，没有 Entity 身份。

### 5.2 `CommandEntry` / `DayNightTrack`：null 就是“没有”

`CommandEntry`（`Packages/ModelView/UI/Module/GameHud/CommandEntry.cs`，55 行、35 个公共成员、68 处引用）转 struct 直接 54 条错误：

```
error CS0019: Operator '==' cannot be applied to operands of type 'CommandEntry' and '<null>'
error CS0037: Cannot convert null to 'CommandEntry' because it is a non-nullable value type
error CS1654: Cannot modify members of 'command' because it is a 'foreach iteration variable'
```

`DayNightTrack` 同理：`DNC*.g.cs` 里 6 处 `ColorTrack = null`，`SceneLighting.cs:70-158` 里大量 `== null` / `??`。

这些 null 不是“空值”，而是业务语义里的“这张地图没有这条轨道 / 这个按钮槽位是空的”。要么全改成可空值类型 + `HasValue`（触及全部调用点），要么承认它们是引用语义。

### 5.3 `UnitSceneComponent`：424 行、42 个方法的 Godot 包装

`Packages/ModelView/Client/GameView/Presentation/UnitSceneComponent.cs`：424 行、42 个方法、`AnimationPlayer`/`Node3D` 持有、`Dictionary<Material, Color>` 缓存、朝向插值、形态切换。存储方式也是引用语义的：`Dictionary<int, UnitSceneComponent>`（`War3SceneStateView.cs:44` 的 `RetiredBuildingViews`、`ScoutingMemory`）。

改成 Entity 需要：42 个方法全搬成扩展方法、所有 `Dictionary<int, UnitSceneComponent>` 变 `Dictionary<int, EntityRef<UnitSceneComponent>>`、`new UnitSceneComponent()` 变 `AddChild`。这是一次几百行的机械改造，但**不是不可能**，只是单轮风险高。

### 5.4 C 档：Game.dll 原生对象的逐字段镜像

例如 `UnitLegacy`（3984 处引用、几十个字段，字段名和偏移对应 `GUnit` 的成员）。它们的设计目的就是“按值贴着原生内存布局走”，一个实体一个单位的话，一个 500 单位地图就是 500 个 Entity + 几百个 Component，且每次属性访问要过 `Entity` 的组件查找。

这在 ET 的 ECS 里不是常规玩法——ET 的 Entity 适合“有生命周期、有系统、有事件”的对象，不适合当“结构体数组的逐元素包装”。真要实体化，等于用 ECS 重写整个原生模拟层，是另一个项目。

### 5.5 D 档：ET 自己就要求它们是 class

- `BTOutput`/`BTInput` 继承 `Attribute`：C# 规定特性类不能是 struct。
- `CBaseMap<TCell>`：泛型抽象基类，ET 的 Entity 不支持泛型实例化。
- `UiFrame`(142) 与 `UI 视图`：ET 的 UI 体系就是“普通类对象持有 Godot 节点”，`IUILoadingView` 等接口的实现类天然是 class。
- `MpqArchive`/`ResourceArchive`/`War3ArchiveLease`：`IDisposable` 句柄，需要确定性的 `Dispose` 语义。
- `War3UnitMessages.cs` 里的 5 个 `partial class`：AOT 消息 DTO，序列化器按 class 生成。

## 六、三个候选终态

### 方案 1：务实收口（推荐）

- 继续清 A/B 档里真正可迁移的（`UnitSceneComponent`、`UnitAnimationController` 等）
- C/D 档在文档里标注“结构性保留，不计入待迁项”，并写明理由
- 验收口径：A/B 档清零 + build/smoke 绿
- 代价：终态不是 0，数字上不如原目标“漂亮”

### 方案 2：给分析器加豁免

- 在 `DisableNormalClassDeclaratonInModelAssemblyAnalyzer` 里放行：`Attribute` 派生、泛型抽象基类、`IDisposable` 句柄、AOT 消息 DTO、Godot/UI 视图类
- 验收口径仍是 0，但“0”是靠豁免规则换来的
- 代价：与“不绕开分析器”的约束冲突

### 方案 3：C 档真实体化

- `UnitLegacy`/`World`/`Ability` 逐步搬上 Entity，原生镜像层改成“实体 + 组件”
- 代价：等于重写模拟层，工程量以月计，且要重新验证全部战斗/寻路/技能逻辑

## 七、想请教的问题

1. ET 体系里，**跟着原生内存布局走的逐字段镜像对象**（一地图几百个、字段几十个）应该怎么放？是继续当普通 class（放弃“清零”），还是有 ECS 里更合适的形态（比如 `Singleton` 组件持数组、或者“数据在 struct 数组里、Entity 只做索引引用”）？
2. ET 的 `Component` 挂在 Entity 上、通过 `GetComponent<T>()` 访问，和“每帧对几百个单位做属性读写”的性能模型能对上吗？ET 有没有类似 “struct 数组 + 索引” 的推荐做法？
3. `UiFrame`/`IUILoadingView` 这类“Godot 视图 + ET UI 体系”的类，在 ET 里推荐的形态是什么？（现在的做法是普通 class，被 Entity 组件持有）
4. AOT 消息 DTO 在 ET 里是 `[Message]` 类，这个是不是本来就该留在 class 范畴、不该进“清零”口径？
5. 如果判断 C 档应该保留为 class，业界更常见的做法是“给分析器加类型白名单/豁免”还是“把口径改成只统计有业务意义的类”？
6. 对于 `null` 表示“无此数据”的 DTO（`CommandEntry`/`DayNightTrack`），转值类型是否值得？（现在每次都要全量改调用点为 `T?`）

## 八、复现方式

```bash
cd /Volumes/Data/Work/WorldEditor/Launcher

# 度量
grep -rnE '\[(ET\.)?EnableClass\]' Packages/Model Packages/ModelView Packages/Hotfix Packages/HotfixView --include=*.cs | wc -l

# 构建（不要用 .sln，仓库里有 RejectSolutionBuild 目标会拦）
dotnet build Launcher.csproj

# 冒烟
/Applications/Godot_mono.app/Contents/MacOS/Godot --headless --path . --quit-after 600
```

关键源码位置：

- 分析器：`Launcher/Packages/Analyzer/`（`DisableNormalClassDeclaratonInModelAssemblyAnalyzer.cs` 允许 class 的逃生口、`EntityMethodAnalyzer.cs`(ET0006 禁方法)、`EntityMemberAnalyzer.cs`(ET0010 禁委托字段 / ET0111 禁裸 Entity 字段)；规则 id 表在 `Packages/Analyzer/Config/DiagnosticIds.cs`）
- 剩余清单：`War3Sim的oop残余.md` 的「已完成」小节与「待决事项」
- 本轮先例：`Packages/ModelView/Client/GameView/Simulation/Maps/MapSource.cs`（类 → Entity + 扩展方法）
