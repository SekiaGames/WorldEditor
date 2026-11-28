当前限制
“生成坡道”目前只清除 ramp 标记、压平层高，没有生成坡道网格；这与 HiveWE 当前源码一致，它的坡道生成分支本身被注释掉了。
编辑后小地图会从地图内嵌图片切换为按地形生成的色块图。
设置页的设置内容都没有做持久化、快捷键冲突没有校验。

「寻路」调色板(手动涂刷可走/可飞/可建,含替换/添加/移除、尺寸、形状)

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