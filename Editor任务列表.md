# Editor 任务列表（未移植）

已对照 `test/OfficialHiveWE` 核对：地形/寻路编辑、单位/物品/装饰物放置与调色板、物件编辑器（7 类字段表、树、搜索、新建/删除自定义行、w3h）、地图信息页签、玩家与队伍、区域（w3r）、View-调试、Ctrl+T 测试联动等已移植，不再列出。以下只保留未移植或未接线部分。

## 1. 地形边界

- 地形调色板的“放置/移除地图边界”按钮没有接任何处理（`Palettes.cs:104-108`）；`W3eTerrain.Corner.Boundary` 只读（`W3eTerrain.cs:19`）。
- HiveWE 的 `add_boundary/remove_boundary` 是完整笔刷操作（`src/menus/terrain_palette.cpp:381-390`、`src/base/terrain.ixx:425-433,573`）。
- 需要：边界写入 W3E 的 0x80 标志、TerrainEditController 动作 + undo、视口高亮。

## 2. 单位/装饰物交互补全

- 单位：放置角度固定为 `DefaultAngle`（`UnitEditController.cs:50`），调色板无朝向/随机朝向控件，已放置单位不能拖动；HiveWE `unit_brush` 有 `rotation/random_rotation`、拖动与 `UnitStateAction` undo。
- 装饰物：拖动/缩放/角度/绝对-相对高度/群组高度/变体/随机参数已实现（`DoodadEditController.cs`），但单位与装饰物都没有 HiveWE 的 Ctrl+C/V 剪贴板（`unit_brush.cpp:214-330`、`doodad_brush.cpp:393-435,548`）。
- 调色板缺 “Edit in OE / Select in Palette” 跳转（HiveWE `unit_palette.cpp:67-71`、`doodad_palette.cpp:252-256`）。
- 需要：单位拖动与滚轮旋转（进 undo）、两种笔刷的复制/粘贴、调色板↔物件编辑器的跳转。

## 3. 自定义物件的模型与调色板

- 物件编辑器可以新建自定义单位/装饰物，但放置链路只认基础 ID：
  - `UnitMeshLibrary.Get/Load` 直接按 ID 查 `UnitUI`（`UnitMeshLibrary.cs:27-47`），`ViewportPanel` 预览与实例化传原始 `entry.Id`（`ViewportPanel.cs:782,861` 附近）→ 自定义单位无模型、放置后不可见。
  - `DoodadMeshLibrary.Describe/Get` 直接查 `DestructableData/Doodads`（`DoodadMeshLibrary.cs:61-123`）；`DoodadPaletteData.Rows` 是静态缓存（`DoodadPaletteData.cs:29-74`）→ 自定义装饰物/可破坏物不进调色板。
  - 物品同理（`UnitMeshLibrary` + `ItemPaletteData`）。
- 需要：查表前经 `ObjectIdIndex.ResolveBaseId` 解基础 ID；调色板列表改为可刷新的对象树数据（含自定义行）。

## 4. 物件编辑器字段控件

- 字段值目前统一按文本/数字/下拉编辑：`model`、`icon` 没有选择器；`targetList/unitList/upgradeList/abilityList/buffList/techList` 只按逗号分隔原始 ID 编辑（`ObjectEditorView.cs:300-391`），树和字段表也不显示图标。
- 需要：图标浏览（复用 Extract 已导出的 BTN PNG，`ModelLibrary.FindImage` 即可）、模型选择加 `SubViewport` 预览 `.tscn`、列表字段的 ID↔名称双向编辑（可复用 `ObjectEditorController.DisplayList`，`ObjectEditorController.cs:135`）。

## 5. 物件编辑器分类交互

- 缺 HiveWE 的树拖放改分类（写 `categoryChangeFields` 并重排）、树间复制（`applyCopy`）、装饰物→可破坏物转换（固定 `LTbr` 为基对象，`slk_conversions.ixx`）。
- 需要：树拖放与跨树复制/转换动作，并入 `MapEditHistory`。

## 6. 全局搜索

- 无 Ctrl+F 聚焦搜索、无双击 Shift 的跨 7 类全局搜索（HiveWE `global_search.cpp`）。
- 各页签的本地搜索框已可用（`ObjectEditorView.cs:58`），缺快捷键与全局结果列表。

## 7. 视口动画与模型预览

- 没有动画播放：全工程未使用 `AnimationPlayer`；模型预览窗口仍是占位（`Windows.cs:910-929`）。
- 需要：按 SEQS 序列名播放 Stand/Walk/Attack/Death（对照客户端侧动作），模型预览用 `SubViewport` 渲染 Extract 已导出的 `.tscn`。

## 不在范围

- 触发器/脚本编辑器、导入管理器保持占位（`Windows.cs:216-330`）；同 HiveWE 的 MDX 解析、Vulkan 模型编辑器一样不做。

## 参考

- 官方：`test/OfficialHiveWE/src/object_editor/`、`src/models/single_model.cpp`、`src/models/tree/`、`src/brush/`、`src/menus/unit_palette.cpp`、`doodad_palette.cpp`、`terrain_palette.cpp`
- Editor：`Editor/src/Game/ObjectEditor/`、`Editor/src/Game/Edit/`、`Editor/src/Game/Ui/Windows.cs`、`Palettes.cs`、`ViewportPanel.cs`、`Editor/src/Core/Formats/W3x/`