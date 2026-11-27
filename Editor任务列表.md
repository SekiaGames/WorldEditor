Ran list workspace and project directories
Ran find files in Editor project
Ran find files in Launcher project
Ran find files in Extract project
Ran list all files in Editor/src
Ran check Editor git log and status
Analyzed README.md:L1-60
Analyzed WorldEdit.csproj:L1-10
Analyzed project.godot:L1-36
Analyzed Launcher.csproj:L1-38
Analyzed project.godot:L1-37
Analyzed extract.command:L1-99
Analyzed copy.command:L1-17
Analyzed GmapExportCli.cs:L1-357
Analyzed LauncherApp.cs:L1-320
Analyzed Main.cs:L1-800
Analyzed ExternalAssets.cs:L1-34
Analyzed MapDocument.cs:L1-441
Ran list all files in Launcher/GameCore
Ran list all files in Editor/assets
Analyzed Main.cs:L801-1359
Analyzed War3Assets.cs:L1-164
Analyzed War3Tables.cs:L1-113
Analyzed War3Texts.cs:L1-70
Analyzed ModelLibrary.cs:L1-223
Ran check Extract/extract contents and Launcher pck/gmap usage · Exited with code 127
Analyzed MapSource.cs:L1-156
Ran list Launcher Resources, Scenes, and Rendering files
Ran list Launcher L4_Composition files
Analyzed ViewportPanel.cs:L1-200
Analyzed MapCli.cs:L1-201
Ran find Assets and GmapPackage in Launcher
Ran list Launcher Platform and Generated directories
Ran read RunLauncher.command
Analyzed War3SlkReader.cs:L1-64
Analyzed War3Strings.cs:L1-81
Analyzed MapWorldBuilder.cs:L1-186
Analyzed Assets.cs:L1-110
Analyzed GmapPackage.cs:L1-62
Analyzed TerrainTileSet.cs:L1-86
Analyzed CliffTextureSet.cs:L1-100
Analyzed WaterTileSet.cs:L1-90
Analyzed UnitMeshLibrary.cs:L1-77
Analyzed DoodadMeshLibrary.cs:L1-197
Ran build Editor project to check status · Exited with code 1
Ran compare Editor and Extract shader directories
Analyzed War3Paths.cs:L1-40
Analyzed Stub.cs:L1-14
Analyzed Palettes.cs:L1-300
Analyzed Ribbon.cs:L1-300
Analyzed Windows.cs:L1-300
Ran check dotnet and build Editor project · Exited with code 1
Ran build Launcher project as baseline · Exited with code 1
Analyzed Windows.cs:L301-645
Analyzed Palettes.cs:L301-502
Ran list methods in Editor ViewportPanel.cs
Analyzed TerrainTextureLoader.cs:L1-75
Analyzed DoodadRenderer.cs:L1-232
Analyzed War3Cli.cs:L1-102
Analyzed MapSelectionScreen.cs:L1-522
Analyzed War3TerrainConfig.cs:L1-110
Analyzed CliffModelLibrary.cs:L1-173
Analyzed TerrainGridFactory.cs:L1-522
Ran check map format parsers in Launcher
Ran list Launcher/Platform files and test/map_w3x
Analyzed ViewportPanel.cs:L290-470
Analyzed ViewportPanel.cs:L1720-1989
Ran list Editor W3x format files
Analyzed MapFileParsers.cs:L1-181
Analyzing DoodadMeshLibrary.cs
Analyzed PathResolve.cs:L1-100
Analyzed War3Assets.cs:L1-30
Analyzed DoodadMeshLibrary.cs:L1-223
Analyzed UnitMeshLibrary.cs:L1-78
Analyzed ViewportPanel.cs:L470-850
Analyzed ViewportPanel.cs:L851-1150
Analyzed ConvertCli.cs:L1-442
Analyzed W3eTerrain.cs:L1-144
Analyzed W3iInfo.cs:L1-351
Analyzed Defs.cs:L1-51
Analyzed MinimapPanel.cs:L1-200
Ran check Extract export_presets.cfg
Ran check W3x serialization and write support in Editor
Analyzed export_presets.cfg:L1-46
Analyzed CliffTextureSet.cs:L1-149
Analyzed TerrainTextureSet.cs:L1-124
Analyzed WaterRenderer.cs:L1-120
Analyzed MapWorldBuilder.Cliffs.cs:L1-120
Ran find TerrainData, MapInfo, PathingData in Launcher
Viewed ViewportPanel.cs:1400-100
Analyzed GeneratedTexts.cs:L1-75
Analyzed War3WaterConfig.cs:L1-206
Analyzed ViewportPanel.cs:L1150-1720
Analyzed GroundTextureArray.cs:L1-118
Analyzed CliffMeshFactory.cs:L1-136
Analyzed TerraCli.cs:L540-653
Checked task Find TerrainData, MapInfo, PathingData in Launcher
Ran list Launcher/Sim/ClientSrc/Src files
Ran list Launcher/Sim/Local files
Killing task Find TerrainData, MapInfo, PathingData in Launcher
Ran list Launcher Sim L2_Core and L3_Simulation files
Analyzed terrain_map.gdshader:L1-33
Analyzed terrain_map.gdshader:L1-119
Analyzed W3oUnits.cs:L1-241
Analyzed W3oDoodads.cs:L1-133
Analyzed W3mPathing.cs:L1-73
Analyzed TerrainParser.cs:L1-100
Analyzed MapSceneExporter.cs:L1-151
Analyzed W3xObjectData.cs:L1-214
Analyzed WtsDocument.cs:L1-104
Analyzed UiTheme.cs:L1-183
Ran check Editor/Demo directory

根据对 [Editor](file:///Volumes/Data/Work/WorldEditor/Editor)、[Launcher](file:///Volumes/Data/Work/WorldEditor/Launcher)、[Extract](file:///Volumes/Data/Work/WorldEditor/Extract) 和 [test/map_gmap](file:///Volumes/Data/Work/WorldEditor/test/map_gmap) 源码的核查，[Editor](file:///Volumes/Data/Work/WorldEditor/Editor) 目前处于**“早期只读原型/界面框架”**状态，和当前已经迭代起来的 [Extract](file:///Volumes/Data/Work/WorldEditor/Extract) / [Launcher](file:///Volumes/Data/Work/WorldEditor/Launcher) 之间存在明显代差，目前还无法直接加载当前的 [extract.pck](file:///Volumes/Data/Work/WorldEditor/extract.pck) 与 `.gmap` 地图。

---

### 一、Editor 工程现状判断

1. **资源与配置读取与最新 `extract.pck` 脱节**
   - **挂载路径不兼容**：[ExternalAssets.cs](file:///Volumes/Data/Work/WorldEditor/Editor/src/Game/Assets/ExternalAssets.cs) 只检查 `res://extract` 或可执行文件同级目录的 `extract.pck`，没有像 [Launcher/Assets.cs](file:///Volumes/Data/Work/WorldEditor/Launcher/Platform/Godot/Assets/Assets.cs) 那样在开发/打包环境下自动定位工作区根目录的 [extract.pck](file:///Volumes/Data/Work/WorldEditor/extract.pck) 与 `test/map_gmap`。
   - **配置表入口已失效**：[War3Tables.cs](file:///Volumes/Data/Work/WorldEditor/Editor/src/Game/Assets/War3Tables.cs) 和 [War3Texts.cs](file:///Volumes/Data/Work/WorldEditor/Editor/src/Game/Assets/War3Texts.cs) 仍在读取 `res://extract/Tables/*.json` 和 `res://extract/Texts/*.json`。但 [extract.command](file:///Volumes/Data/Work/WorldEditor/extract.command) 第 62 行已主动删除 `Tables`/`Texts` JSON 目录，改为生成 C# 静态表代码到 `Launcher/Generated/`（[War3SlkReader.cs](file:///Volumes/Data/Work/WorldEditor/Launcher/GameCore/L1_Adapter/Formats/Slk/War3SlkReader.cs)、[GeneratedTexts.cs](file:///Volumes/Data/Work/WorldEditor/Launcher/Platform/Godot/Assets/GeneratedTexts.cs)）。Editor 如果挂载当前 `extract.pck`，所有 SLK 表和文本表都会读取失败。
   - **仍残留 MPQ/BLP 运行时回退**：[War3Assets.cs](file:///Volumes/Data/Work/WorldEditor/Editor/src/Game/Assets/War3Assets.cs) 仍带有 `test/War3_1.27a` 的 MPQ 与 `BlpDecoder` 回退逻辑；[ModelLibrary.cs](file:///Volumes/Data/Work/WorldEditor/Editor/src/Game/Assets/ModelLibrary.cs) 也缺少 [PathResolve.cs](file:///Volumes/Data/Work/WorldEditor/Launcher/Platform/Godot/Assets/PathResolve.cs) 的目录缓存与 `.remap`/`.import` 完整处理。

2. **Shader 与场景渲染管线落后于 Launcher**
   - **Shader 副本过时且冲突**：[Extract/export_presets.cfg](file:///Volumes/Data/Work/WorldEditor/Extract/export_presets.cfg) 已把 `assets/*` 打进 `extract.pck`，而 [Editor/assets/shaders](file:///Volumes/Data/Work/WorldEditor/Editor/assets/shaders) 仍保留着旧版本副本（`terrain_map.gdshader`、`cliff_map.gdshader`、`water_map.gdshader`、`war3_model*.gdshader` 等 9 个文件均与 `Extract/assets/shaders` 不同，且缺少 `atmosphere.gdshaderinc`、`void_map.gdshader`、`weather*.gdshader` 等）。旧 `ViewportPanel` 传参（如只传 `lighting_enabled`）与新版 shader uniform 不一致。
   - **视口构建与交互受限**：[ViewportPanel.cs](file:///Volumes/Data/Work/WorldEditor/Editor/src/Game/Ui/ViewportPanel.cs) 的地形是整块大 Mesh（不利于刷地形局部刷新），悬崖在 [CliffMeshFactory.cs](file:///Volumes/Data/Work/WorldEditor/Editor/src/Game/Assets/CliffMeshFactory.cs) 里硬编码了 `Cliffs` / `CliffTrans` 目录，尚未接入 Launcher 在 [MapWorldBuilder.cs](file:///Volumes/Data/Work/WorldEditor/Launcher/GameCore/L4_Composition/Game/Environment/MapWorldBuilder.cs) 中已经完善的 16×16 分块地形、斜坡入口（ramp）、`CliffTypes` 目录映射、水体配色与岸边波纹、虚空边缘、动态光照等；此外光标圆环仅与固定水面高度 `_waterY` 求交，尚未与真实地形碰撞求交。

3. **地图读写仅支持 `.w3m`/`.w3x`，不支持 `.gmap` 且多数文件未实现写回**
   - [Main.cs](file:///Volumes/Data/Work/WorldEditor/Editor/src/Game/App/Main.cs) 和 [MapDocument.cs](file:///Volumes/Data/Work/WorldEditor/Editor/src/Core/Map/MapDocument.cs) 目前围绕 MPQ 档案（`MpqArchive` / `MpqWriter`、`*.w3m,*.w3x`）工作，无法打开或导出 `.gmap`（Godot `PckPacker` 格式：`res://gmap/manifest.json` + `res://gmap/map/*`，且贴图已转 `.png`、音频经 WAV 规范化）。
   - 在 `Editor/src/Core/Formats/W3x/` 下，除 [WtsDocument.cs](file:///Volumes/Data/Work/WorldEditor/Editor/src/Core/Formats/W3x/WtsDocument.cs) 和 [W3xImports.cs](file:///Volumes/Data/Work/WorldEditor/Editor/src/Core/Formats/W3x/W3xImports.cs) 实现了 `ToBytes()` 外，[W3eTerrain.cs](file:///Volumes/Data/Work/WorldEditor/Editor/src/Core/Formats/W3x/W3eTerrain.cs)、[W3iInfo.cs](file:///Volumes/Data/Work/WorldEditor/Editor/src/Core/Formats/W3x/W3iInfo.cs)、[W3oUnits.cs](file:///Volumes/Data/Work/WorldEditor/Editor/src/Core/Formats/W3x/W3oUnits.cs)、[W3oDoodads.cs](file:///Volumes/Data/Work/WorldEditor/Editor/src/Core/Formats/W3x/W3oDoodads.cs)、[W3mPathing.cs](file:///Volumes/Data/Work/WorldEditor/Editor/src/Core/Formats/W3x/W3mPathing.cs)、[W3xObjectData.cs](file:///Volumes/Data/Work/WorldEditor/Editor/src/Core/Formats/W3x/W3xObjectData.cs) 的 `ToBytes()` 均抛出 `NotSupportedException`。

4. **UI 骨架已搭好，但编辑功能基本为打桩**
   - [Ribbon.cs](file:///Volumes/Data/Work/WorldEditor/Editor/src/Game/Ui/Ribbon.cs)、[Palettes.cs](file:///Volumes/Data/Work/WorldEditor/Editor/src/Game/Ui/Palettes.cs)、[Windows.cs](file:///Volumes/Data/Work/WorldEditor/Editor/src/Game/Ui/Windows.cs) 已有界面布局，但调色板里的地形刷、装饰物列表（[Defs.cs](file:///Volumes/Data/Work/WorldEditor/Editor/src/Game/Ui/Defs.cs) 为硬编码假数据）、单位列表、区域、对象编辑器、触发器、导入管理器、撤销/重做、测试地图等均走 [Stub.cs](file:///Volumes/Data/Work/WorldEditor/Editor/src/Game/App/Stub.cs) 打桩。
   - 工程内还留有早期验证代码（`Demo/`、`MapSceneExporter.cs`、`TerrainLabExporter.cs`、`UnitLabExporter.cs` 等）。

---

### 二、目标任务规划

按照“先打通 `extract.pck` + `.gmap` 读写与渲染对齐，再补齐编辑能力与高级预览”的顺序，拆分为 5 个阶段：

#### 阶段 1：统一 `extract.pck` 挂载与配置表读取（与 Launcher 对齐）
- **资源挂载与路径解析**：参照 [Assets.cs](file:///Volumes/Data/Work/WorldEditor/Launcher/Platform/Godot/Assets/Assets.cs)、[PathResolve.cs](file:///Volumes/Data/Work/WorldEditor/Launcher/Platform/Godot/Assets/PathResolve.cs) 和 [War3Paths.cs](file:///Volumes/Data/Work/WorldEditor/Launcher/GameCore/L4_Composition/Game/Environment/War3Paths.cs) 重构 Editor 的资源层，统一从工作区根目录（或打包后同级目录）加载 `extract.pck`，移除对 `War3_1.27a/*.mpq` 和 `BlpDecoder` 的运行时依赖。
- **接入 C# 生成配置表**：调整 [extract.command](file:///Volumes/Data/Work/WorldEditor/extract.command) 或抽出公共配置库，使 `Editor` 与 `Launcher` 共享同一个 `Tables` / `Texts` / `Lighting` C# 数据源（单一数据源），替换掉已失效的 `res://extract/Tables/*.json` 和 `Texts/*.json` 读取。
- **清理 Shader 重复副本**：移除 `Editor/assets/shaders` 中与 `Extract/assets/shaders` 冲突的旧 shader，直接消费 `extract.pck` 内的最新 shader；仅保留编辑器专用 shader（如 `pathing_overlay.gdshader`）。

#### 阶段 2：`.gmap` 加载与另存为闭环
- **实现 `.gmap` 读取器（替代/主用 MPQ 读取）**：
  - 参照 [GmapExportCli.cs](file:///Volumes/Data/Work/WorldEditor/Extract/src/Core/Tools/GmapExportCli.cs) 与 [GmapPackage.cs](file:///Volumes/Data/Work/WorldEditor/Launcher/Platform/Godot/Extensions/GmapPackage.cs) 的协议，解析 `res://gmap/manifest.json`（`format=2`、`tileset`、`width`/`height`、`offset_x`/`offset_y`、`files`）与 `res://gmap/map/*` 条目。
  - **关键点**：`ProjectSettings.LoadResourcePack` 挂载多个 `.gmap` 时同名路径会覆盖、但旧地图独有文件会残留，因此加载时必须严格按 `manifest["files"]` 列表提取内存条目到 `MapDocument.Entries`（或用临时目录/只读解压隔离），保证多次打开不同地图不串文件。
  - 打开/另存为文件对话框默认目录设为 `test/map_gmap`，筛选 `*.gmap`（可将原有 `.w3m`/`.w3x` 读写降级为“导入旧版地图”，仅保留转换入口）。
- **实现地图格式 `ToBytes()` 与 `.gmap` 打包器**：
  - 补全 `W3eTerrain`、`W3iInfo`、`W3oUnits`、`W3oDoodads`、`W3mPathing`、`W3xObjectData` 的 `ToBytes()` 二进制回写，并做无修改往返字节校验。
  - 实现 `GmapWriter`：将 `MapDocument` 的当前条目与更新后的 `manifest.json` 写入临时目录，检查包内无残留未转换资源后调用 Godot `PckPacker`（`AddFile("res://gmap/...", ...)`）生成 `.gmap` 文件。
- **闭环验证**：增加 headless CLI 用例，打开 `test/map_gmap/(2)BootyBay.gmap` 与 `(4)Turtle Rock.gmap`，修改信息并另存为新 `.gmap`，再用 `Launcher` 实际加载运行验证。

#### 阶段 3：视口渲染与地形交互基础对齐
- **对齐地图渲染管线**：将 `ViewportPanel` 的静态构建迁向与 [MapWorldBuilder.cs](file:///Volumes/Data/Work/WorldEditor/Launcher/GameCore/L4_Composition/Game/Environment/MapWorldBuilder.cs) 一致的逻辑（`War3TerrainConfig`、`TerrainTextureLoader`、`TerrainTextureSet`、`CliffTextureSet`、`CliffModelLibrary`、`War3WaterConfig`、16×16 地形分块、斜坡、`MapVoidRenderer`、`ShorelineWaveRenderer`、`SceneLighting`、`FogSettings`），并接好腐地（blight）与阴影渲染。
- **保留并升级编辑器视口能力**：
  - 保留寻路图层叠加、笔刷光标、线框模式。
  - 支持按 16×16 Chunk 局部重建地形/悬崖/水面/寻路网格，为后续笔刷实时编辑做准备。
  - 光标拾取升级为与实际地形角点网格/碰撞面求交，并在 `MinimapPanel` 中支持读取 `.gmap` 内 `war3mapMap.png`/`war3mapPreview.png` 及点击小地图跳转相机。

#### 阶段 4：核心地图编辑功能与一键测试
- **撤销 / 重做（Undo/Redo）基础设施**：为地形角点修改、实体增删改、寻路格子修改、地图信息修改建立统一命令栈。
- **地图信息（`W3iInfo` + `WtsDocument`）**：打通 `Windows.MapInfo` 全部页签读写与保存回 `war3map.w3i` / `war3map.wts`。
- **地形与寻路编辑**：接通 `Palettes.BuildTerrain`（地表纹理刷、高度抬升/降低/平滑/平台/波纹、悬崖/水域/斜坡、腐地、边界）与 `Palettes.BuildPathing`（`war3map.wpm` 刷写）。
- **单位 / 物品 / 装饰物摆放**：替换 [Defs.cs](file:///Volumes/Data/Work/WorldEditor/Editor/src/Game/Ui/Defs.cs) 硬编码列表，从生成的 `UnitData`/`UnitUI`/`ItemData`/`Doodads`/`DestructableData` 读取真实目录与图标，支持放置、框选/点选、平移、旋转、缩放、删除并写回 `war3mapUnits.doo` 与 `war3map.doo`。
- **测试地图联动**：打通 `Ctrl+T`，保存当前修改到 `.gmap` 后直接拉起 `Launcher` 运行预览。

#### 阶段 5：对象编辑与文本资源预览（落实 `AGENTS.md` 约定）
- **对象编辑器与文本资源预览**：接入 `war3map.w3u` / `w3t` / `w3d` / `w3b` / `w3a` / `w3q` 与各 `*MetaData` SLK 表，实现单位/可破坏物/技能/效果的字段编辑，并在编辑界面提供**文本形式资源预览**功能（对照原始 SLK/Text 与当前修改差异输出结构化文本）。
- **导入管理器与触发器/脚本**：接入 `.gmap` 内导入资源增删（自动完成 PNG/WAV 转换）及 `war3map.j` / `war3map.wtg` 查看编辑；清理无用的旧 `Demo/` 与废弃导出器。

---

如果确定按这个路线推进，可以先从**阶段 1 + 阶段 2** 开始执行：让 Editor 挂载工作区 `extract.pck`、读取共享 C# 配置表、打开并渲染 `test/map_gmap` 里的地图，并跑通修改后另存为 `.gmap`（且能被 `Launcher` 正常打开）。确认后我就先报第一轮修改目标并开始实施。