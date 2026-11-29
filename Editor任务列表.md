
- **地图信息（`W3iInfo` + `WtsDocument`）**：打通 `Windows.MapInfo` 全部页签读写与保存回 `war3map.w3i` / `war3map.wts`。
- **地形与寻路编辑**：接通 `Palettes.BuildTerrain`（地表纹理刷、高度抬升/降低/平滑/平台/波纹、悬崖/水域/斜坡、腐地、边界）与 `Palettes.BuildPathing`（`war3map.wpm` 刷写）。
- **单位 / 物品 / 装饰物摆放**：替换 [Defs.cs](file:///Volumes/Data/Work/WorldEditor/Editor/src/Game/Ui/Defs.cs) 硬编码列表，从生成的 `UnitData`/`UnitUI`/`ItemData`/`Doodads`/`DestructableData` 读取真实目录与图标，支持放置、框选/点选、平移、旋转、缩放、删除并写回 `war3mapUnits.doo` 与 `war3map.doo`。
- **测试地图联动**：打通 `Ctrl+T`，保存当前修改到 `.gmap` 后直接拉起 `Launcher` 运行预览。


# 官方 HiveWE 移植对战功能到 Editor


## 2. 官方 HiveWE 0.11 的对战功能构成

### 2.1 物件编辑器(ObjectEditor)

七类物件共用同一个编辑器:`src/object_editor/object_editor.h:33-41` 定义 `enum class Category { unit, item, doodad, destructible, ability, upgrade, buff }`,界面是 7 个 QTreeView(`object_editor.h:53-67`)配 7 张全局 TableModel(`src/models/table_model.ixx:26-32`,构造在 `src/base/map/map.ixx:371-377`)。

- 字段表:遍历 meta SLK 行,按 `field / data / repeat / appendindex / usespecific / notspecific` 生成可见字段名;`repeat` 字段按 `levels / numvar / maxlevel` 展开成 `name1..nameN`,meta 里缺列时用 `slk->add_column` 建虚拟列(`src/models/single_model.cpp:181-257`),最后按 `ObjectEditorCategories - displayname` 排序(`:259-271`)。
- 字段控件按 meta 的 `type` 分派:int→QSpinBox、real/unreal→QDoubleSpinBox、string→QTextEdit、model→模型对话框、targetList/unitList/upgradeList/abilityList→专用列表编辑、`unit_editor_data` 里有节的→QComboBox、icon→图标浏览器(`src/models/single_model.cpp:311-385`)。显示侧做 TRIGSTR 解引用、bool 复选框、ID→名称拼接、`.dds` 图标加载(`src/models/table_model.ixx:66-231`)。
- 分类树:单位 = race + `isbldg/special` + ID 首字母大小写(英雄)4 子类(`src/models/tree/unit_tree_model.ixx:26-54`);技能 = race + `hero/item` 3 子类(`ability_tree_model.ixx:23-47`);装饰物/可破坏物用 SLK `category` + `world_edit_data` 分类表(`doodad_tree_model.ixx:27-28,97`、`destructible_tree_model.ixx:29-30,74`);物品用 `class` + `itemClass`;升级用 race;增益用 race + `iseffect`。拖放会改写 `categoryChangeFields` 并重排(`base_tree_model.ixx:164-193`),树间复制走 `applyCopy`(`:253-267`)。
- 搜索:每棵树 QLineEdit + `QSortFilterProxyModel`("Hide default" 切 `setFilterCustom`,`object_editor.cpp:508-526`、`base_tree_model.ixx:505-527`);Ctrl+F 聚焦(`:129-133`);双击 Shift(<400ms)弹全局搜索,把 7 张 ListModel 与 3 个动作合并过滤(`global_search.h:97-118`、`global_search.cpp:78-118,123-174`)。
- 增删改:新建要求 4 字符且未占用的 ID(`object_editor.cpp:370-404`),确认后 `copyRow`(`:319-476`);ID 由 `get_unique_id()` 随机生成,英雄位首字母大写,遍历 7 张 SLK 去重(`src/globals.ixx:38-55`);只有 `shadow_data` 含 `oldid` 的自定义行可删(`object_editor.cpp:478-503`),底层 `copy_row` 写 `oldid`、`remove_row` 从索引表移除(`src/file_formats/slk.ixx:502-541`)。另有装饰物→可破坏物转换,固定以 `LTbr` 为基对象(`object_editor/slk_conversions.ixx:9-49`)。

> 注意:`src/object_editor/ability_list_editor.ixx` 整个文件除模块声明外**全被注释掉**,是废弃模块,不能当作"技能列表编辑器"的现役实现。

### 2.2 数据来源与 w3* 读写

- 七类物件的全局 SLK/INI 声明在 `src/globals.ixx:14-34`,加载在 `src/base/map/map.ixx:184-351`(单位 = UnitData/UnitMetaData + UnitEditorData.txt + 3 个武器 INI + UnitBalance/unitUI/UnitWeapons/UnitAbilities;技能 = AbilityData/AbilityMetaData,补 `buttonpos2` 列并合并 18 个技能 INI;另有物品/装饰物/可破坏物/升级/增益)。**没有独立的 Profile/TXT 读取类,全部由 INI 合并进 SLK**。
- 字段映射:`slk.ixx:240-266` 建 meta_map,`field_to_meta_id` 先查原名、再去数字尾缀、最后用 `oldid` 与 `code`(技能别名)拼名(`:270-306`);`data()` 支持 `:sd/:hd/:de` 三档资产覆写(`:318-331`)。
- 写回地图:`src/utilities/modification_tables.ixx:203-211` 写**版本 3**,分基础/自定义两遍;自定义行写 `oldid` + 新 ID,基础行写 ID + 0;类型映射与表名补齐在 `:147-162`,可选 int 在 `:166-185`。调用点覆盖 `war3map.w3d/w3b/w3u/w3t/w3a/w3h/w3q` 及 `war3mapSkin.w3*`(`map.ixx:657-675`),加载在 `:426-511`。未见到 w3o/w3c 等物件表的解析(**未确认**是有意省略)。

### 2.3 调色板与放置

物件类面板只有两个调色板,七类字段编辑全在 ObjectEditor 里:

- Palette 基类(`menus/palette.h:13-44`、`palette.cpp:11-20`)在窗口激活/关闭时 `claim_brush/release_brush`,抢占世界编辑输入。
- 单位调色板(`menus/unit_palette.cpp:33-44,54-56,104-118`):玩家下拉(含中立 24/27)+ `unit_selector.ixx:22-58` 的种族/搜索/列表,选中即 `brush.set_unit`,带 "Edit in OE" / "Select in Palette" 跳转。
- 装饰物调色板(`menus/doodad_palette.cpp:78-100`):把可破坏物与装饰物两张 ListModel 合成一张表;`:157-167` 变体(variations);`:296-310` 随机旋转/缩放/可见性;`:504-534` 按 `numvar` 生成变体开关;另有旋转、缩放、绝对/相对高度、群组高度(`doodad_palette.h:45-128`)。
- 放置工具在 `src/brush/`:`brush.h:27-100` 定义 Shape/Mode 与鼠标键盘事件,`brush.cpp:107-141` 是 Esc/±/Delete/Ctrl+C/V;`unit_brush.cpp` 放置与选中;`doodad_brush.cpp:69-105` 按旋转角把 pathing 贴图盖到寻路图;尺寸/碰撞直接读 SLK(`src/base/units.ixx:92-96`、`unit_brush.cpp:283-284,326`)。

### 2.4 模型 / 图标预览

- 模型选择器先扫地图目录 `.mdx/.mdl`(跳过 `_portrait`),再按 7 条 CASC glob 补游戏模型并去重,带搜索与分类勾选(`object_editor/model_view.cpp:28-90,92-131`),双击送 ModelEditor(`model_editor.cpp:143-177`,MDL 回退 `mdx::MDX::from_mdl`)。
- 缩略图网格是 VulkanViewport 子类,自建 `VkRenderingInfo` 逐格渲染 MDX,Qt 侧只用 QPainter 画分类标题/错误文字(`object_editor/model_grid_widget.cpp:79,223-259,432-459,477-496,591`)。
- 图标列表由 `data/warcraft/icon_tags.json` 构建,经 QIconResource→Texture→BLP1 解码为 QPixmap,缺失回退 `DoodadPlaceholder.dds`(`icon_view.*`、`resources/qicon_resource.ixx:23-29`、`file_formats/blp.ixx:24`)。

### 2.5 规模(用于估算移植成本)

| 功能 | 官方实现 | LOC | 依赖 |
|---|---|---|---|
| 物件编辑器框架(7 类) | `object_editor.cpp/.h/.ui` | 728 | 7 组 meta SLK、ability_insights.json、ObjectEditorCategories |
| 单物件属性表(字段映射 + 控件) | `models/single_model.cpp/.h` | 1197 | meta SLK 的 type/usespecific、unit_editor_data |
| 表格数据模型(TRIGSTR/图标/列表显示) | `models/table_model.ixx` | 321 | 7 张 data SLK、`.dds` |
| 分类树(7 类) | `models/tree/*` | 1371 | category 字段、world_edit_data |
| 列表模型(调色板/全局搜索用) | `models/list/*` | 693 | name/art 列 |
| 全局搜索 | `object_editor/global_search.*` | 324 | 7 个 ListModel |
| 调色板 | `menus/palette.* + unit_palette.* + doodad_palette.*` | 1199 | Brush、UnitSelector、变体 |
| 放置/选择/复制粘贴 | `brush/*`(含地形等) | 3485 | SLK 尺寸/碰撞/pathing、Undo |
| w3* 读写 + ID 分配 | `utilities/modification_tables.ixx` + `globals.ixx` + `map.ixx` 相关段 | 约 466 | MPQ/CASC |
| SLK/INI 层 | `file_formats/slk.ixx + ini.ixx` | 773 | CASC/MPQ |
| 模型/图标浏览 | `icon_view + model_view + model_grid_widget` | 1232 | MDX、BLP、Vulkan 1.3 |
| 模型解析与渲染 | `file_formats/mdx/* + render/* + resources/* + model_editor/* + qt_imgui/*` | 约 17k | Vulkan、volk、glm、ImGui |

**可移植主干 ≈ 4.5k 行**(物件编辑器 + 字段表 + 树/列表 + 调色板 + Brush);**不建议移植 ≈ 17k 行**(MDX 解析 + Vulkan 预览),在 Godot 里用 `SubViewport` 渲染 Extract 已导出的 `.tscn` 替代。

---

## 3. Editor 现状与缺口

### 3.1 已有的底座(可以直接用)

| 能力 | 位置 | 说明 |
|---|---|---|
| 六种物件数据解析/写回 | `Editor/src/Core/Formats/W3x/W3xObjectData.cs:70-80,140-167,210-278` | UnitFile=war3map.w3u、DoodadFile=w3d、AbilityFile=w3a、UpgradeFile=w3q、ItemFile=w3t、BuffFile=w3b;**w3h 不在 AllFiles** |
| 物件定义结构 | 同上 `:68-137` | `W3xObjectData{Version,FileName,Extended,TrailingBytes,RawBytes,OriginalObjects,CustomObjects}` + `W3xObjectDefinition{BaseId,NewId,FlagsBytes,Modifications}`;每项修改保留 `FieldId/Type/Level/ValueBytes/EndToken` |
| 地图文档与保存 | `Editor/src/Core/Map/MapDocument.cs:25,119-137,279-342` | `ObjectData` 字典持有;`SyncEntriesFromMemory` 会把字典里每个文件 `ToBytes()` 写回;缺失的文件不会凭空产生 |
| 单位/装饰物放置记录 | `W3oUnits.cs:19-77,122-336`、`W3oDoodads.cs:44-114` | 解析 + 回写对称,但**没有 Add/Remove/Clone API** |
| SLK/MetaData 表 | `Editor/src/Game/Assets/War3Tables.cs:66-80` + `Editor/WorldEdit.csproj`(直接编译 `Launcher/Generated/Tables/**/*.cs`,共 64 张) | 已有 `UnitsUnitData/UnitsunitUI/UnitsUnitMetaData/UnitsAbilityData/UnitsAbilityMetaData/UnitsAbilityBuffData/UnitsDestructableData/UnitsItemData/UnitsUpgradeData/DoodadsDoodads/DoodadsDoodadMetaData` 等;`Get(name)` 是通用入口,只是没有消费方 |
| 视口渲染 | `ViewportPanel.cs:596-647`(单位)、`:649-710`(装饰物) | 静态实例化,位置/朝向/缩放正确;无动画、无拾取、无选中 |
| Undo 基础设施 | `Core/Edit/MapEditHistory.cs:6-73` | Push/Undo/Redo/`CompositeEditAction` 都有,缺的是物件类 action |
| 地形/寻路编辑 | `Game/Edit/TerrainEditController.cs:67-96` 等 | 目前唯一完整的编辑功能(含寻路同步与装饰物 Z) |

`UnitsUnitMetaData.g.cs` 的表头已经就是物件编辑器需要的字段定义:`ID, field, slk, index, category, displayName, sort, type, changeFlags, importType, stringExt, caseSens, canBeEmpty, minVal, maxVal, forceNonNeg, useHero, useUnit, useBuilding, useItem, useSpecific, version, section`(`Launcher/Generated/Tables/UnitsUnitMetaData.g.cs:5-30`)——与官方 `single_model.cpp` 读的 meta SLK 列一一对应。

### 3.2 缺口

| 能力 | 现状 | 证据 | 缺口 |
|---|---|---|---|
| 物件字段编辑 / 技能编辑 / 可破坏物属性 | **无** | `Game/Ui/Windows.cs:631-666` | 只有横幅 + 6 行硬编码假字段,需按 MetaData 生成表单 |
| 自定义 ID → 模型 | **无** | `Game/Assets/UnitMeshLibrary.cs:34-76`、`DoodadMeshLibrary.cs:110-147` | 直接用 `entry.Id` 查表,w3u/w3t/w3d 里的 `h000` 之类自定义 ID 查不到模型(只 `GD.PushWarning`) |
| 单位/装饰物新增、移动、删除 | **无** | 全工程无对应 action;`:19-77` 只有 Parse 里 `Entries.Add` | 需新增 placement action 并进 undo |
| 视口拾取/框选/拖动 | **无** | `ViewportPanel.cs:1480-1585` | `_GuiInput` 只处理地形笔刷与相机 |
| 单位/装饰物调色板 | 占位 | `Game/Ui/Palettes.cs:587-626`(装饰物,列表来自硬编码 `Defs.DoodadTree`,选中发 `Stub.Fire("doodad.select[...]")`)、`:790-806`(单位,横幅写「0.6 没有这块界面,占位」) | 替换硬编码列表,接真实表与放置 |
| 区域 w3r | **无**(横幅不实) | `Palettes.cs:808-838`(:811 横幅称「只读写 w3r」) | 全工程无 `war3map.w3r` 解析 |
| 动画 | **无** | 全工程 "Animation" 零命中 | 模型场景里有 AnimationPlayer 资源,但没有播放代码,需要接 SEQS 序列名 |
| w3h | **无** | `W3xObjectData.cs:77-80` | 补进 `AllFiles` |
| 玩家/队伍编辑 | 只读 | `W3iInfo.cs:101-102`、`Windows.cs:668-686` | 无写入 API 与界面 |
| 触发器/导入管理器 | 全打桩 | `Windows.cs:209-296` | 不在本次范围 |

**验收素材提醒**:`test/map_gmap` 里的 (2)BootyBay 与 (4)Turtle Rock 实测**不含** w3u/w3t/w3a/w3b/w3d/w3q 条目(条目只有 w3e/w3i/w3r/w3c/wtg/wct/wts/wpm/doo/shd/mmp/j)。要验证物件编辑,需要另找带自定义物件的 gmap,或在编辑器里新建一条自定义物件后自己走完整链路。

### 3.3 现有 Stub 占位(与本移植直接相关的部分)

`Stub.Fire` 只 `GD.Print("[STUB] ...")` 并触发事件(`Game/App/Stub.cs:7-13`),分发在 `Main.cs:513-590`。涉及物件的有:

- `Palettes.cs:608` `doodad.select[{idx}]`、`:689` `doodad.state={text}`、`:803` `unit.select[{idx}]` —— 全部落到 `ShowToast("[打桩] ...")`;
- `Windows.cs:631-666` ObjectEditor(横幅占位)、`:688-707` ModelPreview、`:668-686` Players;
- 面板开关本身是通的:`Ribbon.cs:354` `ui.objecteditor`、`:342` `ui.doodads`、`:348` `ui.units`、`:351` `ui.regions` 都能打开对应窗口。

---

## 4. 移植方案(分阶段)

原则(来自 `AGENTS.md`):单一数据源;Godot 层只负责渲染表现,逻辑归 Sim/数据层;新增代码不写注释、命名即功能;先改 Extract 再导出配置类问题。

### 阶段 A:物件数据底座(前置,无可视产出)

1. **`W3xObjectData` 增加编辑 API**:`AddCustom(baseId,newId)`、`RemoveCustom(newId)`、`GetField/SetField(newId, fieldId, level, value)`、`GetBaseId(id)`(自定义 ID → BaseId)。写回必须走 `ToBytes()` 全量重建的既有路径。
2. **全局物件索引 `ObjectIdIndex`**:把六类 `ObjectData` 的 Original/Custom 合并成 `id → (category, baseId, isCustom)`;供模型解析、字段表、调色板共用(单一数据源)。
3. **修 `UnitMeshLibrary` / `DoodadMeshLibrary`**:查表前先经 `ObjectIdIndex` 把自定义 ID 解成 BaseId,否则自定义单位/装饰物永远是空模型(这是当前最直观的功能缺陷)。
4. **补 `War3Tables` 封装**:`AbilityData/AbilityMetaData/AbilityBuffData/DestructableData/DestructableMetaData/UpgradeData/UpgradeMetaData/Doodads/DoodadsDoodadMetaData/UnitsunitUI/UnitsItemData`,并区分 `MeleeV0 / CustomV0 / CustomV1` 变体的用途。

### 阶段 B:物件编辑器(核心)

1. 新建 `Editor/src/Game/ObjectEditor/` 命名空间,按官方 `single_model.cpp:181-257` 的规则从 MetaData 生成字段行:字段名、`repeat` 展开(levels/numvar/maxlevel)、`useUnit/useBuilding/useHero/useItem/useSpecific` 过滤、按 `sort` 排序。
2. 字段控件按 `type` 分派(`int/real/unreal/string/model/icon/targetList/unitList/upgradeList/abilityList/buffList/techList` + `unit_editor_data` 的枚举),参照 `single_model.cpp:311-385`;ID 列表字段做 ID↔名称双向翻译(`table_model.ixx:85-152`)。
3. 界面用 `Windows.cs` 里已有的 ObjectEditor 窗口替换占位:左侧 7 类树(分类规则见 §2.1),右侧字段表,顶部搜索框 + "隐藏默认/仅显示自定义";新建/删除/复制走阶段 A 的 API。
4. 写回:保存时 `MapDocument.SyncEntriesFromMemory` 已会写 `ObjectData` 字典里的条目;需要补的是"地图原本没有 w3u 时,编辑后创建该条目"的路径。

### 阶段 C:视口放置与交互

1. 拾取/选中/高亮/拖动/旋转/删除单位与装饰物,新增 `UnitPlacementEditAction`、`DoodadPlacementEditAction` 进 undo(仿 `TerrainEditAction` + `CompositeEditAction`)。
2. 用真实表替换硬编码:`Palettes.cs:587-626` 的 `Defs.DoodadTree`、`:790-806` 的 `Defs.Units`。
3. 装饰物调色板的变体/随机旋转/缩放/绝对-相对高度,对应官方 `doodad_palette.cpp` 与 `doodad_brush.cpp:69-105`(装饰物放置时同步寻路贴图)。
4. 动画:模型 `.tscn` 里的 AnimationPlayer + SEQS 序列名播放(对照客户端侧的表现)。

### 阶段 D:技能与其他物件

1. 技能编辑:复用阶段 B 的字段表框架,补 `code/oldid` 别名解析、`abilityList/buffList/techList/unitList` 引用翻译,以及技能 ↔ buff/effect 的联动。
2. 可破坏物、物品、升级、Buff 依次接入(同一套字段表 + 树,增量成本低)。

### 阶段 E(可选)

- 模型/图标预览:优先用 `SubViewport` 渲染 extract 已导出的 `.tscn`;图标直接用 Extract 导出的 PNG 资源(需确认 `extract.pck` 里 BTN 图标的路径与命名,再决定是否补 Extract 导出)。
- 全局搜索(双击 Shift / Ctrl+F)与 `ObjectEditorCategories` 分类显示。

---

## 5. 工作量与风险

| 阶段 | 预计 | 主要风险 |
|---|---|---|
| A 数据底座 | 1~2 天 | `W3xObjectData.ToBytes` 是全量重建、不保留 `RawBytes`,未改动对象也会被重写 → 先做往返验证(见 §6);自定义 ID 的 `oldid` 语义(写版本 3、基础/自定义两遍)必须与官方一致 |
| B 物件编辑器 | 3~5 天 | MetaData 的 `repeat/usespecific/slk` 三列规则细节多,容易漏字段;`type` 分支要覆盖齐全才不至于"字段点不动" |
| C 放置与交互 | 3~4 天 | 拾取/拖动要区分地形笔刷输入;装饰物放置联动寻路(已有 `PathingEditAction` 可复用);动画序列名来源需确认 |
| D 技能与其他物件 | 2~3 天/类 | 技能引用字段的 ID↔名称双向翻译;别名(`code`)解析 |
| E 可选 | 视范围 | extract 资源路径未确认 |

不做的部分(明确):MDX 模型解析、Vulkan/ImGui 模型预览与 ModelEditor、触发器/脚本编辑器、地形与寻路(Editor 已有)。

---

## 6. 验收方式

1. **往返一致性**:用 `MapCli.SaveAs`(已用逐文件 MD5 对比,`Editor/src/Core/Tools/MapCli.cs:155-190`)对同一张带物件数据的地图做"打开→保存→比对",确认未被编辑的 w3u/w3t/w3a 字节不因全量重建而漂移。
2. **自定义物件链路**:新建 1 条自定义单位(ID 由 4 字符随机生成)→ 保存 gmap → 用 Launcher `--play=<gmap>` 打开,确认模型、名称、字段生效;Editor 里重开该 gmap,确认自定义行仍在。
3. **单调改动**:改一个技能字段(如冷却)→ 保存 → Launcher 里验证行为变化。
4. **CLI 自检**:沿用 `--pathing-sync-check=` 的模式,新增物件数据的一致性检查(期望值 vs 实际写入),便于无 UI 回归。
5. **本机脚本**:`./RunEditor.command`(已存在)用于窗口化跑 Editor;Launcher 用 `RunLauncher.command --play=<gmap>`。

---

## 附:参考文件索引

- 官方物件编辑器:`test/OfficialHiveWE/src/object_editor/`、`src/models/single_model.cpp`、`src/models/table_model.ixx`、`src/models/tree/`、`src/models/list/`、`src/utilities/modification_tables.ixx`、`src/file_formats/slk.ixx`
- 官方调色板与放置:`test/OfficialHiveWE/src/menus/unit_palette.cpp`、`doodad_palette.cpp`、`src/brush/`
- 0.6 改版(编译/运行现状):`test/HiveWE/CMakeLists.txt`、`BUILD-VS2022.md`、`build.bat`、`main.cpp`、`Utilities.h`、`Menus/Custom Widgets/GLWidget.cpp`、`Base/Terrain.cpp`、`Base/PathingMap.cpp`
- Editor 数据层:`Editor/src/Core/Formats/W3x/W3xObjectData.cs`、`W3oUnits.cs`、`W3oDoodads.cs`、`Editor/src/Core/Map/MapDocument.cs`
- Editor 表与资源:`Editor/src/Game/Assets/War3Tables.cs`、`UnitMeshLibrary.cs`、`DoodadMeshLibrary.cs`、`Launcher/Generated/Tables/`
- Editor UI:`Editor/src/Game/Ui/Palettes.cs`、`Windows.cs`、`ViewportPanel.cs`、`Main.cs`
