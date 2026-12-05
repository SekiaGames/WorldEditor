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

- FDF（Frame Definition File）是暴雪的声明式 UI 模板格式（布局/命中运行时内核）
- Module - GameHud - 主界面UI和交互系统

- 坏帧-启动游戏和加载完进游戏可能有坏帧

- 删除ET中的旧Config体系。

- 通过Server侧读Sim的计算结果-转发给Client的方式模拟
    不改变计算方式

- 用目标模式 /goal

- AOT相关：泛型方法AOT丢失元数据，只给反射建对象的位置补上裁剪标注。