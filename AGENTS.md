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
    主要目的是通过挖掘客户端源码，更好的在Extract工程转换Godot资源。
- ET框架，使用Unity做的ECS网络游戏框架实现，这里用于框架设计参考：/test/ET
- SekiaWorld，基于ET框架的Godot实现，这里用于框架设计参考：/test/SekiaWorld
- test目录：用于存放参考项目或临时资源

## 项目目标

- 制作一款基于Godot的War3编辑器Editor和启动器Launcher
- 每个项目都有独立的Git管理
- Extract工程：将暴雪资源解压为Godot资源，直接写入Editor/extract目录
    1. 尽可能的将资源拆的细碎，便于灵活组装。
    2. 导出内容：shader、glb模型、.tscn、贴图、材质、动画、动画库、状态机、粒子特效
- Editor工程：是地图编辑器，依赖于Editor/extract目录
    可以打开.gmap文件进行编辑、保存
- Launcher工程：是客户端侧的”Godot+对战“删减版
    加载.gmap地图文件运行游戏。
    gmap 文件只含地图数据；加载界面、游戏界面的资源在同目录的 extract.pck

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
- 已移除ET的DOTNET分支：Launcher统一客户端语义（帧定时器0ms、无.NET日志插值重载）
    云端/Headless 需固定tick或限帧，避免0ms帧定时器随无限帧率空转
- 项目中实际有业务意义的宏：DEBUG
- 删除了很多ET-Unity的编辑器扩展，比如行为树的编辑器，需要另外实现。
- 删除了Sim的诊断构建中的逐单位详细日志
- 删掉OPENWC3_RUNTIME_DIAGNOSTICS，很多方法带该宏调试编译，用于现场排障/压力分析。

- 逻辑怎么迁移到gmap
    无代码方式，节点化

- 声音编辑器 剔除
  改成在对应单位、技能等出直接听声音（待实现）

- FDF（Frame Definition File）是暴雪的声明式 UI 模板格式（布局/命中运行时内核）
- Module - GameHud - 主界面UI和交互系统

- 坏帧-启动游戏和加载完进游戏可能有坏帧

- 删除ET中的旧Config体系。

- 用目标模式 /goal

- AOT相关：泛型方法AOT丢失元数据，只给反射建对象的位置补上裁剪标注。

## 分析器

参考实现：`test/ET/Packages/cn.etetet.sourcegenerator/DotNet~/ET.SourceGenerator`，分 `Analyzer/`、`CodeFixer/`、`Generator/` 三块；另有 `cn.etetet.yiuiframework` 包的 YIUI 专用分析器。总开关是 `AnalyzerGlobalSetting.EnableAnalyzer`，生效范围只有 Model/ModelView/Hotfix/HotfixView（`AnalyzeAssembly.AllModelHotfix`），Core/Loader、Editor 与工具代码不参与分析。

- ECS 结构约束：
    `EntityClassDeclaration`（实体禁多层继承、Model/ModelView 只能声明实体类或 `[EnableClass]` 类、禁泛型实体）、
    `EntityComponent`/`AddChildType`/`EntityComponentChild`（组件与子实体必须用 `ComponentOf`/`ChildOf` 限定父子类型，禁止同时标 `Component` 和 `Child`）、
    `EntityMethodDeclaration`（实体类内部禁方法，逻辑写 System）、
    `EntityMember`/`EntityFieldDeclaration`/`EntityDelegate`（成员里禁 Entity 字段、禁委托，改用 `EntityRef`）、
    `UniqueId`/`EntityHashCode`（Id 区间与重复、类名 HashCode 冲突）、
    `EntitySystem`/`EntitySystemMethodNeedSystemOfAttr`/`EntitySystemLocation`（生命周期函数未生成 System 就报错；`[EntitySystem]` 必须落在含 `[EntitySystemOf]` 的静态类；System 目录要和实体目录对齐）、
    `ClassDeclarationInHotfix`/`HotfixProjectFieldDeclaration`（Hotfix 只放 `[EnableClass]` 类、禁非 const 字段）。

- 异步与协程：
    `ETTask`（同步方法里调 ETTask 要加 `.Coroutine()`，异步方法里要 await，禁 async void）、
    `ETCancellationToken`（await 必须传同一个 token、await 之后必须判断 IsCancel、参数禁默认值与 null）、
    `CoroutineLock`（禁 using 语句、禁手动 Dispose，避免超时后重复释放）。

- 通用质量：
    `ClassCircularDependency`（类循环依赖调用链）、
    `Braces`（if/for 必须带大括号）、
    `ClientClassInServer`（Server 程序集禁引用 ET.Client）、
    `NetMessage`（消息类禁实体字段）、
    `LSEntityFloat`（LSEntity 禁浮点成员）、
    `IPoolClear`（实现 IPool 必须能生成 Clear）、
    `DisableGetComponent`/`DisableNew`/`StaticFieldDeclaration`（禁用组件、禁用 new、静态字段必须打标签）、
    `FiberLog`（实体代码只能用 Fiber 打日志）。

- CodeFix：
    `EntitySystemCodeFixProvider` 一键生成 EntitySystem 类、
    `BracesCodeFixProvider` 补大括号、
    `ModuleCodeFixProvider` 补模块声明。

- Generator：
    `ETSystemGenerator` 生成实体生命周期 System 方法、
    `ETGetComponentGenerator` 生成 GetComponent、
    `ETEntitySerializeFormatterGenerator` 生成序列化 formatter、
    `IPoolClearGenerator` 生成 Clear。

- YIUI：
    `YIUIEntitySystemAnalyzer` 检查 YIUI Entity 未实现的事件函数、
    `[EntitySystem]` 标签位置。

使用场景：
    写实体、组件、System 时代码一编译就被拦下来，按提示改成 ET 的写法；
    实体 System、GetComponent、序列化 formatter 由生成器补齐，不用手写；
    调整包结构和程序集边界时，靠 `ClientClassInServer`、`ClassCircularDependency` 这类规则兜底。
    规则全文在 `Config/DiagnosticRules.cs` 与 `Config/DiagnosticIds.cs`，诊断 ID 如 `CCD001`（循环依赖）、`BR001`（大括号）。

- Harness包里的分析器